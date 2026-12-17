using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Arena;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Ranked fights (docs/73 task 07).
public sealed class FightTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    private static readonly DateTimeOffset At = new(2026, 12, 14, 9, 30, 0, TimeSpan.Zero);

    private sealed record Fighter(CreateAccountReply Account, SessionReply Session);

    private static async Task<Fighter> WithDefence(TestHost host, BuildData build)
    {
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        HttpResponseMessage set = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = build }));
        Assert.That(set.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        return new Fighter(account, session);
    }

    internal static async Task<OpponentsReply> Offer(TestHost host, string token, bool refresh = false)
    {
        HttpResponseMessage response = await host.Client.SendAsync(refresh
            ? AccountTests.Authorized(HttpMethod.Post, "/v1/arena/opponents/refresh", token)
            : AccountTests.Authorized(HttpMethod.Get, "/v1/arena/opponents", token));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        return (await response.Content.ReadFromJsonAsync<OpponentsReply>(Json))!;
    }

    // The first card of the current offer that matches (refreshing until one does), as a fight request.
    private static async Task<FightRequest> Offered(TestHost host, string token, Func<OpponentCard, bool>? which = null, BuildData? build = null)
    {
        OpponentsReply offer = await Offer(host, token);
        for (int i = 0; i < 20; i++)
        {
            OpponentCard? card = offer.opponents.FirstOrDefault(which ?? (_ => true));
            if (card is not null)
                return Request(card.opponentId, build, offer.offerId);
            offer = await Offer(host, token, refresh: true);
        }
        Assert.Fail("no offered opponent matched");
        return null!;
    }

    private static FightRequest Request(string opponentId, BuildData? build = null, string offerId = "") => new()
    {
        offerId = offerId,
        opponentId = opponentId,
        build = build ?? DefenceTicketTests.Vanguard(),
        rulesVersion = CoreIdentity.RulesVersion,
        rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
    };

    private static async Task<HttpResponseMessage> Fight(TestHost host, string token, FightRequest request, string? key)
    {
        HttpRequestMessage message = AccountTests.Authorized(HttpMethod.Post, "/v1/arena/fights", token, request);
        if (key is not null)
            message.Headers.Add("Idempotency-Key", key);
        return await host.Client.SendAsync(message);
    }

    private static async Task<string> Code(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code;

    [Test]
    public async Task TheServerDecidesAndBothSidesReadIt()
    {
        await using TestHost host = await TestHost.Start();
        Fighter a = await WithDefence(host, DefenceTicketTests.Vanguard());
        Fighter b = await WithDefence(host, DefenceTicketTests.Ilya());
        HttpResponseMessage response = await Fight(host, a.Session.token,
            await Offered(host, a.Session.token, c => c.opponentId == b.Account.playerId), "k1");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        FightReply reply = (await response.Content.ReadFromJsonAsync<FightReply>(Json))!;
        Assert.That(reply.winner, Is.AnyOf("attacker", "defender", "draw"));
        Assert.That(reply.attacker.playerId, Is.EqualTo(a.Account.playerId));
        Assert.That(reply.defender.playerId, Is.EqualTo(b.Account.playerId));
        Assert.That(reply.defender.displayName, Is.EqualTo(b.Account.displayName));
        Assert.That(reply.defender.build.heroId, Is.EqualTo(ArenaRules.Ilya), "the defence as stored");
        Assert.That(reply.rulesHash, Is.EqualTo(CoreIdentity.Hex(CoreIdentity.RulesHash)));
        Assert.That(reply.ticketsLeft, Is.EqualTo(4));
        Assert.That(reply.eventLogVersion, Is.AnyOf(EventLogCodec.Compact, EventLogCodec.Wide), "version 2, or 3 when a kind needs it");
        Assert.That(reply.why, Has.All.StartWith(reply.winner == "attacker" ? "attacker:" : "defender:"), "the why is the winner's");
        if (reply.winner == "draw")
            Assert.That(reply.why, Is.Empty);

        // The log the phone plays is the fight: replayed, it gives the server's rounds and fingerprint.
        DuelLog log = EventLogCodec.Decode(Convert.FromBase64String(reply.eventLog));
        Assert.That(CoreIdentity.Hex(log.Fingerprint()), Is.EqualTo(reply.fingerprint));
        List<DuelReplayRound> rounds = DuelReplay.Play(log);
        Assert.That(rounds.Count(r => r.Winner == 0), Is.EqualTo(reply.attackerRounds));
        Assert.That(rounds.Count(r => r.Winner == 1), Is.EqualTo(reply.defenderRounds));

        foreach (Fighter who in new[] { a, b })
        {
            HttpResponseMessage read = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, $"/v1/arena/fights/{reply.fightId}", who.Session.token));
            Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await read.Content.ReadFromJsonAsync<FightReply>(Json))!.fingerprint, Is.EqualTo(reply.fingerprint));
        }
        Fighter c = await WithDefence(host, DefenceTicketTests.Vanguard());
        HttpResponseMessage stranger = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, $"/v1/arena/fights/{reply.fightId}", c.Session.token));
        Assert.That(stranger.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "only its two players see a fight");

        HttpResponseMessage history = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/fights", b.Session.token));
        FightSummary summary = (await history.Content.ReadFromJsonAsync<FightHistoryReply>(Json))!.fights.Single();
        Assert.That((summary.fightId, summary.side, summary.opponentName), Is.EqualTo((reply.fightId, "defender", a.Account.displayName)));
    }

    [Test]
    public async Task ARivalIsFoughtAndMarked()
    {
        await using TestHost host = await TestHost.Start();
        Fighter a = await WithDefence(host, DefenceTicketTests.Vanguard());
        // Alone on the server, A's offer is all rivals, marked as such, with their names and builds.
        OpponentsReply offer = await Offer(host, a.Session.token);
        Assert.That(offer.opponents, Has.Length.EqualTo(3).And.All.Matches<OpponentCard>(c => c.isRival));
        OpponentCard card = offer.opponents[0];
        Assert.That(FightService.TryRival(card.opponentId, out int index), Is.True);
        Assert.That(card.displayName, Is.EqualTo(ArenaRivals.Name(index)));
        HttpResponseMessage response = await Fight(host, a.Session.token, Request(card.opponentId, null, offer.offerId), "r7");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        FightReply reply = (await response.Content.ReadFromJsonAsync<FightReply>(Json))!;
        Assert.That(reply.defender.isRival, Is.True);
        Assert.That(reply.defender.playerId, Is.Empty);
        Assert.That(reply.defender.displayName, Is.EqualTo(ArenaRivals.Name(index)));
        Assert.That(RankedBuilds.ToJson(reply.defender.build), Is.EqualTo(RankedBuilds.ToJson(RankedBuilds.Data(ArenaRivals.Ranked(2026, index)))));
        Assert.That(RankedBuilds.ToJson(card.build), Is.EqualTo(RankedBuilds.ToJson(reply.defender.build)), "the card showed the build fought");
        HttpResponseMessage history = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/fights", a.Session.token));
        FightSummary summary = (await history.Content.ReadFromJsonAsync<FightHistoryReply>(Json))!.fights.Single();
        Assert.That((summary.opponentIsRival, summary.opponentName), Is.EqualTo((true, ArenaRivals.Name(index))));
        foreach (string bad in new[] { "rival-1000", "rival--1", "rival-07", "rival-", "rival-x", offer.opponents[1].opponentId + "0" })
        {
            HttpResponseMessage refused = await Fight(host, a.Session.token, Request(bad, null, offer.offerId), "bad-" + bad.Length);
            Assert.That(await Code(refused), Is.EqualTo(ErrorCodes.OpponentNotOffered), bad);
        }
    }

    [Test]
    public async Task FiveTicketsADay()
    {
        await using TestHost host = await TestHost.Start();
        Fighter a = await WithDefence(host, DefenceTicketTests.Vanguard());
        for (int i = 0; i < Tickets.PerDay; i++)
        {
            HttpResponseMessage ok = await Fight(host, a.Session.token, await Offered(host, a.Session.token), "k" + i);
            Assert.That((await ok.Content.ReadFromJsonAsync<FightReply>(Json))!.ticketsLeft, Is.EqualTo(Tickets.PerDay - 1 - i));
        }
        HttpResponseMessage empty = await Fight(host, a.Session.token, await Offered(host, a.Session.token), "k9");
        Assert.That(empty.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That(await Code(empty), Is.EqualTo(ErrorCodes.TicketEmpty));
        host.Clock.Advance(TimeSpan.FromHours(15)); // past 00:00 UTC, inside the token's 24 hours
        HttpResponseMessage next = await Fight(host, a.Session.token, await Offered(host, a.Session.token), "k10");
        Assert.That(next.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task TheSameKeyIsOneFightAndOneTicket()
    {
        await using TestHost host = await TestHost.Start();
        Fighter a = await WithDefence(host, DefenceTicketTests.Vanguard());
        OpponentsReply offer = await Offer(host, a.Session.token);
        FightRequest request = Request(offer.opponents[0].opponentId, null, offer.offerId);
        FightReply first = (await (await Fight(host, a.Session.token, request, "same")).Content.ReadFromJsonAsync<FightReply>(Json))!;
        FightReply again = (await (await Fight(host, a.Session.token, request, "same")).Content.ReadFromJsonAsync<FightReply>(Json))!;
        Assert.That(again.fightId, Is.EqualTo(first.fightId));
        Assert.That(again.seed, Is.EqualTo(first.seed));
        Assert.That(again.ticketsLeft, Is.EqualTo(4), "one ticket");
        HttpResponseMessage other = await Fight(host, a.Session.token, Request(offer.opponents[1].opponentId, null, offer.offerId), "same");
        Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await Code(other), Is.EqualTo(ErrorCodes.IdempotencyConflict));
    }

    [Test]
    public async Task TheSameKeyInParallelIsOneFight()
    {
        await using TestHost host = await TestHost.Start();
        Fighter a = await WithDefence(host, DefenceTicketTests.Vanguard());
        FightRequest request = await Offered(host, a.Session.token);
        HttpResponseMessage[] responses = await Task.WhenAll(Enumerable.Range(0, 16)
            .Select(_ => Fight(host, a.Session.token, request, "parallel")));
        string[] ids = await Task.WhenAll(responses.Select(async r =>
        {
            Assert.That(r.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            return (await r.Content.ReadFromJsonAsync<FightReply>(Json))!.fightId;
        }));
        Assert.That(ids.Distinct().Count(), Is.EqualTo(1));
        IStore store = host.App.Services.GetRequiredService<IStore>();
        Assert.That(store.Read(s => s.TicketsUsed(a.Account.playerId, Tickets.Day(host.Clock.GetUtcNow()))), Is.EqualTo(1));
        Assert.That(store.Read(s => s.CountFights()), Is.EqualTo(1));
    }

    // A process killed inside the fight's transaction leaves no fight and no spent ticket, and the retry makes exactly
    // one; a process killed after the commit leaves the fight, and the retry gets the same fight back.
    [Test]
    public async Task AfterACrashTheKeyStillMeansOneFight()
    {
        using var open = new TempDatabase();
        await StoreTests.RunAndKill(open.Path, "fight-open");
        SqliteStore store = SqliteStore.OpenAndMigrate(open.Path);
        string day = Tickets.Day(DateTimeOffset.UtcNow);
        Assert.That(store.Read(s => s.CountFights()), Is.EqualTo(0));
        Assert.That(store.Read(s => s.TicketsUsed("crash-attacker", day)), Is.EqualTo(0));
        var fights = new FightService(store, TimeProvider.System, 2026);
        // The offer was made and committed before the fight's transaction began; the retry carries it.
        FightRequest request = Request("crash-defender", null, store.Read(s => s.FindOffer("crash-attacker"))!.OfferId);
        FightService.Outcome retried = fights.Fight("crash-attacker", request, "k1");
        Assert.That(retried.Reply, Is.Not.Null);
        Assert.That(fights.Fight("crash-attacker", request, "k1").Reply!.fightId, Is.EqualTo(retried.Reply!.fightId));
        Assert.That(store.Read(s => (s.CountFights(), s.TicketsUsed("crash-attacker", day))), Is.EqualTo((1L, 1)));

        using var committed = new TempDatabase();
        string ready = await StoreTests.RunAndKill(committed.Path, "fight-commit");
        string fightId = ready["ready ".Length..];
        SqliteStore after = SqliteStore.OpenAndMigrate(committed.Path);
        var again = new FightService(after, TimeProvider.System, 2026);
        FightRequest same = Request("crash-defender", null, after.Read(s => s.FindOffer("crash-attacker"))!.OfferId);
        Assert.That(again.Fight("crash-attacker", same, "k1").Reply!.fightId, Is.EqualTo(fightId));
        Assert.That(after.Read(s => (s.CountFights(), s.TicketsUsed("crash-attacker", day))), Is.EqualTo((1L, 1)));
    }

    [Test]
    public async Task BadFightRequestsAreRefused()
    {
        await using TestHost host = await TestHost.Start();
        Fighter a = await WithDefence(host, DefenceTicketTests.Vanguard());
        Fighter b = await WithDefence(host, DefenceTicketTests.Ilya());
        CreateAccountReply bare = await AccountTests.CreateAccount(host.Client);
        SessionReply bareSession = await AccountTests.SignIn(host.Client, bare);

        OpponentsReply offer = await Offer(host, a.Session.token);
        FightRequest Offered(string opponent, BuildData? build = null) => Request(opponent, build, offer.offerId);
        Assert.That((await Fight(host, a.Session.token, Request(b.Account.playerId), null)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), "no key");
        Assert.That((await Fight(host, a.Session.token, Request(b.Account.playerId), "has space")).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That((await Fight(host, a.Session.token, Request(b.Account.playerId), new string('k', 65))).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        FightRequest stale = Request(b.Account.playerId);
        stale.rulesHash = "0000000000000000";
        stale.offerId = offer.offerId;
        Assert.That(await Code(await Fight(host, a.Session.token, stale, "s1")), Is.EqualTo(ErrorCodes.UpdateRequired));
        BuildData repaired = DefenceTicketTests.Vanguard();
        repaired.weaponId = "weapon_nothing";
        Assert.That(await Code(await Fight(host, a.Session.token, Offered(b.Account.playerId, repaired), "s2")), Is.EqualTo(ErrorCodes.InvalidBuild));
        Assert.That(await Code(await Fight(host, a.Session.token, Offered(a.Account.playerId), "s3")), Is.EqualTo(ErrorCodes.OpponentNotOffered), "self");
        Assert.That(await Code(await Fight(host, a.Session.token, Offered(Credentials.NewPlayerId()), "s4")), Is.EqualTo(ErrorCodes.OpponentNotOffered), "unknown");
        Assert.That(await Code(await Fight(host, a.Session.token, Offered(bare.playerId), "s5")), Is.EqualTo(ErrorCodes.OpponentNotOffered), "no defence");
        Assert.That(await Code(await Fight(host, bareSession.token, Offered(a.Account.playerId), "s6")), Is.EqualTo(ErrorCodes.NoDefence));
        string offered = offer.opponents[0].opponentId;
        Assert.That(await Code(await Fight(host, a.Session.token, Request(offered, null, "o0000000000000000"), "s7")),
            Is.EqualTo(ErrorCodes.OpponentNotOffered), "another offer's id");
        Assert.That(await Code(await Fight(host, a.Session.token, Request(offered), "s8")), Is.EqualTo(ErrorCodes.OpponentNotOffered), "no offer id");
        IStore store = host.App.Services.GetRequiredService<IStore>();
        Assert.That(store.Read(s => s.TicketsUsed(a.Account.playerId, Tickets.Day(host.Clock.GetUtcNow()))), Is.EqualTo(0),
            "no refused request spends a ticket");
    }

    // 1,000 stored fights replay bit for bit: the stored sides re-resolved and played on the stored seed give the stored
    // fingerprint, the same events as the stored log, and DuelReplay reads the stored log to the same rounds.
    [Test]
    public void AThousandStoredFightsReplayBitForBit()
    {
        using var db = new TempDatabase();
        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        var clock = new FakeClock(At);
        var fights = new FightService(store, clock, 2026);
        var builds = new[] { DefenceTicketTests.Vanguard(), DefenceTicketTests.Ilya() };
        const int players = 100;
        store.Write(s =>
        {
            for (int p = 0; p < players; p++)
            {
                string id = "p" + p.ToString("D32");
                s.InsertPlayer(new PlayerRecord(id, "Player " + p, At));
                BuildData build = p % 3 == 0 ? RankedBuilds.Data(ArenaRivals.Ranked(9, p)) : builds[p % 2];
                s.SetDefence(new DefenceRecord(id, RankedBuilds.ToJson(build), "0", 2, At));
            }
            return 0;
        });
        var made = new List<string>();
        for (int day = 0; day < 2; day++)
        {
            for (int p = 0; p < players; p++)
            {
                for (int t = 0; t < Tickets.PerDay; t++)
                {
                    string id = "p" + p.ToString("D32");
                    OfferRecord offer = fights.Offer(id, refresh: false).offer!;
                    string opponent = offer.Opponents.Except(offer.Fought).First();
                    BuildData attack = RankedBuilds.Data(ArenaRivals.Ranked(11, p * 10 + t));
                    FightService.Outcome outcome = fights.Fight(id, Request(opponent, attack, offer.OfferId), $"d{day}-{t}");
                    Assert.That(outcome.Reply, Is.Not.Null, outcome.Message);
                    made.Add(outcome.Reply!.fightId);
                }
            }
            clock.Advance(TimeSpan.FromDays(1));
        }
        Assert.That(made, Has.Count.EqualTo(1000));
        Assert.That(made, Is.Unique);

        foreach (string fightId in made)
        {
            (FightRecord fight, MatchRecord match, IReadOnlyList<FightSideRecord> sides) = store.Read(s =>
                (s.FindFight(fightId)!, s.FindMatch(fightId)!, s.FightSides(fightId)));
            ArenaRules rules = ArenaRules.Current;
            Assert.That(match.RulesVersion, Is.EqualTo(rules.Version));
            ArenaFighter a = ArenaResolver.Resolve(RankedBuilds.Check(RankedBuilds.FromJson(sides[0].BuildJson), rules).build!, rules);
            ArenaFighter b = ArenaResolver.Resolve(RankedBuilds.Check(RankedBuilds.FromJson(sides[1].BuildJson), rules).build!, rules);
            var log = new DuelLog();
            DuelMatch replayed = DuelCore.BestOfThree(a, b, match.Seed, log);
            Assert.That(CoreIdentity.Hex(replayed.Fingerprint), Is.EqualTo(match.Fingerprint), fightId);
            Assert.That(replayed.Winner, Is.EqualTo(fight.Winner), fightId);
            Assert.That((replayed.WinsA, replayed.WinsB), Is.EqualTo((match.AttackerRounds, match.DefenderRounds)), fightId);

            DuelLog stored = EventLogCodec.Decode(match.EventLog);
            Assert.That(stored.Events, Is.EqualTo(log.Events), fightId);
            Assert.That(CoreIdentity.Hex(stored.Fingerprint()), Is.EqualTo(match.Fingerprint), fightId);
            List<DuelReplayRound> rounds = DuelReplay.Play(stored);
            Assert.That(rounds.Select(r => r.Winner), Is.EqualTo(replayed.Rounds.Select(r => r.Winner)), fightId);
        }
    }
}
