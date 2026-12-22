using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Client;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// THREATS.md T58: a token alone deletes nothing. The account goes for its own secret or a fresh code of the Play Games
// account linked to it - and linking, which would hand a thief such a code, needs the secret too.
public sealed class DeleteAccountTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    private const string Owner = FakePlayGamesVerifier.Prefix + "owner";
    private const string Thief = FakePlayGamesVerifier.Prefix + "thief";

    private static Task<TestHost> Host(Action<Microsoft.AspNetCore.Builder.WebApplicationBuilder>? more = null) => TestHost.Start("Production", b =>
    {
        b.Configuration["Server:FakePlayGames"] = "true";
        b.Configuration["Server:LeagueCloser"] = "false";
        more?.Invoke(b);
    });

    private static Task<HttpResponseMessage> Send(TestHost host, HttpMethod method, string path, string token, object body) =>
        host.Client.SendAsync(AccountTests.Authorized(method, path, token, body));

    private static Task<HttpResponseMessage> Delete(TestHost host, string token, string secret = "", string code = "") =>
        Send(host, HttpMethod.Delete, "/v1/account", token, new DeleteAccountRequest { secret = secret, authCode = code });

    private static Task<HttpResponseMessage> Link(TestHost host, string token, string code, string secret = "") =>
        Send(host, HttpMethod.Post, "/v1/account/play-games", token, new LinkPlayGamesRequest { authCode = code, secret = secret });

    private static async Task<bool> Lives(TestHost host, CreateAccountReply account) =>
        (await host.Client.PostAsJsonAsync("/v1/sessions", new SessionRequest { playerId = account.playerId, secret = account.secret }, Json)).IsSuccessStatusCode;

    [Test]
    public async Task ATokenAloneDeletesNothingAndEveryRefusalReadsTheSame()
    {
        await using TestHost host = await Host();
        CreateAccountReply unlinked = await AccountTests.CreateAccount(host.Client);
        CreateAccountReply linked = await AccountTests.CreateAccount(host.Client);
        CreateAccountReply other = await AccountTests.CreateAccount(host.Client);
        string plain = (await AccountTests.SignIn(host.Client, unlinked)).token;
        string token = (await AccountTests.SignIn(host.Client, linked)).token;
        Assert.That((await Link(host, token, Owner, linked.secret)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var answers = new List<string>();
        foreach (HttpResponseMessage refused in new[]
                 {
                     await Delete(host, token),
                     await Delete(host, token, other.secret),
                     await Delete(host, token, new string('0', 64)),
                     await Delete(host, token, "x"),
                     await Delete(host, token, code: Thief),
                     await Delete(host, token, code: "no code at all"),
                     await Delete(host, token, other.secret, Thief),
                     await Delete(host, plain, code: Owner),
                     await Delete(host, plain, linked.secret),
                     await Delete(host, plain, code: "no code at all"),
                     await Delete(host, new string('a', 64), linked.secret, Owner),
                 })
        {
            Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            answers.Add(await refused.Content.ReadAsStringAsync());
        }
        Assert.That(answers.Distinct().Count(), Is.EqualTo(1), string.Join("\n", answers.Distinct()));
        HttpResponseMessage bare = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Delete, "/v1/account", token));
        Assert.That(bare.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "the old call, with no body");
        foreach (CreateAccountReply account in new[] { unlinked, linked, other })
            Assert.That(await Lives(host, account), Is.True);
    }

    [Test]
    public async Task TheSecretOrTheLinkedPlayGamesAccountDeletes([Values] bool byCode)
    {
        await using TestHost host = await Host();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        string token = (await AccountTests.SignIn(host.Client, account)).token;
        Assert.That((await Link(host, token, Owner, account.secret)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        HttpResponseMessage deleted = byCode ? await Delete(host, token, code: Owner) : await Delete(host, token, account.secret);
        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(account.playerId));
    }

    // The way round it: link one's own Play Games with the stolen token, then delete with a code of one's own.
    [Test]
    public async Task ATokenAloneLinksNoPlayGamesAccount()
    {
        await using TestHost host = await Host();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        string token = (await AccountTests.SignIn(host.Client, account)).token;
        foreach (string secret in new[] { "", new string('0', 64) })
            Assert.That((await Link(host, token, Thief, secret)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await Delete(host, token, code: Thief)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        // The link that is already there needs none: a phone signed in by Play Games holds no secret.
        Assert.That((await Link(host, token, Owner, account.secret)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await Link(host, token, Owner)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    // Guesses count as sign-ins do, in the same window: neither path gives a second allowance.
    [TestCase("DELETE", "/v1/account")]
    [TestCase("POST", "/v1/account/play-games")]
    public async Task GuessesAreLimitedLikeSignIns(string method, string path)
    {
        await using TestHost host = await Host(b => b.Configuration["Server:Limits:SessionsPerAddress"] = "5");
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        string token = (await AccountTests.SignIn(host.Client, account)).token;
        var body = new DeleteAccountRequest { secret = new string('0', 64), authCode = Thief };
        for (int i = 0; i < 4; i++)
            Assert.That((await Send(host, new HttpMethod(method), path, token, body)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        HttpResponseMessage limited = await Send(host, new HttpMethod(method), path, token, body);
        Assert.That(limited.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
    }

    // ---- The client ----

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

    // Loses the answer of one path's first call, as a tunnel does; the server has done the work.
    private sealed class LosesAnswers : ITransport
    {
        private readonly ITransport _inner;
        public string Path = "";
        public LosesAnswers(ITransport inner) => _inner = inner;

        public async Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            TransportResponse response = await _inner.Send(request, cancellation);
            return request.Path == Path ? throw new TransportException("lost") : response;
        }
    }

    private static ArenaClient Client(TestHost host, Phone phone, Func<CancellationToken, Task<string>>? codes = null, ITransport? transport = null) =>
        new(transport ?? new HttpClientTransport(host.Client), new TextJson(), new HostClock(host.Clock), phone, new ClientOptions { PlayGamesCode = codes });

    [Test]
    public async Task ThePhoneDeletesWithItsSecret()
    {
        await using TestHost host = await Host();
        var phone = new Phone();
        ArenaClient client = Client(host, phone);
        Assert.That((await client.CreateAccount()).IsOk);
        Assert.That((await client.DeleteAccount()).IsOk);
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(phone.Account!.playerId));
    }

    // A phone that found its account by Play Games has no secret: a fresh code from the plugin, and never one used before.
    [Test]
    public async Task APhoneSignedInByPlayGamesDeletesWithAFreshCode()
    {
        await using TestHost host = await Host();
        ArenaClient first = Client(host, new Phone());
        Assert.That((await first.CreateAccount()).IsOk);
        Assert.That((await first.LinkPlayGames(Owner)).IsOk);
        var phone = new Phone();
        int asked = 0;
        string? code = Owner;
        ArenaClient second = Client(host, phone, _ =>
        {
            asked++;
            return Task.FromResult(code!);
        });
        AccountCheck found = await second.CheckAccount(Owner);
        second.UsePlayGamesAccount(found);
        Assert.That((await second.Account()).IsOk);

        int before = asked;
        code = null;
        CallResult<Empty> none = await second.DeleteAccount();
        Assert.That((none.Outcome, none.ErrorCode), Is.EqualTo((CallOutcome.Refused, ArenaClient.PlayGamesNeededCode)), "the plugin is signed out");
        Assert.That((await second.Account()).IsOk, "and nothing happened");
        code = Owner;
        Assert.That((await second.DeleteAccount()).IsOk);
        Assert.That(asked, Is.GreaterThan(before + 1), "a code of its own, not the sign-in's");
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(phone.Account!.playerId));
    }

    // A renewal whose answer was lost leaves two secrets on the phone; the client finds out which one stands before it
    // deletes or links, or the player would be told "refused" about the account it holds the right secret of.
    [Test]
    public async Task AfterARenewalsLostAnswerTheStandingSecretIsSent([Values] bool link)
    {
        await using TestHost host = await Host();
        var phone = new Phone();
        var network = new LosesAnswers(new HttpClientTransport(host.Client));
        ArenaClient client = Client(host, phone, transport: network);
        Assert.That((await client.CreateAccount()).IsOk);
        Assert.That((await client.Account()).IsOk);
        network.Path = "/v1/account/secret";
        Assert.That((await client.RenewSecret()).IsOk, Is.False);
        network.Path = "";
        Assert.That(phone.Account!.pendingSecret, Is.Not.Empty);
        Assert.That(link ? (await client.LinkPlayGames(Owner)).IsOk : (await client.DeleteAccount()).IsOk, Is.True);
    }
}
