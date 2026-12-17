using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B1: the open map's pure body (OpenMap) and its navigation (OpenMapNav). The cell byte; the floor-aligned
    // cells; the walkers' square clearance - the hero stops 0.6 inside every edge, a ledge is a wall and a ramp's ends are
    // a walk; the swept square; the hero's slide; the ramp's height; the jump's landing (across a gap, down a lip only, the
    // assist); the walkers' lattice and its fields; the pursuit round by the ramp; the stopping point that sees the hero;
    // the spawn ring by path; the leash.
    public sealed class OpenMapTests
    {
        private const float Margin = HeroMotion.EdgeMargin;

        // A test grid in the owner's way, first row north: # wall, L lava, a space void, . and 1-5 floor at that level, a-e
        // a ramp rising north to level 1-5, v a lip at level 1 and w one at level 2, H a level-0 edge mouth.
        private static OpenMap Grid(string[] rows, IList<OpenMapSite> sites = null)
        {
            int columns = rows[0].Length, count = rows.Length;
            var cells = new byte[columns * count];
            for (int y = 0; y < count; y++)
                for (int x = 0; x < columns; x++)
                {
                    char g = rows[y][x];
                    byte cell;
                    if (g == '#') cell = OpenMap.Pack(OpenMapCell.Solid, 0);
                    else if (g == ' ') cell = OpenMap.Pack(OpenMapCell.Void, 0);
                    else if (g == 'L') cell = OpenMap.Pack(OpenMapCell.Lava, 0);
                    else if (g == '.') cell = OpenMap.Pack(OpenMapCell.Floor, 0);
                    else if (g >= '1' && g <= '5') cell = OpenMap.Pack(OpenMapCell.Floor, g - '0');
                    else if (g >= 'a' && g <= 'e') cell = OpenMap.Pack(OpenMapCell.Ramp, g - 'a' + 1);
                    else if (g == 'v') cell = OpenMap.Pack(OpenMapCell.Floor, 1, lip: true);
                    else if (g == 'w') cell = OpenMap.Pack(OpenMapCell.Floor, 2, lip: true);
                    else if (g == 'H') cell = OpenMap.Pack(OpenMapCell.Floor, 0, mouth: true);
                    else throw new ArgumentException("No glyph " + g);
                    cells[(count - 1 - y) * columns + x] = cell;
                }
            return new OpenMap("test", columns, count, cells, sites);
        }

        // The floor point at the centre of a test grid's cell (x across from the west, y down from the north).
        private static void At(OpenMap map, float x, float y, out float fx, out float fy)
        {
            fx = x + .5f + map.OriginX;
            fy = map.Rows - y - .5f + map.OriginY;
        }

        // Level 1 to the north, level 0 to the south: a ramp of three columns between lava joins them on the west; to the
        // east they meet at a bare ledge (row 6 over row 7).
        private static readonly string[] Terraces =
        {
            "############",
            "#1111111111#",
            "#1111111111#",
            "#1111111111#",
            "#1111111111#",
            "#LaaaL11111#",
            "#LaaaL11111#",
            "#LaaaL.....#",
            "#..........#",
            "#..........#",
            "#..........#",
            "############",
        };

        // Level 2 above a lip (w) and a lava row; level 1 below it with a one-cell lava gap and, further south, a wall cell.
        private static readonly string[] Lip =
        {
            "##########",
            "#22222222#",
            "#22222222#",
            "#wwwwLL22#",
            "#LLLLLLLL#",
            "#11111111#",
            "#11111111#",
            "#111L1111#",
            "#11111111#",
            "#111#1111#",
            "#11111111#",
            "##########",
        };

        // A level-1 plateau over a lowland, lava between them but for a ramp at the far east.
        private static string[] Plateau()
        {
            var rows = new List<string> { new string('#', 36) };
            for (int i = 0; i < 8; i++)
                rows.Add("#" + new string('1', 34) + "#");
            rows.Add("#" + new string('L', 31) + "aaa#");
            rows.Add("#" + new string('L', 31) + "aaa#");
            for (int i = 0; i < 8; i++)
                rows.Add("#" + new string('.', 34) + "#");
            rows.Add(new string('#', 36));
            return rows.ToArray();
        }

        // ---- The byte and the axes -----------------------------------------------------------------------------------

        [Test]
        public void TheByteCarriesKindLevelLipAndMouth()
        {
            for (int kind = 0; kind <= (int)OpenMapCell.Ramp; kind++)
                for (int level = 0; level <= OpenMap.MaxLevel; level++)
                {
                    byte cell = OpenMap.Pack((OpenMapCell)kind, level);
                    Assert.That(OpenMap.KindOf(cell), Is.EqualTo((OpenMapCell)kind));
                    Assert.That(OpenMap.LevelOf(cell), Is.EqualTo(level));
                    Assert.That(OpenMap.IsLip(cell) || OpenMap.IsMouth(cell), Is.False);
                }
            byte lip = OpenMap.Pack(OpenMapCell.Floor, 1, lip: true), mouth = OpenMap.Pack(OpenMapCell.Floor, 2, mouth: true);
            Assert.That(OpenMap.IsLip(lip) && !OpenMap.IsMouth(lip) && OpenMap.LevelOf(lip) == 1, Is.True);
            Assert.That(OpenMap.IsMouth(mouth) && !OpenMap.IsLip(mouth) && OpenMap.LevelOf(mouth) == 2, Is.True);
            Assert.That(OpenMap.IsWalkable(OpenMap.Pack(OpenMapCell.Floor, 0)) && OpenMap.IsWalkable(OpenMap.Pack(OpenMapCell.Ramp, 1)), Is.True);
            Assert.That(OpenMap.IsWalkable(OpenMap.Pack(OpenMapCell.Lava, 0)) || OpenMap.IsWalkable(OpenMap.Pack(OpenMapCell.Solid, 0)), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => OpenMap.Pack(OpenMapCell.Floor, 6));

            byte[] Cells(byte one) { var c = new byte[9]; for (int i = 0; i < 9; i++) c[i] = OpenMap.Pack(OpenMapCell.Floor, 0); c[4] = one; return c; }
            Assert.Throws<ArgumentException>(() => new OpenMap("bad", 3, 3, Cells((byte)((int)OpenMapCell.Ramp << OpenMap.KindShift | OpenMap.LipBit | 1))), "Only a floor carries a lip.");
            Assert.Throws<ArgumentException>(() => new OpenMap("bad", 3, 3, Cells(OpenMap.Pack(OpenMapCell.Ramp, 0))), "A ramp rises from the level below its own.");
            Assert.Throws<ArgumentException>(() => new OpenMap("bad", 3, 3, Cells((byte)(5 << OpenMap.KindShift))), "No sixth kind.");
            Assert.Throws<ArgumentException>(() => new OpenMap("bad", 3, 3, Cells((byte)(3 << OpenMap.KindShift | 6))), "No level 6.");
            Assert.Throws<ArgumentOutOfRangeException>(() => new OpenMap("big", 65, 84, new byte[65 * 84]), "64 x 96 at most (docs/66 C1).");
        }

        [Test]
        public void CellsLieOnTheFloorsOwnAxes()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            Assert.That(map.Columns, Is.EqualTo(36));
            Assert.That(map.Rows, Is.EqualTo(84));
            // Cell (c, r) covers x in [c - 18, c - 17) and y in [r, r + 1): docs/65 2.2.
            Assert.That(map.CentreX(0), Is.EqualTo(-17.5f));
            Assert.That(map.CentreX(35), Is.EqualTo(17.5f));
            Assert.That(map.CentreY(0), Is.EqualTo(.5f));
            Assert.That(map.ColumnOf(-18f), Is.EqualTo(0));
            Assert.That(map.ColumnOf(17.99f), Is.EqualTo(35));
            Assert.That(map.RowOf(83.5f), Is.EqualTo(83));
            // The owner's E (18; 81), south, is row 3; the stair S (18; 4), north, row 80.
            int entry = map.SiteIndex(OpenMapSiteKind.Entry, 1), stair = map.SiteIndex(OpenMapSiteKind.Stair, 1);
            Assert.That(map.Sites[entry].Row, Is.EqualTo(3));
            Assert.That(map.Sites[stair].Row, Is.EqualTo(80));
            Assert.That(map.Sites[entry].X, Is.EqualTo(-.5f));
            Assert.That(map.Sites[entry].Y, Is.EqualTo(3.5f));
            OpenMapLayout.ToFloor(map, 18f, 81f, out float x, out float y);
            Assert.That(x, Is.EqualTo(-.5f));
            Assert.That(y, Is.EqualTo(3.5f));
            Assert.That(map.Sites[stair].Y, Is.GreaterThan(map.Sites[entry].Y), "North is up the screen: the stair lies at a larger floor y.");
        }

        // ---- Standing and walking ------------------------------------------------------------------------------------

        [Test]
        public void TheHeroStopsAMarginInsideEveryEdge()
        {
            OpenMap map = Grid(new[] { "#######", "#LLLLL#", "#L...L#", "#L...L#", "#L...L#", "#LLLLL#", "#######" });
            At(map, 3, 3, out float cx, out float cy);
            Assert.That(map.Contains(cx, cy, Margin), Is.True, "The middle of a three-cell floor.");
            // The floor spans one and a half units either side of the middle: the hero stands 0.9 off it, not 0.91.
            Assert.That(map.Contains(cx + .9f - 1e-3f, cy, Margin), Is.True);
            Assert.That(map.Contains(cx + .91f, cy, Margin), Is.False);
            Assert.That(map.Contains(cx, cy - .91f, Margin), Is.False);
            Assert.That(map.Contains(cx + 1.4f, cy, 0f), Is.True, "Without a margin the point itself.");
            Assert.That(map.Contains(cx + 1.6f, cy, 0f), Is.False, "Lava is no floor.");
            Assert.That(map.Contains(-100f, cy, Margin), Is.False, "Off the map.");
            // Touching a boundary blocks (the seam): exactly a margin off the edge the square touches the lava.
            float edge = map.ColumnOf(cx) + 2 + map.OriginX;
            Assert.That(map.Contains(edge - Margin, cy, Margin), Is.False);
            Assert.That(map.IsStoppingPoint(cx + .5f, cy, cx, cy, Margin), Is.True);
        }

        [Test]
        public void ALedgeIsAWallAndARampIsAWalk()
        {
            OpenMap map = Grid(Terraces);
            // Rows from the north: 4 and 5 are level 1 over the ramp's top; 7 and 8 level 0 under its bottom.
            int top = map.Rows - 1 - 4, rampTop = map.Rows - 1 - 5, rampBottom = map.Rows - 1 - 7, below = map.Rows - 1 - 8;
            Assert.That(map.Linked(3, top, 3, rampTop), Is.True, "The ramp's top meets its level.");
            Assert.That(map.Linked(3, rampBottom, 3, below), Is.True, "The ramp's bottom meets the level below.");
            Assert.That(map.Linked(2, rampTop, 3, rampTop), Is.True, "Across one ramp.");
            Assert.That(map.Linked(3, rampTop, 3, rampTop - 1), Is.True, "Down one ramp.");
            // The bare ledge east: level 1 (row 6 from the north) over level 0 (row 7), along floor y = ledgeLow + 1.
            int ledgeHigh = map.Rows - 1 - 6, ledgeLow = map.Rows - 1 - 7;
            Assert.That(map.Linked(8, ledgeHigh, 8, ledgeLow), Is.False, "Two floors of two levels: a ledge.");
            At(map, 8, 6, out float hx, out _);
            float ledge = ledgeLow + 1 + map.OriginY;
            Assert.That(map.Contains(hx, ledge + Margin + 1e-3f, Margin), Is.True, "On the high side, a margin off the ledge.");
            Assert.That(map.Contains(hx, ledge + Margin - .01f, Margin), Is.False, "A square across the ledge.");
            Assert.That(map.Contains(hx, ledge - Margin - 1e-3f, Margin), Is.True, "On the low side, a margin off it.");
            Assert.That(map.Segment(hx, ledge + 1f, hx, ledge - 1f, Margin), Is.False, "No walk across the ledge.");
            At(map, 3, 3, out float upX, out float upY);
            At(map, 3, 9, out float downX, out float downY);
            Assert.That(map.Segment(upX, upY, downX, downY, Margin), Is.True, "Straight down the ramp.");
            // A ramp's side against a floor is a ledge too.
            OpenMap side = Grid(new[] { "#######", "#11111#", "#a1111#", "#a....#", "#.....#", "#######" });
            Assert.That(side.Linked(1, 3, 2, 3), Is.False, "A ramp's side.");
            Assert.That(side.Linked(1, 3, 1, 4), Is.True, "Its top.");
        }

        [Test]
        public void TheSweptSquareCatchesAGapBetweenItsCorners()
        {
            // One lava cell in the middle of five floor rows. A walker on that row's centre line stands clear of it at
            // either end, and its square's corners run along the rows above and below: four corner rays alone would miss
            // the lava a margin over half a cell lets the square's middle sweep over (docs/65 2.2's "the four rays").
            OpenMap map = Grid(new[] { "##########", "#........#", "#........#", "#....L...#", "#........#", "#........#", "##########" });
            At(map, 2, 3, out float x0, out float y0);
            At(map, 7, 3, out float x1, out float y1);
            Assert.That(map.Contains(x0, y0, Margin) && map.Contains(x1, y1, Margin), Is.True);
            Assert.That(map.Segment(x0, y0, x1, y1, Margin), Is.False, "The sweep crosses the lava between its corner rays.");
            // The lava's west edge lies 2.5 east of the start: the walk is clear to 0.6 short of it.
            Assert.That(map.Segment(x0, y0, x0 + 1.89f, y0, Margin), Is.True, "Up to a margin from it the walk is clear.");
            Assert.That(map.Segment(x0, y0, x0 + 1.91f, y0, Margin), Is.False);
            At(map, 2, 1.6f, out float nx, out float ny);
            At(map, 7, 1.6f, out float ex, out float ey);
            Assert.That(map.Segment(nx, ny, ex, ey, Margin), Is.True, "Past the lava's row and the margin, clear.");
        }

        [Test]
        public void MoveSlidesAlongAnEdgeAndNeverLeavesTheGround()
        {
            OpenMap map = Grid(new[] { "#######", "#.....#", "#.....#", "#.....#", "#######" });
            At(map, 3, 2, out float x, out float y);
            float startX = x;
            // North-east into the north wall: the north part stops at the margin, the east part goes on.
            for (int i = 0; i < 30; i++)
                map.Move(ref x, ref y, .1f, .1f, Margin);
            Assert.That(map.Contains(x, y, Margin), Is.True);
            Assert.That(x, Is.GreaterThan(startX + 1f), "The hero slides east along the wall.");
            Assert.That(y, Is.EqualTo(map.Rows - 1 - .6f).Within(.16f), "It stops a margin inside the north edge.");

            // A seeded random walk over layout A's whole ground never leaves it.
            OpenMap a = OpenMapLayouts.CraneWay.Build();
            OpenMapSite e = a.Sites[a.SiteIndex(OpenMapSiteKind.Entry, 1)];
            float hx = e.X, hy = e.Y;
            var random = new Random(65);
            double heading = 0;
            for (int step = 0; step < 20000; step++)
            {
                heading += (random.NextDouble() - .5) * .6;
                a.Move(ref hx, ref hy, (float)Math.Cos(heading) * 3.5f / 60f, (float)Math.Sin(heading) * 3.5f / 60f, Margin);
                Assert.That(a.Contains(hx, hy, Margin), Is.True, "Step " + step);
            }
        }

        [Test]
        public void HeightRunsUpTheRampAndLevelsAreFlat()
        {
            OpenMap map = Grid(Terraces);
            Assert.That(map.RampCount, Is.EqualTo(1));
            At(map, 3, 6, out float x, out float y);
            // The ramp's rows 5-7 from the north: its south edge at row 7's, its north edge at row 5's.
            float south = map.Rows - 1 - 7, north = map.Rows - 1 - 5 + 1;
            Assert.That(map.Level(x, south + 1e-4f), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(map.Level(x, north - 1e-4f), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(map.Level(x, (south + north) / 2f), Is.EqualTo(.5f).Within(1e-3f));
            Assert.That(map.Height(x, (south + north) / 2f), Is.EqualTo(.5f * OpenMap.LevelLift).Within(1e-4f));
            At(map, 8, 2, out x, out y);
            Assert.That(map.Level(x, y), Is.EqualTo(1f));
            Assert.That(map.Height(x, y), Is.EqualTo(OpenMap.LevelLift));
            At(map, 8, 9, out x, out y);
            Assert.That(map.Level(x, y), Is.EqualTo(0f));
        }

        // ---- The jump ------------------------------------------------------------------------------------------------

        [Test]
        public void TheJumpLandsAcrossAGapAndDownALipOnly()
        {
            OpenMap map = Grid(Lip);
            // The lip's row (3 from the north) has its south edge on the lava row; the level-1 floor's north edge below it.
            float lipEdge = map.Rows - 1 - 3, lowerEdge = lipEdge - 1f;
            At(map, 2, 0, out float x, out _);
            float takeOff = lipEdge + Margin + .01f, landing = lowerEdge - Margin - .01f;
            Assert.That(takeOff - landing, Is.EqualTo(2.22f).Within(1e-4f), "1.0 of lava and the margin each side.");
            Assert.That(map.CanLand(x, takeOff, x, landing), Is.True, "Down off the lip across the gap.");
            Assert.That(map.CanLand(x, takeOff + .18f, x, takeOff + .18f - 2.4f), Is.True, "The full range.");
            Assert.That(map.CanLand(x, takeOff, x, landing + .2f), Is.False, "Inside the far edge's margin.");
            Assert.That(map.CanLand(x, landing, x, takeOff), Is.False, "No climbing.");
            Assert.That(map.CanLand(x, takeOff + 1f, x, landing - 1f), Is.True, "The range is the jump's own: the map answers the landing alone.");
            // The same drop where the edge carries no lip.
            At(map, 7, 0, out float plainX, out _);
            Assert.That(map.CanLand(plainX, takeOff, plainX, landing), Is.False, "Down only over a lip.");
            // One lava cell between two level-1 floors: a jump at one level; a wall cell: none.
            At(map, 3, 7, out float gx, out float gy);
            float before = map.ColumnOf(gx) + 1 + map.OriginX - Margin - .01f, after = before + 1f + 2f * Margin + .02f;
            Assert.That(map.CanLand(before, gy, after, gy), Is.True, "Across the gap at one level.");
            Assert.That(map.Contains(before, gy, Margin) && map.Contains(after, gy, Margin), Is.True);
            At(map, 3, 9, out _, out float wy);
            Assert.That(map.Contains(before, wy, Margin) && map.Contains(after, wy, Margin), Is.True);
            Assert.That(map.CanLand(before, wy, after, wy), Is.False, "Never through a wall.");

            // Void is flown over as lava is; the map's own edge is not.
            OpenMap open = Grid(new[] { "#########", "#.......#", "#...#...#", "#.......#", "#... ...#", "#.......#", "#########" });
            At(open, 3, 4, out float vx, out float vy);
            float fromX = open.ColumnOf(vx) + 1 + open.OriginX - Margin - .01f, toX = fromX + 1f + 2f * Margin + .02f;
            Assert.That(open.Contains(fromX, vy, Margin) && open.Contains(toX, vy, Margin), Is.True);
            Assert.That(open.CanLand(fromX, vy, toX, vy), Is.True, "Over a void cell.");
            Assert.That(open.Contains(fromX, vy + 2f, Margin) && open.Contains(toX, vy + 2f, Margin), Is.True);
            Assert.That(open.CanLand(fromX, vy + 2f, toX, vy + 2f), Is.False, "Not through a wall.");
        }

        // ---- The lattice and its fields --------------------------------------------------------------------------------

        [Test]
        public void TheLatticeIsExactForTheWalkersMargin()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMap map = layout.Build();
                int moves = 0;
                for (int node = 0; node < map.NodeCount; node++)
                {
                    bool stands = map.Contains(map.NodeX(node), map.NodeY(node), Margin);
                    Assert.That(map.Clear(node), Is.EqualTo(stands), layout.Key + ": a node is clear where the walker stands on it, node " + node);
                    int allowed = map.Moves(node);
                    for (int d = 0; d < OpenMap.Directions; d++)
                    {
                        int next = map.Step(node, d);
                        bool walk = map.Clear(node) && map.Clear(next) &&
                                    map.Segment(map.NodeX(node), map.NodeY(node), map.NodeX(next), map.NodeY(next), Margin);
                        Assert.That((allowed & (1 << d)) != 0, Is.EqualTo(walk), layout.Key + ": a lattice move is exactly a walk, node " + node + " direction " + d);
                        if (walk)
                            moves++;
                    }
                }
                Assert.That(moves, Is.GreaterThan(8000));
                Assert.That(map.ClearNodes, Is.GreaterThan(1200));
            }
        }

        [Test]
        public void AStandingWalkerRoundsToAClearNode()
        {
            OpenMap map = OpenMapLayouts.BrokenSpine.Build();
            var random = new Random(84);
            int tried = 0;
            while (tried < 5000)
            {
                float x = (float)(random.NextDouble() * map.Columns) + map.OriginX, y = (float)(random.NextDouble() * map.Rows) + map.OriginY;
                if (!map.Contains(x, y, Margin))
                    continue;
                tried++;
                int node = map.NodeOf(x, y);
                Assert.That(map.Clear(node), Is.True, $"({x}, {y}) rounds to a clear node");
                Assert.That(map.EntryNode(x, y), Is.EqualTo(node));
            }
        }

        [Test]
        public void TheFieldCountsTenAStepAndFourteenADiagonal()
        {
            OpenMap map = Grid(new[] { "##########", "#........#", "#........#", "#........#", "#........#", "#........#", "##########" });
            var nav = new OpenMapNav(map);
            int goal = map.NodeOf(map.OriginX + 2f, map.OriginY + 2f);
            var field = new OpenMapField(map.NodeCount);
            nav.Build(field, goal);
            Assert.That(field[goal], Is.EqualTo(0));
            Assert.That(field[goal + 3], Is.EqualTo(30));
            Assert.That(field[goal + 2 * map.NodeColumns + 2], Is.EqualTo(28));
            Assert.That(field[goal + map.NodeColumns + 3], Is.EqualTo(34));
            Assert.That(field[0], Is.EqualTo(OpenMapField.Unreached), "A corner of the wall.");
            Assert.That(field.Units(goal + 3), Is.EqualTo(3f));
            // Down the field every step is cheaper, to the goal.
            int at = goal + 3 * map.NodeColumns + 5, steps = 0;
            while (field[at] > 0)
            {
                int next = nav.Downhill(field, at);
                Assert.That(field[next], Is.LessThan(field[at]));
                at = next;
                steps++;
            }
            Assert.That(at, Is.EqualTo(goal));
            Assert.That(steps, Is.EqualTo(5), "Three diagonals and two straight.");
        }

        [Test]
        public void FieldsAreSymmetricAndAFunctionOfTheGoalAlone()
        {
            OpenMap map = OpenMapLayouts.CrossScaffold.Build();
            var nav = new OpenMapNav(map);
            var clear = new List<int>();
            for (int node = 0; node < map.NodeCount; node++)
                if (map.Clear(node))
                    clear.Add(node);
            var random = new Random(3);
            var a = new OpenMapField(map.NodeCount);
            var b = new OpenMapField(map.NodeCount);
            for (int pair = 0; pair < 40; pair++)
            {
                int from = clear[random.Next(clear.Count)], to = clear[random.Next(clear.Count)];
                nav.Build(a, from);
                nav.Build(b, to);
                Assert.That(a[to], Is.EqualTo(b[from]), "A walk costs the same both ways.");
            }
            nav.Build(a, clear[17]);
            uint first = a.Checksum();
            nav.Build(b, clear[900]);
            nav.Build(a, clear[600]);
            nav.Build(a, clear[17]);
            Assert.That(a.Checksum(), Is.EqualTo(first), "The same goal gives the same field whatever was built before.");
        }

        [Test]
        public void ABoundedFieldStopsAtItsBound()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var nav = new OpenMapNav(map);
            int goal = map.EntryNode(map.Sites[map.SiteIndex(OpenMapSiteKind.Anvil, 3)].X, map.Sites[map.SiteIndex(OpenMapSiteKind.Anvil, 3)].Y);
            var whole = new OpenMapField(map.NodeCount);
            var bounded = new OpenMapField(map.NodeCount);
            nav.Build(whole, goal);
            nav.Build(bounded, goal, 120);
            int reached = 0;
            for (int node = 0; node < map.NodeCount; node++)
            {
                if (whole[node] <= 120)
                {
                    Assert.That(bounded[node], Is.EqualTo(whole[node]));
                    reached++;
                }
                else
                    Assert.That(bounded[node], Is.EqualTo(OpenMapField.Unreached));
            }
            Assert.That(reached, Is.GreaterThan(100));
        }

        [Test]
        public void TheFieldGoesRoundByTheRamp()
        {
            OpenMap map = Grid(Terraces);
            var nav = new OpenMapNav(map);
            At(map, 8, 5, out float hx, out float hy);
            At(map, 8, 8, out float ex, out float ey);
            Assert.That(ey, Is.EqualTo(hy - 3f));
            float path = nav.PathUnits(ex, ey, hx, hy);
            Assert.That(path, Is.GreaterThan(10f), "Three units by the line across the ledge, round by the ramp on foot.");
            Assert.That(path, Is.LessThan(20f));
        }

        [Test]
        public void TheHerosFieldIsRebuiltOnlyWhenTheHerosNodeChanges()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var nav = new OpenMapNav(map);
            OpenMapSite e = map.Sites[map.SiteIndex(OpenMapSiteKind.Entry, 1)];
            Assert.That(nav.TrackHero(e.X, e.Y), Is.True);
            Assert.That(nav.TrackHero(e.X + .2f, e.Y + .2f), Is.False, "Inside the same node's box.");
            Assert.That(nav.Rebuilds, Is.EqualTo(1));
            Assert.That(nav.TrackHero(e.X + 1f, e.Y), Is.True, "The next node.");
            Assert.That(nav.Rebuilds, Is.EqualTo(2));
            Assert.That(nav.HeroField[map.EntryNode(e.X + 1f, e.Y)], Is.EqualTo(0));
            Assert.That(nav.TrackHero(e.X, e.Y), Is.False, "Back to a node whose field is kept.");
            Assert.That(nav.HeroField.Goal, Is.EqualTo(map.EntryNode(e.X, e.Y)));
            nav.FieldBound = 240;
            Assert.That(nav.TrackHero(e.X + 1f, e.Y), Is.True, "A new bound rebuilds.");
            Assert.That(nav.TrackHero(-100f, -100f), Is.False, "Off the map the last field stays.");
            Assert.That(nav.HeroField.Goal, Is.EqualTo(map.EntryNode(e.X + 1f, e.Y)));
        }

        [Test]
        public void APilotsGoalNeverRebuildsTheHerosField()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            OpenMapNav nav = map.Nav;
            OpenMapSite e = map.Sites[map.SiteIndex(OpenMapSiteKind.Entry, 1)], a3 = map.Sites[map.SiteIndex(OpenMapSiteKind.Anvil, 3)];
            nav.TrackHero(e.X, e.Y);
            IPursuit enemies = map.NewPursuit(), pilot = map.NewPursuit();
            int built = nav.Rebuilds;
            for (int frame = 0; frame < 100; frame++)
            {
                // An enemy round the corner asks its way to the hero, the hero's pilot its way to the third anvil, which it
                // does not see from the start: each frame, both.
                float tx = e.X, ty = e.Y;
                enemies.Target(e.X + 10f, e.Y + 6f, e.X, e.Y, ref tx, ref ty);
                Assert.That(tx != e.X || ty != e.Y, Is.True, "The enemy is sent round the corner.");
                float px = a3.X, py = a3.Y;
                pilot.Target(e.X, e.Y, a3.X, a3.Y, ref px, ref py);
                Assert.That(px != a3.X || py != a3.Y, Is.True, "The pilot is sent by the way.");
                Assert.That(map.Segment(e.X, e.Y, px, py, Margin), Is.True);
                Assert.That(map.Leashed(e.X + 2f, e.Y + 6f, e.X, e.Y), Is.False);
            }
            Assert.That(nav.Rebuilds - built, Is.EqualTo(1), "The anvil's field is built once beside the hero's, never in turn with it.");
            Assert.That(nav.HeroField.Goal, Is.EqualTo(map.EntryNode(e.X, e.Y)));
        }

        // ---- Pursuit and the stopping point ----------------------------------------------------------------------------

        [Test]
        public void APursuerWalksRoundByTheRampAndNeverOffALedge()
        {
            OpenMap map = Grid(Terraces);
            var nav = new OpenMapNav(map);
            OpenMapPursuit pursuit = nav.NewPursuit();
            At(map, 8, 5, out float hx, out float hy);
            At(map, 8, 8, out float x, out float y);
            const float speed = 2.2f, frame = 1f / 60f;
            float walked = 0f, startLevel = map.Level(x, y);
            bool arrived = false;
            for (int i = 0; i < 60 * 30 && !arrived; i++)
            {
                float tx = hx, ty = hy;
                pursuit.Target(x, y, hx, hy, ref tx, ref ty);
                float dx = tx - x, dy = ty - y, remaining = (float)Math.Sqrt(dx * dx + dy * dy);
                if (remaining < 1e-4f)
                    break;
                float stride = Math.Min(remaining, speed * frame);
                float nx = x + dx / remaining * stride, ny = y + dy / remaining * stride;
                if (!map.Segment(x, y, nx, ny, Margin))
                    continue;
                Assert.That(Math.Abs(map.Level(nx, ny) - map.Level(x, y)), Is.LessThan(.1f), "Never off a ledge.");
                walked += stride;
                x = nx;
                y = ny;
                arrived = (x - hx) * (x - hx) + (y - hy) * (y - hy) < 1.5f * 1.5f;
            }
            Assert.That(arrived, Is.True, "It reaches the hero.");
            Assert.That(startLevel, Is.EqualTo(0f));
            Assert.That(map.Level(x, y), Is.EqualTo(1f), "On the hero's level.");
            Assert.That(walked, Is.GreaterThan(10f), "Round by the ramp, not across the three units of ledge.");
        }

        [Test]
        public void APursuerThatSeesItsPointWalksStraightAtIt()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var nav = new OpenMapNav(map);
            OpenMapPursuit pursuit = nav.NewPursuit();
            OpenMapSite e = map.Sites[map.SiteIndex(OpenMapSiteKind.Entry, 1)];
            float tx = e.X, ty = e.Y + 3f;
            pursuit.Target(e.X, e.Y + 6f, e.X, e.Y, ref tx, ref ty);
            Assert.That(tx, Is.EqualTo(e.X));
            Assert.That(ty, Is.EqualTo(e.Y + 3f));
            Assert.That(nav.Rebuilds, Is.EqualTo(0), "Nothing to look up.");
        }

        // PackMotion.TurnOntoPlatform as B0 makes it ask the seam: the point turned round the hero 5 degrees a step both
        // ways, up to half a turn, to the first that IsStoppingPoint holds for, the nearer to the enemy on a tie.
        private static bool Turn(IFloorMap map, float heroX, float heroY, float fromX, float fromY, ref float targetX, ref float targetY)
        {
            if (map.IsStoppingPoint(targetX, targetY, heroX, heroY, Margin))
                return true;
            float offsetX = targetX - heroX, offsetY = targetY - heroY;
            for (int step = 1; step <= 36; step++)
            {
                double angle = step * PackMotion.TurnStepDegrees * Math.PI / 180.0;
                float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                float ax = heroX + offsetX * cos - offsetY * sin, ay = heroY + offsetX * sin + offsetY * cos;
                float cx = heroX + offsetX * cos + offsetY * sin, cy = heroY - offsetX * sin + offsetY * cos;
                bool anticlockwise = map.IsStoppingPoint(ax, ay, heroX, heroY, Margin);
                bool clockwise = map.IsStoppingPoint(cx, cy, heroX, heroY, Margin);
                if (!anticlockwise && !clockwise)
                    continue;
                if (anticlockwise && clockwise)
                    anticlockwise = (ax - fromX) * (ax - fromX) + (ay - fromY) * (ay - fromY) <= (cx - fromX) * (cx - fromX) + (cy - fromY) * (cy - fromY);
                targetX = anticlockwise ? ax : cx;
                targetY = anticlockwise ? ay : cy;
                return true;
            }
            return false;
        }

        [Test]
        public void TheStoppingPointSeesTheHero()
        {
            OpenMap map = Grid(Terraces);
            At(map, 8, 6, out float hx, out float hy);
            hy -= .5f - Margin - .01f;
            Assert.That(map.Contains(hx, hy, Margin), Is.True, "The hero at the ledge's top.");
            // Its reach straight down the screen ends below the ledge: in reach by the line, a ramp's walk away on foot.
            float tx = hx, ty = hy - 1.5f;
            Assert.That(map.Contains(tx, ty, Margin), Is.True);
            Assert.That(map.IsStoppingPoint(tx, ty, hx, hy, Margin), Is.False, "On the floor, but across the ledge.");
            Assert.That(Turn(map, hx, hy, hx + 3f, hy - 3f, ref tx, ref ty), Is.True);
            Assert.That(map.IsStoppingPoint(tx, ty, hx, hy, Margin), Is.True);
            Assert.That(map.Level(tx, ty), Is.EqualTo(1f), "Turned onto the hero's level.");
            Assert.That(tx, Is.GreaterThan(hx), "On the enemy's side.");
            Assert.That((tx - hx) * (tx - hx) + (ty - hy) * (ty - hy), Is.EqualTo(1.5f * 1.5f).Within(1e-3f), "At the same reach.");
            // A point that stands is kept.
            float kx = hx - 1.5f, ky = hy + .5f;
            Assert.That(Turn(map, hx, hy, 0f, 0f, ref kx, ref ky), Is.True);
            Assert.That(kx, Is.EqualTo(hx - 1.5f));
            // The court's answer would have kept the first point: on the floor is all it asks.
            Assert.That(map.Contains(hx, hy - 1.5f, Margin), Is.True);
        }

        // ---- Spawns and the leash --------------------------------------------------------------------------------------

        [Test]
        public void TheSpawnRingIsByPathAndOffTheScreen()
        {
            OpenMap map = Grid(Plateau());
            var nav = new OpenMapNav(map);
            At(map, 5, 6, out float hx, out float hy);
            int spots = 0;
            for (int attempt = 0; attempt < OpenMapNav.HordeSpotAttempts; attempt++)
            {
                if (!nav.HordeSpot(0, attempt, hx, hy, out float x, out float y))
                    break;
                spots++;
                Assert.That(OpenMapNav.InView(map.NodeX(nav.HeroField.Goal), map.NodeY(nav.HeroField.Goal), x, y), Is.False, "Never in view.");
                nav.RingSpot(attempt, out int tier, out int cost);
                Assert.That(cost, Is.EqualTo(nav.HeroField[map.EntryNode(x, y)]));
                Assert.That(cost, Is.InRange(70, 160), "7-16 units of walk.");
                Assert.That(tier == 2 ? cost <= 120 : cost > 120, Is.True);
                // The lowland under the plateau lies 5-10 units away by the line, 40 and more on foot.
                Assert.That(map.Level(x, y), Is.EqualTo(1f), "Only the plateau is near on foot.");
            }
            Assert.That(spots, Is.GreaterThan(6));
            Assert.That(nav.RingCount(0) + nav.RingCount(1) + nav.RingCount(4), Is.EqualTo(0), "No mouths here.");
            Assert.Throws<ArgumentOutOfRangeException>(() => nav.HordeSpot(0, OpenMapNav.HordeSpotAttempts, hx, hy, out _, out _));
        }

        [Test]
        public void TheRingOffersMouthsFirstAndTurnsWithTheOrdinal()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var nav = new OpenMapNav(map);
            // The first walker node (in the lattice's order) with two mouths off the screen 7-12 units of walk away.
            float hx = 0f, hy = 0f;
            bool found = false;
            for (int node = 0; node < map.NodeCount && !found; node++)
            {
                if (!map.Clear(node))
                    continue;
                hx = map.NodeX(node);
                hy = map.NodeY(node);
                nav.TrackHero(hx, hy);
                found = nav.RingCount(0) >= 2;
            }
            Assert.That(found, Is.True, "Somewhere two mouths are near on foot and out of view.");
            Assert.That(nav.HordeSpot(0, 0, hx, hy, out float x0, out float y0), Is.True);
            nav.RingSpot(0, out int tier, out int cost);
            Assert.That(tier, Is.EqualTo(0), "A mouth before any plain floor.");
            Assert.That(cost, Is.InRange(70, 120));
            Assert.That(OpenMapNav.InView(hx, hy, x0, y0), Is.False);
            bool isMouth = false;
            foreach (OpenMapSite site in map.Sites)
                isMouth |= site.Kind == OpenMapSiteKind.Mouth && site.X == x0 && site.Y == y0;
            Assert.That(isMouth, Is.True);
            nav.HordeSpot(1, 0, hx, hy, out float x1, out float y1);
            Assert.That(x1 != x0 || y1 != y0, Is.True, "The next spawn's ordinal turns the ring.");
            // The owner's rule: mouths only.
            nav.SpawnOnFloor = false;
            for (int attempt = 0; attempt < OpenMapNav.HordeSpotAttempts && nav.HordeSpot(0, attempt, hx, hy, out _, out _); attempt++)
            {
                nav.RingSpot(attempt, out tier, out _);
                Assert.That(tier == 0 || tier == 1 || tier == 4, Is.True);
            }
            Assert.That(nav.RingCount(2) + nav.RingCount(3), Is.EqualTo(0));
            // The far mouths come nearest first.
            for (int i = nav.RingCount(0) + nav.RingCount(1) + 1; i < nav.RingCount(0) + nav.RingCount(1) + nav.RingCount(4); i++)
            {
                nav.RingSpot(i - 1, out _, out int before);
                nav.RingSpot(i, out _, out int after);
                Assert.That(after, Is.GreaterThanOrEqualTo(before));
            }
            // The same ring from a second nav: the ring is the map's and the hero's node's alone.
            var again = new OpenMapNav(map) { SpawnOnFloor = false };
            again.HordeSpot(3, 1, hx, hy, out float ax, out float ay);
            nav.HordeSpot(3, 1, hx, hy, out float bx, out float by);
            Assert.That(ax == bx && ay == by, Is.True);
        }

        [Test]
        public void TheLeashRetiresAnEnemyAfterTwoSecondsBeyondItsWalk()
        {
            OpenMap map = Grid(Plateau());
            var nav = new OpenMapNav(map);
            At(map, 5, 6, out float hx, out float hy);
            At(map, 5, 12, out float ex, out float ey);
            Assert.That(ey, Is.EqualTo(hy - 6f), "Six units below the hero by the line.");
            Assert.That(map.Leashed(ex, ey, hx, hy), Is.True, "Sixty on foot.");
            At(map, 12, 6, out float nx, out float ny);
            Assert.That(map.Leashed(nx, ny, hx, hy), Is.False);
            Assert.That(nav.PathUnits(nx, ny, hx, hy), Is.EqualTo(7f));
            float seconds = 0f;
            for (int i = 0; i < 3; i++)
                Assert.That(nav.StepLeash(ref seconds, ex, ey, hx, hy, .5f), Is.False);
            Assert.That(nav.StepLeash(ref seconds, ex, ey, hx, hy, .5f), Is.True, "Two seconds beyond.");
            Assert.That(nav.StepLeash(ref seconds, nx, ny, hx, hy, .5f), Is.False);
            Assert.That(seconds, Is.EqualTo(0f), "Back inside, the clock starts again.");
        }

        [Test]
        public void APackIsPlacedInSightAndApart()
        {
            IFloorMap map = OpenMapLayouts.CraneWay.Build();
            var open = (OpenMap)map;
            OpenMapSite k1 = open.Sites[open.SiteIndex(OpenMapSiteKind.KeeperStop, 1)];
            var slots = new EntryPlacement[5];
            map.PlacePack(2, 5, k1.X, k1.Y, 1.2f, slots);
            for (int i = 0; i < 5; i++)
            {
                Assert.That(map.Contains(slots[i].X, slots[i].Y, HeroMotion.EdgeMargin + .02f), Is.True);
                Assert.That(map.Segment(k1.X, k1.Y, slots[i].X, slots[i].Y, Margin), Is.True);
                Assert.That(slots[i].Side, Is.EqualTo(EntrySides.SideOf(2, i)));
                for (int j = 0; j < i; j++)
                    Assert.That(ArenaFloor.FloorDistanceSquared(slots[i].X, slots[i].Y, slots[j].X, slots[j].Y), Is.GreaterThanOrEqualTo(1.2f * 1.2f));
            }
        }

        // A pocket walled within the ring's 3.5 units in every straight line: the pack is drawn in toward the point it is
        // placed round - nearer rings in sight and apart, then in sight as far apart as the ground lets - and never throws.
        [Test]
        public void APackIsDrawnInWhereTheRingHasNoFloorInSight()
        {
            OpenMap map = Grid(new[]
            {
                "#######",
                "#.....#",
                "#.....#",
                "#.....#",
                "#.....#",
                "#######"
            });
            At(map, 3f, 2.5f, out float hx, out float hy);
            Assert.That((hx, hy), Is.EqualTo((0f, 3f)));
            var slots = new EntryPlacement[8];
            map.PlacePack(5, 3, hx, hy, .9f, slots);
            for (int i = 0; i < 3; i++)
            {
                Assert.That(map.Contains(slots[i].X, slots[i].Y, OpenMap.SpawnMargin), Is.True);
                Assert.That(map.Segment(hx, hy, slots[i].X, slots[i].Y, Margin), Is.True);
                Assert.That(slots[i].Side, Is.EqualTo(EntrySides.SideOf(5, i)));
                Assert.That(ArenaFloor.FloorDistanceSquared(slots[i].X, slots[i].Y, hx, hy), Is.LessThan(3.5f * 3.5f), "Drawn in.");
                for (int j = 0; j < i; j++)
                    Assert.That(ArenaFloor.FloorDistanceSquared(slots[i].X, slots[i].Y, slots[j].X, slots[j].Y), Is.GreaterThanOrEqualTo(.9f * .9f));
            }
            // More than the pocket holds apart: every slot still enters, in sight.
            map.PlacePack(5, 8, hx, hy, .9f, slots);
            for (int i = 0; i < 8; i++)
                Assert.That(map.Contains(slots[i].X, slots[i].Y, OpenMap.SpawnMargin) && map.Segment(hx, hy, slots[i].X, slots[i].Y, Margin), Is.True);
            Assert.Throws<ArgumentOutOfRangeException>(() => map.PlacePack(0, 1, float.NaN, hy, .9f, slots));
            Assert.Throws<ArgumentOutOfRangeException>(() => map.PlacePack(0, 1, hx, hy, -1f, slots));
            Assert.Throws<ArgumentOutOfRangeException>(() => map.PlacePack(0, 9, hx, hy, .9f, slots));
        }

        // Round every point a walker reaches on every map the game plays (the Outworks' three, the Choir of Gears, the Ashen
        // Observatory) - each lattice node the walk reaches from the entry and its box's four corners, 0.39 out - a wave
        // of eight enters for two turns of the ring, every slot on the floor with a spawn's margin and in sight of the hero.
        // Before the drawn-in slots, the Observatory's pocket beside its west stairway threw (AshenObservatoryTests).
        [Test]
        public void AWaveEntersRoundEveryPointAWalkerReaches()
        {
            var layouts = new List<OpenMapLayout>(OpenMapLayouts.All) { ChoirOfGearsLayout.Layout, AshenObservatoryLayout.Layout };
            var slots = new EntryPlacement[8];
            foreach (OpenMapLayout layout in layouts)
            {
                OpenMap map = layout.Build();
                OpenMapSite entry = map.Sites[map.SiteIndex(OpenMapSiteKind.Entry, 1)];
                var reached = new bool[map.NodeCount];
                var queue = new Queue<int>();
                int start = map.EntryNode(entry.X, entry.Y);
                reached[start] = true;
                queue.Enqueue(start);
                int points = 0;
                while (queue.Count > 0)
                {
                    int node = queue.Dequeue();
                    for (int d = 0; d < OpenMap.Directions; d++)
                        if ((map.Moves(node) & (1 << d)) != 0 && !reached[map.Step(node, d)])
                        {
                            reached[map.Step(node, d)] = true;
                            queue.Enqueue(map.Step(node, d));
                        }
                    for (int corner = 0; corner < 5; corner++)
                    {
                        float hx = map.NodeX(node) + (corner == 4 ? 0f : (corner & 1) == 0 ? -.39f : .39f);
                        float hy = map.NodeY(node) + (corner == 4 ? 0f : (corner & 2) == 0 ? -.39f : .39f);
                        Assert.That(map.Contains(hx, hy, Margin), Is.True, layout.Key + " " + hx + ", " + hy);
                        points++;
                        foreach (int ordinal in new[] { 0, 21 })
                        {
                            map.PlacePack(ordinal, 8, hx, hy, .9f, slots);
                            for (int i = 0; i < 8; i++)
                                if (!map.Contains(slots[i].X, slots[i].Y, OpenMap.SpawnMargin) || !map.Segment(hx, hy, slots[i].X, slots[i].Y, Margin))
                                    Assert.Fail(layout.Key + ": slot " + i + " round (" + hx + ", " + hy + "), ordinal " + ordinal);
                        }
                    }
                }
                Assert.That(points, Is.GreaterThan(1000), layout.Key);
            }
        }

        // docs/65 3.7's contract, asked through the seam as B0's callers will ask it.
        [Test]
        public void TheOpenMapAnswersTheSeamsContract()
        {
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                IFloorMap floor = layout.Build();
                var map = (OpenMap)floor;
                OpenMapSite e = map.Sites[map.SiteIndex(OpenMapSiteKind.Entry, 1)];
                Assert.That(floor.HordeSpotAttempts, Is.EqualTo(96));
                Assert.That(floor.Height(e.X, e.Y), Is.EqualTo(0f));
                OpenMapSite s = map.Sites[map.SiteIndex(OpenMapSiteKind.Stair, 1)];
                Assert.That(floor.Height(s.X, s.Y), Is.EqualTo(2f * OpenMap.LevelLift), "The stair stands two levels up.");
                Assert.That(floor.NewPursuit(), Is.Not.SameAs(floor.NewPursuit()), "A pursuit a pack.");
                // Every spawn spot the ring offers round every tenth walker node stands a spawn's margin, off the screen.
                for (int node = 0; node < map.NodeCount; node += 10)
                {
                    if (!map.Clear(node))
                        continue;
                    float hx = map.NodeX(node), hy = map.NodeY(node);
                    for (int attempt = 0; attempt < floor.HordeSpotAttempts; attempt++)
                    {
                        if (!floor.HordeSpot(node, attempt, hx, hy, out float x, out float y))
                            break;
                        Assert.That(floor.Contains(x, y, HeroMotion.EdgeMargin + .02f), Is.True, layout.Key + " node " + node + " attempt " + attempt);
                        Assert.That(OpenMapNav.InView(hx, hy, x, y), Is.False);
                    }
                }
                // Move never leaves the ground, the walker that starts on it.
                float mx = e.X, my = e.Y;
                Assert.That(floor.Move(ref mx, ref my, 30f, 0f, Margin), Is.True);
                Assert.That(floor.Contains(mx, my, Margin), Is.True);
            }
        }

        [Test]
        public void TheWalkDownTheFieldIsPulledStraight()
        {
            OpenMap map = OpenMapLayouts.CraneWay.Build();
            var nav = new OpenMapNav(map);
            OpenMapSite e = map.Sites[map.SiteIndex(OpenMapSiteKind.Entry, 1)], s = map.Sites[map.SiteIndex(OpenMapSiteKind.Stair, 1)];
            OpenMapField toStair = nav.SiteField(map.SiteIndex(OpenMapSiteKind.Stair, 1));
            var corners = new List<float>();
            float walk = nav.WalkLength(toStair, e.X, e.Y, Margin, corners);
            Assert.That(walk, Is.LessThan(toStair.Units(map.EntryNode(e.X, e.Y))), "Shorter than the lattice's octile walk.");
            Assert.That(walk, Is.GreaterThan(77f), "Longer than the line.");
            for (int i = 2; i < corners.Count; i += 2)
                Assert.That(map.Segment(corners[i - 2], corners[i - 1], corners[i], corners[i + 1], Margin), Is.True, "Every leg is a walk.");
            Assert.That(corners[corners.Count - 2], Is.EqualTo(toStair.GoalX));
        }
    }
}
