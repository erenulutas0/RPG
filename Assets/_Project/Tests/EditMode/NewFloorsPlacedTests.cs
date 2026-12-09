using System.Collections.Generic;
using System.Linq;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/71 section 5's B0: the six-stage climb in the simulation (FoundryLevers.NewFloorsPlaced,
    // DescentSimulation.NewFloorsPlaced.cs). Without the lever the climb is the shipped chain, the same object; with it
    // floors 4 and 5 are the Choir of Gears and the Ashen Observatory on the Gardens' pattern at their own tiers, the
    // Warden stand-in at both gates, and the finale floor 6 - kept as authored or raised two floors. CombatChecks and
    // EditMode alike.
    public sealed class NewFloorsPlacedTests
    {
        private static DescentSimulation.FoundryLevers Placed(bool raised = false, int floors = DescentSimulation.PlacedFinaleFloor,
            AutopilotCohort cohort = null) =>
            new DescentSimulation.FoundryLevers
            {
                Cohort = cohort ?? AutopilotCohort.Careful, Floors = floors, NewFloorsPlaced = true, NewFloorsFinaleRaised = raised
            };

        private static List<DescentSimulation.FoundryResult> Floors(DescentSimulation.FoundryResult run)
        {
            var floors = new List<DescentSimulation.FoundryResult>();
            for (DescentSimulation.FoundryResult floor = run; floor != null; floor = floor.NextFloor)
                floors.Add(floor);
            return floors;
        }

        [Test]
        public void WithoutTheLeverTheClimbIsTheShippedChain()
        {
            var shipped = new DescentSimulation.FoundryLevers();
            Assert.That(shipped.NewFloorsPlaced, Is.False);
            Assert.That(shipped.NewFloorsFinaleRaised, Is.False);
            DescentSimulation.FoundryFloor one = DescentSimulation.FoundryFloorOne();
            Assert.That(DescentSimulation.NewFloorsPlacedOf(one, shipped), Is.SameAs(one), "the same floor object without the lever");

            // The shipped climb: floors 1-3 on the court and the finale as floor 4, nothing below it, no floor on a new map.
            var numbers = new List<int>();
            for (DescentSimulation.FoundryFloor floor = one; floor != null; floor = floor.Next)
            {
                numbers.Add(floor.FloorNumber);
                Assert.That(floor.Layout, Is.Null);
                Assert.That(floor.Rule, Is.EqualTo(DescentSimulation.NewFloor.None));
            }
            Assert.That(numbers, Is.EqualTo(new[] { 1, 2, 3, DescentSimulation.FinaleFloor }));

            // The finale-raised lever alone (without the placement) changes nothing a run plays.
            var idle = shipped.Copy("idle");
            idle.Floors = DescentSimulation.FinaleFloor;
            idle.NewFloorsFinaleRaised = true;
            idle.NewFloorsChoirShare = 9f;
            var plain = shipped.Copy("plain");
            plain.Floors = DescentSimulation.FinaleFloor;
            DescentSimulation.FoundryResult a = DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), 3, plain);
            DescentSimulation.FoundryResult b = DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), 3, idle);
            var fa = Floors(a);
            var fb = Floors(b);
            Assert.That(fb.Count, Is.EqualTo(fa.Count));
            for (int i = 0; i < fa.Count; i++)
            {
                Assert.That(fb[i].Floor, Is.EqualTo(fa[i].Floor));
                Assert.That(fb[i].Outcome, Is.EqualTo(fa[i].Outcome));
                Assert.That(fb[i].FloorSeconds, Is.EqualTo(fa[i].FloorSeconds));
                Assert.That(fb[i].HeroHealth, Is.EqualTo(fa[i].HeroHealth));
                Assert.That(fb[i].Level, Is.EqualTo(fa[i].Level));
            }
            Assert.That(fa.All(f => f.Floor <= DescentSimulation.FinaleFloor), Is.True);
        }

        [Test]
        public void TheLeverPlacesTheTwoNewFloorsAboveTheFinaleAtTheirTiers()
        {
            DescentSimulation.FoundryFloor shipped = DescentSimulation.FoundryFloorOne();
            DescentSimulation.FoundryFloor one = DescentSimulation.NewFloorsPlacedOf(shipped, Placed());
            var chain = new List<DescentSimulation.FoundryFloor>();
            for (DescentSimulation.FoundryFloor floor = one; floor != null; floor = floor.Next)
                chain.Add(floor);
            Assert.That(chain.Select(f => f.FloorNumber), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }), "six stages");

            // Floors 1-3: the court's, their rooms and gates the shipped floors'.
            DescentSimulation.FoundryFloor three = shipped.Next.Next;
            for (int i = 0; i < 3; i++)
            {
                Assert.That(chain[i].Layout, Is.Null);
                Assert.That(chain[i].Rule, Is.EqualTo(DescentSimulation.NewFloor.None));
            }
            Assert.That(chain[2].Rooms, Is.SameAs(three.Rooms));
            Assert.That(chain[2].GateHealthShare, Is.EqualTo(DescentSimulation.FloorThreeGateShare));
            Assert.That(three.Next.FloorNumber, Is.EqualTo(DescentSimulation.FinaleFloor), "the shipped chain is untouched");
            Assert.That(three.Next.Next, Is.Null);

            // Floors 4 and 5: the Choir and the Observatory on their maps with their rules, the Gardens' pattern - its kinds,
            // horde and 3:00 hold - with the Forge Warden at the gate in Myrr's place (her escort kept), at the stand-in's
            // shares and the rule's own blow and hammer.
            DescentSimulation.FoundryFloor choir = chain[3], observatory = chain[4];
            Assert.That(choir.Layout, Is.SameAs(ChoirOfGearsLayout.Layout));
            Assert.That(choir.Rule, Is.EqualTo(DescentSimulation.NewFloor.Choir));
            Assert.That(observatory.Layout, Is.SameAs(AshenObservatoryLayout.Layout));
            Assert.That(observatory.Rule, Is.EqualTo(DescentSimulation.NewFloor.Observatory));
            Assert.That(choir.GateHealthShare, Is.EqualTo(DescentSimulation.PlacedChoirWardenShare));
            Assert.That(observatory.GateHealthShare, Is.EqualTo(DescentSimulation.PlacedObservatoryWardenShare));
            foreach (DescentSimulation.FoundryFloor placed in new[] { choir, observatory })
            {
                Assert.That(placed.Kinds, Is.EqualTo(three.Kinds));
                Assert.That(placed.HordeRoles, Is.EqualTo(three.HordeRoles));
                Assert.That(placed.GateNotBeforeSeconds, Is.EqualTo(DescentSimulation.FloorThreeGateSeconds));
                Assert.That(placed.GateNotBeforeSeconds, Is.EqualTo(180f));
                Assert.That(placed.GateBlowScale, Is.Zero);
                Assert.That(placed.GateWeaponScale, Is.Zero);
                Assert.That(placed.HallSurges + placed.ExtraElites, Is.Zero);
                Assert.That(placed.ClimbScaled, Is.True);
                int boss = System.Array.IndexOf(placed.Kinds, RoomKind.Boss);
                int elite = System.Array.IndexOf(placed.Kinds, RoomKind.Elite);
                Assert.That(placed.Rooms[boss][0][0], Is.SameAs(DescentSimulation.Warden), "the Warden stands in");
                Assert.That(placed.Rooms[boss][0].Skip(1), Is.EqualTo(three.Rooms[boss][0].Skip(1)), "the escort kept");
                Assert.That(placed.Rooms[elite][0][0], Is.SameAs(DescentSimulation.CinderBloom), "the Gardens' elite");
                Assert.That(three.Rooms[boss][0][0], Is.SameAs(DescentSimulation.RootmotherMyrr), "floor 3 keeps Myrr");
            }
            // Their tiers are ClimbScaling's by the floor's number.
            Assert.That(ClimbScaling.Health(choir.FloorNumber), Is.EqualTo(2.744f).Within(1e-4f));
            Assert.That(ClimbScaling.Boss(choir.FloorNumber), Is.EqualTo(1.3225f).Within(1e-5f));
            Assert.That(ClimbScaling.Health(observatory.FloorNumber), Is.EqualTo(3.8416f).Within(1e-4f));
            Assert.That(ClimbScaling.Boss(observatory.FloorNumber), Is.EqualTo(1.520875f).Within(1e-5f));

            // The finale as floor 6, as authored (not climb-scaled), the climb's last.
            DescentSimulation.FoundryFloor finale = chain[5];
            Assert.That(finale.Kinds, Is.EqualTo(new[] { RoomKind.Swarm }));
            Assert.That(finale.Layout, Is.Null, "back on the court");
            Assert.That(finale.ClimbScaled, Is.False);
            Assert.That(finale.EnemyHealthMultiplier, Is.EqualTo(three.Next.EnemyHealthMultiplier));
            Assert.That(finale.EnemyDamageMultiplier, Is.EqualTo(three.Next.EnemyDamageMultiplier));
            Assert.That(finale.Next, Is.Null);

            // Raised: x1.96 on its authored health and damage (two floors of ClimbScaling.Growth).
            DescentSimulation.FoundryFloor raised = DescentSimulation.NewFloorsPlacedOf(shipped, Placed(raised: true));
            while (raised.Next != null)
                raised = raised.Next;
            Assert.That(raised.FloorNumber, Is.EqualTo(DescentSimulation.PlacedFinaleFloor));
            Assert.That(raised.EnemyHealthMultiplier, Is.EqualTo(ClimbScaling.Raised(three.Next.EnemyHealthMultiplier, 2)));
            Assert.That(raised.EnemyDamageMultiplier, Is.EqualTo(ClimbScaling.Raised(three.Next.EnemyDamageMultiplier, 2)));
            Assert.That(raised.EnemyHealthMultiplier / three.Next.EnemyHealthMultiplier, Is.EqualTo(1.96f).Within(1e-5f));

            // The research shares replace the fitted ones.
            DescentSimulation.FoundryLevers fit = Placed();
            fit.NewFloorsChoirShare = 4f;
            fit.NewFloorsObservatoryShare = 3f;
            DescentSimulation.FoundryFloor four = DescentSimulation.NewFloorsPlacedOf(shipped, fit).Next.Next.Next;
            Assert.That(four.GateHealthShare, Is.EqualTo(4f));
            Assert.That(four.Next.GateHealthShare, Is.EqualTo(3f));
        }

        [Test]
        public void ThePlacementRefusesM2sFloorOneLeverAndAChainWithoutTheGardens()
        {
            DescentSimulation.FoundryLevers both = DescentSimulation.NewFloorLevers(Placed(), DescentSimulation.NewFloor.Choir);
            Assert.Throws<System.NotSupportedException>(() =>
                DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryFloorOne(), both));
            Assert.Throws<System.NotSupportedException>(() =>
                DescentSimulation.NewFloorsPlacedOf(DescentSimulation.FoundryTwoFloorClimb(), Placed()));
        }

        [Test]
        public void TheSixStageClimbPlaysItsFloorsInOrderAndChangesNothingAboveFloorFour()
        {
            DescentSimulation.FoundryHero hero = DescentSimulation.CinderArcanist();
            int reachedFive = 0, reachedFinale = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var lines = new List<string>();
                DescentSimulation.FoundryLevers on = Placed();
                DescentSimulation.FoundryLevers off = new DescentSimulation.FoundryLevers { Cohort = AutopilotCohort.Careful, Floors = DescentSimulation.FinaleFloor };
                var placed = Floors(DescentSimulation.RunFoundry(hero, seed, on, trace: lines.Add));
                var shipped = Floors(DescentSimulation.RunFoundry(hero, seed, off));
                string where = "seed " + seed;

                // Floors 1-3 play exactly as shipped: the placement changes nothing above floor 4.
                for (int i = 0; i < 3 && i < shipped.Count; i++)
                {
                    Assert.That(placed[i].Floor, Is.EqualTo(i + 1), where);
                    Assert.That(placed[i].Outcome, Is.EqualTo(shipped[i].Outcome), where);
                    Assert.That(placed[i].FloorSeconds, Is.EqualTo(shipped[i].FloorSeconds), where);
                    Assert.That(placed[i].HeroHealth, Is.EqualTo(shipped[i].HeroHealth), where);
                    Assert.That(placed[i].Level, Is.EqualTo(shipped[i].Level), where);
                    Assert.That(placed[i].NewFloorKey, Is.Null, where);
                }
                // Floors in order, each on its own; a floor below one not cleared is never played.
                for (int i = 0; i < placed.Count; i++)
                {
                    Assert.That(placed[i].Floor, Is.EqualTo(i + 1), where);
                    if (i + 1 < placed.Count)
                        Assert.That(placed[i].Outcome, Is.EqualTo(DescentSimulation.FoundryOutcome.Cleared), where);
                }
                Assert.That(placed.Count, Is.LessThanOrEqualTo(DescentSimulation.PlacedFinaleFloor), where);
                if (placed.Count >= 4)
                {
                    // Floor 4: the Choir, its bell on its own clock, the stand-in at its gate.
                    DescentSimulation.FoundryResult four = placed[3];
                    Assert.That(four.NewFloorKey, Is.EqualTo(ChoirOfGearsLayout.Key), where);
                    Assert.That(four.BellTolls, Is.GreaterThan(0), where);
                    Assert.That(four.AshTides, Is.Zero, where);
                    Assert.That(four.Eruptions, Is.Zero, "no pit on the Choir");
                    Assert.That(lines.Any(l => l.Contains(" floor_descend floor=4 ")), Is.True, where);
                    Assert.That(lines.Any(l => l.Contains(" floor_map layout=" + ChoirOfGearsLayout.Key + " ")), Is.True, where);
                }
                if (placed.Count >= 5)
                {
                    reachedFive++;
                    // Floor 5: the Observatory, the ash and no bell - the Choir's rule ended with its floor.
                    DescentSimulation.FoundryResult five = placed[4];
                    Assert.That(five.NewFloorKey, Is.EqualTo("observatory"), where);
                    Assert.That(five.AshTides, Is.GreaterThan(0), where);
                    Assert.That(five.BellTolls, Is.Zero, where);
                    if (placed[3].Outcome == DescentSimulation.FoundryOutcome.Cleared)
                        Assert.That(placed[3].WardenSeconds, Is.GreaterThan(0f), "the stand-in fell at floor 4's gate");
                }
                if (placed.Count == DescentSimulation.PlacedFinaleFloor)
                {
                    reachedFinale++;
                    // The finale as floor 6, back on the court, no rule.
                    DescentSimulation.FoundryResult finale = placed[5];
                    Assert.That(finale.NewFloorKey, Is.Null, where);
                    Assert.That(finale.BellTolls + finale.AshTides, Is.Zero, where);
                    Assert.That(finale.SwarmEntryLevel, Is.GreaterThanOrEqualTo(placed[4].Level), where);
                    Assert.That(placed[4].WardenSeconds, Is.GreaterThan(0f), "the stand-in fell at floor 5's gate");
                }
            }
            // The careful Ilya clears the shipped climb on 199 of 200 seeds: the placed floors are reached on most of these.
            Assert.That(reachedFive, Is.GreaterThan(0), "some careful run reached floor 5");
            Assert.That(reachedFinale, Is.GreaterThan(0), "some careful run reached the finale");
        }

        [Test]
        public void TheSameSixStageRunEveryTime()
        {
            DescentSimulation.FoundryLevers levers = Placed(cohort: AutopilotCohort.Clumsy);
            levers.Realism = PilotRealism.Typical();
            var a = Floors(DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 5, levers));
            var b = Floors(DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 5, levers));
            Assert.That(b.Count, Is.EqualTo(a.Count));
            for (int i = 0; i < a.Count; i++)
            {
                Assert.That(b[i].Outcome, Is.EqualTo(a[i].Outcome));
                Assert.That(b[i].FloorSeconds, Is.EqualTo(a[i].FloorSeconds));
                Assert.That(b[i].HeroHealth, Is.EqualTo(a[i].HeroHealth));
                Assert.That(b[i].BellTolls, Is.EqualTo(a[i].BellTolls));
                Assert.That(b[i].AshTicks, Is.EqualTo(a[i].AshTicks));
            }
        }
    }
}
