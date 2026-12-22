using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Cryptforge.Analytics;
using Cryptforge.Combat;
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

        // A resumed bank given the checkpoint's gates deposits only what was secured after them.
        [Test]
        public void ARestoredLedgerDepositsOnlyWhatCameAfter()
        {
            var profile = new PlayerProfile();
            var run = new RunState(10, 0.5f, 0, 5);
            var bank = new RunBank(run, profile, null, resumedClimb: true);
            ClimbStateData State(int floor, int gold, int materials) => new ClimbStateData
            {
                gates = new[]
                {
                    new ClimbStateData.GateData
                    {
                        floor = floor, banked = true, gold = gold, materials = new int[materials], boosters = new int[GearCurrency.BoosterCount]
                    }
                }
            };
            bank.RestoreClimb(State(0, 50, GearCurrency.MaterialCount));
            run.AddGold(70);
            run.SecureGold();
            Assert.That(profile.Gold, Is.EqualTo(20));
            RunBank Fresh() => new RunBank(new RunState(10, 0.5f, 0, 5), profile, null, resumedClimb: true);
            Assert.Throws<System.ArgumentException>(() => Fresh().RestoreClimb(State(0, 0, 1)), "one count a kind");
            Assert.Throws<System.ArgumentOutOfRangeException>(() => Fresh().RestoreClimb(State(0, -1, GearCurrency.MaterialCount)));
            Assert.Throws<System.ArgumentException>(() => Fresh().RestoreClimb(State(3, 10, GearCurrency.MaterialCount)),
                "a gate past the floor the satchel cleared last");
        }

        // ---- docs/75 section 14: the review's fixes (2026-12-17) ----------------------------------------------------------
        //
        // The climb as the scene plays it: each Descend through RunBank.SecureGate, the gate's checkpoint captured after it
        // (docs/75 section 10), and a resume restored from that checkpoint's text into a bank made with resumedClimb.

        private static void Descend(Climb climb, int floor)
        {
            climb.Loot.FloorCleared(floor);
            climb.Bank.SecureGate();
        }

        private static ClimbStateData Checkpoint(Climb climb)
        {
            var state = new ClimbStateData();
            climb.Bank.CaptureClimb(state);
            climb.Loot.CaptureClimb(state);
            climb.Run.CaptureClimb(state);
            return ClimbRestoreTests.RoundTrip(state);
        }

        private static Climb Resume(int seed, PlayerProfile profile, ClimbStateData checkpoint)
        {
            var climb = new Climb { Run = new RunState(10, 0.5f, 0, seed) };
            climb.Loot = new RunLoot(climb.Run, Items, false);
            climb.Bank = new RunBank(climb.Run, profile, climb.Loot, resumedClimb: true);
            ClimbStateData state = ClimbRestoreTests.RoundTrip(checkpoint);
            climb.Loot.RestoreClimb(state);
            climb.Bank.RestoreClimb(state);
            climb.Run.RestoreClimb(state);
            return climb;
        }

        // Everything a run banks: gold, materials and boosters by kind, and the bag.
        private static string Holdings(PlayerProfile profile) =>
            profile.Gold + " | " +
            string.Join(",", Enumerable.Range(0, GearCurrency.MaterialCount).Select(i => profile.Gear.Material((MaterialKind)i))) + " | " +
            string.Join(",", Enumerable.Range(0, GearCurrency.BoosterCount).Select(i => profile.Gear.Booster((BoosterKind)i))) + " | " +
            string.Join(";", Bag(profile));

        // Floor 1 to its Descend, the checkpoint of floor 2 written, floor 2 played to its gate and the Descend taken there.
        // The profile is then as gate 2's deposit left it, and the checkpoint is still gate 1's: the kill between them.
        private static ClimbStateData ToGateTwo(int seed, PlayerProfile profile, out Climb climb)
        {
            climb = Start(seed, profile);
            Floor(climb, 1, 2, gold: 25);
            Descend(climb, 1);
            ClimbStateData checkpoint = Checkpoint(climb);
            Floor(climb, 2, Elites, gold: 40);
            Descend(climb, 2);
            return checkpoint;
        }

        // Finding 1, scenario B: the gate's gold and its loot were two saves, and a kill between them left the gate banked
        // with its loot not; the replay's gate then only marked the loot. One deposit, one save: a kill after it replays the
        // floor and its gate banks nothing again, and the profile is the uncut climb's.
        [Test]
        public void AGatesGoldAndLootAreOneSaveSoAKillAtItLosesNothing()
        {
            int seed = SeedWithItems();
            var uncut = new PlayerProfile();
            ToGateTwo(seed, uncut, out _);

            var profile = new PlayerProfile();
            Climb climb = Start(seed, profile);
            Floor(climb, 1, 2, gold: 25);
            Descend(climb, 1);
            ClimbStateData checkpoint = Checkpoint(climb);
            Floor(climb, 2, Elites, gold: 40);
            var saves = new List<PlayerProfile>();
            profile.Changed += () => saves.Add(Reload(profile));
            Descend(climb, 2);

            Assert.That(saves, Is.Not.Empty);
            foreach (PlayerProfile killed in saves)
            {
                Climb resumed = Resume(seed, killed, checkpoint);
                Floor(resumed, 2, Elites, gold: 40);
                Descend(resumed, 2);
                Assert.That(Holdings(killed), Is.EqualTo(Holdings(uncut)), "killed at a save of gate 2, floor 2 replayed and descended");
            }
            Assert.That(saves.Count, Is.EqualTo(1), "the gate's gold, materials and boosters in one save");
        }

        // Finding 1, scenario A: a kill after gate 2's deposit, before its checkpoint; floor 2 is replayed from gate 1's and
        // the player extracts at gate 2. Its gold and loot are in the profile already.
        [Test]
        public void AnExtractAtAGateBankedBeforeAKillBanksNothingAgain()
        {
            int seed = SeedWithItems();
            var profile = new PlayerProfile();
            ClimbStateData checkpoint = ToGateTwo(seed, profile, out _);
            profile = Reload(profile);
            string banked = Holdings(profile);

            Climb resumed = Resume(seed, profile, checkpoint);
            Floor(resumed, 2, Elites, gold: 40);
            resumed.Loot.FloorCleared(2);
            resumed.Run.End(RunOutcome.Extracted);
            Assert.That(Holdings(profile), Is.EqualTo(banked), "floor 2's gold, materials and boosters were banked at its gate");
            Assert.That(resumed.Bank.Deposited, Is.EqualTo(resumed.Run.GoldBanked), "marked deposited");
        }

        // The same kill, and a death on the replayed floor before its gate: its part was banked at gate 2 already.
        [Test]
        public void ADeathOnAFloorWhoseGateWasBankedBeforeAKillBanksNothingAgain()
        {
            int seed = SeedWithItems();
            var profile = new PlayerProfile();
            ClimbStateData checkpoint = ToGateTwo(seed, profile, out _);
            profile = Reload(profile);
            string banked = Holdings(profile);

            Climb resumed = Resume(seed, profile, checkpoint);
            Floor(resumed, 2, Elites / 2, gold: 20);
            resumed.Run.End(RunOutcome.Defeat);
            Assert.That(Holdings(profile), Is.EqualTo(banked), "nothing of floor 2's part again");
        }

        // The rule is exact: past the replayed gate (marked, not banked) floor 3 is the climb's own, and a death there keeps its
        // share as the uncut climb's does.
        [Test]
        public void PastTheReplayedGateTheClimbBanksAsUncut()
        {
            int seed = SeedWithItems();
            var uncutProfile = new PlayerProfile();
            ToGateTwo(seed, uncutProfile, out Climb uncut);
            Floor(uncut, 3, 3, gold: 30);
            uncut.Run.End(RunOutcome.Defeat);

            var profile = new PlayerProfile();
            ClimbStateData checkpoint = ToGateTwo(seed, profile, out _);
            profile = Reload(profile);
            Climb resumed = Resume(seed, profile, checkpoint);
            Floor(resumed, 2, Elites, gold: 40);
            Descend(resumed, 2);
            Floor(resumed, 3, 3, gold: 30);
            resumed.Run.End(RunOutcome.Defeat);
            Assert.That(Holdings(profile), Is.EqualTo(Holdings(uncutProfile)));
        }

        // A kill on floor 2 after its checkpoint (no gate banked past it): the resumed run's death keeps floor 2's share as
        // the uncut climb's does. The resumed bank knows its last gate from the checkpoint (RunBank.RestoreClimb).
        [Test]
        public void ADeathOnAResumedFloorWhoseGateWasNotBankedKeepsItsShare()
        {
            int seed = SeedWithItems();
            foreach (RunOutcome outcome in new[] { RunOutcome.Defeat, RunOutcome.Extracted })
            {
                var uncutProfile = new PlayerProfile();
                Climb uncut = Start(seed, uncutProfile);
                Floor(uncut, 1, 2, gold: 25);
                Descend(uncut, 1);
                Floor(uncut, 2, Elites, gold: 40);
                if (outcome == RunOutcome.Extracted)
                    uncut.Loot.FloorCleared(2);
                uncut.Run.End(outcome);

                var profile = new PlayerProfile();
                Climb climb = Start(seed, profile);
                Floor(climb, 1, 2, gold: 25);
                Descend(climb, 1);
                ClimbStateData checkpoint = Checkpoint(climb);
                Floor(climb, 2, 2, gold: 10);
                profile = Reload(profile);
                Climb resumed = Resume(seed, profile, checkpoint);
                Floor(resumed, 2, Elites, gold: 40);
                if (outcome == RunOutcome.Extracted)
                    resumed.Loot.FloorCleared(2);
                resumed.Run.End(outcome);
                Assert.That(Holdings(profile), Is.EqualTo(Holdings(uncutProfile)), outcome.ToString());
            }
        }

        // Finding 2: the run's end marks the climb ended in the ledger, in the one save of its end deposit, so a checkpoint
        // whose deletion failed is refused (CombatSetup.ResumeProblem). A fresh climb on the seed starts the ledger again.
        [Test]
        public void TheRunsEndMarksTheClimbEndedInTheSaveOfItsDeposit()
        {
            int seed = SeedWithItems();
            foreach (RunOutcome outcome in new[] { RunOutcome.Extracted, RunOutcome.Defeat, RunOutcome.Victory })
            {
                var profile = new PlayerProfile();
                Climb climb = Start(seed, profile);
                Floor(climb, 1, 2, gold: 25);
                Descend(climb, 1);
                Floor(climb, 2, 3, gold: 40);
                var saves = new List<PlayerProfile>();
                profile.Changed += () => saves.Add(Reload(profile));
                climb.Run.End(outcome);

                Assert.That(saves.Count, Is.EqualTo(1), $"{outcome}: the run's end is one save");
                PlayerProfile saved = saves[0];
                Assert.That((saved.Gear.ClimbSeed, saved.Gear.ClimbEnded), Is.EqualTo((seed, true)), outcome.ToString());
                Assert.That(saved.Gold, Is.EqualTo(climb.Run.GoldBanked), outcome.ToString());
                Assert.That(saved.Gear.TryBankLootMoment(seed, climb.Loot.Moments), Is.False, "nothing more of the climb banks");

                new RunBank(new RunState(10, 0.5f, 0, seed), saved);
                Assert.That(saved.Gear.ClimbEnded, Is.False, "a fresh climb on the seed");
            }
        }

        // Without resume.txt (a fresh climb, nothing replayed) the gate's one deposit banks what the two events bank alone,
        // and the run's end what the run and its satchel say: the banked gold, every secured material and booster and the
        // share of the rest the end keeps. Many seeds, the three ends.
        [Test]
        public void AFreshClimbBanksExactlyAsTheTwoEventsDid()
        {
            foreach (RunOutcome outcome in new[] { RunOutcome.Extracted, RunOutcome.Defeat, RunOutcome.Victory })
                for (int seed = 1; seed <= 150; seed++)
                {
                    var byEvents = new PlayerProfile();
                    var byGate = new PlayerProfile();
                    Climb events = Start(seed, byEvents);
                    Climb gate = Start(seed, byGate);
                    int gateSaves = 0;
                    byGate.Changed += () => gateSaves++;
                    for (int floor = 1; floor <= 3; floor++)
                    {
                        foreach (Climb climb in new[] { events, gate })
                        {
                            Floor(climb, floor, 1 + (seed + floor) % 5, gold: 7 * floor + seed % 11);
                            climb.Loot.BossFelled(floor);
                        }
                        if (floor == 3)
                            break;
                        Gate(events, floor);
                        int before = gateSaves;
                        Descend(gate, floor);
                        Assert.That(gateSaves - before, Is.EqualTo(1), $"seed {seed} gate {floor}: one save");
                        Assert.That(Holdings(byGate), Is.EqualTo(Holdings(byEvents)), $"seed {seed} gate {floor}");
                        Assert.That(gate.Bank.Deposited, Is.EqualTo(events.Bank.Deposited));
                    }
                    foreach (Climb climb in new[] { events, gate })
                    {
                        if (outcome != RunOutcome.Defeat)
                            climb.Loot.FloorCleared(3);
                        climb.Run.End(outcome);
                    }
                    Assert.That(Holdings(byGate), Is.EqualTo(Holdings(byEvents)), $"seed {seed} {outcome}");
                    for (int i = 0; i < GearCurrency.MaterialCount; i++)
                        Assert.That(gate.Bank.MaterialDeposited((MaterialKind)i), Is.EqualTo(events.Bank.MaterialDeposited((MaterialKind)i)));
                    for (int i = 0; i < GearCurrency.BoosterCount; i++)
                        Assert.That(gate.Bank.BoosterDeposited((BoosterKind)i), Is.EqualTo(events.Bank.BoosterDeposited((BoosterKind)i)));

                    // What the run and its satchel say, independent of the bank: no item melted (the bag is far from full).
                    LootSettlement settlement = gate.Loot.Settlement;
                    Assert.That(byGate.Gold, Is.EqualTo(gate.Run.GoldBanked), $"seed {seed} {outcome}: gold");
                    for (int i = 0; i < GearCurrency.MaterialCount; i++)
                        Assert.That(byGate.Gear.Material((MaterialKind)i),
                            Is.EqualTo(gate.Loot.SecuredMaterial((MaterialKind)i) + settlement.MaterialsKept[i]), $"seed {seed} material {i}");
                    for (int i = 0; i < GearCurrency.BoosterCount; i++)
                        Assert.That(byGate.Gear.Booster((BoosterKind)i),
                            Is.EqualTo(gate.Loot.SecuredBooster((BoosterKind)i) + settlement.BoostersKept[i]), $"seed {seed} booster {i}");
                    Assert.That(byGate.Gear.Bag.Count, Is.EqualTo(gate.Loot.Items.Count));
                }
        }

        // ---- docs/75 section 16 (docs/73 tasks 60 and 62): the bank's lists and sums over a resume ------------------------

        private static PlayerProfile WithAFullBag(int free)
        {
            var profile = new PlayerProfile();
            while (profile.Gear.Bag.Count < ProfileGear.BagCapacity - free)
                profile.Gear.AddItem("item_old_ring", GearSlot.Ring, UpgradeRarity.Common, new EfsunLine[0]);
            return profile;
        }

        private static string Screen(Climb climb)
        {
            LootText.Describe(climb.Loot, climb.Bank.ItemDeposits, out string banked, out string lost);
            LootText.Compact(climb.Loot, climb.Bank.ItemDeposits, out string shortBanked, out string shortLost);
            return string.Join(" / ", banked, lost, shortBanked, shortLost, climb.Bank.ItemDeposits.MeltGold, climb.Bank.ItemDeposits.MeltEmber);
        }

        // Task 60 (b): the items the killed part stored and melted, those of the gates behind the checkpoint and those of the
        // floor played again (banked before: the profile holds them already), read on the resumed run's result screen as an
        // uncut climb's: a full bag's melted ones melted, with their gold and embers.
        [Test]
        public void TheResultScreenTellsTheWholeClimbsItems()
        {
            int seed = SeedWithItems();
            int melted = 0;
            for (int free = 0; free <= 3; free++)
            {
                Climb uncut = Start(seed, WithAFullBag(free));
                Floor(uncut, 1, Elites, gold: 25);
                Descend(uncut, 1);
                Floor(uncut, 2, 2 * Elites, gold: 40);
                Descend(uncut, 2);
                uncut.Run.End(RunOutcome.Extracted);
                melted += uncut.Bank.ItemDeposits.Melted.Count;

                PlayerProfile profile = WithAFullBag(free);
                Climb climb = Start(seed, profile);
                Floor(climb, 1, Elites, gold: 25);
                Descend(climb, 1);
                ClimbStateData checkpoint = Checkpoint(climb);
                Floor(climb, 2, Elites, gold: 15);
                profile = Reload(profile);
                Climb resumed = Resume(seed, profile, checkpoint);
                Floor(resumed, 2, 2 * Elites, gold: 40);
                Descend(resumed, 2);
                resumed.Run.End(RunOutcome.Extracted);
                Assert.That(Screen(resumed), Is.EqualTo(Screen(uncut)), $"{free} places free");
                Assert.That(resumed.Bank.ItemDeposits.Stored.Select(item => item.Uid),
                    Is.EqualTo(uncut.Bank.ItemDeposits.Stored.Select(item => item.Uid)), "the pieces in the bag");
            }
            Assert.That(melted, Is.GreaterThanOrEqualTo(3), "full bags melted items");
        }

        // Task 60 (c): what the profile took from this climb, gate by gate - a gate banked before a kill is the killed part's -
        // is what the run_bank lines say, by kind; run_end's gold_banked stays the run's own.
        [Test]
        public void TheRunBankLinesSayWhatTheProfileTook()
        {
            int seed = SeedWithItems();
            foreach (RunOutcome outcome in new[] { RunOutcome.Extracted, RunOutcome.Defeat, RunOutcome.Victory })
                foreach (bool replayed in new[] { false, true })
                {
                    var profile = new PlayerProfile();
                    ClimbStateData checkpoint = ToGateTwo(seed, profile, out Climb climb);
                    if (replayed)
                    {
                        profile = Reload(profile);
                        climb = Resume(seed, profile, checkpoint);
                        // Not the killed part's play: more gold on the floor this time.
                        Floor(climb, 2, Elites, gold: 55);
                        Descend(climb, 2);
                    }
                    int before = profile.Gold;
                    Floor(climb, 3, 4, gold: 31);
                    var log = new RunLog(climb, profile);
                    climb.Run.End(outcome);

                    string what = $"{outcome} {(replayed ? "resumed" : "uncut")}";
                    int gateOne = 25, gateTwo = replayed ? 0 : 40, end = profile.Gold - before;
                    Assert.That(log.Banked("forge_gold"), Is.EqualTo(gateOne + gateTwo + end), what);
                    Assert.That(log.Text("run_end"), Does.Contain($"\"gold_banked\":{climb.Run.GoldBanked},"), what);
                    // Materials and boosters: the climb's own, less floor 2's where its gate had banked them before the kill.
                    for (int i = 0; i < GearCurrency.MaterialCount; i++)
                        Assert.That(log.Banked(GearCurrency.Id((MaterialKind)i)),
                            Is.EqualTo(profile.Gear.Material((MaterialKind)i) - (replayed ? GateTwoMaterial(seed, (MaterialKind)i) : 0)), what);
                    for (int i = 0; i < GearCurrency.BoosterCount; i++)
                        Assert.That(log.Banked(GearCurrency.Id((BoosterKind)i)),
                            Is.EqualTo(profile.Gear.Booster((BoosterKind)i) - (replayed ? GateTwoBooster(seed, (BoosterKind)i) : 0)), what);
                }
        }

        private static int GateTwoMaterial(int seed, MaterialKind kind)
        {
            ToGateTwo(seed, new PlayerProfile(), out Climb climb);
            return climb.Loot.SecuredMaterial(kind) - GateOne(seed).Loot.SecuredMaterial(kind);
        }

        private static int GateTwoBooster(int seed, BoosterKind kind)
        {
            ToGateTwo(seed, new PlayerProfile(), out Climb climb);
            return climb.Loot.SecuredBooster(kind) - GateOne(seed).Loot.SecuredBooster(kind);
        }

        private static Climb GateOne(int seed)
        {
            Climb climb = Start(seed, new PlayerProfile());
            Floor(climb, 1, 2, gold: 25);
            Descend(climb, 1);
            return climb;
        }

        // Task 62: the profile read back is older than the checkpoint - its last save failed, or its file was damaged and the
        // backup is one save behind - at any save of the climb before the checkpoint, the one before the climb included. The
        // checkpoint knows what each gate and each item was: the resume banks what the file lost, once, and the climb ends
        // with the uncut one's holdings.
        [Test]
        public void WhatTheProfilesFileLostIsBankedOnTheResume()
        {
            int seed = SeedWithItems();
            void Play(Climb climb, int from)
            {
                for (int floor = from; floor <= 3; floor++)
                {
                    Floor(climb, floor, Elites, gold: 10 * floor);
                    if (floor < 3)
                        Descend(climb, floor);
                }
            }

            foreach (int free in new[] { ProfileGear.BagCapacity, 1 })
                foreach (int gates in new[] { 1, 2 })
                {
                    PlayerProfile uncutProfile = WithAFullBag(free);
                    Climb uncut = Start(seed, uncutProfile);
                    Play(uncut, 1);
                    uncut.Run.End(RunOutcome.Extracted);

                    PlayerProfile profile = WithAFullBag(free);
                    var saves = new List<PlayerProfile> { Reload(profile) };
                    profile.Changed += () => saves.Add(Reload(profile));
                    Climb climb = Start(seed, profile);
                    for (int floor = 1; floor <= gates; floor++)
                    {
                        Floor(climb, floor, Elites, gold: 10 * floor);
                        Descend(climb, floor);
                    }
                    ClimbStateData checkpoint = Checkpoint(climb);
                    Assert.That(saves.Count, Is.GreaterThan(gates + 1), "a save an item and a gate");

                    for (int i = 0; i < saves.Count; i++)
                    {
                        // Twice: the resume's own saves are on the file when a second kill comes.
                        PlayerProfile older = Reload(saves[i]);
                        Resume(seed, older, checkpoint);
                        older = Reload(older);
                        Climb resumed = Resume(seed, older, checkpoint);
                        Assert.That(Holdings(older), Is.EqualTo(Holdings(saves[saves.Count - 1])), $"save {i} of {saves.Count - 1}: the climb so far");
                        Play(resumed, gates + 1);
                        resumed.Run.End(RunOutcome.Extracted);
                        Assert.That(Holdings(older), Is.EqualTo(Holdings(uncutProfile)), $"save {i}");
                        Assert.That(Screen(resumed), Is.EqualTo(Screen(uncut)), $"save {i}");
                    }
                }
        }

        // A run's recorder over the climb's own run, satchel and bank, for its last lines.
        private sealed class RunLog
        {
            private readonly TelemetryLogTests.MemoryStore _store = new TelemetryLogTests.MemoryStore();
            private readonly TelemetrySession _session;

            public RunLog(Climb climb, PlayerProfile profile)
            {
                var clock = new TelemetryLogTests.FakeClock();
                _session = new TelemetrySession(new TelemetryLog(_store, clock), clock, "s1");
                _session.Start(new TelemetryFields().Add("app_version", "test"));
                var upgrades = new UpgradeService(climb.Run, new WeaponRuntime(10f, 1f, 1f), new UpgradeOption[0], 2);
                var forge = new ForgeService(climb.Run, new HealthState(100f));
                var checkpoint = new CheckpointService(climb.Run);
                var telemetry = new RunTelemetry(new RunTelemetryContext
                {
                    Session = _session, Run = climb.Run, Pause = new RunPause(climb.Run),
                    Choices = new RunChoices(upgrades, forge, checkpoint), Upgrades = upgrades, Forge = forge, Checkpoint = checkpoint,
                    KillerId = () => null, HeroHealth = () => 100f, HeroMaximumHealth = () => 100f, HeroId = "hero_vanguard",
                    WeaponId = "weapon_sword", AbilityId = "ability_forge_burst", Loot = climb.Loot, Bank = climb.Bank,
                    Anvil = new Anvil(profile, () => 5)
                });
                telemetry.Begin();
            }

            public string Text(string name)
            {
                _session.Flush();
                return string.Join("\n", _store.Lines().Where(line => line.Contains($"\"event\":\"{name}\"")));
            }

            // The amount of the currency's run_bank line, 0 without one.
            public int Banked(string currency)
            {
                Match line = Regex.Match(Text("currency_earned"), $"\"currency\":\"{currency}\",\"source\":\"run_bank\",\"amount\":(\\d+)");
                return line.Success ? int.Parse(line.Groups[1].Value) : 0;
            }
        }
    }
}
