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

    // ---- "Delete my data" (task 178): the server first, the keys only after its answer ----

    // Takes an exchange to the server or not, brings its answer back or not, or answers for it (Instead), as a proxy on the way does.
    private sealed class Tunnel : ITransport
    {
        private readonly ITransport _inner;
        public readonly List<string> Sent = new();
        public Func<TransportRequest, bool> Reaches = _ => true, Answers = _ => true;
        public Func<TransportRequest, TransportResponse?> Instead = _ => null;
        public Tunnel(TestHost host) => _inner = new HttpClientTransport(host.Client);

        public async Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            Sent.Add(request.Method + " " + request.Path);
            if (!Reaches(request))
                throw new TransportException("no network");
            if (Instead(request) is { } other)
                return other;
            bool answers = Answers(request);
            TransportResponse response = await _inner.Send(request, cancellation);
            return answers ? response : throw new TransportException("lost");
        }
    }

    private static string Kept(Phone phone) => JsonSerializer.Serialize(phone.Account, Json);

    // An account of this phone's own, put aside for the one Play Games is linked to (UsePlayGamesAccount): the phone holds the only key to it.
    private static async Task<(Phone Phone, string Own, string Linked)> WithOnePutAside(TestHost host, Tunnel network, Func<string?> code)
    {
        ArenaClient other = Client(host, new Phone());
        string linked = (await other.CreateAccount()).Value.playerId;
        Assert.That((await other.LinkPlayGames(Owner)).IsOk);
        var phone = new Phone();
        ArenaClient client = Client(host, phone, _ => Task.FromResult(code()!), network);
        string own = (await client.CreateAccount()).Value.playerId;
        client.UsePlayGamesAccount(await client.CheckAccount(Owner));
        Assert.That((phone.Account!.playerId, phone.Account.previousPlayerId), Is.EqualTo((linked, own)));
        return (phone, own, linked);
    }

    [Test]
    public async Task EveryAccountThePhoneHoldsAKeyToGoes()
    {
        await using TestHost host = await Host();
        var network = new Tunnel(host);
        (Phone phone, string own, string linked) = await WithOnePutAside(host, network, () => Owner);
        CallResult<Empty> gone = await Client(host, phone, _ => Task.FromResult(Owner), network).DeleteEveryAccount();
        Assert.That(gone.IsOk, Is.True, gone.Outcome + " " + gone.ErrorCode);
        string left = AccountTests.DumpAllText(host.Database.Path);
        Assert.That(left, Does.Not.Contain(linked));
        Assert.That(left, Does.Not.Contain(own), "the account put aside: with the phone's file its only key goes");
    }

    // With a renewal of its secret whose answer was lost before it was put aside: the server holds the newer one.
    [Test]
    public async Task TheAccountPutAsideGoesByTheSecretThatStands()
    {
        await using TestHost host = await Host();
        ArenaClient other = Client(host, new Phone());
        Assert.That((await other.CreateAccount()).IsOk);
        Assert.That((await other.LinkPlayGames(Owner)).IsOk);
        var phone = new Phone();
        var network = new Tunnel(host);
        ArenaClient client = Client(host, phone, _ => Task.FromResult(Owner), network);
        string own = (await client.CreateAccount()).Value.playerId, old = phone.Account!.secret;
        Assert.That((await client.RenewSecret()).IsOk);
        client.UsePlayGamesAccount(await client.CheckAccount(Owner));
        (phone.Account!.previousSecret, phone.Account.previousPendingSecret) = (old, phone.Account.previousSecret);
        Assert.That((await client.DeleteEveryAccount()).IsOk, Is.True);
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(own));
    }

    // The account went and the word of it did not come back: the client asks once more, and "gone" is the answer.
    [Test]
    public async Task AnAnswerLostOnTheWayIsAskedForAgain([Values] bool byPlayGames)
    {
        await using TestHost host = await Host();
        var network = new Tunnel(host);
        var phone = new Phone();
        ArenaClient client = Client(host, phone, _ => Task.FromResult(Owner), network);
        string id = (await client.CreateAccount()).Value.playerId;
        if (byPlayGames)
        {
            Assert.That((await client.LinkPlayGames(Owner)).IsOk);
            phone.Account = new StoredAccount { playerId = id, playGames = true };
        }
        int lost = 0;
        network.Answers = r => r.Method != "DELETE" || lost++ > 0;
        CallResult<Empty> gone = await client.DeleteEveryAccount();
        Assert.That((gone.Outcome, lost > 0), Is.EqualTo((CallOutcome.Ok, true)));
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(id));
    }

    // The request was lost and not the answer: the account stands, so it is deleted now.
    [Test]
    public async Task ARequestLostOnTheWayIsSentAgain()
    {
        await using TestHost host = await Host();
        var network = new Tunnel(host);
        var phone = new Phone();
        ArenaClient client = Client(host, phone, transport: network);
        string id = (await client.CreateAccount()).Value.playerId;
        int lost = 0;
        network.Reaches = r => r.Method != "DELETE" || lost++ > 0;
        Assert.That((await client.DeleteEveryAccount()).IsOk, Is.True);
        Assert.That(lost, Is.EqualTo(2));
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(id));
    }

    // No network, from the first or from the moment the account went: not done, and nothing on the phone has changed, so that the next try ends it.
    [Test]
    public async Task WithoutANetworkNothingIsDoneAndTheNextTryEndsIt([Values] bool theServerHeardIt, [Values] bool oneAside)
    {
        await using TestHost host = await Host();
        var network = new Tunnel(host);
        Phone phone;
        string id;
        if (oneAside)
            (phone, id, _) = await WithOnePutAside(host, network, () => Owner);
        else
        {
            phone = new Phone();
            id = (await Client(host, phone, transport: network).CreateAccount()).Value.playerId;
        }
        ArenaClient client = Client(host, phone, _ => Task.FromResult(Owner), network);
        string kept = Kept(phone);
        bool down = !theServerHeardIt;
        network.Reaches = _ => !down;
        network.Answers = r => !(down = down || r.Method == "DELETE");
        CallResult<Empty> answer = await client.DeleteEveryAccount();
        Assert.That(answer.Outcome, Is.EqualTo(CallOutcome.Offline));
        Assert.That(Kept(phone), Is.EqualTo(kept), "the keys stay");
        Assert.That(AccountTests.DumpAllText(host.Database.Path).Contains(id), Is.EqualTo(!theServerHeardIt || oneAside));

        network.Reaches = network.Answers = _ => true;
        // As after a new start: no token is remembered. The account Play Games was linked to is gone, or somebody else stands there: the player says which.
        CallResult<Empty> next = await Client(host, phone, _ => Task.FromResult(Owner), network).DeleteEveryAccount();
        Assert.That((next.Outcome, next.ErrorCode), Is.EqualTo(theServerHeardIt && oneAside ? (CallOutcome.SignedOut, ErrorCodes.PlayGamesUnlinked) : (CallOutcome.Ok, "")));
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(id));
    }

    // The phone's Play Games is another person's now (a family phone): its code opens their account, which is not this phone's to delete, read or write.
    [Test]
    public async Task AnotherPersonsPlayGamesIsNotThisPhonesAccount()
    {
        await using TestHost host = await Host();
        ArenaClient first = Client(host, new Phone()), second = Client(host, new Phone());
        string mine = (await first.CreateAccount()).Value.playerId, theirs = (await second.CreateAccount()).Value.playerId;
        Assert.That((await first.LinkPlayGames(Owner)).IsOk && (await second.LinkPlayGames(Thief)).IsOk);
        var phone = new Phone { Account = new StoredAccount { playerId = mine, playGames = true } };
        string who = Thief;
        ArenaClient client = Client(host, phone, _ => Task.FromResult(who));
        foreach (CallResult<Empty> answer in new[] { await client.DeleteEveryAccount(), await client.DeleteAccount() })
            Assert.That((answer.Outcome, answer.ErrorCode), Is.EqualTo((CallOutcome.SignedOut, ArenaClient.OtherPlayGamesCode)));
        // Any call says why, so that the game does not take it for "your account is gone" and clear its keys.
        CallResult<SaveUploadReply> save = await client.UploadSave(0, new byte[] { 1, 2, 3 });
        Assert.That((save.Outcome, save.ErrorCode), Is.EqualTo((CallOutcome.SignedOut, ArenaClient.OtherPlayGamesCode)), "a save would land in their account");
        CallResult<AccountReply> look = await client.Account();
        Assert.That((look.Outcome, look.ErrorCode), Is.EqualTo((CallOutcome.SignedOut, ArenaClient.OtherPlayGamesCode)));
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Contain(mine).And.Contain(theirs));
        foreach (string? code in new[] { Thief, null })
        {
            AccountCheck check = await client.CheckAccount(code);
            Assert.That((check.State, check.StoredPlayerId, check.PlayGamesPlayerId), Is.EqualTo((AccountState.OtherAccount, mine, theirs)), "the game asks which");
        }
        who = Owner;
        Assert.That((await client.DeleteEveryAccount()).IsOk, Is.True);
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(mine).And.Contain(theirs));
    }

    // The game may ask CheckAccount without a code of its own (it signs in by the plugin's): what it finds can be used.
    [Test]
    public async Task TheOtherAccountFoundWithoutACodeCanBeUsed()
    {
        await using TestHost host = await Host();
        ArenaClient first = Client(host, new Phone()), second = Client(host, new Phone());
        string mine = (await first.CreateAccount()).Value.playerId, theirs = (await second.CreateAccount()).Value.playerId;
        Assert.That((await second.LinkPlayGames(Thief)).IsOk);
        var phone = new Phone { Account = new StoredAccount { playerId = mine, playGames = true } };
        ArenaClient client = Client(host, phone, _ => Task.FromResult(Thief));
        client.UsePlayGamesAccount(await client.CheckAccount());
        Assert.That((phone.Account!.playerId, phone.Account.playGames), Is.EqualTo((theirs, true)));
        Assert.That((await client.Account()).Value.playerId, Is.EqualTo(theirs));
    }

    // "No account is linked to you" is said to a phone whose account is gone, and to somebody who never had one on a phone that keeps another's: not gone,
    // the player says who they are. A phone that has just sent the deletion itself knows (AnAnswerLostOnTheWayIsAskedForAgain).
    [Test]
    public async Task SomebodyWithoutAnAccountIsNoProofThatMineIsGone()
    {
        await using TestHost host = await Host();
        ArenaClient first = Client(host, new Phone());
        string mine = (await first.CreateAccount()).Value.playerId;
        Assert.That((await first.LinkPlayGames(Owner)).IsOk);
        var phone = new Phone { Account = new StoredAccount { playerId = mine, playGames = true } };
        CallResult<Empty> answer = await Client(host, phone, _ => Task.FromResult(Thief)).DeleteEveryAccount();
        Assert.That((answer.Outcome, answer.ErrorCode), Is.EqualTo((CallOutcome.SignedOut, ErrorCodes.PlayGamesUnlinked)));
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Contain(mine));
    }

    // A 401 that is not the arena's (a hotel's network, a proxy before the server) says nothing about any account.
    [Test]
    public async Task ARefusalThatIsNotTheServersIsNotGone([Values] bool aside, [Values("", "<html>Sign in to our network</html>", "{}")] string body)
    {
        await using TestHost host = await Host();
        var network = new Tunnel(host);
        (Phone phone, string own, string linked) = await WithOnePutAside(host, network, () => Owner);
        if (!aside)
            phone.Account = new StoredAccount { playerId = own, secret = phone.Account!.previousSecret };
        network.Instead = r => r.Path == "/v1/sessions" ? new TransportResponse { Status = 401, Body = body } : null;
        ArenaClient client = Client(host, phone, _ => Task.FromResult(Owner), network);
        Assert.That((await client.DeleteEveryAccount()).IsOk, Is.False);
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Contain(own));
        if (!aside)
            Assert.That((await client.CheckAccount()).State, Is.EqualTo(AccountState.Offline), "Lost would have the game throw the key away");
        network.Instead = _ => null;
        Assert.That((await client.DeleteEveryAccount()).IsOk, Is.EqualTo(!aside), "aside: Play Games has no account any more, and the player is asked");
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(own).And.Not.Contain(aside ? linked : own));
    }

    // Play Games is not to be had for the account on the phone, which is not done; the one put aside needs none, and goes.
    [Test]
    public async Task TheAccountPutAsideGoesThoughTheOtherCannot([Values("", "an old code", Thief)] string code)
    {
        await using TestHost host = await Host();
        var network = new Tunnel(host);
        (Phone phone, string own, string linked) = await WithOnePutAside(host, network, () => Owner);
        string kept = Kept(phone);
        CallResult<Empty> answer = await Client(host, phone, _ => Task.FromResult(code), network).DeleteEveryAccount();
        Assert.That(Kept(phone), Is.EqualTo(kept));
        Assert.That(answer.ErrorCode, Is.EqualTo(code == Thief ? ErrorCodes.PlayGamesUnlinked : ArenaClient.PlayGamesNeededCode));
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Contain(linked).And.Not.Contain(own));
        Assert.That((await Client(host, phone, _ => Task.FromResult(Owner), network).DeleteEveryAccount()).IsOk, Is.True);
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(linked));
    }

    // A code Play Games does not take says nothing about the account, neither to a deletion nor to a look.
    [Test]
    public async Task ACodeThatIsNotTakenIsNotGone()
    {
        await using TestHost host = await Host();
        ArenaClient first = Client(host, new Phone());
        string mine = (await first.CreateAccount()).Value.playerId;
        Assert.That((await first.LinkPlayGames(Owner)).IsOk);
        var phone = new Phone { Account = new StoredAccount { playerId = mine, playGames = true } };
        CallResult<Empty> stale = await Client(host, phone, _ => Task.FromResult("an old code")).DeleteEveryAccount();
        Assert.That((stale.Outcome, stale.ErrorCode), Is.EqualTo((CallOutcome.Refused, ArenaClient.PlayGamesNeededCode)), "as with no code: sign in there and ask again");
        Assert.That((await Client(host, phone, _ => Task.FromResult("an old code")).CheckAccount()).State, Is.EqualTo(AccountState.PlayGamesNeeded), "nothing is known, and the account lives");
        Assert.That((await Client(host, new Phone()).CheckAccount("an old code")).State, Is.EqualTo(AccountState.Offline), "a new account would be made beside the old one");
        Assert.That((await first.DeleteAccount()).IsOk);
        CallResult<Empty> elsewhere = await Client(host, phone, _ => Task.FromResult(Owner)).DeleteEveryAccount();
        Assert.That((elsewhere.Outcome, elsewhere.ErrorCode), Is.EqualTo((CallOutcome.SignedOut, ErrorCodes.PlayGamesUnlinked)), "deleted from another phone: the player says so");
    }

    // No account, and one that is gone already or whose secret was replaced: the phone holds no key that opens anything, so there is nothing to keep.
    [Test]
    public async Task AKeyThatOpensNothingIsNoReasonToKeepIt()
    {
        await using TestHost host = await Host();
        var phone = new Phone();
        var network = new Tunnel(host);
        ArenaClient client = Client(host, phone, transport: network);
        Assert.That((await client.DeleteEveryAccount()).IsOk, Is.True);
        Assert.That(network.Sent, Is.Empty, "a phone that never made an account asks nobody");
        Assert.That((await client.CreateAccount()).IsOk);
        Assert.That((await client.DeleteEveryAccount()).IsOk, Is.True);
        Assert.That((await client.DeleteEveryAccount()).IsOk, Is.True);
    }

    [Test]
    public async Task TheRateLimitSaysHowLongToWait()
    {
        await using TestHost host = await Host(b => b.Configuration["Server:Limits:SessionsPerAddress"] = "2");
        var phone = new Phone();
        ArenaClient client = Client(host, phone);
        string id = (await client.CreateAccount()).Value.playerId;
        for (int i = 0; i < 2; i++)
            Assert.That(await Lives(host, new CreateAccountReply { playerId = id, secret = phone.Account!.secret }), Is.True);
        CallResult<Empty> answer = await client.DeleteEveryAccount();
        Assert.That((answer.Outcome, answer.ErrorCode), Is.EqualTo((CallOutcome.Refused, ErrorCodes.RateLimited)));
        Assert.That(answer.RetryAfter, Is.GreaterThan(TimeSpan.Zero));
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Contain(id));
    }
}
