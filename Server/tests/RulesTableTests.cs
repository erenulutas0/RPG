using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Arena;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 23d (docs/74): the server under either table by configuration (Server:Rules, today's by default), so task 21's
// drill can change the rules for real; a match fought under the other table still replays in admin replay.
public sealed class RulesTableTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    [Test]
    public void TheTableIsNamedOrRefused()
    {
        Assert.That(ServerRules.Named(null), Is.SameAs(ArenaRules.Current));
        Assert.That(ServerRules.Named("current"), Is.SameAs(ArenaRules.Current));
        Assert.That(ServerRules.Named("six"), Is.SameAs(ArenaRules.SixHeroes));
        Assert.That(ServerRules.Named("shared"), Is.SameAs(ArenaRules.SharedWeapons));
        Assert.That(ServerRules.ForMatch(ArenaRules.SharedWeapons.Version, CoreIdentity.Hex(ArenaRules.SharedWeapons.Hash)), Is.SameAs(ArenaRules.SharedWeapons));
        Assert.That(() => ServerRules.Named("seven"), Throws.ArgumentException);
        Assert.That(ServerRules.ForMatch(ArenaRules.SixHeroes.Version, CoreIdentity.Hex(ArenaRules.SixHeroes.Hash)), Is.SameAs(ArenaRules.SixHeroes));
        Assert.That(ServerRules.ForMatch(2, "0000000000000000"), Is.Null);
    }

    // docs/73 task 41 (f): every effect a match can credit has a stable id for the "why" the server sends (the shared
    // weapons' Pin and Mines among them), each its own.
    [Test]
    public void EveryEffectHasAStableId()
    {
        string[] ids = Enum.GetValues<ArenaEffect>().Select(DuelSummary.Id).ToArray();
        Assert.That(ids, Is.Unique);
        Assert.That((DuelSummary.Id(ArenaEffect.Pin), DuelSummary.Id(ArenaEffect.Mines)), Is.EqualTo(("pin", "mines")));
    }

    [Test]
    public async Task UnderTheSixHeroesTableThePhoneMustCarryIt()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:Rules"] = "six");
        HealthReply health = (await host.Client.GetFromJsonAsync<HealthReply>("/healthz", Json))!;
        Assert.That((health.rulesVersion, health.rulesHash), Is.EqualTo((ArenaRules.SixHeroesVersion, CoreIdentity.Hex(ArenaRules.SixHeroes.Hash))));

        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        var nix = new BuildData { heroId = ArenaRules.Riftblade, weaponId = ArenaRules.Daggers,
            skillIds = new[] { ArenaRules.PhaseDash, ArenaRules.QuicksilverFlurry, ArenaRules.MirrorRiposte }, policy = "careful",
            lineTypes = new[] { "Damage", "AttackSpeed", "CritChance" } };
        HttpResponseMessage defence = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = nix }));
        Assert.That(defence.StatusCode, Is.EqualTo(HttpStatusCode.OK), "a six-hero build is a valid defence: " + await defence.Content.ReadAsStringAsync());
        OpponentsReply offer = await FightTests.Offer(host, session.token);
        FightRequest request(int version, string hash) => new()
        {
            offerId = offer.offerId, opponentId = offer.opponents[0].opponentId, build = nix, rulesVersion = version, rulesHash = hash
        };
        HttpResponseMessage old = await host.Client.SendAsync(Fight(session.token, request(CoreIdentity.RulesVersion, CoreIdentity.Hex(CoreIdentity.RulesHash)), "old-rules"));
        Assert.That(old.StatusCode, Is.EqualTo(HttpStatusCode.UpgradeRequired), "a phone of today's table must update");
        HttpResponseMessage fought = await host.Client.SendAsync(Fight(session.token,
            request(ArenaRules.SixHeroesVersion, CoreIdentity.Hex(ArenaRules.SixHeroes.Hash)), "six-rules"));
        Assert.That(fought.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        FightReply reply = (await fought.Content.ReadFromJsonAsync<FightReply>(Json))!;
        Assert.That(reply.rulesVersion, Is.EqualTo(ArenaRules.SixHeroesVersion));
    }

    private static HttpRequestMessage Fight(string token, FightRequest request, string key)
    {
        HttpRequestMessage message = AccountTests.Authorized(HttpMethod.Post, "/v1/arena/fights", token, request);
        message.Headers.Add("Idempotency-Key", key);
        return message;
    }

    // A match fought under today's table, the server then run under the six heroes': admin replay re-runs it under the
    // table it was fought under, and the other way round.
    [Test]
    public void AMatchReplaysUnderTheTableItWasFoughtUnder()
    {
        using var db = new TempDatabase();
        var store = Cryptforge.Server.Host.Storage.SqliteStore.OpenAndMigrate(db.Path);
        string FightUnder(ArenaRules rules, string prefix)
        {
            var clock = new FakeClock(new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero));
            string me = "p" + (prefix + "1").PadLeft(32, '0'), them = "p" + (prefix + "2").PadLeft(32, '0');
            store.Write(s =>
            {
                foreach (string id in new[] { me, them })
                {
                    s.InsertPlayer(new PlayerRecord(id, id, clock.GetUtcNow()));
                    s.SetDefence(new DefenceRecord(id, RankedBuilds.ToJson(RankedBuilds.Data(ArenaRivals.Ranked(9, id == me ? 1 : 2, rules))), "0", rules.Version, clock.GetUtcNow()));
                }
                return 0;
            });
            var fights = new FightService(store, clock, 2026, rules);
            OfferRecord offer = fights.Offer(me, false).offer!;
            FightService.Outcome outcome = fights.Fight(me, new FightRequest
            {
                offerId = offer.OfferId, opponentId = offer.Opponents[0], build = RankedBuilds.Data(ArenaRivals.Ranked(9, 1, rules)),
                rulesVersion = rules.Version, rulesHash = CoreIdentity.Hex(rules.Hash),
            }, "k-" + prefix);
            Assert.That(outcome.Reply, Is.Not.Null, outcome.Message);
            return outcome.Reply!.fightId;
        }
        string today = FightUnder(ArenaRules.Current, "c");
        string six = FightUnder(ArenaRules.SixHeroes, "s");
        string shared = FightUnder(ArenaRules.SharedWeapons, "w");
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (string fight in new[] { today, six, shared })
        {
            var output = new StringWriter();
            Assert.That(Admin.Run(new[] { "replay", fight }, output, db.Path), Is.EqualTo(0), output.ToString());
            Assert.That(output.ToString(), Does.Contain("same"));
        }
    }
}
