using System.Text.Json;
using Cryptforge.Server.Client;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 24: the client's Play Games link and sign-in, and a lost account told apart from a wrong one (ArenaClient.CheckAccount).
public sealed class PlayGamesClientTests
{
    private const string CodeA = FakePlayGamesVerifier.Prefix + "pg-a";
    private const string CodeB = FakePlayGamesVerifier.Prefix + "pg-b";

    private sealed class TextJson : IJson
    {
        private static readonly JsonSerializerOptions Options = new() { IncludeFields = true };
        public string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
        public T Read<T>(string text) => JsonSerializer.Deserialize<T>(text, Options)!;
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

    private static Task<TestHost> Host() => TestHost.Start("Production", b =>
    {
        b.Configuration["Server:FakePlayGames"] = "true";
        b.Configuration["Server:LeagueCloser"] = "false";
    });

    private static ArenaClient Client(TestHost host, Phone phone, Func<CancellationToken, Task<string>>? codes = null) =>
        new(new HttpClientTransport(host.Client), new TextJson(), new HostClock(host.Clock), phone, new ClientOptions { PlayGamesCode = codes });

    // A new phone signs in with Play Games and plays as the account the old phone linked; its token is renewed with a
    // fresh code from the game, never a secret it does not have.
    [Test]
    public async Task ANewPhoneFindsItsAccountByPlayGames()
    {
        await using TestHost host = await Host();
        var old = new Phone();
        ArenaClient first = Client(host, old);
        Assert.That((await first.CreateAccount()).IsOk);
        CallResult<AccountReply> linked = await first.LinkPlayGames(CodeA);
        Assert.That(linked.IsOk && linked.Value.playGamesLinked, Is.True);

        var fresh = new Phone();
        int codesAsked = 0;
        ArenaClient second = Client(host, fresh, _ => { codesAsked++; return Task.FromResult(CodeA); });
        AccountCheck check = await second.CheckAccount(CodeA);
        Assert.That(check.State, Is.EqualTo(AccountState.PlayGamesAccountFound));
        Assert.That(check.PlayGamesPlayerId, Is.EqualTo(old.Account!.playerId));
        second.UsePlayGamesAccount(check);
        Assert.That(fresh.Account!.playerId, Is.EqualTo(old.Account.playerId));
        Assert.That(fresh.Account.playGames, Is.True);
        Assert.That(fresh.Account.secret, Is.Empty, "a Play Games phone holds no secret");
        Assert.That((await second.Account()).Value.playerId, Is.EqualTo(old.Account.playerId));
        Assert.That(codesAsked, Is.Zero, "the check's own session is used first");

        host.Clock.Advance(TimeSpan.FromHours(25));
        CallResult<AccountReply> later = await second.Account();
        Assert.That(later.IsOk, Is.True);
        Assert.That(codesAsked, Is.EqualTo(1), "a new code for the new token");
    }

    [Test]
    public async Task ALostAccountIsToldApartFromAWrongOne()
    {
        await using TestHost host = await Host();

        // Lost: the stored account is gone from the server (retention, or deleted elsewhere) and Play Games knows no other.
        var lostPhone = new Phone();
        ArenaClient lost = Client(host, lostPhone);
        Assert.That((await lost.CreateAccount()).IsOk);
        Assert.That((await lost.CheckAccount()).State, Is.EqualTo(AccountState.SignedIn));
        Assert.That(Admin.Run(new[] { "delete-player", lostPhone.Account!.playerId }, new StringWriter(), host.Database.Path), Is.EqualTo(0));
        Assert.That((await Client(host, lostPhone).CheckAccount()).State, Is.EqualTo(AccountState.Lost));
        Assert.That((await Client(host, lostPhone).CheckAccount(CodeB)).State, Is.EqualTo(AccountState.Lost), "Play Games knows no account either");

        // Wrong: this phone holds one account, Play Games is linked to another.
        var otherPhone = new Phone();
        ArenaClient other = Client(host, otherPhone);
        Assert.That((await other.CreateAccount()).IsOk);
        Assert.That((await other.LinkPlayGames(CodeB)).IsOk);
        var mine = new Phone();
        ArenaClient me = Client(host, mine);
        Assert.That((await me.CreateAccount()).IsOk);
        AccountCheck wrong = await me.CheckAccount(CodeB);
        Assert.That(wrong.State, Is.EqualTo(AccountState.OtherAccount));
        Assert.That((wrong.StoredPlayerId, wrong.PlayGamesPlayerId), Is.EqualTo((mine.Account!.playerId, otherPhone.Account!.playerId)));
        Assert.That(mine.Account.playerId, Is.Not.EqualTo(otherPhone.Account.playerId), "nothing switched until the game asks");

        // Same account, the secret this phone holds refused (a damaged save, an old backup): Play Games signs it in as it.
        // (A secret renewed on the server unlinks Play Games - task 16 - so that road never ends here.)
        var copy = new Phone { Account = new StoredAccount { playerId = otherPhone.Account.playerId, secret = new string('0', 64) } };
        AccountCheck moved = await Client(host, copy).CheckAccount(CodeB);
        Assert.That(moved.State, Is.EqualTo(AccountState.SignedIn));
        Assert.That(moved.ViaPlayGames, Is.True);
        Assert.That(copy.Account!.playGames, Is.True);

        // No account anywhere.
        Assert.That((await Client(host, new Phone()).CheckAccount(CodeA)).State, Is.EqualTo(AccountState.NoAccount));
    }

    [Test]
    public async Task ALinkIsKeptAndNeverMovedToAnotherAccount()
    {
        await using TestHost host = await Host();
        var a = new Phone();
        ArenaClient first = Client(host, a);
        Assert.That((await first.CreateAccount()).IsOk);
        Assert.That((await first.LinkPlayGames(CodeA)).IsOk);
        Assert.That((await first.LinkPlayGames(CodeA)).IsOk, "linking again is the same link");
        var b = new Phone();
        ArenaClient second = Client(host, b);
        Assert.That((await second.CreateAccount()).IsOk);
        CallResult<AccountReply> taken = await second.LinkPlayGames(CodeA);
        Assert.That((taken.Outcome, taken.ErrorCode), Is.EqualTo((CallOutcome.Refused, ErrorCodes.PlayGamesTaken)));
        CallResult<AccountReply> bad = await second.LinkPlayGames("not-a-code");
        Assert.That(bad.Outcome, Is.EqualTo(CallOutcome.Refused));
    }
}
