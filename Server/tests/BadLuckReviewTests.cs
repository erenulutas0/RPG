using System.Diagnostics;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// What a review of task 114 found (LIST-7 task 125): a wrong clock that outlives the process, a start that cannot write, and the rest.
[TestFixture]
public sealed class BadLuckReviewTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);

    // The watch keeps what it finds, as the retention's job does each turn.
    private static bool Turn(SqliteStore store, TimeProvider clock)
    {
        ClockWatch watch = ClockWatch.From(clock, store);
        bool may = watch.MayDelete();
        store.Write(s => { s.KeepClock(watch.Trusted, watch.Waits); return 0; });
        return may;
    }

    // One player signs in under the wrong year, then the process starts again: the last thing anyone did stands beside the wrong clock.
    [TestCase(true, TestName = "ARestartInTheWrongYearStillWaits(the first start saw it)")]
    [TestCase(false, TestName = "ARestartInTheWrongYearStillWaits(nobody had looked yet)")]
    public void ARestartInTheWrongYearStillWaits(bool seen)
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        store.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("p1", "One", T0));
            s.InsertPlayer(new PlayerRecord("p2", "Two", T0));
            return 0;
        });
        Assert.That(Turn(store, new FakeClock(T0.AddHours(1))), Is.True, "a usual day");

        DateTimeOffset wrong = T0.AddDays(500);
        if (seen)
            Assert.That(Turn(store, new FakeClock(wrong)), Is.False);
        store.Write(s => { s.InsertSession(new SessionRecord("t", "p2", wrong.AddMinutes(5), wrong.AddDays(1), null)); return 0; });
        for (int start = 1; start <= 3; start++)
            Assert.That(Turn(store, new FakeClock(wrong.AddMinutes(20 * start))), Is.False, $"start {start} under the wrong clock");
        // Set right between two starts: it waits a day more, then goes on as before.
        Assert.That(Turn(store, new FakeClock(T0.AddDays(1))), Is.False);
    }

    // A server whose database has no clock row yet (the update that brings it) looks at the players' own rows, once.
    [Test]
    public void TheFirstTurnAfterTheUpdateLooksAtWhatPlayersDid()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        Assert.That(store.Read(s => s.Clock()), Is.Null);
        store.Write(s => { s.InsertPlayer(new PlayerRecord("p1", "One", T0)); return 0; });
        Assert.That(Turn(store, new FakeClock(T0.AddDays(500))), Is.False);
        Assert.That(store.Read(s => s.Clock()), Is.EqualTo(((DateTimeOffset?, bool)?)(T0, true)));
    }

    // The job itself, in a host: under a clock 500 days ahead neither the first start nor the second deletes anyone.
    [Test]
    public async Task TheHostsOwnRetentionWaitsOverARestart()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path).Write(s => { s.InsertPlayer(new PlayerRecord("p1", "One", T0)); return 0; });
        for (int start = 0; start < 2; start++)
        {
            WebApplication app = ServerApp.Build(Array.Empty<string>(), b =>
            {
                b.WebHost.UseUrls("http://127.0.0.1:0");
                b.Configuration["Server:Database"] = db.Path;
                b.Configuration["Server:LeagueCloser"] = "false";
                b.Services.AddSingleton<TimeProvider>(new FakeClock(T0.AddDays(500).AddMinutes(start)));
            });
            await app.StartAsync();
            IStore store = app.Services.GetRequiredService<IStore>();
            var watch = Stopwatch.StartNew();
            while (store.Read(s => s.Clock()) is null && watch.Elapsed < TimeSpan.FromSeconds(20))
                await Task.Delay(20);
            Assert.That(store.Read(s => s.Clock())!.Value.Waits, Is.True, "the job looked at the clock");
            // Someone signs in meanwhile.
            store.Write(s => { s.InsertSession(new SessionRecord("t" + start, "p1", T0.AddDays(500), T0.AddDays(501), null)); s.InsertPlayer(new PlayerRecord("old" + start, "Old", T0)); return 0; });
            await Task.Delay(200);
            await app.StopAsync();
            await app.DisposeAsync();
        }
        Assert.That(SqliteStore.OpenAndMigrate(db.Path).Read(s => s.CountPlayers()), Is.EqualTo(3), "nobody is deleted");
    }

    // A wrong clock nobody looked at within the day is believed: it then costs a tenth of the accounts a day, with an alarm each day.
    [Test]
    public void OneRunDeletesATenthOfTheAccountsAtMost()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        store.Write(s =>
        {
            for (int i = 0; i < 200; i++)
                s.InsertPlayer(new PlayerRecord("p" + i, "Player " + i, T0));
            return 0;
        });
        var retention = new Retention(store, new FakeClock(T0.AddDays(500)));
        Assert.That(retention.Run(), Is.EqualTo(new Retention.Result(0, 20, 180)));
        Assert.That(retention.Run(), Is.EqualTo(new Retention.Result(0, 18, 162)));
        Assert.That((Retention.MostADay(0), Retention.MostADay(49), Retention.MostADay(60), Retention.MostADay(100_000)), Is.EqualTo((5, 5, 6, 10_000)));
    }

    // A week of five seasons ago, fought under a clock that stood in 2020 and closed once it was right: the league held now stays.
    [Test]
    public void AnOldWeekClosedLateTakesNoLeagueAway()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        DateTimeOffset now = Leagues.WeekStart(T0).AddDays(7 * Leagues.WeeksPerSeason * 4 + 1), past = new(2020, 3, 4, 0, 0, 0, TimeSpan.Zero);
        int season = Leagues.SeasonOf(now);
        Assert.That(season, Is.EqualTo(5));
        store.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("p1", "One", T0));
            s.SetLeague("p1", 4, season);
            LeagueService.Record(s, "p1", null, 0, past);
            return 0;
        });
        Assert.That(new LeagueService(store, new FakeClock(now)).CloseDue(), Is.EqualTo(1));
        Assert.That(store.Read(s => s.FindLeague("p1")), Is.EqualTo(((int, int)?)(4, season)));
        Assert.That(store.Read(s => LeagueService.LeagueFor(s, "p1", now)), Is.EqualTo(4));
    }

    // Two weeks closed early, one after the other: what is fought counts for the first open one.
    [Test]
    public void AFightPassesOverEveryWeekClosedEarly()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        DateTimeOffset week = Leagues.WeekStart(T0);
        store.Write(s => { s.CloseWeek(Leagues.WeekKey(week), T0); s.CloseWeek(Leagues.WeekKey(week.AddDays(7)), T0); return 0; });
        Assert.That(store.Read(s => LeagueService.WeekFor(s, T0.AddDays(2))), Is.EqualTo(week.AddDays(14)));
    }

    // SQLite opens a file it may not write without a word: the server called itself ready, and refused every save.
    [Test]
    public void AStartOnAFileItMayNotWriteIsRefused()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path).Fold();
        SqliteConnection.ClearAllPools();
        File.SetAttributes(db.Path, FileAttributes.ReadOnly);
        try
        {
            Assert.That(() => SqliteStore.OpenAndMigrate(db.Path), Throws.InstanceOf<StoreStartException>().With.Message.Contains("cannot be written")
                .And.Message.Contains("-wal"));
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            // On Linux SQLite makes the two files beside it with the database's own rights, and they stay read-only when it no longer is.
            foreach (string file in new[] { db.Path, db.Path + "-wal", db.Path + "-shm" })
                if (File.Exists(file))
                    File.SetAttributes(file, FileAttributes.Normal);
        }
        Assert.That(() => SqliteStore.OpenAndMigrate(db.Path), Throws.Nothing);
    }

    // Held by another program so that not even a reader comes in: the look at the file meets it first.
    [Test]
    public void AStartOnAFileHeldByAnotherSaysSo()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path).Fold();
        SqliteConnection.ClearAllPools();
        using var other = new SqliteConnection($"Data Source={db.Path};Pooling=False");
        other.Open();
        foreach (string sql in new[] { "PRAGMA locking_mode=EXCLUSIVE;", "BEGIN EXCLUSIVE;" })
        {
            using SqliteCommand command = other.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
        Exception? e = Assert.Catch(() => SqliteStore.OpenAndMigrate(db.Path, TimeSpan.FromSeconds(1)));
        Assert.That(e, Is.InstanceOf<StoreStartException>().With.Message.Contains("locked"));
        Assert.That(ServerApp.StartTrouble(e!), Is.EqualTo(e!.Message));
    }

    // A backup whose migration fails half way: the command says so and ends with 1, not with a stack.
    [Test]
    public void ARestoreThatCannotBeMigratedSaysSo()
    {
        using var db = new TempDatabase();
        string old = db.Path + ".old";
        new SqliteStore(old).MigrateTo(4);
        using (var connection = new SqliteConnection($"Data Source={old};Pooling=False"))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "CREATE VIEW saves AS SELECT 1;";
            command.ExecuteNonQuery();
        }
        var said = new StringWriter();
        Assert.That(Admin.Run(["restore", old, "--create"], said, db.Path), Is.EqualTo(1), said.ToString());
        Assert.That(said.ToString(), Does.Contain("failed:"));
    }

    // The watch's own words, run in bash against a made-up server: a job that fails at every start alarms at every start.
    [Test]
    public void TheWatchTellsANewStartFromTheOldOne()
    {
        string? bash = new[] { "/bin/bash", "/usr/bin/bash", @"C:\Program Files\Git\bin\bash.exe" }.FirstOrDefault(File.Exists);
        if (bash is null)
            Assert.Ignore("no bash here");
        string folder = Directory.CreateTempSubdirectory("arena-watch").FullName;
        try
        {
            string stubs = Path.Combine(folder, "stubs");
            Directory.CreateDirectory(stubs);
            Stub("curl", "case \"$*\" in *metricz*) cat \"$FAKE\";; esac");
            Stub("df", "printf 'Use%%\\n10%%\\n'");
            Stub("timedatectl", "echo yes");
            bool Alarms(int jobs, int started)
            {
                string metrics = Path.Combine(folder, "metrics.json");
                File.WriteAllText(metrics, $"{{\"job_failures\":{jobs},\"storage_full\":0,\"started\":{started},\"database_mb\":1.5}}");
                string U(string path) => path.Replace('\\', '/');
                string watch = Path.Combine(DeployFilesTests.Deploy(), "arena-watch.sh");
                var run = new ProcessStartInfo(bash!) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                run.ArgumentList.Add("-c");
                run.ArgumentList.Add($"cd '{U(folder)}'; PATH=\"$PWD/stubs:$PATH\" FAKE='{U(metrics)}' STATE='{U(folder)}/state' DATA=. BACKUPS=. bash '{U(watch)}'");
                using Process process = Process.Start(run)!;
                string said = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                return said.Contains("a job (retention or the league closer) failed", StringComparison.Ordinal);
            }
            Assert.That(Alarms(0, 100), Is.False);
            Assert.That(Alarms(1, 100), Is.True, "it rose");
            Assert.That(Alarms(1, 100), Is.False, "still the same one");
            Assert.That(Alarms(1, 200), Is.True, "a new process, and its first turn failed too");
            Assert.That(Alarms(0, 300), Is.False);

            void Stub(string name, string body)
            {
                string file = Path.Combine(stubs, name);
                File.WriteAllText(file, "#!/usr/bin/env bash\n" + body + "\n");
                if (!OperatingSystem.IsWindows())
                    File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
