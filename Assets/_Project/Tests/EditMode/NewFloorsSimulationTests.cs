using System.Collections.Generic;
using System.Linq;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/66 step M2: the two new floors in the foundry simulation (FoundryLevers.NewFloor, DescentSimulation.NewFloors.cs).
    // Without the lever floor 1 is the shipped floor, the same object; with it floor 1 plays the Choir of Gears or the
    // Ashen Observatory at the layout's sites with its rule - the bell's tolls on the hero and the enemies, the ash's drain
    // and slow - and the pilots' habits; floors below play the shipped court. CombatChecks and EditMode alike.
    public sealed class NewFloorsSimulationTests
    {
        private static DescentSimulation.FoundryLevers Levers(DescentSimulation.NewFloor floor, AutopilotCohort cohort = null,
            int floors = 1) =>
            DescentSimulation.NewFloorLevers(new DescentSimulation.FoundryLevers { Cohort = cohort ?? AutopilotCohort.Careful, Floors = floors }, floor);

        private static OpenMapSite Site(OpenMap map, OpenMapSiteKind kind, int ordinal) =>
            map.Sites[map.SiteIndex(kind, ordinal)];

        [Test]
        public void WithoutTheLeverFloorOneIsTheShippedFloorAndReadsNothingNew()
        {
            DescentSimulation.FoundryFloor floor = DescentSimulation.FoundryFloorOne();
            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That(DescentSimulation.NewFloorOf(floor, shipped), Is.SameAs(floor), "the same floor object without the lever");
            Assert.That(shipped.NewFloor, Is.EqualTo(DescentSimulation.NewFloor.None));
            Assert.That(shipped.NewFloorBell, Is.Null);
            Assert.That(shipped.NewFloorAsh, Is.Null);

            // The rules' lever sets alone, without the floor, change nothing a run plays.
            DescentSimulation.FoundryLevers idle = shipped.Copy("idle");
            idle.NewFloorBell = new BellLevers { WarningSeconds = 2f };
            idle.NewFloorAsh = new AshTideLevers { DrainPerSecond = .09f };
            DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 4, shipped);
            DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 4, idle);
            Assert.That(b.FloorSeconds, Is.EqualTo(a.FloorSeconds));
            Assert.That(b.HeroHealth, Is.EqualTo(a.HeroHealth));
            Assert.That(b.Level, Is.EqualTo(a.Level));
            Assert.That(b.Eruptions, Is.EqualTo(a.Eruptions));
            Assert.That(a.NewFloorKey, Is.Null);
            Assert.That(a.BellTolls + a.AshTides + a.OpenLeashed, Is.Zero);
        }

        [Test]
        public void TheNewFloorIsFloorOneOnItsLayoutWithFloorOnesRoomsAndTheShippedFloorsBelow()
        {
            DescentSimulation.FoundryFloor one = DescentSimulation.FoundryFloorOne();
            DescentSimulation.FoundryFloor choir = DescentSimulation.NewFloorOf(one, Levers(DescentSimulation.NewFloor.Choir));
            Assert.That(choir.Layout, Is.SameAs(ChoirOfGearsLayout.Layout));
            Assert.That(choir.Rooms, Is.SameAs(one.Rooms));
            Assert.That(choir.Kinds, Is.SameAs(one.Kinds));
            Assert.That(choir.Next.Layout, Is.Null, "floor 2 is the shipped court");
            Assert.That(one.Layout, Is.Null, "the shipped floor is untouched");
            DescentSimulation.FoundryFloor observatory = DescentSimulation.NewFloorOf(one, Levers(DescentSimulation.NewFloor.Observatory));
            Assert.That(observatory.Layout, Is.SameAs(AshenObservatoryLayout.Layout));
            Assert.That(DescentSimulation.NewFloorOf(one.Next, Levers(DescentSimulation.NewFloor.Choir)), Is.SameAs(one.Next),
                "only floor 1 is played on the new floor");
            Assert.Throws<System.ArgumentException>(() =>
                DescentSimulation.NewFloorLevers(new DescentSimulation.FoundryLevers(), DescentSimulation.NewFloor.None));
        }

        [Test]
        public void TheChoirPlaysItsRoomsAtItsSitesAndTheBellTollsOnItsClock()
        {
            OpenMap map = ChoirOfGearsLayout.Build();
            var sites = new OpenMapSites(map);
            var lines = new List<string>();
            DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 2,
                Levers(DescentSimulation.NewFloor.Choir), trace: lines.Add);

            Assert.That(run.NewFloorKey, Is.EqualTo(ChoirOfGearsLayout.Key));
            sites.Entry(out float entryX, out float entryY);
            Assert.That(run.StartX, Is.EqualTo(entryX));
            Assert.That(run.StartY, Is.EqualTo(entryY), "the floor begins at E");
            Assert.That(run.SiteX[1], Is.EqualTo(Site(map, OpenMapSiteKind.HallDistrict, 1).X), "hall 2 at D1, the west chapel");
            Assert.That(run.SiteX[3], Is.EqualTo(Site(map, OpenMapSiteKind.Forge, 1).X), "the Forge at F");
            Assert.That(run.Outcome, Is.EqualTo(DescentSimulation.FoundryOutcome.Cleared));
            Assert.That(run.GateBossX, Is.EqualTo(Site(map, OpenMapSiteKind.Gate, 1).X));
            Assert.That(run.GateBossY, Is.EqualTo(Site(map, OpenMapSiteKind.Gate, 1).Y), "the Warden walked out of G");
            Assert.That(run.Eruptions, Is.Zero, "no pit on the Choir");

            // A toll every PeriodSeconds of the floor's clock: as many as the floor's held-free seconds allow, no more.
            Assert.That(run.BellTolls, Is.GreaterThan(0));
            Assert.That(run.BellTolls, Is.LessThanOrEqualTo((int)(run.FloorSeconds / BellRule.PeriodSeconds)));
            Assert.That(lines.Count(l => l.Contains(" bell_toll ")), Is.EqualTo(run.BellTolls));
            // The fronts the hero met, each read once: struck, sheltered in a shadow, or outside the hall.
            Assert.That(run.BellStruck + run.BellSheltered + run.BellOutside, Is.LessThanOrEqualTo(run.BellTolls));
            Assert.That(run.BellEnemiesStruck, Is.GreaterThan(0), "the wave struck the crowd");
            // A struck hero pays HeroShare of its maximum (no more; armour may take a little).
            Assert.That(run.BellTaken, Is.LessThanOrEqualTo(run.BellStruck * BellRule.HeroShare * run.HeroMaximum + 1e-3f));
            if (run.BellStruck > 0)
                Assert.That(run.BellTaken, Is.GreaterThan(0f));
            Assert.That(run.OpenLeashed, Is.GreaterThan(0), "the horde's leash retires the enemies left behind");
        }

        [Test]
        public void TheCarefulPilotSheltersFromTheBellAndTheAutoFarmerNever()
        {
            int answered = 0, autoAnswered = 0, autoIgnored = 0, autoSheltered = 0, careSheltered = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                DescentSimulation.FoundryResult care = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed,
                    Levers(DescentSimulation.NewFloor.Choir));
                DescentSimulation.FoundryResult auto = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed,
                    Levers(DescentSimulation.NewFloor.Choir, AutopilotCohort.AutoFarmer));
                answered += care.BellAnswered;
                careSheltered += care.BellSheltered;
                autoAnswered += auto.BellAnswered;
                autoIgnored += auto.BellIgnored;
                autoSheltered += auto.BellSheltered;
                Assert.That(care.BellIgnored, Is.Zero, "the careful pilot answers every toll");
            }
            Assert.That(answered, Is.GreaterThan(0));
            Assert.That(careSheltered, Is.GreaterThan(autoSheltered), "the careful pilot stands in the shadows");
            Assert.That(autoAnswered, Is.Zero, "the auto-farmer never heads for a shelter");
            Assert.That(autoIgnored, Is.GreaterThan(0));
        }

        [Test]
        public void TheHabitsByCohort()
        {
            var careful = DescentSimulation.NewFloorHabits.Of(AutopilotCohort.Careful);
            var standing = DescentSimulation.NewFloorHabits.Of(AutopilotCohort.Standing);
            var firstCard = DescentSimulation.NewFloorHabits.Of(AutopilotCohort.FirstCard);
            var clumsy = DescentSimulation.NewFloorHabits.Of(AutopilotCohort.Clumsy);
            var auto = DescentSimulation.NewFloorHabits.Of(AutopilotCohort.AutoFarmer);
            Assert.That(careful.BellShare, Is.EqualTo(1f));
            Assert.That(standing.BellShare, Is.EqualTo(1f));
            Assert.That(firstCard.BellShare, Is.InRange(.5f, .99f), "usually");
            Assert.That(clumsy.BellShare, Is.LessThan(firstCard.BellShare));
            Assert.That(clumsy.BellDelay, Is.GreaterThan(0f), "late");
            Assert.That(auto.BellShare, Is.Zero, "never");
            Assert.That(careful.LeavesAsh && careful.AvoidsRise && careful.AshDelay == 0f, Is.True);
            Assert.That(clumsy.LeavesAsh && !clumsy.AvoidsRise && clumsy.AshDelay > 0f, Is.True, "late");
            Assert.That(auto.LeavesAsh || auto.AvoidsRise, Is.False);
        }

        [Test]
        public void TheObservatoryDrainsTheHeroInTheAshAndThePilotLeavesIt()
        {
            new OpenMapSites(AshenObservatoryLayout.Layout.Build()).Entry(out float entryX, out float entryY);
            // The ash meets the hero where the floor's fights reach the basin and the last minute's band - the Warden's fight
            // under the band's tides above all: over a few seeds with a human's hands the careful pilot stands in it a
            // little and walks out of it, and pays its drain a tick at a time.
            float seconds = 0f, taken = 0f, leaving = 0f;
            int tides = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var lines = new List<string>();
                DescentSimulation.FoundryLevers levers = Levers(DescentSimulation.NewFloor.Observatory);
                levers.Realism = PilotRealism.Typical();
                DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers,
                    trace: lines.Add);
                Assert.That(run.NewFloorKey, Is.EqualTo("observatory"));
                Assert.That(run.StartX, Is.EqualTo(entryX));
                Assert.That(run.StartY, Is.EqualTo(entryY), "the floor begins at E, on the basin's dry strip");
                Assert.That(run.BellTolls, Is.Zero);
                Assert.That(lines.Count(l => l.Contains(" ash_tide ")), Is.EqualTo(run.AshTides));
                // A tick a DrainTickSeconds of exposure, each DrainPerSecond x DrainTickSeconds of the hero's maximum.
                Assert.That(run.AshTicks, Is.LessThanOrEqualTo((int)(run.AshSeconds / AshTideRule.DrainTickSeconds) + 1));
                Assert.That(run.AshTaken, Is.LessThanOrEqualTo(
                    run.AshTicks * AshTideRule.DrainPerSecond * AshTideRule.DrainTickSeconds * run.HeroMaximum + 1e-3f));
                tides += run.AshTides;
                seconds += run.AshSeconds;
                taken += run.AshTaken;
                leaving += run.AshLeaveSeconds;
            }
            Assert.That(tides, Is.GreaterThan(0));
            Assert.That(seconds, Is.GreaterThan(0f), "the hero met the ash");
            Assert.That(taken, Is.GreaterThan(0f), "and paid its drain");
            Assert.That(leaving, Is.GreaterThan(0f), "the careful pilot walks out of it");
        }

        [Test]
        public void TheFloorsBelowPlayTheShippedCourtWithoutTheRule()
        {
            DescentSimulation.FoundryResult run = null;
            for (int seed = 1; seed <= 6 && (run == null || run.NextFloor == null); seed++)
                run = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed,
                    Levers(DescentSimulation.NewFloor.Choir, AutopilotCohort.Careful, 2));
            Assert.That(run.NextFloor, Is.Not.Null, "a seed of six clears the Choir");
            DescentSimulation.FoundryResult two = run.NextFloor;
            Assert.That(two.NewFloorKey, Is.Null);
            Assert.That(two.StartX, Is.EqualTo(0f));
            Assert.That(two.StartY, Is.EqualTo(0f), "floor 2 begins at the court's origin");
            Assert.That(two.BellTolls + two.AshTides + two.OpenLeashed, Is.Zero, "no bell, no ash and no leash below");
        }

        [Test]
        public void TheNewFloorsPlayTheSameWayEveryTime()
        {
            foreach (DescentSimulation.NewFloor floor in new[] { DescentSimulation.NewFloor.Choir, DescentSimulation.NewFloor.Observatory })
            {
                DescentSimulation.FoundryLevers levers = Levers(floor, AutopilotCohort.Clumsy);
                levers.Realism = PilotRealism.Typical();
                DescentSimulation.FoundryResult first = DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), 5, levers);
                DescentSimulation.FoundryResult second = DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), 5, levers);
                Assert.That(second.FloorSeconds, Is.EqualTo(first.FloorSeconds), floor.ToString());
                Assert.That(second.HeroHealth, Is.EqualTo(first.HeroHealth));
                Assert.That(second.BellStruck, Is.EqualTo(first.BellStruck));
                Assert.That(second.BellIgnored, Is.EqualTo(first.BellIgnored));
                Assert.That(second.AshSeconds, Is.EqualTo(first.AshSeconds));
                Assert.That(second.OpenLeashed, Is.EqualTo(first.OpenLeashed));
            }
        }
    }
}
