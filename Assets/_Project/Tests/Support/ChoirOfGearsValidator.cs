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
    // counts, every cell on foot from the entry (no cell enclosed), the chapels, the Forge, the gate and the entry reached,
    // a safe strip behind every pillar, and each hall spot's walk to its nearest shadow against the bell's warning at the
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
            int entries = map.SiteCount(OpenMapSiteKind.Entry), gates = map.SiteCount(OpenMapSiteKind.Stair);
            int halls = map.SiteCount(OpenMapSiteKind.HallWave), altars = map.SiteCount(OpenMapSiteKind.Anvil);
            int mouths = map.SiteCount(OpenMapSiteKind.Mouth), landmarks = map.SiteCount(OpenMapSiteKind.Landmark);
            bool numbered = true;
            for (int k = 1; k <= 4; k++)
                numbered &= map.SiteIndex(OpenMapSiteKind.HallWave, k) >= 0;
            for (int k = 1; k <= 8; k++)
                numbered &= map.SiteIndex(OpenMapSiteKind.Mouth, k) >= 0;
            numbered &= map.SiteIndex(OpenMapSiteKind.Anvil, 1) >= 0 && map.SiteIndex(OpenMapSiteKind.Anvil, 2) >= 0;
            bool passed = entries == 1 && gates == 1 && halls == 4 && altars == 2 && mouths == 8 && landmarks == 2 && numbered &&
                          map.Sites.Count == 18 && v.Hall.PillarCount == 8;
            Add(v, "C", "the markers", passed,
                $"E {entries}, S (the gate) {gates}, W (the chapels) {halls}, A (the altars) {altars}, H (the openings) {mouths}, landmarks {landmarks} (T the bell's dais, B the Forge's furnace); pillars {v.Hall.PillarCount}");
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
                else if (site.Kind == OpenMapSiteKind.HallWave || site.Kind == OpenMapSiteKind.Stair)
                    walks.Add(Label(site) + " " + F(cost / (float)OpenMapField.Unit));
            }
            ChoirOfGearsLayout.ForgeStand(map, out float fx, out float fy);
            sites++;
            int forge = map.Contains(fx, fy, OpenMap.SpawnMargin) ? fromEntry[map.EntryNode(fx, fy)] : OpenMapField.Unreached;
            if (forge == OpenMapField.Unreached)
                missed.Add("the Forge");
            else
                walks.Add("Forge " + F(forge / (float)OpenMapField.Unit));
            Add(v, "R2", "the chapels, the Forge, the gate and the entry on foot from E", missed.Count == 0,
                $"{sites - missed.Count} of {sites} sites (E, S, W1-W4, A1-A2, H1-H8, the Forge's stand); walks from E: {string.Join(", ", walks)}" +
                (missed.Count > 0 ? "; missed " + string.Join(", ", missed) : ""));
        }

        private static string Label(OpenMapSite site)
        {
            switch (site.Kind)
            {
                case OpenMapSiteKind.Entry: return "E";
                case OpenMapSiteKind.Stair: return "S";
                case OpenMapSiteKind.HallWave: return "W" + site.Ordinal;
                case OpenMapSiteKind.Anvil: return "A" + site.Ordinal;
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
    }
}
