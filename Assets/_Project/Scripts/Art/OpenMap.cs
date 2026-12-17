using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cryptforge.Combat;

namespace Cryptforge.Art
{
    // What a cell of the open map is (docs/65 section 2.2): three bits of its byte.
    public enum OpenMapCell : byte
    {
        // Outside the map: nothing walks there and nothing is drawn.
        Void = 0,
        // A wall or solid dress (the layouts' #): no walker stands on it and no jump crosses it.
        Solid = 1,
        // A gap, the Foundry's lava channel (the layouts' L): no walker stands on it; a jump crosses it.
        Lava = 2,
        // Walkable ground at the cell's level.
        Floor = 3,
        // Walkable ground rising up the screen (north) from the level below the cell's to the cell's.
        Ramp = 4
    }

    // The objectives and marks a layout places (docs/65 section 4.1's markers, named as the owner's design names them).
    public enum OpenMapSiteKind : byte
    {
        Entry,
        Stair,
        Anvil,
        Chest,
        Crate,
        HallWave,
        Secret,
        Pad,
        PadLanding,
        Mouth,
        KeeperStop,
        // Solid dress the owner placed by name (the foundry tower's base, the crane's base, the bellows): drawn, not walked.
        Landmark,
        // A floor's rooms on its own map (docs/66 M0, OpenMapSites): a hall's district (D1... in the round's order), the
        // Forge (F), the gate (G: the boss's spot and the landing left from) and an altar (Y1...). The open phase reads
        // none of them.
        HallDistrict,
        Forge,
        Gate,
        Altar
    }

    // One placed objective or mark: its cell, the ground's level under it as the layout's tables give it (an object hides
    // the ground it stands on), and the floor point a walker stands at for it.
    public readonly struct OpenMapSite
    {
        public readonly OpenMapSiteKind Kind;
        // 1-based within its kind as the layout numbers it (A1 is 1); the Keeper's stops number its patrol's order.
        public readonly int Ordinal;
        public readonly int Column;
        public readonly int Row;
        // -1 for a landmark, which stands on no ground.
        public readonly int Level;
        // The cell's centre, or the point nearest it on the same level where the hero's margin fits (an edge mouth, a
        // chest beside the lava); NaN where none does within a unit (the validator's V2 reports it).
        public readonly float X;
        public readonly float Y;

        public OpenMapSite(OpenMapSiteKind kind, int ordinal, int column, int row, int level, float x = float.NaN, float y = float.NaN)
        {
            Kind = kind;
            Ordinal = ordinal;
            Column = column;
            Row = row;
            Level = level;
            X = x;
            Y = y;
        }

        public OpenMapSite WithStand(float x, float y) => new OpenMapSite(Kind, Ordinal, Column, Row, Level, x, y);

        public override string ToString() => Kind + " " + Ordinal + " (" + Column + ", " + Row + ")";
    }

    // A pad (docs/62's HeroLeap on the open map): standing on its launch carries the hero Carry units along its direction
    // to its landing, on the same level.
    public readonly struct OpenMapPad
    {
        // Indices into OpenMap.Sites.
        public readonly int Launch;
        public readonly int Landing;
        public readonly float DirectionX;
        public readonly float DirectionY;
        public readonly float Carry;

        public OpenMapPad(int launch, int landing, float directionX, float directionY, float carry)
        {
            Launch = launch;
            Landing = landing;
            DirectionX = directionX;
            DirectionY = directionY;
            Carry = carry;
        }
    }

    // docs/65 section 2.2's open map: the Foundry's outer courts as a floor-aligned grid of one-unit cells, one byte a cell,
    // behind B0's seam (IFloorMap, docs/65 section 3.7) as the court is (step B1 of docs/65 section 8.1; nothing in the
    // game uses it until B4). Pure: no UnityEngine; Tools/CombatChecks compiles it with the rest of Scripts/Art. Its ground
    // is immutable; the navigation it carries (Nav: the hero's field, the spawn ring) is state about the hero, so a map
    // serves one run, as the seam allows - the simulation builds each run its own (OpenMapLayout.Build).
    //
    // Coordinates. Cell (c, r) covers floor x in [c - Columns/2, c - Columns/2 + 1) and floor y in [r, r + 1): column 0 is
    // the west edge and row 0 the south edge, so floor y runs up the screen as everywhere else. An authored layout's first
    // row (the owner's y = 1, the north) is row Rows - 1. Grid units are floor units less the origin: gx = x - OriginX.
    //
    // The byte: bits 0-2 the level (0-5; a ramp's is the level it rises to), bits 3-5 the kind (OpenMapCell), bit 6 a lip
    // (a jump may drop south off this floor cell: the owner's v), bit 7 an edge spawn mouth (the owner's H).
    //
    // Walking. Two cells side by side are linked when the ground's height runs on across their shared edge: two floors at
    // one level; a ramp's top row and the floor north of it at the ramp's level, its bottom row and the floor south of it
    // at the level below; two cells of one ramp. Anything else between two walkable cells is a ledge, a wall for every
    // walker, hero and enemy alike, which keeps navigation undirected: the only one-way move is the jump's drop off a lip
    // (CanLand). A walker is a square of half-side margin, FoundryMap's square clearance: it stands where every cell its
    // square touches is walkable and every two of them side by side are linked (Contains), and it walks where the square
    // swept along the step does (Segment, Move). Touching a cell's boundary touches the cell (the seam's "touching a
    // boundary blocks"). The sweep reads every cell the square passes over, not only the four corner rays': at a margin
    // over half a cell the square's middle sweeps over a one-cell gap that all four rays miss.
    //
    // The walkers' lattice. For a margin over a half unit and under one (the hero's and every enemy's 0.6) the square
    // touches two or three cells an axis, so the points where it fits are exactly the boxes of half-side 0.4 or more round
    // the cell corners whose four cells are walkable and linked. Such a corner is a clear node: a walk between two clear
    // nodes side by side is always valid, and a diagonal one is valid when the two nodes beside it are clear too (the
    // swept square touches all nine cells). OpenMapNav's fields run on that lattice, so a field's path is one a walker can
    // follow, and the node a standing walker's point rounds to is always clear.
    public sealed class OpenMap : IFloorMap
    {
        public const int LevelMask = 0x07;
        public const int KindShift = 3;
        public const int KindMask = 0x38;
        public const byte LipBit = 0x40;
        public const byte MouthBit = 0x80;
        public const int MaxLevel = 5;
        // docs/65 2.2: 36 x 84 by default, 42 x 96 at most. docs/66 C1: 64 columns at most - the new floors' halls are wider
        // than deep (the Choir of Gears 61 x 56, its chapels either side of a 43-unit octagon) inside the same cell budget.
        public const int DefaultColumns = 36;
        public const int DefaultRows = 84;
        public const int MaxColumns = 64;
        public const int MaxRows = 96;
        // A level's lift on screen, world units (docs/65 2.2: 0.8, the jump's visual peak 0.6-1.0).
        public const float LevelLift = .8f;
        // FoundryMap.Move's sub-step.
        public const float SubStep = .15f;
        // A spawn's margin (the seam's HeroMotion.EdgeMargin + 0.02): every site stands with it, so an edge mouth is a
        // spot HordeSpot may offer.
        public const float SpawnMargin = HeroMotion.EdgeMargin + .02f;
        // A margin this small or none is a point that still touches the cell it lies in.
        private const float PointMargin = 1e-4f;
        private const float LevelSlack = .01f;
        private const float EdgeSlack = 1e-3f;
        private const byte LinkEast = 1;
        private const byte LinkNorth = 2;

        // The lattice's eight directions in their fixed order: east, north, west, south, then north-east, north-west,
        // south-west, south-east. A straight step costs 10, a diagonal 14 (OpenMapField.Unit is 10).
        public static readonly int[] DirectionX = { 1, 0, -1, 0, 1, -1, -1, 1 };
        public static readonly int[] DirectionY = { 0, 1, 0, -1, 1, 1, -1, -1 };
        public const int Directions = 8;

        private readonly byte[] _cells;
        private readonly byte[] _links;
        private readonly int[] _rampGroup;
        private readonly float[] _groupSouth;
        private readonly float[] _groupRise;
        private readonly bool[] _clear;
        private readonly byte[] _moves;
        private readonly int[] _step = new int[Directions];
        private readonly OpenMapSite[] _sites;
        private readonly OpenMapPad[] _pads;

        public string Name { get; }
        public int Columns { get; }
        public int Rows { get; }
        public float OriginX { get; }
        public float OriginY { get; }
        public int NodeColumns { get; }
        public int NodeCount { get; }
        public int ClearNodes { get; }
        public int RampCount => _groupSouth.Length;
        public IReadOnlyList<OpenMapSite> Sites => _sites;
        public IReadOnlyList<OpenMapPad> Pads => _pads;
        // The map's navigation: the fields, the pursuit, the spawn ring and the leash the seam's members answer from.
        public OpenMapNav Nav { get; }

        public OpenMap(string name, int columns, int rows, byte[] cells, IList<OpenMapSite> sites = null, IList<OpenMapPad> pads = null)
        {
            if (columns < 3 || rows < 3 || columns > MaxColumns || rows > MaxRows)
                throw new ArgumentOutOfRangeException(nameof(columns), "An open map is 3 x 3 to " + MaxColumns + " x " + MaxRows + " cells.");
            if (cells == null || cells.Length != columns * rows)
                throw new ArgumentException("One byte a cell.", nameof(cells));
            Name = name ?? string.Empty;
            Columns = columns;
            Rows = rows;
            OriginX = -columns / 2f;
            OriginY = 0f;
            NodeColumns = columns + 1;
            NodeCount = NodeColumns * (rows + 1);
            _cells = (byte[])cells.Clone();
            for (int i = 0; i < _cells.Length; i++)
                CheckCell(_cells[i], i);

            _rampGroup = new int[_cells.Length];
            int groups = GroupRamps(_cells, columns, rows, _rampGroup);
            _groupSouth = new float[groups];
            _groupRise = new float[groups];
            var north = new int[groups];
            for (int g = 0; g < groups; g++)
            {
                _groupSouth[g] = int.MaxValue;
                north[g] = int.MinValue;
            }
            for (int i = 0; i < _cells.Length; i++)
            {
                int g = _rampGroup[i];
                if (g < 0)
                    continue;
                int row = i / columns;
                _groupSouth[g] = Math.Min(_groupSouth[g], row);
                north[g] = Math.Max(north[g], row + 1);
            }
            for (int g = 0; g < groups; g++)
                _groupRise[g] = 1f / (north[g] - _groupSouth[g]);

            _links = new byte[_cells.Length];
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    int i = row * columns + column;
                    if (!IsWalkable(_cells[i]))
                        continue;
                    if (column + 1 < columns && LinkedAcross(i, i + 1))
                        _links[i] |= LinkEast;
                    if (row + 1 < rows && LinkedUp(i, i + columns))
                        _links[i] |= LinkNorth;
                }

            for (int d = 0; d < Directions; d++)
                _step[d] = DirectionY[d] * NodeColumns + DirectionX[d];
            _clear = new bool[NodeCount];
            int clear = 0;
            for (int j = 1; j < rows; j++)
                for (int i = 1; i < columns; i++)
                    if (CornerClear(i, j))
                    {
                        _clear[j * NodeColumns + i] = true;
                        clear++;
                    }
            ClearNodes = clear;
            _moves = new byte[NodeCount];
            for (int node = 0; node < NodeCount; node++)
            {
                if (!_clear[node])
                    continue;
                int moves = 0;
                for (int d = 0; d < Directions; d++)
                {
                    if (!_clear[node + _step[d]])
                        continue;
                    if (d >= 4 && (!_clear[node + DirectionX[d]] || !_clear[node + DirectionY[d] * NodeColumns]))
                        continue;
                    moves |= 1 << d;
                }
                _moves[node] = (byte)moves;
            }

            _sites = new OpenMapSite[sites?.Count ?? 0];
            for (int s = 0; s < _sites.Length; s++)
            {
                OpenMapSite site = sites[s];
                if (site.Column < 0 || site.Column >= columns || site.Row < 0 || site.Row >= rows)
                    throw new ArgumentOutOfRangeException(nameof(sites), site + " lies off the map.");
                _sites[s] = StandFor(site);
            }
            _pads = new OpenMapPad[pads?.Count ?? 0];
            for (int p = 0; p < _pads.Length; p++)
            {
                OpenMapPad pad = pads[p];
                if (pad.Launch < 0 || pad.Launch >= _sites.Length || pad.Landing < 0 || pad.Landing >= _sites.Length)
                    throw new ArgumentOutOfRangeException(nameof(pads), "A pad names its launch and landing sites.");
                _pads[p] = pad;
            }
            Nav = new OpenMapNav(this);
        }

        // ---- The seam (IFloorMap, docs/65 3.7) -----------------------------------------------------------------------
        // Contains, Segment, Move, Height and CanLand are the ground's own, below. The rest answer from Nav.

        // docs/65 3.1, point 3: on the floor with the margin and in sight of the hero - a straight walk between them on one
        // surface, not across a ledge a ramp's walk away. PackMotion turns each enemy's point round the hero until it holds.
        public bool IsStoppingPoint(float x, float y, float heroX, float heroY, float margin) =>
            Contains(x, y, margin) && Segment(heroX, heroY, x, y, margin);

        // One pack's or one pilot's pursuit down the field toward its goal (OpenMapPursuit).
        public IPursuit NewPursuit() => Nav.NewPursuit();

        // docs/65 3.4: more than OpenMapNav.LeashUnits of walk from the hero, or cut off from it; the caller counts the
        // seconds (OpenMapNav.LeashSeconds, OpenMapNav.StepLeash).
        public bool Leashed(float x, float y, float heroX, float heroY) => Nav.Leashed(x, y, heroX, heroY);

        public int HordeSpotAttempts => OpenMapNav.HordeSpotAttempts;

        // docs/65 3.4's ring by path, mouths off the screen first (OpenMapNav.HordeSpot).
        public bool HordeSpot(int ordinal, int attempt, float heroX, float heroY, out float x, out float y) =>
            Nav.HordeSpot(ordinal, attempt, heroX, heroY, out x, out y);

        // ---- The byte ----------------------------------------------------------------------------------------------

        public static byte Pack(OpenMapCell kind, int level, bool lip = false, bool mouth = false)
        {
            if (level < 0 || level > MaxLevel)
                throw new ArgumentOutOfRangeException(nameof(level));
            int value = level | ((int)kind << KindShift);
            if (lip)
                value |= LipBit;
            if (mouth)
                value |= MouthBit;
            return (byte)value;
        }

        public static OpenMapCell KindOf(byte cell) => (OpenMapCell)((cell & KindMask) >> KindShift);
        public static int LevelOf(byte cell) => cell & LevelMask;
        public static bool IsLip(byte cell) => (cell & LipBit) != 0;
        public static bool IsMouth(byte cell) => (cell & MouthBit) != 0;

        public static bool IsWalkable(byte cell)
        {
            OpenMapCell kind = KindOf(cell);
            return kind == OpenMapCell.Floor || kind == OpenMapCell.Ramp;
        }

        // The cell's byte; Void off the map.
        public byte Cell(int column, int row) =>
            column < 0 || row < 0 || column >= Columns || row >= Rows ? (byte)0 : _cells[row * Columns + column];

        // Whether two cells side by side (a step east, west, north or south) are linked: a walker may cross their edge.
        public bool Linked(int column, int row, int toColumn, int toRow)
        {
            if (Cell(column, row) == 0 || Cell(toColumn, toRow) == 0)
                return false;
            if (toRow == row && toColumn == column + 1)
                return (_links[row * Columns + column] & LinkEast) != 0;
            if (toRow == row && toColumn == column - 1)
                return (_links[row * Columns + toColumn] & LinkEast) != 0;
            if (toColumn == column && toRow == row + 1)
                return (_links[row * Columns + column] & LinkNorth) != 0;
            if (toColumn == column && toRow == row - 1)
                return (_links[toRow * Columns + column] & LinkNorth) != 0;
            throw new ArgumentException("Linked asks about two cells side by side.");
        }

        // The map's bytes in an order a test can pin (FNV-1a), docs/65 V11.
        public uint Checksum()
        {
            uint hash = 2166136261;
            hash = Mix(hash, (byte)Columns);
            hash = Mix(hash, (byte)Rows);
            foreach (byte cell in _cells)
                hash = Mix(hash, cell);
            return hash;
        }

        internal static uint Mix(uint hash, byte value) => (hash ^ value) * 16777619;

        // ---- Coordinates -------------------------------------------------------------------------------------------

        // The floor point at a cell's centre.
        public float CentreX(int column) => column + .5f + OriginX;
        public float CentreY(int row) => row + .5f + OriginY;
        public int ColumnOf(float x) => (int)Math.Floor(x - OriginX);
        public int RowOf(float y) => (int)Math.Floor(y - OriginY);

        // ---- Standing and walking ----------------------------------------------------------------------------------

        // True when a walker of this margin stands at the floor point: its square touches only walkable cells, every two
        // of them side by side linked. A margin of zero asks about the point itself.
        public bool Contains(float x, float y, float margin)
        {
            float gx = x - OriginX, gy = y - OriginY;
            return Swept(gx, gy, gx, gy, margin);
        }

        // True when the walker's square swept from (x, y) to (tx, ty) does: the whole step stays on walkable ground and
        // never straddles a ledge, the open map's FoundryMap.Segment.
        public bool Segment(float x, float y, float tx, float ty, float margin) =>
            Swept(x - OriginX, y - OriginY, tx - OriginX, ty - OriginY, margin);

        // The hero's walk, FoundryMap.Move's: the step in sub-steps of SubStep, each taken whole when it stays on the
        // ground, else its two axes apart (a slide along the edge). True when the walker moved.
        public bool Move(ref float x, ref float y, float dx, float dy, float margin)
        {
            if (float.IsNaN(dx) || float.IsNaN(dy) || float.IsInfinity(dx) || float.IsInfinity(dy))
                throw new ArgumentOutOfRangeException(nameof(dx));
            float startX = x, startY = y;
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) / SubStep));
            float sx = dx / steps, sy = dy / steps;
            for (int i = 0; i < steps; i++)
            {
                if (Segment(x, y, x + sx, y + sy, margin))
                {
                    x += sx;
                    y += sy;
                    continue;
                }
                if (sx != 0f && Segment(x, y, x + sx, y, margin))
                    x += sx;
                if (sy != 0f && Segment(x, y, x, y + sy, margin))
                    y += sy;
            }
            return x != startX || y != startY;
        }

        // ---- Height ------------------------------------------------------------------------------------------------

        // The ground's level under a floor point: a floor's level, a ramp's height along its run; a gap's or a wall's
        // byte level (0 as the layouts author them) and 0 off the map.
        public float Level(float x, float y)
        {
            float gy = y - OriginY;
            int column = ColumnOf(x), row = (int)Math.Floor(gy);
            if (column < 0 || row < 0 || column >= Columns || row >= Rows)
                return 0f;
            int i = row * Columns + column;
            return KindOf(_cells[i]) == OpenMapCell.Ramp ? RampHeight(i, gy) : LevelOf(_cells[i]);
        }

        // The ground's lift on screen in world units, docs/65 2.2's height rule: a point draws at (x, y / 2 + Height).
        // Presentation only; nothing in combat or navigation reads it.
        public float Height(float x, float y) => Level(x, y) * LevelLift;

        // ---- The jump ----------------------------------------------------------------------------------------------

        // Whether a jump taking off at (fromX, fromY) may land at (toX, toY), with no side effect (the seam's CanLand,
        // docs/65 2.2): the take-off on walkable ground; the landing on the floor with the hero's margin, on the take-off's
        // level or lower by a drop - a landing lower than the take-off only where the track leaves a lip across its south
        // edge (the owner's v, the one-way drop south), never climbing; and a track - the centre line - that crosses no
        // wall, leaves no edge of the map and flies into no ground standing above the take-off. Lava, void and lower
        // ground are flown over within the arc. The range, the heading's correction, the landing's assist and "stay,
        // spend no charge" are the jump's own (the jump probe, docs/65 3.6).
        public bool CanLand(float fromX, float fromY, float toX, float toY)
        {
            if (!Contains(fromX, fromY, 0f) || !Contains(toX, toY, HeroMotion.EdgeMargin))
                return false;
            float from = Level(fromX, fromY), to = Level(toX, toY);
            if (to > from + LevelSlack)
                return false;
            return Track(fromX - OriginX, fromY - OriginY, toX - OriginX, toY - OriginY, from, to < from - LevelSlack);
        }

        // ---- Sight ------------------------------------------------------------------------------------------------

        // Whether the straight line from (x, y) to (tx, ty) passes through a solid cell (OpenMapCell.Solid): a wall or
        // solid dress stops a light or a line of sight, a ledge, a gap and the map's edge do not (docs/71 A1b: the
        // Astronomer's beam is stopped by the dome, the telescopes, the stairs' posts and the walls). A slanting line that
        // only touches a solid cell's corner is not stopped; a line due east-west or north-south along a cell's edge counts
        // with the cell north or east of it. One body, never inlined: the scene and the simulation ask it alike; every float
        // operation is cast to float.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool SolidBetween(float x, float y, float tx, float ty)
        {
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(tx) || float.IsNaN(ty) || float.IsInfinity(x) ||
                float.IsInfinity(y) || float.IsInfinity(tx) || float.IsInfinity(ty))
                throw new ArgumentOutOfRangeException(nameof(x));
            float gx0 = (float)(x - OriginX), gy0 = (float)(y - OriginY);
            float gx1 = (float)(tx - OriginX), gy1 = (float)(ty - OriginY);
            float dx = (float)(gx1 - gx0), dy = (float)(gy1 - gy0);
            int columnLow = Math.Max(0, (int)Math.Floor(Math.Min(gx0, gx1)));
            int columnHigh = Math.Min(Columns - 1, (int)Math.Floor(Math.Max(gx0, gx1)));
            int rowLow = Math.Max(0, (int)Math.Floor(Math.Min(gy0, gy1)));
            int rowHigh = Math.Min(Rows - 1, (int)Math.Floor(Math.Max(gy0, gy1)));
            for (int row = rowLow; row <= rowHigh; row++)
                for (int column = columnLow; column <= columnHigh; column++)
                {
                    if (KindOf(_cells[row * Columns + column]) != OpenMapCell.Solid)
                        continue;
                    float enter = 0f, leave = 1f;
                    if (SightSlab(gx0, dx, column, ref enter, ref leave) && SightSlab(gy0, dy, row, ref enter, ref leave))
                        return true;
                }
            return false;
        }

        // The line p + t d (t in [enter, leave]) narrowed to the slab (low, low + 1): true while some length of it is left
        // inside; a line along the axis (d 0) is inside from the low edge up, short of the high.
        private static bool SightSlab(float p, float d, int low, ref float enter, ref float leave)
        {
            float high = (float)(low + 1);
            if (d == 0f)
                return p >= low && p < high;
            float a = (float)((float)(low - p) / d), b = (float)((float)(high - p) / d);
            if (a > b)
            {
                float swap = a;
                a = b;
                b = swap;
            }
            if (a > enter)
                enter = a;
            if (b < leave)
                leave = b;
            return enter < leave;
        }

        // ---- The walkers' lattice ----------------------------------------------------------------------------------

        // The lattice node nearest a floor point - the cell corner it rounds to - or -1 off the lattice. One body, never
        // inlined: it is where a float becomes a node for every field query, in the scene and the simulation alike
        // (ArenaFloor.FloorDistanceSquared's lesson, docs/21).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public int NodeOf(float x, float y)
        {
            int i = (int)Math.Floor(x - OriginX + .5f), j = (int)Math.Floor(y - OriginY + .5f);
            if (i < 0 || j < 0 || i > Columns || j > Rows)
                return -1;
            return j * NodeColumns + i;
        }

        // The clear node a walker at the point steps from: the node it rounds to, else the nearest clear corner of the cell
        // it stands in (a hero landing off the lattice's boxes); -1 when none is.
        public int EntryNode(float x, float y)
        {
            int node = NodeOf(x, y);
            if (node >= 0 && _clear[node])
                return node;
            float gx = x - OriginX, gy = y - OriginY;
            int i0 = (int)Math.Floor(gx), j0 = (int)Math.Floor(gy);
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int corner = 0; corner < 4; corner++)
            {
                int i = i0 + (corner & 1), j = j0 + (corner >> 1);
                if (i < 0 || j < 0 || i > Columns || j > Rows)
                    continue;
                int candidate = j * NodeColumns + i;
                if (!_clear[candidate])
                    continue;
                float distance = (i - gx) * (i - gx) + (j - gy) * (j - gy);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
            return best;
        }

        public float NodeX(int node) => node % NodeColumns + OriginX;
        public float NodeY(int node) => node / NodeColumns + OriginY;
        public bool Clear(int node) => node >= 0 && node < NodeCount && _clear[node];
        // The directions a walker may take from the node, a bit each in DirectionX's order.
        public int Moves(int node) => node >= 0 && node < NodeCount ? _moves[node] : 0;
        // The node a direction leads to from a node.
        public int Step(int node, int direction) => node + _step[direction];
        public static int StepCost(int direction) => direction < 4 ? OpenMapField.Unit : OpenMapField.DiagonalUnit;

        // ---- Packs -------------------------------------------------------------------------------------------------

        // FoundryMap.PlacePack on the open map: each slot on a ring 3.5-12 units out, on the floor with the margin, in
        // sight of the point it is placed round (on its surface, not across a ledge) and a separation clear of the slots
        // before it. Where the ring holds no such spot for a slot - the point stands in a pocket walled closer than 3.5
        // units in every straight line - the slot is drawn in toward the point (DrawnIn), so a wave never fails to enter;
        // a wave the ring holds is laid out exactly as it always was.
        public void PlacePack(int ordinal, int count, float hx, float hy, float separation, EntryPlacement[] output)
        {
            if (output == null || count < 0 || count > output.Length)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (float.IsNaN(hx) || float.IsInfinity(hx) || float.IsNaN(hy) || float.IsInfinity(hy))
                throw new ArgumentOutOfRangeException(nameof(hx));
            if (float.IsNaN(separation) || float.IsInfinity(separation) || separation < 0f)
                throw new ArgumentOutOfRangeException(nameof(separation));
            for (int slot = 0; slot < count; slot++)
            {
                bool found = false;
                for (float radius = 3.5f; radius <= 12 && !found; radius += .75f)
                    for (int k = 0; k < 64 && !found; k++)
                    {
                        double angle = (k + (ordinal + slot) * 17) * Math.PI / 32;
                        float x = hx + (float)Math.Cos(angle) * radius, y = hy + (float)Math.Sin(angle) * radius;
                        if (!Contains(x, y, HeroMotion.EdgeMargin + .02f) || !Segment(hx, hy, x, y, HeroMotion.EdgeMargin))
                            continue;
                        bool clear = true;
                        for (int j = 0; j < slot; j++)
                            if (ArenaFloor.FloorDistanceSquared(x, y, output[j].X, output[j].Y) < separation * separation)
                            {
                                clear = false;
                                break;
                            }
                        if (!clear)
                            continue;
                        output[slot] = new EntryPlacement(EntrySides.SideOf(ordinal, slot), 0, x, y);
                        found = true;
                    }
                if (!found)
                    output[slot] = DrawnIn(ordinal, slot, hx, hy, separation, output);
            }
        }

        // The rings DrawnIn reads, by index: the ring's own twelve, 3.5-11.75 units out (PlacePack's), then four drawn in,
        // 2.75, 2, 1.25 and 0.5 (every one a multiple of a quarter, so exact as a float).
        private const int PackRingRadii = 12;
        private const int PackRadii = 16;

        private static float PackRadius(int index) =>
            index < PackRingRadii ? 3.5f + .75f * index : 2.75f - .75f * (index - PackRingRadii);

        // PlacePack's slot where the ring holds no spot for it: the point stands in a pocket - the Ashen Observatory's
        // beside its west stairway, between the map's west edge, the Forge's hearth to the north, the stair's post to the
        // east and the basin's ledge to the south, where every straight line is walled within 3.5 units. The slot is drawn
        // in toward the point, as EntrySides.Place draws a wave in on a platform too small for it, and keeps the ring's
        // other rules: on the floor with a spawn's margin, in sight of the point. In order: the four nearer rings, nearest
        // the ring first, a separation clear of the slots before it; else the spot of all sixteen rings in sight farthest
        // from the slots before it (the bodies apart as far as the ground lets them); else - nothing in sight holds a
        // spawn's margin, which no walker's point the lattice reaches meets - the point itself. Each spot is the ring's
        // turn (ordinal and slot) as PlacePack's, every float operation cast to float so the scene's Mono lays it as the
        // simulation does.
        private EntryPlacement DrawnIn(int ordinal, int slot, float hx, float hy, float separation, EntryPlacement[] output)
        {
            EntrySide side = EntrySides.SideOf(ordinal, slot);
            float apart = (float)(separation * separation);
            for (int r = PackRingRadii; r < PackRadii; r++)
                for (int k = 0; k < 64; k++)
                    if (PackSpot(ordinal, slot, k, PackRadius(r), hx, hy, out float x, out float y) &&
                        !(NearestSquared(x, y, slot, output) < apart))
                        return new EntryPlacement(side, 0, x, y);
            bool any = false;
            float bestX = hx, bestY = hy, best = 0f;
            for (int r = 0; r < PackRadii; r++)
                for (int k = 0; k < 64; k++)
                {
                    if (!PackSpot(ordinal, slot, k, PackRadius(r), hx, hy, out float x, out float y))
                        continue;
                    float nearest = NearestSquared(x, y, slot, output);
                    if (any && !(nearest > best))
                        continue;
                    any = true;
                    best = nearest;
                    bestX = x;
                    bestY = y;
                }
            return new EntryPlacement(side, 0, bestX, bestY);
        }

        // The spot k of a slot's ring of this radius, turned as PlacePack turns it (ordinal and slot); true where it stands
        // on the floor with a spawn's margin and in sight of the point. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool PackSpot(int ordinal, int slot, int k, float radius, float hx, float hy, out float x, out float y)
        {
            double angle = (k + (ordinal + slot) * 17) * Math.PI / 32;
            x = (float)(hx + (float)((float)Math.Cos(angle) * radius));
            y = (float)(hy + (float)((float)Math.Sin(angle) * radius));
            return Contains(x, y, HeroMotion.EdgeMargin + .02f) && Segment(hx, hy, x, y, HeroMotion.EdgeMargin);
        }

        // The squared floor distance from (x, y) to the nearest of the first count placements; infinity for none.
        private static float NearestSquared(float x, float y, int count, EntryPlacement[] output)
        {
            float nearest = float.PositiveInfinity;
            for (int j = 0; j < count; j++)
            {
                float d = ArenaFloor.FloorDistanceSquared(x, y, output[j].X, output[j].Y);
                if (d < nearest)
                    nearest = d;
            }
            return nearest;
        }

        // ---- Sites -------------------------------------------------------------------------------------------------

        public int SiteIndex(OpenMapSiteKind kind, int ordinal)
        {
            for (int i = 0; i < _sites.Length; i++)
                if (_sites[i].Kind == kind && _sites[i].Ordinal == ordinal)
                    return i;
            return -1;
        }

        public int SiteCount(OpenMapSiteKind kind)
        {
            int count = 0;
            foreach (OpenMapSite site in _sites)
                if (site.Kind == kind)
                    count++;
            return count;
        }

        // ---- Inside ------------------------------------------------------------------------------------------------

        private static void CheckCell(byte cell, int index)
        {
            OpenMapCell kind = KindOf(cell);
            if (kind > OpenMapCell.Ramp)
                throw new ArgumentException("Cell " + index + " has no kind " + (int)kind + ".");
            if (LevelOf(cell) > MaxLevel)
                throw new ArgumentException("Cell " + index + " stands above level " + MaxLevel + ".");
            if ((IsLip(cell) || IsMouth(cell)) && kind != OpenMapCell.Floor)
                throw new ArgumentException("Cell " + index + ": only a floor carries a lip or a mouth.");
            if (kind == OpenMapCell.Ramp && LevelOf(cell) < 1)
                throw new ArgumentException("Cell " + index + ": a ramp rises from the level below its own.");
        }

        // Groups side-by-side ramp cells of one level into the ramps they form; returns the count. A ramp's run is its
        // group's rows: its height climbs one level from the south edge of the lowest row to the north edge of the highest.
        internal static int GroupRamps(byte[] cells, int columns, int rows, int[] group)
        {
            for (int i = 0; i < group.Length; i++)
                group[i] = -1;
            var stack = new Stack<int>();
            int count = 0;
            for (int start = 0; start < cells.Length; start++)
            {
                if (KindOf(cells[start]) != OpenMapCell.Ramp || group[start] >= 0)
                    continue;
                int level = LevelOf(cells[start]);
                group[start] = count;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    int i = stack.Pop();
                    int column = i % columns, row = i / columns;
                    for (int d = 0; d < 4; d++)
                    {
                        int c = column + DirectionX[d], r = row + DirectionY[d];
                        if (c < 0 || r < 0 || c >= columns || r >= rows)
                            continue;
                        int j = r * columns + c;
                        if (group[j] >= 0 || KindOf(cells[j]) != OpenMapCell.Ramp || LevelOf(cells[j]) != level)
                            continue;
                        group[j] = count;
                        stack.Push(j);
                    }
                }
                count++;
            }
            return count;
        }

        private float RampHeight(int i, float gy)
        {
            int g = _rampGroup[i];
            float along = (gy - _groupSouth[g]) * _groupRise[g];
            if (along < 0f)
                along = 0f;
            else if (along > 1f)
                along = 1f;
            return LevelOf(_cells[i]) - 1 + along;
        }

        // The ground's height along a cell's south or north edge (a ramp's at that edge's row line).
        private float EdgeHeight(int i, bool north)
        {
            if (KindOf(_cells[i]) != OpenMapCell.Ramp)
                return LevelOf(_cells[i]);
            int row = i / Columns;
            return RampHeight(i, north ? row + 1 : row);
        }

        // An east-west edge: the height is the same all along it - two floors at one level, or two cells of one ramp.
        private bool LinkedAcross(int west, int east)
        {
            byte a = _cells[west], b = _cells[east];
            if (!IsWalkable(b))
                return false;
            OpenMapCell ka = KindOf(a), kb = KindOf(b);
            if (ka == OpenMapCell.Floor && kb == OpenMapCell.Floor)
                return LevelOf(a) == LevelOf(b);
            if (ka == OpenMapCell.Ramp && kb == OpenMapCell.Ramp)
                return _rampGroup[west] == _rampGroup[east];
            return false;
        }

        // A south-north edge: the lower cell's height at its north edge is the upper cell's at its south edge.
        private bool LinkedUp(int south, int north)
        {
            if (!IsWalkable(_cells[north]))
                return false;
            return Math.Abs(EdgeHeight(south, true) - EdgeHeight(north, false)) < EdgeSlack;
        }

        private bool CornerClear(int i, int j)
        {
            int sw = (j - 1) * Columns + (i - 1), se = sw + 1, nw = sw + Columns, ne = nw + 1;
            if (!IsWalkable(_cells[sw]) || !IsWalkable(_cells[se]) || !IsWalkable(_cells[nw]) || !IsWalkable(_cells[ne]))
                return false;
            return (_links[sw] & LinkEast) != 0 && (_links[nw] & LinkEast) != 0 &&
                   (_links[sw] & LinkNorth) != 0 && (_links[se] & LinkNorth) != 0;
        }

        // The walker's square of half-side margin swept from (gx0, gy0) to (gx1, gy1), in grid units. The region is convex,
        // so it touches a run of cells in each row it reaches, and two touched cells side by side always share an edge it
        // crosses: it is valid when every touched cell is walkable and every two touched side by side are linked. A row's
        // run comes from the part of the sweep whose square meets the row. The square is closed: a cell whose boundary it
        // touches is touched, and the map's own edge blocks.
        private bool Swept(float gx0, float gy0, float gx1, float gy1, float margin)
        {
            if (float.IsNaN(margin) || margin < 0f)
                throw new ArgumentOutOfRangeException(nameof(margin));
            if (margin < PointMargin)
                margin = PointMargin;
            float lowY = Math.Min(gy0, gy1) - margin, highY = Math.Max(gy0, gy1) + margin;
            if (!(lowY > 0f) || !(highY < Rows))
                return false;
            int rowLow = (int)Math.Ceiling(lowY) - 1, rowHigh = (int)Math.Floor(highY);
            float dx = gx1 - gx0, dy = gy1 - gy0;
            bool level = Math.Abs(dy) < 1e-9f;
            int previousLow = 0, previousHigh = -1;
            for (int row = rowLow; row <= rowHigh; row++)
            {
                float t0 = 0f, t1 = 1f;
                if (!level)
                {
                    float a = (row - margin - gy0) / dy, b = (row + 1 + margin - gy0) / dy;
                    t0 = Math.Max(0f, Math.Min(a, b));
                    t1 = Math.Min(1f, Math.Max(a, b));
                    // A row the square only grazes, by the last bit of a float: take the whole sweep, conservatively.
                    if (t0 > t1)
                    {
                        t0 = 0f;
                        t1 = 1f;
                    }
                }
                float xa = gx0 + dx * t0, xb = gx0 + dx * t1;
                float lowX = Math.Min(xa, xb) - margin, highX = Math.Max(xa, xb) + margin;
                if (!(lowX > 0f) || !(highX < Columns))
                    return false;
                int low = (int)Math.Ceiling(lowX) - 1, high = (int)Math.Floor(highX);
                int at = row * Columns;
                for (int column = low; column <= high; column++)
                {
                    if (!IsWalkable(_cells[at + column]))
                        return false;
                    if (column < high && (_links[at + column] & LinkEast) == 0)
                        return false;
                }
                if (row > rowLow)
                {
                    int from = Math.Max(low, previousLow), to = Math.Min(high, previousHigh);
                    int below = at - Columns;
                    for (int column = from; column <= to; column++)
                        if ((_links[below + column] & LinkNorth) == 0)
                            return false;
                }
                previousLow = low;
                previousHigh = high;
            }
            return true;
        }

        // The jump's track: the cells its centre line crosses, from the take-off's onward. No wall, nothing off the map,
        // no walkable cell standing above the take-off (a face the hero would fly into); a drop counts only when the line
        // leaves a lip cell across its south edge.
        private bool Track(float gx0, float gy0, float gx1, float gy1, float fromLevel, bool drop)
        {
            int column = (int)Math.Floor(gx0), row = (int)Math.Floor(gy0);
            int endColumn = (int)Math.Floor(gx1), endRow = (int)Math.Floor(gy1);
            float dx = gx1 - gx0, dy = gy1 - gy0;
            int stepX = dx > 0 ? 1 : dx < 0 ? -1 : 0, stepY = dy > 0 ? 1 : dy < 0 ? -1 : 0;
            float tDeltaX = stepX != 0 ? Math.Abs(1f / dx) : float.PositiveInfinity;
            float tDeltaY = stepY != 0 ? Math.Abs(1f / dy) : float.PositiveInfinity;
            float tMaxX = stepX > 0 ? (column + 1 - gx0) / dx : stepX < 0 ? (column - gx0) / dx : float.PositiveInfinity;
            float tMaxY = stepY > 0 ? (row + 1 - gy0) / dy : stepY < 0 ? (row - gy0) / dy : float.PositiveInfinity;
            bool lipCrossed = false;
            bool first = true;
            int guard = 2 * (Columns + Rows) + 4;
            while (guard-- > 0)
            {
                if (!TrackCell(column, row, fromLevel, first))
                    return false;
                first = false;
                // The landing's cell, or the last the line enters before its end (a landing on a cell's edge).
                if ((column == endColumn && row == endRow) || Math.Min(tMaxX, tMaxY) > 1f)
                    return !drop || lipCrossed;
                bool lip = IsLip(Cell(column, row));
                if (Math.Abs(tMaxX - tMaxY) < 1e-6f)
                {
                    // Through a corner: both cells beside it must let the jump by.
                    if (!TrackCell(column + stepX, row, fromLevel, false) || !TrackCell(column, row + stepY, fromLevel, false))
                        return false;
                    if (stepY < 0 && (lip || IsLip(Cell(column + stepX, row))))
                        lipCrossed = true;
                    column += stepX;
                    row += stepY;
                    tMaxX += tDeltaX;
                    tMaxY += tDeltaY;
                }
                else if (tMaxX < tMaxY)
                {
                    column += stepX;
                    tMaxX += tDeltaX;
                }
                else
                {
                    if (stepY < 0 && lip)
                        lipCrossed = true;
                    row += stepY;
                    tMaxY += tDeltaY;
                }
            }
            return false;
        }

        private bool TrackCell(int column, int row, float fromLevel, bool takeOff)
        {
            if (column < 0 || row < 0 || column >= Columns || row >= Rows)
                return false;
            byte cell = _cells[row * Columns + column];
            OpenMapCell kind = KindOf(cell);
            if (kind == OpenMapCell.Solid)
                return false;
            return takeOff || kind == OpenMapCell.Lava || kind == OpenMapCell.Void || LevelOf(cell) <= fromLevel + LevelSlack;
        }

        // A site's stand: its cell's centre when a spawn's margin fits there on the site's level, else the nearest such
        // point within a unit on a tenth-unit grid (nearest first, then south before north, west before east).
        private OpenMapSite StandFor(OpenMapSite site)
        {
            float cx = CentreX(site.Column), cy = CentreY(site.Row);
            if (site.Kind == OpenMapSiteKind.Landmark)
                return site.WithStand(cx, cy);
            if (StandsAt(cx, cy, site.Level))
                return site.WithStand(cx, cy);
            int bestDistance = int.MaxValue;
            float bestX = float.NaN, bestY = float.NaN;
            for (int ky = -10; ky <= 10; ky++)
                for (int kx = -10; kx <= 10; kx++)
                {
                    int distance = kx * kx + ky * ky;
                    if (distance >= bestDistance || distance > 100)
                        continue;
                    float x = cx + kx * .1f, y = cy + ky * .1f;
                    if (!StandsAt(x, y, site.Level))
                        continue;
                    bestDistance = distance;
                    bestX = x;
                    bestY = y;
                }
            return site.WithStand(bestX, bestY);
        }

        private bool StandsAt(float x, float y, int level) =>
            Contains(x, y, SpawnMargin) && Math.Abs(Level(x, y) - level) < LevelSlack;
    }
}
