using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cryptforge.Arena;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/74 (task 23b): the six heroes' table beside the shipped one. The shipped table does not move (its own pins,
    // ArenaBuildTests and DuelCoreTests, stand); the new one replays from its log, runs the same in parallel, and is pinned
    // by its own version, hash and fingerprint. Also in Tools/CombatChecks.
    public sealed class ArenaSixHeroesTests
    {
        // ArenaRules.SixHeroes's hash and the XOR of PinnedBatch's fingerprints under it. A change to the new table or to a
        // path only it reaches moves them: write the new values here (the table is research's until the lead ships it).
        private const ulong PinnedHash = 0x5410A8FD3B663924UL;
        private const ulong PinnedFingerprint = 0x5CFA01FEB9F8CC46UL;

        private static ArenaRules Six => ArenaRules.SixHeroes;

        // Ranked rivals 0-59 of seed 74 against rivals 60-119 under the six heroes' table, one seed a pair.
        internal static IEnumerable<(ArenaFighter a, ArenaFighter b, int seed)> PinnedBatch()
        {
            for (int i = 0; i < 60; i++)
            {
                yield return (ArenaResolver.Resolve(ArenaRivals.Ranked(74, i, Six), Six),
                    ArenaResolver.Resolve(ArenaRivals.Ranked(74, 60 + i, Six), Six), 7400 + i);
            }
        }

        // Every pair of the six heroes, both policies, each on its starting weapon.
        private static IEnumerable<(ArenaFighter a, ArenaFighter b, int seed)> EveryPair(int seeds)
        {
            int n = 0;
            foreach (ArenaHero x in Six.Heroes)
            {
                foreach (ArenaHero y in Six.Heroes)
                {
                    for (int s = 0; s < seeds; s++)
                    {
                        var policyA = (ArenaPolicy)(s % 2);
                        var policyB = (ArenaPolicy)((s / 2) % 2);
                        ArenaFighter a = Fighter(x, x.StartingWeaponId, policyA);
                        ArenaFighter b = Fighter(y, y.StartingWeaponId, policyB);
                        yield return (a, b, 100 + n++);
                    }
                }
            }
        }

        private static ArenaFighter Fighter(ArenaHero hero, string weapon, ArenaPolicy policy)
        {
            List<ArenaStat> lines = Six.RankedPool(hero).Take(Six.RankedLines).ToList();
            return ArenaResolver.Resolve(ArenaBuild.Ranked(hero.Id, weapon, hero.SkillIds, policy, lines, Six.Version), Six);
        }

        [Test]
        public void TheShippedTableIsUntouchedAndTheNewOneIsItsOwn()
        {
            Assert.That(ArenaRules.Current.Version, Is.EqualTo(ArenaRules.ShippedVersion));
            Assert.That(ArenaRules.ShippedVersion, Is.EqualTo(2));
            Assert.That(Six.Version, Is.EqualTo(ArenaRules.SixHeroesVersion));
            Assert.That(Six.Hash, Is.Not.EqualTo(ArenaRules.Current.Hash));
            Assert.That(Six.Heroes.Select(h => h.Id), Is.EqualTo(new[]
            {
                ArenaRules.Vanguard, ArenaRules.Ilya, ArenaRules.Riftblade, ArenaRules.Bastion, ArenaRules.Voltwright, ArenaRules.Beaconkeeper
            }));
            // The shipped heroes are the same in both tables.
            foreach (ArenaHero shipped in ArenaRules.Current.Heroes)
            {
                ArenaHero same = Six.Hero(shipped.Id);
                Assert.That(same.Health, Is.EqualTo(shipped.Health));
                Assert.That(same.DamagePermille, Is.EqualTo(shipped.DamagePermille));
                Assert.That(same.Passive, Is.EqualTo(ArenaPassive.None));
            }
            Assert.That(ArenaRules.Current.Heroes.All(h => h.Passive == ArenaPassive.None && h.ReachBonus == 0 && h.PlatePoints == 0));
        }

        [Test]
        public void TheNewTableIsPinned()
        {
            ulong fingerprint = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in PinnedBatch())
                fingerprint ^= DuelCore.BestOfThree(a, b, seed).Fingerprint;
            Assert.That(Six.Hash, Is.EqualTo(PinnedHash), $"0x{Six.Hash:X16}: the six heroes' table moved");
            Assert.That(fingerprint, Is.EqualTo(PinnedFingerprint), $"0x{fingerprint:X16}: a six-hero duel moved");
        }

        [Test]
        public void EveryMatchReplaysFromItsLogAlone()
        {
            int matches = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in EveryPair(56))
            {
                var log = new DuelLog();
                DuelMatch match = DuelCore.BestOfThree(a, b, seed, log);
                Assert.That(log.Fingerprint(), Is.EqualTo(match.Fingerprint));
                List<DuelReplayRound> rounds = DuelReplay.Play(log);
                Assert.That(rounds.Count, Is.EqualTo(match.Rounds.Count));
                for (int r = 0; r < rounds.Count; r++)
                {
                    DuelRoundResult played = match.Rounds[r];
                    Assert.That(rounds[r].Winner, Is.EqualTo(played.Winner), $"{a.Hero.Id} v {b.Hero.Id}, seed {seed}");
                    Assert.That(rounds[r].Ticks, Is.EqualTo(played.Ticks));
                    Assert.That(rounds[r].HealthA, Is.EqualTo(played.HealthA), $"{a.Hero.Id} v {b.Hero.Id}, seed {seed}, round {r}");
                    Assert.That(rounds[r].HealthB, Is.EqualTo(played.HealthB), $"{a.Hero.Id} v {b.Hero.Id}, seed {seed}, round {r}");
                    Assert.That(rounds[r].PositionA, Is.EqualTo(played.PositionA));
                    Assert.That(rounds[r].PositionB, Is.EqualTo(played.PositionB));
                }
                matches++;
            }
            Assert.That(matches, Is.EqualTo(36 * 56), "2,016 matches, every pair of the six");
        }

        [Test]
        public void SequentialEqualsParallel()
        {
            (ArenaFighter a, ArenaFighter b, int seed)[] batch = EveryPair(8).ToArray();
            ulong[] first = batch.Select(m => DuelCore.BestOfThree(m.a, m.b, m.seed).Fingerprint).ToArray();
            var second = new ulong[batch.Length];
            Parallel.For(0, batch.Length, i => second[i] = DuelCore.BestOfThree(batch[i].a, batch[i].b, batch[i].seed).Fingerprint);
            Assert.That(second, Is.EqualTo(first));
        }

        // Each new rule shows in the log and in the credits of the hero it belongs to: a pass at every piece docs/74 builds.
        [Test]
        public void EveryNewRuleShowsInTheLogAndTheCredits()
        {
            var events = new HashSet<DuelEventKind>();
            var credited = new HashSet<ArenaEffect>();
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in EveryPair(12))
            {
                var log = new DuelLog();
                DuelMatch match = DuelCore.BestOfThree(a, b, seed, log);
                foreach (DuelEvent e in log.Events)
                    events.Add(e.Kind);
                for (int i = DuelCredits.FirstSixHeroEffect; i < DuelCredits.Count; i++)
                {
                    if (match.CreditsA[i] > 0 || match.CreditsB[i] > 0)
                        credited.Add((ArenaEffect)i);
                }
            }
            Assert.That(events, Is.SupersetOf(new[]
            {
                DuelEventKind.Primed, DuelEventKind.Wound, DuelEventKind.Bleed, DuelEventKind.Turned, DuelEventKind.Retort,
                DuelEventKind.Mark, DuelEventKind.Kindle
            }));
            // The six-hero table's own effects (docs/74 section 11's Pin and Mines are the shared weapons' table's alone,
            // ArenaSharedWeaponsTests).
            var expected = Enumerable.Range(DuelCredits.FirstSixHeroEffect, (int)ArenaEffect.ScatterShot + 1 - DuelCredits.FirstSixHeroEffect)
                .Select(i => (ArenaEffect)i).Where(e => e != ArenaEffect.QuicksilverFlurry && e != ArenaEffect.Overclock).ToArray();
            Assert.That(credited, Is.SupersetOf(expected), "every new effect deals or keeps something somewhere");
        }

        // The shipped table never reaches a new path: none of its matches makes a new event or credits a new effect.
        [Test]
        public void TheShippedTableNeverReachesANewPath()
        {
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in DuelCoreTests.PinnedBatch())
            {
                var log = new DuelLog();
                DuelMatch match = DuelCore.BestOfThree(a, b, seed, log);
                Assert.That(log.Events.All(e => e.Kind <= DuelEventKind.RoundEnd));
                for (int i = DuelCredits.FirstSixHeroEffect; i < DuelCredits.Count; i++)
                    Assert.That(match.CreditsA[i] + match.CreditsB[i], Is.EqualTo(0));
            }
        }

        // The new heroes' numbers are the game's (docs/74 sections 2-5).
        [Test]
        public void TheNewHeroesCarryTheGamesNumbers()
        {
            ArenaHero nix = Six.Hero(ArenaRules.Riftblade);
            Assert.That((nix.Health, nix.SpeedPerTick, nix.ReachBonus, nix.Passive), Is.EqualTo((85_000, 50, 400, ArenaPassive.Stride)));
            ArenaHero orr = Six.Hero(ArenaRules.Bastion);
            Assert.That((orr.Health, orr.SpeedPerTick, orr.PlatePoints, orr.Passive), Is.EqualTo((130_000, 42, 11, ArenaPassive.Retort)));
            Assert.That(ArenaHero.PlateReduction(11), Is.EqualTo(990));
            Assert.That(ArenaHero.PlateReduction(211), Is.EqualTo(6784));
            Assert.That(Six.Hero(ArenaRules.Voltwright).Health, Is.EqualTo(80_000));
            Assert.That(Six.Hero(ArenaRules.Beaconkeeper).Health, Is.EqualTo(90_000));
            ArenaWeapon saw = Six.Weapon(ArenaRules.CinderSaw);
            Assert.That((saw.Damage, saw.IntervalTicks, saw.Reach, saw.Pattern), Is.EqualTo((8_000, 12, 2_000, ArenaWeaponPattern.Aura)));
            ArenaWeapon mortar = Six.Weapon(ArenaRules.MagmaMortar);
            Assert.That((mortar.Damage, mortar.IntervalTicks, mortar.Reach, mortar.Kites), Is.EqualTo((34_000, 108, 4_000, true)));
            ArenaWeapon bow = Six.Weapon(ArenaRules.ForgeBow);
            Assert.That((bow.Damage, bow.IntervalTicks, bow.Reach, bow.CritEvery, bow.RhythmPercent), Is.EqualTo((25_000, 72, 5_000, 4, 200)));
            Assert.That(Six.Skill(ArenaRules.Barrage).Stacks, Is.EqualTo(3));
            Assert.That(Six.Skill(ArenaRules.PhaseDash).CooldownTicks, Is.EqualTo(9 * DuelRules.TicksPerSecond));
        }
    }
}
