using System;
using System.Linq;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/70's three shared weapons in the scene (built 2026-12-07 behind development/shared-weapons.txt): the one body that
    // decides the pool for the scene's CombatSetup and the simulation's FoundryLevers.SharedWeapons (SharedWeaponPool) - when
    // the three join, and the pool they make, in its order - and the pure pieces of the scene's look: the strike the three
    // leave to SharedWeaponsView (EffectArt) and the placeholder icons they borrow until the owner's are painted
    // (PlaceholderWeaponIcons). In CombatChecks and Unity's EditMode; the switch's file is DevelopmentSwitchTests'.
    public sealed class SharedWeaponPoolTests
    {
        private static readonly string[] Six =
            { "hero_vanguard", "hero_cinder_arcanist", BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };

        [Test]
        public void TheThreeAndTheNewHeroesAreTheSimulations()
        {
            Assert.That(SharedWeaponPool.WeaponIds,
                Is.EqualTo(DescentSimulation.SharedWeapons().Select(w => w.Id).ToArray()), "the Anvil, the Mines, the Lance");
            Assert.That(SharedWeaponPool.NewHeroIds, Is.EqualTo(DescentSimulation.NewHeroes().Select(h => h.Id).ToArray()));
        }

        [Test]
        public void AlwaysJoinsNeverDoesNotAndWithTheNewHeroesAsksAllThree()
        {
            foreach (string[] roster in new[] { null, new string[0], Six, new[] { "hero_vanguard", "hero_cinder_arcanist" } })
            {
                Assert.That(SharedWeaponPool.Joins(SharedWeaponsJoin.Always, roster), Is.True);
                Assert.That(SharedWeaponPool.Joins(SharedWeaponsJoin.Never, roster), Is.False);
            }
            Assert.That(SharedWeaponPool.Joins(SharedWeaponsJoin.WithTheNewHeroes, null), Is.False, "none on the roster");
            Assert.That(SharedWeaponPool.Joins(SharedWeaponsJoin.WithTheNewHeroes, Six), Is.True, "all six");
            Assert.That(SharedWeaponPool.Joins(SharedWeaponsJoin.WithTheNewHeroes,
                new[] { BeaconkeeperRule.HeroId, BastionRule.HeroId, VoltwrightRule.HeroId }), Is.True, "any order");
            foreach (string left in SharedWeaponPool.NewHeroIds)
                Assert.That(SharedWeaponPool.Joins(SharedWeaponsJoin.WithTheNewHeroes, Six.Where(id => id != left).ToArray()),
                    Is.False, "without " + left);
            Assert.Throws<ArgumentOutOfRangeException>(() => SharedWeaponPool.Joins((SharedWeaponsJoin)7, Six));
        }

        [Test]
        public void ThePoolIsTheShippedPoolThenTheThreeEachOnce()
        {
            string[] shipped = { "a", "b", "c" };
            string[] shared = { "x", "b", "y" };
            Assert.That(SharedWeaponPool.Pool(shipped, shared, true), Is.EqualTo(new[] { "a", "b", "c", "x", "y" }));
            Assert.That(SharedWeaponPool.Pool(shipped, shared, false), Is.EqualTo(shipped));
            Assert.That(SharedWeaponPool.Pool(shipped, null, true), Is.EqualTo(shipped));
            Assert.Throws<ArgumentNullException>(() => SharedWeaponPool.Pool<string>(null, shared, true));
            Assert.Throws<ArgumentException>(() => SharedWeaponPool.Pool(new[] { "a", null }, shared, true));
            Assert.Throws<ArgumentException>(() => SharedWeaponPool.Pool(shipped, new[] { "x", null }, true));
        }

        // The simulation's pool is the body's: the shipped six then the three where the lever lets them in, null where not -
        // and the levers the scene's switch stands for read the same.
        [Test]
        public void TheSimulationsPoolIsTheBodys()
        {
            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That(shipped.SharedWeapons, Is.EqualTo(SharedWeaponsJoin.WithTheNewHeroes));
            Assert.That(DescentSimulation.SharedPoolFor(shipped), Is.Null, "the default levers: the shipped path");
            string[] expected = SharedWeaponPool.Pool(DescentSimulation.RosterWeapons().Select(w => w.Id).ToArray(),
                SharedWeaponPool.WeaponIds, true);
            Assert.That(expected.Length, Is.EqualTo(9));
            var six = new DescentSimulation.FoundryLevers { NewHeroesOnRoster = SharedWeaponPool.NewHeroIds };
            Assert.That(DescentSimulation.SharedPoolFor(six).Select(w => w.Id).ToArray(), Is.EqualTo(expected));
            // development/shared-weapons.txt on: Always, on any roster; off: Never, even with the six.
            var on = new DescentSimulation.FoundryLevers { SharedWeapons = SharedWeaponsJoin.Always };
            Assert.That(DescentSimulation.SharedPoolFor(on).Select(w => w.Id).ToArray(), Is.EqualTo(expected));
            var off = new DescentSimulation.FoundryLevers
                { SharedWeapons = SharedWeaponsJoin.Never, NewHeroesOnRoster = SharedWeaponPool.NewHeroIds };
            Assert.That(DescentSimulation.SharedPoolFor(off), Is.Null);
            // The Vanguard's cards with the switch on and the six on the roster: its Sword, then the three.
            six.RiftbladeOnRoster = false;
            Assert.That(DescentSimulation.CatalogueFor("weapon_sword", six).Select(w => w.Id).ToArray(),
                Is.EqualTo(new[] { "weapon_sword", "weapon_daggers" }.Concat(SharedWeaponPool.WeaponIds).ToArray()),
                "the Daggers stay shared without nix.txt");
            six.RiftbladeOnRoster = true;
            Assert.That(DescentSimulation.CatalogueFor("weapon_sword", six).Select(w => w.Id).ToArray(),
                Is.EqualTo(new[] { "weapon_sword" }.Concat(SharedWeaponPool.WeaponIds).ToArray()), "with nix.txt: the six-hero roster");
        }

        // The scene's strike for the three is SharedWeaponsView's: CombatEffectsView draws only a crit's star for them, and
        // every other weapon strikes as it did.
        [Test]
        public void TheThreeStrikeThroughTheirOwnView()
        {
            Assert.That(EffectArt.StrikeFor(GravityAnvilRule.WeaponId, WeaponBehavior.Area), Is.EqualTo(StrikeEffect.SharedWeapon));
            Assert.That(EffectArt.StrikeFor(EmberMineRule.WeaponId, WeaponBehavior.Mines), Is.EqualTo(StrikeEffect.SharedWeapon));
            Assert.That(EffectArt.StrikeFor(SearingLanceRule.WeaponId, WeaponBehavior.Pierce), Is.EqualTo(StrikeEffect.SharedWeapon));
            Assert.That(EffectArt.StrikeFor(WeaponRoster.MagmaMortarId, WeaponBehavior.Area), Is.EqualTo(StrikeEffect.MortarBlast));
            Assert.That(EffectArt.StrikeFor("weapon_staff", WeaponBehavior.Area), Is.EqualTo(StrikeEffect.StaffBlast));
        }

        // Placeholders until the owner paints docs/70 section 9's icons: each of the three and its three lines borrows the
        // icon of a weapon or line the scene already offers, tinted with its own light; nothing else borrows; no tint is the
        // telegraphs' red-orange.
        [Test]
        public void EachOfTheThreeAndItsLinesBorrowsAnOfferedIcon()
        {
            var placeholders = DescentSimulation.SharedWeapons()
                .SelectMany(w => new[] { w.Id }.Concat(w.Lines.Select(l => l.Id))).ToArray();
            Assert.That(placeholders.Length, Is.EqualTo(12));
            Assert.That(Enumerable.Range(0, PlaceholderWeaponIcons.Count).Select(PlaceholderWeaponIcons.IdAt),
                Is.EquivalentTo(placeholders));
            var offered = new[] { DescentSimulation.MagmaMortar(), DescentSimulation.CinderSaw(), DescentSimulation.ForgeBow() }
                .SelectMany(w => new[] { w.Id }.Concat(w.Lines.Select(l => l.Id))).ToArray();
            foreach (string id in placeholders)
            {
                Assert.That(PlaceholderWeaponIcons.TryBorrow(id, out string borrowed, out Rgba tint), Is.True, id);
                Assert.That(offered, Does.Contain(borrowed), id);
                Assert.That(tint, Is.Not.EqualTo(new Rgba(255, 90, 60)), id + ": not the telegraphs' red-orange");
                Assert.That(tint.R + tint.G + tint.B, Is.GreaterThan(400), id + ": a light tint, so the icon reads");
            }
            foreach (string other in new[] { "weapon_sword", WeaponRoster.MagmaMortarId, "line_magma_mortar_damage", "tome_force", null, "" })
                Assert.That(PlaceholderWeaponIcons.TryBorrow(other, out _, out _), Is.False, other ?? "null");
        }
    }
}
