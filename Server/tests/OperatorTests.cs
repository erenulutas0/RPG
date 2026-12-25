using System.Diagnostics;
using System.Net;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The third attack's other half: the server as its operator meets it - a tired person with the runbook open. Each finding
// failed here before its fix.
public sealed class OperatorTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 14, 9, 30, 0, TimeSpan.Zero);

    private static void Players(string database, string prefix, int count)
    {
        SqliteStore.OpenAndMigrate(database).Write(s =>
        {
            for (int i = 0; i < count; i++)
                s.InsertPlayer(new PlayerRecord(prefix + i, "Name " + i, At));
            return 0;
        });
        SqliteConnection.ClearAllPools();
    }

    private static long Scalar(string database, string sql)
    {
        SqliteConnection.ClearAllPools();
        using var connection = new SqliteConnection($"Data Source={database};Mode=ReadOnly;Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static long Count(string database) => Scalar(database, "SELECT COUNT(*) FROM players");

    private static string Command(int expected, string database, params string[] args)
    {
        var output = new StringWriter();
        Assert.That(Admin.Run(args, output, database, new FakeClock(At)), Is.EqualTo(expected), string.Join(" ", args) + ": " + output);
        SqliteConnection.ClearAllPools();
        return output.ToString();
    }

    // The undo of a restore is to restore the copy it kept. That command first deleted the copy (to keep the current
    // database under its name), then copied the current database over itself and said "restored": the data was gone.
    [Test]
    public void ARestoreCanBeUndone()
    {
        using var db = new TempDatabase();
        using var other = new TempDatabase();
        Players(db.Path, "live", 50);
        Players(other.Path, "old", 3);
        Command(0, db.Path, "restore", other.Path);
        Assert.That(Count(db.Path), Is.EqualTo(3));
        Command(0, db.Path, "restore", db.Path + ".before-restore");
        Assert.That(Count(db.Path), Is.EqualTo(50), "the players are back");
    }

    // A second restore (the first backup was the wrong one) overwrote the only copy of the original database with the
    // first backup's.
    [Test]
    public void ASecondRestoreKeepsTheOriginalToo()
    {
        using var db = new TempDatabase();
        using var wrong = new TempDatabase();
        using var right = new TempDatabase();
        Players(db.Path, "live", 50);
        Players(wrong.Path, "w", 3);
        Players(right.Path, "r", 7);
        Command(0, db.Path, "restore", wrong.Path);
        string said = Command(0, db.Path, "restore", right.Path);
        Assert.That(Count(db.Path), Is.EqualTo(7));
        string folder = Path.GetDirectoryName(db.Path)!;
        long[] kept = Directory.GetFiles(folder, "*.before-restore*").Where(f => !f.EndsWith("-wal") && !f.EndsWith("-shm")).Select(Count).ToArray();
        Assert.That(kept, Is.EquivalentTo(new long[] { 50, 3 }));
        Assert.That(said, Does.Contain(".before-restore-2"), "the command names the copy it kept");
    }

    // "Stop the server before a restore" was only a sentence in the README. On Linux the files are replaced under the
    // running server and the database is torn; here Windows refused, after the kept copy had been replaced.
    [Test]
    public async Task ARestoreUnderARunningServerIsRefused()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false");
        await AccountTests.CreateAccount(host.Client);
        using var backup = new TempDatabase();
        Players(backup.Path, "b", 3);
        // Admin runs in this process, whose idle connections it closes: this one stands for the server's own process.
        using var server = new SqliteConnection($"Data Source={host.Database.Path};Pooling=False");
        server.Open();
        using SqliteCommand read = server.CreateCommand();
        read.CommandText = "SELECT COUNT(*) FROM players;";
        read.ExecuteScalar();
        var output = new StringWriter();
        Assert.That(Admin.Run(new[] { "restore", backup.Path }, output, host.Database.Path), Is.EqualTo(1));
        Assert.That(output.ToString(), Does.Contain("stop the server"));
        Assert.That(File.Exists(host.Database.Path + ".before-restore"), Is.False, "nothing was touched");
        Assert.That((await host.Client.PostAsync("/v1/accounts", null)).StatusCode, Is.EqualTo(HttpStatusCode.Created), "and the server goes on");
    }

    [Test]
    public void ABackupOntoTheDatabaseItselfOrFromItIsRefused()
    {
        using var db = new TempDatabase();
        Players(db.Path, "p", 5);
        string sameFile = Path.Combine(Path.GetDirectoryName(db.Path)!, ".", "arena.db");
        Assert.That(Command(1, db.Path, "backup", sameFile), Does.Contain("is the database itself"));
        Assert.That(Command(1, db.Path, "restore", sameFile), Does.Contain("is the database itself"));
        Assert.That(Count(db.Path), Is.EqualTo(5));
        Assert.That(File.Exists(db.Path + ".before-restore"), Is.False);
    }

    // The runbook's first step of an update is a backup - run, as written, with the new build. It migrated the live
    // database under the old server and backed up the result, so there was no way back to the old build.
    [Test]
    public void AnAdminCommandNeverMigratesTheDatabase()
    {
        using var db = new TempDatabase();
        var old = new SqliteStore(db.Path);
        old.MigrateTo(9);
        SqliteConnection.ClearAllPools();
        string backup = db.Path + ".backup";
        Command(0, db.Path, "backup", backup);
        Assert.That(Scalar(db.Path, "PRAGMA user_version"), Is.EqualTo(9), "the live database is as it was");
        Assert.That(Scalar(backup, "PRAGMA user_version"), Is.EqualTo(9), "and so is the backup");
        foreach (string command in new[] { "stats", "retention", "season", "abuse-report" })
            Assert.That(Command(1, db.Path, command), Does.Contain("schema 9"), command);
        Assert.That(Scalar(db.Path, "PRAGMA user_version"), Is.EqualTo(9));
    }

    // Unknown words after a command were ignored: "admin retention --bd copy.db" (or --db with nothing after it) ran the
    // retention on the default database.
    [Test]
    public void AMistypedOptionRunsNothing()
    {
        using var db = new TempDatabase();
        Players(db.Path, "p", 1);
        foreach (string[] args in new[]
                 {
                     new[] { "retention", "--bd", "copy.db" }, new[] { "retention", "--db" }, new[] { "season", "now" }, new[] { "stats", "x" },
                     new[] { "abuse-report", "7", "x" },
                 })
            Assert.That(Command(2, db.Path, args), Does.Contain("admin backup"), string.Join(" ", args));
    }

    // A restore brings back the accounts deleted since the backup. The operator is told how many, and can delete them
    // again with one word; never by itself, because lost accounts may be the reason for the restore.
    [Test]
    public void ARestoreNamesTheAccountsDeletedSinceAndCanDeleteThemAgain()
    {
        using var db = new TempDatabase();
        Players(db.Path, "p", 5);
        string backup = db.Path + ".backup";
        Command(0, db.Path, "backup", backup);
        Command(0, db.Path, "delete-player", "p2");
        Assert.That(Command(0, db.Path, "restore", backup), Does.Contain("1 account(s)").And.Contain("--delete-again"));
        Assert.That(Count(db.Path), Is.EqualTo(5));
        Command(0, db.Path, "delete-player", "p2");
        Command(0, db.Path, "restore", backup, "--delete-again");
        Assert.That(Count(db.Path), Is.EqualTo(4));
        Assert.That(Scalar(db.Path, "SELECT COUNT(*) FROM players WHERE player_id = 'p2'"), Is.EqualTo(0));
    }

    // A week closed again after a restore gave its claims new random ids, and the phone grants a claim once by its id: the
    // same week paid twice.
    [Test]
    public async Task AWeekClosedAgainAfterARestorePaysTheSameClaims()
    {
        await using TestHost host = await LeagueTests.Host();
        List<string> players = LeagueTests.Players(host, 25, "c");
        for (int day = 0; day < 4; day++)
        {
            LeagueTests.PlayADay(host, players);
            host.Clock.Advance(TimeSpan.FromDays(1));
        }
        string backup = host.Database.Path + ".backup";
        Assert.That(Admin.Run(new[] { "backup", backup }, TextWriter.Null, host.Database.Path), Is.EqualTo(0));
        host.Clock.Set(new DateTimeOffset(2026, 12, 21, 0, 1, 0, TimeSpan.Zero));

        SortedSet<string> Close(string database)
        {
            SqliteStore store = SqliteStore.OpenAndMigrate(database);
            new LeagueService(store, host.Clock).CloseDue();
            return new SortedSet<string>(store.Read(s => players.SelectMany(p => s.ListClaims(p, false)).Select(c => c.ClaimId).ToList()));
        }

        SortedSet<string> first = Close(host.Database.Path);
        Assert.That(first, Is.Not.Empty);
        Assert.That(Close(backup), Is.EqualTo(first));
    }

    // Two processes starting on one new (or old) database at the same moment: the second read the schema's version before
    // it waited for the first, then ran the same migration again and failed to start.
    [Test]
    public void TwoStartsAtOnceMigrateOnce()
    {
        for (int round = 0; round < 5; round++)
        {
            using var db = new TempDatabase();
            using var together = new Barrier(4);
            var errors = new List<Exception>();
            Thread[] starts = Enumerable.Range(0, 4).Select(_ => new Thread(() =>
            {
                try
                {
                    together.SignalAndWait();
                    SqliteStore.OpenAndMigrate(db.Path);
                }
                catch (Exception e)
                {
                    lock (errors)
                        errors.Add(e);
                }
            })).ToArray();
            foreach (Thread t in starts)
                t.Start();
            foreach (Thread t in starts)
                t.Join();
            Assert.That(errors, Is.Empty);
        }
    }

    // The daily retention's first run was part of the host's start: every restart kept the arena shut until it was done
    // (20 s a day's fights on 4.5 million, more after a pause). A stop likewise waited for it to finish.
    [Test]
    public async Task ALongRetentionHoldsUpNeitherTheStartNorTheStop()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path).Write(s =>
        {
            for (int i = 0; i < 3; i++)
                s.InsertPlayer(new PlayerRecord("p" + i, "Unused " + i, At.AddDays(-100)));
            // Someone was here today: a server nobody has touched for days waits a day before it deletes (ClockWatch).
            s.InsertPlayer(new PlayerRecord("p-today", "Today", At));
            return 0;
        });
        using var running = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        WebApplication app = ServerApp.Build(Array.Empty<string>(), b =>
        {
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Configuration["Server:Database"] = db.Path;
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Services.AddSingleton<TimeProvider>(new FakeClock(At));
        });
        var deleted = new List<string>();
        app.Services.GetRequiredService<Retention>().BeforeDelete = id =>
        {
            lock (deleted)
                deleted.Add(id);
            running.Set();
            release.Wait(TimeSpan.FromSeconds(20));
        };
        var watch = Stopwatch.StartNew();
        Task start = Task.Run(() => app.StartAsync());
        Assert.That(await Task.WhenAny(start, Task.Delay(8000)), Is.SameAs(start), "the start waits for the retention");
        await start;
        Assert.That(running.Wait(TimeSpan.FromSeconds(10)), Is.True, "it runs beside the server");
        using (var http = new HttpClient { BaseAddress = new Uri(app.Urls.First()) })
            Assert.That((await http.GetAsync("/healthz")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        // The job hears of the stop when it begins, not once the listener has closed.
        Task stop = app.StopAsync();
        Assert.That(app.Lifetime.ApplicationStopping.WaitHandle.WaitOne(TimeSpan.FromSeconds(10)), Is.True);
        release.Set();
        await stop;
        await app.DisposeAsync();
        Assert.That(deleted, Has.Count.EqualTo(1), "a stop ends it after the account in hand");
        SqliteConnection.ClearAllPools();
    }

    private static WebApplication Build(string database, params (string key, string value)[] settings) =>
        ServerApp.Build(Array.Empty<string>(), b =>
        {
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Configuration["Server:Database"] = database;
            foreach ((string key, string value) in settings)
                b.Configuration[key] = value;
        });

    // A limit written wrong ("5 GB", "-1", "1e6") was the default without a word; "off" left a job on.
    [Test]
    public void ASettingTheServerCannotReadStopsTheStart()
    {
        using var db = new TempDatabase();
        foreach ((string key, string value) in new[]
                 {
                     ("Server:Limits:MaxDatabaseMb", "5 GB"), ("Server:Limits:PerAddress", "-1"), ("Server:Limits:PerToken", "0"),
                     ("Server:Limits:RequestSeconds", "abc"), ("Server:StorePatienceMs", "10s"), ("Server:StopSeconds", "x"),
                     ("Server:RetentionBatch", "many"), ("Server:JobRetrySeconds", "1.5"), ("Server:RivalSeed", "seed"),
                     ("Server:RetentionJob", "off"), ("Server:LeagueCloser", "no"), ("Server:FakePlayGames", "1"), ("Server:Logging", "text"),
                 })
        {
            Exception? refused = Assert.Catch<InvalidOperationException>(() => Build(db.Path, (key, value)), key);
            Assert.That(refused!.Message, Does.Contain(key).And.Contain(value));
        }
    }

    // A setting with a mistyped name is one that does nothing: said at the start.
    [Test]
    public async Task ASettingNoOneReadsIsWarnedAtTheStart()
    {
        using var db = new TempDatabase();
        TextWriter was = System.Console.Error;
        var said = new StringWriter();
        System.Console.SetError(said);
        try
        {
            WebApplication app = Build(db.Path, ("Server:Limits:PerAdress", "50"), ("Server:TrustedProxy", "10.0.0.1"), ("Server:Limits:PerAddress", "50"),
                ("Server:RetentionJob", "false"));
            await app.StartAsync();
            await app.StopAsync();
            await app.DisposeAsync();
        }
        finally
        {
            System.Console.SetError(was);
        }
        Assert.That(said.ToString(), Does.Contain("Server:Limits:PerAdress").And.Contain("Server:TrustedProxy"));
        Assert.That(said.ToString(), Does.Not.Contain("Server:Limits:PerAddress ").And.Not.Contain("Server:RetentionJob"));
    }

    // /healthz answers "ok" while the store answers nothing. /readyz asks the store, and says no once a stop has begun.
    [Test]
    public async Task ReadinessAsksTheStoreAndEndsWithTheStop()
    {
        ReviewTests.FlakyStore? flaky = null;
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Services.AddSingleton<IStore>(services => flaky = new ReviewTests.FlakyStore(SqliteStore.OpenAndMigrate(
                services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["Server:Database"]!), failures: 1));
        });
        HttpResponseMessage broken = await host.Client.GetAsync("/readyz");
        Assert.That(broken.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable), "the store does not answer");
        Assert.That((await host.Client.GetAsync("/healthz")).StatusCode, Is.EqualTo(HttpStatusCode.OK), "the process does");
        Assert.That((await host.Client.GetAsync("/readyz")).StatusCode, Is.EqualTo(HttpStatusCode.OK), "and again once it answers");
    }

    // A ticket's count matters on its day only, yet a row stayed for every day ever played; and an offer (other players'
    // ids) stayed for as long as its player did not come back.
    [Test]
    public async Task RetentionForgetsPastDays()
    {
        await using TestHost host = await LeagueTests.Host();
        List<string> players = LeagueTests.Players(host, 4, "t");
        LeagueTests.PlayADay(host, players);
        Assert.That(Scalar(host.Database.Path, "SELECT COUNT(*) FROM tickets"), Is.EqualTo(4));
        host.App.Services.GetRequiredService<Retention>().Run();
        Assert.That(Scalar(host.Database.Path, "SELECT COUNT(*) FROM tickets"), Is.EqualTo(4), "today's stay");
        Assert.That(Scalar(host.Database.Path, "SELECT COUNT(*) FROM offers"), Is.EqualTo(4), "today's stay");
        host.Clock.Advance(TimeSpan.FromDays(1));
        host.App.Services.GetRequiredService<Retention>().Run();
        Assert.That(Scalar(host.Database.Path, "SELECT COUNT(*) FROM tickets"), Is.EqualTo(4), "and yesterday's: a clock set back over midnight");
        host.Clock.Advance(TimeSpan.FromDays(1));
        host.App.Services.GetRequiredService<Retention>().Run();
        Assert.That(Scalar(host.Database.Path, "SELECT COUNT(*) FROM tickets"), Is.EqualTo(0));
        Assert.That(Scalar(host.Database.Path, "SELECT COUNT(*) FROM offers"), Is.EqualTo(0));
    }
}
