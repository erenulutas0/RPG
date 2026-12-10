using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Cryptforge.Art;
using Cryptforge.Combat;

namespace Cryptforge.Tests
{
    // The Observatory's validation (docs/66 O1): the rules' readings and the numbers they read, for the tests, docs/66 and
    // the drawing.
    public sealed class ObservatoryValidation
    {
        public OpenMap Map;
        public OpenMapNav Nav;
        public AshTide Tide;
        public readonly List<OpenMapRuleResult> Rules = new List<OpenMapRuleResult>();
        // Walks at the walkers' 0.6 margin, floor units: the entry to the gate and to the Forge.
        public float EntryToGate;
        public float EntryToForge;
        public readonly List<float> EntryToGatePath = new List<float>();
        // The least clearance between a hall's, the Forge's or the gate's ring and the farthest reach, at the defaults and
        // at the band's sweep top.
        public float SiteClearance;
        public float SiteClearanceAtSweepTop;
        // The entry's ring north of a tide's line (its first hall out of every tide but the last minute's), and the room
        // chest's ring's pickup reach north of the farthest reach.
        public float EntryClearance;
        public float ChestRingClearance;
        // The escape: from the worst covered walker node, the walk to dry ground (units), at the slowed pace (seconds) and
        // the drain it costs (a share of the hero's maximum), for a tide's reach and the last minute's; the walks drawn.
        public float NormalEscape;
        public float NormalEscapeSeconds;
        public float NormalEscapeDrain;
        public float BandEscape;
        public float BandEscapeSeconds;
        public float BandEscapeDrain;
        public int NormalCovered;
        public int BandCovered;
        public readonly List<float> NormalEscapePath = new List<float>();
        public readonly List<float> BandEscapePath = new List<float>();
        // How much farther by line from the dry ground it reaches any escape walk goes than where it set out (0: no dead
        // end).
        public float DeepestDetour;
        // docs/65 V4's balcony measure (reported): walker nodes from which 12 or more nodes within the Bow's 5 units by
        // line are more than 14 units longer to walk.
        public int BalconyNodes;
        public int WorstBalconyPatch;
        public uint CellChecksum;
        public uint EntryFieldChecksum;
        public uint GateFieldChecksum;

        public bool Passed => Rules.TrueForAll(r => r.Passed);

        public OpenMapRuleResult this[string id] => Rules.Find(r => r.Id == id);

        public string Report()
        {
            var text = new StringBuilder();
            text.Append("| Rule | ").Append(AshenObservatoryLayout.Name).Append(" | Reading |\n|---|---|---|\n");
            foreach (OpenMapRuleResult rule in Rules)
                text.Append("| ").Append(rule.Id).Append(' ').Append(rule.Rule).Append(" | ")
                    .Append(rule.Passed ? "pass" : "**FAIL**").Append(" | ").Append(rule.Detail).Append(" |\n");
            return text.ToString();
        }
    }

    // docs/66 step O1's validator for the Ashen Observatory (AshenObservatoryLayout) and its ash tide (AshTide at the
    // rule's defaults on the layout's basin): the ground rules docs/65 4.3 asks of any open map, read for a floor of
    // terraces, and the tide's own. Run on the pure map in CombatChecks and EditMode (AshenObservatoryTests). Each rule
    // reads the map as the game walks it: the walkers' margin of 0.6 (HeroMotion.EdgeMargin), the lattice's fields
    // (OpenMapNav), no jump. The tide's coverage is the rule's own body (AshTide.InAsh) at a tide's hold.
    //
    //   C   the counts (docs/66 M0's markers): E, G, F, D1-D4, Y1-Y2, four mouths; six stairways; no lip, no pad.
    //   G1  no cell enclosed: every walkable cell on foot from the entry, by linked neighbours and by walker node.
    //   G2  the Forge, the halls, the gate (the altars, the mouths) and every stairway's foot and top on foot from the entry.
    //   G3  the ground: no east-west ledge, every raised terrace has a stairway, nothing hidden behind a ledge (docs/65 2.2's
    //       height rule), nothing walkable too narrow to stand on; the retaining walls' north-south ledges counted.
    //   G4  no dress blocks a stairway: no solid cell in the 3 units before its foot or past its top, across its width and
    //       a unit each side.
    //   G5  the gate's apron (docs/66 M0): floor for the escort beside G and south of it.
    //   T1  no hall, Forge or gate under the ash: each one's stand and its ring (FoundryMap.RoomSiteRadius) north of the
    //       farthest reach, at the defaults and at the band's sweep top; the mouths too (the horde never walks in from under
    //       the ash); the entry's ring out of a tide's reach, so its first hall is never fought under the ash. The altars
    //       reported.
    //   K   the room chest's ring (docs/66 M0: ChestRule.SpotFor round the map's middle row) on the floor and out of the ash.
    //   T2  the escape is short: from every walker node a tide covers, the walk to dry ground at the slowed pace costs at
    //       most half the hero's health (MaxEscapeDrain) - for a tide's reach and the last minute's.
    //   T3  no dead end in a tide's area: no escape walk goes more than DeadEndSlack farther by line from the dry ground it
    //       reaches than where it set out - out of a pocket by the way in (the dry entry passage counts as dry ground).
    //   B   docs/65 V4's balcony (reported): the terraces' retaining walls against the Bow's reach.
    //   V11 the same layout builds the same map and fields (checksums pinned by the tests).
    public static class AshenObservatoryValidator
    {
        // T2: the drain over the worst escape at most this share of the hero's maximum ("it pushes; it does not kill").
        public const float MaxEscapeDrain = .5f;
        // T3: an escape walk may lead this much away from its end (less than a lattice step) and no more.
        public const float DeadEndSlack = .5f;
        // G4: the apron before a stairway's foot and past its top.
        public const int StairApron = 3;
        // T1: the band's sweep top (AshTideRule.BandDepth's 3-6) and the reach's (TideReach's 6-11).
        public const float BandDepthSweepTop = 6f;
        public const float TideReachSweepTop = 11f;
        // G5: docs/66 M0's escort (OpenMapSites.EscortSpacing, the court's FoundryMap.GateBossSpacing) and its first spots.
        public const float GateEscortSpacing = FoundryMap.GateBossSpacing;
        public const int GateEscortSpots = 4;
        // B: docs/65 V4's numbers - the Bow's reach, the detour and the patch.
        public const float BalconyReach = 5f;
        public const float BalconyDetour = 14f;
        public const int BalconyPatch = 12;
        // The hero's walk on the foundry's floors (HeroMovementInput's 2.5 at FoundryPace 1.4: 3.5 units a second).
        public const float HeroPace = DescentSimulation.HeroSpeed * DescentSimulation.FoundryPace;

        public static ObservatoryValidation Validate() => Validate(AshenObservatoryLayout.Layout, new AshTideLevers());

        public static ObservatoryValidation Validate(OpenMapLayout layout, AshTideLevers levers)
        {
            OpenMap map = layout.Build();
            var v = new ObservatoryValidation
            {
                Map = map,
                Nav = map.Nav,
                Tide = new AshTide(levers, AshenObservatoryLayout.BasinSouthY, AshenObservatoryLayout.FirstBreakY)
            };
            int entry = AshenObservatoryLayout.Entry(map), gate = AshenObservatoryLayout.Gate(map);
            if (entry < 0 || gate < 0)
                throw new InvalidOperationException(layout.Key + ": the Observatory has an entry and a gate.");
            OpenMapField fromEntry = v.Nav.SiteField(entry);

            Counts(v, layout);
            G1(v, fromEntry, entry);
            G2(v, fromEntry, entry, gate);
            G3(v);
            G4(v);
            G5(v);
            T1(v, levers);
            K(v, levers);
            T2T3(v);
            Balcony(v, fromEntry);
            V11(v, layout, entry, gate);
            return v;
        }

        private static void Add(ObservatoryValidation v, string id, string rule, bool passed, string detail) =>
            v.Rules.Add(new OpenMapRuleResult { Id = id, Rule = rule, Passed = passed, Detail = detail });

        private static string F(float value) => float.IsInfinity(value) ? "none" : value.ToString("0.00", CultureInfo.InvariantCulture);
        private static string P(float share) => (share * 100f).ToString("0", CultureInfo.InvariantCulture) + " %";
        private static string At(OpenMap map, int column, int row) =>
            "(" + F(map.CentreX(column)) + ", " + F(map.CentreY(row)) + ")";

        // The layout's ramps as the map's cells: each ramp's columns and its foot and top rows.
        private static List<int[]> Stairways(OpenMap map)
        {
            var stairs = new List<int[]>();
            var seen = new bool[map.Columns * map.Rows];
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (seen[row * map.Columns + column] || OpenMap.KindOf(map.Cell(column, row)) != OpenMapCell.Ramp)
                        continue;
                    int c1 = column, r1 = row;
                    while (OpenMap.KindOf(map.Cell(c1 + 1, row)) == OpenMapCell.Ramp)
                        c1++;
                    while (OpenMap.KindOf(map.Cell(column, r1 + 1)) == OpenMapCell.Ramp)
                        r1++;
                    for (int r = row; r <= r1; r++)
                        for (int c = column; c <= c1; c++)
                            seen[r * map.Columns + c] = true;
                    stairs.Add(new[] { column, c1, row, r1 });
                }
            return stairs;
        }

        // ---- C: the counts ---------------------------------------------------------------------------------------------

        private static void Counts(ObservatoryValidation v, OpenMapLayout layout)
        {
            OpenMap map = v.Map;
            int entries = map.SiteCount(AshenObservatoryLayout.EntryKind), gates = map.SiteCount(AshenObservatoryLayout.GateKind);
            int forges = map.SiteCount(AshenObservatoryLayout.ForgeKind), halls = map.SiteCount(AshenObservatoryLayout.HallKind);
            int altars = map.SiteCount(AshenObservatoryLayout.AltarKind), mouths = map.SiteCount(AshenObservatoryLayout.MouthKind);
            int stairs = Stairways(map).Count;
            int lips = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                    if (OpenMap.IsLip(map.Cell(column, row)))
                        lips++;
            bool passed = entries == 1 && gates == 1 && forges == 1 && halls == AshenObservatoryLayout.HallCount &&
                          altars == AshenObservatoryLayout.AltarCount && mouths == AshenObservatoryLayout.MouthCount &&
                          stairs == 6 && map.RampCount == 6 && lips == 0 && map.Pads.Count == 0 && map.Sites.Count == 13;
            Add(v, "C", "the counts", passed,
                $"entry {entries}, gate {gates}, Forge {forges}, halls {halls}, altars {altars}, mouths {mouths}; {stairs} stairways; {lips} lips, {map.Pads.Count} pads; {map.Columns} x {map.Rows} cells");
        }

        // ---- G1: no cell enclosed ----------------------------------------------------------------------------------------

        private static void G1(ObservatoryValidation v, OpenMapField fromEntry, int entry)
        {
            OpenMap map = v.Map;
            OpenMapSite e = map.Sites[entry];
            bool[] reached = OpenMapValidator.Reach(map, e.Column, e.Row);
            int walkable = 0, missed = 0;
            string first = null;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (!OpenMap.IsWalkable(map.Cell(column, row)))
                        continue;
                    walkable++;
                    if (reached[row * map.Columns + column])
                        continue;
                    missed++;
                    first = first ?? At(map, column, row);
                }
            int clear = 0, cut = 0;
            for (int node = 0; node < map.NodeCount; node++)
            {
                if (!map.Clear(node))
                    continue;
                clear++;
                if (fromEntry[node] == OpenMapField.Unreached)
                    cut++;
            }
            Add(v, "G1", "no cell enclosed: every walkable cell on foot from the entry", missed == 0 && cut == 0,
                $"{walkable - missed} of {walkable} cells by linked neighbours; {clear - cut} of {clear} walker nodes (margin 0.6)" +
                (first != null ? "; first missed " + first : ""));
        }

        // ---- G2: the sites and the stairways on foot ----------------------------------------------------------------------

        private static void G2(ObservatoryValidation v, OpenMapField fromEntry, int entry, int gate)
        {
            OpenMap map = v.Map;
            var missed = new List<string>();
            int sites = 0, reached = 0;
            foreach (OpenMapSite site in map.Sites)
            {
                sites++;
                if (float.IsNaN(site.X) || fromEntry[map.EntryNode(site.X, site.Y)] == OpenMapField.Unreached)
                    missed.Add(AshenObservatoryLayout.NameOf(site));
                else
                    reached++;
            }
            // A stairway's foot: the walker nodes on the row line below its first ramp row; its top: on the line above its
            // last; each reached, and the walk up its middle.
            List<int[]> stairs = Stairways(map);
            int ends = 0;
            foreach (int[] s in stairs)
                for (int end = 0; end < 2; end++)
                {
                    int j = end == 0 ? s[2] : s[3] + 1, found = 0;
                    for (int i = s[0] + 1; i <= s[1]; i++)
                        if (map.Clear(j * map.NodeColumns + i) && fromEntry[j * map.NodeColumns + i] != OpenMapField.Unreached)
                            found++;
                    if (found == 0)
                        missed.Add("stairway at " + At(map, s[0], s[2]) + (end == 0 ? " foot" : " top"));
                    else
                        ends++;
                }
            var walk = new OpenMapWalk(map, HeroMotion.EdgeMargin);
            OpenMapSite e = map.Sites[entry], g = map.Sites[gate], forge = map.Sites[AshenObservatoryLayout.Forge(map)];
            v.EntryToGate = walk.Length(e.X, e.Y, g.X, g.Y, v.EntryToGatePath);
            v.EntryToForge = walk.Length(e.X, e.Y, forge.X, forge.Y);
            Add(v, "G2", "the Forge, the halls, the gate and every stairway on foot from the entry", missed.Count == 0,
                $"{reached} of {sites} sites (the gate, the Forge, 4 halls, 2 altars, 4 mouths, the entry); {ends} of {2 * stairs.Count} stairway ends; the entry to the gate walked {F(v.EntryToGate)}, to the Forge {F(v.EntryToForge)} at the 0.6 margin" +
                (missed.Count > 0 ? "; missed " + string.Join(", ", missed) : ""));
        }

        // ---- G3: the ground ------------------------------------------------------------------------------------------------

        private static void G3(ObservatoryValidation v)
        {
            OpenMap map = v.Map;
            int sideways = 0, retaining = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (!OpenMap.IsWalkable(map.Cell(column, row)))
                        continue;
                    if (column + 1 < map.Columns && OpenMap.IsWalkable(map.Cell(column + 1, row)) && !map.Linked(column, row, column + 1, row))
                        sideways++;
                    if (row + 1 < map.Rows && OpenMap.IsWalkable(map.Cell(column, row + 1)) && !map.Linked(column, row, column, row + 1))
                        retaining++;
                }
            // Terraces: floors of one level joined by linked floor neighbours; a raised one must meet a ramp.
            var terrace = new int[map.Columns * map.Rows];
            for (int i = 0; i < terrace.Length; i++)
                terrace[i] = -1;
            int terraces = 0, raised = 0, cutOff = 0;
            var stack = new Stack<int>();
            for (int start = 0; start < terrace.Length; start++)
            {
                byte cell = map.Cell(start % map.Columns, start / map.Columns);
                if (OpenMap.KindOf(cell) != OpenMapCell.Floor || terrace[start] >= 0)
                    continue;
                terrace[start] = terraces;
                stack.Push(start);
                bool ramp = false;
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    int c = i % map.Columns, r = i / map.Columns;
                    for (int d = 0; d < 4; d++)
                    {
                        int nc = c + OpenMap.DirectionX[d], nr = r + OpenMap.DirectionY[d];
                        if (!map.Linked(c, r, nc, nr))
                            continue;
                        if (OpenMap.KindOf(map.Cell(nc, nr)) == OpenMapCell.Ramp)
                        {
                            ramp = true;
                            continue;
                        }
                        int j = nr * map.Columns + nc;
                        if (terrace[j] >= 0)
                            continue;
                        terrace[j] = terraces;
                        stack.Push(j);
                    }
                }
                if (OpenMap.LevelOf(cell) > 0)
                {
                    raised++;
                    if (!ramp)
                        cutOff++;
                }
                terraces++;
            }
            // docs/65 2.2's height rule: walkable ground north of a cell's north edge and lower, within twice the lift of
            // the drop and the slack, would be drawn behind the face that edge shows.
            int hidden = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (!OpenMap.IsWalkable(map.Cell(column, row)))
                        continue;
                    float top = map.Level(map.CentreX(column), row + 1 - .001f + map.OriginY);
                    for (int north = row + 1; north < map.Rows; north++)
                    {
                        float gap = north - (row + 1);
                        if (gap >= 2f * OpenMap.LevelLift * top + OpenMapValidator.HiddenSlack)
                            break;
                        if (!OpenMap.IsWalkable(map.Cell(column, north)))
                            continue;
                        float level = map.Level(map.CentreX(column), north + .001f + map.OriginY);
                        if (level >= top - .01f)
                            break;
                        if (gap < 2f * OpenMap.LevelLift * (top - level) + OpenMapValidator.HiddenSlack)
                            hidden++;
                    }
                }
            // Ground no walker stands on: walkable cells in no clear node's four.
            int narrow = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (!OpenMap.IsWalkable(map.Cell(column, row)))
                        continue;
                    bool stood = false;
                    for (int q = 0; q < 4 && !stood; q++)
                        stood = map.Clear((row + (q >> 1)) * map.NodeColumns + column + (q & 1));
                    if (!stood)
                        narrow++;
                }
            Add(v, "G3", "the ground: no east-west ledge, every raised terrace has a stairway, nothing hidden, nothing too narrow",
                sideways == 0 && cutOff == 0 && hidden == 0 && narrow == 0 && raised == 2,
                $"{sideways} east-west ledges; {terraces} terraces, {raised} raised, {cutOff} without a stairway; {retaining} cell edges of retaining wall (the two breaks' ledges, their high side up the screen); {hidden} cells hidden behind a ledge; {narrow} walkable cells no walker stands on");
        }

        // ---- G4: no dress blocks a stairway -------------------------------------------------------------------------------

        private static void G4(ObservatoryValidation v)
        {
            OpenMap map = v.Map;
            var blocked = new List<string>();
            List<int[]> stairs = Stairways(map);
            foreach (int[] s in stairs)
                for (int end = 0; end < 2; end++)
                    for (int k = 1; k <= StairApron; k++)
                    {
                        int row = end == 0 ? s[2] - k : s[3] + k;
                        for (int column = s[0] - 1; column <= s[1] + 1; column++)
                            if (OpenMap.KindOf(map.Cell(column, row)) == OpenMapCell.Solid)
                                blocked.Add(At(map, column, row));
                    }
            Add(v, "G4", "no dress within 3 units of a stairway's foot or top", blocked.Count == 0,
                $"{stairs.Count} stairways, aprons of {StairApron} rows across each one's width and a unit each side: {blocked.Count} solid cells" +
                (blocked.Count > 0 ? " - " + string.Join(", ", blocked) : ""));
        }

        // ---- T1: no hall, Forge or gate under the ash; the first hall out of every tide ----------------------------------

        private static void T1(ObservatoryValidation v, AshTideLevers levers)
        {
            OpenMap map = v.Map;
            AshTideLevers top = levers.Copy();
            top.BandDepth = Math.Max(levers.BandDepth, BandDepthSweepTop);
            var topTide = new AshTide(top, AshenObservatoryLayout.BasinSouthY, AshenObservatoryLayout.FirstBreakY);
            float least = float.PositiveInfinity, leastTop = float.PositiveInfinity;
            var lines = new List<string>();
            bool passed = true;
            foreach (OpenMapSite site in map.Sites)
            {
                bool kept = site.Kind == AshenObservatoryLayout.ForgeKind || site.Kind == AshenObservatoryLayout.HallKind ||
                            site.Kind == AshenObservatoryLayout.GateKind;
                bool mouth = site.Kind == AshenObservatoryLayout.MouthKind;
                if (!kept && !mouth && site.Kind != AshenObservatoryLayout.AltarKind)
                    continue;
                float ring = kept ? FoundryMap.RoomSiteRadius : site.Kind == AshenObservatoryLayout.AltarKind ? AltarRule.Radius : 0f;
                float clearance = site.Y - ring - v.Tide.FarthestY, clearanceTop = site.Y - ring - topTide.FarthestY;
                if (kept)
                {
                    least = Math.Min(least, clearance);
                    leastTop = Math.Min(leastTop, clearanceTop);
                }
                if (kept || mouth)
                    passed &= clearanceTop >= 0f;
                lines.Add(AshenObservatoryLayout.NameOf(site) + " " + F(clearance));
            }
            v.SiteClearance = least;
            v.SiteClearanceAtSweepTop = leastTop;
            // The entry, where the first hall is fought from the floor's start: its ring out of a tide's reach, so no tide
            // reaches the fight however long it runs (the last minute's band reaches it; the hero has long climbed by then).
            OpenMapSite entry = map.Sites[AshenObservatoryLayout.Entry(map)];
            AshTideLevers deep = levers.Copy();
            deep.TideReach = TideReachSweepTop;
            var deepTide = new AshTide(deep, AshenObservatoryLayout.BasinSouthY, AshenObservatoryLayout.FirstBreakY);
            v.EntryClearance = entry.Y - FoundryMap.RoomSiteRadius - v.Tide.NormalStopY;
            float entryDeep = entry.Y - FoundryMap.RoomSiteRadius - deepTide.NormalStopY;
            passed &= v.EntryClearance >= 0f;
            Add(v, "T1", "no hall, Forge or gate under the ash, the last minute's band included; the mouths dry; the entry's first hall out of every tide", passed,
                $"the farthest reach y {F(v.Tide.FarthestY)} ({F(topTide.FarthestY)} at the band's sweep top {F(top.BandDepth)}); the least clearance of a hall's, the Forge's or the gate's {F(FoundryMap.RoomSiteRadius)} ring {F(least)} ({F(leastTop)} at the sweep top); each site's (its ring's south edge to the reach; the altars' {F(AltarRule.Radius)}, the mouths' stands): {string.Join(", ", lines)}; the entry's ring {F(v.EntryClearance)} north of a tide's line y {F(v.Tide.NormalStopY)} ({F(entryDeep)} at the reach's sweep top {F(TideReachSweepTop)}, a tide over the whole basin: reported)");
        }

        // ---- G5: the gate's apron --------------------------------------------------------------------------------------

        // docs/66 M0's escort (OpenMapSites.GateSpot): the boss at G, its escort alternately west and east along the floor's
        // x, GateEscortSpacing further out each pair. Read here as the first four spots (two each side), each standing with
        // a spawn's margin in a straight walk from G.
        private static void G5(ObservatoryValidation v)
        {
            OpenMap map = v.Map;
            OpenMapSite gate = map.Sites[AshenObservatoryLayout.Gate(map)];
            int stands = 0;
            var missed = new List<string>();
            for (int k = 1; k <= GateEscortSpots; k++)
            {
                float x = gate.X + ((k + 1) / 2) * (k % 2 == 1 ? -GateEscortSpacing : GateEscortSpacing), y = gate.Y;
                if (map.Contains(x, y, OpenMap.SpawnMargin) && map.Segment(gate.X, gate.Y, x, y, HeroMotion.EdgeMargin))
                    stands++;
                else
                    missed.Add("(" + F(x) + ", " + F(y) + ")");
            }
            bool south = map.Contains(gate.X, gate.Y - GateEscortSpacing, OpenMap.SpawnMargin) &&
                         map.Segment(gate.X, gate.Y, gate.X, gate.Y - GateEscortSpacing, HeroMotion.EdgeMargin);
            Add(v, "G5", "the gate's apron: floor beside G and south of it for the escort", missed.Count == 0 && south,
                $"G stands at ({F(gate.X)}, {F(gate.Y)}); {stands} of {GateEscortSpots} escort spots {F(GateEscortSpacing)} and {F(2f * GateEscortSpacing)} either side along x, and the spot {F(GateEscortSpacing)} south {(south ? "stands" : "does not stand")}" +
                (missed.Count > 0 ? "; missed " + string.Join(", ", missed) : ""));
        }

        // ---- K: the room chest's ring ------------------------------------------------------------------------------------

        // A room's chest stands where ChestRule.SpotFor puts it on the floor's framing (rows from the origin, half the
        // columns either side, as OpenMapSites.Geometry frames an open map): 1.8 east, north, west or south of (0, the map's
        // middle row). Each spot stands with a spawn's margin and its pickup reach lies out of the farthest reach, at the
        // defaults and at the band's sweep top.
        private static void K(ObservatoryValidation v, AshTideLevers levers)
        {
            OpenMap map = v.Map;
            var framing = new ArenaGeometry(map.OriginY, map.OriginY + map.Rows, map.Columns / 2f);
            AshTideLevers top = levers.Copy();
            top.BandDepth = Math.Max(levers.BandDepth, BandDepthSweepTop);
            float topReach = new AshTide(top, AshenObservatoryLayout.BasinSouthY, AshenObservatoryLayout.FirstBreakY).FarthestY;
            bool passed = true;
            float least = float.PositiveInfinity;
            var spots = new List<string>();
            for (int room = 0; room < 4; room++)
            {
                ChestRule.SpotFor(room, framing, out float x, out float y);
                bool stands = map.Contains(x, y, OpenMap.SpawnMargin);
                float clearance = y - ChestRule.PickupRadius - v.Tide.FarthestY;
                least = Math.Min(least, clearance);
                passed &= stands && y - ChestRule.PickupRadius >= topReach;
                spots.Add("(" + F(x) + ", " + F(y) + ")" + (stands ? "" : " off the floor"));
            }
            v.ChestRingClearance = least;
            Add(v, "K", "the room chest's ring (ChestRule.SpotFor round the map's middle) on the floor and out of the ash", passed,
                $"the middle (0, {F(framing.Middle)}); the spots {string.Join(", ", spots)}; the south one's pickup reach {F(ChestRule.PickupRadius)} lies {F(least)} north of the farthest reach ({F(least - (topReach - v.Tide.FarthestY))} at the band's sweep top)");
        }

        // ---- T2 and T3: the escape, and no dead end ------------------------------------------------------------------------

        private static void T2T3(ObservatoryValidation v)
        {
            AshTide tide = v.Tide;
            AshTideLevers levers = tide.Levers;
            // A tide's hold: the first tide on an endless floor, and the first tide of a floor whose last minute it starts in.
            float hold = tide.TideStart(0) + levers.FloodSeconds - .5f;
            float endless = float.PositiveInfinity, shortFloor = tide.TideStart(0) + 1f;
            if (tide.Read(hold, endless).Phase != AshTidePhase.Holding || tide.Read(hold, shortFloor).Phase != AshTidePhase.Holding)
                throw new InvalidOperationException("The validator reads the tides at their hold.");
            float slowed = HeroPace * tide.HeroPaceShare;
            Escape(v, hold, endless, out v.NormalEscape, out v.NormalCovered, out int normalTrapped, out float normalDeep, v.NormalEscapePath);
            Escape(v, hold, shortFloor, out v.BandEscape, out v.BandCovered, out int bandTrapped, out float bandDeep, v.BandEscapePath);
            v.NormalEscapeSeconds = v.NormalEscape / slowed;
            v.BandEscapeSeconds = v.BandEscape / slowed;
            v.NormalEscapeDrain = v.NormalEscapeSeconds * tide.DrainPerSecond;
            v.BandEscapeDrain = v.BandEscapeSeconds * tide.DrainPerSecond;
            v.DeepestDetour = Math.Max(normalDeep, bandDeep);
            Add(v, "T2", "the escape is short: from every cell a tide covers, the walk to dry ground costs at most half the hero's health",
                v.NormalEscapeDrain <= MaxEscapeDrain && v.BandEscapeDrain <= MaxEscapeDrain && normalTrapped + bandTrapped == 0,
                (normalTrapped + bandTrapped > 0 ? $"{normalTrapped} and {bandTrapped} covered nodes with no way out at all; " : "") +
                $"a tide (to y {F(tide.NormalStopY)}): {v.NormalCovered} walker nodes covered, the worst walk out {F(v.NormalEscape)} units, {F(v.NormalEscapeSeconds)} s at the slowed {F(slowed)} units a second, {P(v.NormalEscapeDrain)} of the hero's health; the last minute's (to y {F(tide.BandStopY)}): {v.BandCovered} nodes, {F(v.BandEscape)} units, {F(v.BandEscapeSeconds)} s, {P(v.BandEscapeDrain)} (the lattice's walk, at most 8 % over the exact; the entry passage stays dry)");
            Add(v, "T3", "no dead end in a tide's area: no walk out leads away from dry ground first", v.DeepestDetour <= DeadEndSlack,
                $"the most any walk out leads away from the dry ground it reaches (by line, against where it set out): {F(normalDeep)} for a tide, {F(bandDeep)} for the last minute's (at most {F(DeadEndSlack)})");
        }

        // The walk out from every covered walker node to the nearest dry one (a field from every dry node at once, down the
        // lattice's moves), the worst of them with its path, and the most any walk out leads away from the dry ground it reaches.
        // A covered node with no walk out at all (shut in) is trapped: the escape is then none.
        private static void Escape(ObservatoryValidation v, float clock, float floorLength, out float worst, out int covered,
            out int trapped, out float deepest, List<float> path)
        {
            OpenMap map = v.Map;
            int n = map.NodeCount;
            var cost = new int[n];
            var queue = new SortedSet<long>();
            covered = 0;
            for (int node = 0; node < n; node++)
            {
                cost[node] = OpenMapField.Unreached;
                if (!map.Clear(node))
                    continue;
                if (v.Tide.InAsh(clock, floorLength, map.NodeX(node), map.NodeY(node)))
                {
                    covered++;
                    continue;
                }
                cost[node] = 0;
                queue.Add(node);
            }
            while (queue.Count > 0)
            {
                long top = queue.Min;
                queue.Remove(top);
                int node = (int)(top & 0xffffffff), here = (int)(top >> 32);
                if (here != cost[node])
                    continue;
                int moves = map.Moves(node);
                for (int d = 0; d < OpenMap.Directions; d++)
                {
                    if ((moves & (1 << d)) == 0)
                        continue;
                    int next = map.Step(node, d);
                    int reach = here + OpenMap.StepCost(d);
                    if (reach >= cost[next])
                        continue;
                    cost[next] = reach;
                    queue.Add(((long)reach << 32) | (uint)next);
                }
            }
            // A covered node's depth in the ash: its distance by line to the nearest dry walker node (through walls: how deep
            // it stands, not how far it walks), which breaks the ties down the field. The dry entry passage below the basin is
            // dry ground like the strip above.
            var dryX = new List<float>();
            var dryY = new List<float>();
            for (int node = 0; node < n; node++)
                if (cost[node] == 0)
                {
                    dryX.Add(map.NodeX(node));
                    dryY.Add(map.NodeY(node));
                }
            var depth = new float[n];
            trapped = 0;
            for (int node = 0; node < n; node++)
            {
                if (!map.Clear(node) || cost[node] == 0)
                    continue;
                if (cost[node] == OpenMapField.Unreached)
                {
                    trapped++;
                    continue;
                }
                float best = float.PositiveInfinity, x = map.NodeX(node), y = map.NodeY(node);
                for (int k = 0; k < dryX.Count; k++)
                    best = Math.Min(best, (dryX[k] - x) * (dryX[k] - x) + (dryY[k] - y) * (dryY[k] - y));
                depth[node] = (float)Math.Sqrt(best);
            }
            // Down the field from a node to dry ground, the shallowest neighbour first on a tie.
            int Down(int at)
            {
                int best = -1;
                int moves = map.Moves(at);
                for (int d = 0; d < OpenMap.Directions; d++)
                {
                    if ((moves & (1 << d)) == 0)
                        continue;
                    int next = map.Step(at, d);
                    if (cost[next] + OpenMap.StepCost(d) == cost[at] && (best < 0 || depth[next] < depth[best]))
                        best = next;
                }
                return best;
            }
            int worstNode = -1;
            deepest = 0f;
            for (int node = 0; node < n; node++)
            {
                if (!map.Clear(node) || cost[node] == 0 || cost[node] == OpenMapField.Unreached)
                    continue;
                if (worstNode < 0 || cost[node] > cost[worstNode])
                    worstNode = node;
                // A dead end: the walk out first leads away from the dry ground it reaches - out of a pocket by the way in -
                // farther by line from its end than where it set out. Measured against its own end, not the nearest dry
                // ground by line, so a walk to the passage that is shorter on foot than the terrace nearer by line is
                // none.
                int end = node;
                while (cost[end] > 0)
                    end = Down(end);
                float ex = map.NodeX(end), ey = map.NodeY(end);
                float Away(int at) => (float)Math.Sqrt((map.NodeX(at) - ex) * (map.NodeX(at) - ex) + (map.NodeY(at) - ey) * (map.NodeY(at) - ey));
                float start = Away(node), most = start;
                for (int at = Down(node); cost[at] > 0; at = Down(at))
                    most = Math.Max(most, Away(at));
                deepest = Math.Max(deepest, most - start);
            }
            worst = trapped > 0 ? float.PositiveInfinity : worstNode < 0 ? 0f : cost[worstNode] / (float)OpenMapField.Unit;
            if (worstNode < 0)
                return;
            for (int at = worstNode; ; at = Down(at))
            {
                path.Add(map.NodeX(at));
                path.Add(map.NodeY(at));
                if (cost[at] == 0)
                    break;
            }
        }

        // ---- B: docs/65 V4's balcony (reported) ----------------------------------------------------------------------------

        // From each walker node as the hero's: the walker nodes within the Bow's reach by line whose walk to the hero is more
        // than BalconyDetour longer than the line; a node with BalconyPatch or more of them is a balcony.
        private static void Balcony(ObservatoryValidation v, OpenMapField fromEntry)
        {
            OpenMap map = v.Map;
            var field = new OpenMapField(map.NodeCount);
            int bound = (int)((float)((BalconyReach + BalconyDetour) * OpenMapField.Unit) + .5f);
            int reach = (int)Math.Ceiling(BalconyReach);
            int balconies = 0, worstPatch = 0;
            float worstX = 0f, worstY = 0f;
            for (int node = 0; node < map.NodeCount; node++)
            {
                if (!map.Clear(node) || fromEntry[node] == OpenMapField.Unreached)
                    continue;
                v.Nav.Build(field, node, bound);
                int i0 = node % map.NodeColumns, j0 = node / map.NodeColumns, patch = 0;
                for (int dj = -reach; dj <= reach; dj++)
                    for (int di = -reach; di <= reach; di++)
                    {
                        int i = i0 + di, j = j0 + dj;
                        if (i < 0 || j < 0 || i >= map.NodeColumns || j > map.Rows)
                            continue;
                        float line = (float)Math.Sqrt(di * di + dj * dj);
                        int target = j * map.NodeColumns + i;
                        if (line > BalconyReach || !map.Clear(target) || fromEntry[target] == OpenMapField.Unreached)
                            continue;
                        int walked = field[target];
                        if (walked == OpenMapField.Unreached || walked > (line + BalconyDetour) * OpenMapField.Unit)
                            patch++;
                    }
                if (patch >= BalconyPatch)
                    balconies++;
                if (patch > worstPatch)
                {
                    worstPatch = patch;
                    worstX = map.NodeX(node);
                    worstY = map.NodeY(node);
                }
            }
            v.BalconyNodes = balconies;
            v.WorstBalconyPatch = worstPatch;
            Add(v, "B", "docs/65 V4's balcony (reported, not gated): ground within the Bow's 5 whose walk is 14 longer", true,
                $"{balconies} walker nodes see a patch of {BalconyPatch} or more such nodes; the largest patch {worstPatch}" +
                (worstPatch > 0 ? $" from ({F(worstX)}, {F(worstY)})" : ""));
        }

        // ---- V11: one layout, one map and fields -------------------------------------------------------------------------

        private static void V11(ObservatoryValidation v, OpenMapLayout layout, int entry, int gate)
        {
            OpenMap again = layout.Build();
            var nav = new OpenMapNav(again);
            v.CellChecksum = v.Map.Checksum();
            v.EntryFieldChecksum = v.Nav.SiteField(entry).Checksum();
            v.GateFieldChecksum = v.Nav.SiteField(gate).Checksum();
            bool same = again.Checksum() == v.CellChecksum && nav.SiteField(entry).Checksum() == v.EntryFieldChecksum &&
                        nav.SiteField(gate).Checksum() == v.GateFieldChecksum;
            Add(v, "V11", "the same layout builds the same map and fields (checksums pinned by the tests)", same,
                $"cells {v.CellChecksum:x8}, the entry's field {v.EntryFieldChecksum:x8}, the gate's field {v.GateFieldChecksum:x8}");
        }

        // ---- docs/71 A1: the Starved Astronomer's rows ---------------------------------------------------------------------

        // T2-called's bar (docs/71 3.6): the called ash's drain over the worst walk out at most half the hero's health.
        public const float MaxCalledDrain = .5f;
        // T5's circle. docs/71 3.6 asked for 4.5 - the careful pilot's threshold between walking round him and stepping out
        // past the beam's reach, not the beam's own (A1, docs/71 12.4) - kept here as A1's bar, reported. docs/71 A1b reads
        // the circle from his fight instead (CircleRadiusFor). Its tip asks for no wider ring: the narrower the ring the
        // slower the beam's tip on it (2.14 units a second on a 3.75 ring in phase two, 2.57 on 4.5, against the dry hero's
        // 3.5 and the slowed 2.1), so any ring a hero walks outwalks it. What a ring must give is room from him: a hero
        // circling clear of his sextant's reach, with a step of the beam's width to the side of the lane as it comes round
        // and the walker's margin - the sextant's 1.7 + the beam's 1.4 + 0.6 = 3.7.
        public const float PilotCircleRadius = 4.5f;

        // T5's circle for his sextant's reach and the beam's width: reach + width + the walker's margin (HeroMotion.EdgeMargin).
        public static float CircleRadiusFor(float sextantReach, float beamWidth) =>
            (float)((float)(sextantReach + beamWidth) + HeroMotion.EdgeMargin);

        // The rows for his called tide (docs/71 3.6) on the layout at his levers (null: AstronomerRule's) and the floor's
        // (null: AshTideRule's):
        //   T2-called - for the called line, the worst walk out at the slowed pace from a hero caught as the rise begins - at
        //               the front's edge as it sets out from where the floor's front stands (the basin's wall, a tide's line,
        //               the last minute's band) - with the drain off until the hold (CalledTide.Drains): at most
        //               MaxCalledDrain of the hero's health. Read beside it, not a bar: a hero anywhere in the floor's ash as
        //               the rise begins (the floor's own drain is its T2's; this is the call's on top).
        //   T5        - the north terrace's dry floor in phase two (walker nodes north of the line and of the north break,
        //               the dome and the telescopes solid) and the widest circle it holds round any point: one of
        //               CircleRadiusFor (clear of his sextant by the beam's width and the walker's margin; docs/71 A1b, in
        //               A1's 4.5's place - PilotCircleRadius, reported), so a hero can circle him there; the beam's tip on
        //               the widest ring in phase two reported against the hero's pace, dry and slowed.
        public static AstronomerValidation ValidateAstronomer(AstronomerLevers levers = null, AshTideLevers ash = null)
        {
            AstronomerLevers l = (levers ?? new AstronomerLevers()).Copy();
            l.Check();
            OpenMap map = AshenObservatoryLayout.Layout.Build();
            var tide = new AshTide(ash ?? new AshTideLevers(), AshenObservatoryLayout.BasinSouthY, AshenObservatoryLayout.FirstBreakY);
            var v = new AstronomerValidation { Map = map, Tide = tide, LineY = l.CallLineY };
            float slowed = HeroPace * tide.HeroPaceShare;
            v.SlowedPace = slowed;
            v.CircleRadius = CircleRadiusFor(DescentSimulation.StarvedAstronomer.Reach, l.BeamWidth);
            int n = map.NodeCount;
            // The walk out of the called ash: a field from every dry walker node at once (north of the line).
            var cost = new int[n];
            var queue = new SortedSet<long>();
            for (int node = 0; node < n; node++)
            {
                cost[node] = OpenMapField.Unreached;
                if (!map.Clear(node))
                    continue;
                if (map.NodeY(node) < l.CallLineY)
                {
                    v.Covered++;
                    continue;
                }
                cost[node] = 0;
                queue.Add(node);
            }
            while (queue.Count > 0)
            {
                long top = queue.Min;
                queue.Remove(top);
                int node = (int)(top & 0xffffffff), here = (int)(top >> 32);
                if (here != cost[node])
                    continue;
                int moves = map.Moves(node);
                for (int d = 0; d < OpenMap.Directions; d++)
                {
                    if ((moves & (1 << d)) == 0)
                        continue;
                    int next = map.Step(node, d);
                    int reach = here + OpenMap.StepCost(d);
                    if (reach >= cost[next])
                        continue;
                    cost[next] = reach;
                    queue.Add(((long)reach << 32) | (uint)next);
                }
            }
            float[] fronts = { tide.BasinSouthY, tide.NormalStopY, tide.BandStopY };
            string[] names = { "the floor dry (the basin's wall)", "a tide held (its line)", "the last minute's band held" };
            v.Fronts = fronts;
            v.EdgeWalk = new float[fronts.Length];
            v.EdgeDrain = new float[fronts.Length];
            v.DeepWalk = new float[fronts.Length];
            v.DeepDrain = new float[fronts.Length];
            v.Rise = new float[fronts.Length];
            for (int node = 0; node < n; node++)
                if (map.Clear(node) && cost[node] == OpenMapField.Unreached)
                    v.Trapped++;
            for (int k = 0; k < fronts.Length; k++)
            {
                float f0 = fronts[k];
                v.Rise[k] = (float)((l.CallLineY - f0) / l.CallRiseUnitsPerSecond);
                float hold = l.DrainsWhileRising ? 0f : v.Rise[k];
                for (int node = 0; node < n; node++)
                {
                    if (!map.Clear(node) || cost[node] == 0 || cost[node] == OpenMapField.Unreached)
                        continue;
                    float y = map.NodeY(node);
                    float walk = cost[node] / (float)OpenMapField.Unit;
                    float drain = Math.Max(0f, walk / slowed - hold) * tide.DrainPerSecond;
                    // The dry entry passage below the basin is in no ash.
                    if (y < tide.BasinSouthY)
                        continue;
                    // At the front's edge as it sets out (within a unit of it): caught by the rise at once.
                    if (y >= f0 - 1f && y < f0 + 1f && drain >= v.EdgeDrain[k])
                    {
                        v.EdgeDrain[k] = drain;
                        v.EdgeWalk[k] = walk;
                    }
                    // Anywhere in the floor's ash as it sets out.
                    if (y < f0 && drain >= v.DeepDrain[k])
                    {
                        v.DeepDrain[k] = drain;
                        v.DeepWalk[k] = walk;
                    }
                }
            }
            for (int k = 0; k < fronts.Length; k++)
                if (v.EdgeDrain[k] > v.WorstEdgeDrain)
                {
                    v.WorstEdgeDrain = v.EdgeDrain[k];
                    v.WorstEdgeFront = fronts[k];
                }
            var detail = new StringBuilder();
            detail.Append($"{v.Covered} walker nodes under the line (y {F(l.CallLineY)}); the slowed pace {F(slowed)} units a second, the rise {F(l.CallRiseUnitsPerSecond)}, the drain {(l.DrainsWhileRising ? "from the rise" : "on the hold")}; ");
            for (int k = 0; k < fronts.Length; k++)
                detail.Append($"{names[k]} (y {F(fronts[k])}; the rise {F(v.Rise[k])} s): at the front's edge the worst walk {F(v.EdgeWalk[k])} units, {P(v.EdgeDrain[k])}; anywhere in the floor's ash {F(v.DeepWalk[k])} units, {P(v.DeepDrain[k])} (reported)" + (k + 1 < fronts.Length ? "; " : string.Empty));
            AddTo(v, "T2-called", "the called tide pushes, it does not kill: caught at its front as it rises, the walk out costs at most half the hero's health",
                v.Trapped == 0 && v.WorstEdgeDrain <= MaxCalledDrain, (v.Trapped > 0 ? $"{v.Trapped} nodes with no way out; " : string.Empty) + detail);

            // T5: the north terrace in phase two, and the widest circle a hero walks round a point on it: every point of the
            // ring (each RingStepDegrees) on the walker's ground (HeroMotion.EdgeMargin) north of the line and of the north
            // break, each step to the next a straight walk on one level (OpenMap.Segment: no ledge).
            float floorY = Math.Max(l.CallLineY, AshenObservatoryLayout.SecondBreakY);
            for (int node = 0; node < n; node++)
                if (map.Clear(node) && map.NodeY(node) > floorY)
                    v.NorthNodes++;
            for (float cy = floorY + RingCentreStep; cy < AshenObservatoryLayout.NorthY; cy += RingCentreStep)
            for (float cx = -AshenObservatoryLayout.Columns / 2f; cx <= AshenObservatoryLayout.Columns / 2f; cx += RingCentreStep)
            {
                if (!map.Contains(cx, cy, HeroMotion.EdgeMargin))
                    continue;
                float widest = 0f;
                for (float radius = RingLargest; radius >= RingSmallest - 1e-3f; radius -= RingStep)
                    if (RingWalkable(map, cx, cy, radius, floorY))
                    {
                        widest = radius;
                        break;
                    }
                if (widest >= v.CircleRadius - 1e-3f)
                    v.CircleCentres++;
                if (widest >= PilotCircleRadius - 1e-3f)
                    v.PilotCircleCentres++;
                if (widest > v.WidestCircle)
                {
                    v.WidestCircle = widest;
                    v.WidestX = cx;
                    v.WidestY = cy;
                }
            }
            v.WidestTip = (float)(2.0 * Math.PI * v.WidestCircle / l.TurnSecondsPhaseTwo);
            AddTo(v, "T5", "the north terrace holds a circle round him in phase two, clear of his sextant by the beam's width (a hero circles him there)", v.WidestCircle >= v.CircleRadius - 1e-3f,
                $"{v.NorthNodes} walker nodes north of y {F(floorY)} (the dome, the telescopes and the stairs' posts solid); the widest circle a hero walks round a point {F(v.WidestCircle)} (round ({F(v.WidestX)}, {F(v.WidestY)}), at the walker's margin, no ledge crossed), its phase-two tip {F(v.WidestTip)} units a second against the hero's {F(HeroPace)} ({F(slowed)} slowed); {v.CircleCentres} points hold one of {F(v.CircleRadius)} (his sextant's {F(DescentSimulation.StarvedAstronomer.Reach)} + the beam's {F(l.BeamWidth)} + the walker's {F(HeroMotion.EdgeMargin)}), {v.PilotCircleCentres} A1's {F(PilotCircleRadius)} (centres every {F(RingCentreStep)}, radii {F(RingSmallest)}-{F(RingLargest)} by {F(RingStep)})");
            return v;
        }

        // T5's search: the ring's points every RingStepDegrees, its centres every RingCentreStep, its radii.
        private const float RingStepDegrees = 6f;
        private const float RingCentreStep = .5f;
        private const float RingLargest = 6f;
        private const float RingSmallest = 2f;
        private const float RingStep = .25f;

        private static bool RingWalkable(OpenMap map, float cx, float cy, float radius, float floorY)
        {
            float lastX = float.NaN, lastY = float.NaN, firstX = 0f, firstY = 0f;
            for (float degrees = 0f; degrees < 360f; degrees += RingStepDegrees)
            {
                double a = degrees * Math.PI / 180.0;
                float x = cx + (float)(radius * Math.Cos(a)), y = cy + (float)(radius * Math.Sin(a));
                if (y < floorY || !map.Contains(x, y, HeroMotion.EdgeMargin))
                    return false;
                if (float.IsNaN(lastX))
                {
                    firstX = x;
                    firstY = y;
                }
                else if (!map.Segment(lastX, lastY, x, y, HeroMotion.EdgeMargin))
                    return false;
                lastX = x;
                lastY = y;
            }
            return map.Segment(lastX, lastY, firstX, firstY, HeroMotion.EdgeMargin);
        }

        private static void AddTo(AstronomerValidation v, string id, string rule, bool passed, string detail) =>
            v.Rules.Add(new OpenMapRuleResult { Id = id, Rule = rule, Passed = passed, Detail = detail });
    }

    // docs/71 A1's validation of the Observatory for the Starved Astronomer's fight (AshenObservatoryValidator.
    // ValidateAstronomer): T2-called and T5, and the numbers they read.
    public sealed class AstronomerValidation
    {
        public OpenMap Map;
        public AshTide Tide;
        public readonly List<OpenMapRuleResult> Rules = new List<OpenMapRuleResult>();
        public float LineY;
        public float SlowedPace;
        // Walker nodes under the called line, and those with no walk out at all.
        public int Covered;
        public int Trapped;
        // For each front the floor's ash rises from (the basin's wall, a tide's line, the band): the rise's seconds to the
        // line, the worst walk out (units) and its drain at the front's edge, and anywhere in the floor's ash (reported).
        public float[] Fronts;
        public float[] Rise;
        public float[] EdgeWalk;
        public float[] EdgeDrain;
        public float[] DeepWalk;
        public float[] DeepDrain;
        public float WorstEdgeDrain;
        public float WorstEdgeFront;
        // T5: the north terrace's dry walker nodes, the widest clear circle and where, the circle the row asks for
        // (AshenObservatoryValidator.CircleRadiusFor) and the points that hold it, and those that hold A1's 4.5.
        public int NorthNodes;
        public float WidestCircle;
        public float WidestX;
        public float WidestY;
        public float CircleRadius;
        public float WidestTip;
        public int CircleCentres;
        public int PilotCircleCentres;

        public bool Passed => Rules.TrueForAll(r => r.Passed);

        public OpenMapRuleResult this[string id] => Rules.Find(r => r.Id == id);

        public string Report()
        {
            var text = new StringBuilder();
            text.Append("| Rule | ").Append(AshenObservatoryLayout.Name).Append(" | Reading |\n|---|---|---|\n");
            foreach (OpenMapRuleResult rule in Rules)
                text.Append("| ").Append(rule.Id).Append(' ').Append(rule.Rule).Append(" | ")
                    .Append(rule.Passed ? "pass" : "**FAIL**").Append(" | ").Append(rule.Detail).Append(" |\n");
            return text.ToString();
        }
    }
}
