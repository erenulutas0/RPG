using System;
using System.Collections.Generic;
using System.Linq;
using Cryptforge.Arena;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 39, Arena/: the rules a mutant survived, each stated as a test (Tools/Mutants' run of 2026-12-15).
    public sealed class MutantsArenaTests
    {
        private static DuelLog Round(int maxA, int healthA, int maxB, int healthB)
        {
            var log = new DuelLog();
            log.Add(new DuelEvent(0, 0, DuelEventKind.RoundStart, 0, ArenaEffect.Weapon, maxA, 0, 0));
            log.Add(new DuelEvent(0, 0, DuelEventKind.RoundStart, 1, ArenaEffect.Weapon, maxB, 10_000, 0));
            log.Add(new DuelEvent(0, 5, DuelEventKind.Hit, 1, ArenaEffect.Weapon, maxA - healthA, 0, 0));
            log.Add(new DuelEvent(0, 6, DuelEventKind.Hit, 0, ArenaEffect.Weapon, maxB - healthB, 0, 0));
            log.Add(new DuelEvent(0, DuelRules.LimitTicks, DuelEventKind.RoundEnd, 0, ArenaEffect.Weapon, 0, 0, DuelRules.LimitTicks));
            return log;
        }

        // DuelLog.cs:178-179: a round that reaches the time limit goes to the side with the larger share of its own health,
        // not the larger health - in the replay as in the core.
        [Test]
        public void AtTheLimitTheLargerShareOfItsOwnHealthWins()
        {
            // A keeps 40 % of 100, B 25 % of 400: B holds more health, A the larger share.
            Assert.That(DuelReplay.Play(Round(100, 40, 400, 100))[0].Winner, Is.EqualTo(0));
            // A keeps 50 % of 400, B 40 % of 100.
            Assert.That(DuelReplay.Play(Round(400, 200, 100, 40))[0].Winner, Is.EqualTo(0));
            // Equal shares are a drawn round.
            Assert.That(DuelReplay.Play(Round(100, 50, 200, 100))[0].Winner, Is.EqualTo(-1));
        }

        // DuelLog.cs:160: each side's place at the round's end is where it last moved plus its step every tick since.
        [Test]
        public void TheReplayWalksBothSidesToTheirPlaces()
        {
            var log = new DuelLog();
            log.Add(new DuelEvent(0, 0, DuelEventKind.RoundStart, 0, ArenaEffect.Weapon, 100, 0, 0));
            log.Add(new DuelEvent(0, 0, DuelEventKind.RoundStart, 1, ArenaEffect.Weapon, 100, 10_000, 0));
            log.Add(new DuelEvent(0, 10, DuelEventKind.Move, 0, ArenaEffect.Weapon, 1_000, 40, 0));
            log.Add(new DuelEvent(0, 10, DuelEventKind.Move, 1, ArenaEffect.Weapon, 5_000, 50, 0));
            log.Add(new DuelEvent(0, 31, DuelEventKind.RoundEnd, 0, ArenaEffect.Weapon, 0, 0, 31));
            DuelReplayRound round = DuelReplay.Play(log)[0];
            Assert.That((round.PositionA, round.PositionB), Is.EqualTo((1_000 + 40 * 20, 5_000 + 50 * 20)));
        }

        // ArenaSaveJson.cs:636: a text with a control character goes out as a \u escape and comes back whole.
        [Test]
        public void AControlCharacterComesBackWhole()
        {
            var save = new ArenaSaveData();
            save.pastSnapshots.Add(new ArenaSnapshotData { heroId = ArenaRules.Vanguard, weaponId = ArenaRules.Sword, hash = "Ash\u0001Bell" });
            string json = ArenaSaveJson.Write(save);
            Assert.That(json, Does.Contain("\\u0001"), "written as an escape");
            ArenaSaveData back = ArenaSaveJson.Read(json);
            Assert.That(back.pastSnapshots, Has.Count.EqualTo(1));
            Assert.That(back.pastSnapshots[0].hash, Is.EqualTo("Ash\u0001Bell"));
        }

        // ArenaSaveJson.cs:221: a ladder's counts are never negative, whatever the file says.
        [Test]
        public void ANegativeCountReadsAsZero()
        {
            string json = ArenaSaveJson.Write(new ArenaSaveData());
            json = json.Replace("\"draws\": 0", "\"draws\": -3").Replace("\"draws\":0", "\"draws\":-3");
            Assert.That(json, Does.Contain("-3"), "the file carries a negative count");
            Assert.That(ArenaSaveJson.Read(json).ranked.draws, Is.EqualTo(0));
        }
        // DuelCore.cs:845 (Use, the Ward): a careful side raises its Cinder Ward only when hurt - under
        // DuelRules.CarefulHealthPermille of its arena health, read from the log as DuelReplay reads it - and never at a
        // higher share as its clock comes round. Every table that deals the Ward (v2, v3, v4), every foe, both of the
        // foe's policies. Task 45 found the mutant `return false` -> `return true` surviving on v2 alone.
        [Test]
        public void ACarefulWardWaitsUntilTheSideIsHurt()
        {
            int wards = 0;
            foreach (ArenaRules rules in new[] { ArenaRules.Current, ArenaRules.SixHeroes, ArenaRules.SharedWeapons, ArenaRules.FirstRelease })
            {
                int before = wards;
                ArenaFighter Fighter(ArenaHero hero, ArenaPolicy policy) => ArenaResolver.Resolve(ArenaBuild.Ranked(hero.Id,
                    hero.StartingWeaponId, hero.SkillIds, policy, rules.RankedPool(hero).Take(rules.RankedLines), rules.Version), rules);
                foreach (ArenaHero warded in rules.Heroes.Where(h => h.SkillIds.Contains(ArenaRules.CinderWard)))
                foreach (ArenaHero foe in rules.Heroes)
                {
                    for (int seed = 1; seed <= 10; seed++)
                    {
                        var log = new DuelLog();
                        DuelCore.BestOfThree(Fighter(warded, ArenaPolicy.Careful), Fighter(foe, (ArenaPolicy)(seed % 2)), seed, log);
                        long max = 0, health = 0;
                        foreach (DuelEvent e in log.Events)
                        {
                            if (e.Kind == DuelEventKind.RoundStart && e.Side == 0)
                                max = health = e.Value;
                            if (e.Side == 1 && (e.Kind == DuelEventKind.Strike || e.Kind == DuelEventKind.Hit ||
                                                e.Kind == DuelEventKind.Burn || e.Kind == DuelEventKind.Bleed))
                                health -= e.Value;
                            if (e.Kind == DuelEventKind.Skill && e.Side == 0 && e.Effect == ArenaEffect.CinderWard)
                            {
                                Assert.That(health * 1000, Is.LessThan(max * DuelRules.CarefulHealthPermille),
                                    $"v{rules.Version}, {foe.Id}, seed {seed}, round {e.Round}, tick {e.Tick}: a careful Ward at {health} of {max}");
                                wards++;
                            }
                        }
                    }
                }
                Assert.That(wards, Is.GreaterThan(before), $"v{rules.Version}: the careful Ward is raised");
            }
        }

        private static ArenaHero Hero(int health, int reachBonus = 0, int platePoints = 0)
        {
            ArenaHero v = ArenaRules.Current.Heroes[0];
            return new ArenaHero("hero_test", "Test", health, v.SpeedPerTick, false, 1000, 1000, v.SkillIds.ToArray(),
                v.WeaponIds.ToArray(), reachBonus, platePoints);
        }

        private static ArenaWeapon Weapon(int intervalTicks)
        {
            ArenaWeapon w = ArenaRules.Current.Weapons[0];
            return new ArenaWeapon("weapon_test", "Test", w.Damage, intervalTicks, w.Reach, false, w.Pattern, 0, 0, 1000);
        }

        // ArenaDefinitions.cs:37: a negative reach bonus or a negative plate is refused on its own - either one, not only
        // both together.
        [Test]
        public void AHeroWithANegativeReachOrPlateIsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Hero(1000, reachBonus: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Hero(1000, platePoints: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Hero(1000, -1, -1));
            Assert.That(Hero(1000, 0, 0).ReachBonus, Is.Zero);
        }

        // ArenaDefinitions.cs:41: a hero of no health is refused; one point is a hero.
        [Test]
        public void AHeroOfNoHealthIsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Hero(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => Hero(-1));
            Assert.That(Hero(1).Health, Is.EqualTo(1));
        }

        // ArenaDefinitions.cs:102 (task 55's :98): a weapon that strikes every tick is a weapon; one with no interval is not.
        [Test]
        public void AWeaponThatStrikesEveryTickIsAWeapon()
        {
            Assert.That(Weapon(1).IntervalTicks, Is.EqualTo(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Weapon(0));
        }

        // ArenaKinds.cs:118: the arena's stats are the gear's, name for name and number for number - the arena reads a
        // snapshot's lines by id (ArenaGearTable.TryParse), so a value moved would read one stat's lines as another's.
        // The game's GearStat is the reference: ArenaBuildTests compares the tables index by index, which a moved value
        // passes.
        [Test]
        public void TheArenasStatsAreTheGearsByNameAndNumber()
        {
            Assert.That(Enum.GetValues(typeof(ArenaStat)).Length, Is.EqualTo(GearStatIds.Count));
            Assert.That(ArenaGearTable.StatCount, Is.EqualTo(GearStatIds.Count));
            foreach (GearStat gear in Enum.GetValues(typeof(GearStat)))
            {
                ArenaStat arena = (ArenaStat)Enum.Parse(typeof(ArenaStat), gear.ToString());
                Assert.That((int)arena, Is.EqualTo((int)gear), gear.ToString());
                Assert.That(ArenaGearTable.Id(arena), Is.EqualTo(GearStatIds.Id(gear)), gear.ToString());
                Assert.That(ArenaGearTable.TryParse(GearStatIds.Id(gear), out ArenaStat parsed) && parsed == arena, Is.True,
                    gear.ToString());
            }
        }

        // ArenaRules.cs:201 (task 55's :194): the ranked level may be the gear table's top, +9; only past it is refused.
        [Test]
        public void TheRankedLevelMayBeTheGearTablesTop()
        {
            Assert.That(ArenaRules.Current.WithRanked(ArenaGearTable.MaxLevel, ArenaRules.Current.RankedLines).RankedLevel,
                Is.EqualTo(ArenaGearTable.MaxLevel));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                ArenaRules.Current.WithRanked(ArenaGearTable.MaxLevel + 1, ArenaRules.Current.RankedLines));
            Assert.Throws<ArgumentOutOfRangeException>(() => ArenaRules.Current.WithRanked(-1, ArenaRules.Current.RankedLines));
        }
    }
}
