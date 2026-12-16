using System.Collections.Generic;
using System.Linq;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using Cryptforge.Save;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 40, the loot ledger (docs/75's finding 1 and task 38's finding 4). A climb is cut by a kill and resumed from a
    // gate as the scene will (docs/75 section 6): a new run on the same seed, the loot's moments restored to the gate's, a bank
    // made with resumedClimb and the profile reloaded from its save. The floor is then replayed.
    public sealed class LootLedgerTests
    {
        private static readonly ItemTemplate[] Items =
        {
            new ItemTemplate("item_foundry_mail", "Foundry Mail", GearSlot.Armour, 1),
            new ItemTemplate("item_ember_locket", "Ember Locket", GearSlot.Amulet, 1),
            new ItemTemplate("item_cinder_ring", "Cinder Ring", GearSlot.Ring, 1)
        };

        private const int Elites = 6;

        private sealed class Climb
        {
            public RunState Run;
            public RunLoot Loot;
            public RunBank Bank;
        }

        private static Climb Start(int seed, PlayerProfile profile, int moments = -1)
        {
            var climb = new Climb { Run = new RunState(10, 0.5f, 0, seed) };
            climb.Loot = new RunLoot(climb.Run, Items, false);
            if (moments >= 0)
                climb.Loot.RestoreMoments(moments);
            climb.Bank = new RunBank(climb.Run, profile, climb.Loot, resumedClimb: moments >= 0);
            return climb;
        }

        private static void Floor(Climb climb, int floor, int elites, int gold = 0)
        {
            for (int i = 0; i < elites; i++)
                climb.Loot.EliteFelled(floor);
            if (gold > 0)
                climb.Run.AddGold(gold);
        }

        private static void Gate(Climb climb, int floor)
        {
            climb.Loot.FloorCleared(floor);
            climb.Run.SecureGold();
            climb.Loot.Secure();
        }

        // The profile as a kill leaves it: written and read back through the save's fields.
        private static PlayerProfile Reload(PlayerProfile profile)
        {
            var data = new ProfileSaveData();
            ProfileGearSave.Write(profile.Gear.Snapshot(), data);
            return new PlayerProfile(profile.Gold, null, null, 0, gear: ProfileGear.Restore(ProfileGearSave.ToSnapshot(data)));
        }

        private static List<string> Bag(PlayerProfile profile) =>
            profile.Gear.Bag.Select(item => item.ItemId + "/" + (int)item.Rarity + "/" +
                string.Join(",", item.Lines.Select(line => line.Stat + ":" + line.Tier))).ToList();

        private static int MaterialSum(PlayerProfile profile)
        {
            int sum = 0;
            for (int i = 0; i < GearCurrency.MaterialCount; i++)
                sum += profile.Gear.Material((MaterialKind)i);
            for (int i = 0; i < GearCurrency.BoosterCount; i++)
                sum += profile.Gear.Booster((BoosterKind)i);
            return sum;
        }

        // A seed whose floor-2 elites drop an item in the first Elites moments after gate 1, and another in the Elites after.
        private static int SeedWithItems()
        {
            for (int seed = 1; seed <= 2000; seed++)
            {
                var profile = new PlayerProfile();
                Climb climb = Start(seed, profile);
                Gate(climb, 1);
                int before = profile.Gear.Bag.Count;
                Floor(climb, 2, Elites);
                int during = profile.Gear.Bag.Count;
                Floor(climb, 2, Elites);
                if (during > before && profile.Gear.Bag.Count > during)
                    return seed;
            }
            Assert.Fail("no seed in 1-2000 drops items on floor 2's elites before and after the cut");
            return 0;
        }

        [Test]
        public void AResumedFloorsElitesNeverBankTwice()
        {
            int seed = SeedWithItems();
            var profile = new PlayerProfile();
            Climb climb = Start(seed, profile);
            Gate(climb, 1);
            int gateMoments = climb.Loot.Moments;
            Floor(climb, 2, Elites);
            List<string> banked = Bag(profile);
            Assert.That(banked, Is.Not.Empty);

            profile = Reload(profile);
            Climb resumed = Start(seed, profile, gateMoments);
            Floor(resumed, 2, Elites);
            Assert.That(Bag(profile), Is.EqualTo(banked), "the replayed elites drop the same items, banked already");
        }

        [Test]
        public void DropsPastTheCutBankAsInAnUncutClimb()
        {
            int seed = SeedWithItems();
            var uncutProfile = new PlayerProfile();
            Climb uncut = Start(seed, uncutProfile);
            Gate(uncut, 1);
            Floor(uncut, 2, 2 * Elites);

            var profile = new PlayerProfile();
            Climb climb = Start(seed, profile);
            Gate(climb, 1);
            int gateMoments = climb.Loot.Moments;
            Floor(climb, 2, Elites);
            profile = Reload(profile);
            Climb resumed = Start(seed, profile, gateMoments);
            Floor(resumed, 2, 2 * Elites);
            Assert.That(Bag(profile), Is.EqualTo(Bag(uncutProfile)), "each moment banked once: the cut climb's bag is the uncut one's");
        }

        [Test]
        public void AFreshClimbOnTheSameSeedBanksAgain()
        {
            int seed = SeedWithItems();
            var profile = new PlayerProfile();
            Climb first = Start(seed, profile);
            Gate(first, 1);
            Floor(first, 2, Elites, gold: 40);
            Gate(first, 2);
            first.Run.End(RunOutcome.Extracted);
            int items = profile.Gear.Bag.Count, gold = profile.Gold, materials = MaterialSum(profile);

            profile = Reload(profile);
            Climb again = Start(seed, profile);
            Gate(again, 1);
            Floor(again, 2, Elites, gold: 40);
            Gate(again, 2);
            again.Run.End(RunOutcome.Extracted);
            Assert.That(profile.Gear.Bag.Count, Is.EqualTo(2 * items), "the second climb's items");
            Assert.That(profile.Gold, Is.EqualTo(2 * gold), "the second climb's gates");
            Assert.That(MaterialSum(profile), Is.EqualTo(2 * materials));
        }

        [Test]
        public void AnOlderProfileBanksEverything()
        {
            int seed = SeedWithItems();
            var reference = new PlayerProfile();
            Climb uncut = Start(seed, reference);
            Gate(uncut, 1);
            int gateMoments = uncut.Loot.Moments;
            int gateOneItems = reference.Gear.Bag.Count, gateOneMaterials = MaterialSum(reference);
            Floor(uncut, 2, Elites, gold: 40);
            Gate(uncut, 2);

            // A file written before the ledger has none of its fields.
            var data = new ProfileSaveData();
            Assert.That(data.climbSeed + data.climbLootMoments + data.climbGateFloor, Is.EqualTo(0));
            var older = new PlayerProfile(0, null, null, 0, gear: ProfileGear.Restore(ProfileGearSave.ToSnapshot(data)));
            Climb resumed = Start(seed, older, gateMoments);
            Floor(resumed, 2, Elites, gold: 40);
            Gate(resumed, 2);
            Assert.That(Bag(older), Is.EqualTo(Bag(reference).Skip(gateOneItems).ToList()), "the floor's items, as that build banked them");
            Assert.That(older.Gold, Is.EqualTo(40), "the floor's gate");
            Assert.That(MaterialSum(older), Is.EqualTo(MaterialSum(reference) - gateOneMaterials), "the floor's gate");
        }

        // Task 38's finding 4: a kill between gate 2's deposit and its checkpoint leaves gate 1's checkpoint; floor 2 is replayed
        // and its gate must not bank a second time. Gate 3 then banks as usual.
        [Test]
        public void AGateBankedBeforeAKillDoesNotBankAgain()
        {
            int seed = SeedWithItems();
            var profile = new PlayerProfile();
            Climb climb = Start(seed, profile);
            Floor(climb, 1, 2, gold: 25);
            Gate(climb, 1);
            int gateMoments = climb.Loot.Moments;
            Floor(climb, 2, Elites, gold: 40);
            Gate(climb, 2);
            int gold = profile.Gold, materials = MaterialSum(profile);
            Assert.That(gold, Is.EqualTo(65));

            profile = Reload(profile);
            Climb resumed = Start(seed, profile, gateMoments);
            Floor(resumed, 2, Elites, gold: 40);
            Gate(resumed, 2);
            Assert.That(profile.Gold, Is.EqualTo(gold), "gate 2's gold, banked before the kill");
            Assert.That(MaterialSum(profile), Is.EqualTo(materials), "gate 2's materials and boosters");

            Floor(resumed, 3, 2, gold: 30);
            Gate(resumed, 3);
            Assert.That(profile.Gold, Is.EqualTo(gold + 30), "gate 3 banks");
        }

        [Test]
        public void TheLedgerTravelsWithTheSave()
        {
            var profile = new PlayerProfile();
            Assert.That(profile.Gear.TryBankLootMoment(77, 4), Is.True);
            Assert.That(profile.Gear.TryBankGate(77, 3), Is.True);
            ProfileGear gear = Reload(profile).Gear;
            Assert.That((gear.ClimbSeed, gear.ClimbLootMoments, gear.ClimbGateFloor), Is.EqualTo((77, 5, 3)));
            Assert.That(gear.TryBankLootMoment(77, 4), Is.False);
            Assert.That(gear.TryBankLootMoment(77, 5), Is.True);
            Assert.That(gear.TryBankGate(77, 3), Is.False);
            Assert.That(gear.TryBankLootMoment(78, 0), Is.True, "another climb starts the ledger over");
            Assert.That(gear.ClimbGateFloor, Is.EqualTo(0));
        }

        // A resumed bank given the checkpoint's ledger deposits only what was secured after it.
        [Test]
        public void ARestoredLedgerDepositsOnlyWhatCameAfter()
        {
            var profile = new PlayerProfile();
            var run = new RunState(10, 0.5f, 0, 5);
            var bank = new RunBank(run, profile, null, resumedClimb: true);
            bank.RestoreLedger(50, new int[GearCurrency.MaterialCount], new int[GearCurrency.BoosterCount]);
            run.AddGold(70);
            run.SecureGold();
            Assert.That(profile.Gold, Is.EqualTo(20));
            Assert.Throws<System.ArgumentException>(() => bank.RestoreLedger(0, new int[1], new int[GearCurrency.BoosterCount]));
        }
    }
}
