using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The queue behind IStore.WriteAsync, at its edges: a request that gives up, one that waits too long, one whose work fails,
// and many at once.
public sealed class StoreQueueTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 14, 9, 30, 0, TimeSpan.Zero);

    // Holds the store's write gate from a thread of its own until Dispose.
    private sealed class Holder : IDisposable
    {
        private readonly ManualResetEventSlim _go = new();
        private readonly Thread _thread;

        public Holder(SqliteStore store)
        {
            using var held = new ManualResetEventSlim();
            _thread = new Thread(() => store.Write(_ =>
            {
                held.Set();
                _go.Wait();
                return 0;
            }));
            _thread.Start();
            held.Wait();
        }

        public void Dispose()
        {
            _go.Set();
            _thread.Join();
        }
    }

    private static Func<IStoreSession, int> Insert(string id) => s =>
    {
        s.InsertPlayer(new PlayerRecord(id, "Name", At));
        return 0;
    };

    // A machine of one or two cores has as many ready pool threads. A write that waits on one, for another process's lock,
    // leaves none for the reads until the pool grows: their slowest took 1.2 to 4.3 s there.
    [Test]
    public async Task AWriteTakesNoThreadOfThePoolNorItsCallers()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        Assert.That(await store.WriteAsync(_ => Thread.CurrentThread.IsThreadPoolThread, CancellationToken.None), Is.False);
        Task<int> write;
        using (var admin = new SqliteConnection($"Data Source={db.Path};Pooling=False"))
        {
            admin.Open();
            using SqliteCommand hold = admin.CreateCommand();
            hold.CommandText = "BEGIN IMMEDIATE;";
            hold.ExecuteNonQuery();
            Task<Task<int>> call = Task.Factory.StartNew(() => store.WriteAsync(Insert("late"), CancellationToken.None),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            Assert.That(await Task.WhenAny(call, Task.Delay(3000)), Is.SameAs(call), "the caller has its task while the lock is held elsewhere");
            write = call.Result;
            Assert.That(write.IsCompleted, Is.False);
            hold.CommandText = "ROLLBACK;";
            hold.ExecuteNonQuery();
        }
        await write;
        Assert.That(store.Read(s => s.FindPlayer("late")), Is.Not.Null);
    }

    [Test]
    public async Task ACancelledWaitingWriteIsAnsweredAtOnceAndNeverRuns()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        using var cancel = new CancellationTokenSource();
        Task<int> gone, next;
        using (new Holder(store))
        {
            gone = store.WriteAsync(Insert("gone"), cancel.Token);
            next = store.WriteAsync(Insert("next"), CancellationToken.None);
            cancel.Cancel();
            Assert.That(async () => await gone.WaitAsync(TimeSpan.FromSeconds(2)), Throws.InstanceOf<OperationCanceledException>(), "while the gate is still held");
        }
        await next;
        Assert.That(store.Read(s => s.FindPlayer("gone")), Is.Null);
        Assert.That(store.Read(s => s.FindPlayer("next")), Is.Not.Null);
    }

    [Test]
    public async Task EveryWriteThatWaitsPastThePatienceIsBusyAndTheNextOneRuns()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path);
        var store = new SqliteStore(db.Path, TimeSpan.FromMilliseconds(300));
        using (new Holder(store))
        {
            Task<int>[] waiting = Enumerable.Range(0, 20).Select(i => store.WriteAsync(Insert("late" + i), CancellationToken.None)).ToArray();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (Task<int> write in waiting)
                Assert.That(async () => await write.WaitAsync(TimeSpan.FromSeconds(5)), Throws.InstanceOf<StoreBusyException>());
            Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(3)), "they wait side by side, not one after another");
        }
        await store.WriteAsync(Insert("after"), CancellationToken.None);
        Assert.That(store.Read(s => s.CountPlayers()), Is.EqualTo(1));
    }

    [Test]
    public async Task AFailingWriteIsItsCallersAloneAndRollsBack()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        Func<IStoreSession, int> failing = s =>
        {
            Insert("half")(s);
            throw new InvalidOperationException("mine");
        };
        Task<int> queued, next;
        using (new Holder(store))
        {
            queued = store.WriteAsync(failing, CancellationToken.None);
            next = store.WriteAsync(Insert("next"), CancellationToken.None);
        }
        Assert.That(async () => await queued, Throws.InvalidOperationException.With.Message.EqualTo("mine"));
        await next;
        // And with nothing before it.
        Assert.That(async () => await store.WriteAsync(failing, CancellationToken.None), Throws.InvalidOperationException);
        Assert.That(store.Read(s => s.CountPlayers()), Is.EqualTo(1));
    }

    // A write queued just as the thread that runs the queue leaves must not wait for the next one: every write here ends,
    // beside others that take the gate the blocking way, as the jobs do.
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(5000)]
    public async Task NoWriteIsLeftInTheQueue(int writerStaysMs)
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path);
        var store = new SqliteStore(db.Path) { WriterStays = TimeSpan.FromMilliseconds(writerStaysMs) };
        const int callers = 16, each = 100;
        await Task.WhenAll(Enumerable.Range(0, callers).Select(c => Task.Run(async () =>
        {
            for (int i = 0; i < each; i++)
            {
                if (c == 0)
                    store.Write(Insert($"{c}-{i}"));
                else
                    await store.WriteAsync(Insert($"{c}-{i}"), CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(30));
            }
        })));
        Assert.That(store.Read(s => s.CountPlayers()), Is.EqualTo(callers * each));
    }
}
