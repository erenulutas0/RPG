using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B5: the open floor in the foundry simulation (DescentSimulation.OpenMap.cs) and its pilot (OpenMapPilot).
    // Off by default and then nothing moves; on, floor 1 plays the open map's phase, the same way every time, and the stair
    // swaps it for today's court, its Forge and its Warden, with floors 2-3 on the hall route as before. The simulation's
    // numbers are the shared rules' (the scene values: OpenPhaseRule through OpenPhaseLevers, the jump's JumpRule, the
    // pilot's own, the layout's draw); the jump flies the open map (HeroJump with a map: off the lip into the chest's pocket,
    // an edge stop that keeps the charge, never up a level); each cohort goes for its objective, leaves by the Bell or the
    // key, and takes the lip's shortcut where it saves walk; the exploit pilots keep their posts.
    public sealed class OpenMapSimulationTests
    {
        private const float Step = 1f / 60f;

        private static OpenMapSite Site(OpenMap map, OpenMapSiteKind kind, int ordinal)
        {
            int index = map.SiteIndex(kind, ordinal);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), kind + " " + ordinal);
            return map.Sites[index];
        }

        private static void Owner(OpenMap map, float x, float y, out float fx, out float fy) =>
            OpenMapLayout.ToFloor(map, x, y, out fx, out fy);

        private static DescentSimulation.FoundryLevers Open(string layout, int floors = 1, PilotRealism realism = null,
            AutopilotCohort cohort = null)
        {
            DescentSimulation.FoundryLevers levers = DescentSimulation.OpenFloorLevers(new DescentSimulation.FoundryLevers(), layout);
            levers.Floors = floors;
            levers.Realism = realism;
            levers.Cohort = cohort ?? AutopilotCohort.Careful;
            return levers;
        }

        // ---- The lever ------------------------------------------------------------------------------------------------

        [Test]
        public void WithoutTheLeverAFloorIsTheShippedFloor()
        {
            Assert.That(new DescentSimulation.FoundryLevers().OpenFloor, Is.False, "off by default");
            DescentSimulation.FoundryResult shipped = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11);
            var off = new DescentSimulation.FoundryLevers { OpenFloor = false };
            DescentSimulation.FoundryResult again = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11, off);
            Assert.That(again.FloorSeconds, Is.EqualTo(shipped.FloorSeconds));
            Assert.That(again.Level, Is.EqualTo(shipped.Level));
            Assert.That(again.HeroHealth, Is.EqualTo(shipped.HeroHealth));
            Assert.That(again.LevelAtGate, Is.EqualTo(shipped.LevelAtGate));
            Assert.That(again.PicksAtGate, Is.EqualTo(shipped.PicksAtGate));
            Assert.That(again.OpenSeconds, Is.EqualTo(-1f), "no phase played");
            Assert.That(again.OpenLayout, Is.Null);
            Assert.That(again.Jumps + again.JumpEdgeStops + again.JumpRefusals, Is.EqualTo(0));
            Assert.That(again.Kinds.Length, Is.EqualTo(7), "the halls, the forge, two elites and the gate");
            Assert.That(shipped.PicksAtGate, Is.EqualTo(shipped.LevelAtGate + shipped.BonusAtGate), "picks: the level's and the bonus ones");
        }

        [Test]
        public void TheOpenFloorPlaysTheSameWayEveryTime()
        {
            DescentSimulation.FoundryResult first = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11, Open("A"));
            DescentSimulation.FoundryResult second = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11, Open("A"));
            Assert.That(second.FloorSeconds, Is.EqualTo(first.FloorSeconds));
            Assert.That(second.OpenSeconds, Is.EqualTo(first.OpenSeconds));
            Assert.That(second.AnvilsCaptured, Is.EqualTo(first.AnvilsCaptured));
            Assert.That(second.OpenExperience, Is.EqualTo(first.OpenExperience));
            Assert.That(second.Level, Is.EqualTo(first.Level));

            Assert.That(first.OpenLayout, Is.EqualTo("A"));
            Assert.That(first.OpenSeconds, Is.GreaterThan(0f), "the stair was held");
            Assert.That(first.KeyUsed || first.BellRung, Is.True, "by the key or after the Bell");
            Assert.That(first.AnvilsCaptured, Is.InRange(1, 4));
            Assert.That(first.OpenExperience, Is.GreaterThan(0));
            Assert.That(first.OpenXpHorde, Is.GreaterThan(0), "the horde paid in the phase");
            // After the swap the floor is the Forge, the Captain's post and the boss's room (docs/65 7.6), on the same floor
            // clock.
            Assert.That(first.Kinds, Is.EqualTo(new[] { RoomKind.Forge, RoomKind.Elite, RoomKind.Boss }));
            Assert.That(first.FloorSeconds, Is.GreaterThan(first.OpenSeconds));
            Assert.That(first.LevelAtGate, Is.GreaterThanOrEqualTo(0), "the Warden walked out");
            // One floor clock: the horde's ran through the phase, stood still in the Forge, as it does today, and ran on
            // through the walk to the Captain's post and its fight.
            Assert.That(first.WalkSeconds[1] + first.RoomSeconds[1], Is.GreaterThan(0f));
            Assert.That(first.ClockAtGate, Is.EqualTo(first.OpenSeconds + first.RoomSeconds[1]).Within(Step * 1.5f),
                "the floor's clock ran through the phase and the Captain's post");
            Assert.That(first.PicksAtGate, Is.GreaterThanOrEqualTo(first.LevelAtGate + first.AnvilsCaptured));
        }

        [Test]
        public void TheSwapLeadsToTheForgeTheCaptainsPostThenTheWardenAtTheCourtsOrigin()
        {
            var lines = new List<string>();
            DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 3, Open("B"),
                trace: lines.Add);
            Assert.That(run.OpenLayout, Is.EqualTo("B"));
            int Index(string start) => lines.FindIndex(l => l.Split(' ').Skip(1).FirstOrDefault() == start);
            int begun = Index("open_start"), held = Index("stair_held"), swap = Index("swap"), forge = Index("forge_opened"),
                boss = Index("boss_start");
            Assert.That(begun, Is.GreaterThanOrEqualTo(0));
            Assert.That(held, Is.GreaterThan(begun));
            Assert.That(swap, Is.GreaterThan(held));
            int elite = lines.FindIndex(l => l.Contains("room_start room=2 kind=Elite"));
            int reached = lines.FindIndex(elite + 1, l => l.Split(' ').Skip(1).FirstOrDefault() == "hall_reached");
            Assert.That(forge, Is.GreaterThan(swap), "the Forge first");
            Assert.That(elite, Is.GreaterThan(forge), "then the Captain's post (docs/65 7.6)...");
            Assert.That(reached, Is.GreaterThan(elite), "...reached at its district...");
            Assert.That(boss, Is.GreaterThan(reached), "then the Warden");
            Assert.That(lines[swap], Does.Contain("swap x=0 y=0 rooms=Forge+Elite+Boss"), "the court's origin, three rooms");
            Assert.That(run.Kinds, Is.EqualTo(new[] { RoomKind.Forge, RoomKind.Elite, RoomKind.Boss }));
            Assert.That(run.WalkSeconds[1], Is.GreaterThan(0f), "the hero walks from the court's origin to the post's district");
            Assert.That(run.Kills.Count(k => k.Kind == DescentSimulation.Captain.Name && !k.Horde && k.At > run.OpenSeconds),
                Is.EqualTo(1), "the post's own Captain falls after the swap, as today's floor 1 fields it");
            Assert.That(lines.Take(swap).Any(l => l.Contains("room_start") || l.Contains("hall_reached")), Is.False,
                "no hall is played on the open floor");
            Assert.That(lines.Any(l => l.Contains("altar_taken") && lines.IndexOf(l) < swap), Is.False,
                "the court's altars take no one on the open map");
            Assert.That(lines.Any(l => l.Contains("pit_eruption") && lines.IndexOf(l) < swap), Is.False,
                "nor does its pit erupt there");
        }

        [Test]
        public void FloorsTwoAndThreeKeepTheHallRoute()
        {
            DescentSimulation.FoundryResult shipped = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11,
                new DescentSimulation.FoundryLevers { Floors = 3 });
            DescentSimulation.FoundryResult open = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11, Open("C", 3));
            Assert.That(shipped.NextFloor, Is.Not.Null);
            Assert.That(open.NextFloor, Is.Not.Null, "the open floor cleared, its checkpoint led on");
            Assert.That(open.NextFloor.Kinds, Is.EqualTo(shipped.NextFloor.Kinds), "floor 2's rooms as authored");
            Assert.That(open.NextFloor.OpenLayout, Is.Null, "no open phase below floor 1");
            Assert.That(open.NextFloor.OpenSeconds, Is.EqualTo(-1f));
            if (open.NextFloor.NextFloor != null && shipped.NextFloor.NextFloor != null)
                Assert.That(open.NextFloor.NextFloor.Kinds, Is.EqualTo(shipped.NextFloor.NextFloor.Kinds));
        }

        [Test]
        public void TheSeedPicksALayoutAndEveryLayoutPlays()
        {
            var keys = Enumerable.Range(1, 60).Select(s => OpenMapLayouts.ForSeed(s).Key).ToList();
            Assert.That(keys.Distinct().OrderBy(k => k), Is.EqualTo(new[] { "A", "B", "C" }), "every layout drawn over 60 seeds");
            Assert.That(OpenMapLayouts.ForSeed(17), Is.SameAs(OpenMapLayouts.ForSeed(17)), "one draw a seed");
            DescentSimulation.FoundryResult seeded = DescentSimulation.RunFoundry(DescentSimulation.CinderArcanist(), 5, Open(null));
            Assert.That(seeded.OpenLayout, Is.EqualTo(OpenMapLayouts.ForSeed(5).Key), "the seed's own");
            Assert.That(seeded.OpenSeconds > 0f || seeded.Outcome == DescentSimulation.FoundryOutcome.Died, Is.True);
        }

        // ---- The scene values: the simulation reads the shared rules -------------------------------------------------

        [Test]
        public void TheSimulationsNumbersAreTheRules()
        {
            DescentSimulation.FoundryLevers levers = DescentSimulation.OpenFloorLevers(new DescentSimulation.FoundryLevers());
            Assert.That(levers.OpenFloor, Is.True);
            Assert.That(levers.OpenFloorLayout, Is.Null, "the seed's layout");
            Assert.That(levers.GateNotBeforeSeconds, Is.EqualTo(OpenPhaseRule.GateNotBeforeSeconds), "no gate hold after the swap");
            var rule = new OpenPhaseLevers();
            foreach (FieldInfo field in typeof(OpenPhaseLevers).GetFields(BindingFlags.Public | BindingFlags.Instance))
                Assert.That(field.GetValue(levers.OpenFloorPhase), Is.EqualTo(field.GetValue(rule)), "OpenPhaseLevers." + field.Name);
            // docs/65 B6b's fit (7.6): with the Captain's post after the Forge the phase's horde pays the shipped horde's own
            // share again (B6's was 0.3).
            Assert.That(OpenPhaseRule.HordeExperienceShare, Is.EqualTo(HordeRule.ExperienceShare), "B6b's fit, the shipped horde's");
            // The pilot reads P0a's shared numbers where it keeps them.
            Assert.That(OpenMapPilot.NoticeShare, Is.EqualTo(OutworksPilot.NoticeShare));
            Assert.That(OpenMapPilot.KeeperHuntReach, Is.EqualTo(OutworksPilot.KeeperHuntReach));
            Assert.That(OpenMapPilot.PadStop, Is.EqualTo(OutworksPilot.PadStop));
            Assert.That(OpenMapPilot.StairStop, Is.LessThan(OpenPhaseRule.StairRadius));
            Assert.That(OpenMapPilot.ChestStop, Is.LessThan(OpenPhaseRule.ChestReach));
            Assert.That(OpenMapPilot.CacheStop, Is.LessThan(OpenPhaseRule.CrateRadius));
            Assert.That(OpenMapPilot.ChallengeStop, Is.LessThan(OpenPhaseRule.ChallengeRadius));
            Assert.That(OpenMapPilot.TakeOffRise - HeroMotion.EdgeMargin, Is.InRange(0f, JumpRule.Range - 2f * HeroMotion.EdgeMargin - 1f),
                "the take-off inside the 0.2 band a straight jump lands from");
            // The jump the simulation flies is the probe's.
            var jump = new HeroJump();
            Assert.That(jump.Charges, Is.EqualTo(JumpRule.Charges));
            Assert.That(jump.RechargeSeconds, Is.EqualTo(JumpRule.RechargeSeconds));
            // The draws: each its own purpose.
            var purposes = new[]
            {
                DescentSimulation.OpenNoticePurpose, DescentSimulation.OpenJumpPurpose, DescentSimulation.OutworksNoticePurpose,
                PilotDice.Purpose, OpenMapLayouts.RandomPurpose, HordeRule.RandomPurpose, Cryptforge.Progression.RunRandom.Loot
            };
            Assert.That(purposes.Distinct().Count(), Is.EqualTo(purposes.Length));
            Assert.That(OpenMapLayouts.RandomPurpose, Is.GreaterThan(Cryptforge.Progression.RunRandom.Loot), "past RunRandom's own");
        }

        // ---- The jump on the open map ---------------------------------------------------------------------------------

        [Test]
        public void TheJumpDropsOffTheLipIntoTheChestsPocket()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
                Assert.That(new OpenMapPilot(new OpenPhase(layout.Build()), OpenMapPilot.Of(AutopilotCohort.Careful)).Lips.Count,
                    Is.EqualTo(3), layout.Key + ": of the lip's five v cells, the three whose straight jump lands in the pocket");
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var pilot = new OpenMapPilot(new OpenPhase(map), OpenMapPilot.Of(AutopilotCohort.Careful));
            foreach (OpenMapPilot.LipJump lip in pilot.Lips)
            {
                Assert.That(map.Level(lip.TakeOffX, lip.TakeOffY), Is.EqualTo(1f), "the take-off on the ledge");
                Assert.That(map.Level(lip.LandingX, lip.LandingY), Is.EqualTo(0f), "the landing in the pocket below");
                Assert.That(HeroJump.WouldLand(map, lip.TakeOffX, lip.TakeOffY, lip.HeadingX, lip.HeadingY, out float lx, out float ly), Is.True);
                Assert.That(lx == lip.LandingX && ly == lip.LandingY, Is.True, "the query aims where the launch does");
            }
            OpenMapPilot.LipJump post = pilot.Lips[pilot.Lips.Count / 2];

            // From the take-off: a jump that spends its charge and lands where WouldLand said.
            var motion = new HeroMotion(3.5f);
            motion.Carry(post.TakeOffX, post.TakeOffY);
            var jump = new HeroJump();
            Assert.That(jump.TryLaunch(JumpSource.DoubleTap, true, false, false, motion.X, motion.Y, true, 0f, -1f, (IFloorMap)map),
                Is.EqualTo(JumpRefusal.None));
            Assert.That(jump.IsEdgeStop, Is.False);
            Assert.That(jump.ChargesLeft, Is.EqualTo(0), "a landing jump spends its charge");
            Assert.That(jump.TryLaunch(JumpSource.DoubleTap, true, false, false, motion.X, motion.Y, true, 0f, -1f, (IFloorMap)map),
                Is.EqualTo(JumpRefusal.Airborne));
            for (int frame = 0; frame < 60 && jump.IsAirborne; frame++)
                jump.Move(motion, 0f, 0f, Step, (IFloorMap)map);
            Assert.That(jump.IsAirborne, Is.False);
            Assert.That(motion.X, Is.EqualTo(post.LandingX));
            Assert.That(motion.Y, Is.EqualTo(post.LandingY));
            Assert.That(map.Contains(motion.X, motion.Y, HeroMotion.EdgeMargin), Is.True);
            for (float t = 0f; t < JumpRule.RechargeSeconds + Step; t += Step)
                jump.Tick(Step);
            Assert.That(jump.ChargesLeft, Is.EqualTo(1), "the charge back after its seconds");

            // Pressed 0.4 short of the band: an edge stop to the lip's edge that keeps the charge, and the next press lands.
            motion.Carry(post.TakeOffX, post.TakeOffY + .4f);
            Assert.That(HeroJump.WouldLand(map, motion.X, motion.Y, 0f, -1f, out _, out _), Is.False);
            jump.TryLaunch(JumpSource.DoubleTap, true, false, false, motion.X, motion.Y, true, 0f, -1f, (IFloorMap)map);
            Assert.That(jump.IsEdgeStop, Is.True);
            Assert.That(jump.ChargesLeft, Is.EqualTo(1), "an edge stop spends no charge");
            for (int frame = 0; frame < 60 && jump.IsAirborne; frame++)
                jump.Move(motion, 0f, 0f, Step, (IFloorMap)map);
            Assert.That(map.Level(motion.X, motion.Y), Is.EqualTo(1f), "still on the ledge");
            Assert.That(motion.Y, Is.LessThan(post.TakeOffY + .4f));
            Assert.That(HeroJump.WouldLand(map, motion.X, motion.Y, 0f, -1f, out _, out float edgeLandingY), Is.True,
                "from the lip's edge the jump lands");
            Assert.That(map.Level(motion.X, edgeLandingY), Is.EqualTo(0f));

            // Up the screen from the pocket: the jump never climbs to the ledge.
            Assert.That(HeroJump.WouldLand(map, post.LandingX, post.LandingY, 0f, 1f, out _, out _), Is.False);
            int jumps = jump.Jumps;
            Assert.That(HeroJump.WouldLand(map, post.TakeOffX, post.TakeOffY, 0f, -1f, out _, out _), Is.True);
            Assert.That(jump.Jumps, Is.EqualTo(jumps), "the query changes nothing");
        }

        // ---- The pilot ------------------------------------------------------------------------------------------------

        [Test]
        public void EachCohortGoesForItsObjective()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            map.Nav.PrepareSiteFields();
            var phase = new OpenPhase(map);
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            int node = map.EntryNode(e.X, e.Y);
            int Nearest(params OpenMapSiteKind[] kinds)
            {
                int best = -1, bestCost = OpenMapField.Unreached;
                for (int s = 0; s < map.Sites.Count; s++)
                {
                    if (!kinds.Contains(map.Sites[s].Kind))
                        continue;
                    int cost = map.Nav.SiteField(s)[node];
                    if (cost < bestCost)
                    {
                        best = s;
                        bestCost = cost;
                    }
                }
                return best;
            }

            OpenMapPilot.Objective Choose(AutopilotCohort cohort, out int site) =>
                new OpenMapPilot(phase, OpenMapPilot.Of(cohort)).Choose(e.X, e.Y, 3.5f, false, 0f, 0f, out _, out _, out _, out site);

            var anvilOrChest = new[] { OpenMapPilot.Objective.Anvil, OpenMapPilot.Objective.Chest };
            Assert.That(anvilOrChest, Does.Contain(Choose(AutopilotCohort.FirstCard, out int firstCard)));
            Assert.That(firstCard, Is.EqualTo(Nearest(OpenMapSiteKind.Anvil, OpenMapSiteKind.Chest)), "first-card: the nearest anvil or chest");
            Assert.That(anvilOrChest, Does.Contain(Choose(AutopilotCohort.Standing, out int standing)));
            Assert.That(standing, Is.EqualTo(firstCard), "standing: the nearest it can finish, at the start the same");
            Assert.That(Choose(AutopilotCohort.Clumsy, out int clumsy), Is.Not.EqualTo(OpenMapPilot.Objective.None));
            Assert.That(clumsy, Is.EqualTo(Nearest(OpenMapSiteKind.Anvil, OpenMapSiteKind.Chest, OpenMapSiteKind.Crate, OpenMapSiteKind.Secret)),
                "clumsy wanders to the nearest thing, a crate too");
            Assert.That(new[] { OpenMapPilot.Objective.Anvil, OpenMapPilot.Objective.Chest, OpenMapPilot.Objective.Cache,
                OpenMapPilot.Objective.Challenge }, Does.Contain(Choose(AutopilotCohort.Careful, out int careful)));
            Assert.That(careful, Is.GreaterThanOrEqualTo(0));
            Assert.That(Choose(AutopilotCohort.AutoFarmer, out _), Is.EqualTo(OpenMapPilot.Objective.None), "the auto-farmer stands");

            // Ten seconds before the Bell the careful and standing pilots take only what they can finish: from the entry,
            // no anvil (a walk and 5 s) but one within a few units.
            phase.Step(OpenPhaseRule.BellSeconds - 10f, e.X - 30f, e.Y);
            var late = new OpenMapPilot(phase, OpenMapPilot.Of(AutopilotCohort.Careful));
            int afforded = late.Best(e.X, e.Y, 3.5f, out _, out _);
            if (afforded >= 0)
                Assert.That(OpenMapPilot.Seconds(late.WalkCost(afforded, e.X, e.Y), 3.5f), Is.LessThan(10f));
            var hasty = new OpenMapPilot(phase, OpenMapPilot.Of(AutopilotCohort.FirstCard));
            Assert.That(hasty.Best(e.X, e.Y, 3.5f, out _, out _), Is.EqualTo(firstCard), "first-card ignores the clock");
        }

        [Test]
        public void EveryPilotLeavesByTheBellAndByTheKeyWhenItsCohortIsDone()
        {
            OpenMap map = OpenMapLayouts.BrokenSpine.Build();
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            // The key before the Bell: first-card, clumsy and the auto-farmer go at once; careful and standing not while an
            // anvil they would take is left.
            var keyed = new OpenPhase(map);
            keyed.Step(OpenPhaseRule.KeeperSeconds, e.X, e.Y);
            keyed.KeeperArrived(keyed.KeeperStart(e.X, e.Y));
            keyed.KeeperFell();
            Assert.That(keyed.KeyHeld && !keyed.BellRung, Is.True);
            foreach (AutopilotCohort cohort in new[] { AutopilotCohort.FirstCard, AutopilotCohort.Clumsy, AutopilotCohort.AutoFarmer })
                Assert.That(new OpenMapPilot(keyed, OpenMapPilot.Of(cohort)).Leaving(e.X, e.Y, 3.5f), Is.True, cohort.Name);
            Assert.That(new OpenMapPilot(keyed, OpenMapPilot.Of(AutopilotCohort.Careful)).Leaving(e.X, e.Y, 3.5f), Is.False,
                "careful finishes its anvils first");
            // The Bell: every cohort leaves; the camper stays its CampSeconds.
            var rung = new OpenPhase(OpenMapLayouts.BrokenSpine.Build());
            rung.Step(OpenPhaseRule.BellSeconds, e.X, e.Y);
            Assert.That(rung.BellRung, Is.True);
            foreach (AutopilotCohort cohort in AutopilotCohort.Cohorts)
                Assert.That(new OpenMapPilot(rung, OpenMapPilot.Of(cohort)).Leaving(e.X, e.Y, 3.5f), Is.True, cohort.Name);
            var camper = new OpenMapPilot(rung, OpenMapPilot.Of(AutopilotCohort.Careful), OpenMapPilot.Exploit.Camper);
            Assert.That(camper.Leaving(e.X, e.Y, 3.5f), Is.False);
            rung.Step(OpenMapPilot.CampSeconds, e.X, e.Y);
            Assert.That(camper.Leaving(e.X, e.Y, 3.5f), Is.True, "the camper's stay is over");
            // Before the Bell and the key nobody leaves.
            var fresh = new OpenPhase(OpenMapLayouts.BrokenSpine.Build());
            foreach (AutopilotCohort cohort in AutopilotCohort.Cohorts)
                Assert.That(new OpenMapPilot(fresh, OpenMapPilot.Of(cohort)).Leaving(e.X, e.Y, 3.5f), Is.False, cohort.Name);
        }

        [Test]
        public void TheLipsShortcutIsTakenWhereItSavesWalk()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            map.Nav.PrepareSiteFields();
            var pilot = new OpenMapPilot(new OpenPhase(map), OpenMapPilot.Of(AutopilotCohort.Careful));
            int chest = map.SiteIndex(OpenMapSiteKind.Chest, 1);
            // On the ledge above the chest's pocket (the owner's (5; 33), level 1): the walk round by the ramp is long.
            Owner(map, 5f, 33f, out float x, out float y);
            Assert.That(map.Level(x, y), Is.EqualTo(1f));
            float gx = map.Sites[chest].X, gy = map.Sites[chest].Y, stop = OpenMapPilot.ChestStop;
            OpenMapPilot.Way way = pilot.Route(x, y, chest, true, ref gx, ref gy, ref stop, out OpenMapPilot.LipJump lip);
            Assert.That(way, Is.EqualTo(OpenMapPilot.Way.Shortcut));
            Assert.That(lip, Is.Not.Null);
            Assert.That(gx == lip.TakeOffX && gy == lip.TakeOffY && stop == OpenMapPilot.TakeOffStop, Is.True, "the goal: the take-off");
            int walk = pilot.WalkCost(chest, x, y);
            int jumped = lip.Field[map.EntryNode(x, y)] + (int)(JumpRule.Range * OpenMapField.Unit + .5f) +
                         map.Nav.SiteField(chest)[lip.LandingNode];
            Assert.That(walk - jumped, Is.GreaterThanOrEqualTo((int)(OpenMapPilot.Saving * OpenMapField.Unit)), "it saves walk");
            Assert.That(OpenMapPilot.AtTakeOff(lip, lip.TakeOffX, lip.TakeOffY), Is.True);
            Assert.That(OpenMapPilot.AtTakeOff(lip, lip.TakeOffX, lip.TakeOffY + .5f), Is.False);
            // A cohort its dice keep from the jump walks round (or by a crate beside the way).
            gx = map.Sites[chest].X;
            gy = map.Sites[chest].Y;
            Assert.That(pilot.Route(x, y, chest, false, ref gx, ref gy, ref stop, out _), Is.Not.EqualTo(OpenMapPilot.Way.Shortcut));
            // From the pocket's own level, south of it, nothing to save.
            Owner(map, 5f, 45f, out float sx, out float sy);
            Assert.That(map.Level(sx, sy), Is.EqualTo(0f));
            gx = map.Sites[chest].X;
            gy = map.Sites[chest].Y;
            Assert.That(pilot.Route(sx, sy, chest, true, ref gx, ref gy, ref stop, out _), Is.Not.EqualTo(OpenMapPilot.Way.Shortcut));
        }

        [Test]
        public void AnEscapeJumpsOutWhereItLandsWhenTheCrowdStandsOnThreeSides()
        {
            Assert.That(OpenMapPilot.Surrounded(0b0111), Is.True);
            Assert.That(OpenMapPilot.Surrounded(0b0011), Is.False);
            Assert.That(OpenMapPilot.Quadrant(1f, 1f), Is.EqualTo(0));
            Assert.That(OpenMapPilot.Quadrant(-1f, 1f), Is.EqualTo(1));
            Assert.That(OpenMapPilot.Quadrant(-1f, -1f), Is.EqualTo(2));
            Assert.That(OpenMapPilot.Quadrant(1f, -1f), Is.EqualTo(3));
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            // From the entry the way north is open ground: the push itself.
            Assert.That(OpenMapPilot.EscapeHeading(map, e.X, e.Y, 0f, 1f, out float hx, out float hy), Is.True);
            Assert.That(hx == 0f && hy == 1f, Is.True);
            // Every way it answers lands, within a quarter turn of the push: south of the entry, a wall, it turns 45 degrees.
            int answered = 0;
            for (int k = 0; k < 8; k++)
            {
                float px = (float)Math.Cos(k * Math.PI / 4), py = (float)Math.Sin(k * Math.PI / 4);
                if (!OpenMapPilot.EscapeHeading(map, e.X, e.Y, px, py, out hx, out hy))
                    continue;
                answered++;
                Assert.That(HeroJump.WouldLand(map, e.X, e.Y, hx, hy, out _, out _), Is.True);
                Assert.That(hx * px + hy * py, Is.GreaterThanOrEqualTo(-1e-5f), "never back into the crowd");
            }
            Assert.That(answered, Is.EqualTo(8), "the entry's floor answers every push");
            Assert.That(OpenMapPilot.EscapeHeading(map, e.X, e.Y, 0f, -1f, out hx, out hy), Is.True);
            Assert.That(HeroJump.WouldLand(map, e.X, e.Y, 0f, -1f, out _, out _), Is.False, "straight south is the map's wall");
            Assert.That(Math.Abs(hx), Is.EqualTo(.70710678f).Within(1e-5f), "so it turns 45 degrees");
            // Pushed into the chest's pocket's back wall, off the lip's landing: no way lands within a quarter turn.
            var pilot = new OpenMapPilot(new OpenPhase(map), OpenMapPilot.Of(AutopilotCohort.Careful));
            OpenMapPilot.LipJump lip = pilot.Lips[pilot.Lips.Count / 2];
            Assert.That(OpenMapPilot.EscapeHeading(map, lip.LandingX, lip.LandingY, 0f, 1f, out _, out _), Is.False,
                "up the ledge and sideways into the pocket's walls: none lands");
        }

        [Test]
        public void TheExploitPilotsKeepTheirPosts()
        {
            OpenMap map = OpenMapLayouts.CrossScaffold.Build();
            map.Nav.PrepareSiteFields();
            var phase = new OpenPhase(map);
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            var waiter = new OpenMapPilot(phase, OpenMapPilot.Of(AutopilotCohort.Careful), OpenMapPilot.Exploit.StairWaiter);
            Assert.That(waiter.Choose(e.X, e.Y, 3.5f, false, 0f, 0f, out float gx, out float gy, out _, out _),
                Is.EqualTo(OpenMapPilot.Objective.StairWait));
            Assert.That(gx == phase.StairX && gy == phase.StairY, Is.True, "on the stair");
            var camper = new OpenMapPilot(phase, OpenMapPilot.Of(AutopilotCohort.Careful), OpenMapPilot.Exploit.LedgeCamper);
            Assert.That(camper.Choose(e.X, e.Y, 3.5f, false, 0f, 0f, out gx, out gy, out _, out _), Is.EqualTo(OpenMapPilot.Objective.Ledge));
            OpenMapPilot.LipJump post = camper.Post(e.X, e.Y);
            Assert.That(gx == post.TakeOffX && gy == post.TakeOffY, Is.True, "at the lip's take-off");
            Assert.That(camper.Hop(post.TakeOffX, post.TakeOffY, 25), Is.True, "a follower 2.5 units off on foot");
            Assert.That(camper.Hop(post.TakeOffX, post.TakeOffY, 40), Is.False, "4 units off: not yet");
            Assert.That(camper.Hop(e.X, e.Y, 10), Is.False, "only from the post");
            var sweeper = new OpenMapPilot(phase, OpenMapPilot.Of(AutopilotCohort.Careful), OpenMapPilot.Exploit.Camper);
            Assert.That(new[] { OpenMapPilot.Objective.Anvil, OpenMapPilot.Objective.Chest, OpenMapPilot.Objective.Cache },
                Does.Contain(sweeper.Choose(e.X, e.Y, 3.5f, false, 0f, 0f, out _, out _, out _, out int site)));
            Assert.That(site, Is.GreaterThanOrEqualTo(0), "the camper sweeps first");
        }

        [Test]
        public void AnExploitPilotsRunReportsItsIncome()
        {
            DescentSimulation.FoundryLevers levers = Open("A", 1, PilotRealism.Typical());
            levers.OpenFloorExploit = OpenMapPilot.Exploit.Camper;
            DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 2, levers);
            if (run.OpenSeconds > 0f)
            {
                Assert.That(run.BellRung, Is.True, "the camper stays past the Bell");
                Assert.That(run.OpenSeconds, Is.GreaterThanOrEqualTo(OpenPhaseRule.BellSeconds + OpenMapPilot.CampSeconds), "its stay");
                Assert.That(run.OpenExperience, Is.GreaterThan(0));
                Assert.That(run.OpenUnharmedAfterBell, Is.GreaterThanOrEqualTo(0f));
            }
            else
                Assert.That(run.DeathPhase, Is.EqualTo(DescentSimulation.OpenPhaseName).Or.EqualTo(DescentSimulation.OpenBellPhaseName),
                    "a camper that never held the stair died in the phase");
        }

        // ---- docs/65 B6: the lead's three calls reach the run through OpenPhaseLevers ----------------------------------

        private static DescentSimulation.FoundryLevers With(DescentSimulation.FoundryLevers levers, Action<OpenPhaseLevers> set)
        {
            set(levers.OpenFloorPhase);
            levers.OpenFloorPhase.Check();
            return levers;
        }

        // Call (b): the careful pilot leaves by the key; the stair's top-up is granted at the swap - the phase played the same
        // to the stair, its experience the top-up more - and the Keeper's pay is the lever's.
        [Test]
        public void TheKeysExitPaysTheStairsTopUpAndTheKeepersLeverPays()
        {
            DescentSimulation.FoundryResult plain = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11,
                With(Open("A"), p => p.StairTopUpPerSecond = 0f));
            DescentSimulation.FoundryResult topped = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11,
                With(Open("A"), p => p.StairTopUpPerSecond = 8f));
            Assert.That(plain.KeyUsed && topped.KeyUsed, Is.True, "the careful pilot leaves by the key");
            Assert.That(plain.OpenXpTopUp, Is.EqualTo(0));
            Assert.That(topped.OpenSeconds, Is.EqualTo(plain.OpenSeconds), "the same phase to the stair");
            Assert.That(topped.OpenXpHorde, Is.EqualTo(plain.OpenXpHorde));
            Assert.That(topped.OpenXpTopUp, Is.EqualTo((OpenPhaseRule.BellSeconds - topped.OpenSeconds) * 8f).Within(9f),
                "8 a second of the phase left to the Bell");
            Assert.That(topped.OpenExperience, Is.EqualTo(plain.OpenExperience + topped.OpenXpTopUp), "granted with the swap");
            Assert.That(topped.LevelAtGate, Is.GreaterThan(plain.LevelAtGate), "and met at the Warden");

            DescentSimulation.FoundryResult paid = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11,
                With(Open("A"), p => p.KeeperExperienceShare = 3f * OpenPhaseRule.KeeperExperienceShare));
            DescentSimulation.FoundryResult rule = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 11, Open("A"));
            Assert.That(rule.KeeperKilled && paid.KeeperKilled, Is.True);
            Assert.That(paid.OpenXpKeeper, Is.GreaterThan(rule.OpenXpKeeper), "the Keeper pays its lever's share");
        }

        // Call (c): with the pay ending at the Bell, the camper - standing past it - is paid nothing by the swarm, where at the
        // rule's seconds the swarm pays while they run.
        [Test]
        public void AfterThePaysEndTheSwarmPaysNothing()
        {
            DescentSimulation.FoundryLevers Camper(float seconds)
            {
                DescentSimulation.FoundryLevers levers = With(Open("A"), p => p.HordePaysAfterBellSeconds = seconds);
                levers.OpenFloorExploit = OpenMapPilot.Exploit.Camper;
                return levers;
            }
            DescentSimulation.FoundryResult ended = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 2, Camper(0f));
            DescentSimulation.FoundryResult paying = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), 2, Camper(1000f));
            Assert.That(ended.BellRung && paying.BellRung, Is.True);
            Assert.That(ended.OpenXpBell, Is.EqualTo(0), "the swarm walks in unpaid");
            Assert.That(paying.OpenXpBell, Is.GreaterThan(0));
            Assert.That(ended.OpenExperience, Is.LessThan(paying.OpenExperience));
        }

        // Call (a): the open floor's Forge heals the lever's share, so a hero hurt in the phase walks into the Captain's post
        // (docs/65 7.6) and meets the Warden lower. (No top-up here: its level-ups' cards may heal too.) Seed 9, a Vanguard
        // the phase leaves at 0.71 of its health under the weapon roster; seed 11, read before the roster shipped (docs/63
        // "Shipped (2026-12-06)"), leaves the phase at 0.91 under it and no Mend reaches the Warden.
        [Test]
        public void TheOpenFloorsForgeHealsItsLeversShare()
        {
            const int seed = 9;
            var fullLines = new List<string>();
            var lightLines = new List<string>();
            DescentSimulation.FoundryResult full = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed,
                With(Open("A"), p => { p.ForgeMendFraction = .4f; p.StairTopUpPerSecond = 0f; }), trace: fullLines.Add);
            DescentSimulation.FoundryResult light = DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed,
                With(Open("A"), p => { p.ForgeMendFraction = .1f; p.StairTopUpPerSecond = 0f; }), trace: lightLines.Add);
            Assert.That(light.HealthAtStair, Is.EqualTo(full.HealthAtStair), "the same phase");
            Assert.That(full.HealthAtStair, Is.LessThan(.85f), "a hero the phase hurt");
            // The Forge's Mend as it opens, right after the swap (the level-ups the swept drops bring move the maximum between
            // the swap and the Captain's post, so the option, not a health difference, is read).
            float Mend(List<string> lines) => float.Parse(lines.First(l => l.Contains(" forge_opened")).Split(' ')
                .First(w => w.StartsWith("mend=", StringComparison.Ordinal)).Substring(5), System.Globalization.CultureInfo.InvariantCulture);
            Assert.That(Mend(fullLines), Is.EqualTo(.4f));
            Assert.That(Mend(lightLines), Is.EqualTo(.1f), "the Forge heals the lever's share, a tenth of the maximum");
            int forge = lightLines.FindIndex(l => l.Contains(" forge_opened"));
            int elite = lightLines.FindIndex(l => l.Contains("room_start room=2 kind=Elite"));
            Assert.That(elite, Is.GreaterThan(forge), "then the Captain's post (docs/65 7.6)");
            Assert.That(light.HeroHealthAtGate, Is.LessThan(full.HeroHealthAtGate), "and the hero meets the Warden lower");
        }
    }
}
