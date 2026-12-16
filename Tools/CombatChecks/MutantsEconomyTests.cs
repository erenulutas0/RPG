using System.Linq;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 39, Economy/: the rules a mutant survived, each stated as a test (Tools/Mutants' run of 2026-12-15).
    public sealed class MutantsEconomyTests
    {
        private static readonly ItemTemplate[] Items =
        {
            new ItemTemplate("item_foundry_mail", "Foundry Mail", GearSlot.Armour, 1),
            new ItemTemplate("item_ember_locket", "Ember Locket", GearSlot.Amulet, 1),
            new ItemTemplate("item_cinder_ring", "Cinder Ring", GearSlot.Ring, 1)
        };

        // RunLoot.cs:131: a death takes the at-risk share of every material, the first kind (the Ember) as much as the rest.
        [Test]
        public void ADeathTakesItsShareOfTheFirstMaterialToo()
        {
            var run = new RunState(10, 0.5f, 0, 1);
            var loot = new RunLoot(run, Items, false);
            for (int i = 0; i < 3; i++)
                loot.EliteFelled(1);
            int ember = loot.UnsecuredMaterial(MaterialKind.EmberShard);
            Assert.That(ember, Is.GreaterThanOrEqualTo(2), "floor 1's elites drop Ember");
            LootSettlement settlement = loot.Settle(RunOutcome.Defeat);
            Assert.That(settlement.MaterialsLost[(int)MaterialKind.EmberShard], Is.EqualTo(ember / 2));
            Assert.That(settlement.MaterialsKept[(int)MaterialKind.EmberShard], Is.EqualTo(ember - ember / 2));
        }

        // RunLoot.cs:25 and :138: a death that loses only a booster - floors 4 and 5 drop no material - has lost something,
        // and the first booster coin can be lost like any other.
        [Test]
        public void ABoosterLostAloneIsALoss()
        {
            for (int seed = 1; seed < 400; seed++)
            {
                var run = new RunState(10, 0.5f, 0, seed);
                var loot = new RunLoot(run, Items, false);
                loot.EliteFelled(4);
                int boosters = Enumerable.Range(0, GearCurrency.BoosterCount).Sum(k => loot.UnsecuredBooster((BoosterKind)k));
                if (boosters != 1)
                    continue;
                LootSettlement settlement = loot.Settle(RunOutcome.Defeat);
                if (settlement.BoostersLost.Sum() != 1)
                    continue;
                Assert.That(settlement.MaterialsLost.Sum(), Is.Zero, "floor 4 drops no material");
                Assert.That(settlement.LostAnything, Is.True, $"seed {seed}: the one booster, lost");
                return;
            }
            Assert.Fail("no seed in 1-399 gives floor 4's elite exactly one booster that a death takes");
        }

        // RunBank.cs:90: a secured booster of the first kind (the Forge Seal) reaches the profile like any other.
        [Test]
        public void ASecuredForgeSealReachesTheProfile()
        {
            for (int seed = 1; seed < 400; seed++)
            {
                var run = new RunState(10, 0.5f, 0, seed);
                var profile = new PlayerProfile();
                var loot = new RunLoot(run, Items, false);
                var bank = new RunBank(run, profile, loot);
                for (int i = 0; i < 3; i++)
                    loot.EliteFelled(2);
                int seals = loot.UnsecuredBooster(BoosterKind.ForgeSeal);
                if (seals == 0)
                    continue;
                loot.Secure();
                Assert.That(profile.Gear.Booster(BoosterKind.ForgeSeal), Is.EqualTo(seals), $"seed {seed}");
                Assert.That(bank, Is.Not.Null);
                return;
            }
            Assert.Fail("no seed in 1-399 drops a Forge Seal from three floor-2 elites");
        }
    }
}
