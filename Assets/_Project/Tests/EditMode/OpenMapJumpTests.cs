using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B4a's pure parts beside the greybox: development/open-map.txt's rule (OpenMapStart), where an open-map
    // run starts, docs/62 section 13's jump landing by the open map (HeroJump with an IFloorMap: the owner's chest gap off
    // layout A's lip into its pocket, lava crossed at one level, an edge stop that keeps its charge, nothing climbing,
    // nothing dropping but over a lip), its recharge of 2.5 s (the owner's S23 session), and the ready cue under the hero's
    // feet (JumpReadyCue). Run by Tools/CombatChecks and by Unity's EditMode alike.
    public sealed class OpenMapJumpTests
    {
        private const float Margin = HeroMotion.EdgeMargin;
        private const float Frame = 1f / 60f;

        // ---- The switch and the start ----------------------------------------------------------------------------------

        [TestCase("A", "A")]
        [TestCase("B", "B")]
        [TestCase("C", "C")]
        [TestCase("b", "B")]
        [TestCase(" c ", "C")]
        [TestCase("on", "A")]
        [TestCase("off", "A")]
        [TestCase("D", "A")]
        [TestCase("crane way", "A")]
        [TestCase("", "A")]
        public void TheSwitchNamesALayoutAndAnyOtherTextMeansA(string line, string key)
        {
            Assert.That(OpenMapStart.KeyFromSwitch(line), Is.EqualTo(key));
            Assert.That(OpenMapStart.Layout(OpenMapStart.KeyFromSwitch(line)).Key, Is.EqualTo(key));
        }

        [Test]
        public void NoFileIsNoOpenMap()
        {
            Assert.That(OpenMapStart.KeyFromSwitch(null), Is.Null);
            Assert.That(OpenMapStart.Layout(null).Key, Is.EqualTo(OpenMapStart.DefaultKey), "A for a key no layout has.");
            Assert.That(OpenMapStart.Layout("Z").Key, Is.EqualTo(OpenMapStart.DefaultKey));
        }

        // Every layout starts its hero at the owner's E, (18; 81): floor (-0.5, 3.5), standing with the hero's margin.
        [TestCase("A")]
        [TestCase("B")]
        [TestCase("C")]
        public void ARunStartsAtTheEntry(string key)
        {
            OpenMap map = OpenMapStart.Build(key);
            OpenMapStart.Entry(map, out float x, out float y);
            Assert.That((x, y), Is.EqualTo((-.5f, 3.5f)));
            Assert.That(map.Contains(x, y, Margin), Is.True);
            Assert.That(map.Height(x, y), Is.Zero, "The entry is on level 0.");
            Assert.That(OpenMapStart.Build(key), Is.Not.SameAs(map), "Each run builds its own map.");
        }

        // ---- The jump on the open map -------------------------------------------------------------------------------------

        // Layout A's chest scene (the owner's acceptance scene): the hero walked south into the lip (v, level 1) stops a margin
        // short of its edge; a jump south lands 2.4 away in the pocket below the lava row, on level 0, and spends its charge;
        // its shadow crossed the lava on the way.
        [Test]
        public void ADoubleTapAcrossTheChestGapLandsInThePocket()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            LipTakeOff(map, out float x, out float lipEdge);
            var motion = new HeroMotion(3.5f);
            var geometry = new ArenaGeometry(-60f, 144f, 80f, map);
            motion.Place(x, lipEdge + 1.5f, geometry);
            // Walked south until the lip stops it.
            for (int i = 0; i < 120; i++)
                motion.Move(0f, -1f, Frame, geometry);
            Assert.That(motion.Y, Is.InRange(lipEdge + Margin, lipEdge + Margin + OpenMap.SubStep), "Stopped at the lip.");
            Assert.That(map.Height(motion.X, motion.Y), Is.EqualTo(OpenMap.LevelLift).Within(1e-5f), "On level 1.");

            var jump = new HeroJump();
            Assert.That(jump.TryLaunch(JumpSource.DoubleTap, true, false, false, motion.X, motion.Y, true, 0f, -1f, map),
                Is.EqualTo(JumpRefusal.None));
            Assert.That((jump.Moving, jump.IsEdgeStop, jump.ChargesLeft), Is.EqualTo((true, false, 0)));
            Assert.That(jump.LandingY, Is.EqualTo(motion.Y - JumpRule.Range).Within(1e-4f), "The full range.");
            bool overLava = false;
            for (int i = 0; i < 60 && jump.IsAirborne; i++)
            {
                jump.Move(motion, 0f, 0f, Frame, map);
                overLava |= OpenMap.KindOf(map.Cell(map.ColumnOf(motion.X), map.RowOf(motion.Y))) == OpenMapCell.Lava;
            }
            Assert.That(jump.IsAirborne, Is.False);
            Assert.That(overLava, Is.True, "The shadow crossed the lava row.");
            Assert.That(map.Contains(motion.X, motion.Y, Margin), Is.True);
            Assert.That(map.Height(motion.X, motion.Y), Is.Zero, "Down on level 0.");
            Assert.That(motion.Y, Is.LessThan(lipEdge - 1f), "Across the lava row, in the pocket.");
            int chest = map.SiteIndex(OpenMapSiteKind.Chest, 1);
            Assert.That(Math.Abs(motion.X - map.Sites[chest].X), Is.LessThan(.6f), "Beside the chest.");
            Assert.That(jump.RechargeLeft, Is.EqualTo(JumpRule.RechargeSeconds), "The recharge starts at the landing.");
        }

        // From too far back on the lip's terrace a straight jump would land in the lava: it stops at the lip, raising the edge's
        // dust, and keeps its charge, and the next jump - from the lip - crosses (the probe's forgiveness, on the open map).
        [Test]
        public void ATakeOffShortOfTheLipStopsThereKeepingItsCharge()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            LipTakeOff(map, out float x, out float lipEdge);
            float from = lipEdge + Margin + .6f;
            var jump = new HeroJump();
            Assert.That(jump.TryLaunch(JumpSource.Button, true, false, false, x, from, true, 0f, -1f, map), Is.EqualTo(JumpRefusal.None));
            Assert.That((jump.IsEdgeStop, jump.ChargesLeft), Is.EqualTo((true, 1)), "An edge stop spends nothing.");
            Assert.That(jump.LandingY, Is.InRange(lipEdge + Margin, lipEdge + Margin + .01f), "Hopped to the lip.");
            Assert.That(jump.EdgeY, Is.EqualTo(lipEdge).Within(.01f), "The dust at the lava's edge.");
            var motion = new HeroMotion(3.5f);
            motion.Place(x, from, new ArenaGeometry(-60f, 144f, 80f, map));
            Fly(jump, motion, map);
            Assert.That(jump.TryLaunch(JumpSource.Button, true, false, false, motion.X, motion.Y, true, 0f, -1f, map), Is.EqualTo(JumpRefusal.None));
            Assert.That(jump.IsEdgeStop, Is.False, "From the lip, across.");
            Fly(jump, motion, map);
            Assert.That(map.Height(motion.X, motion.Y), Is.Zero);
        }

        // Nothing climbs: from the pocket a jump north toward the lip's terrace is an edge stop on the pocket's side; and on
        // ground of one level the jump crosses a lava cell between two floors (layout A's one-cell channel, owner x = 15).
        [Test]
        public void NothingClimbsAndLavaIsCrossedAtOneLevel()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            LipTakeOff(map, out float x, out float lipEdge);
            float pocket = lipEdge - 1f - Margin - .05f;
            var jump = new HeroJump();
            Assert.That(map.CanLand(x, pocket, x, pocket + JumpRule.Range), Is.False, "No landing up a level.");
            jump.TryLaunch(JumpSource.DoubleTap, true, false, false, x, pocket, true, 0f, 1f, map);
            Assert.That((jump.IsEdgeStop, jump.ChargesLeft), Is.EqualTo((true, 1)));
            Assert.That(jump.LandingY, Is.LessThan(lipEdge - 1f), "It stays on the pocket's side of the lava.");

            // Owner (15; 35) is a lava cell between two level-1 floors.
            int column = 14, row = map.Rows - 35;
            Assert.That(OpenMap.KindOf(map.Cell(column, row)), Is.EqualTo(OpenMapCell.Lava));
            float west = column + map.OriginX - Margin - .02f, y = map.CentreY(row);
            Assert.That(map.Contains(west, y, Margin), Is.True);
            var across = new HeroJump();
            Assert.That(across.TryLaunch(JumpSource.DoubleTap, true, false, false, west, y, true, 1f, 0f, map), Is.EqualTo(JumpRefusal.None));
            Assert.That((across.IsEdgeStop, across.LandingX), Is.EqualTo((false, west + JumpRule.Range)), "Over the lava, on one level.");
            Assert.That(map.Height(across.LandingX, across.LandingY), Is.EqualTo(OpenMap.LevelLift).Within(1e-5f));
        }

        // A drop is a lip's alone: off a ledge without one the jump stops on its own level; with one it drops. A test map: level
        // 2 over a lava row, a lip on its west half, a plain edge on its east; level 1 below.
        [Test]
        public void ADropIsALipsAlone()
        {
            var cells = new byte[8 * 8];
            string[] rows = { "########", "#222222#", "#222222#", "#vvv222#", "#LLLLLL#", "#111111#", "#111111#", "########" };
            for (int r = 0; r < 8; r++)
                for (int c = 0; c < 8; c++)
                {
                    char g = rows[7 - r][c];
                    cells[r * 8 + c] = g == '#' ? OpenMap.Pack(OpenMapCell.Solid, 0)
                        : g == 'L' ? OpenMap.Pack(OpenMapCell.Lava, 0)
                        : g == 'v' ? OpenMap.Pack(OpenMapCell.Floor, 2, lip: true)
                        : OpenMap.Pack(OpenMapCell.Floor, g - '0');
                }
            var map = new OpenMap("lip", 8, 8, cells);
            float edge = 4f, from = edge + Margin + .02f;
            float lipX = 2.5f + map.OriginX, plainX = 5.5f + map.OriginX;
            var lip = new HeroJump();
            lip.TryLaunch(JumpSource.DoubleTap, true, false, false, lipX, from, true, 0f, -1f, map);
            Assert.That((lip.IsEdgeStop, lip.ChargesLeft), Is.EqualTo((false, 0)), "Down over the lip.");
            var plain = new HeroJump();
            plain.TryLaunch(JumpSource.DoubleTap, true, false, false, plainX, from, true, 0f, -1f, map);
            Assert.That((plain.IsEdgeStop, plain.ChargesLeft), Is.EqualTo((true, 1)), "No drop off a plain edge.");
            Assert.That(plain.LandingY, Is.GreaterThanOrEqualTo(edge + Margin), "It stays on its level.");
        }

        // Mid-air the stick turns the heading only where the map still lands it: over the chest's gap a turn of the full 25
        // degrees would land short, in the lava's margin, so the jump flies straight on into the pocket; on open ground it
        // turns. A hop stands where it was.
        [Test]
        public void TheSteerTurnsTheJumpOnlyWhereTheMapLandsIt()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var geometry = new ArenaGeometry(-60f, 144f, 80f, map);
            LipTakeOff(map, out float x, out float lipEdge);
            float from = lipEdge + Margin + .02f;
            var motion = new HeroMotion(3.5f);
            motion.Place(x, from, geometry);
            var gap = new HeroJump();
            gap.TryLaunch(JumpSource.DoubleTap, true, false, false, x, from, true, 0f, -1f, map);
            gap.Move(motion, 1f, -.2f, Frame, map);
            Assert.That((gap.HeadingX, gap.HeadingY), Is.EqualTo((0f, -1f)), "Turned, it would land in the lava's margin: straight on.");
            Fly(gap, motion, map);
            Assert.That(map.Height(motion.X, motion.Y), Is.Zero, "Into the pocket.");

            // E's lane, north: a turn east lands on the lane.
            var lane = new HeroMotion(3.5f);
            lane.Place(-.5f, 3.5f, geometry);
            var open = new HeroJump();
            open.TryLaunch(JumpSource.DoubleTap, true, false, false, lane.X, lane.Y, true, 0f, 1f, map);
            open.Move(lane, 1f, .2f, Frame, map);
            Assert.That(open.HeadingX, Is.GreaterThan(0f), "Turned toward the steer.");
            Assert.That(map.CanLand(-.5f, 3.5f, open.LandingX, open.LandingY), Is.True, "Onto a landing the map takes.");
            Fly(open, lane, map);
            Assert.That(lane.X, Is.GreaterThan(-.5f));
            Assert.That(map.Contains(lane.X, lane.Y, Margin), Is.True);

            var hop = new HeroJump();
            float hx = map.CentreX(17), hy = map.CentreY(5);
            hop.TryLaunch(JumpSource.Button, true, false, false, hx, hy, false, 0f, 0f, map);
            var stand = new HeroMotion(3.5f);
            stand.Place(hx, hy, geometry);
            Fly(hop, stand, map);
            Assert.That((stand.X, stand.Y), Is.EqualTo((hx, hy)), "A hop lands where it stood.");
        }

        // Off the jump's floor - a hall, the forge, a boss room - the press is refused, on the open map's overload as the probe's.
        [Test]
        public void OffItsFloorTheJumpIsRefused()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var jump = new HeroJump();
            Assert.That(jump.TryLaunch(JumpSource.DoubleTap, false, false, false, -.5f, 3.5f, true, 0f, 1f, map),
                Is.EqualTo(JumpRefusal.NotOutworks));
            Assert.That((jump.Jumps, jump.ChargesLeft), Is.EqualTo((0, 1)));
            Assert.Throws<ArgumentNullException>(() =>
                jump.TryLaunch(JumpSource.DoubleTap, true, false, false, -.5f, 3.5f, true, 0f, 1f, (IFloorMap)null));
        }

        // ---- The recharge and the ready cue -----------------------------------------------------------------------------

        // The owner's S23 session (13 jumps, 25 refused, 21 in the cooldown): the charge comes back 2.5 s after the landing.
        [Test]
        public void TheChargeComesBackTwoAndAHalfSecondsAfterTheLanding()
        {
            Assert.That(JumpRule.RechargeSeconds, Is.EqualTo(2.5f));
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var jump = new HeroJump();
            var motion = new HeroMotion(3.5f);
            motion.Place(-.5f, 3.5f, new ArenaGeometry(-60f, 144f, 80f, map));
            jump.TryLaunch(JumpSource.DoubleTap, true, false, false, motion.X, motion.Y, true, 0f, 1f, map);
            Fly(jump, motion, map);
            int frames = 0;
            while (jump.ChargesLeft == 0 && frames < 1000)
            {
                jump.Tick(Frame);
                frames++;
            }
            Assert.That(frames * Frame, Is.EqualTo(2.5f).Within(Frame));
            Assert.That(jump.TryLaunch(JumpSource.DoubleTap, true, false, false, motion.X, motion.Y, false, 0f, 0f, map),
                Is.EqualTo(JumpRefusal.None));
        }

        // The cue: lit while a charge waits on the jump's floor, dark in the air and through the recharge, and as the charge
        // comes back a swell - bigger and brighter, settling over ReadyFlashSeconds to ReadyAlpha - but none at the first
        // frame's full charge, after a hop or an edge stop (nothing spent), or off the jump's floor.
        [Test]
        public void TheReadyCueLightsWhenTheChargeIsBack()
        {
            var cue = new JumpReadyCue();
            cue.Step(1, false, true, Frame);
            Assert.That((cue.IsLit, cue.Alpha, cue.Scale, cue.Swells), Is.EqualTo((true, JumpRule.ReadyAlpha, 1f, 0)), "Ready at the start: lit, no swell.");
            cue.Step(0, true, true, Frame);
            Assert.That((cue.IsLit, cue.Alpha), Is.EqualTo((false, 0f)), "In the air: dark.");
            cue.Step(0, false, true, Frame);
            Assert.That(cue.IsLit, Is.False, "Recharging: dark.");
            cue.Step(1, false, true, Frame);
            Assert.That((cue.IsLit, cue.Swells, cue.IsSwelling), Is.EqualTo((true, 1, true)), "The charge is back: it lights...");
            Assert.That((cue.Alpha, cue.Scale), Is.EqualTo((1f, JumpRule.ReadyFlashScale)), "...swelling.");
            float lastScale = cue.Scale;
            int frames = 0;
            while (cue.IsSwelling && frames < 100)
            {
                cue.Step(1, false, true, Frame);
                Assert.That(cue.Scale, Is.LessThanOrEqualTo(lastScale), "The swell settles.");
                lastScale = cue.Scale;
                frames++;
            }
            Assert.That(frames * Frame, Is.EqualTo(JumpRule.ReadyFlashSeconds).Within(2 * Frame));
            Assert.That((cue.Alpha, cue.Scale), Is.EqualTo((JumpRule.ReadyAlpha, 1f)), "Then a steady, faint glow.");
            // A hop or an edge stop spends nothing: dark in the air, lit again on landing, no swell.
            cue.Step(1, true, true, Frame);
            cue.Step(1, false, true, Frame);
            Assert.That((cue.IsLit, cue.Swells, cue.IsSwelling), Is.EqualTo((true, 1, false)));
            // Off the jump's floor: dark, whatever the charge.
            cue.Step(1, false, false, Frame);
            Assert.That(cue.IsLit, Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => cue.Step(1, false, true, -1f));
        }

        // ---- A frame on the open map --------------------------------------------------------------------------------------

        // What the scene asks of the map every frame, the walk of a hero round layout A with 30 of the horde pursuing it,
        // their leash and the spawn ring, the jump flying and the cue stepping, allocates nothing once warm (docs/65 3.7: no
        // member but NewPursuit allocates). The managed heap's count of this thread's bytes, read where the runtime keeps it
        // (Unity's Mono may read 0, which passes trivially; the .NET of Tools/CombatChecks reads it exactly).
        [Test]
        public void AFrameOnTheOpenMapAllocatesNothing()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var geometry = new ArenaGeometry(-60f, 144f, 80f, map);
            var hero = new HeroMotion(3.5f);
            OpenMapStart.Entry(map, out float startX, out float startY);
            hero.Place(startX, startY, geometry);
            var pack = new PackMotion(.9f, 2f, geometry, startX, startY);
            var bodies = new HealthState[30];
            int placed = 0;
            for (int attempt = 0; attempt < map.HordeSpotAttempts && placed < bodies.Length; attempt++)
            {
                if (!map.HordeSpot(placed, attempt, startX, startY, out float x, out float y))
                    continue;
                bodies[placed] = new HealthState(10f);
                pack.Add(bodies[placed], new EntryPlacement(EntrySide.Far, 0f, x, y), 1f + placed % 5 * .5f, 1.5f);
                placed++;
            }
            Assert.That(placed, Is.GreaterThan(5), "The ring offers spots round the start.");
            var jump = new HeroJump();
            var cue = new JumpReadyCue();
            float[] leash = new float[placed];

            void Frames(int count)
            {
                for (int frame = 0; frame < count; frame++)
                {
                    // North up the lane and round, then east: a walk that changes the hero's node.
                    float steerX = frame % 240 < 120 ? 0f : 1f, steerY = frame % 240 < 120 ? 1f : 0f;
                    if (jump.IsAirborne)
                        jump.Move(hero, steerX, steerY, Frame, map);
                    else
                        hero.Move(steerX, steerY, Frame, geometry);
                    if (frame % 90 == 0)
                        jump.TryLaunch(JumpSource.DoubleTap, true, false, false, hero.X, hero.Y, true, steerX, steerY, map);
                    jump.Tick(Frame);
                    cue.Step(jump.ChargesLeft, jump.IsAirborne, true, Frame);
                    pack.Step(Frame, hero.X, hero.Y);
                    for (int i = 0; i < placed; i++)
                        if (map.Leashed(pack.XOf(i), pack.YOf(i), hero.X, hero.Y))
                            leash[i] += Frame;
                    map.HordeSpot(frame, frame % map.HordeSpotAttempts, hero.X, hero.Y, out _, out _);
                    map.Height(hero.X, hero.Y);
                }
            }

            Frames(480);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Frames(480);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.Zero, "Bytes allocated over 480 frames on the open map.");
        }

        // ---- Helpers -----------------------------------------------------------------------------------------------------

        // Layout A's lip: its middle cell's x, and its south edge's floor y (the lava row's north edge).
        private static void LipTakeOff(OpenMap map, out float x, out float lipEdge)
        {
            OpenMapLayoutLip lip = OpenMapLayouts.CraneWay.Lips[0];
            int column = (lip.X0 + lip.X1) / 2 - 1, row = map.Rows - lip.Y;
            Assert.That(OpenMap.IsLip(map.Cell(column, row)), Is.True, "The owner's v.");
            Assert.That(OpenMap.KindOf(map.Cell(column, row - 1)), Is.EqualTo(OpenMapCell.Lava), "The lava row under it.");
            x = map.CentreX(column);
            lipEdge = row + map.OriginY;
        }

        private static void Fly(HeroJump jump, HeroMotion motion, IFloorMap map)
        {
            for (int i = 0; i < 120 && jump.IsAirborne; i++)
                jump.Move(motion, 0f, 0f, Frame, map);
            Assert.That(jump.IsAirborne, Is.False, "It lands.");
        }
    }
}
