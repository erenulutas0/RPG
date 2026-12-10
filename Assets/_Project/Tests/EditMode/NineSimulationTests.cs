using System.Collections.Generic;
using System.Linq;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/71 step N1: Choirmaster Nine in the simulation (FoundryLevers.NewFloorBoss, DescentSimulation.Nine.cs). Without the
    // lever the new floors keep the Warden stand-in, the same objects; with it the Choir's gate holds Nine - on B0b's floor 4
    // and on M2's floor 1 - and his fight plays his count, conducts the bell and hushes a pillar in phase two, while every
    // floor before his plays as it did. Assertions are over several seeds, never one. CombatChecks and EditMode alike.
    public sealed class NineSimulationTests
    {
        private static DescentSimulation.FoundryLevers Tiered(bool nine, AutopilotCohort cohort = null, int floors = DescentSimulation.PlacedChoirFloor) =>
            new DescentSimulation.FoundryLevers
            {
                Cohort = cohort ?? AutopilotCohort.Careful, Floors = floors, NewFloorsPlaced = true, NewFloorsTiered = true,
                NewFloorBoss = nine ? DescentSimulation.NewFloorBoss.Own : DescentSimulation.NewFloorBoss.None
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
        public void WithoutTheLeverTheNewFloorsKeepTheStandIn()
        {
            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That(shipped.NewFloorBoss, Is.EqualTo(DescentSimulation.NewFloorBoss.None));
            Assert.That(shipped.NineLevers, Is.Null);
            Assert.That(shipped.NineHealthShare + shipped.NineBlowScale + shipped.NineWeaponScale, Is.Zero);

            // The lever alone (no new floor in play) changes nothing: the same floor object.
            var alone = new DescentSimulation.FoundryLevers { NewFloorBoss = DescentSimulation.NewFloorBoss.Own };
            DescentSimulation.FoundryFloor one = DescentSimulation.FoundryFloorOne();
            Assert.That(DescentSimulation.NewFloorsPlacedOf(one, alone), Is.SameAs(one));
            Assert.That(DescentSimulation.NewFloorOf(one, alone), Is.SameAs(one));

            // B0b's placement without it: the Warden at both gates.
            DescentSimulation.FoundryFloor four = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), Tiered(false)).Next.Next.Next;
            Assert.That(four.Rooms[Boss(four)][0][0], Is.SameAs(DescentSimulation.Warden));
            Assert.That(four.Next.Rooms[Boss(four.Next)][0][0], Is.SameAs(DescentSimulation.Warden));
        }

        [Test]
        public void TheLeverPutsNineAtTheChoirsGateOnly()
        {
            DescentSimulation.FoundryFloor shipped = DescentSimulation.FoundryFloorOne();
            DescentSimulation.FoundryLevers levers = Tiered(true);
            var chain = new List<DescentSimulation.FoundryFloor>();
            for (DescentSimulation.FoundryFloor floor = DescentSimulation.NewFloorsPlacedOf(shipped, levers); floor != null; floor = floor.Next)
                chain.Add(floor);
            DescentSimulation.FoundryFloor stand = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), Tiered(false)).Next.Next.Next;
            DescentSimulation.FoundryFloor four = chain[3], five = chain[4];
            Assert.That(four.Rule, Is.EqualTo(DescentSimulation.NewFloor.Choir));
            Assert.That(four.Rooms[Boss(four)][0][0], Is.SameAs(DescentSimulation.ChoirmasterNine), "Nine at the Choir's gate");
            Assert.That(four.Rooms[Boss(four)][0].Skip(1), Is.EqualTo(stand.Rooms[Boss(stand)][0].Skip(1)), "his escort the stand-in's");
            Assert.That(four.GateHealthShare, Is.EqualTo(DescentSimulation.NineGateShare));
            Assert.That(four.GateBlowScale, Is.Zero, "his own blow (today's frame)");
            Assert.That(four.GateWeaponScale, Is.EqualTo(DescentSimulation.NineGateWeaponScale).And.EqualTo(2.5f), "his baton's scale (docs/71 N1b)");
            Assert.That(four.TierGrowth, Is.EqualTo(stand.TierGrowth));
            Assert.That(five.Rooms[Boss(five)][0][0], Is.SameAs(DescentSimulation.Warden), "the Observatory keeps the stand-in");
            Assert.That(five.GateHealthShare, Is.EqualTo(DescentSimulation.TieredObservatoryWardenShare));
            for (int i = 0; i < 3; i++)
                Assert.That(chain[i].Rooms[Boss(chain[i])][0][0], Is.Not.SameAs(DescentSimulation.ChoirmasterNine));
            // The other rooms are the stand-in floor's.
            for (int r = 0; r < four.Rooms.Length; r++)
                if (r != Boss(four))
                    Assert.That(four.Rooms[r], Is.EqualTo(stand.Rooms[r]));

            // The research's share and scales.
            levers.NineHealthShare = 5f;
            levers.NineBlowScale = .45f;
            levers.NineWeaponScale = .5f;
            DescentSimulation.FoundryFloor tuned = DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), levers).Next.Next.Next;
            Assert.That(tuned.GateHealthShare, Is.EqualTo(5f));
            Assert.That(tuned.GateBlowScale, Is.EqualTo(.45f));
            Assert.That(tuned.GateWeaponScale, Is.EqualTo(.5f));

            // M2's floor 1 on the Choir: Nine at its gate, floor 1's share and scales the run's.
            DescentSimulation.FoundryLevers choir = DescentSimulation.NewFloorLevers(new DescentSimulation.FoundryLevers(), DescentSimulation.NewFloor.Choir);
            choir.NewFloorBoss = DescentSimulation.NewFloorBoss.Own;
            DescentSimulation.FoundryFloor first = DescentSimulation.NewFloorOf(DescentSimulation.FoundryFloorOne(), choir);
            Assert.That(first.Rooms[Boss(first)][0][0], Is.SameAs(DescentSimulation.ChoirmasterNine));
            Assert.That(first.GateHealthShare, Is.EqualTo(DescentSimulation.FoundryFloorOne().GateHealthShare));
            // ...but not on the Observatory.
            DescentSimulation.FoundryLevers ash = DescentSimulation.NewFloorLevers(new DescentSimulation.FoundryLevers(), DescentSimulation.NewFloor.Observatory);
            ash.NewFloorBoss = DescentSimulation.NewFloorBoss.Own;
            DescentSimulation.FoundryFloor dry = DescentSimulation.NewFloorOf(DescentSimulation.FoundryFloorOne(), ash);
            Assert.That(dry.Rooms[Boss(dry)][0][0], Is.Not.SameAs(DescentSimulation.ChoirmasterNine));
        }

        [Test]
        public void HisFightConductsTheBellAndChangesNothingBeforeIt()
        {
            DescentSimulation.FoundryHero hero = DescentSimulation.CinderArcanist();
            int fought = 0, felled = 0, hushes = 0, sheltered = 0, tolls = 0, downbeats = 0, bossTolled = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var lines = new List<string>();
                var nine = Floors(DescentSimulation.RunFoundry(hero, seed, Tiered(true), trace: lines.Add));
                var stand = Floors(DescentSimulation.RunFoundry(hero, seed, Tiered(false)));
                string where = "seed " + seed;
                // Floors 1-3 play exactly as with the stand-in.
                for (int i = 0; i < 3 && i < stand.Count; i++)
                {
                    Assert.That(nine[i].Outcome, Is.EqualTo(stand[i].Outcome), where);
                    Assert.That(nine[i].FloorSeconds, Is.EqualTo(stand[i].FloorSeconds), where);
                    Assert.That(nine[i].HeroHealth, Is.EqualTo(stand[i].HeroHealth), where);
                    Assert.That(nine[i].Level, Is.EqualTo(stand[i].Level), where);
                    Assert.That(nine[i].NineFought, Is.Zero, where);
                }
                if (stand.Count >= 4)
                    Assert.That(stand[3].NineFought + stand[3].NineTolls, Is.Zero, "the stand-in has no count");
                if (nine.Count < 4 || nine[3].LevelAtGate < 0)
                    continue;
                DescentSimulation.FoundryResult four = nine[3];
                fought++;
                Assert.That(four.NineFought, Is.EqualTo(1), where);
                Assert.That(four.NineMaximum, Is.GreaterThan(1000f), where);
                tolls += four.NineTolls;
                downbeats += four.NineDownbeats;
                hushes += four.NineHushes;
                sheltered += four.NineSheltered;
                bossTolled += four.NineBossTolled;
                Assert.That(four.NineDownbeatHits, Is.LessThanOrEqualTo(four.NineDownbeats), where);
                Assert.That(four.NineStruck + four.NineSheltered, Is.LessThanOrEqualTo(four.NineTolls), where);
                Assert.That(four.NineStruckHushed + four.NineStruckOutside, Is.LessThanOrEqualTo(four.NineStruck), where);
                if (four.Outcome == DescentSimulation.FoundryOutcome.Cleared)
                {
                    felled++;
                    Assert.That(four.WardenSeconds, Is.GreaterThan(0f), where);
                    // His count: roughly two downbeats and one toll a count.
                    Assert.That(four.NineDownbeats, Is.InRange(2 * four.NineTolls - 2, 2 * four.NineTolls + 2), where);
                    Assert.That(four.NinePhaseTwoAt, Is.GreaterThan(0f), where);
                }
                // The trace: his tolls and the floor's toll before his reveal are the same bell.
                Assert.That(lines.Any(l => l.Contains(" nine_toll ")), Is.EqualTo(four.NineTolls > 0), where);
            }
            Assert.That(fought, Is.GreaterThanOrEqualTo(3), "careful Ilya reaches floor 4's gate on most seeds");
            Assert.That(felled, Is.GreaterThan(0));
            Assert.That(tolls, Is.GreaterThan(fought), "more than one toll a fight");
            Assert.That(downbeats, Is.GreaterThan(tolls));
            Assert.That(hushes, Is.GreaterThan(0), "phase two hushes a pillar");
            Assert.That(sheltered, Is.GreaterThan(tolls / 2), "the careful pilot shelters most of his tolls");
            Assert.That(bossTolled, Is.GreaterThanOrEqualTo(0));
        }

        [Test]
        public void TheCohortsReadHisTollsByTheirHabits()
        {
            // Over a few seeds: the careful pilot answers every breath; the clumsy one lets some pass; the auto-farmer none.
            DescentSimulation.FoundryHero hero = DescentSimulation.CinderArcanist();
            int carefulIgnored = 0, clumsyIgnored = 0, clumsyTolls = 0, farmerAnswered = 0;
            for (int seed = 1; seed <= 5; seed++)
            {
                var careful = Floors(DescentSimulation.RunFoundry(hero, seed, Tiered(true)));
                var clumsy = Floors(DescentSimulation.RunFoundry(hero, seed, Tiered(true, AutopilotCohort.Clumsy)));
                var farmer = Floors(DescentSimulation.RunFoundry(hero, seed, Tiered(true, AutopilotCohort.AutoFarmer)));
                if (careful.Count >= 4)
                    carefulIgnored += careful[3].NineIgnored;
                if (clumsy.Count >= 4)
                {
                    clumsyIgnored += clumsy[3].NineIgnored;
                    clumsyTolls += clumsy[3].NineTolls;
                }
                if (farmer.Count >= 4)
                    farmerAnswered += farmer[3].NineAnswered;
            }
            Assert.That(carefulIgnored, Is.Zero);
            Assert.That(farmerAnswered, Is.Zero);
            if (clumsyTolls >= 6)
                Assert.That(clumsyIgnored, Is.GreaterThan(0), "half the breaths");
        }

        [Test]
        public void NineOnFloorOnePlaysTheGreyboxsGateAndRepeats()
        {
            DescentSimulation.FoundryLevers levers = DescentSimulation.NewFloorLevers(
                new DescentSimulation.FoundryLevers { Cohort = AutopilotCohort.Careful, Floors = 1 }, DescentSimulation.NewFloor.Choir);
            levers.NewFloorBoss = DescentSimulation.NewFloorBoss.Own;
            levers.WardenHealthShare = DescentSimulation.NineFloorOneShare;
            int fought = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers);
                DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers);
                Assert.That(b.Outcome, Is.EqualTo(a.Outcome));
                Assert.That(b.FloorSeconds, Is.EqualTo(a.FloorSeconds));
                Assert.That(b.HeroHealth, Is.EqualTo(a.HeroHealth));
                Assert.That(b.NineTolls, Is.EqualTo(a.NineTolls));
                Assert.That(b.NineStruck, Is.EqualTo(a.NineStruck));
                if (a.NineFought > 0)
                {
                    fought++;
                    Assert.That(a.NewFloorKey, Is.EqualTo(ChoirOfGearsLayout.Key));
                    Assert.That(a.NineTolls, Is.GreaterThan(0));
                }
            }
            Assert.That(fought, Is.GreaterThan(0), "some careful Vanguard meets him on floor 1");
        }
    }
}
