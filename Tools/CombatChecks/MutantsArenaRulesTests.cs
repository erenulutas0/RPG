using System;
using System.Collections.Generic;
using System.Linq;
using Cryptforge.Arena;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 70: the arena's tables and its resolver, by which the server judges a fight (Tools/Mutants' run of 2026-12-22
    // on ArenaRules.cs and ArenaResolver.cs).
    public sealed class MutantsArenaRulesTests
    {
        private static readonly ArenaRules V2 = ArenaRules.Current;

        private static ArenaHero Changed(ArenaHero h, int reach = 0, int plate = 0, ArenaPassive passive = ArenaPassive.None) =>
            new ArenaHero(h.Id, h.Name, h.Health, h.SpeedPerTick, h.BurnOnHit, h.DamagePermille, h.HealthPermille, h.SkillIds.ToArray(),
                h.WeaponIds.ToArray(), reach, plate, passive);

        // Version 5 was the one table without a pin. A change to its worths needs a new version, as every other table's.
        [Test]
        public void TheFullIndexTableIsPinned()
        {
            ArenaRules full = ArenaRules.FullIndex;
            Assert.That((full.Version, full.Hash), Is.EqualTo((5, 0xFC9E7DAF4A83FBEAUL)), $"0x{full.Hash:X16}: the full index's table moved");
        }

        // Seal: each bound of a table holds at its edge and is refused one past it.
        [Test]
        public void ATablesBoundsHoldAtTheirEdges()
        {
            void Holds(Func<ArenaRules> make, string what) => Assert.That(() => make(), Throws.Nothing, what);
            void Refused(Func<ArenaRules> make, string what) => Assert.That(() => make(), Throws.InstanceOf<ArgumentException>(), what);
            int lines = ArenaGearTable.MaxLines, boons = V2.Boons.Count;
            Holds(() => V2.WithRanked(0, 0), "no level, no line");
            Holds(() => V2.WithRanked(ArenaGearTable.MaxLevel, lines), "the most of both");
            Refused(() => V2.WithRanked(-1, 1), "a level under zero");
            Refused(() => V2.WithRanked(ArenaGearTable.MaxLevel + 1, 1), "a level past the top");
            Refused(() => V2.WithRanked(1, -1), "lines under zero");
            Refused(() => V2.WithRanked(1, lines + 1), "a line too many");
            Holds(() => V2.WithBoonsDealt(0), "no boon");
            Holds(() => V2.WithBoonsDealt(boons), "every boon");
            Refused(() => V2.WithBoonsDealt(-1), "boons under zero");
            Refused(() => V2.WithBoonsDealt(boons + 1), "a boon too many");
            Holds(() => V2.WithBackpedal(0), "no backpedal");
            Holds(() => V2.WithBackpedal(1000), "the whole speed");
            Refused(() => V2.WithBackpedal(-1), "a backpedal under zero");
            Refused(() => V2.WithBackpedal(1001), "a backpedal past the speed");
            Holds(() => V2.WithTrainingHandicaps(new[] { ArenaBuild.MinHandicap, ArenaBuild.NoHandicap }), "both ends");
            Refused(() => V2.WithTrainingHandicaps(new int[0]), "no rung");
            Refused(() => V2.WithTrainingHandicaps(new[] { ArenaBuild.MinHandicap - 1 }), "too deep a handicap");
            Refused(() => V2.WithTrainingHandicaps(new[] { ArenaBuild.NoHandicap, ArenaBuild.NoHandicap + 1 }), "a handicap that helps");
            Holds(() => ArenaRules.SixHeroes.WithArcPermille(0), "no arc");
            Holds(() => ArenaRules.SixHeroes.WithArcPermille(1000), "a whole arc");
            Refused(() => ArenaRules.SixHeroes.WithArcPermille(-1), "an arc under zero");
            Refused(() => ArenaRules.SixHeroes.WithArcPermille(1001), "an arc past the shell");
            Holds(() => V2.WithOpenChance(new[] { 500, 500 }), "level");
            Holds(() => V2.WithOpenChance(new[] { 500, 1000 }), "certain");
            Refused(() => V2.WithOpenChance(new[] { 500 }), "no step");
            Refused(() => V2.WithOpenChance(new[] { 499, 600 }), "no even start");
            Refused(() => V2.WithOpenChance(new[] { 501, 600 }), "no even start");
            Refused(() => V2.WithOpenChance(new[] { 500, 499 }), "a first step down");
            Refused(() => V2.WithOpenChance(new[] { 500, 700, 699 }), "a later step down");
            Refused(() => V2.WithOpenChance(new[] { 500, 1001 }), "past certain");
            Holds(() => ArenaRules.SharedWeapons.WithMines(MineBurst.Near, 1), "the nearest trigger");
            Refused(() => ArenaRules.SharedWeapons.WithMines(MineBurst.Near, 0), "no trigger");
        }

        // Seal: any one of docs/74's fields is refused outside the six heroes' tables, and none is refused in them.
        [Test]
        public void ASixHeroFieldBelongsToTheSixHeroTables()
        {
            ArenaHero v = V2.Hero(ArenaRules.Vanguard);
            foreach (ArenaRules table in new[] { V2, ArenaRules.FullIndex })
            {
                Assert.That((table.IsSixHeroes, table.IsSharedWeapons, table.TurnedBlowsControl), Is.EqualTo((false, false, false)));
                Assert.Throws<ArgumentException>(() => table.WithArcPermille(1));
                Assert.Throws<ArgumentException>(() => table.WithHero(Changed(v, reach: 1)));
                Assert.Throws<ArgumentException>(() => table.WithHero(Changed(v, plate: 1)));
                Assert.Throws<ArgumentException>(() => table.WithHero(Changed(v, passive: ArenaPassive.Stride)));
                Assert.That(table.WithHero(Changed(v)).Hash, Is.EqualTo(table.Hash));
            }
            foreach (ArenaRules table in new[] { ArenaRules.SixHeroes, ArenaRules.SharedWeapons, ArenaRules.FirstRelease })
            {
                Assert.That(table.IsSixHeroes, Is.True);
                ArenaHero own = table.Hero(ArenaRules.Vanguard);
                ulong[] hashes = { table.Hash, table.WithArcPermille(1).Hash, table.WithHero(Changed(own, reach: 1)).Hash,
                    table.WithHero(Changed(own, plate: 1)).Hash, table.WithHero(Changed(own, passive: ArenaPassive.Stride)).Hash };
                Assert.That(hashes, Is.Unique);
            }
            Assert.That((ArenaRules.SixHeroes.IsSharedWeapons, ArenaRules.SharedWeapons.IsSharedWeapons, ArenaRules.FirstRelease.IsSharedWeapons),
                Is.EqualTo((false, true, true)));
            Assert.That((ArenaRules.SixHeroes.TurnedBlowsControl, ArenaRules.SharedWeapons.TurnedBlowsControl, ArenaRules.FirstRelease.TurnedBlowsControl),
                Is.EqualTo((true, false, false)));
        }

        // OpenChance: the table at its steps, linear between them, its last value past its end, mirrored for the side behind.
        [TestCase(0, 0, 500)]
        [TestCase(300, 300, 500)]
        [TestCase(25, 0, 523)]
        [TestCase(49, 0, 546)]
        [TestCase(50, 0, 547)]
        [TestCase(200, 100, 591)]
        [TestCase(999, 0, 976)]
        [TestCase(1000, 0, 977)]
        [TestCase(1001, 0, 977)]
        [TestCase(9000, 0, 977)]
        [TestCase(0, 10_000, 23)]
        [TestCase(100, 200, 409)]
        public void AnOffersChanceIsReadOffTheTable(int mine, int theirs, int chance)
        {
            Assert.That(V2.OpenChance(mine, theirs), Is.EqualTo(chance));
        }

        [TestCase(-5, 970)]
        [TestCase(0, 970)]
        [TestCase(1, 971)]
        [TestCase(28, 999)]
        [TestCase(29, 1000)]
        [TestCase(30, 1000)]
        public void ARungPastTheEndsReadsTheNearest(int rung, int handicap)
        {
            Assert.That((V2.TrainingRungs, V2.TrainingHandicap(rung)), Is.EqualTo((30, handicap)));
        }

        // GearPower under version 5: each per cent of a line its worth, on top of the gear's own power; version 2 prices neither.
        [Test]
        public void AWorthIsPaidOnTopOfTheGearsPower()
        {
            int[] Totals(int damage, int burn, int cooldown)
            {
                var totals = new int[ArenaGearTable.StatCount];
                totals[(int)ArenaStat.Damage] = damage;
                totals[(int)ArenaStat.BurnDamage] = burn;
                totals[(int)ArenaStat.AbilityCooldown] = cooldown;
                return totals;
            }
            ArenaRules full = ArenaRules.FullIndex;
            ArenaHero v = full.Hero(ArenaRules.Vanguard), ilya = full.Hero(ArenaRules.Ilya);
            Assert.That((full.GearPower(ilya, Totals(0, 1000, 1000)), full.GearPower(v, Totals(0, 1000, 1000))), Is.EqualTo((324, 437)));
            int power = ArenaGearTable.Power(Totals(2000, 0, 0));
            Assert.That(power, Is.Positive);
            Assert.That(full.GearPower(ilya, Totals(2000, 1000, 0)), Is.EqualTo((10_000 + power) * 10_324 / 10_000 - 10_000));
            Assert.That(full.GearPower(v, Totals(2000, 0, 1000)), Is.EqualTo((int)((10_000L + power) * 10_437 / 10_000 - 10_000)));
            Assert.That(full.GearPower(ilya, Totals(2000, 1250, 0)), Is.EqualTo(2486), "rounded down over a base of exactly 10,000");
            Assert.That(V2.GearPower(ilya, Totals(2000, 1000, 1000)), Is.EqualTo(power));
        }

        // The ranked pool and what the duel reads of the gear, stat by stat.
        [Test]
        public void ThePoolAndTheReadStatsAreTheseAndNoOthers()
        {
            ArenaStat[] common = { ArenaStat.Damage, ArenaStat.AttackSpeed, ArenaStat.CritChance, ArenaStat.MaxHealth, ArenaStat.Armour };
            ArenaHero v = V2.Hero(ArenaRules.Vanguard), ilya = V2.Hero(ArenaRules.Ilya);
            Assert.That(V2.RankedPool(v), Is.EqualTo(common));
            Assert.That(V2.RankedPool(ilya), Is.EqualTo(common.Append(ArenaStat.BurnDamage)));
            Assert.That(V2.RankedPool(null), Is.EqualTo(common));
            Assert.That(V2.InRankedPool((ArenaStat)(-1), v), Is.False);
            Assert.That(V2.InRankedPool((ArenaStat)ArenaGearTable.StatCount, v), Is.False);
            Assert.That(V2.WithRankedLineValue(ArenaStat.Luck, 1).InRankedPool(ArenaStat.Luck, v), Is.True, "any value puts a stat in");
            ArenaStat[] ranked = common.Concat(new[] { ArenaStat.BurnDamage, ArenaStat.MoveSpeed }).ToArray();
            ArenaStat[] all = Enumerable.Range(0, ArenaGearTable.StatCount).Select(i => (ArenaStat)i).ToArray();
            Assert.That(all.Where(s => ArenaRules.ArenaReads(s, ArenaMode.Ranked)), Is.EquivalentTo(ranked));
            Assert.That(all.Where(s => ArenaRules.ArenaReads(s, ArenaMode.Open)), Is.EquivalentTo(ranked.Append(ArenaStat.AbilityCooldown)));
        }

        // With: a variant replaces the one entry it names, the first and the last alike, and refuses one the table has not.
        [Test]
        public void AVariantReplacesTheEntryItNames()
        {
            foreach (int i in new[] { 0, V2.Weapons.Count - 1 })
            {
                ArenaRules changed = V2.WithWeapon(V2.Weapons[i].WithCoefficient(777));
                Assert.That(changed.Weapons.Select(w => w.DamagePermille), Is.EqualTo(V2.Weapons.Select((w, k) => k == i ? 777 : w.DamagePermille)));
                Assert.That(changed.Hash, Is.Not.EqualTo(V2.Hash));
            }
            ArenaWeapon s = V2.Weapons[0];
            Assert.Throws<ArgumentException>(() => V2.WithWeapon(new ArenaWeapon("weapon_none", "None", s.Damage, s.IntervalTicks, s.Reach, false, s.Pattern, 0, 0, 1000)));
        }

        // Resolver: a build's skills are the hero's, each once, the build's order first; its lines the pool's, each once, no more
        // than the table's count.
        [Test]
        public void ARepeatedOrStrangeChoiceTakesNoPlace()
        {
            string[] Skills(params string[] wanted) => ArenaResolver.Resolve(ArenaBuild.Ranked(ArenaRules.Vanguard, null, wanted,
                ArenaPolicy.Careful, null), V2).Skills.Select(k => k.Id).ToArray();
            Assert.That(Skills(ArenaRules.ShieldRush, ArenaRules.ShieldRush, ArenaRules.CinderWard, ArenaRules.ForgeBurst),
                Is.EqualTo(new[] { ArenaRules.ShieldRush, ArenaRules.ForgeBurst, ArenaRules.IronResolve }));
            Assert.That(Skills(ArenaRules.IronResolve, ArenaRules.ShieldRush, ArenaRules.ForgeBurst, ArenaRules.IronResolve),
                Is.EqualTo(new[] { ArenaRules.IronResolve, ArenaRules.ShieldRush, ArenaRules.ForgeBurst }));

            ArenaHero v = V2.Hero(ArenaRules.Vanguard);
            Assert.That(ArenaResolver.RankedLines(v, new[] { ArenaStat.Armour, ArenaStat.Armour, ArenaStat.Luck, ArenaStat.BurnDamage }, V2),
                Is.EqualTo(new[] { ArenaStat.Armour, ArenaStat.Damage, ArenaStat.AttackSpeed }));
            Assert.That(ArenaResolver.RankedLines(v, new[] { ArenaStat.Armour, ArenaStat.MaxHealth, ArenaStat.CritChance, ArenaStat.Damage }, V2),
                Is.EqualTo(new[] { ArenaStat.Armour, ArenaStat.MaxHealth, ArenaStat.CritChance }));
            Assert.That(ArenaResolver.RankedLines(v, null), Is.EqualTo(new[] { ArenaStat.Damage, ArenaStat.AttackSpeed, ArenaStat.CritChance }));
        }

        // Resolver: ranked credits a build its lines alone, over the common level's main stats; open credits the whole gear; a
        // stat the lane does not read is neither carried nor credited.
        [Test]
        public void ABuildIsCreditedWithItsOwn()
        {
            ArenaFighter ranked = ArenaResolver.Resolve(ArenaBuild.Ranked(ArenaRules.Vanguard, null, null, ArenaPolicy.Careful,
                new[] { ArenaStat.Damage, ArenaStat.Armour, ArenaStat.CritChance }), V2);
            var main = new int[ArenaGearTable.StatCount];
            for (int slot = 0; slot < ArenaGearTable.SlotCount; slot++)
                main[(int)ArenaGearTable.MainStatOf(slot)] += ArenaGearTable.MainValue(slot, V2.RankedLevel);
            for (int i = 0; i < ArenaGearTable.StatCount; i++)
            {
                var stat = (ArenaStat)i;
                int line = ranked.LineTypes.Contains(stat) ? V2.RankedLineValue(stat) : 0;
                bool read = ArenaRules.ArenaReads(stat, ArenaMode.Ranked);
                Assert.That((ranked.Total(stat), ranked.Credited(stat)), Is.EqualTo(read ? (main[i] + line, line) : (0, 0)), stat.ToString());
            }

            var gear = new List<ArenaGearPiece> { new ArenaGearPiece(0, 3, new[] { new ArenaGearLine(ArenaStat.Luck, 2), new ArenaGearLine(ArenaStat.AbilityCooldown, 2) }) };
            ArenaFighter open = ArenaResolver.Resolve(ArenaBuild.Open(ArenaRules.Vanguard, null, null, ArenaPolicy.Careful, gear), V2);
            Assert.That(open.LineTypes, Is.Empty, "line types are ranked's");
            int[] totals = ArenaGearTable.Totals(open.Build.Gear);
            Assert.That(totals[(int)ArenaStat.Luck], Is.Positive);
            for (int i = 0; i < ArenaGearTable.StatCount; i++)
            {
                var stat = (ArenaStat)i;
                int own = ArenaRules.ArenaReads(stat, ArenaMode.Open) ? totals[i] : 0;
                Assert.That((open.Total(stat), open.Credited(stat)), Is.EqualTo((own, own)), stat.ToString());
            }
        }

        // Every knob a variant turns is in the hash: two tables that fight differently never share one.
        [Test]
        public void EveryVariantHasItsOwnHash()
        {
            var step = V2.WithOpenChance(new[] { 500, 600 });
            ulong[] hashes =
            {
                V2.Hash, V2.WithBurnScaling(false).Hash, V2.WithSkillRank(4).Hash, V2.WithBackpedal(601).Hash, V2.WithBoonsDealt(2).Hash,
                V2.WithRanked(6, 3).Hash, V2.WithRanked(5, 2).Hash, V2.WithTrainingHandicaps(new[] { 999 }).Hash, step.Hash,
                V2.WithRankedLineValue(ArenaStat.Luck, 1).Hash
            };
            Assert.That(hashes, Is.Unique);
            Assert.That(V2.WithBurnScaling(true).Hash, Is.EqualTo(V2.Hash));
        }
    }
}
