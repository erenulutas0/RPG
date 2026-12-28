using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The SQLite store (docs/73 task 03).
public sealed class StoreTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 14, 9, 30, 0, 123, TimeSpan.Zero);

    // The schema a database reaches by migrating from any older version is the schema of one migrated from empty.
    [Test]
    public void MigrationsRunFromEmptyAndFromEveryOlderVersion()
    {
        using var fresh = new TempDatabase();
        SqliteStore latest = SqliteStore.OpenAndMigrate(fresh.Path);
        Assert.That(latest.SchemaVersion, Is.EqualTo(Migrations.Latest));
        string expected = Schema(fresh.Path);
        Assert.That(expected, Does.Contain("CREATE TABLE players"));

        for (int start = 0; start < Migrations.Latest; start++)
        {
            using var old = new TempDatabase();
            var store = new SqliteStore(old.Path);
            store.MigrateTo(start);
            Assert.That(store.SchemaVersion, Is.EqualTo(start));
            SqliteStore reopened = SqliteStore.OpenAndMigrate(old.Path);
            Assert.That(reopened.SchemaVersion, Is.EqualTo(Migrations.Latest), $"from {start}");
            Assert.That(Schema(old.Path), Is.EqualTo(expected), $"from {start}");
        }
    }

    [Test]
    public void MigratingTwiceChangesNothing()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path);
        string before = Schema(db.Path);
        SqliteStore.OpenAndMigrate(db.Path).MigrateTo(Migrations.Latest);
        Assert.That(Schema(db.Path), Is.EqualTo(before));
    }

    [Test]
    public void ANewerDatabaseIsRefused()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path);
        using (var connection = new SqliteConnection($"Data Source={db.Path};Pooling=False"))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = $"PRAGMA user_version = {Migrations.Latest + 1};";
            command.ExecuteNonQuery();
        }
        Assert.That(() => SqliteStore.OpenAndMigrate(db.Path), Throws.InstanceOf<DatabaseNotUnderstoodException>(), "task 21: refused as not understood");
    }

    // The driver's pool (Microsoft.Data.Sqlite 8.0.0) gives a connection that is just being opened or closed to a second caller now and then: the
    // second one fails before its work begins and its player gets an HTTP 500. The store takes and gives back one after another, so nobody meets it.
    [Test]
    public void ConnectionsAreTakenAndGivenBackOneAfterAnother()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        Task<bool> read, write;
        lock (SqliteStore.PoolGate)
        {
            read = Task.Run(() => store.Read(s => s.FindPlayer("nobody") is null));
            write = Task.Run(() => store.Write(s => s.FindPlayer("nobody") is null));
            Assert.That(Task.WaitAny(new Task[] { read, write }, 300), Is.EqualTo(-1), "nobody opens a connection while another does");
        }
        Assert.That(Task.WaitAll(new Task[] { read, write }, 10_000) && read.Result && write.Result, Is.True);

        using var inside = new ManualResetEventSlim();
        using var leave = new ManualResetEventSlim();
        read = Task.Run(() => store.Read(s =>
        {
            inside.Set();
            return leave.Wait(10_000);
        }));
        Assert.That(inside.Wait(10_000), Is.True);
        lock (SqliteStore.PoolGate)
        {
            leave.Set();
            Assert.That(read.Wait(300), Is.False, "nor gives one back");
        }
        Assert.That(read.Wait(10_000) && read.Result, Is.True);
    }

    // A connection that cannot be made ready goes back to the pool and is not left there as taken by nobody.
    [Test]
    public void AConnectionThatCannotBeMadeReadyIsGivenBack()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        store.Read(s => s.FindPlayer("nobody"));
        SqliteConnection.ClearAllPools();
        File.WriteAllBytes(db.Path, new byte[4096]);
        foreach (string beside in new[] { db.Path + "-wal", db.Path + "-shm" })
            File.Delete(beside);
        Assert.That(() => store.Read(s => s.FindPlayer("nobody")), Throws.InstanceOf<SqliteException>());
        SqliteConnection.ClearAllPools();
        AssertNobodyHolds(db.Path);
    }

    // The disk fills at the COMMIT itself: SQLite says so, has undone the transaction by itself, and the driver's own ROLLBACK then fails and its
    // error covers the first. The first one is told, and the connection goes back to the pool. (The commit is refused by a hook here, not by a disk.)
    [Test]
    public void ACommitThatIsRefusedTellsWhyAndGivesTheConnectionBack()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        int commits = 0;
        SQLitePCL.delegate_commit refuse = _ => ++commits == 1 ? 1 : 0;
        using (var pooled = new SqliteConnection(store.ConnectionString))
        {
            pooled.Open();
            SQLitePCL.raw.sqlite3_commit_hook(pooled.Handle, refuse, null);
        }

        var refused = Assert.Throws<SqliteException>(() => store.Write(s => Arrives(s, "p1")));
        Assert.That(refused!.SqliteErrorCode, Is.EqualTo(19 /* SQLITE_CONSTRAINT, the hook's */), refused.Message);
        Assert.That(commits, Is.EqualTo(1));
        Assert.That(store.Read(s => s.FindPlayer("p1")), Is.Null, "nothing of it is kept");
        Assert.That(() => store.Write(s => Arrives(s, "p2")), Throws.Nothing);
        Assert.That(store.Read(s => s.FindPlayer("p2")), Is.Not.Null);
        Assert.That(commits, Is.GreaterThan(1), "the same connection, taken from the pool again");
        SqliteConnection.ClearAllPools();
        AssertNobodyHolds(db.Path);
        GC.KeepAlive(refuse);

        static int Arrives(IStoreSession s, string id)
        {
            s.InsertPlayer(new PlayerRecord(id, id, At));
            return 0;
        }
    }

    // The same in a migration: the start fails and says why, the schema stays where it was, and the next start goes on from there.
    [Test]
    public void AMigrationWhoseCommitIsRefusedLeavesTheOldSchema()
    {
        for (int from = 0; from < Migrations.Latest; from++)
        {
            using var db = new TempDatabase();
            var store = new SqliteStore(db.Path);
            store.MigrateTo(from);
            int commits = 0;
            SQLitePCL.delegate_commit refuse = _ => ++commits == 1 ? 1 : 0;
            using (var pooled = new SqliteConnection(store.ConnectionString))
            {
                pooled.Open();
                SQLitePCL.raw.sqlite3_commit_hook(pooled.Handle, refuse, null);
            }

            var refused = Assert.Throws<SqliteException>(() => store.MigrateTo(Migrations.Latest));
            Assert.That(refused!.SqliteErrorCode, Is.EqualTo(19), refused.Message);
            Assert.That(store.SchemaVersion, Is.EqualTo(from));
            store.MigrateTo(Migrations.Latest);
            Assert.That(store.SchemaVersion, Is.EqualTo(Migrations.Latest), $"from {from}");
            GC.KeepAlive(refuse);
        }
    }

    // Windows refuses an exclusive open while a handle is left; Linux allows it, and lists what a process holds.
    private static void AssertNobodyHolds(string path)
    {
        Assert.That(() => new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose(), Throws.Nothing);
        if (OperatingSystem.IsLinux())
            Assert.That(Directory.EnumerateFileSystemEntries("/proc/self/fd").Select(fd => new FileInfo(fd).LinkTarget), Has.None.EqualTo(Path.GetFullPath(path)));
    }

    // The storm that shows it, with the driver alone: six hundred threads open, ask, and close. Without the lock it says whether this driver still
    // needs one: where that is red a few times running, after the package was raised, the lock may go. Under it only for opening 190 of 2.7 million were
    // shared: giving back needs it as much.
    [Test, Explicit("twenty seconds each with every core busy")]
    public void AStormOnTheDriversPool([Values] bool locked)
    {
        using var db = new TempDatabase();
        string text = new SqliteConnectionStringBuilder { DataSource = db.Path }.ToString();
        using (var first = new SqliteConnection(text))
        {
            first.Open();
            using SqliteCommand made = first.CreateCommand();
            made.CommandText = "PRAGMA journal_mode=WAL; CREATE TABLE t(x); INSERT INTO t VALUES(1);";
            made.ExecuteNonQuery();
        }
        var used = new ConcurrentDictionary<IntPtr, int>();
        var gate = new object();
        long done = 0, shared = 0, failed = 0;
        DateTime until = DateTime.UtcNow.AddSeconds(20);
        var threads = Enumerable.Range(0, 600).Select(n => new Thread(() =>
        {
            while (DateTime.UtcNow < until)
                try
                {
                    var connection = new SqliteConnection(text);
                    if (locked)
                        lock (gate)
                            connection.Open();
                    else
                        connection.Open();
                    IntPtr handle = connection.Handle!.DangerousGetHandle();
                    if (!used.TryAdd(handle, n))
                        Interlocked.Increment(ref shared);
                    using (SqliteCommand ask = connection.CreateCommand())
                    {
                        ask.CommandText = "SELECT x FROM t";
                        ask.ExecuteScalar();
                    }
                    used.TryRemove(handle, out _);
                    if (locked)
                        lock (gate)
                            connection.Dispose();
                    else
                        connection.Dispose();
                    Interlocked.Increment(ref done);
                }
                catch (Exception)
                {
                    Interlocked.Increment(ref failed);
                }
        })).ToList();
        threads.ForEach(t => t.Start());
        threads.ForEach(t => t.Join());
        TestContext.WriteLine($"{(locked ? "under the lock" : "as it is")}: {done} done, {shared} in use twice at once, {failed} failed");
        Assert.That(done, Is.GreaterThan(0));
        Assert.That(shared, locked ? Is.Zero : Is.GreaterThan(0), $"of {done}");
    }

    [Test]
    public void TheDatabaseIsWalWithForeignKeysOn()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        Assert.That(Pragma(db.Path, "journal_mode"), Is.EqualTo("wal"));
        // A fight whose attacker does not exist breaks the foreign key and nothing of it is kept.
        Assert.That(() => store.Write(s =>
        {
            s.InsertFight(new FightRecord("f1", "nobody", null, At));
            return 0;
        }), Throws.InstanceOf<SqliteException>());
        Assert.That(store.Read(s => s.CountFights()), Is.EqualTo(0));
    }

    [Test]
    public void ATransactionIsAllOrNothing()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        store.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("p1", "One", At));
            return 0;
        });
        Assert.That(() => store.Write<int>(s =>
        {
            s.InsertFight(new FightRecord("f1", "p1", null, At));
            s.InsertFightSide(new FightSideRecord("f1", 0, "{}"));
            throw new InvalidOperationException("the request failed half-way");
        }), Throws.InvalidOperationException);
        Assert.That(store.Read(s => s.FindFight("f1")), Is.Null);
        Assert.That(store.Read(s => s.FightSides("f1")), Is.Empty);
    }

    [Test]
    public void RecordsRoundTripWithTheirTimes()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        store.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("p1", "One", At));
            s.InsertPlayer(new PlayerRecord("p2", "Two", At));
            s.InsertFight(new FightRecord("f1", "p1", "p2", At));
            s.InsertFightSide(new FightSideRecord("f1", 1, "{\"b\":1}"));
            s.InsertFightSide(new FightSideRecord("f1", 0, "{\"a\":0}"));
            return 0;
        });
        Assert.That(store.Read(s => s.FindPlayer("p1")), Is.EqualTo(new PlayerRecord("p1", "One", At)));
        Assert.That(store.Read(s => s.FindFight("f1")), Is.EqualTo(new FightRecord("f1", "p1", "p2", At)));
        IReadOnlyList<FightSideRecord> sides = store.Read(s => s.FightSides("f1"));
        Assert.That(sides.Select(x => x.Side), Is.EqualTo(new[] { 0, 1 }));
        Assert.That(sides[0].BuildJson, Is.EqualTo("{\"a\":0}"));
    }

    // 32 writers at once, each in its own transactions: every row arrives.
    [Test]
    public void ThirtyTwoParallelWritersLoseNothing()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        const int writers = 32, each = 100;
        Parallel.For(0, writers, new ParallelOptions { MaxDegreeOfParallelism = writers }, w =>
        {
            for (int i = 0; i < each; i++)
            {
                string id = $"w{w}-{i}";
                store.Write(s =>
                {
                    s.InsertPlayer(new PlayerRecord(id, id, At));
                    s.InsertFight(new FightRecord("f-" + id, id, null, At));
                    s.InsertFightSide(new FightSideRecord("f-" + id, 0, "{}"));
                    s.InsertFightSide(new FightSideRecord("f-" + id, 1, "{}"));
                    return 0;
                });
            }
        });
        Assert.That(store.Read(s => s.CountPlayers()), Is.EqualTo(writers * each));
        Assert.That(store.Read(s => s.CountFights()), Is.EqualTo(writers * each));
        Assert.That(Scalar(db.Path, "SELECT COUNT(*) FROM fight_sides;"), Is.EqualTo(2L * writers * each));
    }

    // A writer that holds the lock longer than the other's patience: the other gets StoreBusyException, not a hang or
    // a raw SQLite error.
    [Test]
    public void ABusyDatabaseIsStoreBusyAfterThePatience()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path);
        var holder = new SqliteStore(db.Path);
        var impatient = new SqliteStore(db.Path, TimeSpan.FromMilliseconds(300));
        using var holding = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        Task held = Task.Run(() => holder.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("holder", "H", At));
            holding.Set();
            release.Wait(TimeSpan.FromSeconds(10));
            return 0;
        }));
        Assert.That(holding.Wait(TimeSpan.FromSeconds(10)), Is.True);
        var watch = Stopwatch.StartNew();
        Assert.That(() => impatient.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("late", "L", At));
            return 0;
        }), Throws.InstanceOf<StoreBusyException>());
        Assert.That(watch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
        release.Set();
        held.Wait();
        // Reads are not blocked by a writer under WAL.
        Assert.That(impatient.Read(s => s.CountPlayers()), Is.EqualTo(1));
    }

    [Test]
    public async Task TheHostAnswersABusyStoreWith503Busy()
    {
        await using TestHost host = await TestHost.Start("Development");
        using var holding = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = new SqliteStore(host.Database.Path);
        Task held = Task.Run(() => holder.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("holder", "H", At));
            holding.Set();
            release.Wait(TimeSpan.FromSeconds(20));
            return 0;
        }));
        Assert.That(holding.Wait(TimeSpan.FromSeconds(10)), Is.True);
        try
        {
            // The development-only probe writes through the host's store, whose patience is shortened for tests.
            HttpResponseMessage response = await host.Client.PostAsync("/v1/dev/store-probe", null);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
            ErrorReply? error = await response.Content.ReadFromJsonAsync<ErrorReply>(new JsonSerializerOptions { IncludeFields = true });
            Assert.That(error!.code, Is.EqualTo(ErrorCodes.Busy));
        }
        finally
        {
            release.Set();
            await held;
        }
    }

    // A process killed inside an open transaction leaves nothing of it; one killed after a commit keeps it whole.
    [Test]
    public async Task AKilledProcessLeavesNoHalfWrittenFight()
    {
        using var db = new TempDatabase();
        await RunAndKill(db.Path, "open");
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        Assert.That(store.Read(s => s.FindFight("open-fight")), Is.Null);
        Assert.That(store.Read(s => s.FightSides("open-fight")), Is.Empty);

        await RunAndKill(db.Path, "committed");
        Assert.That(store.Read(s => s.FindFight("committed-fight")), Is.Not.Null);
        Assert.That(store.Read(s => s.FightSides("committed-fight")), Has.Count.EqualTo(2));
    }

    // A process killed at a random moment while it writes fight after fight: every fight that exists has both sides.
    [Test]
    public async Task AProcessKilledMidWriteLeavesOnlyWholeFights([Values(150, 400, 900)] int afterMilliseconds)
    {
        using var db = new TempDatabase();
        await RunAndKill(db.Path, "loop", afterMilliseconds);
        long fights = Scalar(db.Path, "SELECT COUNT(*) FROM fights;");
        long torn = Scalar(db.Path,
            "SELECT COUNT(*) FROM fights f WHERE (SELECT COUNT(*) FROM fight_sides s WHERE s.fight_id = f.fight_id) <> 2;");
        long orphans = Scalar(db.Path,
            "SELECT COUNT(*) FROM fight_sides s WHERE NOT EXISTS (SELECT 1 FROM fights f WHERE f.fight_id = s.fight_id);");
        Assert.That(fights, Is.GreaterThan(0));
        Assert.That((torn, orphans), Is.EqualTo((0L, 0L)), $"{fights} fights");
        Assert.That(Pragma(db.Path, "integrity_check"), Is.EqualTo("ok"));
    }

    internal static async Task<string> RunAndKill(string database, string mode, int afterReadyMilliseconds = 0)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(CrashWriterPath());
        start.ArgumentList.Add(database);
        start.ArgumentList.Add(mode);
        using Process process = Process.Start(start)!;
        // stderr is drained in the background, so a chatty child never blocks on a full pipe.
        var errors = new System.Text.StringBuilder();
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (errors)
                    errors.AppendLine(e.Data);
            }
        };
        process.BeginErrorReadLine();
        try
        {
            Task<string?> line = process.StandardOutput.ReadLineAsync();
            Task finished = await Task.WhenAny(line, Task.Delay(TimeSpan.FromSeconds(60)));
            if (finished != line)
            {
                lock (errors)
                    Assert.Fail("the writer never got ready: " + errors);
            }
            string ready = (await line)!;
            Assert.That(ready, Does.StartWith("ready"));
            if (afterReadyMilliseconds > 0)
                await Task.Delay(afterReadyMilliseconds);
            return ready;
        }
        finally
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            SqliteConnection.ClearAllPools();
        }
    }

    // The crash writer is built beside the tests: tests/bin/<config>/<framework> -> tests/CrashWriter/bin/<config>/<framework>.
    private static string CrashWriterPath()
    {
        string here = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string framework = Path.GetFileName(here);
        string configuration = Path.GetFileName(Path.GetDirectoryName(here)!);
        string tests = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(here)!)!)!;
        string path = Path.Combine(tests, "CrashWriter", "bin", configuration, framework, "Cryptforge.Server.CrashWriter.dll");
        Assert.That(File.Exists(path), Is.True, path);
        return path;
    }

    private static string Schema(string path)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT type || ' ' || name || ': ' || IFNULL(sql, '') FROM sqlite_schema ORDER BY type, name;";
        using SqliteDataReader reader = command.ExecuteReader();
        var lines = new List<string>();
        while (reader.Read())
            lines.Add(reader.GetString(0));
        return string.Join("\n", lines);
    }

    private static string Pragma(string path, string name)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = $"PRAGMA {name};";
        return Convert.ToString(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture)!;
    }

    private static long Scalar(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }
}
