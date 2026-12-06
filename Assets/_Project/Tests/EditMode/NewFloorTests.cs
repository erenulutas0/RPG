using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/66 step M1's pure pieces, CombatChecks and EditMode alike: the switch's rule (development/new-floor.txt's word,
    // NewFloorStart) and each floor's map and rule; the room chest's spot through the floor's sites (IFloorSites.ChestSpot,
    // ChestRule.SpotFor's one body for the scene and the simulation) - the court's and an open map's ring on floor to the
    // bit, the Choir's off its bell's dais; and the horde's leash on every floor played on an open map (OpenMapRun.LeashNav,
    // StepLeash with B4a's guard) - an enemy left behind leaves, one still closing stays.
    public sealed class NewFloorTests
    {
        private const float Step = 1f / 60f;

        private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

        // ChestRule's ring as it has always stood it (its own arithmetic, written out): turn roomIndex mod 4 round
        // (0, geometry.Middle) at min(PreferredDistance, 0.45 of the shorter half).
        private static void Ring(int roomIndex, ArenaGeometry geometry, out float x, out float y)
        {
            float distance = Math.Min(ChestRule.PreferredDistance, Math.Min(geometry.HalfWidth, geometry.HalfDepth) * 0.45f);
            switch (roomIndex % 4)
            {
                case 0: x = distance; y = geometry.Middle; break;
                case 1: x = 0f; y = geometry.Middle + distance; break;
                case 2: x = -distance; y = geometry.Middle; break;
                default: x = 0f; y = geometry.Middle - distance; break;
            }
        }

        // ---- The switch -----------------------------------------------------------------------------------------------

        [TestCase("choir", NewFloorStart.Choir)]
        [TestCase("Choir", NewFloorStart.Choir)]
        [TestCase("observatory", NewFloorStart.Observatory)]
        [TestCase("OBSERVATORY", NewFloorStart.Observatory)]
        [TestCase("  Observatory \n", NewFloorStart.Observatory)]
        [TestCase("on", NewFloorStart.Choir)]
        [TestCase("obs", NewFloorStart.Choir)]
        [TestCase("1", NewFloorStart.Choir)]
        [TestCase("", null)]
        [TestCase("   ", null)]
        [TestCase(null, null)]
        public void TheSwitchsWordNamesTheFloor(string line, string key)
        {
            Assert.That(NewFloorStart.KeyFromSwitch(line), Is.EqualTo(key));
        }

        // The Choir plays its octagon and the bell, the Observatory its terraces and the ash tide, each map built fresh with
        // its sites (C1's and O1's tables) and its hazard; the floor's length is the gate's opening (floor 1's 210 s), or the
        // overrun where the gate holds for no clock.
        [Test]
        public void EachFloorPlaysItsMapItsSitesAndItsRule()
        {
            Assert.That(NewFloorStart.Layout(NewFloorStart.Choir), Is.SameAs(ChoirOfGearsLayout.Layout));
            Assert.That(NewFloorStart.Layout(NewFloorStart.Observatory), Is.SameAs(AshenObservatoryLayout.Layout));
            Assert.That(NewFloorStart.Layout("anything"), Is.SameAs(ChoirOfGearsLayout.Layout));
            Assert.That(NewFloorStart.Hazard(NewFloorStart.Choir), Is.EqualTo(FloorHazard.Bell));
            Assert.That(NewFloorStart.Hazard(NewFloorStart.Observatory), Is.EqualTo(FloorHazard.AshTide));

            OpenMap choir = NewFloorStart.Build(NewFloorStart.Choir);
            Assert.That(choir, Is.Not.SameAs(NewFloorStart.Build(NewFloorStart.Choir)), "Each run builds its own map.");
            OpenMapSites choirSites = NewFloorStart.Sites(choir, NewFloorStart.Choir);
            Assert.That(choirSites.Hazard, Is.EqualTo(FloorHazard.Bell));
            Assert.That((choirSites.RoomSiteCount, choirSites.AltarCount, choirSites.ForgeSite(out _, out _)), Is.EqualTo((4, 2, true)));
            choirSites.Entry(out float ex, out float ey);
            choirSites.GateExitSpot(out float gx, out float gy);
            Assert.That(ex, Is.EqualTo(0f));
            Assert.That(ey, Is.EqualTo(8.5f).Within(1e-4f), "C1: E at the passage's mouth.");
            Assert.That(gx, Is.EqualTo(0f));
            Assert.That(gy, Is.EqualTo(54.3f).Within(1e-4f), "C1: G 0.2 off the gate's wall.");

            OpenMap observatory = NewFloorStart.Build(NewFloorStart.Observatory);
            OpenMapSites observatorySites = NewFloorStart.Sites(observatory, NewFloorStart.Observatory);
            Assert.That(observatorySites.Hazard, Is.EqualTo(FloorHazard.AshTide));
            observatorySites.Entry(out ex, out ey);
            observatorySites.GateExitSpot(out gx, out gy);
            Assert.That(ex, Is.EqualTo(-.5f).Within(1e-4f));
            Assert.That(ey, Is.EqualTo(18.5f).Within(1e-4f), "O1: E on the basin's dry strip.");
            Assert.That(gx, Is.EqualTo(-.5f).Within(1e-4f));
            Assert.That(gy, Is.EqualTo(41.3f).Within(1e-4f), "O1: G before the dome's door.");
            Assert.That(observatory.Columns, Is.EqualTo(42), "42 wide, as O1 built it.");
            Assert.That(observatory.Height(ex, ey), Is.Zero, "E on the basin, level 0...");
            Assert.That(observatory.Height(gx, gy), Is.EqualTo(2 * OpenMap.LevelLift).Within(1e-5f), "...G on the north terrace.");

            Assert.Throws<ArgumentNullException>(() => NewFloorStart.Sites(null, NewFloorStart.Choir));
            Assert.That(NewFloorStart.FloorLength(210f), Is.EqualTo(210f));
            Assert.That(NewFloorStart.FloorLength(0f), Is.EqualTo(HordeClock.TargetSeconds));
            Assert.Throws<ArgumentOutOfRangeException>(() => NewFloorStart.FloorLength(-1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => NewFloorStart.FloorLength(float.NaN));
        }

        // ---- The room chest's spot ------------------------------------------------------------------------------------

        // The court's sites stand no chest themselves, so ChestRule.SpotFor puts the court's chest - and a hall's rhombus's,
        // which has no sites - on its own ring, bit for bit as before.
        [Test]
        public void TheCourtsChestStandsOnChestRulesRingToTheBit()
        {
            Assert.That(((IFloorSites)FoundryMap.Court).ChestSpot(0, out _, out _), Is.False);
            var geometries = new[] { ArenaGeometry.Foundry, new ArenaGeometry(-3f, 14f, 3.3f), new ArenaGeometry(-27f, 27f, 18f) };
            foreach (ArenaGeometry geometry in geometries)
                for (int room = 0; room < 12; room++)
                {
                    ChestRule.SpotFor(room, geometry, out float x, out float y);
                    Ring(room, geometry, out float rx, out float ry);
                    Assert.That((Bits(x), Bits(y)), Is.EqualTo((Bits(rx), Bits(ry))), "room " + room);
                }
            Assert.Throws<ArgumentOutOfRangeException>(() => ChestRule.SpotFor(-1, ArenaGeometry.Foundry, out _, out _));
        }

        // An open map whose ring stands on floor - the Observatory's middle terrace, M0's test hall - keeps it to the bit:
        // the sites' spot is ChestRule's on the sites' own framing (the simulation's Geometry, the scene's wider one alike).
        [Test]
        public void AnOpenMapsRingOnFloorStandsWhereChestRuleStoodIt()
        {
            foreach (OpenMapLayout layout in new[] { AshenObservatoryLayout.Layout, FloorSitesTestLayout.Hall })
            {
                OpenMap map = layout.Build();
                var sites = new OpenMapSites(map);
                ArenaGeometry simulation = sites.Geometry();
                float middle = map.OriginY + map.Rows * .5f;
                var scene = new ArenaGeometry(middle - map.Rows * 1.5f, middle + map.Rows * 1.5f, map.Columns * 2.5f, map, sites);
                for (int room = 0; room < 9; room++)
                {
                    Assert.That(sites.ChestSpot(room, out float x, out float y), Is.True);
                    Ring(room, new ArenaGeometry(map.OriginY, map.OriginY + map.Rows, map.Columns / 2f), out float rx, out float ry);
                    Assert.That((Bits(x), Bits(y)), Is.EqualTo((Bits(rx), Bits(ry))), layout.Key + " room " + room);
                    foreach (ArenaGeometry geometry in new[] { simulation, scene })
                    {
                        ChestRule.SpotFor(room, geometry, out float sx, out float sy);
                        Assert.That((Bits(sx), Bits(sy)), Is.EqualTo((Bits(x), Bits(y))), layout.Key + " through ChestRule, room " + room);
                    }
                    Assert.That(map.Contains(x, y, OpenMap.SpawnMargin), Is.True);
                }
            }
        }

        // The Choir's ring round the map's middle, floor (0, 28), lies on the bell's dais (radius 5.5 round (0, 30.5)): each
        // turn is carried out along its own direction to the first tenth of a unit where a spawn's margin of floor stands -
        // just off the dais's rim, between it and the pillars, never in a wall - and ChestRule.SpotFor stands the chest there.
        [Test]
        public void TheChoirsChestStandsOffTheBellsDais()
        {
            OpenMap map = ChoirOfGearsLayout.Build();
            var sites = new OpenMapSites(map, FloorHazard.Bell);
            float middle = map.OriginY + map.Rows * .5f;
            Assert.That(middle, Is.EqualTo(28f));
            float bellX = ChoirOfGearsLayout.FloorX(map, 0), bellY = ChoirOfGearsLayout.FloorY(map, 0);
            var x = new float[4];
            var y = new float[4];
            for (int turn = 0; turn < 4; turn++)
            {
                Assert.That(sites.ChestSpot(turn, out x[turn], out y[turn]), Is.True);
                TestContext.Out.WriteLine($"The Choir's chest, turn {turn}: ({x[turn]:0.0}, {y[turn]:0.0})");
                Assert.That(map.Contains(x[turn], y[turn], OpenMap.SpawnMargin), Is.True, "On the floor with a spawn's margin.");
                double fromBell = Math.Sqrt((x[turn] - bellX) * (x[turn] - bellX) + (y[turn] - bellY) * (y[turn] - bellY));
                Assert.That(fromBell, Is.GreaterThan(ChoirOfGearsLayout.DaisRadius), "Off the dais.");
                Assert.That(fromBell, Is.LessThan(ChoirOfGearsLayout.PillarRing - 1.5f), "Inside the pillars' ring.");
                Assert.That(ChoirOfGearsLayout.Hall(map).Contains(x[turn], y[turn]), Is.True, "In the hall.");
            }
            // Along each turn's own direction from the middle, and the first point out that stands: a tenth of a unit nearer
            // does not.
            Assert.That((y[0], y[2], x[1], x[3]), Is.EqualTo((middle, middle, 0f, 0f)));
            Assert.That(x[0], Is.GreaterThan(ChestRule.PreferredDistance));
            Assert.That(x[2], Is.EqualTo(-x[0]), "The hall's mirror.");
            Assert.That(y[1], Is.GreaterThan(bellY + ChoirOfGearsLayout.DaisRadius), "North of the dais.");
            Assert.That(y[3], Is.LessThan(bellY - ChoirOfGearsLayout.DaisRadius), "South of the dais.");
            Assert.That(map.Contains(x[0] - .1f, middle, OpenMap.SpawnMargin), Is.False);
            Assert.That(map.Contains(0f, y[1] - .1f, OpenMap.SpawnMargin), Is.False);
            Assert.That(map.Contains(0f, y[3] + .1f, OpenMap.SpawnMargin), Is.False);
            // ChestRule.SpotFor reads them through the sites, the turn by the room's index.
            for (int room = 0; room < 8; room++)
            {
                ChestRule.SpotFor(room, sites.Geometry(), out float cx, out float cy);
                Assert.That((Bits(cx), Bits(cy)), Is.EqualTo((Bits(x[room % 4]), Bits(y[room % 4]))));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => sites.ChestSpot(-1, out _, out _));
            Assert.Throws<ArgumentNullException>(() => OpenMapSites.ChestRing(null, x, y));
            Assert.Throws<ArgumentException>(() => OpenMapSites.ChestRing(map, new float[3], y));

            // A map with no floor round its middle for a turn (a corridor) leaves that turn to ChestRule's own ring.
            var corridor = new OpenMapSites(new OpenMapLayout("x", "Corridor", new[]
            {
                "########", "###G.###", "###..###", "###..###", "###..###", "###E.###", "########"
            }, new[] { new OpenMapLayoutObject("G", 4, 2, 0), new OpenMapLayoutObject("E", 4, 6, 0) }, null, null, null).Build());
            Assert.That(corridor.ChestSpot(0, out float ox, out float oy), Is.False, "east of the corridor: wall");
            Assert.That((ox, oy), Is.EqualTo((0f, 0f)));
            ChestRule.SpotFor(0, corridor.Geometry(), out float rx, out float ry);
            Ring(0, corridor.Geometry(), out float ringX, out float ringY);
            Assert.That((Bits(rx), Bits(ry)), Is.EqualTo((Bits(ringX), Bits(ringY))));
        }

        // ---- The bell's two spots (NewFloorsFlowTests stands the hero on them) -------------------------------------------

        // The scene's flow tests (NewFloorsFlowTests) stand the hero on NewFloorSpots': the Choir's open lane and a pillar's
        // shadow, both on the floor with the hero's margin inside the hall - a toll's front strikes the first and passes the
        // second (BellRule.Reach, BellClock.Strikes); the Observatory's basin under a tide and its dry middle terrace.
        [Test]
        public void TheBellStrikesTheOpenLaneAndSparesThePillarsShadow()
        {
            OpenMap map = ChoirOfGearsLayout.Build();
            BellHall hall = ChoirOfGearsLayout.Hall(map);
            NewFloorSpots.Exposed(map, out float ex, out float ey);
            NewFloorSpots.Sheltered(map, out float sx, out float sy);
            Assert.That(map.Contains(ex, ey, HeroMotion.EdgeMargin), Is.True);
            Assert.That(map.Contains(sx, sy, HeroMotion.EdgeMargin), Is.True);
            Assert.That(BellRule.Reach(hall, hall.EndRadius, ex, ey), Is.EqualTo(BellReach.Struck));
            Assert.That(BellRule.Reach(hall, hall.EndRadius, sx, sy), Is.EqualTo(BellReach.Sheltered));
            var clock = new BellClock(hall);
            int exposed = 0, sheltered = 0, struck = 0, spared = 0;
            for (float t = 0f; t < BellRule.PeriodSeconds + 3f; t += Step)
            {
                clock.Step(Step);
                if (clock.Strikes(ref exposed, ex, ey))
                    struck++;
                int before = sheltered;
                if (clock.Strikes(ref sheltered, sx, sy))
                    struck += 100;
                else if (sheltered != before)
                    spared++;
            }
            Assert.That((struck, spared), Is.EqualTo((1, 1)), "One toll: the open lane struck once, the shadow passed once.");

            OpenMap observatory = AshenObservatoryLayout.Layout.Build();
            var tide = new AshTide(new AshTideLevers(), AshenObservatoryLayout.BasinSouthY, AshenObservatoryLayout.FirstBreakY);
            float holding = AshTideRule.FirstTideSeconds + 6f;
            foreach (float dx in new[] { 0f, 1.5f })
            {
                Assert.That(observatory.Contains(NewFloorSpots.InAshX + dx, NewFloorSpots.InAshY, HeroMotion.EdgeMargin), Is.True);
                Assert.That(observatory.Contains(NewFloorSpots.DryX + dx, NewFloorSpots.DryY, HeroMotion.EdgeMargin), Is.True);
                Assert.That(tide.InAsh(holding, 210f, NewFloorSpots.InAshX + dx, NewFloorSpots.InAshY), Is.True);
                Assert.That(tide.InAsh(holding, 210f, NewFloorSpots.DryX + dx, NewFloorSpots.DryY), Is.False);
                Assert.That(tide.InAsh(205f, 210f, NewFloorSpots.DryX + dx, NewFloorSpots.DryY), Is.False, "Not even the band's.");
            }
            Assert.That(observatory.Height(NewFloorSpots.InAshX, NewFloorSpots.InAshY), Is.Zero);
            Assert.That(observatory.Height(NewFloorSpots.DryX, NewFloorSpots.DryY), Is.EqualTo(OpenMap.LevelLift).Within(1e-5f));
            Assert.That(tide.Read(holding, 210f).Phase, Is.EqualTo(AshTidePhase.Holding));
            Assert.That(tide.Read(holding + 8f, 210f).Phase, Is.EqualTo(AshTidePhase.Holding), "Holding for the flows' measure.");
        }

        // ---- The horde's leash ----------------------------------------------------------------------------------------

        // The leash runs on every floor played on an open map, by its own walk - the new floors' and docs/65's open phase's -
        // and never on the court or a hall's rhombus.
        [Test]
        public void TheLeashRunsOnEveryOpenMapAndNowhereElse()
        {
            Assert.That(OpenMapRun.LeashNav(FoundryMap.Court), Is.Null, "Not on the court.");
            Assert.That(OpenMapRun.LeashNav(null), Is.Null, "Not on a hall's rhombus.");
            OpenMap choir = ChoirOfGearsLayout.Build();
            Assert.That(OpenMapRun.LeashNav(choir), Is.SameAs(choir.Nav));
            OpenMap observatory = AshenObservatoryLayout.Layout.Build();
            Assert.That(OpenMapRun.LeashNav(observatory), Is.SameAs(observatory.Nav));
            OpenMap crane = OpenMapStart.Build("A");
            Assert.That(OpenMapRun.LeashNav(crane), Is.SameAs(crane.Nav), "docs/65's open phase as before.");
        }

        // On the Choir, a horde enemy left in the west chapel while the hero fights in the east one - farther than the leash
        // on foot round the bell - leaves after LeashSeconds standing there; one walking in toward the hero from as far is
        // never taken (B4a's guard: nearer than it has ever been); and on the Observatory one left on the north terrace's far
        // corner while the hero holds the basin leaves too.
        [Test]
        public void AnEnemyLeftBehindLeavesAndOneStillClosingStays()
        {
            OpenMap map = ChoirOfGearsLayout.Build();
            OpenMapNav nav = OpenMapRun.LeashNav(map);
            float heroX = ChoirOfGearsLayout.FloorX(map, 26), heroY = ChoirOfGearsLayout.FloorY(map, 0);
            float leftX = ChoirOfGearsLayout.FloorX(map, -26), leftY = heroY;
            int walk = nav.PathCost(leftX, leftY, heroX, heroY);
            Assert.That(walk, Is.GreaterThan((int)(OpenMapNav.LeashUnits * OpenMapField.Unit)), "Chapel to chapel is past the leash.");
            Assert.That(Frames(walk, OpenMapNav.LeashSeconds - .1f), Is.False, "Not before its seconds...");
            Assert.That(Frames(walk, OpenMapNav.LeashSeconds + 2 * Step), Is.True, "...and gone once they are up.");

            // Walking in: its walk shorter every frame, from as far - never taken, however long the walk in.
            int nearest = OpenMapField.Unreached;
            float seconds = 0f;
            bool taken = false;
            for (int frame = 0; frame < 600 && !taken; frame++)
                taken = OpenMapRun.StepLeash(walk - frame / 4, ref nearest, ref seconds, Step);
            Assert.That(taken, Is.False, "Still closing: never taken.");

            OpenMap observatory = AshenObservatoryLayout.Layout.Build();
            OpenMapNav terraces = OpenMapRun.LeashNav(observatory);
            int far = terraces.PathCost(-19.5f, 46.5f, 17.5f, 10.5f);
            Assert.That(far, Is.GreaterThan((int)(OpenMapNav.LeashUnits * OpenMapField.Unit)), "Up two terraces is past the leash.");
            Assert.That(Frames(far, OpenMapNav.LeashSeconds + 2 * Step), Is.True);
            int near = terraces.PathCost(14.5f, 12.5f, 17.5f, 10.5f);
            Assert.That(Frames(near, 10f), Is.False, "Within the leash it stays.");
        }

        // Whether an enemy whose walk stays at walk is taken within seconds of frames.
        private static bool Frames(int walk, float seconds)
        {
            int nearest = OpenMapField.Unreached;
            float held = 0f;
            for (float t = 0f; t < seconds; t += Step)
                if (OpenMapRun.StepLeash(walk, ref nearest, ref held, Step))
                    return true;
            return false;
        }
    }
}
