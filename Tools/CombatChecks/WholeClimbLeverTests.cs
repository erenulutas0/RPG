using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/77 section 4 (docs/73 task 58): the levers the whole climb's other findings are read with - floor 1's spill, the
    // Bastion's body and a weapon passed over. Research only, but for floor 1's softer spill, the game's own since docs/82
    // section 9.7.
    public sealed class WholeClimbLeverTests
    {
        [Test]
        public void FloorOnesSpillTakesHalfOfTheOthers()
        {
            Assert.That(PitEruptionRule.AsBuilt, Is.EqualTo(new PitEruptionTuning(1.5f, .1f)));
            Assert.That(PitEruptionRule.FloorOne, Is.EqualTo(new PitEruptionTuning(1.5f, .05f)), "the same glow, half the harm");
            Assert.That(PitEruptionRule.On(1, PitEruptionRule.FloorOne), Is.EqualTo(PitEruptionRule.FloorOne));
            foreach (int floor in new[] { 2, 3 })
                Assert.That(PitEruptionRule.On(floor, PitEruptionRule.FloorOne), Is.EqualTo(PitEruptionRule.AsBuilt), $"floor {floor}");
            Assert.That(new PitEruptionClock().Tuning, Is.EqualTo(PitEruptionRule.AsBuilt));
        }

        [Test]
        public void TheWordsSetWhatTheySay()
        {
            DescentSimulation.FoundryLevers today = Levers("none");
            Assert.That(today.PitFloorOne, Is.EqualTo(PitEruptionRule.FloorOne));
            Assert.That(Levers("gates-before").PitFloorOne, Is.EqualTo(PitEruptionRule.AsBuilt));
            Assert.That(today.DeclinesWeapon, Is.Null);
            Assert.That(Levers("pit1=warning:2.5").PitFloorOne, Is.EqualTo(new PitEruptionTuning(2.5f, .1f)));
            Assert.That(Levers("clock-ahead+pit1=harm:0.05").PitFloorOne, Is.EqualTo(new PitEruptionTuning(1.5f, .05f)));
            Assert.That(Levers("decline=gravity_anvil").DeclinesWeapon, Is.EqualTo(GravityAnvilRule.WeaponId));
            foreach (string wrong in new[] { "pit1=reach:2", "decline=sword", "pit1=warning:7" })
                Assert.That(() => Levers(wrong), Throws.InstanceOf<System.ArgumentException>(), wrong);

            foreach (DescentSimulation.FoundryHero hero in WholeClimbResearch.Heroes())
            {
                (float health, float plate) before = (hero.MaximumHealth, hero.Kit?.Armor ?? 0f);
                WholeClimbResearch.HeroLever(hero, "orr=health:110,plate:0");
                WholeClimbResearch.HeroLever(hero, "orr=health:110,plate:0");
                Assert.That((hero.MaximumHealth, hero.Kit?.Armor ?? 0f), Is.EqualTo(hero.Id == BastionRule.HeroId ? (110f, 0f) : before), hero.Name);
            }
        }

        // Floor 1's spill takes what it is set to and floor 2's stays as built: with no harm on floor 1 the pit takes nothing
        // there, and it still burns below.
        [Test]
        public void TheSpillIsSoftenedOnFloorOneAlone()
        {
            DescentSimulation.FoundryLevers levers = Levers("pit1=harm:0", "clumsy");
            float one = 0f, two = 0f, oneAsBuilt = 0f;
            int hits = 0;
            foreach (int seed in new[] { 1, 2, 3, 4 })
            {
                DescentSimulation.FoundryResult floor = DescentSimulation.RunFoundry(DescentSimulation.Bastion(), seed, levers);
                one += floor.TakenFromPit;
                hits += floor.EruptionsOnHero;
                two += floor.NextFloor?.TakenFromPit ?? 0f;
                oneAsBuilt += DescentSimulation.RunFoundry(DescentSimulation.Bastion(), seed, Levers("none", "clumsy")).TakenFromPit;
            }
            Assert.That(hits, Is.GreaterThan(0), "the clumsy hero stood in the band");
            Assert.That(one, Is.Zero, "floor 1");
            Assert.That(two, Is.GreaterThan(0f), "floor 2, as built");
            Assert.That(oneAsBuilt, Is.GreaterThan(0f), "floor 1 as built");
        }

        // The weapon passed over is never held; the record says where each weapon was first offered and taken, and a run whose
        // pilot takes the Anvil as built is the same run up to that card.
        [Test]
        public void TheWeaponPassedOverIsNeverTaken()
        {
            int offered = 0, taken = 0;
            foreach (string cohort in new[] { "careful", "first-card" })
            foreach (int seed in new[] { 1, 2, 3 })
            {
                WholeClimbResearch.Climb today = Climb(cohort, seed, "none"), without = Climb(cohort, seed, "decline=gravity_anvil");
                Assert.That(without.Taken, Does.Not.Contain(GravityAnvilRule.WeaponId), $"{cohort} seed {seed}");
                Assert.That(without.Weapons, Does.Not.Contain("gravity_anvil"), $"{cohort} seed {seed}");
                Assert.That(today.Taken.Contains(GravityAnvilRule.WeaponId), Is.EqualTo(today.Weapons.Contains("gravity_anvil")), $"{cohort} seed {seed}: the record and the hands");
                offered += without.Offered.Contains(GravityAnvilRule.WeaponId) ? 1 : 0;
                taken += today.Taken.Contains(GravityAnvilRule.WeaponId) ? 1 : 0;
            }
            Assert.That(offered, Is.GreaterThan(0), "it was offered and passed over");
            Assert.That(taken, Is.GreaterThan(0), "as built it is taken");
        }

        private static WholeClimbResearch.Climb Climb(string cohort, int seed, string lever)
        {
            DescentSimulation.FoundryLevers levers = Levers(lever, cohort);
            levers.LogsPicks = true;
            return WholeClimbResearch.Read(DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers), "hero_vanguard", cohort, seed);
        }

        private static DescentSimulation.FoundryLevers Levers(string lever, string cohort = "careful") =>
            WholeClimbResearch.Levers(AutopilotCohort.Cohorts.First(c => c.Name == cohort), PilotRealism.Named("typical"), lever);
    }
}
