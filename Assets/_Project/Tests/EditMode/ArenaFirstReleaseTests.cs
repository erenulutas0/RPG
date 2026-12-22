using System.Collections.Generic;
using System.Linq;
using Cryptforge.Arena;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/74 section 15 (docs/95 decisions 17, 21, 24): the arena every player fights under, version 6 - the six heroes, each
    // with its own weapons, the Gravity Anvil and the Searing Lance, a second damage coefficient on those two, and no Ember
    // Mines. The older tables stand by their own pins. Also in Tools/CombatChecks, so Mono and .NET hold the same pins.
    public sealed class ArenaFirstReleaseTests
    {
        // ArenaRules.FirstRelease's hash and the XOR of PinnedBatch's fingerprints under it. It ships: a change that moves either
        // is a new version, beside this one, never a new value here.
        private const ulong PinnedHash = 0x29E94166E03FADB2UL;
        private const ulong PinnedFingerprint = 0xE3EBA536B03B813AUL;

        private static ArenaRules Rules => ArenaRules.FirstRelease;
        private static readonly string[] SharedIds = { ArenaRules.GravityAnvil, ArenaRules.SearingLance };

        // Ranked rivals 0-59 of seed 95 against rivals 60-119, one seed a pair.
        private static IEnumerable<(ArenaFighter a, ArenaFighter b, int seed)> PinnedBatch()
        {
            for (int i = 0; i < 60; i++)
            {
                yield return (ArenaResolver.Resolve(ArenaRivals.Ranked(95, i, Rules), Rules),
                    ArenaResolver.Resolve(ArenaRivals.Ranked(95, 60 + i, Rules), Rules), 9500 + i);
            }
        }

        [Test]
        public void TheTableIsPinned()
        {
            ulong fingerprint = 0;
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in PinnedBatch())
                fingerprint ^= DuelCore.BestOfThree(a, b, seed).Fingerprint;
            Assert.That((Rules.Version, ArenaHash.Hex(Rules.Hash), ArenaHash.Hex(fingerprint)),
                Is.EqualTo((6, ArenaHash.Hex(PinnedHash), ArenaHash.Hex(PinnedFingerprint))), "the first release's table moved: make a new version");
        }

        [Test]
        public void TheOlderTablesStandByTheirHashes()
        {
            Assert.That(new[] { ArenaRules.Current, ArenaRules.SixHeroes, ArenaRules.SharedWeapons }.Select(r => (r.Version, ArenaHash.Hex(r.Hash))),
                Is.EqualTo(new[] { (2, "1AF9F58A1ED37422"), (3, "5410A8FD3B663924"), (4, "FE6AA0364D797A53") }));
        }

        // The approved option: each hero carries its own weapons and the two shared ones, prices them apart, and nobody has the Mines.
        [Test]
        public void EveryHeroCarriesTheTwoSharedWeaponsAtACoefficientOfTheirOwnAndNobodyTheMines()
        {
            Assert.That(Rules.Heroes.Select(h => h.Id), Is.EqualTo(ArenaRules.SixHeroes.Heroes.Select(h => h.Id)));
            foreach (ArenaHero h in Rules.Heroes)
            {
                ArenaHero six = ArenaRules.SixHeroes.Hero(h.Id);
                Assert.That(h.WeaponIds, Is.EqualTo(six.WeaponIds.Concat(SharedIds)), h.Id);
                Assert.That((h.Health, h.SpeedPerTick, h.BurnOnHit, h.Passive, h.ReachBonus, h.PlatePoints),
                    Is.EqualTo((six.Health, six.SpeedPerTick, six.BurnOnHit, six.Passive, six.ReachBonus, six.PlatePoints)), h.Id);
                Assert.That(h.SkillIds, Is.EqualTo(six.SkillIds), h.Id);
                Assert.That((h.DamageWith(true), h.DamageWith(false)), Is.EqualTo((h.DamagePermille, h.SharedDamagePermille)), h.Id);
                Assert.That(h.SharedDamagePermille, Is.Not.Zero, h.Id);
                Assert.That((h.SharedHealthPermille, h.HealthWith(false)), Is.EqualTo((0, h.HealthPermille)), h.Id + ": one health");
                foreach (string weapon in h.WeaponIds)
                    Assert.That(Rules.Weapon(weapon), Is.Not.Null, h.Id + "'s " + weapon);
            }
            Assert.That(Rules.Weapons.Where(w => w.Shared).Select(w => w.Id), Is.EqualTo(SharedIds));
            Assert.That(Rules.Weapon(ArenaRules.EmberMines), Is.Null);
            Assert.That(new[] { ArenaRules.Current, ArenaRules.SixHeroes, ArenaRules.SharedWeapons, ArenaRules.FullIndex, Rules }.Select(r => r.LeavesOutTheMines),
                Is.EqualTo(new[] { false, false, false, false, true }), "only this table knows the shared weapons and leaves one out");
            // The shipped two fight with their own weapons at the coefficients they always had.
            foreach (string id in new[] { ArenaRules.Vanguard, ArenaRules.Ilya })
                Assert.That((Rules.Hero(id).DamagePermille, Rules.Hero(id).HealthPermille),
                    Is.EqualTo((ArenaRules.Current.Hero(id).DamagePermille, ArenaRules.Current.Hero(id).HealthPermille)), id);
        }

        // A thousand rivals a seed: all six heroes, every weapon of the table, and never the Mines.
        [Test]
        public void RivalsAreDrawnFromTheSixAndNeverCarryTheMines()
        {
            ArenaBuild[] drawn = Enumerable.Range(0, 1000).Select(i => ArenaRivals.Ranked(2026, i, Rules)).ToArray();
            Assert.That(drawn.Select(b => b.HeroId).Distinct(), Is.EquivalentTo(Rules.Heroes.Select(h => h.Id)));
            Assert.That(drawn.Select(b => b.WeaponId).Distinct(), Is.EquivalentTo(Rules.Weapons.Select(w => w.Id)));
            Assert.That(drawn.All(b => ArenaResolver.WeaponOf(b, Rules) == b.WeaponId), Is.True, "each carries what it was drawn with");
        }

        // The player who has only the Mines - owned, equipped and named by the stored build - fights with the hero's own weapon,
        // whichever hero is picked, in both arenas; so does a past hero kept with them.
        [Test]
        public void APlayerWithOnlyTheMinesFightsWithTheHerosOwnWeapon()
        {
            var profile = new PlayerProfile(0, null, null, 0, new[] { ArenaRules.EmberMines }, ArenaRules.EmberMines);
            Assert.That(profile.EquippedWeaponId, Is.EqualTo(ArenaRules.EmberMines));
            foreach (ArenaHero h in Rules.Heroes)
            {
                Assert.That(ArenaProfileBuild.WeaponOf(profile, h.Id, ArenaRules.EmberMines, Rules), Is.EqualTo(h.StartingWeaponId), h.Id);
                foreach (ArenaBuild build in new[]
                         {
                             ArenaProfileBuild.Ranked(profile, h.Id, null, ArenaPolicy.Careful, ArenaRules.EmberMines, Rules),
                             ArenaProfileBuild.Open(profile, h.Id, ArenaPolicy.Careful, ArenaRules.EmberMines, Rules)
                         })
                    Assert.That((build.WeaponId, ArenaResolver.Resolve(build, Rules).Weapon.Id), Is.EqualTo((h.StartingWeaponId, h.StartingWeaponId)), h.Id);
                ArenaBuild kept = ArenaBuild.Ranked(h.Id, ArenaRules.EmberMines, h.SkillIds, ArenaPolicy.Bold, null, ArenaRules.SharedWeaponsVersion);
                Assert.That((ArenaResolver.WeaponOf(kept, Rules), ArenaResolver.Resolve(kept, Rules).Weapon.Id),
                    Is.EqualTo((h.StartingWeaponId, h.StartingWeaponId)), h.Id + " kept with the Mines");
            }
            Assert.That(ArenaResolver.WeaponOf(ArenaBuild.Ranked("hero_none", ArenaRules.Sword, null, ArenaPolicy.Careful, null), Rules), Is.Null);
        }

        // Retort's bank with a shared weapon (docs/74 section 15): it never fills, so Groundbreak deals its own damage there and
        // the log says no bank was ready; with the Saw it fills and is cashed as before. Version 4 keeps its own rule.
        [Test]
        public void OrrsBankFillsOnHisSawAlone()
        {
            ArenaHero orr = Rules.Hero(ArenaRules.Bastion);
            (int ready, long groundbreak) Read(string weapon, ArenaRules rules)
            {
                int ready = 0;
                long most = 0;
                for (int seed = 1; seed <= 20; seed++)
                {
                    var log = new DuelLog();
                    ArenaHero foe = rules.Hero(ArenaRules.Vanguard);
                    ArenaFighter a = ArenaResolver.Resolve(ArenaBuild.Ranked(orr.Id, weapon, orr.SkillIds, ArenaPolicy.Bold,
                        new[] { ArenaStat.MaxHealth, ArenaStat.Armour, ArenaStat.MoveSpeed }, rules.Version), rules);
                    ArenaFighter b = ArenaResolver.Resolve(ArenaBuild.Ranked(foe.Id, foe.StartingWeaponId, foe.SkillIds, ArenaPolicy.Bold,
                        rules.RankedPool(foe).Take(rules.RankedLines), rules.Version), rules);
                    DuelCore.BestOfThree(a, b, seed, log);
                    ready += log.Events.Count(e => e.Kind == DuelEventKind.Retort && e.Side == 0);
                    foreach (DuelEvent e in log.Events)
                    {
                        if (e.Kind == DuelEventKind.Hit && e.Side == 0 && e.Effect == ArenaEffect.Groundbreak)
                            most = System.Math.Max(most, e.Value);
                    }
                }
                return (ready, most);
            }
            foreach (string weapon in SharedIds)
            {
                (int ready, long groundbreak) now = Read(weapon, Rules);
                Assert.That(now.ready, Is.Zero, weapon);
                Assert.That(now.groundbreak, Is.GreaterThan(0).And.LessThan(Read(weapon, ArenaRules.SharedWeapons).groundbreak), weapon);
                Assert.That(Read(weapon, ArenaRules.SharedWeapons).ready, Is.GreaterThan(0), weapon + " under version 4");
            }
            Assert.That(Read(ArenaRules.CinderSaw, Rules).ready, Is.GreaterThan(0));
        }

        // The rack is gone (docs/63), so nobody can come to own a weapon: every weapon a table gives a hero is every player's, in
        // both arenas, the older table's Staff and Daggers too. One the hero does not carry is still never fielded.
        [Test]
        public void EveryWeaponOfTheTableIsOpenToAPlayerWhoOwnsNone()
        {
            var bare = new PlayerProfile(0, null, null, 0);
            foreach (ArenaRules rules in new[] { ArenaRules.Current, Rules })
            {
                foreach (ArenaHero h in rules.Heroes)
                {
                    foreach (string weapon in h.WeaponIds)
                    {
                        foreach (ArenaBuild build in new[]
                                 {
                                     ArenaProfileBuild.Ranked(bare, h.Id, rules.RankedPool(h).Take(rules.RankedLines), ArenaPolicy.Bold, weapon, rules),
                                     ArenaProfileBuild.Open(bare, h.Id, ArenaPolicy.Bold, weapon, rules)
                                 })
                            Assert.That((build.WeaponId, ArenaResolver.Resolve(build, rules).Weapon.Id), Is.EqualTo((weapon, weapon)), h.Id);
                    }
                    Assert.That(ArenaProfileBuild.WeaponOf(bare, h.Id, null, rules), Is.EqualTo(h.StartingWeaponId), "nothing asked for: its own");
                }
            }
            Assert.That(ArenaProfileBuild.WeaponOf(bare, ArenaRules.Ilya, ArenaRules.Daggers, Rules), Is.EqualTo(ArenaRules.Staff));
            Assert.That(ArenaProfileBuild.WeaponOf(bare, "hero_none", ArenaRules.Sword, Rules), Is.Null);
        }

        // Who is told why the Mines are not there: the player who owns them or whose stored build held them, under this table alone.
        [Test]
        public void OnlyAPlayerWhoHasTheMinesIsToldTheyAreLeftOut()
        {
            var with = new PlayerProfile(0, null, null, 0, new[] { ArenaRules.EmberMines });
            var without = new PlayerProfile(0, null, null, 0, new[] { ArenaRules.GravityAnvil, ArenaRules.Staff });
            Assert.That(ArenaProfileBuild.MissesTheMines(with, null, Rules), Is.True);
            Assert.That(ArenaProfileBuild.MissesTheMines(without, ArenaRules.EmberMines, Rules), Is.True, "the stored build held them");
            Assert.That(ArenaProfileBuild.MissesTheMines(without, ArenaRules.Sword, Rules), Is.False);
            Assert.That(ArenaProfileBuild.MissesTheMines(null, null, Rules), Is.False);
            Assert.That(ArenaProfileBuild.MissesTheMines(with, ArenaRules.EmberMines, ArenaRules.Current), Is.False, "the older arena never had them");
            Assert.That(ArenaProfileBuild.MissesTheMines(with, ArenaRules.EmberMines, ArenaRules.SharedWeapons), Is.False);
        }

        [Test]
        public void EveryMatchReplaysFromItsLogAlone()
        {
            foreach ((ArenaFighter a, ArenaFighter b, int seed) in PinnedBatch())
            {
                var log = new DuelLog();
                DuelMatch match = DuelCore.BestOfThree(a, b, seed, log);
                Assert.That(log.Fingerprint(), Is.EqualTo(match.Fingerprint));
                Assert.That(DuelReplay.Play(log).Select(r => (r.Winner, r.HealthA, r.HealthB)),
                    Is.EqualTo(match.Rounds.Select(r => (r.Winner, r.HealthA, r.HealthB))), $"{a.Hero.Id}/{a.Weapon.Id} v {b.Hero.Id}/{b.Weapon.Id}, seed {seed}");
                Assert.That(log.Events.Any(e => e.Kind == DuelEventKind.MineLaid), Is.False);
            }
        }
    }
}
