using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Cryptforge.Art;
using Cryptforge.Combat;

namespace Cryptforge.Tests
{
    // The shortest walk a square walker of a margin takes between two floor points on an open map, by straight lines
    // between the convex corners of the ground it cannot enter (each cell it may not touch, grown by the margin): the
    // owner's own measure ("birbirini gören köşeler ve hedefler arasında Öklid uzunluğuyla en kısa yol"; the walkable cells
    // shrunk 0.25 from their edge). Exact for a map whose only walls are cells, which V4's "no bare ledge" proves; a
    // validator's tool, not the game's (the game walks the fields of OpenMapNav).
    public sealed class OpenMapWalk
    {
        // Corner points sit this far past the grown corner, clear of the last bit of a float.
        private const float Relief = 1e-3f;
        private readonly OpenMap _map;
        private readonly float _margin;
        private readonly List<float> _x = new List<float>();
        private readonly List<float> _y = new List<float>();
        private readonly List<int>[] _edges;
        private readonly List<float>[] _lengths;

        public OpenMapWalk(OpenMap map, float margin)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _margin = margin;
            for (int j = 0; j <= map.Rows; j++)
                for (int i = 0; i <= map.Columns; i++)
                {
                    // The four cells round the corner: south-west, south-east, north-west, north-east.
                    int blocked = 0, which = -1;
                    for (int q = 0; q < 4; q++)
                    {
                        int c = i - 1 + (q & 1), r = j - 1 + (q >> 1);
                        if (!OpenMap.IsWalkable(map.Cell(c, r)))
                        {
                            blocked++;
                            which = q;
                        }
                    }
                    if (blocked != 1)
                        continue;
                    // Away from the one blocked cell, diagonally, by the margin.
                    float sx = (which & 1) == 1 ? -1f : 1f, sy = (which >> 1) == 1 ? -1f : 1f;
                    float x = i + map.OriginX + sx * (margin + Relief), y = j + map.OriginY + sy * (margin + Relief);
                    if (!map.Contains(x, y, margin))
                        continue;
                    _x.Add(x);
                    _y.Add(y);
                }
            int n = _x.Count;
            _edges = new List<int>[n];
            _lengths = new List<float>[n];
            for (int a = 0; a < n; a++)
            {
                _edges[a] = new List<int>();
                _lengths[a] = new List<float>();
            }
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++)
                    if (map.Segment(_x[a], _y[a], _x[b], _y[b], margin))
                    {
                        float length = Length(_x[a] - _x[b], _y[a] - _y[b]);
                        _edges[a].Add(b);
                        _lengths[a].Add(length);
                        _edges[b].Add(a);
                        _lengths[b].Add(length);
                    }
        }

        public int Corners => _x.Count;

        // The walk's length, infinity when none exists; its corners into polyline (x, y pairs, both ends included).
        public float Length(float fromX, float fromY, float toX, float toY, List<float> polyline = null)
        {
            if (!_map.Contains(fromX, fromY, _margin) || !_map.Contains(toX, toY, _margin))
                return float.PositiveInfinity;
            if (_map.Segment(fromX, fromY, toX, toY, _margin))
            {
                polyline?.AddRange(new[] { fromX, fromY, toX, toY });
                return Length(toX - fromX, toY - fromY);
            }
            int n = _x.Count;
            var distance = new float[n];
            var previous = new int[n];
            var done = new bool[n];
            for (int a = 0; a < n; a++)
            {
                distance[a] = _map.Segment(fromX, fromY, _x[a], _y[a], _margin) ? Length(_x[a] - fromX, _y[a] - fromY) : float.PositiveInfinity;
                previous[a] = -1;
            }
            float best = float.PositiveInfinity;
            int last = -1;
            for (;;)
            {
                int a = -1;
                for (int k = 0; k < n; k++)
                    if (!done[k] && distance[k] < float.PositiveInfinity && (a < 0 || distance[k] < distance[a]))
                        a = k;
                if (a < 0 || distance[a] >= best)
                    break;
                done[a] = true;
                if (_map.Segment(_x[a], _y[a], toX, toY, _margin))
                {
                    float through = distance[a] + Length(toX - _x[a], toY - _y[a]);
                    if (through < best)
                    {
                        best = through;
                        last = a;
                    }
                }
                for (int e = 0; e < _edges[a].Count; e++)
                {
                    int b = _edges[a][e];
                    float reach = distance[a] + _lengths[a][e];
                    if (reach < distance[b])
                    {
                        distance[b] = reach;
                        previous[b] = a;
                    }
                }
            }
            if (polyline != null && last >= 0)
            {
                var corners = new List<int>();
                for (int a = last; a >= 0; a = previous[a])
                    corners.Add(a);
                polyline.Add(fromX);
                polyline.Add(fromY);
                for (int k = corners.Count - 1; k >= 0; k--)
                {
                    polyline.Add(_x[corners[k]]);
                    polyline.Add(_y[corners[k]]);
                }
                polyline.Add(toX);
                polyline.Add(toY);
            }
            return best;
        }

        private static float Length(float dx, float dy) => (float)Math.Sqrt(dx * dx + dy * dy);
    }

    // One rule's reading on one layout.
    public sealed class OpenMapRuleResult
    {
        public string Id;
        public string Rule;
        public bool Passed;
        public string Detail;

        public override string ToString() => Id + " " + (Passed ? "pass" : "FAIL") + ": " + Detail;
    }

    // A layout's validation: the rules' readings and the numbers they read, for the tests, the report and the drawing.
    public sealed class OpenMapValidation
    {
        public OpenMapLayout Layout;
        public OpenMap Map;
        public OpenMapNav Nav;
        public readonly List<OpenMapRuleResult> Rules = new List<OpenMapRuleResult>();
        // The walks, floor units: E to S, the chest's (take-off to landing) and the Keeper's loop, at the walkers' margin
        // (the game's) and at the owner's measure's, and E to S down the field (the lattice's octile walk).
        public float EntryToStair;
        public float EntryToStairOwner;
        public float EntryToStairField;
        public float ChestWalk;
        public float ChestWalkOwner;
        public float KeeperLoop;
        public float KeeperLoopOwner;
        // The chest's jump: the shortest landing within the range from the lip with the hero's margin, the take-off window
        // (the depth of lip a straight jump within the range lands from), and with the assist.
        public float ShortestJump;
        public float TakeOffWindow;
        public float AssistedWindow;
        public uint CellChecksum;
        public uint EntryFieldChecksum;
        public uint StairFieldChecksum;
        // The polylines the drawing shows (x, y pairs): E to S and the followers' walk to the chest at the walkers' margin,
        // the Keeper's loop.
        public readonly List<float> EntryToStairPath = new List<float>();
        public readonly List<float> ChestWalkPath = new List<float>();
        public readonly List<float> KeeperPath = new List<float>();
        public float TakeOffX, TakeOffY, LandX, LandY;

        public bool Passed => Rules.TrueForAll(r => r.Passed);

        public OpenMapRuleResult this[string id] => Rules.Find(r => r.Id == id);

        public string Report()
        {
            var text = new StringBuilder();
            text.Append("| Rule | ").Append(Layout.Key).Append(" ").Append(Layout.Name).Append(" | Reading |\n|---|---|---|\n");
            foreach (OpenMapRuleResult rule in Rules)
                text.Append("| ").Append(rule.Id).Append(" ").Append(rule.Rule).Append(" | ")
                    .Append(rule.Passed ? "pass" : "**FAIL**").Append(" | ").Append(rule.Detail).Append(" |\n");
            return text.ToString();
        }
    }

    // docs/65 section 4.3's validation, V1-V11, adapted to the owner's whole authored layouts (step B2) and run on the pure
    // map in CombatChecks and EditMode (OpenMapLayoutTests). Each rule reads the map as the game will walk it: the walkers'
    // margin of 0.6 (HeroMotion.EdgeMargin), jumps, drops and pads off unless the rule is the jump's. The owner's measures
    // are read again at their own margin of 0.25 as a parity check of the import (rule P).
    public static class OpenMapValidator
    {
        // The owner's measure shrinks the walkable cells by this (the level design's "Ölçüm").
        public const float OwnerMargin = .25f;
        // docs/65 V5, V9, V10.
        public const float AnvilSpacing = 12f;
        public const float RingShare = .7f;
        public const float StraightStartToStair = 60f;
        public const float FollowerWalkLow = 9f;
        public const float FollowerWalkHigh = 16f;
        public const float WidestJumpGap = 1.2f;
        // The double-tap jump's range and docs/65 row 4's assist past it (the range is the jump's own, not the map's: the
        // seam's CanLand answers the landing alone).
        public const float JumpRange = 2.4f;
        public const float JumpAssist = .4f;
        public const float LandingPocketLow = 1.6f;
        // The parity tolerance against the owner's measures: their numbers carry two decimals.
        public const float ParityTolerance = .05f;
        // V3's shells: the stair's approaches part within 8 units of its walk (round the solid block below it), an anvil's
        // exits at the owner's 4.00 (the first full road section past its 7 x 7 square).
        public const float StairShell = 8f;
        public const float AnvilShell = 4f;
        public const float ChestShell = 3f;
        // An escape leads on this far past its shell without coming back nearer the site: out of the site's local ground
        // to the loops.
        public const float EscapeReach = 8f;
        // docs/65 V8: a level's lift doubled on the floor (the floor is drawn at half height) and half a unit of slack.
        public const float HiddenSlack = .5f;

        public static OpenMapValidation Validate(OpenMapLayout layout)
        {
            if (layout.Measures == null)
                throw new InvalidOperationException(layout.Key + ": the validator reads the chest jump's ends from the layout's measures.");
            OpenMap map = layout.Build();
            OpenMapNav nav = map.Nav;
            var v = new OpenMapValidation { Layout = layout, Map = map, Nav = nav };
            var walk = new OpenMapWalk(map, HeroMotion.EdgeMargin);
            var owner = new OpenMapWalk(map, OwnerMargin);
            int entry = map.SiteIndex(OpenMapSiteKind.Entry, 1), stair = map.SiteIndex(OpenMapSiteKind.Stair, 1);
            if (entry < 0 || stair < 0)
                throw new InvalidOperationException(layout.Key + ": a layout has an entry and a stair.");
            OpenMapField fromEntry = nav.SiteField(entry);

            Counts(v);
            V1(v, fromEntry, entry);
            V2(v, fromEntry);
            V3(v, fromEntry, stair);
            V4(v);
            V5(v);
            V6(v, entry);
            V7(v);
            V8(v);
            V9(v, walk, owner, entry, stair);
            V10(v, walk, owner);
            V11(v, entry, stair);
            Parity(v, walk, owner);
            v.Rules.Sort((a, b) => Order(a.Id).CompareTo(Order(b.Id)));
            return v;
        }

        private static int Order(string id) => id == "C" ? 0 : id == "P" ? 100 : int.Parse(id.Substring(1), CultureInfo.InvariantCulture);

        private static void Add(OpenMapValidation v, string id, string rule, bool passed, string detail) =>
            v.Rules.Add(new OpenMapRuleResult { Id = id, Rule = rule, Passed = passed, Detail = detail });

        private static string F(float value) => float.IsInfinity(value) ? "none" : value.ToString("0.00", CultureInfo.InvariantCulture);
        private static float Distance(float ax, float ay, float bx, float by) => (float)Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
        private static string P(float share) => (share * 100f).ToString("0", CultureInfo.InvariantCulture) + " %";

        private static string Owner(OpenMapLayout layout, OpenMap map, int column, int row) =>
            "(" + (column + 1) + "; " + (layout.Rows.Length - row) + ")";

        // ---- The counts (the owner's checklist: 4 anvils, 3 chests, 8 crates, 1 hall, 1 secret, 1 pad, 6 mouths, one Keeper)

        private static void Counts(OpenMapValidation v)
        {
            OpenMap map = v.Map;
            int anvils = map.SiteCount(OpenMapSiteKind.Anvil), chests = map.SiteCount(OpenMapSiteKind.Chest);
            int crates = map.SiteCount(OpenMapSiteKind.Crate), halls = map.SiteCount(OpenMapSiteKind.HallWave);
            int secrets = map.SiteCount(OpenMapSiteKind.Secret), pads = map.SiteCount(OpenMapSiteKind.Pad);
            int mouths = map.SiteCount(OpenMapSiteKind.Mouth), stops = map.SiteCount(OpenMapSiteKind.KeeperStop);
            int entries = map.SiteCount(OpenMapSiteKind.Entry), stairs = map.SiteCount(OpenMapSiteKind.Stair);
            bool order = true;
            for (int k = 1; k <= stops; k++)
                order &= map.SiteIndex(OpenMapSiteKind.KeeperStop, k) >= 0;
            bool passed = entries == 1 && stairs == 1 && anvils == 4 && chests == 3 && crates == 8 && halls == 1 && secrets == 1 &&
                          pads == 1 && map.Pads.Count == 1 && mouths == 6 && stops >= 2 && order;
            Add(v, "C", "the counts", passed,
                $"E {entries}, S {stairs}, anvils {anvils}, chests {chests}, crates {crates}, hall wave {halls}, secret {secrets}, pad {pads}, mouths {mouths}, one Keeper of {stops} stops K1-K{stops}");
        }

        // ---- V1: every walkable cell on foot from E; no pocket only a jump or a pad enters --------------------------

        private static void V1(OpenMapValidation v, OpenMapField fromEntry, int entry)
        {
            OpenMap map = v.Map;
            OpenMapSite e = map.Sites[entry];
            bool[] reached = Reach(map, e.Column, e.Row);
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
                    first = first ?? Owner(v.Layout, map, column, row);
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
            Add(v, "V1", "every walkable cell on foot from E", missed == 0 && cut == 0,
                $"{walkable - missed} of {walkable} cells by linked neighbours; {clear - cut} of {clear} walker nodes (margin 0.6)" +
                (first != null ? "; first missed " + first : ""));
        }

        // The cells reached from a cell by linked neighbours: the owner's check ("komşu zeminle erişim").
        public static bool[] Reach(OpenMap map, int column, int row)
        {
            var reached = new bool[map.Columns * map.Rows];
            var stack = new Stack<int>();
            reached[row * map.Columns + column] = true;
            stack.Push(row * map.Columns + column);
            while (stack.Count > 0)
            {
                int i = stack.Pop();
                int c = i % map.Columns, r = i / map.Columns;
                for (int d = 0; d < 4; d++)
                {
                    int nc = c + OpenMap.DirectionX[d], nr = r + OpenMap.DirectionY[d];
                    if (nc < 0 || nr < 0 || nc >= map.Columns || nr >= map.Rows || reached[nr * map.Columns + nc])
                        continue;
                    if (!map.Linked(c, r, nc, nr))
                        continue;
                    reached[nr * map.Columns + nc] = true;
                    stack.Push(nr * map.Columns + nc);
                }
            }
            return reached;
        }

        // ---- V2: every objective on foot, no jump, no pad ---------------------------------------------------------

        private static void V2(OpenMapValidation v, OpenMapField fromEntry)
        {
            OpenMap map = v.Map;
            int sites = 0;
            var missed = new List<string>();
            foreach (OpenMapSite site in map.Sites)
            {
                if (site.Kind == OpenMapSiteKind.Landmark)
                    continue;
                sites++;
                if (float.IsNaN(site.X) || fromEntry[map.EntryNode(site.X, site.Y)] == OpenMapField.Unreached)
                    missed.Add(site.Kind + " " + site.Ordinal);
            }
            Add(v, "V2", "every objective on foot from E", missed.Count == 0,
                $"{sites - missed.Count} of {sites} sites (S, anvils, chests, crates, W, ?, the pad and its landing, mouths, Keeper stops)" +
                (missed.Count > 0 ? "; missed " + string.Join(", ", missed) : ""));
        }

        // ---- V3: two independent approaches to S, two escapes from each anvil ------------------------------------

        private static void V3(OpenMapValidation v, OpenMapField fromEntry, int stair)
        {
            OpenMap map = v.Map;
            int stairWays = Approaches(v.Nav, v.Nav.SiteField(stair), StairShell, StairShell + EscapeReach);
            var anvils = new List<string>();
            bool passed = stairWays >= 2;
            for (int k = 1; k <= map.SiteCount(OpenMapSiteKind.Anvil); k++)
            {
                int ways = Approaches(v.Nav, v.Nav.SiteField(map.SiteIndex(OpenMapSiteKind.Anvil, k)), AnvilShell, AnvilShell + EscapeReach);
                passed &= ways >= 2;
                anvils.Add("A" + k + " " + ways);
            }
            var chests = new List<string>();
            for (int k = 1; k <= map.SiteCount(OpenMapSiteKind.Chest); k++)
                chests.Add("C" + k + " " + Approaches(v.Nav, v.Nav.SiteField(map.SiteIndex(OpenMapSiteKind.Chest, k)), ChestShell, ChestShell + EscapeReach));
            Add(v, "V3", "two independent final approaches to S; two escapes from each anvil", passed,
                $"S {stairWays} approaches at {F(StairShell)} units of walk; anvil exits at {F(AnvilShell)}: {string.Join(", ", anvils)}; chests (reported) at {F(ChestShell)}: {string.Join(", ", chests)} (each counted when it walks on {F(EscapeReach)} more without coming back)");
        }

        // How many separate mouths the walk leaves a site by at a given distance that each lead on to the loops: the shell
        // of walker nodes shell..shell+1 units of walk from the site, split into its connected parts, each part counted
        // when a node far units from the site is reached from it over nodes no nearer the site than the shell - so a dead
        // end (E's own corridor beside A's first anvil) is no escape.
        public static int Approaches(OpenMapNav nav, OpenMapField site, float shell, float far)
        {
            OpenMap map = nav.Map;
            int low = (int)Math.Round(shell * OpenMapField.Unit), high = low + OpenMapField.Unit;
            var part = new int[map.NodeCount];
            for (int i = 0; i < part.Length; i++)
                part[i] = -1;
            int parts = 0, counted = 0;
            var stack = new Stack<int>();
            for (int node = 0; node < map.NodeCount; node++)
            {
                int cost = site[node];
                if (cost < low || cost >= high || part[node] >= 0)
                    continue;
                part[node] = parts;
                stack.Push(node);
                while (stack.Count > 0)
                {
                    int at = stack.Pop();
                    int moves = map.Moves(at);
                    for (int d = 0; d < OpenMap.Directions; d++)
                    {
                        if ((moves & (1 << d)) == 0)
                            continue;
                        int next = map.Step(at, d);
                        int c = site[next];
                        if (c >= low && c < high && part[next] < 0)
                        {
                            part[next] = parts;
                            stack.Push(next);
                        }
                    }
                }
                if (ReachesBeyond(map, site, part, parts, low, (int)Math.Round(far * OpenMapField.Unit)))
                    counted++;
                parts++;
            }
            return counted;
        }

        private static bool ReachesBeyond(OpenMap map, OpenMapField site, int[] part, int which, int low, int far)
        {
            var seen = new bool[map.NodeCount];
            var stack = new Stack<int>();
            for (int node = 0; node < map.NodeCount; node++)
                if (part[node] == which)
                {
                    seen[node] = true;
                    stack.Push(node);
                }
            while (stack.Count > 0)
            {
                int at = stack.Pop();
                if (site[at] >= far)
                    return true;
                int moves = map.Moves(at);
                for (int d = 0; d < OpenMap.Directions; d++)
                {
                    if ((moves & (1 << d)) == 0)
                        continue;
                    int next = map.Step(at, d);
                    if (seen[next] || site[next] < low || site[next] == OpenMapField.Unreached)
                        continue;
                    seen[next] = true;
                    stack.Push(next);
                }
            }
            return false;
        }

        // ---- V4: no safe balcony: levels meet only at ramps, every raised terrace has one ------------------------

        private static void V4(OpenMapValidation v)
        {
            OpenMap map = v.Map;
            int bare = 0, sideways = 0;
            string first = null;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (!OpenMap.IsWalkable(map.Cell(column, row)))
                        continue;
                    if (column + 1 < map.Columns && OpenMap.IsWalkable(map.Cell(column + 1, row)) && !map.Linked(column, row, column + 1, row))
                    {
                        bare++;
                        sideways++;
                        first = first ?? Owner(v.Layout, map, column, row) + "|" + Owner(v.Layout, map, column + 1, row);
                    }
                    if (row + 1 < map.Rows && OpenMap.IsWalkable(map.Cell(column, row + 1)) && !map.Linked(column, row, column, row + 1))
                    {
                        bare++;
                        first = first ?? Owner(v.Layout, map, column, row) + "|" + Owner(v.Layout, map, column, row + 1);
                    }
                }
            // Terraces: floors of one level joined by linked floor neighbours; a raised one must be linked to a ramp.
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
            Add(v, "V4", "no safe balcony: levels meet only at a ramp, every raised terrace has one", bare == 0 && cutOff == 0,
                $"{bare} bare ledges between walkable cells ({sideways} east-west); {terraces} terraces, {raised} raised, {cutOff} without a ramp" +
                (first != null ? "; first ledge " + first : ""));
        }

        // ---- V5: each anvil's 2.2 ring on walkable ground, anvils 12 apart ----------------------------------------

        private static void V5(OpenMapValidation v)
        {
            OpenMap map = v.Map;
            bool passed = true;
            var rings = new List<string>();
            var anvils = new List<OpenMapSite>();
            foreach (OpenMapSite site in map.Sites)
                if (site.Kind == OpenMapSiteKind.Anvil)
                    anvils.Add(site);
            foreach (OpenMapSite anvil in anvils)
            {
                float cx = map.CentreX(anvil.Column), cy = map.CentreY(anvil.Row);
                int samples = 0, ground = 0, stands = 0;
                const float step = .1f;
                int reach = (int)Math.Ceiling(OutworksRule.AnvilRadius / step);
                for (int ky = -reach; ky <= reach; ky++)
                    for (int kx = -reach; kx <= reach; kx++)
                    {
                        float dx = kx * step, dy = ky * step;
                        if (dx * dx + dy * dy > OutworksRule.AnvilRadius * OutworksRule.AnvilRadius)
                            continue;
                        samples++;
                        float x = cx + dx, y = cy + dy;
                        bool level = Math.Abs(map.Level(x, y) - anvil.Level) < .01f;
                        if (map.Contains(x, y, 0f) && level)
                            ground++;
                        if (map.Contains(x, y, HeroMotion.EdgeMargin) && level)
                            stands++;
                    }
                float share = stands / (float)samples;
                bool ok = ground == samples && share >= RingShare;
                passed &= ok;
                rings.Add($"A{anvil.Ordinal} ground {P(ground / (float)samples)}, the hero stands on {P(share)}");
            }
            float nearest = float.PositiveInfinity;
            for (int a = 0; a < anvils.Count; a++)
                for (int b = a + 1; b < anvils.Count; b++)
                {
                    float dx = anvils[a].X - anvils[b].X, dy = anvils[a].Y - anvils[b].Y;
                    nearest = Math.Min(nearest, (float)Math.Sqrt(dx * dx + dy * dy));
                }
            passed &= nearest >= AnvilSpacing;
            Add(v, "V5", "each anvil's 2.2 ring on walkable ground; anvils 12 apart", passed,
                string.Join("; ", rings) + $"; nearest two anvils {F(nearest)} apart");
        }

        // ---- V6: spawns: the mouths off the start's view; the ring from every hero node (measured) ----------------

        private static void V6(OpenMapValidation v, int entry)
        {
            OpenMap map = v.Map;
            OpenMapSite e = map.Sites[entry];
            int inView = 0, mouths = 0;
            foreach (OpenMapSite site in map.Sites)
            {
                if (site.Kind != OpenMapSiteKind.Mouth)
                    continue;
                mouths++;
                if (OpenMapNav.InView(e.X, e.Y, site.X, site.Y))
                    inView++;
            }
            // The ring read from every walker node as the hero's (docs/65 V6), on a nav of its own.
            var nav = new OpenMapNav(map);
            int heroNodes = 0, withMouth = 0, withNearMouth = 0, withSixFloor = 0, withAny = 0;
            for (int node = 0; node < map.NodeCount; node++)
            {
                if (!map.Clear(node) || v.Nav.SiteField(entry)[node] == OpenMapField.Unreached)
                    continue;
                heroNodes++;
                nav.TrackHero(map.NodeX(node), map.NodeY(node));
                int near = nav.RingCount(0), mid = nav.RingCount(1), floor = nav.RingCount(2) + nav.RingCount(3);
                if (near > 0)
                    withNearMouth++;
                if (near + mid > 0)
                    withMouth++;
                if (floor >= 6)
                    withSixFloor++;
                if (near + mid + floor > 0)
                    withAny++;
            }
            Add(v, "V6", "spawn mouths outside the 9 x 30 view (and its unit of slack) round the start", inView == 0 && mouths > 0,
                $"{mouths - inView} of {mouths} mouths out of view at E; from every hero node (measured, {heroNodes}): a mouth off-screen within 7-12 units of walk {P(withNearMouth / (float)heroNodes)}, within 7-16 {P(withMouth / (float)heroNodes)}; six off-screen floor spots within 7-16 (docs/65's V6) {P(withSixFloor / (float)heroNodes)}; any spot within 16 {P(withAny / (float)heroNodes)}");
        }

        // ---- V7: the chest's shortcut: the gap, the jump within the range with the margin, the pocket --------------

        private static void V7(OpenMapValidation v)
        {
            OpenMap map = v.Map;
            OpenMapLayout layout = v.Layout;
            bool passed = layout.Lips.Length > 0;
            var details = new List<string>();
            foreach (OpenMapLayoutLip lip in layout.Lips)
            {
                // The gap: lava rows south of the lip, column by column.
                int widest = 0, shallowest = int.MaxValue;
                for (int x = lip.X0; x <= lip.X1; x++)
                {
                    int column = x - 1, row = layout.RowOf(lip.Y) - 1, gap = 0;
                    while (row >= 0 && OpenMap.KindOf(map.Cell(column, row)) == OpenMapCell.Lava)
                    {
                        gap++;
                        row--;
                    }
                    int pocket = 0;
                    while (row >= 0 && OpenMap.IsWalkable(map.Cell(column, row)) && OpenMap.LevelOf(map.Cell(column, row)) == lip.To)
                    {
                        pocket++;
                        row--;
                    }
                    widest = Math.Max(widest, gap);
                    shallowest = Math.Min(shallowest, pocket);
                }
                // Straight jumps south from the lip's walkable band, the hero's margin at both ends, within the range: the
                // lip row's south edge is the drop's edge.
                float lipSouth = layout.RowOf(lip.Y) + map.OriginY;
                float shortest = float.PositiveInfinity, windowTop = float.NegativeInfinity, windowBottom = float.PositiveInfinity;
                float assistedTop = float.NegativeInfinity;
                float bestFromX = 0, bestFromY = 0, bestToX = 0, bestToY = 0;
                const float step = .01f;
                float x0 = map.CentreX(lip.X0 - 1) - .5f, x1 = map.CentreX(lip.X1 - 1) + .5f;
                for (float x = x0 + HeroMotion.EdgeMargin; x <= x1 - HeroMotion.EdgeMargin + 1e-4f; x += .1f)
                    for (float fy = lipSouth + HeroMotion.EdgeMargin; fy <= lipSouth + 2f; fy += step)
                    {
                        if (!map.Contains(x, fy, HeroMotion.EdgeMargin))
                            continue;
                        bool landed = false;
                        for (float d = .5f; d <= JumpRange + 1e-4f; d += step)
                        {
                            if (!map.CanLand(x, fy, x, fy - d) || map.Level(x, fy - d) >= map.Level(x, fy) - .01f)
                                continue;
                            landed = true;
                            if (d < shortest)
                            {
                                shortest = d;
                                bestFromX = x;
                                bestFromY = fy;
                                bestToX = x;
                                bestToY = fy - d;
                            }
                            break;
                        }
                        if (landed)
                        {
                            windowTop = Math.Max(windowTop, fy);
                            windowBottom = Math.Min(windowBottom, fy);
                        }
                        if (AssistedDrop(map, x, fy, out _))
                            assistedTop = Math.Max(assistedTop, fy);
                    }
                float window = windowTop >= windowBottom ? windowTop - windowBottom + step : 0f;
                float assisted = assistedTop >= windowBottom ? assistedTop - windowBottom + step : 0f;
                v.ShortestJump = shortest;
                v.TakeOffWindow = window;
                v.AssistedWindow = assisted;
                v.TakeOffX = bestFromX;
                v.TakeOffY = bestFromY;
                v.LandX = bestToX;
                v.LandY = bestToY;
                bool ok = widest * 1f <= WidestJumpGap && !float.IsInfinity(shortest) && shallowest >= LandingPocketLow;
                passed &= ok;
                // The owner's own take-off and landing: the landing lies 0.5 from the lava, inside the hero's margin.
                OpenMapLayout.ToFloor(map, layout.Measures.TakeOffX, layout.Measures.TakeOffY, out float ox, out float oy);
                OpenMapLayout.ToFloor(map, layout.Measures.LandingX, layout.Measures.LandingY, out float lx, out float ly);
                bool ownerLands = map.CanLand(ox, oy, lx, ly);
                bool ownerAssisted = AssistedDrop(map, ox, oy, out float jump);
                details.Add($"lip x={lip.X0}...{lip.X1}, y={lip.Y}: gap {widest} cell(s) (at most {F(WidestJumpGap)}), the pocket {shallowest} rows deep; " +
                            $"shortest jump with the 0.6 margin {F(shortest)} (range {F(JumpRange)}); a straight jump within the range lands from a {F(window)}-unit band of the lip, {F(assisted)} with docs/65 row 4's 0.4 of assist; " +
                            $"the owner's ({layout.Measures.TakeOffX.ToString("0.0", CultureInfo.InvariantCulture)}; {layout.Measures.TakeOffY.ToString("0.0", CultureInfo.InvariantCulture)}) to ({layout.Measures.LandingX.ToString("0", CultureInfo.InvariantCulture)}; {layout.Measures.LandingY.ToString("0", CultureInfo.InvariantCulture)}): " +
                            (ownerLands ? "lands" : "its landing is 0.5 from the lava, inside the 0.6 margin") + (ownerAssisted ? $", the assist lands it with a {F(jump)} jump" : ", the assist does not land it"));
            }
            Add(v, "V7", "the chest's jump within the 2.4 arc with the 0.6 margin (gap at most 1.2)", passed, string.Join("; ", details));
        }

        // The validator's reading of docs/65 row 4's assist for a jump straight south: the range's end, else the nearest
        // point up to the assist past it, landing lower (over the lip). The jump's own rule is the jump probe's; this only
        // measures how much take-off the assist would add.
        private static bool AssistedDrop(OpenMap map, float x, float y, out float jump)
        {
            float from = map.Level(x, y);
            for (float d = JumpRange; d <= JumpRange + JumpAssist + 1e-4f; d += .05f)
                if (map.CanLand(x, y, x, y - d) && map.Level(x, y - d) < from - .01f)
                {
                    jump = d;
                    return true;
                }
            jump = float.PositiveInfinity;
            return false;
        }

        // ---- V8: the height rule: no ground hidden behind a ledge facing up the screen; no east-west ledge --------

        private static void V8(OpenMapValidation v)
        {
            OpenMap map = v.Map;
            int hidden = 0;
            string first = null;
            var counted = new bool[map.Columns * map.Rows];
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (!OpenMap.IsWalkable(map.Cell(column, row)))
                        continue;
                    // The ground's height at this cell's north edge; walkable ground north of that edge and lower, within
                    // twice the lift of the drop and the slack, is drawn behind the face this cell's edge shows.
                    float top = map.Level(map.CentreX(column), row + 1 - .001f + map.OriginY);
                    for (int north = row + 1; north < map.Rows; north++)
                    {
                        float gap = north - (row + 1);
                        if (gap >= 2f * OpenMap.LevelLift * top + HiddenSlack)
                            break;
                        if (!OpenMap.IsWalkable(map.Cell(column, north)))
                            continue;
                        float level = map.Level(map.CentreX(column), north + .001f + map.OriginY);
                        if (level >= top - .01f)
                            break;
                        if (gap < 2f * OpenMap.LevelLift * (top - level) + HiddenSlack && !counted[north * map.Columns + column])
                        {
                            counted[north * map.Columns + column] = true;
                            hidden++;
                            first = first ?? Owner(v.Layout, map, column, north);
                        }
                    }
                }
            int sideways = 0;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column + 1 < map.Columns; column++)
                    if (OpenMap.IsWalkable(map.Cell(column, row)) && OpenMap.IsWalkable(map.Cell(column + 1, row)) &&
                        !map.Linked(column, row, column + 1, row))
                        sideways++;
            Add(v, "V8", "the height rule: no ground hidden behind a ledge whose high side is down the screen; no east-west ledge",
                hidden == 0 && sideways == 0,
                $"{hidden} walkable cells within 2 x {F(OpenMap.LevelLift)} x the drop + {F(HiddenSlack)} north of higher ground; {sideways} east-west ledges" +
                (first != null ? "; first hidden " + first : ""));
        }

        // ---- V9: the walk from E to S; nothing walkable too narrow to stand on ------------------------------------

        private static void V9(OpenMapValidation v, OpenMapWalk walk, OpenMapWalk owner, int entry, int stair)
        {
            OpenMap map = v.Map;
            OpenMapSite e = map.Sites[entry], s = map.Sites[stair];
            float straight = (float)Math.Sqrt((e.X - s.X) * (e.X - s.X) + (e.Y - s.Y) * (e.Y - s.Y));
            v.EntryToStair = walk.Length(e.X, e.Y, s.X, s.Y, v.EntryToStairPath);
            v.EntryToStairOwner = owner.Length(e.X, e.Y, s.X, s.Y);
            v.EntryToStairField = v.Nav.SiteField(stair).Units(map.EntryNode(e.X, e.Y));
            // Ground no walker stands on: walkable cells in no clear node's four.
            int dead = 0;
            string first = null;
            for (int row = 0; row < map.Rows; row++)
                for (int column = 0; column < map.Columns; column++)
                {
                    if (!OpenMap.IsWalkable(map.Cell(column, row)))
                        continue;
                    bool stood = false;
                    for (int q = 0; q < 4 && !stood; q++)
                    {
                        int node = (row + (q >> 1)) * map.NodeColumns + column + (q & 1);
                        stood = map.Clear(node);
                    }
                    if (stood)
                        continue;
                    dead++;
                    first = first ?? Owner(v.Layout, map, column, row);
                }
            bool passed = straight >= StraightStartToStair && dead == 0 && !float.IsInfinity(v.EntryToStair);
            Add(v, "V9", "E to S at least 60 by the line; nothing walkable too narrow to stand on", passed,
                $"E to S {F(straight)} by the line, walked {F(v.EntryToStair)} at the 0.6 margin ({F(v.EntryToStairOwner)} at the owner's 0.25, {F(v.EntryToStairField)} down the field's lattice); docs/65's 90-130 (reported) {(v.EntryToStair >= 90f && v.EntryToStair <= 130f ? "met" : "not met")}; {dead} walkable cells no walker stands on" +
                (first != null ? ", first " + first : ""));
        }

        // ---- V10: the chest scene: the followers' walk from the ledge's top to the pocket ------------------------

        private static void V10(OpenMapValidation v, OpenMapWalk walk, OpenMapWalk owner)
        {
            OpenMap map = v.Map;
            OpenMapLayoutMeasures m = v.Layout.Measures;
            OpenMapLayout.ToFloor(map, m.TakeOffX, m.TakeOffY, out float fx, out float fy);
            OpenMapLayout.ToFloor(map, m.LandingX, m.LandingY, out float lx, out float ly);
            v.ChestWalkOwner = owner.Length(fx, fy, lx, ly);
            // At the walkers' margin the owner's take-off and landing move to the nearest points a walker stands on.
            Nearest(map, fx, fy, HeroMotion.EdgeMargin, out float tx, out float ty);
            Nearest(map, lx, ly, HeroMotion.EdgeMargin, out float sx, out float sy);
            v.ChestWalk = walk.Length(tx, ty, sx, sy, v.ChestWalkPath);
            bool passed = v.ChestWalk >= FollowerWalkLow && v.ChestWalk <= FollowerWalkHigh;
            Add(v, "V10", "the chest scene: the followers walk 9-16 units from the ledge's top to the pocket", passed,
                $"{F(v.ChestWalk)} at the walkers' 0.6 margin (the take-off moved {F(Distance(fx, fy, tx, ty))} and the landing {F(Distance(lx, ly, sx, sy))} to where a walker stands); {F(v.ChestWalkOwner)} at the owner's 0.25" +
                (m.FromTheOwner ? $" (theirs {F(m.ChestWalk)})" : ""));
        }

        // The point nearest (x, y) on its level where a walker of the margin stands, on a hundredth-unit grid within a unit.
        public static void Nearest(OpenMap map, float x, float y, float margin, out float nx, out float ny)
        {
            nx = x;
            ny = y;
            if (map.Contains(x, y, margin))
                return;
            float level = map.Level(x, y), best = float.PositiveInfinity;
            for (int ky = -100; ky <= 100; ky++)
                for (int kx = -100; kx <= 100; kx++)
                {
                    float d = kx * kx + ky * ky;
                    if (d >= best)
                        continue;
                    float px = x + kx * .01f, py = y + ky * .01f;
                    if (!map.Contains(px, py, margin) || Math.Abs(map.Level(px, py) - level) > .01f)
                        continue;
                    best = d;
                    nx = px;
                    ny = py;
                }
        }

        // ---- V11: one map from one layout; the fields' checksums pinned (by the tests) ----------------------------

        private static void V11(OpenMapValidation v, int entry, int stair)
        {
            OpenMap again = v.Layout.Build();
            var nav = new OpenMapNav(again);
            v.CellChecksum = v.Map.Checksum();
            v.EntryFieldChecksum = v.Nav.SiteField(entry).Checksum();
            v.StairFieldChecksum = v.Nav.SiteField(stair).Checksum();
            bool same = again.Checksum() == v.CellChecksum && nav.SiteField(entry).Checksum() == v.EntryFieldChecksum &&
                        nav.SiteField(stair).Checksum() == v.StairFieldChecksum;
            Add(v, "V11", "the same layout builds the same map and fields (checksums pinned by the tests)", same,
                $"cells {v.CellChecksum:x8}, E's field {v.EntryFieldChecksum:x8}, S's field {v.StairFieldChecksum:x8}");
        }

        // ---- P: the owner's measures read again at their margin ----------------------------------------------------

        private static void Parity(OpenMapValidation v, OpenMapWalk walk, OpenMapWalk owner)
        {
            OpenMap map = v.Map;
            OpenMapLayoutMeasures m = v.Layout.Measures;
            if (!m.FromTheOwner)
            {
                // A layout the owner did not measure (a piece set, a proposed edit): nothing to read again; the Keeper's
                // loop is still walked, at both margins, for the drawing.
                int count = map.SiteCount(OpenMapSiteKind.KeeperStop);
                for (int k = 1; k <= count; k++)
                {
                    int a = map.SiteIndex(OpenMapSiteKind.KeeperStop, k), b = map.SiteIndex(OpenMapSiteKind.KeeperStop, k % count + 1);
                    var path = new List<float>();
                    v.KeeperLoop += walk.Length(map.Sites[a].X, map.Sites[a].Y, map.Sites[b].X, map.Sites[b].Y, path);
                    v.KeeperLoopOwner += OwnerWalk(map, owner, a, b);
                    v.KeeperPath.AddRange(path);
                }
                return;
            }
            var lines = new List<string>();
            bool passed = true;
            void Check(string what, float measured, float theirs)
            {
                bool ok = Math.Abs(measured - theirs) <= ParityTolerance;
                passed &= ok;
                lines.Add($"{what} {F(measured)} (theirs {F(theirs)}){(ok ? "" : " **off**")}");
            }
            Check("E-S", v.EntryToStairOwner, m.EntryToStair);
            Check("the chest's walk", v.ChestWalkOwner, m.ChestWalk);
            int chest = map.SiteIndex(OpenMapSiteKind.Chest, 1), pad = map.SiteIndex(OpenMapSiteKind.Pad, 1);
            int landing = map.SiteIndex(OpenMapSiteKind.PadLanding, 1), stair = map.SiteIndex(OpenMapSiteKind.Stair, 1);
            Check("C1-P", OwnerWalk(map, owner, chest, pad), m.ChestToPad);
            Check("pad landing-S", OwnerWalk(map, owner, landing, stair), m.PadLandingToStair);
            int stops = map.SiteCount(OpenMapSiteKind.KeeperStop);
            float loop = 0f, loopOwner = 0f;
            for (int k = 1; k <= stops; k++)
            {
                int a = map.SiteIndex(OpenMapSiteKind.KeeperStop, k), b = map.SiteIndex(OpenMapSiteKind.KeeperStop, k % stops + 1);
                float leg = OwnerWalk(map, owner, a, b);
                loopOwner += leg;
                var path = new List<float>();
                loop += walk.Length(map.Sites[a].X, map.Sites[a].Y, map.Sites[b].X, map.Sites[b].Y, path);
                v.KeeperPath.AddRange(path);
                if (k - 1 < m.KeeperLegs.Length)
                    Check("K" + k + "-K" + (k % stops + 1), leg, m.KeeperLegs[k - 1]);
            }
            v.KeeperLoop = loop;
            v.KeeperLoopOwner = loopOwner;
            var exits = new List<string>();
            for (int k = 1; k <= map.SiteCount(OpenMapSiteKind.Anvil); k++)
            {
                int count = Exits(map, map.SiteIndex(OpenMapSiteKind.Anvil, k), out float nearest);
                bool ok = count >= 2 && Math.Abs(nearest - m.AnvilExit) <= ParityTolerance;
                passed &= ok;
                exits.Add("A" + k + " " + count + " at " + F(nearest) + (ok ? "" : " **off**"));
            }
            lines.Add("anvil exits (theirs two at " + F(m.AnvilExit) + " each): " + string.Join(", ", exits));
            Add(v, "P", "parity: the owner's route measures read again on the import at their 0.25 margin", passed, string.Join("; ", lines));
        }

        // The owner's walk between two sites' cell centres at the owner's margin.
        private static float OwnerWalk(OpenMap map, OpenMapWalk owner, int a, int b) =>
            owner.Length(map.CentreX(map.Sites[a].Column), map.CentreY(map.Sites[a].Row), map.CentreX(map.Sites[b].Column), map.CentreY(map.Sites[b].Row));

        // The owner's escape mouths ("Örs çıkışları"): the centre of the first full-width road section past the anvil's
        // 7 x 7 square - four cells out along an axis, five walkable cells across - walked straight from the centre at the
        // owner's margin. Their count and the nearest's walk.
        private static int Exits(OpenMap map, int anvil, out float nearest)
        {
            OpenMapSite site = map.Sites[anvil];
            float cx = map.CentreX(site.Column), cy = map.CentreY(site.Row);
            nearest = float.PositiveInfinity;
            int count = 0;
            for (int d = 0; d < 4; d++)
            {
                int column = site.Column + 4 * OpenMap.DirectionX[d], row = site.Row + 4 * OpenMap.DirectionY[d];
                bool full = true;
                for (int across = -2; across <= 2 && full; across++)
                    full = OpenMap.IsWalkable(map.Cell(column + across * OpenMap.DirectionY[d], row + across * OpenMap.DirectionX[d]));
                float x = map.CentreX(column), y = map.CentreY(row);
                if (!full || !map.Segment(cx, cy, x, y, OwnerMargin))
                    continue;
                count++;
                nearest = Math.Min(nearest, (float)Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)));
            }
            return count;
        }
    }
}
