using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Cryptforge.Art;
using Cryptforge.Combat;

namespace Cryptforge.Tests
{
    // The Choir of Gears' validation (docs/66 C1): the rules' readings and the numbers they read, for the tests, docs/66's
    // "C1 as built" and the drawing.
    public sealed class ChoirValidation
    {
        public OpenMap Map;
        public BellHall Hall;
        public BellLevers Levers;
        public readonly List<OpenMapRuleResult> Rules = new List<OpenMapRuleResult>();
        // Each pillar's strip: the walkable cells of the hall whose centre lies in its shadow, the walker nodes standing in
        // it (reached from E), and how far from the bell those nodes run.
        public int[] StripCells;
        public int[] StripNodes;
        public float[] StripNear;
        public float[] StripFar;
        // The shade's reach. A hall cell is a walkable cell whose centre lies in the hall's octagon and where a walker stands
        // (a clear corner); its walk is from its centre to the nearest strip node (0 when its centre is in a shadow): the
        // walk to its nearest clear corner, then OpenMapNav's field from there. ToShelter is the walk to the nearest node a
        // front never strikes, a strip's or one outside the hall (a chapel's door, the gate's alcove, the entry passage).
        // Cell index row * Columns + column; NaN for a cell that is not a hall cell.
        public float[] ToShade;
        public float[] ToShelter;
        public int HallCells;
        // The strips' nearest walker node from the bell. The budgets, floor units at the hero's pace: the warning alone (the
        // lead's rule), and the race with the front (the warning and the front's run to StripEntry,
        // ChoirOfGearsValidator.FrontReach).
        public float StripEntry;
        public float WarningReach;
        public float FrontReach;
        // The hall cells past each budget: to the shade, and to any shelter.
        public readonly List<int> PastWarning = new List<int>();
        public readonly List<int> PastFront = new List<int>();
        public readonly List<int> ShelterPastWarning = new List<int>();
        public readonly List<int> ShelterPastFront = new List<int>();
        public float WorstToShade;
        public float WorstToShelter;
        // Floor 1's route from E through D1, D2, F, D3 and D4 to G (OpenMapNav's walk), and the gate wave's slots that fit.
        public float Route;
        public int GateSlots;
        public uint CellChecksum;

        public bool Passed => Rules.TrueForAll(r => r.Passed);

        public OpenMapRuleResult this[string id] => Rules.Find(r => r.Id == id);

        public string Report()
        {
            var text = new StringBuilder();
            text.Append("| Rule | ").Append(ChoirOfGearsLayout.Name).Append(" | Reading |\n|---|---|---|\n");
            foreach (OpenMapRuleResult rule in Rules)
                text.Append("| ").Append(rule.Id).Append(' ').Append(rule.Rule).Append(" | ")
                    .Append(rule.Passed ? "pass" : "**FAIL**").Append(" | ").Append(rule.Detail).Append(" |\n");
            return text.ToString();
        }
    }

    // docs/66 C1's validator for the Choir of Gears, beside OpenMapValidator (whose rules read the Outworks' objectives): the
    // markers in docs/66 M0's format, every cell on foot from the entry (no cell enclosed), the chapels, the Forge, the
    // gate and the entry reached and the gate's apron, a safe strip behind every pillar, and each hall spot's walk to its nearest shadow against the bell's warning at the
    // hero's pace. The walks are OpenMapNav's: its fields on the walkers' lattice (margin 0.6), 10 a straight step and 14 a
    // diagonal, so they are the octile walk the game's pursuit reads, a little longer than a straight line.
    public static class ChoirOfGearsValidator
    {
        // The hero's walk, units a second (the foundry's pace: HeroMotion's speed on the heroes' assets).
        public const float HeroPace = 3.5f;
        // A strip holds at least this many walker nodes: room for the hero and a step either way.
        public const int MinStripNodes = 6;

        // The budget of the race with the front: the hero who sets off as the warning starts is safe when it enters its
        // shadow before the front reaches the point where it enters. The front outruns every walker, so a walker's lead on
        // it only shrinks on the way and whether it stays ahead is read where it enters; and no strip's walker node lies
        // nearer the bell than entry units (the strips' nearest, past the pillars' far faces), so the front reaches no entry
        // before warning + entry / speed. Conservative by how much farther out a walker's own entry lies.
        public static float FrontReach(BellLevers levers, float entry) =>
            (levers.WarningSeconds + entry / levers.WaveSpeed) * HeroPace;

        public static ChoirValidation Validate(BellLevers levers = null)
        {
            levers = levers ?? new BellLevers();
            levers.Check();
            OpenMap map = ChoirOfGearsLayout.Build();
            BellHall hall = ChoirOfGearsLayout.Hall(map, levers.ShadowHalfWidth);
            var v = new ChoirValidation { Map = map, Hall = hall, Levers = levers, CellChecksum = map.Checksum() };
            int entry = map.SiteIndex(OpenMapSiteKind.Entry, 1);
            if (entry < 0)
                throw new InvalidOperationException("The Choir has an entry.");
            OpenMapField fromEntry = map.Nav.SiteField(entry);

            Counts(v);
            OnFoot(v, fromEntry, entry);
            Sites(v, fromEntry);
            Strips(v, fromEntry);
            Shade(v, fromEntry);
            return v;
        }

        private static void Add(ChoirValidation v, string id, string rule, bool passed, string detail) =>
            v.Rules.Add(new OpenMapRuleResult { Id = id, Rule = rule, Passed = passed, Detail = detail });

        private static string F(float value) => float.IsInfinity(value) ? "none" : value.ToString("0.00", CultureInfo.InvariantCulture);

        // A cell as its offset from the bell's cell, (i, j).
        public static string Offset(OpenMap map, int cell) =>
            "(" + (cell % map.Columns - ChoirOfGearsLayout.BellColumn) + ", " + (cell / map.Columns - ChoirOfGearsLayout.BellRow) + ")";

        // ---- C: the markers ----------------------------------------------------------------------------------------

        private static void Counts(ChoirValidation v)
        {
            OpenMap map = v.Map;
            int entries = map.SiteCount(OpenMapSiteKind.Entry), gates = map.SiteCount(OpenMapSiteKind.Gate);
            int forges = map.SiteCount(OpenMapSiteKind.Forge), districts = map.SiteCount(OpenMapSiteKind.HallDistrict);
            int altars = map.SiteCount(OpenMapSiteKind.Altar), mouths = map.SiteCount(OpenMapSiteKind.Mouth);
            int landmarks = map.SiteCount(OpenMapSiteKind.Landmark);
            bool numbered = Numbered(map, OpenMapSiteKind.HallDistrict, 4) && Numbered(map, OpenMapSiteKind.Altar, 2) &&
                            Numbered(map, OpenMapSiteKind.Mouth, 8);
            bool passed = entries == 1 && gates == 1 && forges == 1 && districts == 4 && altars == 2 && mouths == 8 &&
                          landmarks == 2 && numbered && map.Sites.Count == 19 && v.Hall.PillarCount == 8;
            Add(v, "C", "the markers (docs/66 M0's format)", passed,
                $"E {entries}, G {gates}, F {forges}, D (the chapels) {districts}, Y (the altars) {altars}, H (the openings) {mouths}, landmarks {landmarks} (T the bell's dais, B the Forge's furnace); pillars {v.Hall.PillarCount}");
        }

        // A kind numbered 1..count, each once (OpenMapSites' rule).
        private static bool Numbered(OpenMap map, OpenMapSiteKind kind, int count)
        {
            if (map.SiteCount(kind) != count)
                return false;
            for (int ordinal = 1; ordinal <= count; ordinal++)
            {
                int seen = 0;
                foreach (OpenMapSite site in map.Sites)
                    if (site.Kind == kind && site.Ordinal == ordinal)
                        seen++;
                if (seen != 1)
                    return false;
            }
            return true;
        }

        // ---- R1: every walkable cell and every walker node on foot from E: no cell enclosed -----------------------

        private static void OnFoot(ChoirValidation v, OpenMapField fromEntry, int entry)
        {
            OpenMap map = v.Map;
            OpenMapSite e = map.Sites[entry];
            bool[] reached = OpenMapValidator.Reach(map, e.Column, e.Row);
            int walkable = 0, missed = 0;
            string first = null;
            for (int cell = 0; cell < reached.Length; cell++)
            {
                if (!OpenMap.IsWalkable(map.Cell(cell % map.Columns, cell / map.Columns)))
                    continue;
                walkable++;
                if (reached[cell])
                    continue;
                missed++;
                first = first ?? Offset(map, cell);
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
            Add(v, "R1", "every walkable cell on foot from E; no cell enclosed", missed == 0 && cut == 0,
                $"{walkable - missed} of {walkable} cells by linked neighbours; {clear - cut} of {clear} walker nodes (margin 0.6)" +
                (first != null ? "; first missed " + first : ""));
        }

        // ---- R2: the chapels, the Forge, the gate and the entry - and the altars and the openings - on foot from E -

        private static void Sites(ChoirValidation v, OpenMapField fromEntry)
        {
            OpenMap map = v.Map;
            var missed = new List<string>();
            var walks = new List<string>();
            int sites = 0;
            foreach (OpenMapSite site in map.Sites)
            {
                if (site.Kind == OpenMapSiteKind.Landmark)
                    continue;
                sites++;
                int cost = float.IsNaN(site.X) ? OpenMapField.Unreached : fromEntry[map.EntryNode(site.X, site.Y)];
                if (cost == OpenMapField.Unreached)
                    missed.Add(Label(site));
                else if (site.Kind != OpenMapSiteKind.Mouth && site.Kind != OpenMapSiteKind.Entry)
                    walks.Add(Label(site) + " " + F(cost / (float)OpenMapField.Unit));
            }
            // Floor 1's route as docs/66 M0's test floor plays it: E (the first hall), D1 and D2 (halls 2 and 3), the Forge,
            // D3 (the Captain's post), D4 (its copy), G - each leg down its goal's static field.
            var legs = new List<string>();
            v.Route = 0f;
            string[] route = { "E", "D1", "D2", "F", "D3", "D4", "G" };
            for (int leg = 1; leg < route.Length; leg++)
            {
                int from = SiteOf(map, route[leg - 1]), to = SiteOf(map, route[leg]);
                int cost = from < 0 || to < 0 ? OpenMapField.Unreached
                    : map.Nav.SiteField(to)[map.EntryNode(map.Sites[from].X, map.Sites[from].Y)];
                float units = cost == OpenMapField.Unreached ? float.PositiveInfinity : cost / (float)OpenMapField.Unit;
                v.Route += units;
                legs.Add(route[leg - 1] + "-" + route[leg] + " " + F(units));
            }
            // The gate's apron: the gate wave's slots as OpenMapSites.GateSpot places them (the boss at G, an escort
            // alternately west and east 1.3 further out each pair, else 1.3 further south up to four rows), counted until
            // the first slot with no floor.
            int gate = SiteOf(map, "G");
            v.GateSlots = 0;
            if (gate >= 0)
                while (v.GateSlots < MaxGateSlots && GateSpot(map, map.Sites[gate], v.GateSlots))
                    v.GateSlots++;
            Add(v, "R2", "the chapels, the Forge, the gate and the entry on foot from E; the gate's apron",
                missed.Count == 0 && v.GateSlots >= MinGateSlots,
                $"{sites - missed.Count} of {sites} sites (E, G, F, D1-D4, Y1-Y2, H1-H8); walks from E: {string.Join(", ", walks)}; floor 1's route {F(v.Route)} ({string.Join(", ", legs)}); the gate's wave fits {v.GateSlots} of {MaxGateSlots} slots (at least {MinGateSlots})" +
                (missed.Count > 0 ? "; missed " + string.Join(", ", missed) : ""));
        }

        // The gate's wave: one to three bodies today (docs/66 M0: floor 1's Warden alone, floor 2's Regent with two Cinder
        // Mites); M0's test hall fits nine.
        public const int MinGateSlots = 3;
        public const int MaxGateSlots = 9;

        // OpenMapSites.GateSpot's arithmetic (docs/66 M0, worktree-agent-a98128728c97aa35a at 40a5d440), read here so the
        // Choir's apron is checked before the branches meet.
        private static bool GateSpot(OpenMap map, OpenMapSite gate, int slot)
        {
            if (slot == 0)
                return !float.IsNaN(gate.X);
            const float spacing = FoundryMap.GateBossSpacing;
            float across = (float)(((slot + 1) / 2) * (slot % 2 == 1 ? -spacing : spacing));
            for (int row = 0; row <= 4; row++)
            {
                float sx = gate.X + across, sy = gate.Y - (float)(row * spacing);
                if (map.Contains(sx, sy, OpenMap.SpawnMargin) && map.Segment(gate.X, gate.Y, sx, sy, HeroMotion.EdgeMargin))
                    return true;
            }
            return false;
        }

        // The site a marker's label names (E, G, F, D1..., Y1..., H1...), -1 for none.
        public static int SiteOf(OpenMap map, string label)
        {
            int ordinal = label.Length > 1 ? int.Parse(label.Substring(1), CultureInfo.InvariantCulture) : 1;
            return map.SiteIndex(OpenMapLayout.KindOf(label), ordinal);
        }

        private static string Label(OpenMapSite site)
        {
            switch (site.Kind)
            {
                case OpenMapSiteKind.Entry: return "E";
                case OpenMapSiteKind.Gate: return "G";
                case OpenMapSiteKind.Forge: return "F";
                case OpenMapSiteKind.HallDistrict: return "D" + site.Ordinal;
                case OpenMapSiteKind.Altar: return "Y" + site.Ordinal;
                case OpenMapSiteKind.Mouth: return "H" + site.Ordinal;
                default: return site.ToString();
            }
        }

        // ---- R3: a safe strip of walkable ground behind every pillar ----------------------------------------------

        private static void Strips(ChoirValidation v, OpenMapField fromEntry)
        {
            OpenMap map = v.Map;
            BellHall hall = v.Hall;
            int pillars = hall.PillarCount;
            v.StripCells = new int[pillars];
            v.StripNodes = new int[pillars];
            v.StripNear = new float[pillars];
            v.StripFar = new float[pillars];
            for (int k = 0; k < pillars; k++)
            {
                v.StripNear[k] = float.PositiveInfinity;
                v.StripFar[k] = 0f;
            }
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    float x = map.CentreX(column), y = map.CentreY(row);
                    if (!OpenMap.IsWalkable(map.Cell(column, row)) || !hall.Contains(x, y))
                        continue;
                    int k = hall.Shadow(x, y);
                    if (k >= 0)
                        v.StripCells[k]++;
                }
            for (int node = 0; node < map.NodeCount; node++)
            {
                if (!map.Clear(node) || fromEntry[node] == OpenMapField.Unreached)
                    continue;
                float x = map.NodeX(node), y = map.NodeY(node);
                if (!hall.Contains(x, y))
                    continue;
                int k = hall.Shadow(x, y);
                if (k < 0)
                    continue;
                v.StripNodes[k]++;
                float r = Distance(x, y, hall.CentreX, hall.CentreY);
                v.StripNear[k] = Math.Min(v.StripNear[k], r);
                v.StripFar[k] = Math.Max(v.StripFar[k], r);
            }
            bool passed = true;
            var parts = new List<string>();
            for (int k = 0; k < pillars; k++)
            {
                passed &= v.StripNodes[k] >= MinStripNodes;
                parts.Add($"P{k + 1} {v.StripCells[k]} cells, {v.StripNodes[k]} nodes {F(v.StripNear[k])}-{F(v.StripFar[k])}");
            }
            Add(v, "R3", "a safe strip behind every pillar", passed,
                $"each strip's walkable cells in the hall, its walker nodes reached from E (at least {MinStripNodes}) and how far from the bell they run: {string.Join("; ", parts)}");
        }

        // ---- R4: from every spot of the hall, the walk to the nearest shadow inside the warning ------------------

        private static void Shade(ChoirValidation v, OpenMapField fromEntry)
        {
            OpenMap map = v.Map;
            BellHall hall = v.Hall;
            OpenMapNav nav = map.Nav;
            // The nearest strip node's and the nearest shelter node's walk from every node: OpenMapNav's field from each such
            // node, the least of them.
            var toShade = new int[map.NodeCount];
            var toShelter = new int[map.NodeCount];
            for (int i = 0; i < toShade.Length; i++)
                toShade[i] = toShelter[i] = OpenMapField.Unreached;
            var field = new OpenMapField(map.NodeCount);
            for (int node = 0; node < map.NodeCount; node++)
            {
                if (!map.Clear(node) || fromEntry[node] == OpenMapField.Unreached)
                    continue;
                float x = map.NodeX(node), y = map.NodeY(node);
                bool inside = hall.Contains(x, y);
                bool shade = inside && hall.Shadow(x, y) >= 0;
                if (!shade && inside)
                    continue;
                nav.Build(field, node);
                for (int n = 0; n < field.NodeCount; n++)
                {
                    int cost = field[n];
                    if (cost < toShelter[n])
                        toShelter[n] = cost;
                    if (shade && cost < toShade[n])
                        toShade[n] = cost;
                }
            }

            float entry = float.PositiveInfinity;
            for (int k = 0; k < hall.PillarCount; k++)
                entry = Math.Min(entry, v.StripNear[k]);
            v.StripEntry = entry;
            v.WarningReach = v.Levers.WarningSeconds * HeroPace;
            v.FrontReach = FrontReach(v.Levers, entry);
            v.ToShade = new float[map.Columns * map.Rows];
            v.ToShelter = new float[map.Columns * map.Rows];
            const float corner = .70710678f;
            for (int cell = 0; cell < v.ToShade.Length; cell++)
            {
                v.ToShade[cell] = v.ToShelter[cell] = float.NaN;
                int column = cell % map.Columns, row = cell / map.Columns;
                float x = map.CentreX(column), y = map.CentreY(row);
                if (!OpenMap.IsWalkable(map.Cell(column, row)) || !hall.Contains(x, y))
                    continue;
                // Its clear corners: a walker stands in the cell only within 0.4 of one.
                int shade = OpenMapField.Unreached, shelter = OpenMapField.Unreached;
                bool stands = false;
                for (int q = 0; q < 4; q++)
                {
                    int node = (row + (q >> 1)) * map.NodeColumns + column + (q & 1);
                    if (!map.Clear(node))
                        continue;
                    stands = true;
                    shade = Math.Min(shade, toShade[node]);
                    shelter = Math.Min(shelter, toShelter[node]);
                }
                if (!stands)
                    continue;
                v.HallCells++;
                bool shaded = hall.Shadow(x, y) >= 0;
                float s = shaded ? 0f : shade == OpenMapField.Unreached ? float.PositiveInfinity : corner + shade / (float)OpenMapField.Unit;
                float h = shaded ? 0f : shelter == OpenMapField.Unreached ? float.PositiveInfinity : corner + shelter / (float)OpenMapField.Unit;
                v.ToShade[cell] = s;
                v.ToShelter[cell] = h;
                v.WorstToShade = Math.Max(v.WorstToShade, s);
                v.WorstToShelter = Math.Max(v.WorstToShelter, h);
                if (s > v.WarningReach)
                    v.PastWarning.Add(cell);
                if (s > v.FrontReach)
                    v.PastFront.Add(cell);
                if (h > v.WarningReach)
                    v.ShelterPastWarning.Add(cell);
                if (h > v.FrontReach)
                    v.ShelterPastFront.Add(cell);
            }
            Add(v, "R4", "every hall spot's walk to its nearest shadow within the warning at the hero's pace", v.PastWarning.Count == 0,
                $"{v.HallCells} hall cells; to the nearest strip: worst {F(v.WorstToShade)}, {v.PastWarning.Count} past the warning's {F(v.WarningReach)} ({F(v.Levers.WarningSeconds)} s x {F(HeroPace)}), {v.PastFront.Count} past the race with the front's {F(v.FrontReach)} (({F(v.Levers.WarningSeconds)} + {F(entry)} / {F(v.Levers.WaveSpeed)}) s x {F(HeroPace)}, {F(entry)} the strips' nearest node); to any shelter (a strip, or out of the hall by a chapel's door, the gate's alcove or the entry): worst {F(v.WorstToShelter)}, {v.ShelterPastWarning.Count} past {F(v.WarningReach)}, {v.ShelterPastFront.Count} past {F(v.FrontReach)}");
        }

        private static float Distance(float ax, float ay, float bx, float by) =>
            (float)Math.Sqrt((ax - bx) * (double)(ax - bx) + (ay - by) * (double)(ay - by));

        // ---- docs/71 N1: Choirmaster Nine's rows ------------------------------------------------------------------

        // R4-breath and R4-hush (docs/71 2.6): in his fight only a pillar's shadow shelters (the chapels, the alcove and the
        // passage are struck), so each hall cell's race is to the nearest strip alone - R4's walk to the shade against the
        // breath and the front's run to the strips' nearest node (FrontReach) - at his phase-one breath (BreathSeconds) and
        // his phase-two breath (BreathSecondsPhaseTwo); and in phase two with each pillar hushed in turn, the race to the
        // nearest strip of another pillar: the cells with no other shadow in the race, by pillar. R4-breath passes with no
        // cell past the phase-one race; R4-hush with at most HushCellsMost past the phase-two race for every pillar (above
        // it, docs/71's fallback is the 2.5 s breath in phase two).
        public const int HushCellsMost = 20;

        public static NineValidation ValidateNine(BellLevers levers = null, ChoirmasterLevers nine = null) =>
            ValidateHush(levers, nine, false);

        // docs/72's Husher: R4-hush read at the floor's own swing (BellRule.WarningSeconds in his phase-two breath's place) with
        // the floor's other shelters too - out of the hall by a chapel's door, the gate's alcove or the entry.
        public static NineValidation ValidateHusher(BellLevers levers = null) =>
            ValidateHush(levers, new ChoirmasterLevers { BreathSecondsPhaseTwo = (levers ?? new BellLevers()).WarningSeconds }, true);

        private static NineValidation ValidateHush(BellLevers levers, ChoirmasterLevers nine, bool outside)
        {
            levers = levers ?? new BellLevers();
            levers.Check();
            nine = nine ?? new ChoirmasterLevers();
            nine.Check();
            ChoirValidation c = Validate(levers);
            OpenMap map = c.Map;
            BellHall hall = c.Hall;
            int pillars = hall.PillarCount;
            int entry = map.SiteIndex(OpenMapSiteKind.Entry, 1);
            OpenMapField fromEntry = map.Nav.SiteField(entry);
            // Each pillar's strip's walk from every node: OpenMapNav's field from each of its nodes (R4's), the least.
            // With outside, one more place to walk to past the pillars': out of the hall.
            int places = outside ? pillars + 1 : pillars;
            var toStrip = new int[places][];
            for (int k = 0; k < places; k++)
            {
                toStrip[k] = new int[map.NodeCount];
                for (int i = 0; i < map.NodeCount; i++)
                    toStrip[k][i] = OpenMapField.Unreached;
            }
            var field = new OpenMapField(map.NodeCount);
            for (int node = 0; node < map.NodeCount; node++)
            {
                if (!map.Clear(node) || fromEntry[node] == OpenMapField.Unreached)
                    continue;
                float x = map.NodeX(node), y = map.NodeY(node);
                int k = hall.Contains(x, y) ? hall.Shadow(x, y) : outside ? pillars : -1;
                if (k < 0)
                    continue;
                map.Nav.Build(field, node);
                for (int n = 0; n < field.NodeCount; n++)
                    if (field[n] < toStrip[k][n])
                        toStrip[k][n] = field[n];
            }
            var v = new NineValidation
            {
                Hall = c, Breath = nine.BreathSeconds, BreathTwo = nine.BreathSecondsPhaseTwo,
                BreathReach = FrontReach(WithWarning(levers, nine.BreathSeconds), c.StripEntry),
                BreathTwoReach = FrontReach(WithWarning(levers, nine.BreathSecondsPhaseTwo), c.StripEntry),
                HushPast = new int[pillars], HushPastAtBreath = new int[pillars], HushWorst = new float[pillars]
            };
            const float corner = .70710678f;
            for (int cell = 0; cell < map.Columns * map.Rows; cell++)
            {
                int column = cell % map.Columns, row = cell / map.Columns;
                float x = map.CentreX(column), y = map.CentreY(row);
                if (!OpenMap.IsWalkable(map.Cell(column, row)) || !hall.Contains(x, y))
                    continue;
                // The cell's least walk to each strip by its clear corners (R4's way).
                var best = new int[places];
                for (int k = 0; k < places; k++)
                    best[k] = OpenMapField.Unreached;
                bool stands = false;
                for (int q = 0; q < 4; q++)
                {
                    int node = (row + (q >> 1)) * map.NodeColumns + column + (q & 1);
                    if (!map.Clear(node))
                        continue;
                    stands = true;
                    for (int k = 0; k < places; k++)
                        best[k] = Math.Min(best[k], toStrip[k][node]);
                }
                if (!stands)
                    continue;
                v.HallCells++;
                int shadow = hall.Shadow(x, y);
                float any = Walk(best, -1, shadow, corner);
                if (any > v.BreathReach)
                    v.BreathPast.Add(cell);
                if (any > v.BreathTwoReach)
                    v.BreathTwoPast.Add(cell);
                for (int k = 0; k < pillars; k++)
                {
                    float other = Walk(best, k, shadow, corner);
                    v.HushWorst[k] = Math.Max(v.HushWorst[k], other);
                    if (other > v.BreathTwoReach)
                        v.HushPast[k]++;
                    if (other > v.BreathReach)
                        v.HushPastAtBreath[k]++;
                }
            }
            int most = 0;
            for (int k = 0; k < pillars; k++)
                most = Math.Max(most, v.HushPast[k]);
            var parts = new List<string>();
            for (int k = 0; k < pillars; k++)
                parts.Add($"P{k + 1} {v.HushPast[k]} ({v.HushPastAtBreath[k]}; worst {F(v.HushWorst[k])})");
            v.Rules.Add(new OpenMapRuleResult
            {
                Id = "R4-breath", Rule = "every hall spot's race to a pillar's shadow (no other shelter) within his breath",
                Passed = v.BreathPast.Count == 0,
                Detail = $"{v.HallCells} hall cells; past the race at the {F(v.Breath)} s breath ({F(v.BreathReach)} units): {v.BreathPast.Count}; at the {F(v.BreathTwo)} s phase-two breath ({F(v.BreathTwoReach)}): {v.BreathTwoPast.Count}"
            });
            v.Rules.Add(new OpenMapRuleResult
            {
                Id = "R4-hush", Rule = $"with each pillar hushed, the hall spots with no other shadow in the phase-two race (at most {HushCellsMost})",
                Passed = most <= HushCellsMost,
                Detail = $"cells past the {F(v.BreathTwo)} s race ({F(v.BreathTwoReach)} units) by the pillar hushed (in brackets past the {F(v.Breath)} s race; the worst walk): {string.Join("; ", parts)}"
            });
            return v;
        }

        // A hall cell's walk to the nearest strip but skip's (0 in a shadow other than skip's): its corner and the field.
        private static float Walk(int[] best, int skip, int shadow, float corner)
        {
            if (shadow >= 0 && shadow != skip)
                return 0f;
            int least = OpenMapField.Unreached;
            for (int k = 0; k < best.Length; k++)
                if (k != skip)
                    least = Math.Min(least, best[k]);
            return least == OpenMapField.Unreached ? float.PositiveInfinity : corner + least / (float)OpenMapField.Unit;
        }

        private static BellLevers WithWarning(BellLevers levers, float warning)
        {
            BellLevers copy = levers.Copy();
            copy.WarningSeconds = warning;
            return copy;
        }
    }

    // docs/71 N1's validation of the Choir for Choirmaster Nine's fight (ChoirOfGearsValidator.ValidateNine): R4-breath and
    // R4-hush, the cells past each race (cell index row * Columns + column).
    public sealed class NineValidation
    {
        public ChoirValidation Hall;
        public readonly List<OpenMapRuleResult> Rules = new List<OpenMapRuleResult>();
        public float Breath;
        public float BreathTwo;
        public float BreathReach;
        public float BreathTwoReach;
        public int HallCells;
        public readonly List<int> BreathPast = new List<int>();
        public readonly List<int> BreathTwoPast = new List<int>();
        // With pillar k hushed: the cells past the phase-two race, past the phase-one race, and the worst walk.
        public int[] HushPast;
        public int[] HushPastAtBreath;
        public float[] HushWorst;

        public OpenMapRuleResult this[string id] => Rules.Find(r => r.Id == id);

        public string Report()
        {
            var text = new StringBuilder();
            text.Append("| Rule | ").Append(ChoirOfGearsLayout.Name).Append(" | Reading |\n|---|---|---|\n");
            foreach (OpenMapRuleResult rule in Rules)
                text.Append("| ").Append(rule.Id).Append(' ').Append(rule.Rule).Append(" | ")
                    .Append(rule.Passed ? "pass" : "**FAIL**").Append(" | ").Append(rule.Detail).Append(" |\n");
            return text.ToString();
        }
    }
}
