using System;
using System.Linq;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using Cryptforge.Save;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/71 13.7, M3's follow-ups: with the new floors placed (development/floors-4-5.txt) the climb's finale is floor 6,
    // and floor 4 is the Choir of Gears - so "the climb completed" is the finale cleared on the chain played
    // (DescentStart.CompletesClimb, one body), the shipped depth record never holds the new floors (DescentStart.
    // ShippedRecordOf: its floor 4 stays the finale, as ProfileTiers.Reconcile reads it), and the placed chain keeps its own
    // record per tier. A profile that clears the Choir is not one that walked out of the Descent, on the run or after a
    // reload; one that completed the shipped climb has not cleared the Choir; without the switch every record is what it
    // was. And the loot at floors 4, 5 and 6: nothing indexes past the three floors' tables - the new floors and the placed
    // finale drop what the shipped finale drops. CombatChecks and EditMode alike.
    public sealed class NewFloorsPlacedProfileTests
    {
        private static readonly ItemTemplate[] Items =
        {
            new ItemTemplate("item_foundry_mail", "Foundry Mail", GearSlot.Armour, 1),
            new ItemTemplate("item_ember_locket", "Ember Locket", GearSlot.Amulet, 1),
            new ItemTemplate("item_cinder_ring", "Cinder Ring", GearSlot.Ring, 1),
            new ItemTemplate("item_bark_mail", "Bark Mail", GearSlot.Armour, 3),
            new ItemTemplate("item_spore_locket", "Spore Locket", GearSlot.Amulet, 3),
            new ItemTemplate("item_gloam_signet", "Gloam Signet", GearSlot.Ring, 3)
        };

        // ---- The one body ------------------------------------------------------------------------------------------------

        [Test]
        public void TheClimbIsCompletedByTheFinaleOfTheChainPlayed()
        {
            for (int floor = -1; floor <= 8; floor++)
            {
                Assert.That(DescentStart.CompletesClimb(floor, false), Is.EqualTo(floor >= DescentStart.FinaleFloor), $"floor {floor} as shipped");
                Assert.That(DescentStart.CompletesClimb(floor, true), Is.EqualTo(floor >= 6), $"floor {floor} placed");
                Assert.That(DescentStart.ShippedRecordOf(floor, false), Is.EqualTo(floor), $"floor {floor}: as shipped, itself");
            }
            Assert.That(Enumerable.Range(1, 7).Select(f => DescentStart.ShippedRecordOf(f, true)),
                Is.EqualTo(new[] { 1, 2, 3, 0, 0, 4, 4 }),
                "Placed: floors 1-3 themselves, the Choir and the Observatory nothing, the finale the shipped finale.");
        }

        // ---- The shipped chain: as before ---------------------------------------------------------------------------------

        [Test]
        public void WithoutTheSwitchEveryRecordIsWhatItWas()
        {
            var before = new PlayerProfile();
            var after = new PlayerProfile();
            int changesBefore = 0, changesAfter = 0;
            before.Changed += () => changesBefore++;
            after.Changed += () => changesAfter++;
            foreach (int floor in new[] { 1, 3, 2, 4, 4 })
            {
                before.RecordFloorCleared(floor, DifficultyTier.Forged);
                after.RecordFloorCleared(floor, DifficultyTier.Forged, false);
                Assert.That(Describe(after), Is.EqualTo(Describe(before)), $"floor {floor}");
            }
            Assert.That(after.RecordDescentCompleted(DifficultyTier.Forged, false), Is.EqualTo(true));
            Assert.That(before.RecordDescentCompleted(DifficultyTier.Forged), Is.EqualTo(true));
            Assert.That(after.RecordDescentCompleted(DifficultyTier.Forged, false), Is.False, "Already completed.");
            Assert.That(Describe(after), Is.EqualTo(Describe(before)));
            Assert.That(changesAfter, Is.EqualTo(changesBefore));
            Assert.That((after.DeepestFloorCleared, after.Tiers.HasCompleted(DifficultyTier.Forged),
                after.Tiers.DeepestFloorCleared(DifficultyTier.Forged, true)), Is.EqualTo((4, true, 3)),
                "The shipped walk-out: Forged completed at floor 4 - and on the placed chain the Gardens cleared, not the Choir.");

            // The shipped reading of a depth record through the finale (every run before the tiers was a Forged run).
            Assert.That(new PlayerProfile(0, null, null, 4).Tiers.HasCompleted(DifficultyTier.Forged), Is.True);
            Assert.That(new PlayerProfile(0, null, null, 3).Tiers.HasCompleted(DifficultyTier.Forged), Is.False);
        }

        // ---- The placed chain -------------------------------------------------------------------------------------------

        [Test]
        public void ClearingTheChoirIsNotCompletingTheClimb()
        {
            var profile = new PlayerProfile();
            int changes = 0;
            profile.Changed += () => changes++;
            for (int floor = 1; floor <= 5; floor++)
                profile.RecordFloorCleared(floor, DifficultyTier.Forged, true);
            Assert.That(changes, Is.EqualTo(5), "The Choir's and the Observatory's clears are changes (the placed record).");
            Assert.That((profile.DeepestFloorCleared, profile.Tiers.DeepestFloorCleared(DifficultyTier.Forged)), Is.EqualTo((3, 3)),
                "The shipped record never holds the new floors.");
            Assert.That(profile.Tiers.DeepestFloorCleared(DifficultyTier.Forged, true), Is.EqualTo(5));
            Assert.That((profile.Tiers.HasCompleted(DifficultyTier.Forged), profile.Tiers.IsOpen(DifficultyTier.Tempered)),
                Is.EqualTo((false, false)), "The Choir and the Observatory cleared: the climb is not completed.");
            Assert.That((profile.Tiers.IsMapOpen(4, DifficultyTier.Forged, true), profile.Tiers.IsMapOpen(5, DifficultyTier.Forged, true)),
                Is.EqualTo((true, true)));
            Assert.That((profile.Tiers.IsMapOpen(3, DifficultyTier.Forged), profile.Tiers.IsMapOpen(4, DifficultyTier.Forged)),
                Is.EqualTo((true, false)), "The shipped map choice: the Gardens open, no floor 4 start.");

            PlayerProfile reloaded = Reload(profile);
            Assert.That(Describe(reloaded), Is.EqualTo(Describe(profile)), "Reconcile on the next load reads no finale.");
            Assert.That(reloaded.Tiers.HasCompleted(DifficultyTier.Forged), Is.False);

            // The placed finale walked out of: the climb completed, the shipped record at its finale.
            reloaded.RecordFloorCleared(6, DifficultyTier.Forged, true);
            Assert.That(reloaded.Tiers.HasCompleted(DifficultyTier.Forged), Is.False, "Cleared, not yet walked out of.");
            Assert.That(reloaded.RecordDescentCompleted(DifficultyTier.Forged, true), Is.True);
            Assert.That((reloaded.DeepestFloorCleared, reloaded.Tiers.DeepestFloorCleared(DifficultyTier.Forged),
                reloaded.Tiers.DeepestFloorCleared(DifficultyTier.Forged, true)), Is.EqualTo((4, 4, 6)));
            Assert.That((reloaded.Tiers.HasCompleted(DifficultyTier.Forged), reloaded.Tiers.IsOpen(DifficultyTier.Tempered)),
                Is.EqualTo((true, true)));
            Assert.That(Describe(Reload(reloaded)), Is.EqualTo(Describe(reloaded)));

            // A walk-out of the placed finale on a tier already completed on the shipped chain raises its placed record.
            var veteran = new PlayerProfile(0, null, null, 4);
            Assert.That(veteran.RecordDescentCompleted(DifficultyTier.Forged), Is.False, "Completed by the depth record.");
            Assert.That(veteran.RecordDescentCompleted(DifficultyTier.Forged, true), Is.True);
            Assert.That(veteran.Tiers.DeepestFloorCleared(DifficultyTier.Forged, true), Is.EqualTo(6));
        }

        // ---- Saved profiles, one from each chain ------------------------------------------------------------------------

        [Test]
        public void ASavedProfileFromEachChainReadsAsItWasPlayed()
        {
            // A file written before the placed record existed (its field absent: 0), the shipped climb completed.
            PlayerProfile shipped = Load(4, new TierProgressSaveData { tier = "forged", deepestFloorCleared = 4, completed = true });
            Assert.That((shipped.Tiers.HasCompleted(DifficultyTier.Forged), shipped.Tiers.IsOpen(DifficultyTier.Tempered)),
                Is.EqualTo((true, true)));
            Assert.That(shipped.Tiers.DeepestFloorCleared(DifficultyTier.Forged, true), Is.EqualTo(3),
                "The shipped finale is no clear of the Choir...");
            Assert.That((shipped.Tiers.IsMapOpen(4, DifficultyTier.Forged, true), shipped.Tiers.IsMapOpen(5, DifficultyTier.Forged, true)),
                Is.EqualTo((true, false)), "...so the placed map choice opens the Choir and keeps the Observatory locked.");
            // The shipped reading of a record through the finale whose tier was not marked: completed, as before.
            Assert.That(Load(4, new TierProgressSaveData { tier = "forged", deepestFloorCleared = 4 }).Tiers.HasCompleted(DifficultyTier.Forged),
                Is.True);

            // A profile saved on the placed chain with the Choir cleared.
            var placedRun = new PlayerProfile();
            for (int floor = 1; floor <= 4; floor++)
                placedRun.RecordFloorCleared(floor, DifficultyTier.Forged, true);
            ProfileSaveData data = Save(placedRun);
            Assert.That((data.deepestFloorCleared, data.tierProgress[0].deepestFloorCleared, data.tierProgress[0].placedDeepestFloorCleared,
                data.tierProgress[0].completed), Is.EqualTo((3, 3, 4, false)), "As written.");
            PlayerProfile placed = Restore(data);
            Assert.That((placed.Tiers.HasCompleted(DifficultyTier.Forged), placed.Tiers.IsOpen(DifficultyTier.Tempered)),
                Is.EqualTo((false, false)), "Not read as having completed Forged.");
            Assert.That((placed.Tiers.IsMapOpen(5, DifficultyTier.Forged, true), placed.Tiers.IsMapOpen(4, DifficultyTier.Forged)),
                Is.EqualTo((true, false)));

            // A profile saved on the placed chain after its finale.
            PlayerProfile finale = Load(4, new TierProgressSaveData
            {
                tier = "forged", deepestFloorCleared = 4, completed = true, placedDeepestFloorCleared = 6
            });
            Assert.That((finale.Tiers.HasCompleted(DifficultyTier.Forged), finale.Tiers.DeepestFloorCleared(DifficultyTier.Forged, true)),
                Is.EqualTo((true, 6)));
            // A hand-edited placed record through its finale completes the tier by the same body.
            Assert.That(Load(3, new TierProgressSaveData { tier = "forged", deepestFloorCleared = 3, placedDeepestFloorCleared = 6 })
                .Tiers.HasCompleted(DifficultyTier.Forged), Is.True);

            // Damage repaired: a negative placed record zeroed; a tier that is not open keeps no placed record.
            PlayerProfile damaged = Load(3,
                new TierProgressSaveData { tier = "forged", deepestFloorCleared = 3, placedDeepestFloorCleared = -2 },
                new TierProgressSaveData { tier = "tempered", deepestFloorCleared = 2, placedDeepestFloorCleared = 5 });
            Assert.That((damaged.Tiers.DeepestFloorCleared(DifficultyTier.Forged, true), damaged.Tiers.DeepestFloorCleared(DifficultyTier.Tempered, true)),
                Is.EqualTo((3, 0)));
        }

        // ---- Loot at floors 4, 5 and 6 ----------------------------------------------------------------------------------

        // LootRule's floor tables are the three floors' (GearCurrency's materials, the items' floors 1-3): the Choir, the
        // Observatory and the placed finale draw exactly the words the shipped finale (floor 4) draws - no material, the
        // third floor's items - on every tier.
        [Test]
        public void TheNewFloorsAndThePlacedFinaleDropWhatTheShippedFinaleDrops()
        {
            for (int floor = 4; floor <= 7; floor++)
                Assert.That(GearCurrency.TryMaterialOfFloor(floor, out _), Is.False, $"floor {floor}");
            LootSource[] sources = { LootSource.FloorClear, LootSource.Elite, LootSource.Boss, LootSource.WalkOut };
            foreach (DifficultyTier tier in new[] { DifficultyTier.Forged, DifficultyTier.Abyssal })
                foreach (LootSource source in sources)
                    for (int index = 0; index < 300; index++)
                    {
                        string shippedFinale = Describe(LootRule.Roll(source, 4, 11, index, Items, false, tier));
                        for (int floor = 5; floor <= 7; floor++)
                        {
                            LootDrop drop = LootRule.Roll(source, floor, 11, index, Items, false, tier);
                            Assert.That(Describe(drop), Is.EqualTo(shippedFinale), $"{tier} {source} floor {floor} #{index}");
                            Assert.That(drop.Floor, Is.EqualTo(floor));
                            Assert.That(drop.HasMaterial, Is.False);
                            if (drop.Item != null)
                                Assert.That(Items.First(i => i.Id == drop.Item.ItemId).Floor, Is.EqualTo(3));
                        }
                    }

            // A placed run's loot end to end: six floors, the new floors' gates and elites, the walk-out at floor 6.
            var run = new RunState(10, .5f, 2, 77);
            var loot = new RunLoot(run, Items, true);
            for (int floor = 1; floor <= 6; floor++)
            {
                loot.EliteFelled(floor);
                loot.BossFelled(floor);
                loot.FloorCleared(floor);
                if (floor < 6)
                    loot.Secure();
            }
            loot.WalkedOut(6);
            LootSettlement settlement = loot.Settle(RunOutcome.Victory);
            Assert.That(settlement.MaterialsKept.Sum() + Enumerable.Range(0, GearCurrency.MaterialCount)
                    .Sum(i => loot.SecuredMaterial((MaterialKind)i)),
                Is.EqualTo(3 * (LootRule.MaterialPerClear + LootRule.MaterialPerElite)), "Floors 1-3's materials alone.");
            Assert.That(loot.Items.All(i => i.Floor >= 1 && i.Floor <= 6), Is.True);
        }

        // ---- Helpers ------------------------------------------------------------------------------------------------------

        // ProfileStore's write and read (ProfileStore.Save / Restore) without the file.
        private static ProfileSaveData Save(PlayerProfile profile)
        {
            var data = new ProfileSaveData { saveVersion = ProfileSaveData.CurrentVersion, deepestFloorCleared = profile.DeepestFloorCleared };
            ProfileTiersSave.Write(profile.Tiers.Snapshot(), data);
            return data;
        }

        private static PlayerProfile Restore(ProfileSaveData data) =>
            new PlayerProfile(data.gold, data.ownedRelicIds, data.equippedRelicId, data.deepestFloorCleared,
                tiers: ProfileTiers.Restore(ProfileTiersSave.ToSnapshot(data), data.deepestFloorCleared));

        private static PlayerProfile Reload(PlayerProfile profile) => Restore(Save(profile));

        private static PlayerProfile Load(int deepest, params TierProgressSaveData[] records) =>
            Restore(new ProfileSaveData { saveVersion = ProfileSaveData.CurrentVersion, deepestFloorCleared = deepest, tierProgress = records });

        private static string Describe(PlayerProfile profile) =>
            $"deepest {profile.DeepestFloorCleared}; " + string.Join("; ", Enumerable.Range(0, DifficultyTiers.Count).Select(i =>
            {
                var tier = (DifficultyTier)i;
                return $"{tier} {profile.Tiers.DeepestFloorCleared(tier)}/{profile.Tiers.DeepestFloorCleared(tier, true)} " +
                       $"{profile.Tiers.HasCompleted(tier)} {profile.Tiers.IsOpen(tier)}";
            }));

        private static string Describe(LootDrop drop) =>
            $"{drop.Source} {drop.HasMaterial} {drop.MaterialAmount} " +
            string.Join(",", Enumerable.Range(0, GearCurrency.BoosterCount).Select(k => drop.Booster((BoosterKind)k))) +
            (drop.Item == null ? " none"
                : $" {drop.Item.ItemId} {drop.Item.Rarity} " + string.Join(",", drop.Item.Lines.Select(l => $"{l.Stat}:{l.Tier}")));
    }
}
