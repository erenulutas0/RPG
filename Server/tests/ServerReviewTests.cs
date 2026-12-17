using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Cryptforge.Server.Client;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Drill;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Cryptforge.Server.Soak;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 42 (docs/73 section 7.1): the review points on the server's second and third lists, each with a test that failed
// before its fix.
public sealed class ServerReviewTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    private const string CodeA = FakePlayGamesVerifier.Prefix + "pg-a";
    private const string CodeB = FakePlayGamesVerifier.Prefix + "pg-b";

    private sealed class TextJson : IJson
    {
        public string Write<T>(T value) => JsonSerializer.Serialize(value, Json);
        public T Read<T>(string text) => JsonSerializer.Deserialize<T>(text, Json)!;
    }

    private sealed class Phone : IClientStore
    {
        public StoredAccount? Account;
        private PendingFight? _pending;
        public StoredAccount LoadAccount() => Account!;
        public void SaveAccount(StoredAccount account) => Account = account;
        public PendingFight LoadPendingFight() => _pending!;
        public void SavePendingFight(PendingFight pending) => _pending = pending;
        public void ClearPendingFight() => _pending = null;
    }

    private sealed class HostClock : IClock
    {
        private readonly FakeClock _clock;
        public HostClock(FakeClock clock) => _clock = clock;
        public DateTimeOffset UtcNow => _clock.GetUtcNow();
        public Task Delay(TimeSpan delay, CancellationToken cancellation) => Task.CompletedTask;
    }

    // Counts the requests to one path, and loses the answer of the first of them after the server handled it.
    private sealed class LosesTheFirstAnswer : ITransport
    {
        private readonly ITransport _inner;
        private readonly string _path;
        public int Sent;
        public LosesTheFirstAnswer(ITransport inner, string path)
        {
            _inner = inner;
            _path = path;
        }

        public async Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            TransportResponse response = await _inner.Send(request, cancellation);
            if (request.Path == _path && ++Sent == 1)
                throw new TransportException("the answer was lost");
            return response;
        }
    }

    private static Task<TestHost> PlayGamesHost() => TestHost.Start("Production", b =>
    {
        b.Configuration["Server:FakePlayGames"] = "true";
        b.Configuration["Server:LeagueCloser"] = "false";
    });

    private static ArenaClient Client(TestHost host, Phone phone, Func<CancellationToken, Task<string>>? codes = null, ITransport? transport = null) =>
        new(transport ?? new HttpClientTransport(host.Client), new TextJson(), new HostClock(host.Clock), phone, new ClientOptions { PlayGamesCode = codes });

    // A phone whose account signs in by Play Games (found on a new phone with CodeA).
    private static async Task<(Phone old, Phone fresh)> PlayGamesPhone(TestHost host)
    {
        var old = new Phone();
        ArenaClient first = Client(host, old);
        Assert.That((await first.CreateAccount()).IsOk);
        Assert.That((await first.LinkPlayGames(CodeA)).IsOk);
        var fresh = new Phone();
        ArenaClient second = Client(host, fresh);
        AccountCheck found = await second.CheckAccount(CodeA);
        Assert.That(found.State, Is.EqualTo(AccountState.PlayGamesAccountFound));
        second.UsePlayGamesAccount(found);
        Assert.That(fresh.Account!.playGames, Is.True);
        return (old, fresh);
    }

    // (a) The reviewer's probe: a living account that signs in by Play Games read Lost when the plugin gave no code - the
    // game would have offered a new account over it. Lost now needs a 401 to a fresh code.
    [Test]
    public async Task APlayGamesAccountWithNoCodeIsNotLost()
    {
        await using TestHost host = await PlayGamesHost();
        (Phone old, Phone fresh) = await PlayGamesPhone(host);

        AccountCheck noPlugin = await Client(host, fresh).CheckAccount();
        Assert.That(noPlugin.State, Is.EqualTo(AccountState.PlayGamesNeeded), "the plugin gave no code: nothing is known yet");
        AccountCheck emptyCode = await Client(host, fresh, _ => Task.FromResult("")).CheckAccount();
        Assert.That(emptyCode.State, Is.EqualTo(AccountState.PlayGamesNeeded));
        Assert.That(fresh.Account!.playerId, Is.EqualTo(old.Account!.playerId), "the stored account is untouched");
        Assert.That((await Client(host, fresh, _ => Task.FromResult(CodeA)).CheckAccount()).State, Is.EqualTo(AccountState.SignedIn));

        // Gone from the server: a fresh code is refused (401), and only that reads Lost.
        Assert.That(Admin.Run(new[] { "delete-player", old.Account.playerId }, new StringWriter(), host.Database.Path), Is.EqualTo(0));
        Assert.That((await Client(host, fresh, _ => Task.FromResult(CodeA)).CheckAccount()).State, Is.EqualTo(AccountState.Lost));
        Assert.That((await Client(host, fresh).CheckAccount()).State, Is.EqualTo(AccountState.PlayGamesNeeded), "without a code it is still unknown");
    }

    // (b) Switching to the account Play Games is linked to overwrote this phone's account for good; it is now kept, and the
    // game can go back to it.
    [Test]
    public async Task TheReplacedAccountIsKeptAndThePlayerCanGoBack()
    {
        await using TestHost host = await PlayGamesHost();
        var otherPhone = new Phone();
        ArenaClient other = Client(host, otherPhone);
        Assert.That((await other.CreateAccount()).IsOk);
        Assert.That((await other.LinkPlayGames(CodeB)).IsOk);

        var mine = new Phone();
        ArenaClient me = Client(host, mine, _ => Task.FromResult(CodeB));
        Assert.That((await me.CreateAccount()).IsOk);
        string myId = mine.Account!.playerId, mySecret = mine.Account.secret;
        AccountCheck wrong = await me.CheckAccount(CodeB);
        Assert.That(wrong.State, Is.EqualTo(AccountState.OtherAccount));
        me.UsePlayGamesAccount(wrong);
        Assert.That(mine.Account!.playerId, Is.EqualTo(otherPhone.Account!.playerId));
        Assert.That((mine.Account.previousPlayerId, mine.Account.previousSecret), Is.EqualTo((myId, mySecret)), "the replaced account is kept");
        Assert.That((await me.Account()).Value.playerId, Is.EqualTo(otherPhone.Account.playerId));

        Assert.That(me.UsePreviousAccount(), Is.True);
        Assert.That((mine.Account!.playerId, mine.Account.secret, mine.Account.playGames), Is.EqualTo((myId, mySecret, false)));
        Assert.That(mine.Account.previousPlayerId, Is.Empty);
        CallResult<AccountReply> back = await me.Account();
        Assert.That(back.IsOk && back.Value.playerId == myId, Is.True, "this phone signs in as its own account again");
        Assert.That(me.UsePreviousAccount(), Is.False, "nothing left to go back to");
    }

    // (c) A Play Games code works once: LinkPlayGames resent it after a lost answer.
    [Test]
    public async Task LinkingSendsItsSingleUseCodeOnce()
    {
        await using TestHost host = await PlayGamesHost();
        var phone = new Phone();
        var network = new LosesTheFirstAnswer(new HttpClientTransport(host.Client), "/v1/account/play-games");
        ArenaClient client = Client(host, phone, transport: network);
        Assert.That((await client.CreateAccount()).IsOk);
        CallResult<AccountReply> linked = await client.LinkPlayGames(CodeA);
        Assert.That(network.Sent, Is.EqualTo(1), "the code is never resent");
        Assert.That(linked.Outcome, Is.EqualTo(CallOutcome.Offline), "a lost answer reads Offline; the game asks the plugin for a new code");
    }

    // (d) A metrics port equal to a public one would serve /metricz on the public address (or fail to bind); the start
    // refuses it.
    [Test]
    public void AMetricsPortOnAPublicPortStopsTheStart()
    {
        using var db = new TempDatabase();
        int port = FreePort();
        InvalidOperationException? refused = Assert.Throws<InvalidOperationException>(() => ServerApp.Build(Array.Empty<string>(), b =>
        {
            b.WebHost.UseUrls($"http://127.0.0.1:{port}");
            b.Configuration["Server:Database"] = db.Path;
            b.Configuration["Server:MetricsPort"] = port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }));
        Assert.That(refused!.Message, Does.Contain("Server:MetricsPort"));
        // Kestrel's default public address is port 5000.
        Assert.Throws<InvalidOperationException>(() => ServerApp.Build(Array.Empty<string>(), b =>
        {
            b.Configuration["Server:Database"] = db.Path;
            b.Configuration["Server:MetricsPort"] = "5000";
        }));
    }

    // (d) A metrics port asked for but not bound (an explicit Kestrel endpoint overrides the urls, or the setting is not a
    // port) left /metricz off without a word; the start now warns.
    [Test]
    public async Task AMetricsPortAskedForButNotBoundIsWarned()
    {
        using var db = new TempDatabase();
        int publicPort = FreePort(), metricsPort = FreePort();
        var capture = new ReviewTests.Capture();
        WebApplication app = ServerApp.Build(Array.Empty<string>(), b =>
        {
            b.Configuration["Server:Database"] = db.Path;
            b.Configuration["Server:RetentionJob"] = "false";
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Configuration["Server:MetricsPort"] = metricsPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            b.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, publicPort));
            b.Logging.AddProvider(capture);
        });
        await app.StartAsync();
        try
        {
            Assert.That(capture.All(), Does.Contain("Server:MetricsPort " + metricsPort).And.Contain("not bound"));
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }

        var notAPort = new ReviewTests.Capture();
        WebApplication other = ServerApp.Build(Array.Empty<string>(), b =>
        {
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Configuration["Server:Database"] = db.Path;
            b.Configuration["Server:RetentionJob"] = "false";
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Configuration["Server:MetricsPort"] = "metrics";
            b.Logging.AddProvider(notAPort);
        });
        await other.StartAsync();
        try
        {
            Assert.That(notAPort.All(), Does.Contain("Server:MetricsPort").And.Contain("not a port"));
        }
        finally
        {
            await other.StopAsync();
            await other.DisposeAsync();
        }
    }

    // (e) admin restore to a path with no database made one there and reported success: a mistyped --db was a new,
    // silent database. It now says so and needs --create.
    [Test]
    public void ARestoreToAMissingDatabaseSaysSoAndNeedsCreate()
    {
        using var live = new TempDatabase();
        SqliteStore.OpenAndMigrate(live.Path).Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("p-kept", "Kept", DateTimeOffset.UtcNow));
            return 0;
        });
        string folder = Path.GetDirectoryName(live.Path)!;
        string backup = Path.Combine(folder, "backup.db");
        Assert.That(Admin.Run(new[] { "backup", backup }, new StringWriter(), live.Path), Is.EqualTo(0));
        string missing = Path.Combine(folder, "mistyped", "arena.db");

        var output = new StringWriter();
        Assert.That(Admin.Run(new[] { "restore", backup }, output, missing), Is.EqualTo(1));
        Assert.That(output.ToString(), Does.Contain("no database at " + missing).And.Contain("--create"));
        Assert.That(File.Exists(missing), Is.False, "nothing was made");
        string beside = Path.Combine(folder, "arena-typo.db");
        Assert.That(Admin.Run(new[] { "restore", backup }, new StringWriter(), beside), Is.EqualTo(1), "a folder that exists, a file that does not");
        Assert.That(File.Exists(beside), Is.False);

        var created = new StringWriter();
        Assert.That(Admin.Run(new[] { "restore", backup, "--create" }, created, missing), Is.EqualTo(0), created.ToString());
        Assert.That(SqliteStore.OpenAndMigrate(missing).Read(s => s.FindPlayer("p-kept")), Is.Not.Null);
        SqliteConnection.ClearAllPools();
    }

    // (f) The drill's "hard" stop is StopAsync with its wait cancelled, inside the process: connections are cut, but the
    // process lives on. Its report says so, and names the test that kills a real process.
    [Test]
    public void TheDrillCallsItsHardStopWhatItIs()
    {
        var report = new DrillRun.Report(true, 1, 1, 1, 0, 0, 0, 0, false, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, "same", "none", true, 0, 0, 1, 0);
        string text = DrillRun.Markdown(report);
        Assert.That(text, Does.Contain("not a process kill").And.Contain("StoreTests.AKilledProcessLeavesNoHalfWrittenFight"));
        Assert.That(text, Does.Not.Contain("hard (connections cut, nothing waited for)"));
    }

    private static async Task<HttpStatusCode> Post(TestHost host, string path, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        if (path == "/v1/sessions")
            request.Content = JsonContent.Create(new SessionRequest { playerId = "p", secret = "s" }, options: Json);
        return (await host.Client.SendAsync(request)).StatusCode;
    }

    // (g) T36: account creation counts an IPv6 caller by its /48 (a filler holds 65,536 /64s in one); requests and
    // sessions still count the /64, so a household's network is not one caller for everything.
    [Test]
    public async Task AccountCreationCountsAnIPv6Slash48AndSessionsASlash64()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:Limits:AccountsPerAddressPerHour"] = "2";
            b.Configuration["Server:Limits:AccountsPerNetworkPerHour"] = "2";
            b.Configuration["Server:Limits:SessionsPerAddress"] = "2";
            b.Configuration["Server:TrustedProxies"] = "127.0.0.1";
        });
        Assert.That(await Post(host, "/v1/accounts", "2001:db8:1:2::1"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await Post(host, "/v1/accounts", "2001:db8:1:3::1"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await Post(host, "/v1/accounts", "2001:db8:1:4::1"), Is.EqualTo(HttpStatusCode.TooManyRequests), "the same /48");
        Assert.That(await Post(host, "/v1/accounts", "2001:db8:2:4::1"), Is.EqualTo(HttpStatusCode.Created), "another /48");
        Assert.That(await Post(host, "/v1/accounts", "198.51.100.1"), Is.EqualTo(HttpStatusCode.Created), "IPv4 is the address");

        foreach (string hop in new[] { "2001:db8:5:1::1", "2001:db8:5:2::1", "2001:db8:5:3::1", "2001:db8:5:4::1" })
            Assert.That(await Post(host, "/v1/sessions", hop), Is.EqualTo(HttpStatusCode.Unauthorized), "sessions: each /64 its own caller");
        Assert.That(await Post(host, "/v1/sessions", "2001:db8:5:1::2"), Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(await Post(host, "/v1/sessions", "2001:db8:5:1::3"), Is.EqualTo(HttpStatusCode.TooManyRequests), "the /64's third");
    }

    // (g) T36: an account with saves but no defence and no fight kept its saves 400 days; it is now unused after 90 days
    // without a sign-in.
    [Test]
    public async Task ASaveOnlyAccountIsUnusedAfterNinetyDaysWithoutASignIn()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false");
        IStore store = host.App.Services.GetRequiredService<IStore>();
        async Task<CreateAccountReply> WithASave()
        {
            CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
            SessionReply session = await AccountTests.SignIn(host.Client, account);
            HttpResponseMessage saved = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/save", session.token,
                new SaveUploadRequest { baseRevision = 0, data = Convert.ToBase64String(new byte[] { 1, 2, 3 }) }));
            Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            return account;
        }
        CreateAccountReply filler = await WithASave();
        CreateAccountReply returning = await WithASave();
        CreateAccountReply player = await WithASave();
        SessionReply playing = await AccountTests.SignIn(host.Client, player);
        Assert.That((await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", playing.token,
            new DefenceRequest { build = DefenceTicketTests.Vanguard() }))).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        host.Clock.Advance(TimeSpan.FromDays(60));
        await AccountTests.SignIn(host.Client, returning);
        host.Clock.Advance(TimeSpan.FromDays(31));
        Retention.Result result = host.App.Services.GetRequiredService<Retention>().Run();
        Assert.That(store.Read(s => s.FindPlayer(filler.playerId)), Is.Null, "saves only, 91 days without a sign-in");
        Assert.That(store.Read(s => s.FindPlayer(returning.playerId)), Is.Not.Null, "signed in 31 days ago");
        Assert.That(store.Read(s => s.FindPlayer(player.playerId)), Is.Not.Null, "a defence: the 400 days apply");
        Assert.That(result.Accounts, Is.EqualTo(1));
    }

    // Review of task 42: a client that hangs up mid-answer is logged 499, not 500, and not counted as an error - whatever
    // the server was doing when the connection went.
    [Test]
    public void AClientHangUpIsLogged499AndIsNoError()
    {
        using var hungUp = new CancellationTokenSource();
        hungUp.Cancel();
        var aborted = new DefaultHttpContext { RequestAborted = hungUp.Token };
        aborted.Response.StatusCode = 200;
        Assert.That(Operations.LoggedStatus(aborted, failed: true), Is.EqualTo(499), "cut while the answer was written");
        Assert.That(Operations.LoggedStatus(aborted, failed: false), Is.EqualTo(499));
        Assert.That(Operations.CountsAsError(499), Is.False);
        var thrown = new DefaultHttpContext();
        thrown.Response.StatusCode = 200;
        Assert.That(Operations.LoggedStatus(thrown, failed: true), Is.EqualTo(500), "the server's own failure stays a 500");
        Assert.That(Operations.CountsAsError(500), Is.True);
        thrown.Response.StatusCode = 404;
        Assert.That(Operations.LoggedStatus(thrown, failed: false), Is.EqualTo(404));
        Assert.That(Operations.CountsAsError(404), Is.True);
    }

    // Review of 42g, T36: a save upload is activity - the saves-only clock runs from the later of the last sign-in and the
    // last upload, so a campaign player who backs up is not taken for a filler.
    [Test]
    public async Task ASaveUploadKeepsASavesOnlyAccountAsASignInDoes()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false");
        IStore store = host.App.Services.GetRequiredService<IStore>();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        host.Clock.Advance(TimeSpan.FromHours(23));
        HttpResponseMessage saved = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/save", session.token,
            new SaveUploadRequest { baseRevision = 0, data = Convert.ToBase64String(new byte[] { 1, 2, 3 }) }));
        Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        // The sign-in is now 90 days and 12 hours old, the upload 89 days and 13 hours.
        host.Clock.Advance(TimeSpan.FromDays(90) - TimeSpan.FromHours(11));
        Retention retention = host.App.Services.GetRequiredService<Retention>();
        Assert.That(retention.Run().Accounts, Is.EqualTo(0));
        Assert.That(store.Read(s => s.FindPlayer(account.playerId)), Is.Not.Null, "uploaded 89 days ago");
        host.Clock.Advance(TimeSpan.FromDays(1));
        Assert.That(retention.Run().Accounts, Is.EqualTo(1));
        Assert.That(store.Read(s => s.FindPlayer(account.playerId)), Is.Null, "90 days past the upload");
    }

    // Review of 42g, T36: the rule is asked again inside each delete, so a player who signs in after the list was read and
    // before its turn is kept.
    [Test]
    public async Task RetentionAsksTheRuleAgainInsideEachDelete()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false");
        IStore store = host.App.Services.GetRequiredService<IStore>();
        async Task<CreateAccountReply> WithASave()
        {
            CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
            SessionReply session = await AccountTests.SignIn(host.Client, account);
            HttpResponseMessage saved = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/save", session.token,
                new SaveUploadRequest { baseRevision = 0, data = Convert.ToBase64String(new byte[] { 1, 2, 3 }) }));
            Assert.That(saved.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            return account;
        }
        CreateAccountReply gone = await WithASave();
        CreateAccountReply back = await WithASave();
        host.Clock.Advance(TimeSpan.FromDays(91));
        Retention retention = host.App.Services.GetRequiredService<Retention>();
        var asked = new List<string>();
        retention.BeforeDelete = playerId =>
        {
            asked.Add(playerId);
            if (playerId == back.playerId)
                AccountTests.SignIn(host.Client, back).GetAwaiter().GetResult();
        };
        Retention.Result result = retention.Run();
        Assert.That(asked, Is.EquivalentTo(new[] { gone.playerId, back.playerId }), "both were on the list");
        Assert.That(store.Read(s => s.FindPlayer(gone.playerId)), Is.Null);
        Assert.That(store.Read(s => s.FindPlayer(back.playerId)), Is.Not.Null, "signed in after the list was read");
        Assert.That(result.Accounts, Is.EqualTo(1));
    }

    // (g) T36: new accounts stop at 90 % of the ceiling while uploads go on to 100 %, so the players already here can
    // still back up when a filler drives the database toward its ceiling.
    [Test]
    public async Task NewAccountsStopAtNinetyPercentAndUploadsAtTheCeiling()
    {
        long inUse = 0;
        async Task<(HttpStatusCode account, HttpStatusCode upload)> At(double share)
        {
            await using TestHost host = await TestHost.Start("Production", b =>
            {
                b.Configuration["Server:LeagueCloser"] = "false";
                b.Services.AddSingleton(services =>
                    new StorageGuard(services.GetRequiredService<IConfiguration>()["Server:Database"]!, (long)(inUse / share)));
            });
            // A player already here, put in by hand: the guard is not asked.
            var account = new CreateAccountReply { playerId = Credentials.NewPlayerId(), secret = Credentials.NewSecret() };
            host.App.Services.GetRequiredService<IStore>().Write(s =>
            {
                s.InsertPlayer(new PlayerRecord(account.playerId, "Here", host.Clock.GetUtcNow(), Credentials.Hash(account.secret)));
                return 0;
            });
            SessionReply session = await AccountTests.SignIn(host.Client, account);
            HttpResponseMessage created = await host.Client.PostAsync("/v1/accounts", null);
            HttpResponseMessage upload = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/save", session.token,
                new SaveUploadRequest { baseRevision = 0, data = Convert.ToBase64String(new byte[] { 1, 2, 3 }) }));
            return (created.StatusCode, upload.StatusCode);
        }
        // What a new database with one player holds, measured as the guard does.
        await using (TestHost probe = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false"))
        {
            probe.App.Services.GetRequiredService<IStore>().Write(s =>
            {
                s.InsertPlayer(new PlayerRecord(Credentials.NewPlayerId(), "Here", probe.Clock.GetUtcNow(), Credentials.Hash(Credentials.NewSecret())));
                return 0;
            });
            inUse = new StorageGuard(probe.Database.Path, long.MaxValue).Bytes;
        }
        Assert.That(inUse, Is.GreaterThan(0));
        Assert.That(await At(0.80), Is.EqualTo((HttpStatusCode.Created, HttpStatusCode.OK)), "at 80 % both go on");
        Assert.That(await At(0.95), Is.EqualTo((HttpStatusCode.ServiceUnavailable, HttpStatusCode.OK)), "at 95 % no new account, uploads go on");
        Assert.That(await At(1.05), Is.EqualTo((HttpStatusCode.ServiceUnavailable, HttpStatusCode.ServiceUnavailable)), "past the ceiling neither");
    }

    // (h) The soak's herd: a fight refused ticket_empty (429) stayed pending, as a busy server's would. The soak's player
    // resent it at once, again and again, until the day turned - and at 00:00 every player's pending fight was fought in
    // the same instant: exactly one fight per player in the day's first minute. A game would have done the same on its next
    // launch, with yesterday's request. ticket_empty is an answer about the fight: it is no longer pending.
    [Test]
    public async Task ATicketRefusalIsAnAnswerAndLeavesNothingPending()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false");
        var phone = new Phone();
        ArenaClient client = Client(host, phone);
        Assert.That((await client.CreateAccount()).IsOk);
        Assert.That((await client.SetDefence(DefenceTicketTests.Vanguard())).IsOk);
        CallResult<FightReply> last = null!;
        for (int i = 0; i < 6; i++)
        {
            CallResult<OpponentsReply> offer = await client.Opponents(refresh: true);
            Assert.That(offer.IsOk, Is.True);
            last = await client.Fight(new FightRequest
            {
                offerId = offer.Value.offerId, opponentId = offer.Value.opponents[0].opponentId, build = DefenceTicketTests.Vanguard(),
                rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
            });
            Assert.That(last.IsOk, Is.EqualTo(i < 5), $"fight {i + 1}: {last.Outcome} {last.ErrorCode}");
        }
        Assert.That((last.Status, last.ErrorCode), Is.EqualTo((429, ErrorCodes.TicketEmpty)));
        Assert.That(client.HasPendingFight, Is.False, "a refused ticket is an answer: nothing to resend tomorrow");
    }

    // (h) The soak's P95 was the client's; it now reads the server's own request log as well.
    [Test]
    public async Task TheSoakReadsTheFightTimesFromTheServersRequestLog()
    {
        var log = new ServerRequestLog();
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Logging.AddProvider(log);
        });
        var phone = new Phone();
        ArenaClient client = Client(host, phone);
        Assert.That((await client.CreateAccount()).IsOk);
        Assert.That((await client.SetDefence(DefenceTicketTests.Vanguard())).IsOk);
        for (int i = 0; i < 3; i++)
        {
            CallResult<OpponentsReply> offer = await client.Opponents(refresh: true);
            Assert.That((await client.Fight(new FightRequest
            {
                offerId = offer.Value.offerId, opponentId = offer.Value.opponents[0].opponentId, build = DefenceTicketTests.Vanguard(),
                rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
            })).IsOk);
        }
        double[] fights = log.TakeFights();
        Assert.That(fights, Has.Length.EqualTo(3), "one line per fight call, none for the other routes");
        Assert.That(ServerRequestLog.P95(fights), Is.GreaterThan(0));
        Assert.That(log.TakeFights(), Is.Empty, "taken once");
    }

    // (i) The disk the database takes is the file's high-water mark plus the WAL: the ceiling reads the pages in use,
    // the file never shrinks without VACUUM. The README says so.
    [Test]
    public void TheDiskBoundIsTheHighWaterMarkPlusTheWal()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        store.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("p-fill", "Fill", DateTimeOffset.UtcNow));
            for (int i = 1; i <= 3; i++)
                s.InsertSave(new SaveRecord("p-fill", i, 256 * 1024, new string('a', 64), DateTimeOffset.UtcNow, RandomNumberGenerator.GetBytes(256 * 1024)));
            return 0;
        });
        store.Fold();
        long full = new FileInfo(db.Path).Length;
        long inUseFull = new StorageGuard(db.Path, long.MaxValue).Bytes;
        store.Write(s => s.DeletePlayer("p-fill"));
        store.Fold();
        SqliteConnection.ClearAllPools();
        Assert.That(new FileInfo(db.Path).Length, Is.EqualTo(full), "the file keeps its high-water mark");
        Assert.That(new StorageGuard(db.Path, long.MaxValue).Bytes, Is.LessThan(inUseFull / 2), "the ceiling reads the pages in use");

        string? folder = TestContext.CurrentContext.TestDirectory;
        while (folder is not null && !File.Exists(Path.Combine(folder, "THREATS.md")))
            folder = Path.GetDirectoryName(folder);
        Assert.That(folder, Is.Not.Null, "Server/");
        string readme = File.ReadAllText(Path.Combine(folder!, "README.md"));
        Assert.That(readme, Does.Contain("high-water mark plus the WAL"));
    }

    // The review of task 17 (PR 7): an exception after the answer had started escaped the request log, so that request
    // was neither logged nor counted.
    [Test]
    public async Task ARequestThatFailsAfterItsAnswerStartedIsLoggedAndCounted()
    {
        using var db = new TempDatabase();
        int metricsPort = FreePort();
        var capture = new ReviewTests.Capture();
        WebApplication app = ServerApp.Build(Array.Empty<string>(), b =>
        {
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Configuration["Server:Database"] = db.Path;
            b.Configuration["Server:RetentionJob"] = "false";
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Configuration["Server:MetricsPort"] = metricsPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            b.Logging.AddProvider(capture);
        });
        app.MapGet("/test/fails-midway", async (HttpContext context) =>
        {
            await context.Response.WriteAsync("{\"half\":");
            await context.Response.Body.FlushAsync();
            throw new InvalidOperationException("after the answer started");
        });
        await app.StartAsync();
        try
        {
            string publicUrl = app.Urls.First(u => !u.EndsWith(":" + metricsPort, StringComparison.Ordinal));
            using var http = new HttpClient { BaseAddress = new Uri(publicUrl) };
            using var metrics = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{metricsPort}") };
            Dictionary<string, double> before = (await metrics.GetFromJsonAsync<Dictionary<string, double>>("/metricz"))!;
            Assert.That(async () => await (await http.GetAsync("/test/fails-midway")).Content.ReadAsStringAsync(), Throws.InstanceOf<Exception>(),
                "the connection is cut");
            Dictionary<string, double> after = (await metrics.GetFromJsonAsync<Dictionary<string, double>>("/metricz"))!;
            Assert.That(after["requests"] - before["requests"], Is.EqualTo(2), "the failed request and the first /metricz");
            Assert.That(after["errors"] - before["errors"], Is.EqualTo(1));
            Assert.That(capture.All(), Does.Contain("request GET /test/fails-midway 500"));
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    // Review of task 42: a client that hangs up mid-answer, through the real pipeline - logged 499, and "errors" does not
    // move.
    [Test]
    public async Task AClientThatHangsUpIsLogged499ThroughThePipeline()
    {
        using var db = new TempDatabase();
        int metricsPort = FreePort();
        var capture = new ReviewTests.Capture();
        WebApplication app = ServerApp.Build(Array.Empty<string>(), b =>
        {
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Configuration["Server:Database"] = db.Path;
            b.Configuration["Server:RetentionJob"] = "false";
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Configuration["Server:MetricsPort"] = metricsPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            b.Logging.AddProvider(capture);
        });
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        app.MapGet("/test/hung-up", async (HttpContext context) =>
        {
            await context.Response.WriteAsync("{\"half\":");
            await context.Response.Body.FlushAsync();
            reached.TrySetResult();
            await Task.Delay(TimeSpan.FromSeconds(30), context.RequestAborted);
        });
        await app.StartAsync();
        try
        {
            string publicUrl = app.Urls.First(u => !u.EndsWith(":" + metricsPort, StringComparison.Ordinal));
            using var metrics = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{metricsPort}") };
            Dictionary<string, double> before = (await metrics.GetFromJsonAsync<Dictionary<string, double>>("/metricz"))!;
            using (var http = new HttpClient { BaseAddress = new Uri(publicUrl) })
            {
                HttpResponseMessage answer = await http.GetAsync("/test/hung-up", HttpCompletionOption.ResponseHeadersRead);
                await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
                answer.Dispose();
            }
            for (int i = 0; i < 100 && !capture.All().Contains("request GET /test/hung-up"); i++)
                await Task.Delay(50);
            Assert.That(capture.All(), Does.Contain("request GET /test/hung-up 499"));
            Dictionary<string, double> after = (await metrics.GetFromJsonAsync<Dictionary<string, double>>("/metricz"))!;
            Assert.That(after["errors"] - before["errors"], Is.EqualTo(0), "a hang-up is not the server's error");
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }
}
