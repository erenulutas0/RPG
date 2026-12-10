using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/71 M3, the new floors placed in the scene behind development/floors-4-5.txt: the climb's starts and its finale
    // with the switch (the Choir of Gears floor 4, the Ashen Observatory floor 5, the Final Swarm floor 6) against the
    // simulation's placement (DescentSimulation.NewFloorsPlaced.cs), their arrival levels (docs/71 section 10.4), and the
    // map choice's rule for them (a start once the floor above is cleared); without the switch every answer is the shipped
    // one. CombatChecks and EditMode alike.
    public sealed class NewFloorsPlacedStartTests
    {
        [Test]
        public void TheNewFloorsAreStartsOnlyWithTheSwitchAndTheFinaleMovesToFloorSix()
        {
            for (int floor = 0; floor <= 7; floor++)
            {
                Assert.That(DescentStart.IsStart(floor, false), Is.EqualTo(DescentStart.IsStart(floor)), $"floor {floor} as shipped");
                Assert.That(DescentStart.IsStart(floor, true), Is.EqualTo(floor >= 1 && floor <= 5), $"floor {floor} placed");
            }
            Assert.That((DescentStart.DeepestStartOf(false), DescentStart.DeepestStartOf(true)), Is.EqualTo((3, 5)));
            Assert.That((DescentStart.FinaleFloorOf(false), DescentStart.FinaleFloorOf(true)),
                Is.EqualTo((DescentStart.FinaleFloor, DescentSimulation.PlacedFinaleFloor)), "the simulation's floor 6");
            Assert.That(DescentStart.PlacedDeepestStart, Is.EqualTo(DescentSimulation.PlacedObservatoryFloor));
            Assert.That(DescentSimulation.PlacedChoirFloor, Is.EqualTo(4), "the Choir of Gears, floor 4 (docs/71 section 8's answer 5)");
        }

        // docs/71 section 10.4's arrival levels at B0b's tier (the careful pilot's P50 as it walks down the checkpoint, both
        // heroes pooled, seeds 1-2000): floor 4 53, floor 5 60; floors 2 and 3 as shipped; nothing for the finale.
        [Test]
        public void TheirCatchUpLevelsAreTheSimulationsArrivalLevels()
        {
            Assert.That((DescentStart.CatchUpLevel(4, true), DescentStart.CatchUpLevel(5, true)), Is.EqualTo((53, 60)));
            for (int floor = -1; floor <= 7; floor++)
            {
                Assert.That(DescentStart.CatchUpLevel(floor, false), Is.EqualTo(DescentStart.CatchUpLevel(floor)), $"floor {floor}");
                if (floor < 4 || floor > 5)
                    Assert.That(DescentStart.CatchUpLevel(floor, true), Is.EqualTo(DescentStart.CatchUpLevel(floor)), $"floor {floor}");
            }
            Assert.That(DescentStart.CatchUpLevel(4), Is.Zero, "Without the switch floor 4 is the finale, never a start.");

            var run = new RunState(10, .5f, 2, 1234);
            Assert.That(DescentStart.CatchUp(run, 5, true), Is.EqualTo(60));
            Assert.That((run.Level, run.PendingUpgrades), Is.EqualTo((60, 60)), "Every level a level-up left to choose.");
            var shipped = new RunState(10, .5f, 2, 1234);
            Assert.That(DescentStart.CatchUp(shipped, 5), Is.Zero, "No start on floor 5 without the switch.");
        }

        // The map choice's rule (docs/53) carried down: the Choir of Gears opens once floor 3 is cleared, the Ashen
        // Observatory once floor 4 is; without the switch neither is ever a start, whatever the record.
        [Test]
        public void ANewFloorOpensOnceTheFloorAboveItIsCleared()
        {
            Assert.That(MapUnlock.IsOpen(4, 2, true), Is.False);
            Assert.That(MapUnlock.IsOpen(4, 3, true), Is.True);
            Assert.That(MapUnlock.IsOpen(5, 3, true), Is.False);
            Assert.That(MapUnlock.IsOpen(5, 4, true), Is.True);
            Assert.That(MapUnlock.IsOpen(6, 9, true), Is.False, "The finale is never a start.");
            Assert.That((MapUnlock.IsOpen(4, 9, false), MapUnlock.IsOpen(5, 9, false)), Is.EqualTo((false, false)));
            for (int floor = 1; floor <= 3; floor++)
                for (int deepest = 0; deepest <= 6; deepest++)
                    Assert.That(MapUnlock.IsOpen(floor, deepest, true), Is.EqualTo(MapUnlock.IsOpen(floor, deepest)),
                        $"floor {floor} with {deepest} cleared");

            var profile = new PlayerProfile();
            profile.RecordFloorCleared(3, DifficultyTier.Forged);
            Assert.That(profile.Tiers.IsMapOpen(4, DifficultyTier.Forged, true), Is.True, "The Gardens cleared: the Choir opens.");
            Assert.That(profile.Tiers.IsMapOpen(5, DifficultyTier.Forged, true), Is.False);
            Assert.That(profile.Tiers.IsMapOpen(4, DifficultyTier.Forged), Is.False, "Not without the switch.");
            Assert.That(profile.Tiers.IsMapOpen(4, DifficultyTier.Tempered, true), Is.False, "Each tier its own record.");
            profile.RecordFloorCleared(4, DifficultyTier.Forged, true);
            Assert.That(profile.Tiers.IsMapOpen(5, DifficultyTier.Forged, true), Is.True, "The Choir cleared: the Observatory opens.");
        }
    }
}
