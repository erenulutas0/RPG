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
        // ArenaProfileBuild.WeaponOf: the arena fights with the weapon asked for when the hero carries it, bought or not
        // (docs/74 section 15), else with the equipped one when the hero carries that, else with the starting one.
        [Test]
        public void TheArenaFightsWithTheWeaponAskedForThenTheEquippedThenTheStarting()
        {
            var bare = new PlayerProfile();
            Assert.That(ArenaProfileBuild.WeaponOf(bare, ArenaRules.Vanguard, ArenaRules.Daggers), Is.EqualTo(ArenaRules.Daggers), "asked for");
            Assert.That(ArenaProfileBuild.WeaponOf(bare, ArenaRules.Vanguard), Is.EqualTo(ArenaRules.Sword), "nothing asked for: the starting Sword");
            var owner = new PlayerProfile(0, null, null, 0, new[] { ArenaRules.Daggers }, ArenaRules.Daggers);
            Assert.That(ArenaProfileBuild.WeaponOf(owner, ArenaRules.Vanguard, ArenaRules.Sword), Is.EqualTo(ArenaRules.Sword),
                "the starting Sword asked for, the Daggers equipped");
            Assert.That(ArenaProfileBuild.WeaponOf(owner, ArenaRules.Vanguard, ArenaRules.Daggers), Is.EqualTo(ArenaRules.Daggers));
            Assert.That(ArenaProfileBuild.WeaponOf(owner, ArenaRules.Vanguard, ArenaRules.CinderSaw), Is.EqualTo(ArenaRules.Daggers),
                "not the Vanguard's: the equipped Daggers");
            Assert.That(ArenaProfileBuild.WeaponOf(owner, ArenaRules.Ilya, ArenaRules.CinderSaw), Is.EqualTo(ArenaRules.Staff),
                "neither is Ilya's: her Staff");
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

        // ProfileGear.cs:326 (`highest + 1`): a restored bag whose next uid lags behind its items' takes the one after the
        // highest - an item that comes back without a uid gets it, and the next one follows.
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

        // ProfileGear.cs:326 (`highest == int.MaxValue ? 1`, task 55's ProfileGear.cs:310:101): an item whose uid is the
        // largest an int holds has no "one after", so the next uid starts again from 1 - the first free one - and an item
        // that comes back without a uid gets 1, not 2.
        [Test]
        public void AUidAtTheTopOfTheRangeStartsTheNextAtOne()
        {
            ProfileGear gear = ProfileGear.Restore(new GearSnapshot
            {
                NextItemUid = 0,
                Items = new[]
                {
                    new GearRecord { Uid = int.MaxValue, ItemId = "item_test_plate", Slot = (int)GearSlot.Armour },
                    new GearRecord { Uid = 0, ItemId = "item_test_charm", Slot = (int)GearSlot.Amulet }
                }
            });
            Assert.That(gear.Bag.Select(i => i.Uid), Is.EqualTo(new[] { int.MaxValue, 1 }));
            Assert.That(gear.NextItemUid, Is.EqualTo(2));
        }

        // PlayerProfile.cs:298 (TrySpendGold, task 55's PlayerProfile.cs:274): a gear operation that costs no gold is paid -
        // nothing spent, not refused, and no throw; only a negative amount is a caller's error.
        [Test]
        public void AGearOperationThatCostsNoGoldIsPaid()
        {
            var profile = new PlayerProfile(0, null, null, 0);
            Assert.That(profile.TrySpendGold(0), Is.True);
            Assert.That(profile.Gold, Is.Zero);
            Assert.That(profile.TrySpendGold(1), Is.False, "short of gold");
            Assert.Throws<ArgumentOutOfRangeException>(() => profile.TrySpendGold(-1));
        }

        // ProfileSkills.cs:45 (ToastShown): skill 3's toast, once shown, reads as shown - else docs/57 5.2's one-line toast
        // that introduces it on its first run would show on every run that carries it.
        [Test]
        public void SkillThreesToastIsShownOnce()
        {
            const string vanguard = "hero_vanguard";
            var profile = new PlayerProfile(HeroSkillUnlock.SkillTwoPrice + HeroSkillUnlock.SkillThreePrice, null, null,
                HeroSkillUnlock.SkillThreeFloor);
            Assert.That(profile.TryForgeSkill(vanguard, 2) && profile.TryForgeSkill(vanguard, 3), Is.True);
            Assert.That(profile.HasShownSkillToast(vanguard, 3), Is.False);
            Assert.That(profile.MarkSkillToastShown(vanguard, 3), Is.True);
            Assert.That(profile.HasShownSkillToast(vanguard, 3), Is.True);
            Assert.That(profile.MarkSkillToastShown(vanguard, 3), Is.False, "once");
            Assert.That(profile.HasShownSkillToast(vanguard, 2), Is.False, "skill 2's toast is its own");
        }
    }
}
