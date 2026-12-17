using System;
using System.Linq;
using System.Reflection;
using Cryptforge.Arena;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 55, Core/'s pure rules: the rules a mutant survived in the files Tools/CombatChecks compiles, each stated
    // as a test.
    public sealed class MutantsCoreTests
    {
        // ArenaProfileBuild.cs:72: the arena fights with a weapon the hero carries only when the profile has it - the starting
        // weapon always, the Forge's ones once bought - else with the equipped one, else the starting one.
        [Test]
        public void TheArenaFightsWithAWeaponOnlyWhenTheProfileHasIt()
        {
            var bare = new PlayerProfile();
            Assert.That(ArenaProfileBuild.WeaponOf(bare, ArenaRules.Vanguard, ArenaRules.Daggers), Is.EqualTo(ArenaRules.Sword),
                "the Daggers not bought: the starting Sword");
            var owner = new PlayerProfile(0, null, null, 0, new[] { ArenaRules.Daggers }, ArenaRules.Daggers);
            Assert.That(ArenaProfileBuild.WeaponOf(owner, ArenaRules.Vanguard, ArenaRules.Sword), Is.EqualTo(ArenaRules.Sword),
                "the starting Sword asked for, the Daggers equipped");
            Assert.That(ArenaProfileBuild.WeaponOf(owner, ArenaRules.Vanguard, ArenaRules.Daggers), Is.EqualTo(ArenaRules.Daggers));
            Assert.That(ArenaProfileBuild.WeaponOf(owner, ArenaRules.Vanguard, ArenaRules.Staff), Is.EqualTo(ArenaRules.Daggers),
                "the Staff not bought: the equipped Daggers");
        }

        // ClimbStateData.cs:56 and :81: a section nothing captured holds nothing - every array of a new climb state is empty,
        // never a default element (the scene's restore reads kindles[0] for every hero when there is one).
        [Test]
        public void ANewClimbStateHoldsNoElement()
        {
            void Check(object section, string path)
            {
                foreach (FieldInfo field in section.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    object value = field.GetValue(section);
                    if (value is Array array)
                        Assert.That(array.Length, Is.Zero, path + field.Name);
                    else if (value != null && field.FieldType.IsClass && field.FieldType != typeof(string))
                        Check(value, path + field.Name + ".");
                }
            }
            Check(new ClimbStateData(), "");
        }

        // PlayerProfile.cs:193: a material added reaches the bag, one included; none added changes nothing and saves nothing.
        [Test]
        public void OneMaterialAddedIsInTheBagAndNoneChangesNothing()
        {
            var profile = new PlayerProfile();
            int changes = 0;
            profile.Changed += () => changes++;
            profile.AddMaterial(MaterialKind.EmberShard, 0);
            Assert.That((profile.Gear.Material(MaterialKind.EmberShard), changes), Is.EqualTo((0, 0)));
            profile.AddMaterial(MaterialKind.EmberShard, 1);
            Assert.That((profile.Gear.Material(MaterialKind.EmberShard), changes), Is.EqualTo((1, 1)));
        }

        // PlayerProfile.cs:225 (and 216): loot counts past the game's kinds are left alone - a deposit reads its arrays up to
        // GearCurrency's counts and never past them.
        [Test]
        public void ALootDepositReadsNoKindPastTheGames()
        {
            var profile = new PlayerProfile();
            var materials = new int[GearCurrency.MaterialCount + 1];
            var boosters = new int[GearCurrency.BoosterCount + 1];
            materials[0] = 2;
            materials[GearCurrency.MaterialCount] = 7;
            boosters[0] = 3;
            boosters[GearCurrency.BoosterCount] = 7;
            profile.DepositLoot(materials, boosters, null);
            Assert.That((profile.Gear.Material((MaterialKind)0), profile.Gear.Booster((BoosterKind)0)), Is.EqualTo((2, 3)));
        }

        // ProfileGear.cs:114: the Anvil's stream index wraps to its start, 0, after int.MaxValue draws, never to 1.
        [Test]
        public void TheAnvilsDrawIndexWrapsToZero()
        {
            ProfileGear gear = ProfileGear.Restore(new GearSnapshot { AnvilSeed = 5, AnvilDraws = int.MaxValue });
            Assert.That(gear.TakeDraw(), Is.Zero);
            Assert.That(gear.TakeDraw(), Is.EqualTo(1));
        }

        // ProfileGear.cs:122: a dropped item reaches the bag at +0 with no pity - its first strike at the Anvil is at the base
        // chance, as a forged weapon's is.
        [Test]
        public void ADroppedItemStartsAtLevelZeroWithNoPity()
        {
            var profile = new PlayerProfile();
            ItemInstance item = profile.AddItem(new ItemDrop("item_test_plate", "Test Plate", GearSlot.Armour, UpgradeRarity.Common,
                new EfsunLine[0], 1, LootSource.Boss));
            Assert.That((item.Level, item.Pity), Is.EqualTo((0, 0)));
        }

        // ProfileGear.cs:166: spending no booster is allowed and changes nothing; spending one the bag lacks is refused.
        [Test]
        public void SpendingNoBoosterChangesNothing()
        {
            var gear = new ProfileGear();
            gear.SpendBooster(BoosterKind.ForgeSeal, 0);
            Assert.That(gear.Booster(BoosterKind.ForgeSeal), Is.Zero);
            Assert.Throws<InvalidOperationException>(() => gear.SpendBooster(BoosterKind.ForgeSeal, 1));
        }

        // ProfileGear.cs:310: a restored bag whose next uid lags behind its items' takes the one after the highest - an item
        // that comes back without a uid gets it, and the next one follows.
        [Test]
        public void TheNextUidFollowsTheHighestRestored()
        {
            ProfileGear gear = ProfileGear.Restore(new GearSnapshot
            {
                NextItemUid = 1,
                Items = new[]
                {
                    new GearRecord { Uid = 5, ItemId = "item_test_plate", Slot = (int)GearSlot.Armour },
                    new GearRecord { Uid = 0, ItemId = "item_test_charm", Slot = (int)GearSlot.Amulet }
                }
            });
            Assert.That(gear.Bag.Select(i => i.Uid), Is.EqualTo(new[] { 5, 6 }));
            Assert.That(gear.NextItemUid, Is.EqualTo(7));
        }
    }
}
