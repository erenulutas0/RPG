using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B3: the open phase's pure rules on the owner's three layouts (OpenPhaseRule, OpenPhase and its fields):
    // every number in its design range; every objective on its layout's site; the Bell (2:55 since B6) opening the stair; the
    // stair held standing still for 0.7 s and the swap to the boss room as an event; the Keeper (1:45) at the stop farthest on
    // foot, walking its stops in order, turning within 7 units on foot or when struck, giving the hunt up past the leash
    // and dropping the key; the anvils' capture and drain; the chests opened by staying 0.65 s, paid by their order; the
    // crates' and the secret's clusters on the ground; the hall-wave challenge, sealed while the Keeper stands and after
    // the Bell; the pad's leap 7 units east on the layout's data; the spawns off the screen by walk, the Bell's stair share
    // and the landing's grace; P0a's court unchanged by the shared bodies; and a scripted run from E to the swap. docs/65 B6:
    // the horde's pay ending after the Bell, the stair's top-up by the key, the open floor's Forge Mend and chests' heals.
    public sealed class OpenPhaseTests
    {
        private const float Step = 1f / 60f;

        // The floor point of an owner's (x; y) cell centre on a layout's map.
        private static void Owner(OpenMap map, float x, float y, out float fx, out float fy) =>
            OpenMapLayout.ToFloor(map, x, y, out fx, out fy);

        private static OpenMapSite Site(OpenMap map, OpenMapSiteKind kind, int ordinal)
        {
            int index = map.SiteIndex(kind, ordinal);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), kind + " " + ordinal);
            return map.Sites[index];
        }

        // Steps the phase with the hero standing at (x, y) for the seconds; the events of every step, or-ed.
        private static OpenPhaseEvent Stand(OpenPhase phase, float x, float y, float seconds)
        {
            OpenPhaseEvent all = OpenPhaseEvent.None;
            for (float t = 0f; t < seconds - 1e-4f; t += Step)
                all |= phase.Step(Step, x, y);
            return all;
        }

        // The frames until an event, standing at (x, y); -1 past the limit.
        private static int FramesUntil(OpenPhase phase, float x, float y, OpenPhaseEvent wanted, int limit = 3000)
        {
            for (int frame = 1; frame <= limit; frame++)
                if ((phase.Step(Step, x, y) & wanted) != 0)
                    return frame;
            return -1;
        }

        // ---- The numbers ----------------------------------------------------------------------------------------------

        [Test]
        public void EveryNumberSitsInTheDesignsSweep()
        {
            Assert.That(OpenPhaseRule.BellSeconds, Is.InRange(145f, 175f), "2:55, B6's (2:25-2:55)");
            Assert.That(OpenPhaseRule.HordeFrom, Is.InRange(20f, 35f));
            Assert.That(OpenPhaseRule.PressureFrom, Is.InRange(75f, 105f));
            Assert.That(OpenPhaseRule.KeeperSeconds, Is.InRange(75f, 105f), "1:45, B6's (1:15-1:45; the lead's call 1:30)");
            Assert.That(OpenPhaseRule.KeeperSeconds, Is.LessThanOrEqualTo(OpenPhaseRule.BellSeconds - 30f),
                "the key saves at least the last 30 s and the Bell");
            // docs/65 B6's levers, inside their sweeps.
            Assert.That(OpenPhaseRule.HordeExperienceShare, Is.InRange(.2f, .5f));
            Assert.That(OpenPhaseRule.HordePaysAfterBellSeconds, Is.InRange(0f, 20f));
            Assert.That(OpenPhaseRule.StairTopUpPerSecond, Is.InRange(0f, 15f));
            Assert.That(OpenPhaseRule.KeeperExperienceShare, Is.InRange(3f, 15f));
            Assert.That(OpenPhaseRule.ForgeMendFraction, Is.InRange(.05f, .4f));
            // docs/65 B6b's caches' gold (the owner's answer 3), inside its sweep.
            Assert.That(OpenPhaseRule.CrateGold, Is.InRange(1, 3));
            Assert.That(OpenPhaseRule.SecretGold, Is.InRange(1, 5));
            Assert.That(OpenPhaseRule.ChestHealFraction, Is.InRange(0f, ChestRule.HealFraction));
            Assert.That(OpenPhaseRule.AnvilRadius, Is.InRange(1.8f, 2.5f));
            Assert.That(OpenPhaseRule.AnvilChargeSeconds, Is.InRange(4f, 6f));
            Assert.That(OpenPhaseRule.AnvilDecayShare, Is.InRange(.35f, .65f));
            Assert.That(OpenPhaseRule.ChestOpenSeconds, Is.InRange(.4f, .9f));
            Assert.That(OpenPhaseRule.PadDwellSeconds, Is.InRange(.22f, .4f));
            Assert.That(OpenPhaseRule.PadCarry, Is.InRange(6f, 9f));
            Assert.That(OpenPhaseRule.StairHoldSeconds, Is.InRange(.5f, 1f));
            Assert.That(OpenPhaseRule.BellStairSidePercent, Is.InRange(20, 40));
            Assert.That(OpenPhaseRule.SpawnOnFloor, Is.True, "the lead's default: any off-screen floor in the band");
            Assert.That(OpenPhaseRule.ClusterScatter, Is.LessThan(OpenMap.SpawnMargin), "a drop lies on its cache's ground");
            Assert.That(OpenPhaseRule.ClusterScatter, Is.LessThan(Cryptforge.Economy.DropRule.PickupRadius), "and in the hero's reach");
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
                Assert.That(layout.Pads[0].Carry, Is.EqualTo(OpenPhaseRule.PadCarry), layout.Key + "'s pad carries the rule's 7");
            var levers = new OpenPhaseLevers();
            levers.Check();
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenPhaseLevers { StairHoldSeconds = 0f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenPhaseLevers { HordeFrom = 50f, PressureFrom = 40f }.Check());
        }

        // ---- The sites ------------------------------------------------------------------------------------------------

        [Test]
        public void EveryObjectiveStandsOnItsLayoutsSite()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMap map = layout.Build();
                var phase = new OpenPhase(map);
                Assert.That(phase.Anvils.Count, Is.EqualTo(4), layout.Key);
                for (int k = 0; k < phase.Anvils.Count; k++)
                {
                    OpenMapSite a = Site(map, OpenMapSiteKind.Anvil, k + 1);
                    Assert.That(phase.Anvils.XOf(k), Is.EqualTo(a.X));
                    Assert.That(phase.Anvils.YOf(k), Is.EqualTo(a.Y));
                    Assert.That(a.X, Is.EqualTo(map.CentreX(a.Column)), "an anvil's ring round its cell's centre");
                    Assert.That(a.Y, Is.EqualTo(map.CentreY(a.Row)));
                }
                Assert.That(phase.Anvils.Radius, Is.EqualTo(OpenPhaseRule.AnvilRadius));
                Assert.That(phase.Chests.Count, Is.EqualTo(3), layout.Key);
                for (int k = 0; k < 3; k++)
                    Assert.That(phase.Chests.XOf(k) == Site(map, OpenMapSiteKind.Chest, k + 1).X &&
                                phase.Chests.YOf(k) == Site(map, OpenMapSiteKind.Chest, k + 1).Y, Is.True, "C" + (k + 1));
                Assert.That(phase.Crates.Count, Is.EqualTo(8));
                for (int k = 0; k < 8; k++)
                    Assert.That(phase.Crates.XOf(k) == Site(map, OpenMapSiteKind.Crate, k + 1).X, Is.True, "X" + (k + 1));
                Assert.That(phase.Secret.Count, Is.EqualTo(1));
                Assert.That(phase.Secret.XOf(0), Is.EqualTo(Site(map, OpenMapSiteKind.Secret, 1).X));
                OpenMapSite w = Site(map, OpenMapSiteKind.HallWave, 1);
                Assert.That(phase.Challenge, Is.Not.Null);
                Assert.That(phase.Challenge.X == w.X && phase.Challenge.Y == w.Y, Is.True, "the challenge at W");
                OpenMapSite s = Site(map, OpenMapSiteKind.Stair, 1);
                Assert.That(phase.StairX == s.X && phase.StairY == s.Y, Is.True, "the stair at S");
                int stops = map.SiteCount(OpenMapSiteKind.KeeperStop);
                Assert.That(phase.KeeperStopCount, Is.EqualTo(stops));
                for (int k = 0; k < stops; k++)
                {
                    phase.KeeperStopSpot(k, out float kx, out float ky);
                    OpenMapSite stop = Site(map, OpenMapSiteKind.KeeperStop, k + 1);
                    Assert.That(kx == stop.X && ky == stop.Y, Is.True, "K" + (k + 1) + ", the patrol's order");
                }
                Assert.That(phase.Pads.Count, Is.EqualTo(1));
                phase.Pads.Launch(0, out float lx, out float ly);
                phase.Pads.Landing(0, out float tx, out float ty);
                OpenMapSite p = Site(map, OpenMapSiteKind.Pad, 1), landing = Site(map, OpenMapSiteKind.PadLanding, 1);
                Assert.That(lx == p.X && ly == p.Y && tx == landing.X && ty == landing.Y, Is.True, "the pad from P to its landing");
                Assert.That(tx - lx, Is.EqualTo(OpenPhaseRule.PadCarry).Within(.2f), "east, the layout's carry");
                Assert.That(phase.Pads.DwellSeconds, Is.EqualTo(OpenPhaseRule.PadDwellSeconds));
                // Every objective stands where the hero can.
                foreach (OpenMapSite site in map.Sites)
                    if (site.Kind != OpenMapSiteKind.Landmark)
                        Assert.That(map.Contains(site.X, site.Y, HeroMotion.EdgeMargin), Is.True, layout.Key + " " + site);
            }
        }

        // The widening (OpenMapLayoutFixes) touches no site: on the owner's originals the rules read the same objectives.
        [Test]
        public void TheV10WideningMovesNoObjective()
        {
            for (int i = 0; i < OpenMapLayouts.All.Count; i++)
            {
                var game = new OpenPhase(OpenMapLayouts.All[i].Build());
                var owner = new OpenPhase(OpenMapLayoutFixes.Originals[i].Build());
                for (int k = 0; k < game.Anvils.Count; k++)
                    Assert.That(game.Anvils.XOf(k) == owner.Anvils.XOf(k) && game.Anvils.YOf(k) == owner.Anvils.YOf(k), Is.True);
                for (int k = 0; k < game.Chests.Count; k++)
                    Assert.That(game.Chests.XOf(k) == owner.Chests.XOf(k) && game.Chests.YOf(k) == owner.Chests.YOf(k), Is.True);
                for (int k = 0; k < game.Crates.Count; k++)
                    Assert.That(game.Crates.XOf(k) == owner.Crates.XOf(k) && game.Crates.YOf(k) == owner.Crates.YOf(k), Is.True);
                Assert.That(game.StairX == owner.StairX && game.Challenge.X == owner.Challenge.X, Is.True);
                for (int k = 0; k < game.KeeperStopCount; k++)
                {
                    game.KeeperStopSpot(k, out float gx, out float gy);
                    owner.KeeperStopSpot(k, out float ox, out float oy);
                    Assert.That(gx == ox && gy == oy, Is.True);
                }
            }
        }

        // ---- The clock, the Bell and the stair --------------------------------------------------------------------------

        [Test]
        public void TheBellRingsAtItsTimeAndOpensTheStairForEveryone()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var phase = new OpenPhase(map);
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            Assert.That(phase.HordeState, Is.EqualTo(HordeState.Ramp));
            Assert.That(phase.StairOpen, Is.False);
            int frames = FramesUntil(phase, e.X, e.Y, OpenPhaseEvent.BellRang, 12000);
            Assert.That(frames * Step, Is.EqualTo(OpenPhaseRule.BellSeconds).Within(Step * 1.5f));
            Assert.That(phase.Frame & OpenPhaseEvent.StairOpened, Is.EqualTo(OpenPhaseEvent.StairOpened), "the stair's light");
            Assert.That(phase.BellRung && phase.StairOpen && !phase.KeyHeld, Is.True);
            Assert.That(phase.BellAt, Is.EqualTo(phase.Seconds));
            Assert.That(Stand(phase, e.X, e.Y, 1f) & (OpenPhaseEvent.BellRang | OpenPhaseEvent.StairOpened), Is.EqualTo(OpenPhaseEvent.None),
                "it rings once");
            Assert.That(phase.HordeState, Is.EqualTo(HordeState.Pressure));
            Assert.That(OpenPhaseRule.HordeStateAt(29f), Is.EqualTo(HordeState.Ramp));
            Assert.That(OpenPhaseRule.HordeStateAt(30f), Is.EqualTo(HordeState.Horde));
            Assert.That(OpenPhaseRule.HordeStateAt(89f), Is.EqualTo(HordeState.Horde));
            Assert.That(OpenPhaseRule.HordeStateAt(90f), Is.EqualTo(HordeState.Pressure));
            // A lever's Bell.
            var early = new OpenPhase(OpenMapLayouts.CraneWay.Build(), new OpenPhaseLevers { BellSeconds = 145f });
            Assert.That(FramesUntil(early, e.X, e.Y, OpenPhaseEvent.BellRang, 12000) * Step, Is.EqualTo(145f).Within(Step * 1.5f));
        }

        [Test]
        public void TheStairIsHeldStandingStillAndTheSwapToTheBossRoomIsAnEvent()
        {
            OpenMap map = OpenMapLayouts.BrokenSpine.Build();
            var phase = new OpenPhase(map);
            var swaps = new List<BossSwap>();
            phase.SwappedToBoss += swaps.Add;
            float sx = phase.StairX, sy = phase.StairY;
            // Sealed: standing on it holds nothing.
            Assert.That(Stand(phase, sx, sy, 2f) & OpenPhaseEvent.SwapToBoss, Is.EqualTo(OpenPhaseEvent.None));
            Assert.That(phase.StairHeld, Is.EqualTo(0f));
            phase.Step(OpenPhaseRule.BellSeconds, sx + 5f, sy);
            Assert.That(phase.BellRung, Is.True);
            // Moving on it, or standing off it, holds nothing.
            for (int i = 0; i < 120; i++)
                Assert.That(phase.Step(Step, sx + (i % 2) * .1f, sy) & OpenPhaseEvent.SwapToBoss, Is.EqualTo(OpenPhaseEvent.None));
            Assert.That(Stand(phase, sx + OpenPhaseRule.StairRadius + .1f, sy, 2f), Is.EqualTo(OpenPhaseEvent.None));
            // Standing still on it: the mark fills, then the swap.
            phase.Step(Step, sx + .5f, sy);
            int frames = FramesUntil(phase, sx + .5f, sy, OpenPhaseEvent.SwapToBoss);
            Assert.That(frames * Step, Is.EqualTo(OpenPhaseRule.StairHoldSeconds).Within(Step * 1.5f));
            Assert.That(phase.Left, Is.True);
            Assert.That(phase.StairShare, Is.EqualTo(1f));
            Assert.That(swaps.Count, Is.EqualTo(1), "raised once");
            BossSwap swap = phase.Swap;
            Assert.That(swaps[0].Seconds, Is.EqualTo(swap.Seconds));
            Assert.That(swap.ByKey, Is.False);
            Assert.That(swap.BellRung, Is.True);
            Assert.That(swap.BellEscapeSeconds, Is.EqualTo(phase.Seconds - phase.BellAt).Within(1e-4f));
            Assert.That(swap.Seconds, Is.EqualTo(phase.Seconds));
            Assert.That(swap.ArriveX == OpenPhaseRule.ArriveX && swap.ArriveY == OpenPhaseRule.ArriveY, Is.True);
            Assert.That(((IFloorMap)FoundryMap.Court).Contains(swap.ArriveX, swap.ArriveY, HeroMotion.EdgeMargin), Is.True,
                "the boss room's arrival is the court's floor, where every run begins");
            // docs/65 7.6: the Forge, the court's first elite room, the boss's.
            Assert.That(OpenPhaseRule.RoomsAfterCount, Is.EqualTo(3));
            Assert.That(OpenPhaseRule.RoomAfter(0), Is.EqualTo(RoomKind.Forge));
            Assert.That(OpenPhaseRule.RoomAfter(1), Is.EqualTo(RoomKind.Elite));
            Assert.That(OpenPhaseRule.RoomAfter(2), Is.EqualTo(RoomKind.Boss));
            Assert.That(OpenPhaseRule.GateNotBeforeSeconds, Is.EqualTo(0f));
            // Over: nothing more.
            float seconds = phase.Seconds;
            Assert.That(phase.Step(5f, sx, sy), Is.EqualTo(OpenPhaseEvent.None));
            Assert.That(phase.Seconds, Is.EqualTo(seconds));
            Assert.That(swaps.Count, Is.EqualTo(1));
        }

        [Test]
        public void TheKeepersKeyOpensTheStairBeforeTheBell()
        {
            OpenMap map = OpenMapLayouts.CrossScaffold.Build();
            var phase = new OpenPhase(map);
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            Assert.That(phase.Step(OpenPhaseRule.KeeperSeconds - .5f, e.X, e.Y) & OpenPhaseEvent.KeeperDue, Is.EqualTo(OpenPhaseEvent.None));
            Assert.That(phase.KeeperDue, Is.False);
            Assert.That(phase.Step(.5f, e.X, e.Y) & OpenPhaseEvent.KeeperDue, Is.EqualTo(OpenPhaseEvent.KeeperDue), "due at 1:30");
            phase.KeeperArrived(phase.KeeperStart(e.X, e.Y));
            Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Patrolling));
            Assert.That(phase.KeeperDue, Is.False);
            Assert.Throws<InvalidOperationException>(() => phase.KeeperArrived(0), "it walks on once");
            phase.KeeperFell();
            Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Fallen));
            Assert.That(phase.KeyHeld && phase.StairOpen && !phase.BellRung, Is.True, "the key opens the stair");
            Assert.That(phase.KeyAt, Is.EqualTo(phase.Seconds));
            Assert.That(phase.Step(Step, e.X, e.Y) & OpenPhaseEvent.StairOpened, Is.EqualTo(OpenPhaseEvent.StairOpened));
            phase.Step(Step, phase.StairX, phase.StairY);
            Assert.That(FramesUntil(phase, phase.StairX, phase.StairY, OpenPhaseEvent.SwapToBoss), Is.GreaterThan(0));
            Assert.That(phase.Swap.ByKey && !phase.Swap.BellRung && phase.Swap.BellEscapeSeconds < 0f, Is.True);
            Assert.That(phase.Swap.Keeper, Is.EqualTo(KeeperState.Fallen));
            Assert.That(phase.Step(OpenPhaseRule.BellSeconds, e.X, e.Y), Is.EqualTo(OpenPhaseEvent.None), "a phase left never rings");
        }

        // ---- The Keeper -------------------------------------------------------------------------------------------------

        [Test]
        public void TheKeeperWalksOnAtTheStopFarthestOnFootOutOfView()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMap map = layout.Build();
                var phase = new OpenPhase(map);
                OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
                int start = phase.KeeperStart(e.X, e.Y);
                OpenMapField hero = map.Nav.HeroField;
                phase.KeeperStopSpot(start, out float sx, out float sy);
                Assert.That(OpenMapNav.InView(e.X, e.Y, sx, sy), Is.False, layout.Key + ": out of the start's view");
                for (int k = 0; k < phase.KeeperStopCount; k++)
                {
                    phase.KeeperStopSpot(k, out float kx, out float ky);
                    if (!OpenMapNav.InView(e.X, e.Y, kx, ky))
                        Assert.That(hero[map.EntryNode(sx, sy)], Is.GreaterThanOrEqualTo(hero[map.EntryNode(kx, ky)]), layout.Key + " K" + (k + 1));
                }
            }
            // Out of view beats farther on foot: a hero at the foot of a U-shaped walk, one stop 4 units across the wall
            // (in view, 40 on foot), the other 20 up the hero's own arm (out of view, nearer on foot).
            OpenMap u = UShape(out float hx, out float hy);
            var shaped = new OpenPhase(u);
            int chosen = shaped.KeeperStart(hx, hy);
            shaped.KeeperStopSpot(chosen, out float cx, out float cy);
            Assert.That(OpenMapNav.InView(hx, hy, cx, cy), Is.False);
            shaped.KeeperStopSpot(1 - chosen, out float ax, out float ay);
            Assert.That(OpenMapNav.InView(hx, hy, ax, ay), Is.True);
            Assert.That(u.Nav.PathUnits(ax, ay, hx, hy), Is.GreaterThan(u.Nav.PathUnits(cx, cy, hx, hy)), "the one in view is farther on foot");
        }

        // A U-shaped walk: two arms three cells wide behind a wall two cells thick, joined at the far north end; the hero at
        // the west arm's south foot, K1 at the east arm's foot (5 units across the wall, in view; the whole U on foot), K2 up
        // the hero's own arm (20 units, out of view); the stair at the bend.
        private static OpenMap UShape(out float heroX, out float heroY)
        {
            const int columns = 10, rows = 30;
            var cells = new byte[columns * rows];
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    bool west = column >= 1 && column <= 3 && row >= 1;
                    bool east = column >= 6 && column <= 8 && row >= 1;
                    bool bend = row >= rows - 5 && column >= 1 && column <= 8;
                    bool walk = (west || east || bend) && row <= rows - 2;
                    cells[row * columns + column] = OpenMap.Pack(walk ? OpenMapCell.Floor : OpenMapCell.Solid, 0);
                }
            var sites = new List<OpenMapSite>
            {
                new OpenMapSite(OpenMapSiteKind.KeeperStop, 1, 7, 2, 0),
                new OpenMapSite(OpenMapSiteKind.KeeperStop, 2, 2, 22, 0),
                new OpenMapSite(OpenMapSiteKind.Stair, 1, 4, 26, 0),
            };
            var map = new OpenMap("U", columns, rows, cells, sites);
            heroX = map.CentreX(2);
            heroY = map.CentreY(2);
            return map;
        }

        [Test]
        public void TheKeeperWalksItsStopsInTheLayoutsOrder()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMap map = layout.Build();
                var phase = new OpenPhase(map);
                OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
                phase.Step(OpenPhaseRule.KeeperSeconds, e.X, e.Y);
                phase.KeeperArrived(0);
                int n = phase.KeeperStopCount;
                for (int k = 0; k < n + 1; k++)
                {
                    phase.KeeperStopSpot(k % n, out float kx, out float ky);
                    Assert.That(phase.KeeperGoal(kx, ky, e.X, e.Y, 0, Step, out float gx, out float gy), Is.True);
                    phase.KeeperStopSpot((k + 1) % n, out float nx, out float ny);
                    Assert.That(gx == nx && gy == ny, Is.True, layout.Key + ": at K" + (k % n + 1) + " it heads for K" + ((k + 1) % n + 1));
                    Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Patrolling));
                }
            }
        }

        [Test]
        public void TheKeeperTurnsWithinSevenUnitsOnFootOrWhenStruck()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            // The lip's top (5; 37) and the chest's pocket (5; 41): 4 units by the line, a ramp's walk on foot.
            Owner(map, 5f, 37f, out float topX, out float topY);
            Owner(map, 5f, 41f, out float pocketX, out float pocketY);
            Owner(map, 5f, 33f, out float terraceX, out float terraceY);
            Assert.That(map.Contains(topX, topY, HeroMotion.EdgeMargin) && map.Contains(pocketX, pocketY, HeroMotion.EdgeMargin), Is.True);
            Assert.That(map.Nav.PathUnits(topX, topY, pocketX, pocketY), Is.GreaterThan(OpenPhaseRule.KeeperAggroRadius * 1.5f));
            Assert.That(map.Nav.PathUnits(topX, topY, pocketX, pocketY), Is.LessThan(OpenPhaseRule.KeeperLeashUnits));
            var phase = new OpenPhase(map);
            phase.Step(OpenPhaseRule.KeeperSeconds, pocketX, pocketY);
            phase.KeeperArrived(1);
            Assert.That(phase.KeeperGoal(topX, topY, pocketX, pocketY, 0, Step, out _, out _), Is.True);
            Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Patrolling), "4 by the line, far on foot: it walks on");
            Assert.That(phase.KeeperGoal(topX, topY, terraceX, terraceY, 0, Step, out float gx, out float gy), Is.True);
            Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Hunting), "4 on foot: it turns");
            Assert.That(gx == terraceX && gy == terraceY, Is.True, "and heads for the hero");
            Assert.That(phase.KeeperTurns, Is.EqualTo(1));

            var struck = new OpenPhase(map);
            struck.Step(OpenPhaseRule.KeeperSeconds, pocketX, pocketY);
            struck.KeeperArrived(0);
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            phase.KeeperStopSpot(0, out float k1x, out float k1y);
            struck.KeeperGoal(k1x - 3f, k1y, e.X, e.Y, 0, Step, out _, out _);
            Assert.That(struck.Keeper, Is.EqualTo(KeeperState.Patrolling));
            struck.KeeperGoal(k1x - 3f, k1y, e.X, e.Y, 1, Step, out gx, out _);
            Assert.That(struck.Keeper, Is.EqualTo(KeeperState.Hunting), "a strike on its pack turns it, from anywhere");
            Assert.That(gx, Is.EqualTo(e.X));
        }

        [Test]
        public void AHuntingKeeperLeftBehindGivesUpAndWalksBackToItsLoop()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var phase = new OpenPhase(map);
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            phase.Step(OpenPhaseRule.KeeperSeconds, e.X, e.Y);
            phase.KeeperArrived(0);
            // Three units east of K2 (5; 31) on the level-1 road toward K1: K2 is its nearest stop on foot.
            Owner(map, 8f, 31f, out float kx, out float ky);
            phase.KeeperGoal(kx, ky, e.X, e.Y, 1, Step, out _, out _);
            Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Hunting));
            Assert.That(map.Leashed(kx, ky, e.X, e.Y), Is.True, "E is far beyond the leash on foot");
            float held = 0f;
            while (phase.Keeper == KeeperState.Hunting && held < 10f)
            {
                phase.KeeperGoal(kx, ky, e.X, e.Y, 1, .25f, out _, out _);
                held += .25f;
            }
            Assert.That(held, Is.EqualTo(OpenPhaseRule.KeeperLeashSeconds).Within(1e-4f), "after the leash's seconds");
            Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Patrolling));
            Assert.That(phase.KeeperLeashes, Is.EqualTo(1));
            Assert.That(phase.KeeperStop, Is.EqualTo(1), "back to K2, the stop nearest it on foot");
            // A strike while it is left behind holds the hunt: the leash counts from the last one.
            phase.KeeperGoal(kx, ky, e.X, e.Y, 2, .25f, out _, out _);
            Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Hunting));
            phase.KeeperGoal(kx, ky, e.X, e.Y, 2, 1.5f, out _, out _);
            phase.KeeperGoal(kx, ky, e.X, e.Y, 3, .25f, out _, out _);
            phase.KeeperGoal(kx, ky, e.X, e.Y, 3, 1.5f, out _, out _);
            Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Hunting));
            phase.KeeperGoal(kx, ky, e.X, e.Y, 3, .5f, out _, out _);
            Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Patrolling));
            Assert.That(phase.KeeperLeashes, Is.EqualTo(2));
        }

        [Test]
        public void AtTheBellAStandingKeeperWithdrawsAndALateOneNeverWalksOn()
        {
            OpenMap map = OpenMapLayouts.BrokenSpine.Build();
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            var phase = new OpenPhase(map);
            phase.Step(OpenPhaseRule.KeeperSeconds, e.X, e.Y);
            phase.KeeperArrived(phase.KeeperStart(e.X, e.Y));
            OpenPhaseEvent bell = phase.Step(OpenPhaseRule.BellSeconds, e.X, e.Y);
            Assert.That(bell & OpenPhaseEvent.KeeperWithdrew, Is.EqualTo(OpenPhaseEvent.KeeperWithdrew));
            Assert.That(phase.Keeper, Is.EqualTo(KeeperState.Withdrawn));
            phase.KeeperFell();
            Assert.That(phase.KeyHeld, Is.False, "a Keeper gone drops no key");
            Assert.That(phase.KeeperGoal(0f, 0f, e.X, e.Y, 0, Step, out _, out _), Is.False);

            var late = new OpenPhase(OpenMapLayouts.BrokenSpine.Build(), new OpenPhaseLevers { BellSeconds = 60f });
            late.Step(OpenPhaseRule.KeeperSeconds + 1f, e.X, e.Y);
            Assert.That(late.BellRung && !late.KeeperDue, Is.True);
        }

        // ---- The anvils, the chests and the caches ------------------------------------------------------------------------

        [Test]
        public void AnAnvilCapturesAfterFiveSecondsInItsRingAndDrainsOutsideIt()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var phase = new OpenPhase(map);
            float ax = phase.Anvils.XOf(0), ay = phase.Anvils.YOf(0);
            // Circling inside the ring charges.
            for (int i = 0; i < 120; i++)
            {
                float a = i * .2f;
                phase.Step(Step, ax + (float)Math.Cos(a) * 1.6f, ay + (float)Math.Sin(a) * 1.6f);
            }
            Assert.That(phase.Anvils.ChargeOf(0), Is.EqualTo(120 * Step).Within(1e-3f));
            float charged = phase.Anvils.ChargeOf(0);
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            Stand(phase, e.X, e.Y, 1f);
            Assert.That(phase.Anvils.ChargeOf(0), Is.EqualTo(charged - OpenPhaseRule.AnvilDecayShare).Within(2e-3f), "half rate outside");
            float left = OpenPhaseRule.AnvilChargeSeconds - phase.Anvils.ChargeOf(0);
            int frames = FramesUntil(phase, ax, ay, OpenPhaseEvent.AnvilCaptured);
            Assert.That(phase.FrameAnvil, Is.EqualTo(0));
            Assert.That(frames * Step, Is.EqualTo(left).Within(Step * 1.5f), "the charge it kept counts");
            Assert.That(phase.Anvils.IsCaptured(0) && phase.Anvils.Captured == 1, Is.True);
            Assert.That(Stand(phase, ax, ay, 6f) & OpenPhaseEvent.AnvilCaptured, Is.EqualTo(OpenPhaseEvent.None), "once");
            // From nothing: five seconds.
            var fresh = new OpenPhase(OpenMapLayouts.CraneWay.Build());
            Assert.That(FramesUntil(fresh, fresh.Anvils.XOf(2), fresh.Anvils.YOf(2), OpenPhaseEvent.AnvilCaptured) * Step,
                Is.EqualTo(OpenPhaseRule.AnvilChargeSeconds).Within(Step * 1.5f));
            Assert.That(fresh.FrameAnvil, Is.EqualTo(2));
            fresh.Step(Step, fresh.Anvils.XOf(2), fresh.Anvils.YOf(2));
            Assert.That(fresh.FrameAnvil, Is.EqualTo(-1), "a frame's anvil is that frame's");
            // The levers: the decay share and how many anvils play.
            var levers = new OpenPhaseLevers { AnvilDecayShare = .35f, AnvilCount = 3 };
            var swept = new OpenPhase(OpenMapLayouts.CraneWay.Build(), levers);
            Assert.That(swept.Anvils.Count, Is.EqualTo(3));
            Stand(swept, swept.Anvils.XOf(1), swept.Anvils.YOf(1), 2f);
            float before = swept.Anvils.ChargeOf(1);
            Stand(swept, e.X, e.Y, 1f);
            Assert.That(before - swept.Anvils.ChargeOf(1), Is.EqualTo(.35f).Within(2e-3f));
        }

        [Test]
        public void AChestOpensOnceTheHeroStaysWithinReachAndPaysByItsOrder()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var phase = new OpenPhase(map);
            float cx = phase.Chests.XOf(1), cy = phase.Chests.YOf(1);
            // In and out of the reach: it starts again.
            Stand(phase, cx, cy, .5f);
            Assert.That(phase.Chests.HeldShare, Is.GreaterThan(.5f));
            phase.Step(Step, cx + OpenPhaseRule.ChestReach + .2f, cy);
            Assert.That(phase.Chests.Held, Is.EqualTo(0f));
            // Walking inside the reach still counts.
            int frames = 0;
            OpenPhaseEvent events = OpenPhaseEvent.None;
            while ((events & OpenPhaseEvent.ChestOpened) == 0 && frames < 300)
            {
                float a = frames * .3f;
                events = phase.Step(Step, cx + (float)Math.Cos(a) * .5f, cy + (float)Math.Sin(a) * .5f);
                frames++;
            }
            Assert.That(frames * Step, Is.EqualTo(OpenPhaseRule.ChestOpenSeconds).Within(Step * 1.5f));
            Assert.That(phase.FrameChest, Is.EqualTo(1));
            Assert.That(phase.Chests.IsOpen(1) && phase.Chests.OrderOf(1) == 0 && phase.Chests.Opened == 1, Is.True);
            Assert.That(Stand(phase, cx, cy, 2f) & OpenPhaseEvent.ChestOpened, Is.EqualTo(OpenPhaseEvent.None), "once");
            Stand(phase, phase.Chests.XOf(2), phase.Chests.YOf(2), 1f);
            Assert.That(phase.Chests.OrderOf(2), Is.EqualTo(1));
            Assert.That(phase.Chests.OrderOf(0), Is.EqualTo(-1));
            // ChestRule's rewards by the order: the phase's first heals, its second pays gold - the halls' first two chests.
            Assert.That(OpenPhaseRule.ChestRewardFor(phase.Chests.OrderOf(1), 0, 7).Kind, Is.EqualTo(ChestRewardKind.Heal));
            Assert.That(OpenPhaseRule.ChestRewardFor(phase.Chests.OrderOf(2), 1, 7).Kind, Is.EqualTo(ChestRewardKind.Gold));
            Assert.That(OpenPhaseRule.ChestRewardFor(2, 3, 7).HoldsBook, Is.EqualTo(ChestRule.HoldsBook(3, 7)), "the run's chest ordinal draws the book");
        }

        [Test]
        public void ACrateBreaksUnderTheHerosFeetIntoAClusterOnItsGround()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMap map = layout.Build();
                var phase = new OpenPhase(map);
                CacheField crates = phase.Crates;
                Assert.That(crates.Drops * crates.Experience, Is.EqualTo(OpenPhaseRule.CrateDrops * OpenPhaseRule.CrateExperience));
                for (int k = 0; k < crates.Count; k++)
                {
                    float x = crates.XOf(k), y = crates.YOf(k);
                    float level = map.Level(x, y);
                    for (int d = 0; d < crates.Drops; d++)
                    {
                        crates.Drop(k, d, out float dx, out float dy);
                        Assert.That(map.Contains(dx, dy, 0f) && map.Level(dx, dy) == level, Is.True, layout.Key + " X" + (k + 1) + " drop " + d);
                        Assert.That(OutworksRule.Within(dx, dy, x, y, Cryptforge.Economy.DropRule.PickupRadius), Is.True);
                    }
                }
                // Walked onto, one breaks; again, nothing.
                Assert.That(phase.Step(Step, crates.XOf(3) + .3f, crates.YOf(3)) & OpenPhaseEvent.CrateBroken, Is.EqualTo(OpenPhaseEvent.CrateBroken));
                Assert.That(phase.FrameCrate, Is.EqualTo(3));
                Assert.That(phase.Step(Step, crates.XOf(3), crates.YOf(3)) & OpenPhaseEvent.CrateBroken, Is.EqualTo(OpenPhaseEvent.None));
                Assert.That(crates.IsBroken(3) && crates.Broken == 1, Is.True);
                // Beside it, out of the radius, nothing.
                Assert.That(phase.Step(Step, crates.XOf(4) + OpenPhaseRule.CrateRadius + .05f, crates.YOf(4)) & OpenPhaseEvent.CrateBroken,
                    Is.EqualTo(OpenPhaseEvent.None));
                // The secret: walked onto, its larger cluster.
                CacheField secret = phase.Secret;
                Assert.That(phase.Step(Step, secret.XOf(0), secret.YOf(0)) & OpenPhaseEvent.SecretOpened, Is.EqualTo(OpenPhaseEvent.SecretOpened));
                Assert.That(phase.Step(Step, secret.XOf(0), secret.YOf(0)) & OpenPhaseEvent.SecretOpened, Is.EqualTo(OpenPhaseEvent.None));
                Assert.That(secret.Drops * (secret.Experience + secret.Gold), Is.GreaterThan(crates.Drops * (crates.Experience + crates.Gold)));
                for (int d = 0; d < secret.Drops; d++)
                {
                    secret.Drop(0, d, out float dx, out float dy);
                    Assert.That(map.Contains(dx, dy, 0f), Is.True, layout.Key + " the secret's drop " + d);
                }
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenPhaseRule.ClusterSpot(0f, 0f, -1, out _, out _));
        }

        // ---- The hall-wave challenge --------------------------------------------------------------------------------------

        [Test]
        public void TheHallWaveStartsAfterTheHeroStaysInItsRingAndItsClearLeavesAChest()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var phase = new OpenPhase(map);
            HallChallenge challenge = phase.Challenge;
            float wx = challenge.X, wy = challenge.Y;
            // Walked through at the hero's 3.5 units a second: never.
            for (float x = wx - 3f; x <= wx + 3f; x += 3.5f * Step)
                Assert.That(phase.Step(Step, x, wy) & OpenPhaseEvent.ChallengeStarted, Is.EqualTo(OpenPhaseEvent.None));
            Assert.That(challenge.State, Is.EqualTo(ChallengeState.Ready));
            int frames = FramesUntil(phase, wx + .5f, wy, OpenPhaseEvent.ChallengeStarted);
            Assert.That(frames * Step, Is.EqualTo(OpenPhaseRule.ChallengeStartSeconds).Within(Step * 1.5f));
            Assert.That(challenge.State, Is.EqualTo(ChallengeState.Running));
            // One wave pack at a time: the Keeper waits while the challenge's wave stands.
            phase.Step(OpenPhaseRule.KeeperSeconds, wx, wy);
            Assert.That(phase.KeeperDue, Is.False);
            Assert.That(phase.ChallengeCleared(out ChallengeReward reward), Is.True);
            Assert.That(reward, Is.EqualTo(ChallengeReward.Chest));
            Assert.That(challenge.State, Is.EqualTo(ChallengeState.Cleared));
            Assert.That(phase.KeeperDue, Is.True, "cleared, the Keeper is due");
            Assert.That(phase.ChallengeChest, Is.EqualTo(3));
            Assert.That(phase.Chests.Count, Is.EqualTo(4));
            Assert.That(phase.Chests.XOf(3) == wx && phase.Chests.YOf(3) == wy, Is.True, "the reward chest at the ring");
            Assert.That(phase.ChallengeCleared(out _), Is.False, "it pays once");
            phase.KeeperArrived(phase.KeeperStart(wx, wy));
            Assert.That(FramesUntil(phase, wx, wy, OpenPhaseEvent.ChestOpened), Is.GreaterThan(0));
            Assert.That(phase.FrameChest, Is.EqualTo(3));

            // The card's lever: no chest.
            var card = new OpenPhase(OpenMapLayouts.CraneWay.Build(), new OpenPhaseLevers { ChallengeReward = ChallengeReward.Card });
            FramesUntil(card, wx, wy, OpenPhaseEvent.ChallengeStarted);
            Assert.That(card.ChallengeCleared(out reward) && reward == ChallengeReward.Card, Is.True);
            Assert.That(card.Chests.Count, Is.EqualTo(3));
        }

        [Test]
        public void TheChallengeIsSealedWhileTheKeeperStandsAndAfterTheBellWhichWithdrawsItsWave()
        {
            OpenMap map = OpenMapLayouts.CrossScaffold.Build();
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            var phase = new OpenPhase(map);
            float wx = phase.Challenge.X, wy = phase.Challenge.Y;
            phase.Step(OpenPhaseRule.KeeperSeconds, e.X, e.Y);
            Assert.That(phase.ChallengeSealed, Is.True, "the Keeper is due");
            phase.KeeperArrived(0);
            Assert.That(Stand(phase, wx, wy, 3f) & OpenPhaseEvent.ChallengeStarted, Is.EqualTo(OpenPhaseEvent.None), "sealed while it stands");
            Assert.That(phase.Challenge.Held, Is.EqualTo(0f));
            phase.KeeperFell();
            Assert.That(FramesUntil(phase, wx, wy, OpenPhaseEvent.ChallengeStarted), Is.GreaterThan(0), "the Keeper fallen, it opens");
            OpenPhaseEvent bell = phase.Step(OpenPhaseRule.BellSeconds, wx, wy);
            Assert.That(bell & OpenPhaseEvent.ChallengeWithdrew, Is.EqualTo(OpenPhaseEvent.ChallengeWithdrew), "the Bell withdraws its wave");
            Assert.That(phase.Challenge.State, Is.EqualTo(ChallengeState.Withdrawn));
            Assert.That(phase.ChallengeCleared(out _), Is.False, "unrewarded");

            var afterBell = new OpenPhase(OpenMapLayouts.CrossScaffold.Build());
            afterBell.Step(OpenPhaseRule.BellSeconds, e.X, e.Y);
            Assert.That(Stand(afterBell, wx, wy, 3f) & OpenPhaseEvent.ChallengeStarted, Is.EqualTo(OpenPhaseEvent.None), "sealed after the Bell");
        }

        // ---- The pad ----------------------------------------------------------------------------------------------------

        [Test]
        public void ThePadCarriesTheHeroSevenUnitsEastOverTheBellowsChannel()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMap map = layout.Build();
                var phase = new OpenPhase(map);
                var geometry = new ArenaGeometry(map.OriginY, map.OriginY + map.Rows, map.Columns / 2f, map);
                phase.Pads.Launch(0, out float lx, out float ly);
                phase.Pads.Landing(0, out float tx, out float ty);
                Assert.That(map.Segment(lx, ly, tx, ty, HeroMotion.EdgeMargin), Is.False, layout.Key + ": no walk crosses the channel");
                var leap = new HeroLeap(phase.Pads);
                // Walking across its centre never launches.
                for (float t = -1.5f; t <= 1.5f; t += 3.5f * Step)
                    Assert.That(leap.TryLaunch(lx + t, ly, Step), Is.False);
                var motion = new HeroMotion(3.5f);
                motion.Place(lx + .1f, ly, geometry);
                int frames = 0;
                while (!leap.TryLaunch(motion.X, motion.Y, Step) && frames < 120)
                    frames++;
                Assert.That(leap.IsAirborne, Is.True, layout.Key);
                Assert.That(frames * Step, Is.EqualTo(OpenPhaseRule.PadDwellSeconds).Within(Step * 1.5f), "the beat, from the first still step");
                bool overLava = false;
                int flight = 0;
                while (leap.IsAirborne && flight < 600)
                {
                    leap.Move(motion, Step);
                    flight++;
                    overLava |= OpenMap.KindOf(map.Cell(map.ColumnOf(motion.X), map.RowOf(motion.Y))) == OpenMapCell.Lava;
                }
                Assert.That(overLava, Is.True, "over the bellows' lava");
                Assert.That(flight * Step, Is.EqualTo(OpenPhaseRule.PadSeconds).Within(Step * 1.5f));
                Assert.That(motion.X == tx && motion.Y == ty, Is.True, "on its landing");
                Assert.That(motion.X - lx, Is.EqualTo(OpenPhaseRule.PadCarry).Within(.2f));
                Assert.That(map.Contains(motion.X, motion.Y, HeroMotion.EdgeMargin), Is.True);
                Assert.That(map.Level(motion.X, motion.Y), Is.EqualTo(map.Level(lx, ly)), "on the same level");
            }
        }

        // The shared bodies leave P0a's court as it was: the default HeroLeap's pads and AnvilField's anvils are
        // OutworksRule's, to the bit, at its times and its ring.
        [Test]
        public void TheCourtsPadsAndAnvilsAreP0asToTheBit()
        {
            PadSet court = PadSet.Court;
            Assert.That(court.Count, Is.EqualTo(OutworksRule.PadCount));
            Assert.That(court.DwellSeconds, Is.EqualTo(OutworksRule.PadDwellSeconds));
            Assert.That(court.FlightSeconds, Is.EqualTo(OutworksRule.PadSeconds));
            for (int pad = 0; pad < court.Count; pad++)
            {
                court.Launch(pad, out float x, out float y);
                OutworksRule.PadLaunch(pad, out float ox, out float oy);
                Assert.That(BitConverter.SingleToInt32Bits(x) == BitConverter.SingleToInt32Bits(ox) &&
                            BitConverter.SingleToInt32Bits(y) == BitConverter.SingleToInt32Bits(oy), Is.True, "launch " + pad);
                court.Landing(pad, out x, out y);
                OutworksRule.PadLanding(pad, out ox, out oy);
                Assert.That(BitConverter.SingleToInt32Bits(x) == BitConverter.SingleToInt32Bits(ox) &&
                            BitConverter.SingleToInt32Bits(y) == BitConverter.SingleToInt32Bits(oy), Is.True, "landing " + pad);
            }
            Assert.That(new HeroLeap().Pads, Is.SameAs(PadSet.Court));
            var anvils = new AnvilField();
            Assert.That(anvils.Count, Is.EqualTo(OutworksRule.AnvilCount));
            Assert.That(anvils.Radius == OutworksRule.AnvilRadius && anvils.ChargeSeconds == OutworksRule.AnvilChargeSeconds &&
                        anvils.DecayShare == OutworksRule.AnvilDecayShare, Is.True);
            for (int i = 0; i < anvils.Count; i++)
            {
                OutworksRule.AnvilSite(i, out float ax, out float ay);
                Assert.That(BitConverter.SingleToInt32Bits(anvils.XOf(i)) == BitConverter.SingleToInt32Bits(ax) &&
                            BitConverter.SingleToInt32Bits(anvils.YOf(i)) == BitConverter.SingleToInt32Bits(ay), Is.True, "anvil " + i);
            }
            Assert.Throws<ArgumentNullException>(() => new HeroLeap(null));
        }

        // ---- Spawns -----------------------------------------------------------------------------------------------------

        [Test]
        public void TheHordeEntersOffTheScreenByWalkMouthsFirst()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMap map = layout.Build();
                var phase = new OpenPhase(map);
                Assert.That(map.Nav.SpawnOnFloor, Is.True, "the lead's default");
                int heroes = 0;
                // Every 29th node (prime to the 37 node columns, so the sample crosses the map).
                for (int node = 0; node < map.NodeCount; node += 29)
                {
                    if (!map.Clear(node))
                        continue;
                    float hx = map.NodeX(node), hy = map.NodeY(node);
                    int count = phase.Spawns.Fill(node, hx, hy, false);
                    if (count == 0)
                        continue;
                    heroes++;
                    Assert.That(phase.Spawns.StairSideCount, Is.EqualTo(0));
                    int mouths = map.Nav.RingCount(0) + map.Nav.RingCount(1);
                    for (int k = 0; k < count; k++)
                    {
                        phase.Spawns.Spot(k, out float x, out float y);
                        // The ring's own order, nothing in view, every spot a spawn's margin, by walk in the band or a far mouth.
                        Assert.That(map.HordeSpot(node, k, hx, hy, out float rx, out float ry) && rx == x && ry == y, Is.True);
                        Assert.That(OpenMapNav.InView(map.NodeX(map.Nav.HeroField.Goal), map.NodeY(map.Nav.HeroField.Goal), x, y), Is.False,
                            layout.Key + ": no pop-in on visible ground");
                        Assert.That(map.Contains(x, y, OpenMap.SpawnMargin), Is.True);
                        int walk = map.Nav.HeroField[map.EntryNode(x, y)];
                        Assert.That(walk, Is.GreaterThanOrEqualTo((int)(OpenMapNav.SpawnNear * OpenMapField.Unit)));
                        Assert.That(walk, Is.Not.EqualTo(OpenMapField.Unreached));
                        bool mouth = OpenMap.IsMouth(map.Cell(map.ColumnOf(x), map.RowOf(y)));
                        if (k < mouths)
                            Assert.That(mouth, Is.True, layout.Key + ": the edge mouths in the band first");
                    }
                }
                Assert.That(heroes, Is.GreaterThan(10), layout.Key);
            }
        }

        [Test]
        public void ABellSpawnOfTheStairsShareComesFromNearerTheStairFirst()
        {
            int side = 0;
            for (int ordinal = 0; ordinal < 100; ordinal++)
                if (OpenPhaseRule.StairSide(ordinal))
                    side++;
            Assert.That(side, Is.EqualTo(OpenPhaseRule.BellStairSidePercent));
            foreach (int percent in new[] { 20, 40 })
            {
                int n = 0;
                for (int ordinal = 200; ordinal < 300; ordinal++)
                    n += OpenPhaseRule.StairSide(ordinal, percent) ? 1 : 0;
                Assert.That(n, Is.EqualTo(percent), "the sweep's ends");
            }
            Assert.That(OpenPhaseRule.StairSide(0) && !OpenPhaseRule.StairSide(1) && OpenPhaseRule.StairSide(4), Is.True, "spread, not bunched");

            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var phase = new OpenPhase(map);
            // The hero at A3, mid-map: the stair lies north, much of the ring nearer it.
            float hx = phase.Anvils.XOf(2), hy = phase.Anvils.YOf(2);
            OpenMapField stair = map.Nav.SiteField(map.SiteIndex(OpenMapSiteKind.Stair, 1));
            int heroToStair = stair[map.EntryNode(hx, hy)];
            int count = phase.Spawns.Fill(0, hx, hy, true);
            int nearer = phase.Spawns.StairSideCount;
            Assert.That(nearer, Is.GreaterThan(0).And.LessThan(count));
            for (int k = 0; k < count; k++)
            {
                phase.Spawns.Spot(k, out float x, out float y);
                Assert.That(stair[map.EntryNode(x, y)] < heroToStair, Is.EqualTo(k < nearer), "the stair's side first, then the rest");
            }
            // An ordinal off the stair's share, or a horde spawn: the ring as it is.
            Assert.That(phase.Spawns.Fill(1, hx, hy, true), Is.EqualTo(count));
            Assert.That(phase.Spawns.StairSideCount, Is.EqualTo(0));
            phase.Spawns.Fill(0, hx, hy, false);
            Assert.That(phase.Spawns.StairSideCount, Is.EqualTo(0));
        }

        [Test]
        public void AfterALandingNoSpawnStandsNearerThanTheNearestFollower()
        {
            OpenMap map = OpenMapLayouts.BrokenSpine.Build();
            var phase = new OpenPhase(map);
            float hx = phase.Anvils.XOf(1), hy = phase.Anvils.YOf(1);
            int all = phase.Spawns.Fill(5, hx, hy, false);
            int follower = 110;
            int nearerThanIt = 0;
            for (int k = 0; k < all; k++)
            {
                phase.Spawns.Spot(k, out float x, out float y);
                if (map.Nav.HeroField[map.EntryNode(x, y)] < follower)
                    nearerThanIt++;
            }
            Assert.That(nearerThanIt, Is.GreaterThan(0), "the ring holds spots nearer than the follower");
            Assert.That(phase.Spawns.Fill(5, hx, hy, false, follower), Is.EqualTo(all), "no grace, no filter");
            phase.Spawns.Landed();
            Assert.That(phase.Spawns.GraceActive, Is.True);
            int kept = phase.Spawns.Fill(5, hx, hy, false, follower);
            Assert.That(kept, Is.EqualTo(all - nearerThanIt));
            for (int k = 0; k < kept; k++)
            {
                phase.Spawns.Spot(k, out float x, out float y);
                Assert.That(map.Nav.HeroField[map.EntryNode(x, y)], Is.GreaterThanOrEqualTo(follower));
            }
            Assert.That(phase.Spawns.Fill(5, hx, hy, false), Is.EqualTo(all), "no follower stands: nothing to keep beyond");
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            Stand(phase, e.X, e.Y, OpenPhaseRule.LandingGraceSeconds + Step);
            Assert.That(phase.Spawns.GraceActive, Is.False, "two seconds, then the ring is whole again");
            Assert.That(phase.Spawns.Fill(5, hx, hy, false, follower), Is.EqualTo(all));
        }

        // ---- The phase as one ---------------------------------------------------------------------------------------------

        // A scripted hero on each layout: an anvil, a chest, a crate, the secret, the challenge and its chest, the Keeper's
        // key, the stair and the swap - every event once, in the order the rule names.
        [Test]
        public void AScriptedRunPlaysThePhaseFromTheEntryToTheSwap()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMap map = layout.Build();
                var phase = new OpenPhase(map);
                OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
                var seen = new List<OpenPhaseEvent>();
                void Note(OpenPhaseEvent events)
                {
                    foreach (OpenPhaseEvent bit in Enum.GetValues(typeof(OpenPhaseEvent)))
                        if (bit != OpenPhaseEvent.None && (events & bit) != 0)
                            seen.Add(bit);
                }
                void Hold(float x, float y, float seconds)
                {
                    for (float t = 0f; t < seconds; t += Step)
                        Note(phase.Step(Step, x, y));
                }
                Hold(e.X, e.Y, 1f);
                Hold(phase.Anvils.XOf(0), phase.Anvils.YOf(0), OpenPhaseRule.AnvilChargeSeconds + .1f);
                Hold(phase.Chests.XOf(2), phase.Chests.YOf(2), OpenPhaseRule.ChestOpenSeconds + .1f);
                Hold(phase.Crates.XOf(0), phase.Crates.YOf(0), Step);
                Hold(phase.Secret.XOf(0), phase.Secret.YOf(0), Step);
                Hold(phase.Challenge.X, phase.Challenge.Y, OpenPhaseRule.ChallengeStartSeconds + .1f);
                Assert.That(phase.ChallengeCleared(out _), Is.True, layout.Key);
                Hold(phase.Challenge.X, phase.Challenge.Y, OpenPhaseRule.ChestOpenSeconds + .1f);
                Note(phase.Step(OpenPhaseRule.KeeperSeconds - phase.Seconds + .01f, e.X, e.Y));
                Assert.That(phase.KeeperDue, Is.True);
                phase.KeeperArrived(phase.KeeperStart(e.X, e.Y));
                phase.KeeperFell();
                Hold(phase.StairX, phase.StairY, OpenPhaseRule.StairHoldSeconds + .1f);
                Assert.That(phase.Left, Is.True, layout.Key);
                var expected = new List<OpenPhaseEvent>
                {
                    OpenPhaseEvent.AnvilCaptured, OpenPhaseEvent.ChestOpened, OpenPhaseEvent.CrateBroken, OpenPhaseEvent.SecretOpened,
                    OpenPhaseEvent.ChallengeStarted, OpenPhaseEvent.ChestOpened, OpenPhaseEvent.KeeperDue, OpenPhaseEvent.StairOpened,
                    OpenPhaseEvent.SwapToBoss,
                };
                Assert.That(seen, Is.EqualTo(expected), layout.Key + ": " + string.Join(", ", seen));
                BossSwap swap = phase.Swap;
                Assert.That(swap.ByKey && !swap.BellRung, Is.True);
                Assert.That(swap.AnvilsCaptured == 1 && swap.ChestsOpened == 2 && swap.CratesBroken == 1 && swap.SecretOpened, Is.True);
                Assert.That(swap.Challenge, Is.EqualTo(ChallengeState.Cleared));
                Assert.That(swap.Keeper, Is.EqualTo(KeeperState.Fallen));
                Assert.That(swap.Seconds, Is.LessThan(OpenPhaseRule.BellSeconds));
            }
        }

        // The same layout and the same frames give the same phase, event for event: the scene and the simulation each build
        // their own map and phase (no state is shared), and every answer comes from integers or one body.
        [Test]
        public void TwoRunsOfOneLayoutPlayTheSamePhase()
        {
            OpenPhase a = new OpenPhase(OpenMapLayouts.CrossScaffold.Build()), b = new OpenPhase(OpenMapLayouts.CrossScaffold.Build());
            var rng = new Random(65);
            OpenMapSite e = Site(a.Map, OpenMapSiteKind.Entry, 1);
            float x = e.X, y = e.Y;
            int keeperFrame = -1;
            for (int frame = 0; frame < 11000; frame++)
            {
                // A wandering hero: a step a frame along the walk, the way the map allows.
                float dx = (float)(rng.NextDouble() - .5) * .12f, dy = (float)(rng.NextDouble() - .2) * .12f;
                a.Map.Move(ref x, ref y, dx, dy, HeroMotion.EdgeMargin);
                OpenPhaseEvent ea = a.Step(Step, x, y), eb = b.Step(Step, x, y);
                Assert.That(ea, Is.EqualTo(eb), "frame " + frame);
                if ((ea & OpenPhaseEvent.KeeperDue) != 0)
                {
                    int sa = a.KeeperStart(x, y), sb = b.KeeperStart(x, y);
                    Assert.That(sa, Is.EqualTo(sb));
                    a.KeeperArrived(sa);
                    b.KeeperArrived(sb);
                    keeperFrame = frame;
                }
                if (a.KeeperStands)
                {
                    bool ga = a.KeeperGoal(x + 9f, y, x, y, 0, Step, out float gax, out float gay);
                    bool gb = b.KeeperGoal(x + 9f, y, x, y, 0, Step, out float gbx, out float gby);
                    Assert.That(ga == gb && gax == gbx && gay == gby && a.Keeper == b.Keeper, Is.True);
                }
                if (a.Left)
                    break;
            }
            Assert.That(keeperFrame, Is.GreaterThan(0));
            Assert.That(a.BellRung && b.BellRung, Is.True);
            Assert.That(a.Anvils.Captured == b.Anvils.Captured && a.Crates.Broken == b.Crates.Broken && a.Seconds == b.Seconds, Is.True);
        }

        // The open phase's horde pay, which the scene and the simulation both read (docs/65 B4b and B5): at the shipped horde's
        // share (B5's start) the shipped horde's own (HordeRule.Experience), at P0a's 0.4 P0a's, and never under one for a
        // paying enemy. docs/65 B6's 0.3 paid a Grunt's or a Runner's 10 as 3; B6b's refit is the shipped horde's 0.2 again
        // (7.6), which pays it 2; on floor 1 the share pays in steps: 0.35 and 0.4 both pay 4.
        [Test]
        public void TheHordesPayIsTheShippedHordesAtTheShippedShare()
        {
            Assert.That(new OpenPhaseLevers().HordeExperienceShare, Is.EqualTo(OpenPhaseRule.HordeExperienceShare));
            Assert.That(OpenPhaseRule.HordeExperience(10, OpenPhaseRule.HordeExperienceShare), Is.EqualTo(2), "B6b's 0.2");
            Assert.That(OpenPhaseRule.HordeExperience(10, .3f), Is.EqualTo(3), "B6's 0.3");
            Assert.That(OpenPhaseRule.HordeExperience(10, .35f), Is.EqualTo(OpenPhaseRule.HordeExperience(10, .4f)), "a step");
            Assert.That(OpenPhaseRule.HordeExperience(1, OpenPhaseRule.HordeExperienceShare), Is.EqualTo(1), "a Mite's 1");
            for (int authored = 0; authored <= 400; authored++)
            {
                Assert.That(OpenPhaseRule.HordeExperience(authored, HordeRule.ExperienceShare),
                    Is.EqualTo(HordeRule.Experience(authored)), authored.ToString());
                Assert.That(OpenPhaseRule.HordeExperience(authored, OutworksRule.HordeExperienceShare),
                    Is.EqualTo(OutworksRule.HordeExperience(authored)), authored.ToString());
            }
            Assert.That(OpenPhaseRule.HordeExperience(1, .05f), Is.EqualTo(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenPhaseRule.HordeExperience(-1, .3f));
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenPhaseRule.HordeExperience(5, -.1f));
        }

        // ---- docs/65 B6: the lead's three calls ----------------------------------------------------------------------

        // Call (c), farming in place: the horde and the swarm pay the phase's share until the lever's seconds after the Bell,
        // then nothing - the event once, the frame the pay ends (with the Bell's own frame at 0 s).
        [Test]
        public void TheHordeStopsPayingItsLeversSecondsAfterTheBell()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            var levers = new OpenPhaseLevers { HordeExperienceShare = .35f, HordePaysAfterBellSeconds = 10f };
            var phase = new OpenPhase(map, levers);
            Assert.That(phase.HordePays, Is.True);
            Assert.That(phase.HordeExperienceNow(10), Is.EqualTo(OpenPhaseRule.HordeExperience(10, .35f)));
            Assert.That(phase.HordeExperienceNow(10), Is.EqualTo(4), "0.35 of 10, rounded");
            int frames = FramesUntil(phase, e.X, e.Y, OpenPhaseEvent.BellRang, 12000);
            Assert.That(frames, Is.GreaterThan(0));
            Assert.That(phase.Frame & OpenPhaseEvent.HordePayEnded, Is.EqualTo(OpenPhaseEvent.None), "the Bell's frame still pays");
            Assert.That(phase.HordePays && phase.HordeExperienceNow(10) == 4, Is.True);
            int after = FramesUntil(phase, e.X, e.Y, OpenPhaseEvent.HordePayEnded, 2000);
            Assert.That(after * Step, Is.EqualTo(10f).Within(Step * 1.5f), "ten seconds after the Bell");
            Assert.That(phase.Seconds - phase.BellAt, Is.GreaterThanOrEqualTo(10f));
            Assert.That(phase.HordePays, Is.False);
            Assert.That(phase.HordeExperienceNow(10), Is.EqualTo(0));
            Assert.That(phase.HordeExperienceNow(0), Is.EqualTo(0));
            Assert.That(Stand(phase, e.X, e.Y, 2f) & OpenPhaseEvent.HordePayEnded, Is.EqualTo(OpenPhaseEvent.None), "once");
            Assert.Throws<ArgumentOutOfRangeException>(() => phase.HordeExperienceNow(-1));

            // At 0 s the pay ends in the Bell's own frame.
            var at = new OpenPhase(OpenMapLayouts.CraneWay.Build(), new OpenPhaseLevers { HordePaysAfterBellSeconds = 0f });
            FramesUntil(at, e.X, e.Y, OpenPhaseEvent.BellRang, 12000);
            Assert.That(at.Frame & OpenPhaseEvent.HordePayEnded, Is.EqualTo(OpenPhaseEvent.HordePayEnded));
            Assert.That(at.HordeExperienceNow(10), Is.EqualTo(0));
            // The scene's default.
            var rule = new OpenPhase(OpenMapLayouts.CraneWay.Build());
            Assert.That(rule.Levers.HordePaysAfterBellSeconds, Is.EqualTo(OpenPhaseRule.HordePaysAfterBellSeconds));
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenPhaseLevers { HordePaysAfterBellSeconds = -1f }.Check());
        }

        // Call (b), the key's route: leaving by the key before the Bell pays the lever's experience a second left to the Bell
        // with the swap; by the Bell nothing.
        [Test]
        public void LeavingByTheKeyPaysTheSecondsLeftToTheBell()
        {
            Assert.That(OpenPhaseRule.StairTopUp(30f, 6f), Is.EqualTo(180));
            Assert.That(OpenPhaseRule.StairTopUp(30.1f, 6f), Is.EqualTo(181), "rounded");
            Assert.That(OpenPhaseRule.StairTopUp(0f, 6f), Is.EqualTo(0));
            Assert.That(OpenPhaseRule.StairTopUp(-3f, 6f), Is.EqualTo(0), "no time left pays nothing");
            Assert.That(OpenPhaseRule.StairTopUp(30f, 0f), Is.EqualTo(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenPhaseRule.StairTopUp(30f, -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenPhaseRule.StairTopUp(float.NaN, 1f));

            OpenMap map = OpenMapLayouts.CrossScaffold.Build();
            OpenMapSite e = Site(map, OpenMapSiteKind.Entry, 1);
            var phase = new OpenPhase(map, new OpenPhaseLevers { StairTopUpPerSecond = 6f });
            phase.Step(OpenPhaseRule.KeeperSeconds, e.X, e.Y);
            phase.KeeperArrived(phase.KeeperStart(e.X, e.Y));
            phase.Step(10f, e.X, e.Y);
            phase.KeeperFell();
            phase.Step(Step, phase.StairX, phase.StairY);
            Assert.That(FramesUntil(phase, phase.StairX, phase.StairY, OpenPhaseEvent.SwapToBoss), Is.GreaterThan(0));
            Assert.That(phase.Swap.ByKey, Is.True);
            Assert.That(phase.Swap.TopUpExperience,
                Is.EqualTo(OpenPhaseRule.StairTopUp(phase.Levers.BellSeconds - phase.Swap.Seconds, 6f)));
            Assert.That(phase.Swap.TopUpExperience, Is.InRange(340, 360), "about 59 s left to the Bell at 6 a second");

            // By the Bell: nothing.
            var late = new OpenPhase(OpenMapLayouts.CrossScaffold.Build(), new OpenPhaseLevers { StairTopUpPerSecond = 6f });
            late.Step(OpenPhaseRule.BellSeconds, e.X, e.Y);
            late.Step(Step, late.StairX, late.StairY);
            Assert.That(FramesUntil(late, late.StairX, late.StairY, OpenPhaseEvent.SwapToBoss), Is.GreaterThan(0));
            Assert.That(late.Swap.ByKey || late.Swap.TopUpExperience != 0, Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenPhaseLevers { StairTopUpPerSecond = -1f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new BossSwap(1f, true, false, -1f, 0, 0, 0, false,
                ChallengeState.Ready, KeeperState.Fallen, 0f, 0f, -1));
        }

        // Call (a), the health at the Warden: the open floor's Forge heals the lever's share with its heal options (any other
        // option as authored), and the open map's chests heal the lever's share (the gold and the book ChestRule's).
        [Test]
        public void TheOpenFloorsForgeAndChestsHealTheirLeversShares()
        {
            var mend = new Cryptforge.Progression.ForgeOption("forge_mend", "Mend", "Restore {0:0}% health",
                Cryptforge.Progression.ForgeEffect.Heal, .4f);
            var temper = new Cryptforge.Progression.ForgeOption("forge_temper", "Temper", "{0:0} upgrade",
                Cryptforge.Progression.ForgeEffect.BonusUpgrade, 1f);
            Cryptforge.Progression.ForgeOption open = OpenPhaseRule.ForgeOptionOnOpenFloor(mend, .2f);
            Assert.That(open.Amount, Is.EqualTo(.2f));
            Assert.That((open.Id, open.DisplayName, open.DescriptionFormat, open.Effect),
                Is.EqualTo((mend.Id, mend.DisplayName, mend.DescriptionFormat, mend.Effect)));
            Assert.That(open.DescriptionValue, Is.EqualTo(20f).Within(1e-4f), "the card reads the new share");
            Assert.That(OpenPhaseRule.ForgeOptionOnOpenFloor(temper, .2f), Is.SameAs(temper), "a bonus option as authored");
            Assert.That(OpenPhaseRule.ForgeOptionOnOpenFloor(mend, .4f), Is.SameAs(mend), "the same share, the same option");
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenPhaseRule.ForgeOptionOnOpenFloor(mend, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenPhaseRule.ForgeOptionOnOpenFloor(mend, 1.1f));
            Assert.Throws<ArgumentNullException>(() => OpenPhaseRule.ForgeOptionOnOpenFloor(null, .2f));

            for (int ordinal = 0; ordinal < 40; ordinal++)
            {
                ChestReward heal = OpenPhaseRule.ChestRewardFor(0, ordinal, 7, .1f);
                ChestReward gold = OpenPhaseRule.ChestRewardFor(1, ordinal, 7, .1f);
                ChestReward hall = ChestRule.RewardFor(0, ordinal, 7);
                Assert.That((heal.Kind, heal.HealFraction, heal.HoldsBook), Is.EqualTo((ChestRewardKind.Heal, .1f, hall.HoldsBook)));
                Assert.That((gold.Kind, gold.Gold, gold.HoldsBook),
                    Is.EqualTo((ChestRewardKind.Gold, ChestRule.GoldReward, ChestRule.RewardFor(1, ordinal, 7).HoldsBook)));
                ChestReward rule = OpenPhaseRule.ChestRewardFor(0, ordinal, 7);
                Assert.That(rule.HealFraction, Is.EqualTo(OpenPhaseRule.ChestHealFraction), "the scene's default");
            }
            Assert.That(OpenPhaseRule.ChestRewardFor(0, 3, 7, 0f).HealFraction, Is.EqualTo(0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenPhaseRule.ChestRewardFor(0, 3, 7, 1.5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenPhaseLevers { ForgeMendFraction = 0f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenPhaseLevers { ChestHealFraction = -.1f }.Check());
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenPhaseLevers { KeeperExperienceShare = -1f }.Check());
        }
    }
}
