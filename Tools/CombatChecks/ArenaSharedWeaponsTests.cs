using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cryptforge.Arena;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/74 section 11 (task 37): docs/70's shared weapons in the lane - the six-hero table's next version, version 4.
    public sealed class ArenaSharedWeaponsTests
    {
        // ArenaRules.SharedWeapons's hash and the XOR of the pinned batch's fingerprints under it (research's table: write
        // the new values here when it moves).
        private const ulong PinnedHash = 0x4359E1413B84A061UL;
        private const ulong PinnedFingerprint = 0x03CA26B966743D4EUL;

        private static ArenaRules Shared => ArenaRules.SharedWeapons;

        private static ArenaFighter Fighter(ArenaHero hero, string weapon, ArenaPolicy policy)
        {
            List<ArenaStat> lines = Shared.RankedPool(hero).Take(Shared.RankedLines).ToList();
            return ArenaResolver.Resolve(ArenaBuild.Ranked(hero.Id, weapon, hero.SkillIds, policy, lines, Shared.Version), Shared);
        }

        private static readonly string[] SharedIds = { ArenaRules.GravityAnvil, ArenaRules.EmberMines, ArenaRules.SearingLance };

        // Every hero with each shared weapon against every hero with its own, a few seeds.
        private static IEnumerable<(ArenaFighter a, ArenaFighter b, int seed)> SharedAgainstOwn(int seeds)
        {
            int n = 0;
            foreach (ArenaHero x in Shared.Heroes)
            foreach (string weapon in SharedIds)
            foreach (ArenaHero y in Shared.Heroes)
            {
                for (int s = 0; s < seeds; s++)
                    yield return (Fighter(x, weapon, (ArenaPolicy)(s % 2)), Fighter(y, y.StartingWeaponId, (ArenaPolicy)((s / 2) % 2)), 3700 + n++);
            }
        }

        internal static IEnumerable<(ArenaFighter a, ArenaFighter b, int seed)> PinnedBatch()
        {
            for (int i = 0; i < 60; i++)
            {
                yield return (ArenaResolver.Resolve(ArenaRivals.Ranked(37, i, Shared), Shared),
                    ArenaResolver.Resolve(ArenaRivals.Ranked(37, 60 + i, Shared), Shared), 3700 + i);
            }
        }

        [Test]
        public void TheOlderTablesAreUntouchedAndTheNewOneIsItsOwn()
        {
            Assert.That(ArenaRules.Current.Version, Is.EqualTo(2));
            Assert.That(ArenaRules.SixHeroes.Version, Is.EqualTo(ArenaRules.SixHeroesVersion));
            Assert.That(Shared.Version, Is.EqualTo(ArenaRules.SharedWeaponsVersion));
            Assert.That(Shared.Hash, Is.Not.EqualTo(ArenaRules.SixHeroes.Hash));
            Assert.That(ArenaRules.SixHeroes.Weapons.Select(w => w.Id), Has.None.AnyOf(SharedIds));
            foreach (ArenaHero h in Shared.Heroes)
            {
                ArenaHero six = ArenaRules.SixHeroes.Hero(h.Id);
                Assert.That(h.WeaponIds, Is.EqualTo(six.WeaponIds.Concat(SharedIds)), h.Id + " carries its own and the three");
                Assert.That((h.Health, h.DamagePermille, h.Passive), Is.EqualTo((six.Health, six.DamagePermille, six.Passive)));
            }
        }

        [Test]
        public void TheNewTableIsPinned()
        {
            ulong fingerprint = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in PinnedBatch())
                fingerprint ^= DuelCore.BestOfThree(a, b, seed).Fingerprint;
            Assert.That(Shared.Hash, Is.EqualTo(PinnedHash), $"0x{Shared.Hash:X16}: the shared weapons' table moved");
            Assert.That(fingerprint, Is.EqualTo(PinnedFingerprint), $"0x{fingerprint:X16}: a shared-weapon duel moved");
        }

        // The Anvil pins, the Mines lay and burst, the Lance strikes: each shows in the log and the credits.
        [Test]
        public void EachWeaponShowsInTheLog()
        {
            var dazes = 0;
            var laid = 0;
            long bursts = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in SharedAgainstOwn(2))
            {
                var log = new DuelLog();
                DuelMatch match = DuelCore.BestOfThree(a, b, seed, log);
                dazes += log.Events.Count(e => e.Kind == DuelEventKind.Daze && e.Effect == ArenaEffect.Pin && e.Side == 1);
                laid += log.Events.Count(e => e.Kind == DuelEventKind.MineLaid && e.Side == 0);
                bursts += match.CreditsA[(int)ArenaEffect.Mines];
            }
            Assert.That(dazes, Is.GreaterThan(0), "the Anvil's blows pin");
            Assert.That(laid, Is.GreaterThan(0), "the Mines lay");
            Assert.That(bursts, Is.GreaterThan(0), "and burst on the foe");
        }

        [Test]
        public void EveryMatchReplaysFromItsLogAlone()
        {
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in SharedAgainstOwn(3))
            {
                var log = new DuelLog();
                DuelMatch match = DuelCore.BestOfThree(a, b, seed, log);
                Assert.That(log.Fingerprint(), Is.EqualTo(match.Fingerprint));
                List<DuelReplayRound> rounds = DuelReplay.Play(log);
                Assert.That(rounds.Count, Is.EqualTo(match.Rounds.Count));
                for (int r = 0; r < rounds.Count; r++)
                {
                    Assert.That(rounds[r].Winner, Is.EqualTo(match.Rounds[r].Winner), $"{a.Hero.Id}/{a.Weapon.Id} v {b.Hero.Id}, seed {seed}");
                    Assert.That((rounds[r].HealthA, rounds[r].HealthB), Is.EqualTo((match.Rounds[r].HealthA, match.Rounds[r].HealthB)),
                        $"{a.Hero.Id}/{a.Weapon.Id} v {b.Hero.Id}, seed {seed}, round {r}");
                }
            }
        }

        [Test]
        public void SequentialEqualsParallel()
        {
            (ArenaFighter a, ArenaFighter b, int seed)[] batch = SharedAgainstOwn(1).ToArray();
            ulong[] first = batch.Select(m => DuelCore.BestOfThree(m.a, m.b, m.seed).Fingerprint).ToArray();
            var second = new ulong[batch.Length];
            Parallel.For(0, batch.Length, i => second[i] = DuelCore.BestOfThree(batch[i].a, batch[i].b, batch[i].seed).Fingerprint);
            Assert.That(second, Is.EqualTo(first));
        }
    }
}
