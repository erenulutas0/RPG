using System;
using System.Collections.Generic;

namespace Cryptforge.Art
{
    // One mesh's worth of the open map's greybox, engine-free: positions in the map's drawn plane - a floor point (x, y) on
    // ground of height h draws at (x, y / 2 + h), the projection every actor and FoundrySurface use - texture coordinates,
    // straight colours and triangles. OpenMapView copies it into a Unity Mesh once, as the run starts.
    public sealed class OpenMapGreyboxMesh
    {
        public readonly List<float> X = new List<float>();
        public readonly List<float> Y = new List<float>();
        public readonly List<float> U = new List<float>();
        public readonly List<float> V = new List<float>();
        public readonly List<Rgba> Colours = new List<Rgba>();
        public readonly List<int> Triangles = new List<int>();

        public int VertexCount => X.Count;
        public bool IsEmpty => X.Count == 0;
        // The drawn box round every vertex (infinite while empty).
        public float MinX { get; private set; } = float.PositiveInfinity;
        public float MinY { get; private set; } = float.PositiveInfinity;
        public float MaxX { get; private set; } = float.NegativeInfinity;
        public float MaxY { get; private set; } = float.NegativeInfinity;

        internal int Vertex(float x, float y, float u, float v, Rgba colour)
        {
            X.Add(x);
            Y.Add(y);
            U.Add(u);
            V.Add(v);
            Colours.Add(colour);
            if (x < MinX) MinX = x;
            if (x > MaxX) MaxX = x;
            if (y < MinY) MinY = y;
            if (y > MaxY) MaxY = y;
            return X.Count - 1;
        }

        // Two triangles over the quad a, b, c, d (in order round it).
        internal void Quad(int a, int b, int c, int d)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
            Triangles.Add(a);
            Triangles.Add(c);
            Triangles.Add(d);
        }

        internal void Triangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        // Another mesh's triangles after this one's: drawn after them, as a transparent mesh draws its triangles in order.
        internal void Append(OpenMapGreyboxMesh other)
        {
            int offset = X.Count;
            for (int i = 0; i < other.X.Count; i++)
                Vertex(other.X[i], other.Y[i], other.U[i], other.V[i], other.Colours[i]);
            for (int i = 0; i < other.Triangles.Count; i++)
                Triangles.Add(other.Triangles[i] + offset);
        }
    }

    // A square of ChunkCells x ChunkCells cells (clipped at the map's edges) drawn as its own renderers, so the camera's
    // frustum culls what it does not see: its terrain (floors, ramps, faces, blocks and edges, in the painter's order), its
    // lava (drawn under all terrain, its glow animated by its material) and its markers (over all terrain).
    public sealed class OpenMapGreyboxChunk
    {
        public int Column { get; }
        public int Row { get; }
        public int FirstColumn { get; }
        public int FirstRow { get; }
        public int Columns { get; }
        public int Rows { get; }
        public OpenMapGreyboxMesh Terrain { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Lava { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Markers { get; } = new OpenMapGreyboxMesh();

        internal OpenMapGreyboxChunk(int column, int row, int firstColumn, int firstRow, int columns, int rows)
        {
            Column = column;
            Row = row;
            FirstColumn = firstColumn;
            FirstRow = firstRow;
            Columns = columns;
            Rows = rows;
        }

        public bool Holds(int column, int row) =>
            column >= FirstColumn && column < FirstColumn + Columns && row >= FirstRow && row < FirstRow + Rows;
    }

    // A marker's name for the scene to write beside it (a TextMesh): the owner's label (E, S, A1, C2, X3, W, ?, P, P', H4;
    // T, V, B for the tower's, the crane's and the bellows' bases), the site it names and where it draws.
    public readonly struct OpenMapGreyboxLabel
    {
        public readonly string Text;
        public readonly int Site;
        public readonly OpenMapSiteKind Kind;
        public readonly float X;
        public readonly float Y;

        public OpenMapGreyboxLabel(string text, int site, OpenMapSiteKind kind, float x, float y)
        {
            Text = text;
            Site = site;
            Kind = kind;
            X = x;
            Y = y;
        }
    }

    // docs/65 step B4a's greybox of an open map, planned from its cells alone (OpenMap.Cell) so it is tested without Unity:
    // flat colours, not art. Each level a floor of its own shade at its height (OpenMap.LevelLift a level); a ledge whose
    // high side faces the camera (south) a dark wall face below a lit border - gold, a brighter gold with teeth over a lip
    // the jump drops off, ember where the drop is into lava; ramps as bands of steps rising north; lava sunk LavaDepth
    // under the floor, an ember edge on the ground round it; solid cells as dark blocks BlockRaise above the ground beside
    // them, never more than that above the ground north of them, so a block hides 0.4 of a unit of it, less than a
    // walker's own margin; the map's south rim a face into the void; and a simple mark for each objective, inert. Docs/65
    // 2.2's height
    // rule makes the painter's order a matter of rows: whatever stands further south is nearer the camera, so each chunk's
    // terrain is drawn north first (a surface by its northmost row, an edge on a surface by its southmost, a face by its
    // row), and the chunks themselves draw north first by the camera's sort along +y.
    public sealed class OpenMapGreybox
    {
        public const int ChunkCells = 12;
        // How far the lava lies below the level-0 floor, and how far a block's top stands above the ground beside it.
        public const float LavaDepth = .15f;
        public const float BlockRaise = .2f;
        // The face the map's south rim hangs into the void.
        public const float VoidDrop = 1.4f;
        // A lit border's and an ember edge's width on the floor, in floor units.
        public const float BorderWidth = .14f;
        public const float EmberWidth = .1f;
        // A ramp's steps: so many a cell of its run, each with a darker riser at its foot.
        public const int StepsPerCell = 2;
        public const float RiserShare = .26f;
        // A lip's teeth on its face, one this often, this deep.
        public const float ToothSpacing = .5f;
        public const float ToothDepth = .32f;
        public const int RingSegments = 40;
        // The stair's beacon over it, world units.
        public const float BeaconHeight = 4.5f;
        public const float BeaconWidth = .55f;
        // A flat texture coordinate: the paving tile's plain centre (OpenMapView's tile is uniform there).
        public const float FlatUv = .5f;
        // The lava's texture repeats every 1 / LavaUvScale cells.
        public const float LavaUvScale = .5f;
        private const float Rise = .01f;

        // Higher ground lighter, as the owner's plans shade it.
        public static readonly Rgba[] FloorColours =
        {
            new Rgba(84, 89, 106), new Rgba(113, 117, 134), new Rgba(146, 143, 152), new Rgba(168, 164, 170),
            new Rgba(186, 182, 186), new Rgba(200, 196, 198)
        };
        public static readonly Rgba FaceTop = new Rgba(62, 55, 68);
        public static readonly Rgba FaceBottom = new Rgba(30, 27, 36);
        public static readonly Rgba FaceLavaLit = new Rgba(172, 74, 30);
        public static readonly Rgba FaceVoid = new Rgba(14, 12, 20);
        public static readonly Rgba LedgeBorder = new Rgba(212, 176, 110);
        public static readonly Rgba LipBorder = new Rgba(255, 214, 118);
        public static readonly Rgba EmberBorder = new Rgba(255, 126, 46);
        public static readonly Rgba BlockColour = new Rgba(44, 41, 53);
        public static readonly Rgba BlockFaceTop = new Rgba(36, 33, 44);
        public static readonly Rgba BlockFaceBottom = new Rgba(20, 18, 26);
        public static readonly Rgba LavaColour = new Rgba(255, 152, 62);
        public static readonly Rgba EntryColour = new Rgba(112, 226, 204);
        public static readonly Rgba StairColour = new Rgba(250, 210, 120);
        public static readonly Rgba StairStep = new Rgba(150, 112, 56);
        public static readonly Rgba BeaconColour = new Rgba(255, 224, 150, 130);
        public static readonly Rgba AnvilColour = new Rgba(255, 168, 60);
        public static readonly Rgba AnvilIron = new Rgba(52, 50, 60);
        public static readonly Rgba ChestColour = new Rgba(150, 96, 42);
        public static readonly Rgba ChestBand = new Rgba(240, 196, 96);
        public static readonly Rgba CrateColour = new Rgba(166, 120, 72);
        public static readonly Rgba CrateCross = new Rgba(96, 64, 36);
        public static readonly Rgba WaveColour = new Rgba(214, 64, 64);
        public static readonly Rgba SecretColour = new Rgba(120, 214, 120);
        public static readonly Rgba PadColour = new Rgba(232, 236, 226);
        public static readonly Rgba MouthColour = new Rgba(186, 122, 226);
        public static readonly Rgba MouthDark = new Rgba(24, 16, 34);
        // docs/66 M1's floor sites (OpenMapSites): a hall's district, the Forge, the gate, an altar.
        public static readonly Rgba DistrictColour = new Rgba(232, 128, 96);
        public static readonly Rgba ForgeColour = new Rgba(255, 140, 48);
        public static readonly Rgba GateColour = new Rgba(204, 214, 236);
        public static readonly Rgba AltarColour = new Rgba(196, 140, 255);

        private readonly OpenMap _map;
        private readonly int[] _rampGroup;
        private readonly float[] _rampSouth;
        private readonly float[] _rampRise;
        private readonly float[] _blockTop;
        private readonly OpenMapGreyboxChunk[] _chunks;
        private readonly List<OpenMapGreyboxLabel> _labels = new List<OpenMapGreyboxLabel>();

        public OpenMap Map => _map;
        public int ChunkColumns { get; }
        public int ChunkRows { get; }
        public IReadOnlyList<OpenMapGreyboxChunk> Chunks => _chunks;
        public IReadOnlyList<OpenMapGreyboxLabel> Labels => _labels;

        public int VertexCount
        {
            get
            {
                int count = 0;
                foreach (OpenMapGreyboxChunk chunk in _chunks)
                    count += chunk.Terrain.VertexCount + chunk.Lava.VertexCount + chunk.Markers.VertexCount;
                return count;
            }
        }

        private OpenMapGreybox(OpenMap map)
        {
            _map = map;
            int columns = map.Columns, rows = map.Rows;
            var cells = new byte[columns * rows];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                    cells[r * columns + c] = map.Cell(c, r);
            // The ramps as the map groups them (OpenMap.GroupRamps), their run's south edge and rise a row: OpenMap's own
            // RampHeight, so the drawn slope is the height the actors are lifted by.
            _rampGroup = new int[cells.Length];
            int groups = OpenMap.GroupRamps(cells, columns, rows, _rampGroup);
            _rampSouth = new float[groups];
            _rampRise = new float[groups];
            var north = new int[groups];
            for (int g = 0; g < groups; g++)
            {
                _rampSouth[g] = int.MaxValue;
                north[g] = int.MinValue;
            }
            for (int i = 0; i < cells.Length; i++)
            {
                int g = _rampGroup[i];
                if (g < 0)
                    continue;
                _rampSouth[g] = Math.Min(_rampSouth[g], i / columns);
                north[g] = Math.Max(north[g], i / columns + 1);
            }
            for (int g = 0; g < groups; g++)
                _rampRise[g] = 1f / (north[g] - _rampSouth[g]);
            _blockTop = BlockTops(map);

            ChunkColumns = (columns + ChunkCells - 1) / ChunkCells;
            ChunkRows = (rows + ChunkCells - 1) / ChunkCells;
            _chunks = new OpenMapGreyboxChunk[ChunkColumns * ChunkRows];
            for (int cr = 0; cr < ChunkRows; cr++)
                for (int cc = 0; cc < ChunkColumns; cc++)
                {
                    int firstColumn = cc * ChunkCells, firstRow = cr * ChunkCells;
                    _chunks[cr * ChunkColumns + cc] = new OpenMapGreyboxChunk(cc, cr, firstColumn, firstRow,
                        Math.Min(ChunkCells, columns - firstColumn), Math.Min(ChunkCells, rows - firstRow));
                }
        }

        // The whole map's greybox, planned once a run. Under painted stone (HallSurface) it is only the marks nothing else
        // draws, the Forge's and the gate's, with no letter: the terrain is the stone's, a hall's district is marked by its
        // seal (ExitSealView) and an altar by its own view. Where the floor's objects have their pictures too (HallProps: the
        // forge, the gate), marked is false and nothing is left.
        public static OpenMapGreybox Build(OpenMap map, bool painted = false, bool marked = true)
        {
            if (map == null)
                throw new ArgumentNullException(nameof(map));
            var greybox = new OpenMapGreybox(map);
            if (!painted)
                foreach (OpenMapGreyboxChunk chunk in greybox._chunks)
                {
                    greybox.PlanTerrain(chunk);
                    greybox.PlanLava(chunk);
                }
            if (marked)
                greybox.PlanMarkers(painted);
            return greybox;
        }

        // The chunk holding a cell (null off the map).
        public OpenMapGreyboxChunk ChunkOf(int column, int row)
        {
            if (column < 0 || row < 0 || column >= _map.Columns || row >= _map.Rows)
                return null;
            return _chunks[row / ChunkCells * ChunkColumns + column / ChunkCells];
        }

        // Where a floor point on ground of that height draws (the arena's projection).
        public static float DrawnY(float floorY, float height) => floorY * .5f + height;

        // A solid cell's block top in world units (NaN for any other cell).
        public float BlockTop(int column, int row) =>
            column < 0 || row < 0 || column >= _map.Columns || row >= _map.Rows ? float.NaN : _blockTop[row * _map.Columns + column];

        // The drawn height of a cell's surface at grid row line gy (its south edge gy = row, its north edge row + 1): a
        // floor's level, a ramp's height along its run, the lava's sunk surface, a block's top; NaN for void or off the map.
        public float SurfaceAt(int column, int row, float gy)
        {
            byte cell = _map.Cell(column, row);
            switch (OpenMap.KindOf(cell))
            {
                case OpenMapCell.Floor:
                    return OpenMap.LevelOf(cell) * OpenMap.LevelLift;
                case OpenMapCell.Ramp:
                    return RampHeight(row * _map.Columns + column, OpenMap.LevelOf(cell), gy);
                case OpenMapCell.Lava:
                    return -LavaDepth;
                case OpenMapCell.Solid:
                    return _blockTop[row * _map.Columns + column];
                default:
                    return float.NaN;
            }
        }

        private float RampHeight(int index, int level, float gy)
        {
            int g = _rampGroup[index];
            float along = (gy - _rampSouth[g]) * _rampRise[g];
            if (along < 0f)
                along = 0f;
            else if (along > 1f)
                along = 1f;
            return (level - 1 + along) * OpenMap.LevelLift;
        }

        // ---- Blocks ------------------------------------------------------------------------------------------------

        // Each solid cell's top: BlockRaise above the highest walkable ground round it (a ramp at its upper level); a cell
        // walled in by other solids takes the lowest top beside it, so a wall mass steps down toward low ground; and no top
        // stands more than BlockRaise over the surface directly north of it - ground or another block, across any lava - so
        // no block hides more than 0.4 of a unit of what stands behind it, less than any walker's margin (docs/65 2.2's height
        // rule, for walls).
        private static float[] BlockTops(OpenMap map)
        {
            int columns = map.Columns, rows = map.Rows;
            var top = new float[columns * rows];
            for (int i = 0; i < top.Length; i++)
                top[i] = float.NaN;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    if (OpenMap.KindOf(map.Cell(c, r)) != OpenMapCell.Solid)
                        continue;
                    int highest = -1;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            byte near = map.Cell(c + dx, r + dy);
                            if (OpenMap.IsWalkable(near))
                                highest = Math.Max(highest, OpenMap.LevelOf(near));
                        }
                    if (highest >= 0)
                        top[r * columns + c] = highest * OpenMap.LevelLift + BlockRaise;
                }
            // Inside a wall mass: the lowest known top beside it, until every solid cell has one.
            for (bool changed = true; changed; )
            {
                changed = false;
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < columns; c++)
                    {
                        int i = r * columns + c;
                        if (!float.IsNaN(top[i]) || OpenMap.KindOf(map.Cell(c, r)) != OpenMapCell.Solid)
                            continue;
                        float lowest = float.PositiveInfinity;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nc = c + dx, nr = r + dy;
                                if (nc < 0 || nr < 0 || nc >= columns || nr >= rows)
                                    continue;
                                float near = top[nr * columns + nc];
                                if (!float.IsNaN(near) && near < lowest)
                                    lowest = near;
                            }
                        if (!float.IsInfinity(lowest))
                        {
                            top[i] = lowest;
                            changed = true;
                        }
                    }
            }
            // North first, so a block north of this one has its own top already: over lava the allowance grows half a unit
            // a cell (the lava hides nothing anyone stands on), and the first surface beyond it bounds the top.
            for (int r = rows - 1; r >= 0; r--)
                for (int c = 0; c < columns; c++)
                {
                    int i = r * columns + c;
                    if (OpenMap.KindOf(map.Cell(c, r)) != OpenMapCell.Solid)
                        continue;
                    if (float.IsNaN(top[i]))
                        top[i] = BlockRaise;
                    for (int k = 1; r + k < rows; k++)
                    {
                        byte north = map.Cell(c, r + k);
                        OpenMapCell kind = OpenMap.KindOf(north);
                        if (kind == OpenMapCell.Lava)
                            continue;
                        if (kind == OpenMapCell.Void)
                            break;
                        float ground = kind == OpenMapCell.Solid ? top[(r + k) * columns + c]
                            : kind == OpenMapCell.Ramp ? RampEdge(map, c, r + k)
                            : OpenMap.LevelOf(north) * OpenMap.LevelLift;
                        float bound = ground + BlockRaise + .5f * (k - 1);
                        if (top[i] > bound)
                            top[i] = bound;
                        break;
                    }
                }
            return top;
        }

        // The height of a ramp cell's south edge, as OpenMap lifts it (OpenMap.Height at the edge's row line).
        private static float RampEdge(OpenMap map, int column, int row) => map.Height(map.CentreX(column), row + map.OriginY);

        // ---- Terrain -----------------------------------------------------------------------------------------------

        // A piece of a chunk's terrain and its place in the painter's order: a larger key draws first (north first); on
        // one key, a surface before a face before an edge on a surface.
        private sealed class Piece
        {
            public int Key;
            public int Kind;
            public int Order;
            public readonly OpenMapGreyboxMesh Mesh = new OpenMapGreyboxMesh();
        }

        private const int SurfaceKind = 0, FaceKind = 1, EdgeKind = 2;

        private void PlanTerrain(OpenMapGreyboxChunk chunk)
        {
            var pieces = new List<Piece>();
            PlanFloors(chunk, pieces);
            PlanRamps(chunk, pieces);
            PlanBlocks(chunk, pieces);
            PlanFaces(chunk, pieces);
            PlanEdges(chunk, pieces);
            for (int i = 0; i < pieces.Count; i++)
                pieces[i].Order = i;
            pieces.Sort((a, b) => a.Key != b.Key ? b.Key.CompareTo(a.Key) : a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : a.Order.CompareTo(b.Order));
            foreach (Piece piece in pieces)
                chunk.Terrain.Append(piece.Mesh);
        }

        private static Piece NewPiece(List<Piece> pieces, int key, int kind)
        {
            var piece = new Piece { Key = key, Kind = kind };
            pieces.Add(piece);
            return piece;
        }

        // Floors: one rectangle a run of cells of one level, as large as fits (greedy), paved with the grid tile.
        private void PlanFloors(OpenMapGreyboxChunk chunk, List<Piece> pieces)
        {
            var used = new bool[chunk.Columns * chunk.Rows];
            for (int r = 0; r < chunk.Rows; r++)
                for (int c = 0; c < chunk.Columns; c++)
                {
                    if (used[r * chunk.Columns + c])
                        continue;
                    byte cell = _map.Cell(chunk.FirstColumn + c, chunk.FirstRow + r);
                    if (OpenMap.KindOf(cell) != OpenMapCell.Floor)
                        continue;
                    int level = OpenMap.LevelOf(cell);
                    Grow(chunk, used, c, r, (column, row) =>
                    {
                        byte other = _map.Cell(column, row);
                        return OpenMap.KindOf(other) == OpenMapCell.Floor && OpenMap.LevelOf(other) == level;
                    }, out int width, out int height);
                    int gx0 = chunk.FirstColumn + c, gy0 = chunk.FirstRow + r;
                    Piece piece = NewPiece(pieces, gy0 + height - 1, SurfaceKind);
                    float h = level * OpenMap.LevelLift;
                    PavedQuad(piece.Mesh, gx0, gy0, gx0 + width, gy0 + height, h, h, FloorColours[level]);
                }
        }

        // The largest rectangle from (c, r) - first as far east as the cells match, then as far north as whole rows of that
        // width do - inside the chunk, marked used.
        private static void Grow(OpenMapGreyboxChunk chunk, bool[] used, int c, int r, Func<int, int, bool> matches,
            out int width, out int height)
        {
            width = 0;
            while (c + width < chunk.Columns && !used[r * chunk.Columns + c + width] &&
                   matches(chunk.FirstColumn + c + width, chunk.FirstRow + r))
                width++;
            height = 1;
            for (bool grows = true; grows && r + height < chunk.Rows; )
            {
                for (int k = 0; k < width; k++)
                    if (used[(r + height) * chunk.Columns + c + k] ||
                        !matches(chunk.FirstColumn + c + k, chunk.FirstRow + r + height))
                    {
                        grows = false;
                        break;
                    }
                if (grows)
                    height++;
            }
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    used[(r + y) * chunk.Columns + c + x] = true;
        }

        // Ramps: each row of a ramp's run, across its cells of one group, as StepsPerCell steps - a darker riser at each
        // step's foot, a lighter tread above - rising with the ramp's height.
        private void PlanRamps(OpenMapGreyboxChunk chunk, List<Piece> pieces)
        {
            int columns = _map.Columns;
            for (int r = 0; r < chunk.Rows; r++)
            {
                int gy = chunk.FirstRow + r;
                for (int c = 0; c < chunk.Columns; )
                {
                    int gx = chunk.FirstColumn + c;
                    byte cell = _map.Cell(gx, gy);
                    if (OpenMap.KindOf(cell) != OpenMapCell.Ramp)
                    {
                        c++;
                        continue;
                    }
                    int group = _rampGroup[gy * columns + gx], level = OpenMap.LevelOf(cell);
                    int width = 1;
                    while (c + width < chunk.Columns && OpenMap.KindOf(_map.Cell(gx + width, gy)) == OpenMapCell.Ramp &&
                           _rampGroup[gy * columns + gx + width] == group)
                        width++;
                    Piece piece = NewPiece(pieces, gy, SurfaceKind);
                    Rgba upper = FloorColours[level], lower = FloorColours[level - 1];
                    Rgba tread = lower.Lerp(upper, .55f).Scale(1.08f), riser = lower.Lerp(upper, .5f).Scale(.66f);
                    int index = gy * columns + gx;
                    for (int s = 0; s < StepsPerCell; s++)
                    {
                        float y0 = gy + s / (float)StepsPerCell, y1 = gy + (s + 1) / (float)StepsPerCell;
                        float split = y0 + (y1 - y0) * RiserShare;
                        PavedQuad(piece.Mesh, gx, y0, gx + width, split, RampHeight(index, level, y0), RampHeight(index, level, split), riser);
                        PavedQuad(piece.Mesh, gx, split, gx + width, y1, RampHeight(index, level, split), RampHeight(index, level, y1), tread);
                    }
                    c += width;
                }
            }
        }

        // Blocks: rectangles of solid cells of one top, flat and dark.
        private void PlanBlocks(OpenMapGreyboxChunk chunk, List<Piece> pieces)
        {
            var used = new bool[chunk.Columns * chunk.Rows];
            for (int r = 0; r < chunk.Rows; r++)
                for (int c = 0; c < chunk.Columns; c++)
                {
                    if (used[r * chunk.Columns + c])
                        continue;
                    int gx = chunk.FirstColumn + c, gy = chunk.FirstRow + r;
                    if (OpenMap.KindOf(_map.Cell(gx, gy)) != OpenMapCell.Solid)
                        continue;
                    float top = _blockTop[gy * _map.Columns + gx];
                    Grow(chunk, used, c, r, (column, row) =>
                        OpenMap.KindOf(_map.Cell(column, row)) == OpenMapCell.Solid && _blockTop[row * _map.Columns + column] == top,
                        out int width, out int height);
                    Piece piece = NewPiece(pieces, gy + height - 1, SurfaceKind);
                    FlatQuad(piece.Mesh, gx, gy, gx + width, gy + height, top, top, BlockColour, BlockColour, BlockColour, BlockColour);
                }
        }

        // Faces: wherever a cell's surface stands above the surface south of it, a wall from the lower surface up to it along
        // their shared edge - dark, lit by the lava at its foot over lava, hanging into the void at the map's south rim - and
        // on a lip's face, the teeth of the one-way drop. Runs of one height along a row merge.
        private void PlanFaces(OpenMapGreyboxChunk chunk, List<Piece> pieces)
        {
            for (int r = 0; r < chunk.Rows; r++)
            {
                int gy = chunk.FirstRow + r;
                Piece piece = null;
                int runStart = -1;
                float runTop = 0f, runBottom = 0f;
                Rgba runTopColour = default, runBottomColour = default;
                bool runLip = false;
                for (int c = 0; c <= chunk.Columns; c++)
                {
                    bool face = false;
                    float top = 0f, bottom = 0f;
                    Rgba topColour = default, bottomColour = default;
                    bool lip = false;
                    int gx = chunk.FirstColumn + c;
                    if (c < chunk.Columns && FaceAt(gx, gy, out top, out bottom, out OpenMapCell south))
                    {
                        face = true;
                        byte cell = _map.Cell(gx, gy);
                        bool block = OpenMap.KindOf(cell) == OpenMapCell.Solid;
                        lip = OpenMap.IsLip(cell);
                        topColour = block ? BlockFaceTop : FaceTop;
                        bottomColour = south == OpenMapCell.Lava ? FaceLavaLit
                            : south == OpenMapCell.Void ? FaceVoid
                            : block ? BlockFaceBottom : FaceBottom;
                    }
                    bool continues = face && runStart >= 0 && top == runTop && bottom == runBottom && lip == runLip &&
                                     topColour.Equals(runTopColour) && bottomColour.Equals(runBottomColour);
                    if (runStart >= 0 && !continues)
                    {
                        piece ??= NewPiece(pieces, gy, FaceKind);
                        float x0 = runStart + _map.OriginX, x1 = gx + _map.OriginX;
                        float yTop = DrawnY(gy, runTop), yBottom = DrawnY(gy, runBottom);
                        int a = piece.Mesh.Vertex(x0, yBottom, FlatUv, FlatUv, runBottomColour);
                        int b = piece.Mesh.Vertex(x1, yBottom, FlatUv, FlatUv, runBottomColour);
                        int t = piece.Mesh.Vertex(x1, yTop, FlatUv, FlatUv, runTopColour);
                        int d = piece.Mesh.Vertex(x0, yTop, FlatUv, FlatUv, runTopColour);
                        piece.Mesh.Quad(a, b, t, d);
                        if (runLip)
                            Teeth(piece.Mesh, x0, x1, yTop, Math.Max(yBottom, yTop - ToothDepth));
                        runStart = -1;
                    }
                    if (face && runStart < 0)
                    {
                        runStart = gx;
                        runTop = top;
                        runBottom = bottom;
                        runTopColour = topColour;
                        runBottomColour = bottomColour;
                        runLip = lip;
                    }
                }
            }
        }

        // Whether the cell's south edge stands above the ground south of it, and the face's top and foot there.
        private bool FaceAt(int gx, int gy, out float top, out float bottom, out OpenMapCell south)
        {
            top = bottom = 0f;
            south = OpenMapCell.Void;
            byte cell = _map.Cell(gx, gy);
            OpenMapCell kind = OpenMap.KindOf(cell);
            if (kind == OpenMapCell.Void || kind == OpenMapCell.Lava)
                return false;
            top = SurfaceAt(gx, gy, gy);
            south = OpenMap.KindOf(_map.Cell(gx, gy - 1));
            bottom = south == OpenMapCell.Void ? top - VoidDrop : SurfaceAt(gx, gy - 1, gy);
            return top > bottom + Rise;
        }

        // The one-way drop's teeth: small triangles hanging from the lip's edge down its face.
        private static void Teeth(OpenMapGreyboxMesh mesh, float x0, float x1, float yTop, float yTip)
        {
            int count = Math.Max(1, (int)Math.Round((x1 - x0) / ToothSpacing));
            float step = (x1 - x0) / count;
            for (int i = 0; i < count; i++)
            {
                float left = x0 + i * step + step * .2f, right = x0 + (i + 1) * step - step * .2f;
                int a = mesh.Vertex(left, yTop, FlatUv, FlatUv, LipBorder);
                int b = mesh.Vertex(right, yTop, FlatUv, FlatUv, LipBorder);
                int c = mesh.Vertex((left + right) * .5f, yTip, FlatUv, FlatUv, LipBorder);
                mesh.Triangle(a, b, c);
            }
        }

        // Edges on walkable ground: a lit border along the top of each face (a lip's brighter, an ember one over lava), and
        // an ember edge along every other side of the ground that meets lava. A row's south and north edges merge along
        // the row.
        private void PlanEdges(OpenMapGreyboxChunk chunk, List<Piece> pieces)
        {
            for (int r = 0; r < chunk.Rows; r++)
            {
                int gy = chunk.FirstRow + r;
                Piece piece = null;
                for (int c = 0; c < chunk.Columns; c++)
                {
                    int gx = chunk.FirstColumn + c;
                    byte cell = _map.Cell(gx, gy);
                    if (!OpenMap.IsWalkable(cell))
                        continue;
                    if (FaceAt(gx, gy, out _, out _, out OpenMapCell south))
                    {
                        Rgba colour = OpenMap.IsLip(cell) ? LipBorder : south == OpenMapCell.Lava ? EmberBorder : LedgeBorder;
                        piece ??= NewPiece(pieces, gy, EdgeKind);
                        EdgeStrip(piece.Mesh, gx, gx + 1, gy, gy + BorderWidth, colour);
                    }
                    if (OpenMap.KindOf(_map.Cell(gx, gy + 1)) == OpenMapCell.Lava)
                    {
                        piece ??= NewPiece(pieces, gy, EdgeKind);
                        EdgeStrip(piece.Mesh, gx, gx + 1, gy + 1 - EmberWidth, gy + 1, EmberBorder);
                    }
                    if (OpenMap.KindOf(_map.Cell(gx - 1, gy)) == OpenMapCell.Lava)
                    {
                        piece ??= NewPiece(pieces, gy, EdgeKind);
                        EdgeStrip(piece.Mesh, gx, gx + EmberWidth, gy, gy + 1, EmberBorder);
                    }
                    if (OpenMap.KindOf(_map.Cell(gx + 1, gy)) == OpenMapCell.Lava)
                    {
                        piece ??= NewPiece(pieces, gy, EdgeKind);
                        EdgeStrip(piece.Mesh, gx + 1 - EmberWidth, gx + 1, gy, gy + 1, EmberBorder);
                    }
                }
            }
        }

        // A strip on a walkable cell's surface, grid units, following its height (a ramp's slope).
        private void EdgeStrip(OpenMapGreyboxMesh mesh, float gx0, float gx1, float gy0, float gy1, Rgba colour)
        {
            int column = (int)Math.Floor((gx0 + gx1) * .5f), row = (int)Math.Floor((gy0 + gy1) * .5f);
            float h0 = SurfaceAt(column, row, gy0), h1 = SurfaceAt(column, row, gy1);
            FlatQuad(mesh, gx0, gy0, gx1, gy1, h0, h1, colour, colour, colour, colour);
        }

        // ---- Lava --------------------------------------------------------------------------------------------------

        // The chunk's lava: rectangles of lava cells, sunk LavaDepth, under its own texture (LavaUvScale) and material.
        private void PlanLava(OpenMapGreyboxChunk chunk)
        {
            var used = new bool[chunk.Columns * chunk.Rows];
            for (int r = 0; r < chunk.Rows; r++)
                for (int c = 0; c < chunk.Columns; c++)
                {
                    if (used[r * chunk.Columns + c] ||
                        OpenMap.KindOf(_map.Cell(chunk.FirstColumn + c, chunk.FirstRow + r)) != OpenMapCell.Lava)
                        continue;
                    Grow(chunk, used, c, r, (column, row) => OpenMap.KindOf(_map.Cell(column, row)) == OpenMapCell.Lava,
                        out int width, out int height);
                    float gx0 = chunk.FirstColumn + c, gy0 = chunk.FirstRow + r, gx1 = gx0 + width, gy1 = gy0 + height;
                    OpenMapGreyboxMesh mesh = chunk.Lava;
                    float y0 = DrawnY(gy0, -LavaDepth), y1 = DrawnY(gy1, -LavaDepth);
                    int a = mesh.Vertex(gx0 + _map.OriginX, y0, gx0 * LavaUvScale, gy0 * LavaUvScale, LavaColour);
                    int b = mesh.Vertex(gx1 + _map.OriginX, y0, gx1 * LavaUvScale, gy0 * LavaUvScale, LavaColour);
                    int t = mesh.Vertex(gx1 + _map.OriginX, y1, gx1 * LavaUvScale, gy1 * LavaUvScale, LavaColour);
                    int d = mesh.Vertex(gx0 + _map.OriginX, y1, gx0 * LavaUvScale, gy1 * LavaUvScale, LavaColour);
                    mesh.Quad(a, b, t, d);
                }
        }

        // ---- Markers -----------------------------------------------------------------------------------------------

        // A simple mark for each objective, at its cell's centre on its level, into its chunk's markers, with its label:
        // E the double lane of the entry, S a stepped plate in a ring with a beacon over it, an anvil's capture ring, a
        // chest, a crate, the hall wave's seal, the secret, the pad's ring and chevron with its carry dashed to its landing,
        // an edge mouth's dark opening and chevron in. The Keeper's stops are B4b's; the landmarks are named, not drawn.
        // docs/66 M1's floor sites: a hall's district (D) its reach's ring (FoundryMap.RoomSiteRadius) round a smaller one,
        // the Forge (F) an anvil in that ring, the gate (G) a portcullis in its hold ring (ExitRule.GateRadius), an altar (Y)
        // its ring (AltarRule.Radius) round a diamond.
        private void PlanMarkers(bool painted)
        {
            for (int s = 0; s < _map.Sites.Count; s++)
            {
                OpenMapSite site = _map.Sites[s];
                if (site.Kind == OpenMapSiteKind.KeeperStop ||
                    painted && site.Kind != OpenMapSiteKind.Forge && site.Kind != OpenMapSiteKind.Gate)
                    continue;
                float x = _map.CentreX(site.Column), y = _map.CentreY(site.Row);
                float h = site.Level >= 0 ? site.Level * OpenMap.LevelLift : SurfaceAt(site.Column, site.Row, site.Row + .5f);
                OpenMapGreyboxChunk chunk = ChunkOf(site.Column, site.Row);
                OpenMapGreyboxMesh mesh = chunk.Markers;
                float labelLift = .55f;
                switch (site.Kind)
                {
                    case OpenMapSiteKind.Entry:
                        FloorRect(mesh, x - .42f, y - .8f, x - .26f, y + .8f, h, EntryColour);
                        FloorRect(mesh, x + .26f, y - .8f, x + .42f, y + .8f, h, EntryColour);
                        break;
                    case OpenMapSiteKind.Stair:
                        Ring(mesh, x, y, h, ExitRuleGateRadius, .1f, StairColour);
                        FloorRect(mesh, x - .8f, y - .8f, x + .8f, y + .8f, h, StairColour);
                        for (int step = 0; step < 3; step++)
                        {
                            float sy = y - .8f + .4f * (step + 1);
                            FloorRect(mesh, x - .8f, sy - .06f, x + .8f, sy + .06f, h, StairStep);
                        }
                        Beacon(mesh, x, DrawnY(y, h));
                        labelLift = 1.1f;
                        break;
                    case OpenMapSiteKind.Anvil:
                        Ring(mesh, x, y, h, AnvilRadius, .1f, AnvilColour);
                        FloorRect(mesh, x - .38f, y - .14f, x + .38f, y + .14f, h, AnvilIron);
                        FloorRect(mesh, x - .44f, y + .14f, x + .44f, y + .26f, h, AnvilColour);
                        labelLift = .75f;
                        break;
                    case OpenMapSiteKind.Chest:
                        FloorRect(mesh, x - .45f, y - .32f, x + .45f, y + .32f, h, ChestColour);
                        FloorRect(mesh, x - .45f, y - .05f, x + .45f, y + .05f, h, ChestBand);
                        break;
                    case OpenMapSiteKind.Crate:
                        FloorRect(mesh, x - .34f, y - .34f, x + .34f, y + .34f, h, CrateColour);
                        FloorLine(mesh, x - .3f, y - .3f, x + .3f, y + .3f, .07f, h, CrateCross);
                        FloorLine(mesh, x - .3f, y + .3f, x + .3f, y - .3f, .07f, h, CrateCross);
                        labelLift = .45f;
                        break;
                    case OpenMapSiteKind.HallWave:
                        Ring(mesh, x, y, h, HallWaveRadius, .1f, WaveColour);
                        Ring(mesh, x, y, h, HallWaveRadius * .55f, .07f, WaveColour);
                        break;
                    case OpenMapSiteKind.Secret:
                        FloorDiamond(mesh, x, y, .42f, h, SecretColour);
                        break;
                    case OpenMapSiteKind.Pad:
                        PadMark(mesh, s, x, y, h);
                        break;
                    case OpenMapSiteKind.PadLanding:
                        Ring(mesh, x, y, h, .5f, .07f, PadColour);
                        break;
                    case OpenMapSiteKind.Mouth:
                        MouthMark(mesh, site, x, y, h);
                        break;
                    case OpenMapSiteKind.Landmark:
                        labelLift = 0f;
                        break;
                    case OpenMapSiteKind.HallDistrict:
                        Ring(mesh, x, y, h, HallWaveRadius, .1f, DistrictColour);
                        Ring(mesh, x, y, h, HallWaveRadius * .45f, .07f, DistrictColour);
                        break;
                    case OpenMapSiteKind.Forge:
                        Ring(mesh, x, y, h, HallWaveRadius, .1f, ForgeColour);
                        FloorRect(mesh, x - .38f, y - .14f, x + .38f, y + .14f, h, AnvilIron);
                        FloorRect(mesh, x - .44f, y + .14f, x + .44f, y + .26f, h, ForgeColour);
                        labelLift = .75f;
                        break;
                    case OpenMapSiteKind.Gate:
                        Ring(mesh, x, y, h, ExitRuleGateRadius, .1f, GateColour);
                        for (int bar = -2; bar <= 2; bar++)
                            FloorRect(mesh, x + bar * .22f - .04f, y - .5f, x + bar * .22f + .04f, y + .5f, h, GateColour);
                        FloorRect(mesh, x - .55f, y + .44f, x + .55f, y + .56f, h, GateColour);
                        labelLift = .85f;
                        break;
                    case OpenMapSiteKind.Altar:
                        Ring(mesh, x, y, h, AltarRadius, .08f, AltarColour);
                        FloorDiamond(mesh, x, y, .28f, h, AltarColour);
                        break;
                }
                if (!painted)
                    _labels.Add(new OpenMapGreyboxLabel(LabelOf(site), s, site.Kind, x, DrawnY(y, h) + labelLift));
            }
        }

        // The stair's hold ring (ExitRule.GateRadius, which OutworksRule.StairRadius is), the anvil's capture ring
        // (OutworksRule.AnvilRadius) and the hall wave's seal (FoundryMap.RoomSiteRadius), as the court's P0a marks them.
        private const float ExitRuleGateRadius = 1.3f;
        private const float AnvilRadius = 2.2f;
        private const float HallWaveRadius = 1.6f;
        // docs/66 M1: an altar's ring (AltarRule.Radius).
        private const float AltarRadius = 1.2f;

        public static string LabelOf(OpenMapSite site)
        {
            switch (site.Kind)
            {
                case OpenMapSiteKind.Entry: return "E";
                case OpenMapSiteKind.Stair: return "S";
                case OpenMapSiteKind.Anvil: return "A" + site.Ordinal;
                case OpenMapSiteKind.Chest: return "C" + site.Ordinal;
                case OpenMapSiteKind.Crate: return "X" + site.Ordinal;
                case OpenMapSiteKind.HallWave: return "W";
                case OpenMapSiteKind.Secret: return "?";
                case OpenMapSiteKind.Pad: return "P";
                case OpenMapSiteKind.PadLanding: return "P'";
                case OpenMapSiteKind.Mouth: return "H" + site.Ordinal;
                case OpenMapSiteKind.KeeperStop: return "K" + site.Ordinal;
                case OpenMapSiteKind.Landmark: return site.Ordinal >= 1 && site.Ordinal <= 3 ? "TVB".Substring(site.Ordinal - 1, 1) : "#";
                // docs/66 M0's floor sites (OpenMapSites), drawn since M1 (PlanMarkers).
                case OpenMapSiteKind.HallDistrict: return "D" + site.Ordinal;
                case OpenMapSiteKind.Forge: return "F";
                case OpenMapSiteKind.Gate: return "G";
                case OpenMapSiteKind.Altar: return "Y" + site.Ordinal;
                default: return "?";
            }
        }

        private void PadMark(OpenMapGreyboxMesh mesh, int site, float x, float y, float h)
        {
            Ring(mesh, x, y, h, .7f, .08f, PadColour);
            foreach (OpenMapPad pad in _map.Pads)
            {
                if (pad.Launch != site)
                    continue;
                float dx = pad.DirectionX, dy = pad.DirectionY;
                float sideX = -dy, sideY = dx;
                // The chevron, pointing along the carry.
                FloorLine(mesh, x - dx * .12f + sideX * .3f, y - dy * .12f + sideY * .3f, x + dx * .34f, y + dy * .34f, .08f, h, PadColour);
                FloorLine(mesh, x - dx * .12f - sideX * .3f, y - dy * .12f - sideY * .3f, x + dx * .34f, y + dy * .34f, .08f, h, PadColour);
                // The carry, dashed from the pad's ring to its landing's.
                OpenMapSite landing = _map.Sites[pad.Landing];
                float tx = _map.CentreX(landing.Column), ty = _map.CentreY(landing.Row);
                float length = (float)Math.Sqrt((tx - x) * (tx - x) + (ty - y) * (ty - y));
                for (float along = .9f; along + .3f < length - .6f; along += .6f)
                    FloorLine(mesh, x + dx * along, y + dy * along, x + dx * (along + .3f), y + dy * (along + .3f), .06f, h, PadColour);
            }
        }

        // An edge mouth: a dark opening on the map's edge and a chevron pointing in, toward the map's middle column.
        private void MouthMark(OpenMapGreyboxMesh mesh, OpenMapSite site, float x, float y, float h)
        {
            float inward = site.Column < _map.Columns / 2 ? 1f : -1f;
            float edge = inward > 0f ? x - .5f : x + .5f;
            FloorRect(mesh, Math.Min(edge, edge + inward * .22f), y - .5f, Math.Max(edge, edge + inward * .22f), y + .5f, h, MouthDark);
            FloorLine(mesh, x - inward * .2f, y + .32f, x + inward * .22f, y, .08f, h, MouthColour);
            FloorLine(mesh, x - inward * .2f, y - .32f, x + inward * .22f, y, .08f, h, MouthColour);
        }

        // The stair's beacon: a column of light rising from its plate, fading as it rises.
        private static void Beacon(OpenMapGreyboxMesh mesh, float x, float baseY)
        {
            Rgba top = BeaconColour.WithAlpha(0);
            int a = mesh.Vertex(x - BeaconWidth * .5f, baseY, FlatUv, FlatUv, BeaconColour);
            int b = mesh.Vertex(x + BeaconWidth * .5f, baseY, FlatUv, FlatUv, BeaconColour);
            int c = mesh.Vertex(x + BeaconWidth * .3f, baseY + BeaconHeight, FlatUv, FlatUv, top);
            int d = mesh.Vertex(x - BeaconWidth * .3f, baseY + BeaconHeight, FlatUv, FlatUv, top);
            mesh.Quad(a, b, c, d);
        }

        // ---- Shapes on the floor (floor units, drawn on ground of height h) ------------------------------------------

        private void PavedQuad(OpenMapGreyboxMesh mesh, float gx0, float gy0, float gx1, float gy1, float h0, float h1, Rgba colour)
        {
            float x0 = gx0 + _map.OriginX, x1 = gx1 + _map.OriginX;
            float y0 = DrawnY(gy0 + _map.OriginY, h0), y1 = DrawnY(gy1 + _map.OriginY, h1);
            int a = mesh.Vertex(x0, y0, gx0, gy0, colour);
            int b = mesh.Vertex(x1, y0, gx1, gy0, colour);
            int c = mesh.Vertex(x1, y1, gx1, gy1, colour);
            int d = mesh.Vertex(x0, y1, gx0, gy1, colour);
            mesh.Quad(a, b, c, d);
        }

        private void FlatQuad(OpenMapGreyboxMesh mesh, float gx0, float gy0, float gx1, float gy1, float h0, float h1,
            Rgba southWest, Rgba southEast, Rgba northEast, Rgba northWest)
        {
            float x0 = gx0 + _map.OriginX, x1 = gx1 + _map.OriginX;
            float y0 = DrawnY(gy0 + _map.OriginY, h0), y1 = DrawnY(gy1 + _map.OriginY, h1);
            int a = mesh.Vertex(x0, y0, FlatUv, FlatUv, southWest);
            int b = mesh.Vertex(x1, y0, FlatUv, FlatUv, southEast);
            int c = mesh.Vertex(x1, y1, FlatUv, FlatUv, northEast);
            int d = mesh.Vertex(x0, y1, FlatUv, FlatUv, northWest);
            mesh.Quad(a, b, c, d);
        }

        // An axis-aligned rectangle on the floor, floor coordinates.
        private static void FloorRect(OpenMapGreyboxMesh mesh, float x0, float y0, float x1, float y1, float h, Rgba colour)
        {
            int a = mesh.Vertex(x0, DrawnY(y0, h), FlatUv, FlatUv, colour);
            int b = mesh.Vertex(x1, DrawnY(y0, h), FlatUv, FlatUv, colour);
            int c = mesh.Vertex(x1, DrawnY(y1, h), FlatUv, FlatUv, colour);
            int d = mesh.Vertex(x0, DrawnY(y1, h), FlatUv, FlatUv, colour);
            mesh.Quad(a, b, c, d);
        }

        // A line of the given width on the floor between two floor points.
        private static void FloorLine(OpenMapGreyboxMesh mesh, float x0, float y0, float x1, float y1, float width, float h, Rgba colour)
        {
            float dx = x1 - x0, dy = y1 - y0, length = (float)Math.Sqrt(dx * dx + dy * dy);
            if (!(length > 0f))
                return;
            float nx = -dy / length * width * .5f, ny = dx / length * width * .5f;
            int a = mesh.Vertex(x0 + nx, DrawnY(y0 + ny, h), FlatUv, FlatUv, colour);
            int b = mesh.Vertex(x1 + nx, DrawnY(y1 + ny, h), FlatUv, FlatUv, colour);
            int c = mesh.Vertex(x1 - nx, DrawnY(y1 - ny, h), FlatUv, FlatUv, colour);
            int d = mesh.Vertex(x0 - nx, DrawnY(y0 - ny, h), FlatUv, FlatUv, colour);
            mesh.Quad(a, b, c, d);
        }

        private static void FloorDiamond(OpenMapGreyboxMesh mesh, float x, float y, float radius, float h, Rgba colour)
        {
            int a = mesh.Vertex(x, DrawnY(y - radius, h), FlatUv, FlatUv, colour);
            int b = mesh.Vertex(x + radius, DrawnY(y, h), FlatUv, FlatUv, colour);
            int c = mesh.Vertex(x, DrawnY(y + radius, h), FlatUv, FlatUv, colour);
            int d = mesh.Vertex(x - radius, DrawnY(y, h), FlatUv, FlatUv, colour);
            mesh.Quad(a, b, c, d);
        }

        // A ring of the given radius and width on the floor (an ellipse on the screen, half as tall as wide).
        private static void Ring(OpenMapGreyboxMesh mesh, float x, float y, float h, float radius, float width, Rgba colour)
        {
            float inner = radius - width * .5f, outer = radius + width * .5f;
            int first = mesh.VertexCount;
            for (int i = 0; i <= RingSegments; i++)
            {
                double angle = i * 2.0 * Math.PI / RingSegments;
                float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
                mesh.Vertex(x + cos * inner, DrawnY(y + sin * inner, h), FlatUv, FlatUv, colour);
                mesh.Vertex(x + cos * outer, DrawnY(y + sin * outer, h), FlatUv, FlatUv, colour);
            }
            for (int i = 0; i < RingSegments; i++)
            {
                int a = first + i * 2;
                mesh.Quad(a, a + 1, a + 3, a + 2);
            }
        }
    }
}
