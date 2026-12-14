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
        (await host.Client.GetFromJsonAsync<Dictionary<string, double>>("/metricz"))!;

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
}
