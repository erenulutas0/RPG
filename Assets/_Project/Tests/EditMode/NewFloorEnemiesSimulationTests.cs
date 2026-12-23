using System.Collections.Generic;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/72 step E1: the four enemies of floors 4 and 5 in the simulation (DescentSimulation.NewFloorEnemies.cs). Without
    // their levers the placed climb holds the same bodies and plays the same run; with them each stands where the design puts
    // it and nowhere else, floors 1-3 play as they did, and the rings, spots, hushes and flights happen. Assertions are over
    // several seeds, never one. CombatChecks and EditMode alike.
    public sealed class NewFloorEnemiesSimulationTests
    {
        private static DescentSimulation.FoundryLevers Placed(AutopilotCohort cohort = null, int floors = DescentSimulation.PlacedObservatoryFloor) =>
            new DescentSimulation.FoundryLevers
            {
                Cohort = cohort ?? AutopilotCohort.Careful, Floors = floors, NewFloorsPlaced = true, NewFloorsTiered = true,
                NewFloorBoss = DescentSimulation.NewFloorBoss.Own, NewFloorAstronomer = true
            };

        private static DescentSimulation.FoundryLevers All(AutopilotCohort cohort = null, int floors = DescentSimulation.PlacedObservatoryFloor)
        {
            DescentSimulation.FoundryLevers levers = Placed(cohort, floors);
            levers.NewFloorEnemies = true;
            return levers;
        }

        private static List<DescentSimulation.FoundryFloor> Chain(DescentSimulation.FoundryLevers levers)
        {
            var chain = new List<DescentSimulation.FoundryFloor>();
            for (DescentSimulation.FoundryFloor floor = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), levers); floor != null; floor = floor.Next)
                chain.Add(floor);
            return chain;
        }

        private static List<DescentSimulation.FoundryResult> Floors(DescentSimulation.FoundryResult run)
        {
            var floors = new List<DescentSimulation.FoundryResult>();
            for (DescentSimulation.FoundryResult floor = run; floor != null; floor = floor.NextFloor)
                floors.Add(floor);
            return floors;
        }

        private static IEnumerable<DescentSimulation.Enemy> Bodies(DescentSimulation.FoundryFloor floor, RoomKind kind) =>
            Enumerable.Range(0, floor.Rooms.Length).Where(r => floor.Kinds[r] == kind && floor.Rooms[r] != null)
                .SelectMany(r => floor.Rooms[r]).SelectMany(wave => wave);

        [Test]
        public void WithoutTheLeversNothingChanges()
        {
            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That(shipped.PlaysThrall || shipped.PlaysHusher || shipped.PlaysMoths || shipped.PlaysStalker ||
                        shipped.ThrallWaitsForTheBell, Is.False);
            Assert.That(shipped.MothEvery, Is.EqualTo(1), "as chosen (docs/72 section 8.11)");
            // The levers off the placed floors change nothing: the same floor object.
            DescentSimulation.FoundryFloor one = DescentSimulation.FoundryFloorOne();
            Assert.That(DescentSimulation.NewFloorsPlacedOf(one, new DescentSimulation.FoundryLevers { NewFloorEnemies = true }), Is.SameAs(one));

            foreach (DescentSimulation.FoundryFloor floor in Chain(Placed()))
                foreach (DescentSimulation.Enemy body in floor.Rooms.Where(r => r != null).SelectMany(r => r).SelectMany(w => w).Concat(floor.HordeRoles))
                    Assert.That(new[] { DescentSimulation.BellThrall, DescentSimulation.LensStalker, DescentSimulation.VoidMoth }, Has.No.Member(body));

            // Their numbers without their levers are nothing a run reads.
            DescentSimulation.FoundryLevers numbers = Placed();
            numbers.ThrallLevers = new BellThrallLevers { HeroShare = 1f };
            numbers.ThrallHealth = numbers.StalkerHealth = 9999f;
            numbers.HusherLevers = new HusherLevers { FirstSeconds = 0f, NextSeconds = 0f };
            numbers.StalkerLevers = new LensStalkerLevers { SpotShare = 1f };
            numbers.ThrallWaitsForTheBell = true;
            numbers.MothEvery = 2;
            for (int seed = 1; seed <= 2; seed++)
            {
                var plain = Floors(DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed, Placed()));
                var same = Floors(DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed, numbers));
                Assert.That(same.Count, Is.EqualTo(plain.Count));
                for (int i = 0; i < plain.Count; i++)
                    Same(same[i], plain[i], "seed " + seed + " floor " + (i + 1));
                Assert.That(plain.Sum(f => f.ThrallWarnings + f.StalkerSpots + f.Hushers + f.HushedTolls), Is.Zero);
            }
        }

        private static void Same(DescentSimulation.FoundryResult a, DescentSimulation.FoundryResult b, string where)
        {
            Assert.That(a.Outcome, Is.EqualTo(b.Outcome), where);
            Assert.That(a.FloorSeconds, Is.EqualTo(b.FloorSeconds), where);
            Assert.That(a.HeroHealth, Is.EqualTo(b.HeroHealth), where);
            Assert.That(a.Level, Is.EqualTo(b.Level), where);
            Assert.That(a.Kills.Count, Is.EqualTo(b.Kills.Count), where);
        }

        [Test]
        public void TheLeversPutEachWhereTheDesignDoes()
        {
            List<DescentSimulation.FoundryFloor> plain = Chain(Placed(null, 6)), all = Chain(All(null, 6));
            Assert.That(all.Count, Is.EqualTo(6));
            for (int i = 0; i < 6; i++)
                if (i != 3 && i != 4)
                    Assert.That(all[i].Rooms.Where(r => r != null), Is.EqualTo(plain[i].Rooms.Where(r => r != null)), "floor " + (i + 1));
            DescentSimulation.FoundryFloor four = all[3], five = all[4];
            Assert.That(Bodies(four, RoomKind.Elite).First(), Is.SameAs(DescentSimulation.BellThrall));
            Assert.That(Bodies(four, RoomKind.Elite).Skip(1), Is.EqualTo(Bodies(plain[3], RoomKind.Elite).Skip(1)), "the post's escort stays");
            Assert.That(Bodies(four, RoomKind.Combat), Is.EqualTo(Bodies(plain[3], RoomKind.Combat)), "the Choir's halls stay");
            Assert.That(four.HordeRoles, Is.EqualTo(plain[3].HordeRoles));
            Assert.That(Bodies(five, RoomKind.Elite).First(), Is.SameAs(DescentSimulation.LensStalker));
            Assert.That(five.HordeRoles[0], Is.SameAs(DescentSimulation.VoidMoth), "the horde's small ones are moths");
            Assert.That(five.HordeRoles.Skip(1), Is.EqualTo(plain[4].HordeRoles.Skip(1)));
            Assert.That((plain[4].GateWeaponScale, four.GateWeaponScale, five.GateWeaponScale),
                Is.EqualTo((plain[4].GateWeaponScale, plain[3].GateWeaponScale, DescentSimulation.AstronomerGateWeaponScale)),
                "the gates keep their own weapons' scales (docs/82 section 9.7: the moths no longer sharpen his sextant)");
            Assert.That(Bodies(five, RoomKind.Combat), Has.No.Member(DescentSimulation.PollenWraith));
            Assert.That(Bodies(five, RoomKind.Combat).Count(b => b == DescentSimulation.VoidMoth),
                Is.EqualTo(Bodies(plain[4], RoomKind.Combat).Count(b => b == DescentSimulation.PollenWraith)).And.GreaterThan(0));
            Assert.That(Bodies(five, RoomKind.Elite).Count(b => b == DescentSimulation.VoidMoth), Is.EqualTo(2));
            Assert.That(Bodies(five, RoomKind.Boss).Count(b => b == DescentSimulation.VoidMoth), Is.EqualTo(2));
            // A horde of Wraiths, and the escorts left as they were: research.
            DescentSimulation.FoundryLevers walked = All();
            walked.MothEvery = 0;
            walked.NewFloorMothEscorts = false;
            DescentSimulation.FoundryFloor flown = Chain(walked)[4];
            Assert.That(flown.HordeRoles, Is.EqualTo(plain[4].HordeRoles));
            Assert.That(flown.GateWeaponScale, Is.EqualTo(five.GateWeaponScale), "his sextant with the moths or without");
            walked.MothEvery = 1;
            walked.AstronomerWeaponScale = .5f;
            Assert.That(Chain(walked)[4].GateWeaponScale, Is.EqualTo(.5f), "the research's own scale stands");
            Assert.That(Bodies(flown, RoomKind.Elite).Concat(Bodies(flown, RoomKind.Boss)), Has.No.Member(DescentSimulation.VoidMoth));

            // Each alone, and the research's healths and walk.
            DescentSimulation.FoundryLevers stalker = Placed();
            stalker.NewFloorStalker = true;
            stalker.StalkerHealth = 123f;
            List<DescentSimulation.FoundryFloor> alone = Chain(stalker);
            Assert.That(Bodies(alone[4], RoomKind.Elite).First().Health, Is.EqualTo(123f));
            Assert.That(Bodies(alone[3], RoomKind.Elite).First(), Is.SameAs(DescentSimulation.CinderBloom));
            Assert.That(alone[4].HordeRoles[0], Is.SameAs(DescentSimulation.PollenWraith));
            DescentSimulation.FoundryLevers thrall = Placed();
            thrall.NewFloorThrall = true;
            Assert.That(Bodies(Chain(thrall)[4], RoomKind.Elite).First(), Is.SameAs(DescentSimulation.CinderBloom));
        }

        // The moths of the horde felled on the floors of several runs, and the Wraiths.
        private static (int Moths, int Wraiths) HordeSmall(int every)
        {
            int moths = 0, wraiths = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                DescentSimulation.FoundryLevers levers = Placed();
                levers.NewFloorMoths = true;
                levers.MothEvery = every;
                foreach (DescentSimulation.FoundryResult floor in Floors(DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed, levers)).Skip(4))
                {
                    moths += floor.Kills.Count(k => k.Horde && k.Kind == DescentSimulation.VoidMoth.Name);
                    wraiths += floor.Kills.Count(k => k.Horde && k.Kind == DescentSimulation.PollenWraith.Name);
                }
            }
            return (moths, wraiths);
        }

        [Test]
        public void EveryNthSmallOneOfTheHordeIsAMoth()
        {
            (int moths, int wraiths) = HordeSmall(1);
            Assert.That(moths, Is.GreaterThan(100));
            Assert.That(wraiths, Is.Zero);
            (moths, wraiths) = HordeSmall(2);
            Assert.That(moths, Is.GreaterThan(50).And.LessThan(2 * wraiths));
            Assert.That(wraiths, Is.LessThan(2 * moths));
            (moths, wraiths) = HordeSmall(0);
            Assert.That(moths, Is.Zero);
            Assert.That(wraiths, Is.GreaterThan(100));
        }

        [Test]
        public void TheyFightOnTheirFloorsAndChangeNothingBefore()
        {
            int fours = 0, fives = 0, rings = 0, spots = 0, leaps = 0, hushers = 0, hushes = 0, hushedTolls = 0, moths = 0, felled = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var with = Floors(DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed, All()));
                var plain = Floors(DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed, Placed()));
                for (int i = 0; i < 3 && i < plain.Count; i++)
                    Same(with[i], plain[i], "seed " + seed + " floor " + (i + 1));
                if (with.Count > 3)
                {
                    DescentSimulation.FoundryResult four = with[3];
                    fours++;
                    rings += four.ThrallRings;
                    hushers += four.Hushers;
                    hushes += four.HusherHushes;
                    hushedTolls += four.HushedTolls;
                    felled += four.EliteFights?.Count(f => f.Kind == DescentSimulation.BellThrall.Name) ?? 0;
                    Assert.That(four.ThrallRings, Is.LessThanOrEqualTo(four.ThrallWarnings));
                    Assert.That(four.ThrallStruck + four.ThrallInside, Is.LessThanOrEqualTo(four.ThrallRings));
                    Assert.That(four.HusherFell + four.HusherLeft, Is.LessThanOrEqualTo(four.Hushers));
                    Assert.That(four.StalkerSpots, Is.Zero);
                }
                if (with.Count > 4)
                {
                    DescentSimulation.FoundryResult five = with[4];
                    fives++;
                    spots += five.StalkerSpots;
                    leaps += five.StalkerLeaps;
                    moths += five.Kills.Count(k => k.Kind == DescentSimulation.VoidMoth.Name);
                    felled += five.EliteFights?.Count(f => f.Kind == DescentSimulation.LensStalker.Name) ?? 0;
                    Assert.That(five.StalkerLeaps, Is.LessThanOrEqualTo(1), "once a fight");
                    Assert.That(five.StalkerStruck, Is.LessThanOrEqualTo(five.StalkerSpots));
                    Assert.That(five.ThrallWarnings + five.Hushers, Is.Zero);
                }
            }
            Assert.That(fours, Is.GreaterThanOrEqualTo(4));
            Assert.That(fives, Is.GreaterThanOrEqualTo(3));
            Assert.That(rings, Is.GreaterThan(fours));
            Assert.That(hushers, Is.GreaterThanOrEqualTo(fours));
            Assert.That(hushes, Is.GreaterThan(0));
            // About 0.4 a floor (docs/72 section 8.7), and Unity's Mono rounds its own runs: more seeds until a toll meets one.
            for (int seed = 7; seed <= 30 && hushedTolls == 0; seed++)
            {
                var more = Floors(DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed,
                    All(null, DescentSimulation.PlacedChoirFloor)));
                hushedTolls += more.Count > 3 ? more[3].HushedTolls : 0;
            }
            Assert.That(hushedTolls, Is.GreaterThan(0), "a toll with a pillar out");
            Assert.That(spots, Is.GreaterThan(fives));
            Assert.That(leaps, Is.GreaterThan(0));
            Assert.That(moths, Is.GreaterThan(5 * fives));
            Assert.That(felled, Is.GreaterThanOrEqualTo(fives), "the posts are won");
        }

        [Test]
        public void TheCohortsAnswerWithTheirHabitsAndTheRunRepeats()
        {
            int ignored = 0, fours = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var careful = Floors(DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed, All()));
                Assert.That(careful.Sum(f => f.ThrallIgnored + f.StalkerIgnored), Is.Zero, "the careful pilot answers every one");
                var clumsy = Floors(DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed, All(AutopilotCohort.Clumsy)));
                var again = Floors(DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), seed, All(AutopilotCohort.Clumsy)));
                for (int i = 0; i < clumsy.Count; i++)
                    Same(again[i], clumsy[i], "seed " + seed + " floor " + (i + 1));
                fours += clumsy.Count > 3 ? 1 : 0;
                ignored += clumsy.Sum(f => f.ThrallIgnored + f.StalkerIgnored);
            }
            if (fours > 1)
                Assert.That(ignored, Is.GreaterThan(0), "the clumsy one lets about half pass");
        }
    }
}
