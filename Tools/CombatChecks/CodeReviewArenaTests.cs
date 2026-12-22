using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Cryptforge.Arena;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/80 section (h) (docs/73 task 63 b): the arena's save, its local ladder and its rules, attacked.
    public sealed class CodeReviewArenaTests
    {
        private static string Put(string json, string key, string value, int which = 0)
        {
            Match match = Regex.Matches(json, "\"" + key + "\": (-?\\d+)")[which];
            Group number = match.Groups[1];
            return json.Substring(0, number.Index) + value + json.Substring(number.Index + number.Length);
        }

        private static void PlayOn(ArenaSaveData save)
        {
            ArenaRules rules = ArenaRules.Current;
            ArenaBuild ranked = ArenaRivals.Ranked(9, 1, rules), open = ArenaRivals.Open(9, 1, 2000, rules);
            foreach (int rival in ArenaLadder.Opponents(save.ranked, ArenaLadder.Offered, rules))
                ArenaLadder.Fight(save, ArenaMode.Ranked, rival, ranked, rules);
            foreach (int rival in ArenaLadder.Opponents(save.open, ArenaLadder.Offered, rules))
                ArenaLadder.Fight(save, ArenaMode.Open, rival, open, rules);
            foreach (ArenaOpenOffer offer in ArenaLadder.OpenOffers(save, open, rules))
                ArenaLadder.FightOffer(save, offer, open, rules);
            ArenaLadder.KeepSnapshot(save, ranked);
            ArenaLadder.KeepSnapshot(save, open);
        }

        // h2: "nothing here is trusted on load" (ArenaSaveData), yet a rating or a fight count at an int's end came in as it
        // stood, and the ladder threw on it (the distance to a rival at 700 is int.MinValue, which has no absolute value; the open offers'
        // index is three times the count) or counted on into the negatives.
        [TestCase("fights", 0, "2147483647")]
        [TestCase("rating", 0, "-2147482948")]
        [TestCase("rating", 0, "-2147483648")]
        [TestCase("rating", 0, "2147483647")]
        [TestCase("rating", 1, "-2147483648")]
        [TestCase("rating", 1, "2147483647")]
        [TestCase("rating", 3, "-1147483648")]
        [TestCase("wins", 0, "2147483647")]
        [TestCase("revision", 0, "2147483647")]
        [TestCase("rung", 0, "2147483647")]
        [TestCase("handicap", 0, "-2147483648")]
        public void AnExtremeNumberInTheSaveStillPlays(string key, int which, string value)
        {
            ArenaSaveData save = ArenaSaveJson.Read(Put(ArenaSaveJson.Write(ArenaLadder.NewSave(7)), key, value, which));
            Assert.That(save, Is.Not.Null);
            Assert.That(() => PlayOn(save), Throws.Nothing);
            Assert.That(save.fights, Is.Positive);
            Assert.That(save.ranked.wins, Is.Not.Negative);
            Assert.That(save.revision + 1, Is.Positive, "the store's next write counts on from it");
            Assert.That(ArenaLadder.Opponents(save.ranked).Count, Is.EqualTo(ArenaLadder.Offered));
        }

        // An honest save is read to the letter: the bounds are far past any ladder's.
        [Test]
        public void AnHonestSaveIsReadToTheLetter()
        {
            ArenaSaveData save = ArenaLadder.NewSave(11);
            for (int day = 0; day < 5; day++)
                PlayOn(save);
            save.open.rating = -4_000;
            save.ranked.rating = 25_000;
            save.fights = 1_000_000;
            string json = ArenaSaveJson.Write(save);
            Assert.That(ArenaSaveJson.Write(ArenaSaveJson.Read(json)), Is.EqualTo(json));
        }

        // h3: a rival whose build is the other arena's was offered, and the fight threw. It holds no place, as one with no
        // build does not.
        [Test]
        public void ARivalOfTheOtherArenaHoldsNoPlace()
        {
            ArenaSaveData save = ArenaLadder.NewSave(7);
            save.ranked.rivals[10].build.mode = "open";
            save.open.rivals[10].build.mode = "ranked";
            ArenaSaveData read = ArenaSaveJson.Read(ArenaSaveJson.Write(save));
            Assert.That(read.ranked.rivals.Count, Is.EqualTo(ArenaLadder.Size - 1));
            Assert.That(read.open.rivals.Count, Is.EqualTo(ArenaLadder.Size - 1));
            Assert.That(() => PlayOn(read), Throws.Nothing);
        }

        // h2: a text of nothing but open brackets ran the reader out of stack, which no catch holds: the app dies. It is
        // refused past a depth no save has (ten).
        [Test]
        public void ADeepTextIsRefused()
        {
            string Deep(int depth) => "{\"saveVersion\": 2, \"extra\": " + new string('[', depth) + new string(']', depth) + "}";
            Assert.That(ArenaSaveJson.Read(Deep(20)), Is.Not.Null, "an unknown key is ignored");
            Assert.That(ArenaSaveJson.Read(Deep(100)), Is.Null, "and a text no save is that deep is no save");
            Assert.That(ArenaSaveJson.Read(Deep(1_000_000)), Is.Null);
            Assert.That(ArenaSaveJson.Read(string.Concat(Enumerable.Repeat("{\"a\":", 1_000_000))), Is.Null);
            Assert.That(ArenaSaveJson.Version(Deep(1_000_000)), Is.Zero);
        }

        // ---- Fixed in versions 3 and 4 (h4, h5) and in version 5 (h6) ----

        // h4: docs/74 section 2 has the Riftblade's Bleed "the same" as the game's, where a pooled bleed keeps its own clock
        // (BleedState.Wound): it pays every half second whatever wounds join it. The lane set the clock back at each wound,
        // so quick crits put every payment off.
        [Test]
        public void APooledBleedKeepsItsClock([Values(3, 4)] int version)
        {
            ArenaRules rules = version == 3 ? ArenaRules.SixHeroes : ArenaRules.SharedWeapons;
            ArenaFighter nix = Fighter(rules, ArenaRules.Riftblade, ArenaRules.Daggers), foe = Fighter(rules, ArenaRules.Vanguard, ArenaRules.Sword);
            int late = 0, paid = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                var log = new DuelLog();
                DuelCore.BestOfThree(nix, foe, seed, log);
                int round = -1, from = -1, left = 0;
                foreach (DuelEvent e in log.Events)
                {
                    if (e.Round != round)
                    {
                        round = e.Round;
                        left = 0;
                    }
                    if (e.Side != 0 || (e.Kind != DuelEventKind.Wound && e.Kind != DuelEventKind.Bleed))
                        continue;
                    if (e.Kind == DuelEventKind.Wound)
                    {
                        if (left == 0)
                            from = e.Tick;
                        left = DuelRules.BleedPayments;
                        continue;
                    }
                    paid++;
                    if (e.Tick - from > DuelRules.TicksPerSecond / 2)
                        late++;
                    from = e.Tick;
                    left--;
                }
            }
            Assert.That(paid, Is.GreaterThan(100));
            Assert.That(late, Is.Zero, $"of {paid} payments, those later than half a second after the last");
        }

        // h5: since task 41 a blow turned away neither pins, nor dazes, nor slows (table v4), but Ember Memory's stack was
        // lit as the strike was queued, turned or not.
        [Test]
        public void ATurnedStrikeLightsNoEmber([Values(3, 4)] int version)
        {
            ArenaRules rules = version == 3 ? ArenaRules.SixHeroes : ArenaRules.SharedWeapons;
            ArenaFighter nix = Fighter(rules, ArenaRules.Riftblade, ArenaRules.Daggers), ilya = Fighter(rules, ArenaRules.Ilya, ArenaRules.Staff);
            int lit = 0, turnedAway = 0;
            for (int seed = 0; seed < 40; seed++)
            {
                var log = new DuelLog();
                DuelCore.BestOfThree(nix, ilya, seed, log);
                foreach (IGrouping<(int, int), DuelEvent> tick in log.Events.GroupBy(e => (e.Round, e.Tick)))
                {
                    // Every blow Ilya landed on this tick was turned: nothing of hers reached Nix.
                    if (!tick.Any(e => e.Kind == DuelEventKind.Turned && e.Side == 0) ||
                        tick.Any(e => e.Side == 1 && (e.Kind == DuelEventKind.Strike || e.Kind == DuelEventKind.Hit)))
                        continue;
                    turnedAway++;
                    if (tick.Any(e => e.Kind == DuelEventKind.Stacks && e.Side == 0 && e.Value > 0))
                        lit++;
                }
            }
            Assert.That(turnedAway, Is.GreaterThan(20));
            Assert.That(lit, Is.Zero, $"of {turnedAway} ticks whose every blow was turned away");
        }

        // h6: the offers' cards read the gear's power index, damage times health, and the lane also reads three lines the
        // index does not: burn damage, ability cooldown and move speed. Gear of nothing but those is "level" with no gear
        // in version 2, which stays as it is for its saves and logs; version 5's index counts them. A worth is a hero's, over
        // its weapons and both policies, so the cards are read over them too (the careful Sword alone wins 44.9 % of 49.9).
        [TestCase(ArenaRules.Vanguard)]
        [TestCase(ArenaRules.Ilya)]
        public void TheOffersCardCountsEveryLineTheLaneReads(string hero)
        {
            ArenaRules rules = ArenaRules.FullIndex;
            ArenaStat[] free = { ArenaStat.BurnDamage, ArenaStat.AbilityCooldown, ArenaStat.MoveSpeed };
            List<ArenaGearPiece> gear = Enumerable.Range(0, 4)
                .Select(slot => new ArenaGearPiece(slot, 0, free.Select(stat => new ArenaGearLine(stat, ArenaGearTable.TierCount)).ToArray())).ToList();
            ArenaBuild[] players = rules.Hero(hero).WeaponIds.SelectMany(weapon => new[] { ArenaPolicy.Careful, ArenaPolicy.Bold }
                .Select(policy => ArenaBuild.Open(hero, weapon, rules.Hero(hero).SkillIds, policy, gear))).ToArray();
            int fights = 0, wins = 0, card = 0;
            for (int seed = 1; seed <= 600; seed++)
            {
                ArenaBuild player = players[seed % players.Length];
                ArenaFighter mine = ArenaResolver.Resolve(player, rules);
                foreach (ArenaOpenOffer offer in ArenaLadder.OpenOffers(ArenaLadder.NewSave(seed, rules), player, rules))
                {
                    fights++;
                    card += offer.ExpectedPermille;
                    if (DuelCore.BestOfThree(mine, ArenaResolver.Resolve(offer.Build, rules), seed * 31 + offer.Index).Winner == 0)
                        wins++;
                }
            }
            double won = 100.0 * wins / fights, promised = card / 10.0 / fights;
            Assert.That(won, Is.EqualTo(promised).Within(5.0), $"{hero}: won {won:0.0} %, the cards said {promised:0.0} %");
        }

        // h6: version 5 is version 2 but for the cards: the same fights to the event, the same power for gear without the
        // three lines, and the two that win
        // fights counted: the burn for the hero that burns, the cooldown for the Vanguard.
        [Test]
        public void TheFullIndexMovesNoFight()
        {
            ArenaRules old = ArenaRules.Current, full = ArenaRules.FullIndex;
            Assert.That((old.Version, full.Version), Is.EqualTo((ArenaRules.ShippedVersion, ArenaRules.FullIndexVersion)));
            Assert.That(ArenaTables.Local(false), Is.SameAs(old), "the phone's table");
            for (int i = 0; i < 40; i++)
            {
                ArenaBuild a = ArenaRivals.Open(3, i, i * 100), b = ArenaRivals.Open(3, 100 + i, 4000 - i * 100);
                Assert.That(DuelCore.BestOfThree(ArenaResolver.Resolve(a, full), ArenaResolver.Resolve(b, full), i).Fingerprint,
                    Is.EqualTo(DuelCore.BestOfThree(ArenaResolver.Resolve(a, old), ArenaResolver.Resolve(b, old), i).Fingerprint));
                Assert.That(ArenaResolver.Resolve(a, full).GearPower, Is.EqualTo(ArenaResolver.Resolve(a, old).GearPower));
            }
            int Power(ArenaRules rules, string hero, ArenaStat stat)
            {
                var gear = new[] { new ArenaGearPiece(0, 0, new[] { new ArenaGearLine(stat, ArenaGearTable.TierCount) }) };
                ArenaHero h = rules.Hero(hero);
                return ArenaResolver.Resolve(ArenaBuild.Open(h.Id, h.StartingWeaponId, h.SkillIds, ArenaPolicy.Careful, gear), rules).GearPower;
            }
            Assert.That(Power(old, ArenaRules.Ilya, ArenaStat.BurnDamage), Is.Zero);
            Assert.That(Power(full, ArenaRules.Ilya, ArenaStat.BurnDamage), Is.Positive);
            Assert.That(Power(full, ArenaRules.Vanguard, ArenaStat.BurnDamage), Is.Zero);
            Assert.That(Power(full, ArenaRules.Vanguard, ArenaStat.AbilityCooldown), Is.Positive);
            Assert.That(Power(full, ArenaRules.Vanguard, ArenaStat.MoveSpeed), Is.Zero, "a chaser and a kiter gain nothing from it (measured)");
        }

        private static ArenaFighter Fighter(ArenaRules rules, string hero, string weapon)
        {
            ArenaHero h = rules.Hero(hero);
            return ArenaResolver.Resolve(ArenaBuild.Ranked(h.Id, weapon, h.SkillIds, ArenaPolicy.Careful,
                rules.RankedPool(h).Take(rules.RankedLines).ToList(), rules.Version), rules);
        }
    }
}
