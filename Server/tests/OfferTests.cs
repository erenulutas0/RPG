using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Offers and the hidden rating through the host (docs/73 task 09).
public sealed class OfferTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private static async Task<(CreateAccountReply account, SessionReply session)> WithDefence(TestHost host, BuildData build)
    {
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token, new DefenceRequest { build = build }));
        return (account, session);
    }

    private static async Task<HttpResponseMessage> FightCard(TestHost host, string token, string offerId, string opponentId, string key)
    {
        HttpRequestMessage message = AccountTests.Authorized(HttpMethod.Post, "/v1/arena/fights", token, new FightRequest
        {
            offerId = offerId, opponentId = opponentId, build = DefenceTicketTests.Vanguard(),
            rulesVersion = Cryptforge.Server.Rules.CoreIdentity.RulesVersion,
            rulesHash = Cryptforge.Server.Rules.CoreIdentity.Hex(Cryptforge.Server.Rules.CoreIdentity.RulesHash),
        });
        message.Headers.Add("Idempotency-Key", key);
        return await host.Client.SendAsync(message);
    }

    [Test]
    public async Task NoDefenceNoOffer()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        HttpResponseMessage response = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/opponents", session.token));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnprocessableEntity));
        Assert.That((await response.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.NoDefence));
    }

    // Offers are never the player itself, the same offer comes back until it is used up, and a refresh never brings back
    // a foe already offered today; the next UTC day starts afresh.
    [Test]
    public async Task OffersAreStableUntilUsedAndRefreshesNeverRepeatToday()
    {
        await using TestHost host = await TestHost.Start();
        var players = new List<(CreateAccountReply account, SessionReply session)>();
        for (int i = 0; i < 8; i++)
            players.Add(await WithDefence(host, i % 2 == 0 ? DefenceTicketTests.Vanguard() : DefenceTicketTests.Ilya()));
        (CreateAccountReply me, SessionReply mine) = players[0];
        OpponentsReply first = await FightTestsOffer(host, mine.token);
        Assert.That(first.opponents, Has.Length.EqualTo(3));
        Assert.That(first.opponents.Select(c => c.opponentId), Has.None.EqualTo(me.playerId));
        Assert.That((await FightTestsOffer(host, mine.token)).offerId, Is.EqualTo(first.offerId), "the same offer until it is used");

        var seen = new HashSet<string>(first.opponents.Select(c => c.opponentId));
        for (int i = 0; i < 4; i++)
        {
            OpponentsReply next = await FightTestsOffer(host, mine.token, refresh: true);
            Assert.That(next.offerId, Is.Not.EqualTo(first.offerId));
            foreach (OpponentCard card in next.opponents)
                Assert.That(seen.Add(card.opponentId), Is.True, $"{card.opponentId} offered twice today");
        }
        Assert.That(seen.Count(id => !id.StartsWith("rival-", StringComparison.Ordinal)), Is.EqualTo(7), "all seven others, then rivals");

        host.Clock.Advance(TimeSpan.FromHours(15)); // the next UTC day
        OpponentsReply tomorrow = await FightTestsOffer(host, mine.token);
        Assert.That(tomorrow.opponents.Count(c => !c.isRival), Is.EqualTo(3), "a new day offers the players again");
    }

    [Test]
    public async Task AFoughtOpponentLeavesTheOfferAndCannotBeFoughtTwice()
    {
        await using TestHost host = await TestHost.Start();
        (_, SessionReply a) = await WithDefence(host, DefenceTicketTests.Vanguard());
        OpponentsReply offer = await FightTestsOffer(host, a.token);
        string first = offer.opponents[0].opponentId;
        Assert.That((await FightCard(host, a.token, offer.offerId, first, "f1")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        OpponentsReply after = await FightTestsOffer(host, a.token);
        Assert.That(after.offerId, Is.EqualTo(offer.offerId));
        Assert.That(after.opponents.Select(c => c.opponentId), Is.EqualTo(offer.opponents.Skip(1).Select(c => c.opponentId)));
        HttpResponseMessage twice = await FightCard(host, a.token, offer.offerId, first, "f2");
        Assert.That((await twice.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.OpponentNotOffered));
        // Yesterday's offer cannot be fought today.
        host.Clock.Advance(TimeSpan.FromHours(15));
        HttpResponseMessage stale = await FightCard(host, a.token, offer.offerId, offer.opponents[1].opponentId, "f3");
        Assert.That((await stale.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.OpponentNotOffered));
    }

    // A fight between players moves both hidden ratings the opposite way; a fight against a rival moves none.
    [Test]
    public async Task BothRatingsMoveAndRivalsAreUnrated()
    {
        await using TestHost host = await TestHost.Start();
        (CreateAccountReply a, SessionReply aSession) = await WithDefence(host, DefenceTicketTests.Vanguard());
        (CreateAccountReply b, _) = await WithDefence(host, DefenceTicketTests.Ilya());
        IStore store = host.App.Services.GetRequiredService<IStore>();
        OpponentsReply offer = await FightTestsOffer(host, aSession.token);
        FightReply reply = (await (await FightCard(host, aSession.token, offer.offerId, b.playerId, "p1")).Content.ReadFromJsonAsync<FightReply>(Json))!;
        RatingRecord ra = store.Read(s => s.FindRating(a.playerId))!, rb = store.Read(s => s.FindRating(b.playerId))!;
        Assert.That((ra.Games, rb.Games), Is.EqualTo((1, 1)));
        if (reply.winner == "draw")
        {
            Assert.That(ra.Glicko.Rating, Is.EqualTo(1500).Within(1e-6));
        }
        else
        {
            double sign = reply.winner == "attacker" ? 1 : -1;
            Assert.That(sign * (ra.Glicko.Rating - 1500), Is.GreaterThan(0));
            Assert.That(sign * (rb.Glicko.Rating - 1500), Is.LessThan(0));
        }
        string rival = offer.opponents.First(c => c.isRival).opponentId;
        await FightCard(host, aSession.token, offer.offerId, rival, "p2");
        Assert.That(store.Read(s => s.FindRating(a.playerId)), Is.EqualTo(ra), "a rival moves no rating");
    }

    // The rating is hidden: no answer the phone gets carries it.
    [Test]
    public async Task TheRatingIsOnNoAnswer()
    {
        await using TestHost host = await TestHost.Start();
        (CreateAccountReply a, SessionReply aSession) = await WithDefence(host, DefenceTicketTests.Vanguard());
        (CreateAccountReply b, _) = await WithDefence(host, DefenceTicketTests.Ilya());
        OpponentsReply offer = await FightTestsOffer(host, aSession.token);
        var bodies = new List<string>
        {
            await (await FightCard(host, aSession.token, offer.offerId, b.playerId, "h1")).Content.ReadAsStringAsync(),
            await (await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/opponents", aSession.token))).Content.ReadAsStringAsync(),
            await (await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account/export", aSession.token))).Content.ReadAsStringAsync(),
            await (await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/fights", aSession.token))).Content.ReadAsStringAsync(),
        };
        RatingRecord rating = host.App.Services.GetRequiredService<IStore>().Read(s => s.FindRating(a.playerId))!;
        foreach (string body in bodies)
        {
            Assert.That(body, Does.Not.Contain("\"rating\"").And.Not.Contain("deviation").And.Not.Contain("volatility"));
            Assert.That(body, Does.Not.Contain(rating.Glicko.Rating.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)));
        }
    }

    private static Task<OpponentsReply> FightTestsOffer(TestHost host, string token, bool refresh = false) =>
        FightTests.Offer(host, token, refresh);
}
