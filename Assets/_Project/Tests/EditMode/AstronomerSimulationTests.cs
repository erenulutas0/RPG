using System.Collections.Generic;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/71 step A1: the Starved Astronomer in the simulation (FoundryLevers.NewFloorAstronomer,
    // DescentSimulation.Astronomer.cs). Without the lever the Observatory keeps the Warden stand-in, the same objects; with it
    // the Observatory's gate holds him - on B0b's floor 5 and on M2's floor 1 - and his fight plays his spot, his lens and, at
    // half his health, the called tide, while every floor before his plays as it did. Assertions are over several seeds,
    // never one (the Editor's Mono and .NET part per seed). CombatChecks and EditMode alike.
    public sealed class AstronomerSimulationTests
    {
        private static DescentSimulation.FoundryLevers Tiered(bool astro, AutopilotCohort cohort = null,
            int floors = DescentSimulation.PlacedObservatoryFloor) =>
            new DescentSimulation.FoundryLevers
            {
                Cohort = cohort ?? AutopilotCohort.Careful, Floors = floors, NewFloorsPlaced = true, NewFloorsTiered = true,
                NewFloorAstronomer = astro
            };

        private static List<DescentSimulation.FoundryResult> Floors(DescentSimulation.FoundryResult run)
        {
            var floors = new List<DescentSimulation.FoundryResult>();
            for (DescentSimulation.FoundryResult floor = run; floor != null; floor = floor.NextFloor)
                floors.Add(floor);
            return floors;
        }

        private static int Boss(DescentSimulation.FoundryFloor floor) => System.Array.IndexOf(floor.Kinds, RoomKind.Boss);

        [Test]
        public void WithoutTheLeverTheObservatoryKeepsTheStandIn()
        {
            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That(shipped.NewFloorAstronomer, Is.False);
            Assert.That(shipped.AstronomerLevers, Is.Null);
            Assert.That(shipped.AstronomerHealthShare + shipped.AstronomerBlowScale + shipped.AstronomerWeaponScale, Is.Zero);

            // The lever alone (no new floor in play) changes nothing: the same floor object.
            var alone = new DescentSimulation.FoundryLevers { NewFloorAstronomer = true };
            DescentSimulation.FoundryFloor one = DescentSimulation.FoundryFloorOne();
            Assert.That(DescentSimulation.NewFloorsPlacedOf(one, alone), Is.SameAs(one));
            Assert.That(DescentSimulation.NewFloorOf(one, alone), Is.SameAs(one));

            // B0b's placement without it: the Warden at floor 5's gate.
            DescentSimulation.FoundryFloor five = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), Tiered(false)).Next.Next.Next.Next;
            Assert.That(five.Rule, Is.EqualTo(DescentSimulation.NewFloor.Observatory));
            Assert.That(five.Rooms[Boss(five)][0][0], Is.SameAs(DescentSimulation.Warden));
        }

        [Test]
        public void TheLeverPutsHimAtTheObservatorysGateOnly()
        {
            DescentSimulation.FoundryLevers levers = Tiered(true);
            var chain = new List<DescentSimulation.FoundryFloor>();
            for (DescentSimulation.FoundryFloor floor = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), levers); floor != null; floor = floor.Next)
                chain.Add(floor);
            DescentSimulation.FoundryFloor stand = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), Tiered(false)).Next.Next.Next.Next;
            DescentSimulation.FoundryFloor four = chain[3], five = chain[4];
            Assert.That(five.Rooms[Boss(five)][0][0], Is.SameAs(DescentSimulation.StarvedAstronomer), "the Astronomer at the Observatory's gate");
            Assert.That(five.Rooms[Boss(five)][0].Skip(1), Is.EqualTo(stand.Rooms[Boss(stand)][0].Skip(1)), "his escort the stand-in's");
            Assert.That(five.GateHealthShare, Is.EqualTo(DescentSimulation.AstronomerGateShare));
            Assert.That((five.GateBlowScale, five.GateWeaponScale),
                Is.EqualTo((DescentSimulation.AstronomerGateBlowScale, DescentSimulation.AstronomerGateWeaponScale)), "his blow and sextant");
            Assert.That(five.TierGrowth, Is.EqualTo(stand.TierGrowth));
            Assert.That(four.Rooms[Boss(four)][0][0], Is.SameAs(DescentSimulation.Warden), "the Choir keeps the stand-in");
            Assert.That(four.GateHealthShare, Is.EqualTo(DescentSimulation.TieredChoirWardenShare));
            for (int i = 0; i < 4; i++)
                Assert.That(chain[i].Rooms[Boss(chain[i])][0][0], Is.Not.SameAs(DescentSimulation.StarvedAstronomer));
            for (int r = 0; r < five.Rooms.Length; r++)
                if (r != Boss(five))
                    Assert.That(five.Rooms[r], Is.EqualTo(stand.Rooms[r]));

            // With Nine's lever too: both floors' own bosses.
            levers.NewFloorBoss = DescentSimulation.NewFloorBoss.Own;
            DescentSimulation.FoundryFloor both = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), levers).Next.Next.Next;
            Assert.That(both.Rooms[Boss(both)][0][0], Is.SameAs(DescentSimulation.ChoirmasterNine));
            Assert.That(both.Next.Rooms[Boss(both.Next)][0][0], Is.SameAs(DescentSimulation.StarvedAstronomer));

            // The research's share and scales.
            levers = Tiered(true);
            levers.AstronomerHealthShare = 4f;
            levers.AstronomerBlowScale = .45f;
            levers.AstronomerWeaponScale = .5f;
            DescentSimulation.FoundryFloor tuned = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), levers).Next.Next.Next.Next;
            Assert.That(tuned.GateHealthShare, Is.EqualTo(4f));
            Assert.That(tuned.GateBlowScale, Is.EqualTo(.45f));
            Assert.That(tuned.GateWeaponScale, Is.EqualTo(.5f));

            // M2's floor 1 on the Observatory: him at its gate, floor 1's share and scales the run's; not on the Choir.
            DescentSimulation.FoundryLevers ash = DescentSimulation.NewFloorLevers(new DescentSimulation.FoundryLevers(), DescentSimulation.NewFloor.Observatory);
            ash.NewFloorAstronomer = true;
            DescentSimulation.FoundryFloor first = DescentSimulation.NewFloorOf(DescentSimulation.FoundryFloorOne(), ash);
            Assert.That(first.Rooms[Boss(first)][0][0], Is.SameAs(DescentSimulation.StarvedAstronomer));
            Assert.That(first.GateHealthShare, Is.EqualTo(DescentSimulation.FoundryFloorOne().GateHealthShare));
            DescentSimulation.FoundryLevers choir = DescentSimulation.NewFloorLevers(new DescentSimulation.FoundryLevers(), DescentSimulation.NewFloor.Choir);
            choir.NewFloorAstronomer = true;
            DescentSimulation.FoundryFloor bell = DescentSimulation.NewFloorOf(DescentSimulation.FoundryFloorOne(), choir);
            Assert.That(bell.Rooms[Boss(bell)][0][0], Is.Not.SameAs(DescentSimulation.StarvedAstronomer));
        }

        [Test]
        public void HisFightTurnsTheLensCallsTheTideAndChangesNothingBeforeIt()
        {
            DescentSimulation.FoundryHero hero = DescentSimulation.CinderArcanist();
            int fought = 0, felled = 0, spots = 0, passes = 0, called = 0, decided = 0, walked = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var lines = new List<string>();
                var astro = Floors(DescentSimulation.RunFoundry(hero, seed, Tiered(true), trace: lines.Add));
                var stand = Floors(DescentSimulation.RunFoundry(hero, seed, Tiered(false)));
                string where = "seed " + seed;
                // Floors 1-4 play exactly as with the stand-in.
                for (int i = 0; i < 4 && i < stand.Count; i++)
                {
                    Assert.That(astro[i].Outcome, Is.EqualTo(stand[i].Outcome), where);
                    Assert.That(astro[i].FloorSeconds, Is.EqualTo(stand[i].FloorSeconds), where);
                    Assert.That(astro[i].HeroHealth, Is.EqualTo(stand[i].HeroHealth), where);
                    Assert.That(astro[i].Level, Is.EqualTo(stand[i].Level), where);
                    Assert.That(astro[i].AstroFought, Is.Zero, where);
                }
                if (stand.Count >= 5)
                    Assert.That(stand[4].AstroFought + stand[4].AstroSpots + stand[4].AstroPasses, Is.Zero, "the stand-in has no lens");
                if (astro.Count < 5 || astro[4].LevelAtGate < 0)
                    continue;
                DescentSimulation.FoundryResult five = astro[4];
                fought++;
                Assert.That(five.AstroFought, Is.EqualTo(1), where);
                Assert.That(five.AstroMaximum, Is.GreaterThan(1000f), where);
                spots += five.AstroSpots;
                passes += five.AstroPasses;
                decided += five.AstroDecided;
                Assert.That(five.AstroSpotHits, Is.LessThanOrEqualTo(five.AstroSpots), where);
                Assert.That(five.AstroBeamHitsInAsh, Is.LessThanOrEqualTo(five.AstroBeamHits), where);
                Assert.That(five.AstroBeamFeetHits, Is.LessThanOrEqualTo(five.AstroBeamHits), where);
                // docs/71 A1b: no two of his landings within a second, by construction.
                Assert.That(five.AstroDoubles, Is.Zero, where);
                Assert.That(five.AstroAnswered + five.AstroIgnored, Is.EqualTo(five.AstroDecided), where);
                Assert.That(five.AstroIgnored, Is.Zero, "the careful pilot answers every pass");
                if (five.AstroCalledAt >= 0f)
                {
                    called++;
                    Assert.That(five.AstroPhaseTwoAt, Is.EqualTo(five.AstroCalledAt), "he calls the tide as phase two begins");
                    if (five.AstroCallWalk >= 0f)
                        walked++;
                    Assert.That(lines.Any(l => l.Contains(" astro_phase_two called=True")), Is.True, where);
                }
                if (five.Outcome == DescentSimulation.FoundryOutcome.Cleared)
                {
                    felled++;
                    Assert.That(five.WardenSeconds, Is.GreaterThan(0f), where);
                    // His spot keeps the Warden's clock: about one every 6 s (4 s in phase two).
                    Assert.That(five.AstroSpots, Is.InRange((int)(five.WardenSeconds / 6.5f) - 2, (int)(five.WardenSeconds / 3.5f) + 2), where);
                    Assert.That(five.AstroCalledAt, Is.GreaterThan(0f), where);
                }
                Assert.That(lines.Any(l => l.Contains(" astro_reveal ")), Is.True, where);
            }
            Assert.That(fought, Is.GreaterThanOrEqualTo(3), "careful Ilya reaches floor 5's gate on most seeds");
            Assert.That(felled, Is.GreaterThan(0));
            Assert.That(spots, Is.GreaterThan(fought * 3));
            Assert.That(called, Is.GreaterThan(0), "phase two calls the tide");
            Assert.That(walked, Is.GreaterThan(0), "and the hero stands north of its line after it");
            Assert.That(passes + decided, Is.GreaterThan(0), "the beam meets the hero");
        }

        [Test]
        public void TheCohortsReadHisBeamByTheirHabits()
        {
            // Over a few seeds: the careful pilot answers every pass it decides on; the auto-farmer decides on none.
            DescentSimulation.FoundryHero hero = DescentSimulation.CinderArcanist();
            int carefulIgnored = 0, carefulDecided = 0, farmerDecided = 0, clumsyDecided = 0, clumsyIgnored = 0;
            for (int seed = 1; seed <= 5; seed++)
            {
                var careful = Floors(DescentSimulation.RunFoundry(hero, seed, Tiered(true)));
                var clumsy = Floors(DescentSimulation.RunFoundry(hero, seed, Tiered(true, AutopilotCohort.Clumsy)));
                var farmer = Floors(DescentSimulation.RunFoundry(hero, seed, Tiered(true, AutopilotCohort.AutoFarmer)));
                if (careful.Count >= 5)
                {
                    carefulIgnored += careful[4].AstroIgnored;
                    carefulDecided += careful[4].AstroDecided;
                }
                if (clumsy.Count >= 5)
                {
                    clumsyDecided += clumsy[4].AstroDecided;
                    clumsyIgnored += clumsy[4].AstroIgnored;
                }
                if (farmer.Count >= 5)
                    farmerDecided += farmer[4].AstroDecided;
            }
            Assert.That(carefulIgnored, Is.Zero);
            Assert.That(farmerDecided, Is.Zero);
            if (clumsyDecided >= 8)
                Assert.That(clumsyIgnored, Is.GreaterThan(0), "half the passes");
            Assert.That(DescentSimulation.AstronomerHabits.Of(AutopilotCohort.FirstCard).BeamShare, Is.EqualTo(.75f));
            Assert.That(DescentSimulation.AstronomerHabits.Of(AutopilotCohort.Clumsy).CallDelay, Is.EqualTo(1f));
            Assert.That(DescentSimulation.AstronomerHabits.Of(AutopilotCohort.Standing).BeamShare, Is.EqualTo(1f));
        }

        [Test]
        public void HeOnFloorOnePlaysTheGreyboxsGateAndRepeats()
        {
            DescentSimulation.FoundryLevers levers = DescentSimulation.NewFloorLevers(
                new DescentSimulation.FoundryLevers { Cohort = AutopilotCohort.Careful, Floors = 1 }, DescentSimulation.NewFloor.Observatory);
            levers.NewFloorAstronomer = true;
            levers.WardenHealthShare = DescentSimulation.AstronomerFloorOneShare;
            int fought = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers);
                DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers);
                Assert.That(b.Outcome, Is.EqualTo(a.Outcome));
                Assert.That(b.FloorSeconds, Is.EqualTo(a.FloorSeconds));
                Assert.That(b.HeroHealth, Is.EqualTo(a.HeroHealth));
                Assert.That(b.AstroSpots, Is.EqualTo(a.AstroSpots));
                Assert.That(b.AstroBeamHits, Is.EqualTo(a.AstroBeamHits));
                Assert.That(b.AstroCalledSeconds, Is.EqualTo(a.AstroCalledSeconds));
                if (a.AstroFought > 0)
                {
                    fought++;
                    Assert.That(a.NewFloorKey, Is.EqualTo("observatory"));
                    Assert.That(a.AstroSpots, Is.GreaterThan(0));
                }
            }
            Assert.That(fought, Is.GreaterThan(0), "some careful Vanguard meets him on floor 1");
        }
    }
}
