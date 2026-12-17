using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 39, Progression/: the rules a mutant survived, each stated as a test (Tools/Mutants' run of 2026-12-15).
    public sealed class MutantsProgressionTests
    {
        // AnvilTable.cs:24-27, a parity check (docs/73 task 45): the Anvil's tables are Tools/Economy/gear_economy.py's, read
        // from the model's own source, level by level - chance, pity, ceiling, gold and material - with the melt-down by
        // rarity, the Forge Seal's and the Master's Hammer's numbers. A change on one side alone fails here.
        [Test]
        public void TheAnvilsTablesAreTheEconomyModels()
        {
            string model = File.ReadAllText(Path.Combine(Repository(), "Tools", "Economy", "gear_economy.py"));
            int[] chance = Ints(model, "BASE_CHANCE"), pity = Ints(model, "PITY_STEP"), ceiling = Ints(model, "PITY_CEILING");
            int[] gold = Ints(model, "GOLD");
            List<(MaterialKind kind, int amount)?> material = Materials(model);
            Assert.That(new[] { chance.Length, pity.Length, ceiling.Length, gold.Length, material.Count },
                Is.All.EqualTo(AnvilTable.MaxLevel), "a strike to each of +1..+9 in every table");
            for (int level = 1; level <= AnvilTable.MaxLevel; level++)
            {
                int i = level - 1;
                Assert.That((AnvilTable.BaseChancePercent(level), AnvilTable.PityStepPercent(level), AnvilTable.CeilingFailures(level), AnvilTable.GoldCost(level)),
                    Is.EqualTo((chance[i], pity[i], ceiling[i], gold[i])), $"+{level}");
                bool has = AnvilTable.TryMaterialCost(level, out MaterialKind kind, out int amount);
                Assert.That(has ? ((MaterialKind, int)?)(kind, amount) : null, Is.EqualTo(material[i]), $"+{level}'s material");
            }
            int[] meltGold = Ints(model, "SALVAGE_GOLD"), meltEmber = Ints(model, "SALVAGE_EMBER");
            var rarities = new[] { UpgradeRarity.Common, UpgradeRarity.Rare, UpgradeRarity.Epic, UpgradeRarity.Gold };
            Assert.That(rarities.Select(AnvilTable.MeltGold), Is.EqualTo(meltGold), "melt-down gold by rarity");
            Assert.That(rarities.Select(AnvilTable.MeltEmber), Is.EqualTo(meltEmber), "melt-down Ember Shards by rarity");
            Assert.That((AnvilTable.SealBonusPercent, AnvilTable.SealsPerStrike, AnvilTable.HammerMaxLevel),
                Is.EqualTo((Int(model, "SEAL_BONUS"), Int(model, "SEALS_PER_STRIKE"), Int(model, "HAMMER_MAX_LEVEL"))));
        }

        private static string Repository()
        {
            string directory = TestContext.CurrentContext.TestDirectory;
            while (directory != null && !Directory.Exists(Path.Combine(directory, "Assets", "_Project")))
                directory = Path.GetDirectoryName(directory);
            Assert.That(directory, Is.Not.Null, "the repository holding Assets/_Project");
            return directory;
        }

        // A top-level `NAME = ...` line of the model, its comment dropped.
        private static string Constant(string model, string name)
        {
            Match m = Regex.Match(model, "^" + name + @"\s*=\s*([^#\r\n]+)", RegexOptions.Multiline);
            Assert.That(m.Success, Is.True, $"gear_economy.py defines {name}");
            return m.Groups[1].Value.Trim();
        }

        private static int Int(string model, string name) => int.Parse(Constant(model, name), CultureInfo.InvariantCulture);

        private static int[] Ints(string model, string name)
        {
            string list = Constant(model, name);
            Assert.That(list, Does.StartWith("[").And.EndWith("]"), name + " is a list");
            return list.Trim('[', ']').Split(',').Select(x => int.Parse(x.Trim(), CultureInfo.InvariantCulture)).ToArray();
        }

        // MATERIAL: None, or ("E" | "Q" | "S", count) - Ember Shard, Quicksilver Bead, Gloam Spore (the model's own key).
        private static List<(MaterialKind kind, int amount)?> Materials(string model)
        {
            var kinds = new Dictionary<string, MaterialKind>
            {
                ["E"] = MaterialKind.EmberShard, ["Q"] = MaterialKind.QuicksilverBead, ["S"] = MaterialKind.GloamSpore
            };
            return Regex.Matches(Constant(model, "MATERIAL"), @"None|\(""(\w)"",\s*(\d+)\)")
                .Select(m => m.Value == "None"
                    ? ((MaterialKind, int)?)null
                    : (kinds[m.Groups[1].Value], int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))
                .ToList();
        }

        // UpgradeService.cs:514 (docs/73 task 45): outside category mode an offer is drawn from the front UpgradePool.WidthAt
        // cards of the pool, not one more - below level 12 the sixth authored card is never offered, at 12 it is. Category
        // mode (the foundry as it ships) offers the whole pool, where the mutant `i <= width` is the same rule.
        [Test]
        public void AnOfferIsNoWiderThanThePoolsWidth()
        {
            UpgradeOption[] pool = Enumerable.Range(1, 7)
                .Select(n => new UpgradeOption("card_" + n, "Card " + n, "+{0:0}", UpgradeStat.Damage, new StatModifier(ModifierOperation.Flat, 1f), 50))
                .ToArray();
            var run = new RunState(10);
            var service = new UpgradeService(run, new WeaponRuntime(10f, 0.8f, 3f), pool, pool.Length);
            run.AddExperience(10);
            Assert.That(run.Level, Is.EqualTo(1));
            Assert.That(service.CurrentOffer.Choices.Select(c => c.Id),
                Is.EquivalentTo(pool.Take(UpgradePool.BaseWidth).Select(c => c.Id)), "level 1: the first five, no sixth");
            run.AddExperience(10 * (UpgradePool.FirstExtraAtLevel - 2));
            Assert.That(run.Level, Is.EqualTo(UpgradePool.FirstExtraAtLevel - 1));
            Assert.That(service.TrySelect(service.CurrentOffer, 0), Is.True);
            Assert.That(service.CurrentOffer.Choices, Has.Count.EqualTo(UpgradePool.BaseWidth), "level 11: still five");
            run.AddExperience(10);
            Assert.That(run.Level, Is.EqualTo(UpgradePool.FirstExtraAtLevel));
            Assert.That(service.TrySelect(service.CurrentOffer, 0), Is.True);
            Assert.That(service.CurrentOffer.Choices.Select(c => c.Id),
                Is.EquivalentTo(pool.Take(UpgradePool.BaseWidth + 1).Select(c => c.Id)), "level 12: the sixth, not the seventh");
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
