using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 17 (docs/73 section 5): what the lead's review of the first list found, each with a test that failed before.
public sealed class ReviewTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    internal sealed class Capture : ILoggerProvider
    {
        public readonly List<string> Lines = new();
        public ILogger CreateLogger(string category) => new Logger(this, category);
        public void Dispose() { }

        public string All()
        {
            lock (Lines)
                return string.Join("\n", Lines);
        }

        private sealed class Logger : ILogger
        {
            private readonly Capture _owner;
            private readonly string _category;
            public Logger(Capture owner, string category) { _owner = owner; _category = category; }
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel level) => true;
            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? e, Func<TState, Exception?, string> format)
            {
                // What a console provider would print: the message and, when one is passed, the exception whole.
                lock (_owner.Lines)
                    _owner.Lines.Add($"{_category}: {format(state, e)}{(e is null ? "" : " | " + e)}");
            }
        }
    }

    private static async Task<Dictionary<string, double>> Metrics(TestHost host) =>
        (await host.Metrics.GetFromJsonAsync<Dictionary<string, double>>("/metricz"))!;

    // (a) The request log and the counters sat inside the error middleware: a 503 "busy" or a 500 was neither logged
    // nor counted, so /metricz's "busy" was always 0.
    [Test]
    public async Task ABusyAnswerIsLoggedAndCounted()
    {
        var capture = new Capture();
        await using TestHost host = await TestHost.Start("Development", b => b.Logging.AddProvider(capture));
        double busyBefore = (await Metrics(host))["busy"];
        using (var holder = new SqliteConnection($"Data Source={host.Database.Path};Pooling=False"))
        {
            holder.Open();
            using SqliteCommand begin = holder.CreateCommand();
            begin.CommandText = "BEGIN IMMEDIATE;";
            begin.ExecuteNonQuery();
            HttpResponseMessage busy = await host.Client.PostAsync("/v1/dev/store-probe", null);
            Assert.That(busy.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        }
        Assert.That(capture.All(), Does.Contain("POST /v1/dev/store-probe 503"));
        Assert.That((await Metrics(host))["busy"], Is.GreaterThan(busyBefore));
    }

    // (a) An unhandled exception leaves a line with its type and stack - never its message, which may hold data.
    [Test]
    public async Task AFailureIsLoggedByTypeAndStackNeverItsData()
    {
        var capture = new Capture();
        await using TestHost host = await TestHost.Start("Development", b => b.Logging.AddProvider(capture));
        HttpResponseMessage failed = await host.Client.PostAsync("/v1/dev/fail", null);
        Assert.That(failed.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
        string all = capture.All();
        Assert.That(all, Does.Contain("POST /v1/dev/fail 500"));
        Assert.That(all, Does.Contain("InvalidOperationException"));
        Assert.That(all, Does.Contain(" at "), "the stack");
        Assert.That(all, Does.Not.Contain(ServerApp.DevFailureData));
    }

    // A store whose reads fail with a disk error a given number of times (as a full or failing disk would).
    internal sealed class FlakyStore : IStore
    {
        private readonly IStore _inner;
        private int _failures;
        public FlakyStore(IStore inner, int failures)
        {
            _inner = inner;
            _failures = failures;
        }
        public int Calls;

        public T Read<T>(Func<IStoreSession, T> work)
        {
            Interlocked.Increment(ref Calls);
            if (Interlocked.Decrement(ref _failures) >= 0)
                throw new IOException("disk I/O error (test)");
            return _inner.Read(work);
        }

        public T Write<T>(Func<IStoreSession, T> work) => _inner.Write(work);
    }

    // (b) LeagueCloser and RetentionJob caught only StoreBusyException: a disk error in either stopped the whole host.
    // They must log, count and try again.
    [Test]
    public async Task ABackgroundJobsFailureIsLoggedCountedAndRetried()
    {
        var capture = new Capture();
        FlakyStore? flaky = null;
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Logging.AddProvider(capture);
            b.Configuration["Server:JobRetrySeconds"] = "1";
            b.Services.AddSingleton<IStore>(services =>
                flaky = new FlakyStore(Cryptforge.Server.Host.Storage.SqliteStore.OpenAndMigrate(
                    services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["Server:Database"]!), failures: 2));
        });
        HttpResponseMessage health = await host.Client.GetAsync("/healthz");
        Assert.That(health.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the host still runs");
        for (int i = 0; i < 50 && flaky!.Calls < 3; i++)
            await Task.Delay(100);
        Assert.That(flaky!.Calls, Is.GreaterThanOrEqualTo(3), "tried again after the failures");
        string all = capture.All();
        Assert.That(all, Does.Contain("league closer failed: System.IO.IOException"));
        Assert.That(all, Does.Not.Contain("disk I/O error (test)"), "the type and stack, not the message");
        Assert.That((await Metrics(host))["job_failures"], Is.GreaterThanOrEqualTo(2));
    }

    // (c) FightService.Fight checked the rules and the build before the key, so a fight whose answer was lost across a
    // server update was answered update_required and the client forgot it. The key comes first.
    [Test]
    public async Task AFightMadeBeforeAnUpdateIsStillAnsweredByItsKey()
    {
        await using TestHost host = await LeagueTests.Host();
        List<string> players = LeagueTests.Players(host, 2, "k");
        FightService fights = host.App.Services.GetRequiredService<FightService>();
        OfferRecord offer = fights.Offer(players[0], refresh: false).offer!;
        var request = new FightRequest
        {
            offerId = offer.OfferId, opponentId = offer.Opponents[0], build = DefenceTicketTests.Vanguard(),
            rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
        };
        FightReply made = fights.Fight(players[0], request, "key-across-update").Reply!;

        // The same request as the phone stored it under the rules before an update: the server's rules are now other.
        var before = new FightRequest
        {
            offerId = request.offerId, opponentId = request.opponentId, build = request.build,
            rulesVersion = CoreIdentity.RulesVersion - 1, rulesHash = "0000000000000000",
        };
        IStore store = host.App.Services.GetRequiredService<IStore>();
        store.Write(s =>
        {
            s.InsertFightKey(new FightKeyRecord(players[0], "key-before-update", FightService.RequestHash(before), made.fightId, host.Clock.GetUtcNow()));
            return 0;
        });
        FightService.Outcome resent = fights.Fight(players[0], before, "key-before-update");
        Assert.That(resent.ErrorCode, Is.Null, resent.Message);
        Assert.That(resent.Reply!.fightId, Is.EqualTo(made.fightId));
        // A new key under the old rules is still refused.
        Assert.That(fights.Fight(players[0], before, "a-new-key").ErrorCode, Is.EqualTo(ErrorCodes.UpdateRequired));
    }

    private static void AddPlayers(string database, int count)
    {
        var store = Cryptforge.Server.Host.Storage.SqliteStore.OpenAndMigrate(database);
        store.Write(s =>
        {
            for (int i = 0; i < count; i++)
                s.InsertPlayer(new PlayerRecord("p" + i.ToString("D32", System.Globalization.CultureInfo.InvariantCulture), "Player " + i,
                    DateTimeOffset.UnixEpoch));
            return 0;
        });
    }

    private static long Players(string database)
    {
        using var connection = new SqliteConnection($"Data Source={database};Mode=ReadOnly;Pooling=False");
        connection.Open();
        using SqliteCommand count = connection.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM players";
        return (long)count.ExecuteScalar()!;
    }

    // (d) admin restore kept the replaced database without its WAL: after a crash (rows still in the -wal file) the
    // .before-restore copy held 0 of 50 players.
    [Test]
    public void TheReplacedDatabaseIsKeptWithWhatItsWalHeld()
    {
        using var live = new TempDatabase();
        using var crashed = new TempDatabase();
        using var backup = new TempDatabase();
        AddPlayers(backup.Path, 3);
        SqliteConnection.ClearAllPools();
        AddPlayers(live.Path, 50);
        // A crash image: the files as a killed server leaves them, its rows still in the -wal file.
        File.Copy(live.Path, crashed.Path);
        File.Copy(live.Path + "-wal", crashed.Path + "-wal");
        SqliteConnection.ClearAllPools();

        Assert.That(Admin.Run(new[] { "restore", backup.Path }, TextWriter.Null, crashed.Path), Is.EqualTo(0));
        SqliteConnection.ClearAllPools();
        Assert.That(Players(crashed.Path), Is.EqualTo(3));
        Assert.That(Players(crashed.Path + ".before-restore"), Is.EqualTo(50));
    }

    // (d) A mistyped database path made an empty database and reported success - for a backup, over a good one.
    [Test]
    public void AMistypedDatabasePathFailsAndTouchesNothing()
    {
        using var live = new TempDatabase();
        using var backup = new TempDatabase();
        AddPlayers(live.Path, 50);
        Assert.That(Admin.Run(new[] { "backup", backup.Path }, TextWriter.Null, live.Path), Is.EqualTo(0));
        SqliteConnection.ClearAllPools();
        string mistyped = live.Path + "x";
        var output = new StringWriter();
        Assert.That(Admin.Run(new[] { "backup", backup.Path }, output, mistyped), Is.EqualTo(1));
        Assert.That(output.ToString(), Does.Contain("no database"));
        Assert.That(File.Exists(mistyped), Is.False);
        Assert.That(Players(backup.Path), Is.EqualTo(50), "the good backup stays");
        foreach (string command in new[] { "stats", "retention", "season", "abuse-report" })
        {
            Assert.That(Admin.Run(new[] { command }, TextWriter.Null, mistyped), Is.EqualTo(1), command);
            Assert.That(File.Exists(mistyped), Is.False, command);
        }
    }

    // (g) GET /v1/arena/fights returned every fight of 90 days at once: now pages of 50 with a cursor; the export stays whole.
    [Test]
    public async Task FightHistoryComesInPagesOfFifty()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        IStore store = host.App.Services.GetRequiredService<IStore>();
        DateTimeOffset start = host.Clock.GetUtcNow().AddDays(-30);
        store.Write(s =>
        {
            // 120 fights, three to a second, so the order's tie-break is exercised.
            for (int i = 0; i < 120; i++)
                s.InsertFight(new FightRecord("f" + i.ToString("x32", System.Globalization.CultureInfo.InvariantCulture), account.playerId,
                    null, start.AddSeconds(i / 3), true, i % 2));
            return 0;
        });
        var seen = new List<string>();
        string cursor = "";
        int pages = 0;
        do
        {
            string path = "/v1/arena/fights" + (cursor.Length == 0 ? "" : "?cursor=" + Uri.EscapeDataString(cursor));
            HttpResponseMessage response = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, path, session.token));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            FightHistoryReply page = (await response.Content.ReadFromJsonAsync<FightHistoryReply>(Json))!;
            Assert.That(page.fights.Length, Is.LessThanOrEqualTo(50));
            seen.AddRange(page.fights.Select(f => f.fightId));
            cursor = page.nextCursor;
            pages++;
        }
        while (cursor.Length > 0 && pages < 10);
        Assert.That(pages, Is.EqualTo(3));
        IReadOnlyList<FightListItem> whole = store.Read(s => s.ListFights(account.playerId));
        Assert.That(seen, Is.EqualTo(whole.Select(f => f.FightId)), "every fight once, newest first");

        HttpResponseMessage export = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account/export", session.token));
        Assert.That((await export.Content.ReadFromJsonAsync<AccountExport>(Json))!.fights, Has.Length.EqualTo(120));
        HttpResponseMessage bad = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/fights?cursor=not-a-cursor", session.token));
        Assert.That(bad.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}
