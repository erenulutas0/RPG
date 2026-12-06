using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cryptforge.Art
{
    // One object of a layout's tables, in the owner's coordinates (x 1..36 west to east, y 1..84 north to south, cell
    // centres): its label as the tables write it (E, S, A1, C3, X8, W, ?, P, H4, K2; T, V and B for the tower's, the
    // crane's and the bellows' solid bases) and the level of the ground it hides (-1 for solid dress).
    public readonly struct OpenMapLayoutObject
    {
        public readonly string Label;
        public readonly int X;
        public readonly int Y;
        public readonly int Level;

        public OpenMapLayoutObject(string label, int x, int y, int level)
        {
            Label = label;
            X = x;
            Y = y;
            Level = level;
        }
    }

    // A ramp as the tables give it: the outer bounds of its R cells and the levels it joins, rising north ("Yokuş kuzeye
    // çıkar").
    public readonly struct OpenMapLayoutRamp
    {
        public readonly string Label;
        public readonly int X0;
        public readonly int X1;
        public readonly int Y0;
        public readonly int Y1;
        public readonly int Low;
        public readonly int High;

        public OpenMapLayoutRamp(string label, int x0, int x1, int y0, int y1, int low, int high)
        {
            Label = label;
            X0 = x0;
            X1 = x1;
            Y0 = y0;
            Y1 = y1;
            Low = low;
            High = high;
        }

        public bool Holds(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
    }

    // A landing lip ("İniş dudağı"): the v cells x0..x1 of row y, ground at level From whose south edge the jump drops
    // off, across the gap, to level To.
    public readonly struct OpenMapLayoutLip
    {
        public readonly int X0;
        public readonly int X1;
        public readonly int Y;
        public readonly int From;
        public readonly int To;

        public OpenMapLayoutLip(int x0, int x1, int y, int from, int to)
        {
            X0 = x0;
            X1 = x1;
            Y = y;
            From = from;
            To = to;
        }
    }

    // A pad: the P of that label carries the hero Carry units along (DirectionX, DirectionY) - floor axes, east and north
    // positive - to its landing ("Ped inişi") at the given level.
    public readonly struct OpenMapLayoutPad
    {
        public readonly string Label;
        public readonly float DirectionX;
        public readonly float DirectionY;
        public readonly float Carry;
        public readonly int LandingX;
        public readonly int LandingY;
        public readonly int Level;

        public OpenMapLayoutPad(string label, float directionX, float directionY, float carry, int landingX, int landingY, int level)
        {
            Label = label;
            DirectionX = directionX;
            DirectionY = directionY;
            Carry = carry;
            LandingX = landingX;
            LandingY = landingY;
            Level = level;
        }
    }

    // The owner's route measures ("Rota ölçümleri"): walks through the walkable cells shrunk 0.25 from their edge, by
    // straight lines between corners that see each other, jumps, pads and drops off, in floor units. The validator measures
    // the same walks on the imported map (OpenMapValidator, V9 and V10).
    public sealed class OpenMapLayoutMeasures
    {
        // The design doc's numbers, measured on this grid by the owner's method: the validator reads them again (its rule P).
        // The owner's own, but the chest's walk on the three layouts since docs/65 4.4's V10 widening - the lead's re-measure
        // by the same method on the widened grid (OpenMapLayoutFixes). A layout made otherwise (a piece set, a proposed
        // edit) keeps the chest jump's ends here and none of the walks.
        public bool FromTheOwner = true;
        // E to S.
        public float EntryToStair;
        // The chest's shortcut: the jump's take-off and landing (owner coordinates, decimal), its length, and the
        // followers' walk between the same two points.
        public float TakeOffX;
        public float TakeOffY;
        public float LandingX;
        public float LandingY;
        public float Jump;
        public float ChestWalk;
        // After the chest: C1 to the pad, and the pad's landing to the stair.
        public float ChestToPad;
        public float PadLandingToStair;
        // The Keeper's legs, K1 to K2 ... Kn to K1.
        public float[] KeeperLegs;
        // Each anvil's nearest escape mouth from its centre.
        public float AnvilExit;
    }

    // An authored open-map layout (docs/65 section 4.1, step B2): the owner's 36 x 84 ASCII grid verbatim, its first row
    // north, and the per-object data of its tables; Build turns it into an OpenMap.
    //
    // The grid's legend (docs/research/2026-12-05_dokumhane_dis_avlulari_gri_kutu_TR.md): . 1 2 walkable levels 0, 1, 2;
    // R a ramp; v a lip, a one-way drop south; L lava; # a wall or solid dress; E the entry, S the stair, A an anvil, C a
    // chest, X a crate, W the hall wave's seal, ? the secret, P a pad, H an edge spawn mouth, K a Keeper stop. A floor's
    // rooms on its own map (docs/66 M0, read by OpenMapSites): D a hall's district (D1, D2... the round's order), F the
    // Forge, G the gate (the boss's spot and the landing the hero leaves from), Y an altar (Y1, Y2...). An object
    // hides the ground under it and takes its level from the tables; a ramp takes its levels from its table row and a lip
    // from its own. Build checks the grid against every table and throws where they disagree, so an import that builds is
    // the owner's design as written.
    //
    // docs/65 4.1 planned 12 x 12 pieces with a mirror and slot picks. P0b plays whole authored maps; the seam for pieces
    // is this class: a piece set assembles its rows and object rows and builds through the same Build, so the map, the
    // navigation and the validator never know which way a layout was made.
    public sealed class OpenMapLayout
    {
        public readonly string Key;
        public readonly string Name;
        public readonly string[] Rows;
        public readonly OpenMapLayoutObject[] Objects;
        public readonly OpenMapLayoutRamp[] Ramps;
        public readonly OpenMapLayoutLip[] Lips;
        public readonly OpenMapLayoutPad[] Pads;
        public readonly OpenMapLayoutMeasures Measures;

        public OpenMapLayout(string key, string name, string[] rows, OpenMapLayoutObject[] objects, OpenMapLayoutRamp[] ramps,
            OpenMapLayoutLip[] lips, OpenMapLayoutPad[] pads, OpenMapLayoutMeasures measures = null)
        {
            Key = key;
            Name = name;
            Rows = rows ?? throw new ArgumentNullException(nameof(rows));
            Objects = objects ?? new OpenMapLayoutObject[0];
            Ramps = ramps ?? new OpenMapLayoutRamp[0];
            Lips = lips ?? new OpenMapLayoutLip[0];
            Pads = pads ?? new OpenMapLayoutPad[0];
            Measures = measures;
        }

        public int Columns => Rows.Length > 0 ? Rows[0].Length : 0;

        // The site kind an object's label names; Landmark for T, V and B.
        public static OpenMapSiteKind KindOf(string label)
        {
            switch (label[0])
            {
                case 'E': return OpenMapSiteKind.Entry;
                case 'S': return OpenMapSiteKind.Stair;
                case 'A': return OpenMapSiteKind.Anvil;
                case 'C': return OpenMapSiteKind.Chest;
                case 'X': return OpenMapSiteKind.Crate;
                case 'W': return OpenMapSiteKind.HallWave;
                case '?': return OpenMapSiteKind.Secret;
                case 'P': return OpenMapSiteKind.Pad;
                case 'H': return OpenMapSiteKind.Mouth;
                case 'K': return OpenMapSiteKind.KeeperStop;
                case 'D': return OpenMapSiteKind.HallDistrict;
                case 'F': return OpenMapSiteKind.Forge;
                case 'G': return OpenMapSiteKind.Gate;
                case 'Y': return OpenMapSiteKind.Altar;
                case 'T':
                case 'V':
                case 'B': return OpenMapSiteKind.Landmark;
                default: throw new ArgumentException("No object is labelled " + label + ".");
            }
        }

        // The number after the label's letter (A3 is 3), 1 where none.
        public static int OrdinalOf(string label) =>
            label.Length > 1 ? int.Parse(label.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture) : 1;

        // The floor point of an owner's (x; y), decimals allowed: x - 0.5 cells east of the map's west edge, y - 0.5
        // cells south of its north edge.
        public static void ToFloor(OpenMap map, float ownerX, float ownerY, out float x, out float y)
        {
            x = ownerX - .5f + map.OriginX;
            y = map.Rows + .5f - ownerY + map.OriginY;
        }

        // The owner's (x; y) cell as the map's (column, row).
        public int ColumnOf(int x) => x - 1;
        public int RowOf(int y) => Rows.Length - y;

        public OpenMap Build()
        {
            int columns = Columns, rows = Rows.Length;
            if (columns == 0)
                throw new InvalidOperationException(Key + ": a layout has rows.");
            for (int y = 1; y <= rows; y++)
                if (Rows[y - 1] == null || Rows[y - 1].Length != columns)
                    throw new InvalidOperationException(Key + ": row " + y + " is not " + columns + " cells wide.");

            var placed = new Dictionary<int, OpenMapLayoutObject>();
            foreach (OpenMapLayoutObject o in Objects)
            {
                if (o.X < 1 || o.X > columns || o.Y < 1 || o.Y > rows)
                    throw new InvalidOperationException(Key + ": " + o.Label + " lies off the grid.");
                char glyph = Rows[o.Y - 1][o.X - 1];
                OpenMapSiteKind kind = KindOf(o.Label);
                char expected = kind == OpenMapSiteKind.Landmark ? '#' : o.Label[0];
                if (glyph != expected)
                    throw new InvalidOperationException(Key + ": the table puts " + o.Label + " at (" + o.X + "; " + o.Y + "), where the grid has '" + glyph + "'.");
                if (kind != OpenMapSiteKind.Landmark && (o.Level < 0 || o.Level > OpenMap.MaxLevel))
                    throw new InvalidOperationException(Key + ": " + o.Label + " has no level.");
                if (placed.ContainsKey(o.Y * columns + o.X))
                    throw new InvalidOperationException(Key + ": two objects at (" + o.X + "; " + o.Y + ").");
                placed.Add(o.Y * columns + o.X, o);
            }

            var cells = new byte[columns * rows];
            for (int y = 1; y <= rows; y++)
                for (int x = 1; x <= columns; x++)
                {
                    char glyph = Rows[y - 1][x - 1];
                    int i = RowOf(y) * columns + ColumnOf(x);
                    switch (glyph)
                    {
                        case '#':
                            cells[i] = OpenMap.Pack(OpenMapCell.Solid, 0);
                            break;
                        case 'L':
                            cells[i] = OpenMap.Pack(OpenMapCell.Lava, 0);
                            break;
                        case '.':
                            cells[i] = OpenMap.Pack(OpenMapCell.Floor, 0);
                            break;
                        case '1':
                        case '2':
                        case '3':
                        case '4':
                        case '5':
                            cells[i] = OpenMap.Pack(OpenMapCell.Floor, glyph - '0');
                            break;
                        case 'R':
                            cells[i] = OpenMap.Pack(OpenMapCell.Ramp, RampAt(x, y).High);
                            break;
                        case 'v':
                            cells[i] = OpenMap.Pack(OpenMapCell.Floor, LipAt(x, y).From, lip: true);
                            break;
                        default:
                            if (!placed.TryGetValue(y * columns + x, out OpenMapLayoutObject o) || KindOf(o.Label) == OpenMapSiteKind.Landmark)
                                throw new InvalidOperationException(Key + ": '" + glyph + "' at (" + x + "; " + y + ") is in no table.");
                            cells[i] = OpenMap.Pack(OpenMapCell.Floor, o.Level, mouth: glyph == 'H');
                            break;
                    }
                }
            CheckRamps(cells, columns, rows);
            CheckLips(cells, columns);

            var sites = new List<OpenMapSite>();
            foreach (OpenMapLayoutObject o in Objects)
            {
                OpenMapSiteKind kind = KindOf(o.Label);
                int ordinal = kind == OpenMapSiteKind.Landmark ? "TVB".IndexOf(o.Label[0]) + 1 : OrdinalOf(o.Label);
                sites.Add(new OpenMapSite(kind, ordinal, ColumnOf(o.X), RowOf(o.Y), kind == OpenMapSiteKind.Landmark ? -1 : o.Level));
            }
            var pads = new List<OpenMapPad>();
            foreach (OpenMapLayoutPad pad in Pads)
            {
                int launch = sites.FindIndex(s => s.Kind == OpenMapSiteKind.Pad && s.Ordinal == OrdinalOf(pad.Label));
                if (launch < 0)
                    throw new InvalidOperationException(Key + ": the pad " + pad.Label + " is not on the grid.");
                OpenMapSite from = sites[launch];
                int column = ColumnOf(pad.LandingX), row = RowOf(pad.LandingY);
                if (from.Column + pad.DirectionX * pad.Carry != column || from.Row + pad.DirectionY * pad.Carry != row)
                    throw new InvalidOperationException(Key + ": the pad " + pad.Label + "'s carry does not end at its landing.");
                byte landing = cells[row * columns + column];
                if (OpenMap.KindOf(landing) != OpenMapCell.Floor || OpenMap.LevelOf(landing) != pad.Level || pad.Level != from.Level)
                    throw new InvalidOperationException(Key + ": the pad " + pad.Label + " lands off its level's floor.");
                sites.Add(new OpenMapSite(OpenMapSiteKind.PadLanding, from.Ordinal, column, row, pad.Level));
                pads.Add(new OpenMapPad(launch, sites.Count - 1, pad.DirectionX, pad.DirectionY, pad.Carry));
            }
            return new OpenMap(Name, columns, rows, cells, sites, pads);
        }

        private OpenMapLayoutRamp RampAt(int x, int y)
        {
            int found = -1;
            for (int r = 0; r < Ramps.Length; r++)
                if (Ramps[r].Holds(x, y))
                {
                    if (found >= 0)
                        throw new InvalidOperationException(Key + ": (" + x + "; " + y + ") lies in two ramps' bounds.");
                    found = r;
                }
            if (found < 0)
                throw new InvalidOperationException(Key + ": the R at (" + x + "; " + y + ") is in no ramp's row.");
            OpenMapLayoutRamp ramp = Ramps[found];
            if (ramp.High != ramp.Low + 1 || ramp.Low < 0 || ramp.High > OpenMap.MaxLevel)
                throw new InvalidOperationException(Key + ": " + ramp.Label + " rises one level.");
            return ramp;
        }

        private OpenMapLayoutLip LipAt(int x, int y)
        {
            foreach (OpenMapLayoutLip lip in Lips)
                if (y == lip.Y && x >= lip.X0 && x <= lip.X1)
                    return lip;
            throw new InvalidOperationException(Key + ": the v at (" + x + "; " + y + ") is in no lip's row.");
        }

        // Each table ramp is the outer bounds of the R cells it holds, its top row meets its high level's floor to the
        // north and its bottom row its low level's to the south.
        private void CheckRamps(byte[] cells, int columns, int rows)
        {
            foreach (OpenMapLayoutRamp ramp in Ramps)
            {
                int x0 = int.MaxValue, x1 = int.MinValue, y0 = int.MaxValue, y1 = int.MinValue;
                for (int y = ramp.Y0; y <= ramp.Y1; y++)
                    for (int x = ramp.X0; x <= ramp.X1; x++)
                    {
                        if (Rows[y - 1][x - 1] != 'R')
                            continue;
                        x0 = Math.Min(x0, x);
                        x1 = Math.Max(x1, x);
                        y0 = Math.Min(y0, y);
                        y1 = Math.Max(y1, y);
                        if (y > 1 && Rows[y - 2][x - 1] != 'R' && OpenMap.IsWalkable(cells[RowOf(y - 1) * columns + ColumnOf(x)]) &&
                            OpenMap.LevelOf(cells[RowOf(y - 1) * columns + ColumnOf(x)]) != ramp.High)
                            throw new InvalidOperationException(Key + ": " + ramp.Label + " tops out at (" + x + "; " + (y - 1) + ") off its level " + ramp.High + ".");
                        if (y < rows && Rows[y][x - 1] != 'R' && OpenMap.IsWalkable(cells[RowOf(y + 1) * columns + ColumnOf(x)]) &&
                            OpenMap.LevelOf(cells[RowOf(y + 1) * columns + ColumnOf(x)]) != ramp.Low)
                            throw new InvalidOperationException(Key + ": " + ramp.Label + " ends at (" + x + "; " + (y + 1) + ") off its level " + ramp.Low + ".");
                    }
                if (x0 != ramp.X0 || x1 != ramp.X1 || y0 != ramp.Y0 || y1 != ramp.Y1)
                    throw new InvalidOperationException(Key + ": " + ramp.Label + "'s R cells span x=" + x0 + "..." + x1 + ", y=" + y0 + "..." + y1 + ", not its table's bounds.");
            }
        }

        // Each lip's cells are v, ground at its From level north of them, and across the gap to the south its To level.
        private void CheckLips(byte[] cells, int columns)
        {
            foreach (OpenMapLayoutLip lip in Lips)
                for (int x = lip.X0; x <= lip.X1; x++)
                {
                    if (Rows[lip.Y - 1][x - 1] != 'v')
                        throw new InvalidOperationException(Key + ": the lip's (" + x + "; " + lip.Y + ") is no v.");
                    byte north = cells[RowOf(lip.Y - 1) * columns + ColumnOf(x)];
                    if (!OpenMap.IsWalkable(north) || OpenMap.LevelOf(north) != lip.From)
                        throw new InvalidOperationException(Key + ": the lip at (" + x + "; " + lip.Y + ") is not the edge of level " + lip.From + ".");
                    int y = lip.Y + 1;
                    while (y <= Rows.Length && OpenMap.KindOf(cells[RowOf(y) * columns + ColumnOf(x)]) == OpenMapCell.Lava)
                        y++;
                    if (y > Rows.Length || !OpenMap.IsWalkable(cells[RowOf(y) * columns + ColumnOf(x)]) ||
                        OpenMap.LevelOf(cells[RowOf(y) * columns + ColumnOf(x)]) != lip.To)
                        throw new InvalidOperationException(Key + ": the lip at (" + x + "; " + lip.Y + ") does not drop to level " + lip.To + ".");
                }
        }
    }
}
