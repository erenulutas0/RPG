using System.Linq;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 39, Progression/: the rules a mutant survived, each stated as a test (Tools/Mutants' run of 2026-12-15).
    public sealed class MutantsProgressionTests
    {
        // AnvilTable.cs:24-27: the Anvil's table is docs/54's, level by level (Tools/Economy/gear_economy.py's constants).
        [Test]
        public void TheAnvilsTableIsDocs54s()
        {
            int[] chance = { 100, 100, 100, 90, 75, 60, 45, 30, 20 };
            int[] pity = { 0, 0, 0, 5, 5, 5, 4, 3, 2 };
            int[] ceiling = { 0, 0, 0, 2, 3, 4, 6, 8, 10 };
            int[] gold = { 50, 80, 120, 180, 250, 400, 700, 1300, 2400 };
            (MaterialKind kind, int amount)?[] material =
            {
                null, null, null, (MaterialKind.EmberShard, 2), (MaterialKind.EmberShard, 3), (MaterialKind.EmberShard, 4),
                (MaterialKind.QuicksilverBead, 3), (MaterialKind.GloamSpore, 4), (MaterialKind.GloamSpore, 6)
            };
            for (int level = 1; level <= 9; level++)
            {
                int i = level - 1;
                Assert.That((AnvilTable.BaseChancePercent(level), AnvilTable.PityStepPercent(level), AnvilTable.CeilingFailures(level), AnvilTable.GoldCost(level)),
                    Is.EqualTo((chance[i], pity[i], ceiling[i], gold[i])), $"+{level}");
                bool has = AnvilTable.TryMaterialCost(level, out MaterialKind kind, out int amount);
                Assert.That(has ? ((MaterialKind, int)?)(kind, amount) : null, Is.EqualTo(material[i]), $"+{level}'s material");
            }
        }

        // CheckpointService.cs:41: a choice outside the offer is refused and the offer stands.
        [Test]
        public void AChoiceOutsideTheOfferIsRefused()
        {
            var run = new RunState(10);
            var checkpoint = new CheckpointService(run);
            Assert.That(checkpoint.Open(new[] { new CheckpointOption(CheckpointKind.Extract, "a", "a"), new CheckpointOption(CheckpointKind.Descend, "b", "b") }), Is.True);
            CheckpointOffer offer = checkpoint.CurrentOffer;
            Assert.That(checkpoint.TrySelect(offer, 2), Is.False, "past the last choice");
            Assert.That(checkpoint.TrySelect(offer, -1), Is.False, "before the first");
            Assert.That(checkpoint.TrySelect(null, 0), Is.False, "no offer");
            Assert.That(checkpoint.CurrentOffer, Is.SameAs(offer), "the offer stands");
        }

        // LootRule.cs:65: floors past the third drop the third's items (the finale and floors 4-5 have none of their own).
        [Test]
        public void DeeperFloorsDropTheThirdFloorsItems()
        {
            var items = new[]
            {
                new ItemTemplate("item_one", "One", GearSlot.Ring, 1), new ItemTemplate("item_three", "Three", GearSlot.Ring, 3)
            };
            int found = 0;
            for (int seed = 1; seed < 400 && found < 5; seed++)
            {
                LootDrop drop = LootRule.Roll(LootSource.Boss, 5, seed, 0, items);
                if (drop.Item == null)
                    continue;
                found++;
                Assert.That(drop.Item.ItemId, Is.EqualTo("item_three"), $"seed {seed}: floor 5's boss drops floor 3's item");
            }
            Assert.That(found, Is.GreaterThan(0), "some floor-5 boss dropped an item");
        }
    }
}
