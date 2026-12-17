using System.Collections.Concurrent;
using System.Text.Json;
using Cryptforge.Server.Client;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The client library against the real host, through a transport that drops, doubles, slows and delays (docs/73 task 11).
public sealed class ClientTests
{
    // What the network does to the next exchanges, in order; Pass once the script is used up.
    public enum Fault
    {
        Pass,
        // The request never leaves.
        DropRequest,
        // The request reaches the server; its answer is lost.
        DropAnswer,
        // The request is sent twice; the second answer comes back.
        Double,
        // The answer comes back after a delay.
        Slow,
        // The request reaches the server only later, after the client has given up and moved on; its answer is lost.
        Late,
        // No network at all.
        Offline,
        // The server (or a proxy in front of it) answers 503 without doing anything.
        Busy,
        // The server refuses the token (401), without doing anything.
        Unauthorized,
        // A 429 rate_limited asking to wait 2 seconds, or a minute.
        LimitedBriefly,
        LimitedAMinute,
    }

    private sealed class FaultyTransport : ITransport
    {
        private readonly ITransport _inner;
        private readonly ConcurrentQueue<Fault> _script = new();
        public readonly List<Task> LateDeliveries = new();
        public volatile bool AllOffline;
        public int Sent;

        public FaultyTransport(ITransport inner) => _inner = inner;

        public void Next(params Fault[] faults)
        {
            foreach (Fault f in faults)
                _script.Enqueue(f);
        }

        public async Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            Fault fault = AllOffline ? Fault.Offline : _script.TryDequeue(out Fault f) ? f : Fault.Pass;
            switch (fault)
            {
                case Fault.Offline:
                case Fault.DropRequest:
                    throw new TransportException("dropped");
                case Fault.Unauthorized:
                    return new TransportResponse { Status = 401, Body = "{\"code\":\"unauthorized\",\"message\":\"no\"}" };
                case Fault.LimitedBriefly:
                case Fault.LimitedAMinute:
                    return new TransportResponse
                    {
                        Status = 429, Body = "{\"code\":\"rate_limited\",\"message\":\"slow down\"}",
                        RetryAfterSeconds = fault == Fault.LimitedBriefly ? 2 : 60,
                    };
                case Fault.Busy:
                    return new TransportResponse { Status = 503, Body = "{\"code\":\"busy\",\"message\":\"busy\"}" };
                case Fault.DropAnswer:
                    Interlocked.Increment(ref Sent);
                    await _inner.Send(request, cancellation);
                    throw new TransportException("answer lost");
                case Fault.Double:
                    Interlocked.Add(ref Sent, 2);
                    await _inner.Send(request, cancellation);
                    return await _inner.Send(request, cancellation);
                case Fault.Slow:
                    await Task.Delay(150, cancellation);
                    Interlocked.Increment(ref Sent);
                    return await _inner.Send(request, cancellation);
                case Fault.Late:
                    lock (LateDeliveries)
                        LateDeliveries.Add(Task.Run(async () =>
                        {
                            await Task.Delay(300);
                            Interlocked.Increment(ref Sent);
                            await _inner.Send(request, CancellationToken.None);
                        }));
                    throw new TransportException("timed out");
                default:
                    Interlocked.Increment(ref Sent);
                    return await _inner.Send(request, cancellation);
            }
        }
    }

    private sealed class TextJson : IJson
    {
        private static readonly JsonSerializerOptions Options = new() { IncludeFields = true };
        public string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
        public T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Options)!;
    }

    private sealed class MemoryStore : IClientStore
    {
        public StoredAccount? Account;
        public PendingFight? Pending;
        public StoredAccount LoadAccount() => Account!;
        public void SaveAccount(StoredAccount account) => Account = account;
        public PendingFight LoadPendingFight() => Pending!;
        public void SavePendingFight(PendingFight pending) => Pending = pending;
        public void ClearPendingFight() => Pending = null;
    }

    // The host's fake clock for the token's time; waits recorded and skipped.
    private sealed class InstantClock : IClock
    {
        private readonly FakeClock _clock;
        public readonly List<TimeSpan> Waits = new();
        // How far the phone's clock is from the server's (players set their clocks: THREATS.md T18).
        public TimeSpan Skew;
        public InstantClock(FakeClock clock) => _clock = clock;
        public DateTimeOffset UtcNow => _clock.GetUtcNow() + Skew;

        public Task Delay(TimeSpan delay, CancellationToken cancellation)
        {
            lock (Waits)
                Waits.Add(delay);
            return Task.CompletedTask;
        }
    }

    private sealed record Rig(TestHost Host, FaultyTransport Network, InstantClock Clock, MemoryStore Store, ArenaClient Client)
    {
        public ArenaClient Restart() => new(Network, new TextJson(), Clock, Store);
    }

    private static async Task<Rig> Start()
    {
        TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false");
        var network = new FaultyTransport(new HttpClientTransport(host.Client));
        var clock = new InstantClock(host.Clock);
        var store = new MemoryStore();
        return new Rig(host, network, clock, store, new ArenaClient(network, new TextJson(), clock, store));
    }

    private static async Task<FightRequest> ReadyToFight(Rig rig)
    {
        Assert.That((await rig.Client.CreateAccount()).IsOk);
        Assert.That((await rig.Client.SetDefence(DefenceTicketTests.Vanguard())).IsOk);
        CallResult<OpponentsReply> offer = await rig.Client.Opponents();
        return new FightRequest
        {
            offerId = offer.Value.offerId, opponentId = offer.Value.opponents[0].opponentId, build = DefenceTicketTests.Ilya(),
            rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
        };
    }

    private static (long fights, int tickets) Counts(Rig rig) =>
        rig.Host.App.Services.GetRequiredService<IStore>().Read(s =>
            (s.CountFights(), s.TicketsUsed(rig.Store.Account!.playerId, Tickets.Day(rig.Host.Clock.GetUtcNow()))));

    [TestCase(new[] { Fault.DropAnswer })]
    [TestCase(new[] { Fault.DropAnswer, Fault.DropAnswer, Fault.DropAnswer })]
    [TestCase(new[] { Fault.Double })]
    [TestCase(new[] { Fault.Slow })]
    [TestCase(new[] { Fault.DropRequest, Fault.DropAnswer, Fault.Double })]
    [TestCase(new[] { Fault.Late, Fault.Late, Fault.Pass })]
    public async Task AFightIsFoughtOnceWhateverTheNetworkDoes(Fault[] faults)
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            FightRequest request = await ReadyToFight(rig);
            rig.Network.Next(faults);
            CallResult<FightReply> result = await rig.Client.Fight(request);
            Assert.That(result.Outcome, Is.EqualTo(CallOutcome.Ok), result.ErrorCode);
            Assert.That(rig.Client.HasPendingFight, Is.False, "an answer clears the pending fight");
            await Task.WhenAll(rig.Network.LateDeliveries);
            Assert.That(Counts(rig), Is.EqualTo((1L, 1)), "one fight, one ticket");
            Assert.That(rig.Network.Sent, Is.GreaterThanOrEqualTo(1));
        }
    }

    // No network: the call ends Offline (no exception) and the fight stays pending; after a restart of the app with the
    // network back, resuming sends the same key and the server makes the fight once.
    [Test]
    public async Task OfflineIsAStateAndAPendingFightSurvivesARestart()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            FightRequest request = await ReadyToFight(rig);
            // The first try reaches the server and its answer is lost; then the network goes away.
            rig.Network.Next(Fault.DropAnswer, Fault.Offline, Fault.Offline, Fault.Offline);
            CallResult<FightReply> offline = await rig.Client.Fight(request);
            Assert.That(offline.Outcome, Is.EqualTo(CallOutcome.Offline));
            Assert.That(rig.Client.HasPendingFight, Is.True);
            Assert.That(Counts(rig), Is.EqualTo((1L, 1)), "the first try reached the server");

            ArenaClient restarted = rig.Restart();
            CallResult<FightReply> resumed = (await restarted.ResumePendingFight())!;
            Assert.That(resumed.Outcome, Is.EqualTo(CallOutcome.Ok));
            Assert.That(restarted.HasPendingFight, Is.False);
            Assert.That(Counts(rig), Is.EqualTo((1L, 1)), "the resume got the fight already made");
            Assert.That(await restarted.ResumePendingFight(), Is.Null, "nothing left to resume");

            rig.Network.AllOffline = true;
            CallResult<TicketsReply> nothing = await restarted.Tickets();
            Assert.That(nothing.Outcome, Is.EqualTo(CallOutcome.Offline));
        }
    }

    [Test]
    public async Task RetriesBackOffExponentially()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            rig.Clock.Waits.Clear();
            rig.Network.Next(Fault.DropRequest, Fault.DropRequest, Fault.DropRequest);
            CallResult<AccountReply> me = await rig.Client.Account();
            Assert.That(me.IsOk);
            Assert.That(rig.Clock.Waits, Has.Count.EqualTo(3));
            for (int i = 0; i < 3; i++)
                Assert.That(rig.Clock.Waits[i].TotalMilliseconds, Is.InRange(250 * Math.Pow(2, i), 500 * Math.Pow(2, i)), $"wait {i}");
            rig.Network.Next(Fault.DropRequest, Fault.DropRequest, Fault.DropRequest, Fault.DropRequest);
            Assert.That((await rig.Client.Account()).Outcome, Is.EqualTo(CallOutcome.Offline), "four tries, then offline");
        }
    }

    [Test]
    public async Task ASaveUploadWithALostAnswerIsNotAConflict()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            rig.Network.Next(Fault.DropAnswer);
            CallResult<SaveUploadReply> uploaded = await rig.Client.UploadSave(0, new byte[] { 1, 2, 3 });
            Assert.That(uploaded.IsOk, uploaded.ErrorCode);
            Assert.That(uploaded.Value.header.revision, Is.EqualTo(1));
            CallResult<SaveUploadReply> stale = await rig.Client.UploadSave(0, new byte[] { 9 });
            Assert.That((stale.Outcome, stale.ErrorCode), Is.EqualTo((CallOutcome.Refused, ErrorCodes.SaveConflict)));
            Assert.That(stale.Conflict.server.revision, Is.EqualTo(1), "the conflict carries both headers");
        }
    }

    [Test]
    public async Task ACollectRetriedOrDoubledIsOneCollect()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            IStore store = rig.Host.App.Services.GetRequiredService<IStore>();
            store.Write(s =>
            {
                s.InsertClaim(new ClaimRecord("c1", rig.Store.Account!.playerId, "week", "2026-12-14", "forge_seal:1", rig.Host.Clock.GetUtcNow(), null));
                return 0;
            });
            rig.Network.Next(Fault.Double, Fault.DropAnswer);
            CallResult<ClaimView> first = await rig.Client.Collect("c1");
            CallResult<ClaimView> second = await rig.Client.Collect("c1");
            Assert.That((first.IsOk, second.IsOk, first.Value.claimId, second.Value.claimId), Is.EqualTo((true, true, "c1", "c1")));
            Assert.That((await rig.Client.Claims()).Value.claims, Is.Empty);
        }
    }

    // The token is renewed before it expires, and again when the server refuses it early.
    [Test]
    public async Task TheTokenRenewsItself()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            Assert.That((await rig.Client.Account()).IsOk);
            rig.Host.Clock.Advance(TimeSpan.FromHours(23) + TimeSpan.FromMinutes(58));
            Assert.That((await rig.Client.Account()).IsOk, "renewed before the 24 hours ran out");
            rig.Host.Clock.Advance(TimeSpan.FromHours(30));
            Assert.That((await rig.Client.Account()).IsOk, "renewed after it expired");

            // Another device of the same account signs this one's tokens out: the next call signs in again.
            ArenaClient other = rig.Restart();
            Assert.That((await other.Account()).IsOk);
            IStore store = rig.Host.App.Services.GetRequiredService<IStore>();
            store.Write(s =>
            {
                s.RevokeSessions(rig.Store.Account!.playerId, rig.Host.Clock.GetUtcNow());
                return 0;
            });
            Assert.That((await rig.Client.Account()).IsOk, "a 401 renews once and retries");
        }
    }

    // Review of task 42: a 401 on a call that is never resent (a Play Games code works once) does not sign in again and
    // resend the code; it reads Refused, and the next call signs in again.
    [Test]
    public async Task ARefusedOneTimeCodeIsNotSentAgainAfterASignIn()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            Assert.That((await rig.Client.Account()).IsOk);
            IStore store = rig.Host.App.Services.GetRequiredService<IStore>();
            store.Write(s =>
            {
                s.RevokeSessions(rig.Store.Account!.playerId, rig.Host.Clock.GetUtcNow());
                return 0;
            });
            int sent = rig.Network.Sent;
            CallResult<AccountReply> link = await rig.Client.LinkPlayGames("one-time-code");
            Assert.That(link.Outcome, Is.EqualTo(CallOutcome.Refused));
            Assert.That(link.Status, Is.EqualTo(401));
            Assert.That(rig.Network.Sent - sent, Is.EqualTo(1), "the code went once: no sign-in, no resend");
            Assert.That((await rig.Client.Account()).IsOk, "the next call signs in again");
        }
    }

    [Test]
    public async Task NoAccountIsSignedOutAndAWrongSecretToo()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.Account()).Outcome, Is.EqualTo(CallOutcome.SignedOut));
            rig.Store.Account = new StoredAccount { playerId = Credentials.NewPlayerId(), secret = Credentials.NewSecret() };
            Assert.That((await rig.Client.Account()).Outcome, Is.EqualTo(CallOutcome.SignedOut));
        }
    }

    [Test]
    public async Task AStaleAppIsAskedToUpdate()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            CallResult<HandshakeReply> ok = await rig.Client.Handshake("1.0", CoreIdentity.RulesVersion, CoreIdentity.Hex(CoreIdentity.RulesHash));
            Assert.That(ok.IsOk);
            CallResult<HandshakeReply> stale = await rig.Client.Handshake("1.0", CoreIdentity.RulesVersion, "0000000000000000");
            Assert.That(stale.Outcome, Is.EqualTo(CallOutcome.UpdateRequired));
        }
    }

    // Task 16, finding 6 (review): the token's expiry was the server's time read against the phone's clock, so a phone
    // more than a day ahead signed in again before every call - hitting the sign-in limit and filling the sessions table.
    [TestCase(2)]
    [TestCase(-2)]
    public async Task APhoneClockDaysOffSignsInOnce(int days)
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            rig.Clock.Skew = TimeSpan.FromDays(days);
            for (int i = 0; i < 6; i++)
                Assert.That((await rig.Client.Tickets()).Outcome, Is.EqualTo(CallOutcome.Refused).Or.EqualTo(CallOutcome.Ok));
            Assert.That(AttackTests.CountSessions(rig.Host), Is.EqualTo(1));
        }
    }

    // Task 16, finding 7 (review): a pending fight was forgotten on any outcome but Offline - also when the request never
    // reached the server (a busy sign-in, or 503s to the end of the retries). A fight that had been made, whose answer
    // was lost, then could never be shown: its ticket spent, its result unknown to the phone.
    [Test]
    public async Task APendingFightSurvivesABusyServer()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            FightRequest request = await ReadyToFight(rig);
            rig.Network.Next(Fault.DropAnswer, Fault.Offline, Fault.Offline, Fault.Offline);
            Assert.That((await rig.Client.Fight(request)).Outcome, Is.EqualTo(CallOutcome.Offline));
            Assert.That(Counts(rig).fights, Is.EqualTo(1));

            // The app restarts; the server is busy through every sign-in try.
            ArenaClient restarted = rig.Restart();
            rig.Network.Next(Fault.Busy, Fault.Busy, Fault.Busy, Fault.Busy);
            Assert.That((await restarted.ResumePendingFight()).IsOk, Is.False);
            Assert.That(restarted.HasPendingFight, Is.True, "the request never reached the server");

            // And busy through every fight try: still pending.
            rig.Network.Next(Fault.Pass, Fault.Busy, Fault.Busy, Fault.Busy, Fault.Busy);
            Assert.That((await restarted.ResumePendingFight()).IsOk, Is.False);
            Assert.That(restarted.HasPendingFight, Is.True, "no answer to the fight itself");

            // Once the server answers, the fight made the first time comes back, and nothing is pending.
            CallResult<FightReply> shown = await restarted.ResumePendingFight();
            Assert.That(shown.IsOk, Is.True);
            Assert.That(restarted.HasPendingFight, Is.False);
            Assert.That(Counts(rig).fights, Is.EqualTo(1));

            // A new fight is refused while one is pending, instead of overwriting its key.
            CallResult<OpponentsReply> offer = await restarted.Opponents();
            request.offerId = offer.Value.offerId;
            request.opponentId = offer.Value.opponents[0].opponentId;
            rig.Network.Next(Fault.DropRequest, Fault.Offline, Fault.Offline, Fault.Offline);
            Assert.That((await restarted.Fight(request)).Outcome, Is.EqualTo(CallOutcome.Offline));
            string key = rig.Store.Pending!.key;
            CallResult<FightReply> second = await restarted.Fight(request);
            Assert.That(second.ErrorCode, Is.EqualTo(ArenaClient.FightPendingCode));
            Assert.That(rig.Store.Pending!.key, Is.EqualTo(key));
        }
    }

    // Task 16 (T13 follow-up): the client backed off 0.5-4 s against a rate limit whose window is a minute or an hour,
    // spending its tries inside the window; it now waits what Retry-After says, or gives the wait back when it is
    // longer than its own longest delay.
    [Test]
    public async Task ARateLimitIsWaitedOutOrHandedBack()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            Assert.That((await rig.Client.Tickets()).IsOk);
            rig.Clock.Waits.Clear();
            rig.Network.Next(Fault.LimitedBriefly);
            Assert.That((await rig.Client.Tickets()).IsOk);
            Assert.That(rig.Clock.Waits, Is.EqualTo(new[] { TimeSpan.FromSeconds(2) }));

            rig.Clock.Waits.Clear();
            rig.Network.Next(Fault.LimitedAMinute, Fault.LimitedAMinute, Fault.LimitedAMinute, Fault.LimitedAMinute);
            CallResult<TicketsReply> limited = await rig.Client.Tickets();
            Assert.That(limited.Outcome, Is.EqualTo(CallOutcome.Refused));
            Assert.That(limited.ErrorCode, Is.EqualTo(ErrorCodes.RateLimited));
            Assert.That(limited.RetryAfter, Is.EqualTo(TimeSpan.FromMinutes(1)));
            Assert.That(rig.Clock.Waits, Is.Empty, "no try is spent inside the window");
        }
    }

    // The same against the real limiter, through HttpClientTransport: the minute window comes back as the wait.
    [Test]
    public async Task TheRealLimitersWaitReachesTheGame()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:Limits:PerToken"] = "3");
        var clock = new InstantClock(host.Clock);
        var client = new ArenaClient(new HttpClientTransport(host.Client), new TextJson(), clock, new MemoryStore());
        Assert.That((await client.CreateAccount()).IsOk);
        CallResult<TicketsReply> last = null!;
        for (int i = 0; i < 5 && (last = await client.Tickets()).IsOk; i++)
        {
        }
        Assert.That(last.ErrorCode, Is.EqualTo(ErrorCodes.RateLimited));
        Assert.That(last.RetryAfter, Is.GreaterThan(TimeSpan.Zero).And.LessThanOrEqualTo(TimeSpan.FromMinutes(1)));
        Assert.That(clock.Waits, Is.Empty);
    }

    // T37: a new secret is made on the phone and stored before it is sent, so a lost answer locks no one out.
    [Test]
    public async Task ANewSecretSurvivesALostAnswer()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            Assert.That((await rig.Client.Tickets()).IsOk);
            string first = rig.Store.Account!.secret;

            // The server takes the new secret; its answer is lost, and so is every retry.
            rig.Network.Next(Fault.DropAnswer, Fault.Offline, Fault.Offline, Fault.Offline);
            Assert.That((await rig.Client.RenewSecret()).Outcome, Is.EqualTo(CallOutcome.Offline));
            string pending = rig.Store.Account!.pendingSecret;
            Assert.That(pending, Has.Length.EqualTo(64));

            // The app restarts: the old secret is refused, the pending one signs in and becomes the secret.
            ArenaClient restarted = rig.Restart();
            Assert.That((await restarted.Tickets()).IsOk);
            Assert.That(rig.Store.Account!.secret, Is.EqualTo(pending));
            Assert.That(rig.Store.Account!.pendingSecret, Is.Empty);

            // A plain renewal; then the old secret is refused by the server itself.
            Assert.That((await restarted.RenewSecret()).IsOk);
            Assert.That(rig.Store.Account!.secret, Is.Not.EqualTo(pending).And.Not.EqualTo(first));
            HttpResponseMessage old = await rig.Host.Client.PostAsync("/v1/sessions", System.Net.Http.Json.JsonContent.Create(
                new SessionRequest { playerId = rig.Store.Account!.playerId, secret = pending }, options: new JsonSerializerOptions { IncludeFields = true }));
            Assert.That((int)old.StatusCode, Is.EqualTo(401));
            Assert.That((await restarted.Tickets()).IsOk);

            Assert.That((await restarted.SignOutEverywhere()).IsOk);
            Assert.That((await restarted.Tickets()).IsOk);
        }
    }

    // Review 2, finding 1: a renewal that ended in 401 (its token revoked by the renewal itself, the answer lost) dropped
    // the pending secret, though the server may already hold it - the account was then locked out for good.
    [Test]
    public async Task ARenewalRefusedWith401KeepsThePendingSecret()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            Assert.That((await rig.Client.Tickets()).IsOk);
            rig.Network.Next(Fault.Unauthorized, Fault.Pass, Fault.Unauthorized);
            CallResult<Empty> renewal = await rig.Client.RenewSecret();
            Assert.That(renewal.Status, Is.EqualTo(401));
            Assert.That(rig.Store.Account!.pendingSecret, Has.Length.EqualTo(64));
            // Nothing reached the server, so the old secret still signs in, and the next renewal reuses the pending one.
            string pending = rig.Store.Account!.pendingSecret;
            Assert.That((await rig.Client.RenewSecret()).IsOk);
            Assert.That(rig.Store.Account!.secret, Is.EqualTo(pending));
        }
    }

    // Review 2, findings 3 and 8: a pending fight was dropped when the sign-in before it ended SignedOut (the server never
    // saw the fight), and a fight answered 5xx for good blocked fighting with no way out. Now SignedOut keeps it, and the
    // game can give one up with DiscardPendingFight.
    [Test]
    public async Task APendingFightOutlivesASignedOutAndCanBeGivenUp()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            FightRequest request = await ReadyToFight(rig);
            rig.Network.Next(Fault.DropRequest, Fault.Offline, Fault.Offline, Fault.Offline);
            Assert.That((await rig.Client.Fight(request)).Outcome, Is.EqualTo(CallOutcome.Offline));

            // The restarted app's sign-in is refused (its secret no longer matches): signed out, the fight still pending.
            string secret = rig.Store.Account!.secret;
            rig.Store.Account!.secret = new string('0', 64);
            ArenaClient restarted = rig.Restart();
            Assert.That((await restarted.ResumePendingFight()).Outcome, Is.EqualTo(CallOutcome.SignedOut));
            Assert.That(restarted.HasPendingFight, Is.True);

            rig.Store.Account!.secret = secret;
            restarted.DiscardPendingFight();
            Assert.That(restarted.HasPendingFight, Is.False);
            Assert.That((await restarted.Fight(request)).IsOk, Is.True);
        }
    }

    // Task 17 (e): CreateAccount overwrote the stored account, losing the old one for good.
    [Test]
    public async Task CreatingAnAccountNeverOverwritesTheStoredOne()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            StoredAccount first = rig.Store.Account!;
            int sent = rig.Network.Sent;
            CallResult<CreateAccountReply> again = await rig.Client.CreateAccount();
            Assert.That(again.Outcome, Is.EqualTo(CallOutcome.Refused));
            Assert.That(again.ErrorCode, Is.EqualTo(ArenaClient.AccountExistsCode));
            Assert.That(rig.Store.Account!.playerId, Is.EqualTo(first.playerId));
            Assert.That(rig.Store.Account!.secret, Is.EqualTo(first.secret));
            Assert.That(rig.Network.Sent, Is.EqualTo(sent), "nothing sent");
        }
    }

    // Task 17 (f): the README says a name redraw is not retried (a resend would draw twice); the code retried it.
    [Test]
    public async Task ANameRedrawIsNotRetried()
    {
        Rig rig = await Start();
        await using (rig.Host)
        {
            Assert.That((await rig.Client.CreateAccount()).IsOk);
            Assert.That((await rig.Client.Account()).IsOk);
            int sent = rig.Network.Sent;
            rig.Network.Next(Fault.DropAnswer, Fault.Pass, Fault.Pass);
            Assert.That((await rig.Client.RedrawName()).Outcome, Is.EqualTo(CallOutcome.Offline));
            Assert.That(rig.Network.Sent - sent, Is.EqualTo(1), "one send, no retry");
        }
    }
}
