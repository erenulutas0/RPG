using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/66 step O1: the Ashen Observatory as a pure open map (AshenObservatoryLayout) and its validator with the ash
    // tide (AshenObservatoryValidator): the shape, the terraces and their levels, the stairways, the sites, the dress, and
    // every rule's reading - docs/66's "O1 as built". Pure: run by CombatChecks and EditMode alike.
    public sealed class AshenObservatoryTests
    {
        private static OpenMap Map() => AshenObservatoryLayout.Layout.Build();

        // The hall 42 x 40 above an entry passage 6 x 8, on the floor's own axes; not one of the Outworks' layouts, so no
        // seed draws it.
        [Test]
        public void TheHallIsOneRectangleAboveItsEntryPassage()
        {
            OpenMapLayout layout = AshenObservatoryLayout.Layout;
            Assert.That(layout.Key, Is.EqualTo("O"));
            Assert.That(layout.Columns, Is.EqualTo(AshenObservatoryLayout.Columns).And.EqualTo(OpenMap.MaxColumns));
            Assert.That(layout.Rows.Length, Is.EqualTo(AshenObservatoryLayout.Rows));
            Assert.That(OpenMapLayouts.All, Has.No.Member(layout));
            Assert.That(OpenMapLayouts.ByKey("O"), Is.Null);
            OpenMap map = Map();
            Assert.That(map.Name, Is.EqualTo("Ashen Observatory"));
            Assert.That(map.OriginX, Is.EqualTo(-21f));
            Assert.That(map.CentreX(0), Is.EqualTo(-20.5f));
            for (int row = 0; row < map.Rows; row++)
            {
                int walkable = 0, west = -1, east = -1;
                for (int column = 0; column < map.Columns; column++)
                {
                    if (!OpenMap.IsWalkable(map.Cell(column, row)))
                        continue;
                    walkable++;
                    west = west < 0 ? column : west;
                    east = column;
                }
                if (row < AshenObservatoryLayout.EntryRows)
                {
                    // The passage: x -3..3, level 0.
                    Assert.That(walkable == 6 && west == 18 && east == 23, Is.True, "passage row " + row);
                    continue;
                }
                // The hall: wall to wall, its west and east cells walkable on every row but where dress stands against
                // the wall (the Forge's hearth, the dome against the north wall).
                Assert.That(east, Is.EqualTo(41), "row " + row);
                Assert.That(west == 0 || (row >= 26 && row <= 31), Is.True, "row " + row);
            }
            Assert.That(map.Contains(-20.39f, 10f, HeroMotion.EdgeMargin) && !map.Contains(-20.41f, 10f, HeroMotion.EdgeMargin), Is.True,
                "The map's west edge is the hall's west wall.");
        }

        // Three full-width terraces: the basin at level 0 (11 deep), the middle at 1 (17), the north at 2 (12); every
        // walkable cell's level is its terrace's (a stairway's the level it climbs to).
        [Test]
        public void ThreeTerracesRiseNorth()
        {
            OpenMap map = Map();
            Assert.That(AshenObservatoryLayout.FirstBreakY - AshenObservatoryLayout.BasinSouthY, Is.EqualTo(11f));
            Assert.That(AshenObservatoryLayout.SecondBreakY - AshenObservatoryLayout.FirstBreakY, Is.EqualTo(17f));
            Assert.That(AshenObservatoryLayout.NorthY - AshenObservatoryLayout.SecondBreakY, Is.EqualTo(12f));
            var cells = new int[3];
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    byte cell = map.Cell(column, row);
                    if (!OpenMap.IsWalkable(cell))
                        continue;
                    float y = map.CentreY(row);
                    int terrace = y < AshenObservatoryLayout.FirstBreakY ? 0 : y < AshenObservatoryLayout.SecondBreakY ? 1 : 2;
                    Assert.That(OpenMap.LevelOf(cell), Is.EqualTo(terrace), map.CentreX(column) + ", " + y);
                    cells[terrace]++;
                }
            Assert.That(cells, Is.EqualTo(new[] { 48 + 42 * 11, 42 * 17 - 18 - 24 - 4 - 4, 42 * 12 - 18 - 48 - 10 - 6 - 8 }),
                "The basin and the passage; the middle less its six posts, the hearth and two armillaries; the north less its six posts, the dome, its porch and two telescopes (the stairways count with the terrace they climb to).");
            // The retaining wall: every cell of a terrace's first row meets the row below across a ledge, but at a stairway.
            for (int column = 0; column < map.Columns; column++)
            {
                bool stair = OpenMap.KindOf(map.Cell(column, 19)) == OpenMapCell.Ramp;
                Assert.That(map.Linked(column, 18, column, 19), Is.EqualTo(stair), "the first break at column " + column);
                bool upper = OpenMap.KindOf(map.Cell(column, 36)) == OpenMapCell.Ramp;
                Assert.That(map.Linked(column, 35, column, 36), Is.EqualTo(upper), "the second break at column " + column);
            }
        }

        // Three stairways at each break, west, centre and east, 6 wide and 3 deep, rising straight north from one terrace
        // to the next, cut into the terrace above with a solid post each side; no lip anywhere and no pad (no jump here).
        [Test]
        public void ThreeStairwaysAtEachBreak()
        {
            OpenMapLayout layout = AshenObservatoryLayout.Layout;
            OpenMap map = Map();
            Assert.That(map.RampCount, Is.EqualTo(6));
            Assert.That(layout.Ramps.Length, Is.EqualTo(6));
            Assert.That(layout.Lips, Is.Empty);
            Assert.That(map.Pads, Is.Empty);
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                    Assert.That(OpenMap.IsLip(map.Cell(column, row)), Is.False);
            float[] breaks = { AshenObservatoryLayout.FirstBreakY, AshenObservatoryLayout.SecondBreakY };
            for (int b = 0; b < 2; b++)
                foreach (float westX in AshenObservatoryLayout.StairWestX)
                {
                    int c0 = map.ColumnOf(westX + .5f), r0 = map.RowOf(breaks[b] + .5f);
                    for (int r = r0; r < r0 + AshenObservatoryLayout.StairDepth; r++)
                    {
                        for (int c = c0; c < c0 + AshenObservatoryLayout.StairWidth; c++)
                        {
                            byte cell = map.Cell(c, r);
                            Assert.That(OpenMap.KindOf(cell) == OpenMapCell.Ramp && OpenMap.LevelOf(cell) == b + 1, Is.True, c + ", " + r);
                        }
                        Assert.That(OpenMap.KindOf(map.Cell(c0 - 1, r)), Is.EqualTo(OpenMapCell.Solid), "the west post");
                        Assert.That(OpenMap.KindOf(map.Cell(c0 + AshenObservatoryLayout.StairWidth, r)), Is.EqualTo(OpenMapCell.Solid), "the east post");
                    }
                    // Rising one level over its 3 units, linked at its foot to the terrace below and at its top to its own.
                    float x = westX + 3f;
                    Assert.That(map.Level(x, breaks[b] + .01f), Is.EqualTo(b).Within(.01f));
                    Assert.That(map.Level(x, breaks[b] + 1.5f), Is.EqualTo(b + .5f).Within(.01f));
                    Assert.That(map.Level(x, breaks[b] + 2.99f), Is.EqualTo(b + 1f).Within(.01f));
                    Assert.That(map.Segment(x, breaks[b] - 2f, x, breaks[b] + 5f, HeroMotion.EdgeMargin), Is.True, "a walk straight up");
                    Assert.That(map.Segment(x - 2.3f, breaks[b] - 1f, x - 2.3f, breaks[b] + 4f, HeroMotion.EdgeMargin), Is.True, "its width less the margin");
                    Assert.That(map.Segment(x - 2.5f, breaks[b] - 1f, x - 2.5f, breaks[b] + 4f, HeroMotion.EdgeMargin), Is.False, "the post");
                }
            // The breaks stand everywhere else: no walk up the wall between two stairways.
            Assert.That(map.Segment(-7f, 17f, -7f, 21f, HeroMotion.EdgeMargin), Is.False);
            Assert.That(map.Segment(7f, 34f, 7f, 38f, HeroMotion.EdgeMargin), Is.False);
        }

        // The sites as docs/66 places them, in the existing markers (AshenObservatoryLayout's comment lists the mapping).
        [Test]
        public void TheSitesStandWhereTheDrawingPutsThem()
        {
            OpenMap map = Map();
            Assert.That(map.Sites.Count, Is.EqualTo(13));
            OpenMapSite Site(int index)
            {
                Assert.That(index, Is.GreaterThanOrEqualTo(0));
                OpenMapSite site = map.Sites[index];
                Assert.That(float.IsNaN(site.X), Is.False, site + " has a stand");
                Assert.That(map.Contains(site.X, site.Y, OpenMap.SpawnMargin), Is.True, site.ToString());
                Assert.That(OpenMap.LevelOf(map.Cell(site.Column, site.Row)), Is.EqualTo(site.Level), site.ToString());
                return site;
            }
            OpenMapSite entry = Site(AshenObservatoryLayout.Entry(map)), gate = Site(AshenObservatoryLayout.Gate(map));
            OpenMapSite forge = Site(AshenObservatoryLayout.Forge(map));
            Assert.That(entry.Level == 0 && entry.Y < AshenObservatoryLayout.BasinSouthY && entry.X == -.5f, Is.True, "The entry in the passage.");
            // The gate before the dome's door: the porch's south face is the cell north of it, the dome behind.
            Assert.That(gate.Level, Is.EqualTo(2));
            Assert.That(OpenMap.KindOf(map.Cell(gate.Column, gate.Row + 1)), Is.EqualTo(OpenMapCell.Solid));
            Assert.That(AshenObservatoryLayout.FeatureAt(gate.Column + 1, AshenObservatoryLayout.Rows - gate.Row - 1), Is.EqualTo("dome porch"));
            Assert.That(gate.X, Is.EqualTo(-.5f));
            Assert.That(gate.Y, Is.EqualTo(map.CentreY(gate.Row) - .2f).Within(.001f), "A spawn's margin off the door, on the tenth grid.");
            // The Forge on the middle terrace's west side, a unit and a half before its hearth (owner x = column + 1).
            Assert.That(forge.Level == 1 && forge.X == -15.5f, Is.True);
            Assert.That(AshenObservatoryLayout.FeatureAt(forge.Column - 1, AshenObservatoryLayout.Rows - forge.Row), Is.EqualTo("forge hearth"));
            // The halls: two on the middle terrace, west and east; two on the north terrace either side of the dome.
            int[] levels = { 1, 1, 2, 2 };
            for (int k = 1; k <= AshenObservatoryLayout.HallCount; k++)
            {
                OpenMapSite hall = Site(AshenObservatoryLayout.Hall(map, k));
                Assert.That(hall.Level, Is.EqualTo(levels[k - 1]), "Hall " + k);
                Assert.That(hall.X < 0f, Is.EqualTo(k % 2 == 1), "Hall " + k);
            }
            // The altars on the drawing's two brass discs of the north terrace.
            for (int k = 1; k <= AshenObservatoryLayout.AltarCount; k++)
                Assert.That(Site(AshenObservatoryLayout.Altar(map, k)).Level, Is.EqualTo(2));
            // The mouths in the side walls, two a side, on the middle and north terraces.
            int west = 0;
            for (int k = 1; k <= AshenObservatoryLayout.MouthCount; k++)
            {
                OpenMapSite mouth = Site(AshenObservatoryLayout.Mouth(map, k));
                Assert.That(OpenMap.IsMouth(map.Cell(mouth.Column, mouth.Row)), Is.True);
                Assert.That(mouth.Column == 0 || mouth.Column == map.Columns - 1, Is.True);
                Assert.That(mouth.Level, Is.GreaterThanOrEqualTo(1));
                if (mouth.Column == 0)
                    west++;
            }
            Assert.That(west, Is.EqualTo(2));
            var names = new List<string>();
            foreach (OpenMapSite site in map.Sites)
                names.Add(AshenObservatoryLayout.NameOf(site));
            Assert.That(names, Is.EqualTo(new[] { "Entry", "Gate", "Forge", "Hall 1", "Hall 2", "Hall 3", "Hall 4", "Altar 1", "Altar 2", "H1", "H2", "H3", "H4" }));
        }

        // Every solid cell of the hall is one named piece of dress; the dome stands in the north centre against the wall.
        [Test]
        public void EverySolidCellOfTheHallIsNamedDress()
        {
            OpenMapLayout layout = AshenObservatoryLayout.Layout;
            var counts = new Dictionary<string, int>();
            for (int y = 1; y <= layout.Rows.Length - AshenObservatoryLayout.EntryRows; y++)
                for (int x = 1; x <= layout.Columns; x++)
                {
                    string feature = AshenObservatoryLayout.FeatureAt(x, y);
                    Assert.That(layout.Rows[y - 1][x - 1] == '#', Is.EqualTo(feature != null), x + "; " + y);
                    if (feature != null)
                        counts[feature] = counts.TryGetValue(feature, out int n) ? n + 1 : 1;
                }
            Assert.That(counts["dome"], Is.EqualTo(12 * 4 + 10));
            Assert.That(counts["dome porch"], Is.EqualTo(6));
            Assert.That(counts["forge hearth"], Is.EqualTo(24));
            Assert.That(counts["armillary west"] + counts["armillary east"], Is.EqualTo(8));
            Assert.That(counts["telescope north-west"] + counts["telescope north-east"], Is.EqualTo(8));
            Assert.That(counts["stair post"], Is.EqualTo(36));
            OpenMap map = Map();
            // The dome's footprint centred on the hall's axis.
            Assert.That(map.Contains(-6.7f, 45f, HeroMotion.EdgeMargin) && !map.Contains(-6.5f, 45f, HeroMotion.EdgeMargin), Is.True);
            Assert.That(map.Contains(6.7f, 45f, HeroMotion.EdgeMargin) && !map.Contains(6.5f, 45f, HeroMotion.EdgeMargin), Is.True);
        }

        // docs/66 O1's validator, every rule held, and its readings pinned (docs/66 "O1 as built").
        [Test]
        public void TheValidatorsReading()
        {
            ObservatoryValidation v = AshenObservatoryValidator.Validate();
            TestContext.Out.WriteLine(v.Report());
            foreach (OpenMapRuleResult rule in v.Rules)
                Assert.That(rule.Passed, Is.True, rule.ToString());
            Assert.That(v.Rules.ConvertAll(r => r.Id), Is.EqualTo(new[] { "C", "G1", "G2", "G3", "G4", "T1", "T2", "T3", "B", "V11" }));
            // The walks: the entry to the gate and to the Forge at the walkers' margin.
            Assert.That(v.EntryToGate, Is.EqualTo(37.80f).Within(.01f));
            Assert.That(v.EntryToForge, Is.EqualTo(29.71f).Within(.01f));
            // T1: Hall 2's ring is the nearest to the ash, 2.9 north of the band (0.9 at its sweep top).
            Assert.That(v.SiteClearance, Is.EqualTo(2.9f).Within(.001f));
            Assert.That(v.SiteClearanceAtSweepTop, Is.EqualTo(.9f).Within(.001f));
            // T2: a tide covers the basin's 292 walker nodes south of y 16, the worst 7 units from dry ground - 3.33 s at the
            // slowed 2.1 a second, 20 % of the hero's health; the last minute's 517 nodes, the worst 15.6 units from the
            // middle terrace up the west or east stairway - 7.43 s, 45 %.
            Assert.That(v.NormalCovered, Is.EqualTo(292));
            Assert.That(v.NormalEscape, Is.EqualTo(7f));
            Assert.That(v.NormalEscapeSeconds, Is.EqualTo(3.333f).Within(.001f));
            Assert.That(v.NormalEscapeDrain, Is.EqualTo(.2f).Within(.001f));
            Assert.That(v.BandCovered, Is.EqualTo(517));
            Assert.That(v.BandEscape, Is.EqualTo(15.6f).Within(1e-4f));
            Assert.That(v.BandEscapeSeconds, Is.EqualTo(7.429f).Within(.001f));
            Assert.That(v.BandEscapeDrain, Is.EqualTo(.4457f).Within(.001f));
            Assert.That(v.BandEscapeDrain, Is.LessThanOrEqualTo(AshenObservatoryValidator.MaxEscapeDrain));
            // T3 and B.
            Assert.That(v.DeepestDetour, Is.LessThanOrEqualTo(AshenObservatoryValidator.DeadEndSlack));
            Assert.That(v.BalconyNodes, Is.EqualTo(0));
            Assert.That(v.WorstBalconyPatch, Is.EqualTo(3));
            // V11.
            Assert.That(v.CellChecksum, Is.EqualTo(0x1c9506abu));
            Assert.That(v.EntryFieldChecksum, Is.EqualTo(0x7a381b6eu));
            Assert.That(v.GateFieldChecksum, Is.EqualTo(0xb70a706du));
        }

        // The validator's rules bite: a bay in the basin is a dead end under the last minute's tide, a pocket of floor shut
        // in by dress is enclosed, dress on a stairway's apron blocks it, and a hall moved into the band is under the ash.
        [Test]
        public void TheValidatorCatchesWhatItGuardsAgainst()
        {
            // A bay 2 wide and 4 deep in the basin's west corner under the retaining wall, open only to the south (as a
            // stairway built out into the basin leaves beside it): under the last minute's tide the walk out of its back
            // goes south, away from the west stairway it climbs, before it turns. A bay whose mouth faces the dry entry
            // passage is none: its walk out leads toward dry ground all the way.
            ObservatoryValidation bay = AshenObservatoryValidator.Validate(Variant("bay", rows =>
            {
                for (int y = 30; y <= 33; y++)
                    rows[y - 1][3 - 1] = '#';
            }), new AshTideLevers());
            Assert.That(bay["T3"].Passed, Is.False, bay["T3"].ToString());
            Assert.That(bay.DeepestDetour, Is.GreaterThan(2f));
            Assert.That(bay["G1"].Passed && bay["G3"].Passed && bay["G4"].Passed && bay["T1"].Passed, Is.True);
            ObservatoryValidation facing = AshenObservatoryValidator.Validate(Variant("facing", rows =>
            {
                for (int y = 30; y <= 33; y++)
                {
                    rows[y - 1][12 - 1] = '#';
                    rows[y - 1][17 - 1] = '#';
                }
            }), new AshTideLevers());
            Assert.That(facing["T3"].Passed, Is.True, facing["T3"].ToString());

            ObservatoryValidation shut = AshenObservatoryValidator.Validate(Variant("shut", rows =>
            {
                for (int y = 34; y <= 38; y++)
                    for (int x = 29; x <= 33; x++)
                        if (y == 34 || y == 38 || x == 29 || x == 33)
                            rows[y - 1][x - 1] = '#';
            }), new AshTideLevers());
            Assert.That(shut["G1"].Passed, Is.False, shut["G1"].ToString());

            ObservatoryValidation blocked = AshenObservatoryValidator.Validate(Variant("blocked", rows => rows[25 - 1][21 - 1] = '#'), new AshTideLevers());
            Assert.That(blocked["G4"].Passed, Is.False, blocked["G4"].ToString());

            OpenMapLayout o = AshenObservatoryLayout.Layout;
            var objects = new List<OpenMapLayoutObject>(o.Objects);
            int w2 = objects.FindIndex(x => x.Label == "W2");
            objects[w2] = new OpenMapLayoutObject("W2", 31, 25, 1);
            ObservatoryValidation drowned = AshenObservatoryValidator.Validate(Variant("drowned", rows =>
            {
                rows[21 - 1][31 - 1] = '1';
                rows[25 - 1][31 - 1] = 'W';
            }, objects.ToArray()), new AshTideLevers());
            Assert.That(drowned["T1"].Passed, Is.False, drowned["T1"].ToString());

            // A deeper normal tide that floods the whole basin passes: the stairways are its ways out.
            var whole = new AshTideLevers { TideReach = 11f };
            ObservatoryValidation flooded = AshenObservatoryValidator.Validate(AshenObservatoryLayout.Layout, whole);
            Assert.That(flooded.Passed, Is.True, flooded.Report());
            Assert.That(flooded.NormalEscape, Is.GreaterThan(v0().NormalEscape));
        }

        private static ObservatoryValidation _defaults;
        private static ObservatoryValidation v0() => _defaults ?? (_defaults = AshenObservatoryValidator.Validate());

        // The layout with its rows edited (owner coordinates: rows[y - 1][x - 1]) and, if given, its objects replaced.
        private static OpenMapLayout Variant(string name, System.Action<char[][]> edit, OpenMapLayoutObject[] objects = null)
        {
            OpenMapLayout o = AshenObservatoryLayout.Layout;
            char[][] rows = System.Array.ConvertAll(o.Rows, r => r.ToCharArray());
            edit(rows);
            return new OpenMapLayout("O?", name, System.Array.ConvertAll(rows, r => new string(r)), objects ?? o.Objects, o.Ramps, o.Lips, o.Pads);
        }
    }
}
