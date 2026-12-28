using System.Net;
using System.Text.Json;
using Cryptforge.Arena;
using Cryptforge.Server.Client;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The lead's review of 2026-12-17: account creation's two IPv6 budgets, the client's sign-in facts and secrets, and the
// event log's version.
public sealed class ReviewSeventyTests
{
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

    // Runs an action just before a request goes out.
    private sealed class Hooked : ITransport
    {
        private readonly ITransport _inner;
        public Action<TransportRequest>? Before;
        public Hooked(ITransport inner) => _inner = inner;
        public Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            Before?.Invoke(request);
            return _inner.Send(request, cancellation);
        }
    }

    private static async Task<HttpStatusCode> CreateFrom(TestHost host, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/accounts");
        request.Headers.TryAddWithoutValidation("X-Forwarded-For", forwardedFor);
        return (await host.Client.SendAsync(request)).StatusCode;
    }

    // 1. A mobile carrier's players share one IPv6 /48: account creation keeps its ten an hour per /64 and gives the /48 a
    // looser budget of its own (AccountsPerNetworkPerHour, 150 by default). A /64's refused requests spend nothing of it.
    [Test]
    public async Task AccountCreationCountsTheSlash64AndGivesTheSlash48ALooserBudget()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:Limits:AccountsPerAddressAtOnce"] = "2";
            b.Configuration["Server:Limits:AccountsPerAddressPerHour"] = "1";
            b.Configuration["Server:Limits:AccountsPerNetworkPerHour"] = "3";
            b.Configuration["Server:TrustedProxies"] = "127.0.0.1";
        });
        Assert.That(await CreateFrom(host, "2001:db8:1:2::1"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await CreateFrom(host, "2001:db8:1:2::2"), Is.EqualTo(HttpStatusCode.Created));
        Assert.That(await CreateFrom(host, "2001:db8:1:2::3"), Is.EqualTo(HttpStatusCode.TooManyRequests), "the /64's third");
        Assert.That(await CreateFrom(host, "2001:db8:1:2::4"), Is.EqualTo(HttpStatusCode.TooManyRequests), "the /64's fourth");
        Assert.That(await CreateFrom(host, "2001:db8:1:3::1"), Is.EqualTo(HttpStatusCode.Created), "another /64 of the /48");
        Assert.That(await CreateFrom(host, "2001:db8:1:4::1"), Is.EqualTo(HttpStatusCode.TooManyRequests), "the /48's fourth");
        Assert.That(await CreateFrom(host, "2001:db8:2:4::1"), Is.EqualTo(HttpStatusCode.Created), "another /48");
    }

    // 2. Whether the game gave no Play Games code is the sign-in's own result, not a field another call can overwrite
    // between the sign-in and CheckAccount's read of it.
    [Test]
    public void TheMissingCodeIsNoFieldSharedByCalls()
    {
        var fields = typeof(ArenaClient).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            .Where(f => f.FieldType == typeof(bool)).Select(f => f.Name);
        Assert.That(fields, Is.Empty, "no sign-in fact is kept in a field");
    }

    // 3a. A renewal whose account was replaced while it was out (UsePlayGamesAccount, UsePreviousAccount) writes its new
    // secret onto no other account.
    [Test]
    public async Task ARenewalWritesItsSecretOnlyOntoItsOwnAccount()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false");
        var phone = new Phone();
        var transport = new Hooked(new HttpClientTransport(host.Client));
        var client = new ArenaClient(transport, new TextJson(), new HostClock(host.Clock), phone);
        Assert.That((await client.CreateAccount()).IsOk);
        var other = new StoredAccount { playerId = "p-other", secret = "other-secret" };
        transport.Before = request =>
        {
            if (request.Path == "/v1/account/secret")
                phone.Account = other;
        };
        Assert.That((await client.RenewSecret()).IsOk);
        Assert.That(phone.Account!.playerId, Is.EqualTo("p-other"));
        Assert.That(phone.Account.secret, Is.EqualTo("other-secret"), "the other account's secret stands");
        Assert.That(phone.Account.pendingSecret, Is.Empty);
    }

    // 3b. The previous slot keeps the replaced account's pending secret too: a renewal whose answer was lost still signs in
    // after the player goes back to it.
    [Test]
    public void ThePreviousSlotKeepsThePendingSecret()
    {
        var phone = new Phone { Account = new StoredAccount { playerId = "p-own", secret = "old", pendingSecret = "new" } };
        var client = new ArenaClient(new Hooked(null!), new TextJson(), new HostClock(new FakeClock(new DateTimeOffset(2026, 12, 17, 9, 0, 0, TimeSpan.Zero))), phone);
        var check = new AccountCheck { PlayGamesPlayerId = "p-play" };
        typeof(AccountCheck).GetField("PlayGamesSession", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(check, new SessionReply { token = "t", expiresInSeconds = 3600 });
        client.UsePlayGamesAccount(check);
        Assert.That(phone.Account!.playerId, Is.EqualTo("p-play"));
        Assert.That(client.UsePreviousAccount(), Is.True);
        Assert.That(phone.Account!.playerId, Is.EqualTo("p-own"));
        Assert.That(phone.Account.secret, Is.EqualTo("old"));
        Assert.That(phone.Account.pendingSecret, Is.EqualTo("new"));
    }

    // 4. A log whose kinds all fit four bits is written as version 2, which a server rolled back to before version 3 still
    // reads; version 3 only for a log that needs it.
    [Test]
    public void TheServerWritesVersionTwoUnlessAKindNeedsThree()
    {
        ArenaRules rules = ArenaRules.Current;
        int two = 0, three = 0;
        for (int i = 0; i < 200; i++)
        {
            var log = new DuelLog();
            DuelMatch match = DuelCore.BestOfThree(ArenaResolver.Resolve(ArenaRivals.Ranked(31, i, rules), rules),
                ArenaResolver.Resolve(ArenaRivals.Ranked(37, i, rules), rules), 7000 + i, log);
            byte[] bytes = EventLogCodec.Encode(log);
            bool wide = log.Events.Any(e => (int)e.Kind > 0xF);
            Assert.That(bytes[3], Is.EqualTo(wide ? EventLogCodec.Wide : EventLogCodec.Compact));
            if (wide)
                three++;
            else
            {
                two++;
                Assert.That(bytes, Is.EqualTo(EventLogCodec.EncodeCompact(log)));
            }
            Assert.That(EventLogCodec.Decode(bytes).Fingerprint(), Is.EqualTo(match.Fingerprint));
        }
        Assert.That(two, Is.GreaterThan(0));
        var mine = new DuelLog();
        mine.Add(new DuelEvent(0, 0, (DuelEventKind)16, 0, 0, 0, 0, 0));
        Assert.That(EventLogCodec.Encode(mine)[3], Is.EqualTo(EventLogCodec.Wide), "a kind past four bits takes version 3");
    }
}
