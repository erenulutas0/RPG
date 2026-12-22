using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Operations (docs/73 task 13): logs, metrics, backup and restore, retention, the admin commands.
public sealed class OperationsTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private sealed class Capture : ILoggerProvider
    {
        public readonly List<string> Lines = new();
        public ILogger CreateLogger(string category) => new Logger(this, category);
        public void Dispose() { }

        private sealed class Logger : ILogger
        {
            private readonly Capture _owner;
            private readonly string _category;
            public Logger(Capture owner, string category) { _owner = owner; _category = category; }
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel level) => true;
            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? e, Func<TState, Exception?, string> format)
            {
                lock (_owner.Lines)
                    _owner.Lines.Add($"{_category}: {format(state, e)}");
            }
        }
    }

    private static FightRequest Request(OfferRecord offer) => new()
    {
        offerId = offer.OfferId, opponentId = offer.Opponents.Except(offer.Fought).First(), build = DefenceTicketTests.Vanguard(),
        rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
    };

    // One line per request with the route's template, never an id, a token, a secret or an address.
    [Test]
    public async Task RequestLogsCarryNothingPersonal()
    {
        var capture = new Capture();
        await using TestHost host = await TestHost.Start("Production", b => b.Logging.AddProvider(capture));
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = DefenceTicketTests.Vanguard() }));
        FightService fights = host.App.Services.GetRequiredService<FightService>();
        FightReply fight = fights.Fight(account.playerId, Request(fights.Offer(account.playerId, false).offer!), "log-1").Reply!;
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/fights/" + fight.fightId, session.token));
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/fights/no-such-fight", session.token));

        List<string> requests;
        lock (capture.Lines)
            requests = capture.Lines.Where(l => l.StartsWith("Cryptforge.Requests", StringComparison.Ordinal)).ToList();
        string all;
        lock (capture.Lines)
            all = string.Join("\n", capture.Lines);
        Assert.That(requests, Has.Count.GreaterThanOrEqualTo(5));
        Assert.That(all, Does.Contain("GET /v1/arena/fights/{fightId} 200"));
        Assert.That(all, Does.Contain("GET /v1/arena/fights/{fightId} 404"));
        Assert.That(all, Does.Contain("POST /v1/accounts 201"));
        foreach (string secret in new[] { account.playerId, account.secret, session.token, fight.fightId, "no-such-fight", "127.0.0.1" })
            Assert.That(all, Does.Not.Contain(secret));
    }

    [Test]
    public async Task MetricsAnswerOnlyTheMachineItself()
    {
        await using TestHost host = await TestHost.Start();
        await host.Client.GetAsync("/healthz");
        // Task 19: /metricz is gone from the public port and answers on its own loopback port.
        Assert.That((await host.Client.GetAsync("/metricz")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        HttpResponseMessage response = await host.Metrics.GetAsync("/metricz");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Dictionary<string, double> metrics = (await response.Content.ReadFromJsonAsync<Dictionary<string, double>>())!;
        Assert.That(metrics.Keys, Is.SupersetOf(new[] { "requests", "fights", "accounts_created", "errors", "rate_limited", "busy", "p50_ms", "p95_ms" }));
        Assert.That(metrics["requests"], Is.GreaterThan(0));
    }

    // A backup taken while the server writes is consistent; restoring it gives back exactly that state.
    [Test]
    public async Task ABackupRestoresExactly()
    {
        await using TestHost host = await TestHost.Start();
        for (int i = 0; i < 5; i++)
            await AccountTests.CreateAccount(host.Client);
        using var folder = new TempDatabase();
        string backup = Path.Combine(Path.GetDirectoryName(folder.Path)!, "backup.db");
        var output = new StringWriter();
        Task writing = Task.Run(async () =>
        {
            for (int i = 0; i < 20; i++)
                await AccountTests.CreateAccount(host.Client);
        });
        Assert.That(Admin.Run(new[] { "backup", backup }, output, host.Database.Path), Is.EqualTo(0), output.ToString());
        await writing;
        Assert.That(output.ToString(), Does.Contain("integrity ok"));

        long inBackup = SqliteStore.OpenAndMigrate(backup).Read(s => s.CountPlayers());
        Assert.That(inBackup, Is.InRange(5, 25));
        string target = folder.Path;
        SqliteStore.OpenAndMigrate(target).Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("p-old", "Old", host.Clock.GetUtcNow()));
            return 0;
        });
        var restore = new StringWriter();
        Assert.That(Admin.Run(new[] { "restore", backup }, restore, target), Is.EqualTo(0), restore.ToString());
        SqliteStore restored = SqliteStore.OpenAndMigrate(target);
        Assert.That(restored.Read(s => s.CountPlayers()), Is.EqualTo(inBackup));
        Assert.That(restored.Read(s => s.FindPlayer("p-old")), Is.Null, "the restore replaced the database");
        Assert.That(File.Exists(target + ".before-restore"), Is.True, "the old database is kept beside it");

        File.WriteAllBytes(backup, new byte[] { 1, 2, 3 });
        Assert.That(Admin.Run(new[] { "restore", backup }, new StringWriter(), target), Is.EqualTo(1), "a broken backup is refused");
        Assert.That(SqliteStore.OpenAndMigrate(target).Read(s => s.CountPlayers()), Is.EqualTo(inBackup), "and nothing was replaced");
    }

    [Test]
    public async Task RetentionKeepsNinetyDaysAndRemovesDeadAccounts()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false");
        IStore store = host.App.Services.GetRequiredService<IStore>();
        FightService fights = host.App.Services.GetRequiredService<FightService>();
        CreateAccountReply player = await AccountTests.CreateAccount(host.Client);
        CreateAccountReply unused = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, player);
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = DefenceTicketTests.Vanguard() }));
        string old = fights.Fight(player.playerId, Request(fights.Offer(player.playerId, false).offer!), "old").Reply!.fightId;

        host.Clock.Advance(TimeSpan.FromDays(60));
        string recent = fights.Fight(player.playerId, Request(fights.Offer(player.playerId, false).offer!), "recent").Reply!.fightId;
        host.Clock.Advance(TimeSpan.FromDays(31));
        await AccountTests.SignIn(host.Client, player);

        Retention.Result result = host.App.Services.GetRequiredService<Retention>().Run();
        Assert.That(result, Is.EqualTo(new Retention.Result(1, 1)));
        Assert.That(store.Read(s => (s.FindFight(old), s.FindMatch(old))), Is.EqualTo(((FightRecord?)null, (MatchRecord?)null)));
        Assert.That(store.Read(s => s.FindFight(recent)), Is.Not.Null);
        Assert.That(store.Read(s => s.FindPlayer(unused.playerId)), Is.Null, "never played, 91 days old");
        Assert.That(store.Read(s => s.FindPlayer(player.playerId)), Is.Not.Null);

        // 400 days without a sign-in: the account goes too.
        host.Clock.Advance(TimeSpan.FromDays(401));
        Assert.That(host.App.Services.GetRequiredService<Retention>().Run().Accounts, Is.EqualTo(1));
        Assert.That(store.Read(s => s.CountPlayers()), Is.EqualTo(0));
    }

    // Every command of the runbook, run once.
    [Test]
    public async Task EveryAdminCommandRuns()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false");
        FightService fights = host.App.Services.GetRequiredService<FightService>();
        CreateAccountReply a = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, a);
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = DefenceTicketTests.Vanguard() }));
        string fightId = fights.Fight(a.playerId, Request(fights.Offer(a.playerId, false).offer!), "admin").Reply!.fightId;
        string db = host.Database.Path;

        string Run(int expected, params string[] args)
        {
            var output = new StringWriter();
            Assert.That(Admin.Run(args, output, db, host.Clock), Is.EqualTo(expected), string.Join(" ", args) + ": " + output);
            return output.ToString();
        }

        Assert.That(Run(0, "replay", fightId), Does.Contain(": same"));
        Assert.That(Run(1, "replay", "no-such-fight"), Does.Contain("no such fight"));
        Assert.That(Run(0, "abuse-report", "7"), Does.Contain("abuse report: 0 fights"));
        Assert.That(Run(0, "season"), Does.Contain("season 1, week 1 of 4"));
        Assert.That(Run(0, "stats"), Does.Contain("1 players").And.Contain("1 fights"));
        Assert.That(Run(0, "retention"), Does.Contain("retention: 0 fights and 0 accounts removed"));
        string backup = Path.Combine(Path.GetDirectoryName(db)!, "copy.db");
        Assert.That(Run(0, "backup", backup), Does.Contain("integrity ok"));
        Assert.That(Run(0, "find-player", a.displayName), Does.Contain(a.playerId));
        Assert.That(Run(0, "show-player", a.playerId), Does.Contain(a.displayName));
        Assert.That(Run(0, "delete-player", a.playerId), Does.Contain("deleted"));
        Assert.That(Run(1, "delete-player", a.playerId), Does.Contain("no such player"));
        Assert.That(Run(2), Does.Contain("admin backup"));
        Assert.That(Run(2, "nonsense"), Does.Contain("admin backup"));
    }
}
