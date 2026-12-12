using System;
using System.Collections.Generic;

namespace Cryptforge.Art
{
    // The painted stone of an enclosed floor (docs/66's Choir of Gears and Ashen Observatory), planned from the map's cells
    // alone as OpenMapGreybox is, and drawn in its place once the floor has its three textures (PlatformMaterialSet.HallFor):
    // the paving on every walkable cell, masonry on every face that looks at the camera, and the capping stones with their
    // metal rail along every edge of the floor - a wall's top, a terrace's lip. Nothing here is a rule: the walk keeps the
    // cells, and what is drawn over a walkable cell's ground stays within the greybox's own allowance (BlockRaise).
    //
    // Walls. A column's run of solid cells is one wall seen from the south. Its face rises from the floor before it: FullWall
    // high where nothing but stone lies behind (the halls' north walls), lower where somebody could stand there, so the top
    // always ends BlockRaise over the ground behind. A block that stands on the floor (a pillar, the bell's dais, a stair's
    // post, the hearth) stays IslandWall high, its top paved. What is behind the capping stones is ink.
    //
    // Diagonals. The Choir's slanted walls are stairs of whole cells; a solid cell in such a stair draws its floor-side half
    // as floor and its wall along the diagonal, so the eye sees a straight wall. The cell stays solid: the hero stops up to
    // half a cell before it.
    //
    // Under an object with a picture of its own (HallProps: the bell, a pillar, the dome) the solid cells are drawn as floor.
    //
    // Eight meshes in drawing order. On the ground, under whatever the floor's rule paints there (the bell's strips, the ash):
    // Under (ink behind everything, past the screen's reach), Floor, Inlay (the flat metal let into it), Ink (wall tops, and
    // the shade at a wall's foot), Step and
    // Lip (a terrace's masonry and capping stones). Over it: Wall and Trim, the walls and the blocks that stand on the floor.
    // No two of one column's walls overlap, so the order between columns does not matter.
    public sealed class HallSurface
    {
        // What each texture covers, in floor units (the brief's: ArtDirection/2026-12-12/new-floor-surfaces-01/TASK.md).
        public const float FloorTile = 8f;
        public const float WallTile = 4f;
        public const float TrimTile = 4f;
        // The capping stones' drawn depth (one unit of floor), and their rail's share of it.
        public const float TrimDepth = .5f;
        public const float RailShare = .2f;
        // A block against the map's rim of no more cells than this (the Observatory's hearth) stands on the floor as a pillar
        // does, and is no part of the hall's wall.
        private const int BlockCells = 40;
        // Three courses of masonry.
        public const float FullWall = 2.4f;
        public const float IslandWall = .9f;
        // The least of a wall's top that shows behind its face.
        private const float LeastTop = .35f;
        private const float ShadeDepth = .45f;
        private const byte ShadeAlpha = 120;
        // How far the ink reaches past the map: more than half a phone's screen.
        private const float UnderMargin = 24f;
        // Solid stone drawn round the map's rim, so a floor that ends at the rim has a wall there too.
        private const int Rim = 1;
        private const int StepsPerCell = 2;
        private const float RiserShare = .26f;

        public static readonly Rgba InkColour = new Rgba(15, 14, 22);
        private static readonly Rgba White = new Rgba(255, 255, 255);
        // The outer walls' capping stones stand back a little, so the blocks on the floor read first.
        private static readonly Rgba CapTint = White.Scale(.82f);

        private readonly OpenMap _map;
        // For each cell the level of floor it draws as under an object's picture, or -1; null without any.
        private readonly int[] _covered;
        private readonly bool[] _island;
        private readonly Run[] _runAt;

        public OpenMapGreyboxMesh Under { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Floor { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Inlay { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Ink { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Step { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Lip { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Wall { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Trim { get; } = new OpenMapGreyboxMesh();
        public int VertexCount => Under.VertexCount + Floor.VertexCount + Inlay.VertexCount + Ink.VertexCount + Step.VertexCount + Lip.VertexCount + Wall.VertexCount + Trim.VertexCount;

        // A column's run of solid cells. Its foot is the line the floor before it ends on and its back the line the floor
        // behind it begins on, each as grid rows at the column's west and east edge (they differ on a diagonal); both drawn
        // heights NaN where no floor is there.
        private sealed class Run
        {
            public float FootWest, FootEast, BackWest, BackEast;
            public bool HasFoot, HasBack;
            // The drawn y of the wall's top at its foot (the face's upper edge), and of its back edge.
            public float FaceWest, FaceEast, FaceHeight, GroundSouth;
            public float EndWest, EndEast;
            public Rgba Tint;

            // The drawn y of the top at a grid row on the west (or east) edge; false where the wall has neither end.
            public bool TopAt(bool west, float row, out float y)
            {
                float foot = west ? FootWest : FootEast, back = west ? BackWest : BackEast;
                float face = west ? FaceWest : FaceEast, end = west ? EndWest : EndEast;
                y = 0f;
                if (HasFoot && HasBack)
                    y = back > foot ? face + (end - face) * Math.Min(1f, Math.Max(0f, (row - foot) / (back - foot))) : end;
                else if (HasFoot)
                    y = face + (row - foot) * .5f;
                else if (HasBack)
                    y = end - (back - row) * .5f;
                else
                    return false;
                return true;
            }
        }

        private HallSurface(OpenMap map, int[] covered)
        {
            _map = map;
            _covered = covered;
            _island = Islands();
            _runAt = new Run[(map.Columns + 2 * Rim) * (map.Rows + 2 * Rim)];
        }

        // covered: HallProps.CoveredLevels, or null for a floor whose blocks have no pictures.
        public static HallSurface Build(OpenMap map, int[] covered = null)
        {
            if (map == null)
                throw new ArgumentNullException(nameof(map));
            if (covered != null && covered.Length != map.Columns * map.Rows)
                throw new ArgumentException("One level a cell of the map.", nameof(covered));
            var surface = new HallSurface(map, covered);
            surface.PlanUnder();
            surface.PlanFloors();
            surface.PlanWalls();
            surface.PlanSides();
            surface.PlanLedges();
            return surface;
        }

        // ---- Cells -------------------------------------------------------------------------------------------------

        // A cell as it is drawn: the map's, or floor under an object's picture.
        private byte Cell(int c, int r)
        {
            if (_covered == null || c < 0 || r < 0 || c >= _map.Columns || r >= _map.Rows || _covered[r * _map.Columns + c] < 0)
                return _map.Cell(c, r);
            return OpenMap.Pack(OpenMapCell.Floor, _covered[r * _map.Columns + c]);
        }

        private bool Walkable(int c, int r) => OpenMap.IsWalkable(Cell(c, r));
        private bool Solid(int c, int r) => !Walkable(c, r);
        private bool Level(int c, int r) => OpenMap.KindOf(Cell(c, r)) == OpenMapCell.Floor;

        // The ground's height on a walkable cell at a grid row line of it (a ramp's slope).
        private float Ground(int c, int r, float row)
        {
            byte cell = Cell(c, r);
            if (OpenMap.KindOf(cell) == OpenMapCell.Floor)
                return OpenMap.LevelOf(cell) * OpenMap.LevelLift;
            float inside = Math.Min(r + .999f, Math.Max(r + .001f, row));
            return _map.Height(_map.CentreX(c), inside + _map.OriginY);
        }

        // The solid cells that stand on the floor: their cells joined side by side never reach the map's rim, or are few.
        private bool[] Islands()
        {
            int columns = _map.Columns, rows = _map.Rows;
            var seen = new bool[columns * rows];
            var island = new bool[columns * rows];
            var cells = new List<int>();
            for (int first = 0; first < seen.Length; first++)
            {
                cells.Clear();
                bool rim = false;
                void Visit(int c, int r)
                {
                    if (c < 0 || r < 0 || c >= columns || r >= rows)
                    {
                        rim = true;
                        return;
                    }
                    int i = r * columns + c;
                    if (seen[i] || Walkable(c, r))
                        return;
                    seen[i] = true;
                    cells.Add(i);
                }
                if (seen[first] || Walkable(first % columns, first / columns))
                    continue;
                Visit(first % columns, first / columns);
                for (int k = 0; k < cells.Count; k++)
                {
                    int c = cells[k] % columns, r = cells[k] / columns;
                    Visit(c - 1, r);
                    Visit(c + 1, r);
                    Visit(c, r - 1);
                    Visit(c, r + 1);
                }
                if (!rim || cells.Count <= BlockCells)
                    foreach (int i in cells)
                        island[i] = true;
            }
            return island;
        }

        // Whether a solid cell is a step of a slanted wall with the floor on its south or north (dy -1 or 1) and its west or
        // east (dx -1 or 1) side: the stair goes on past both its ends, so a pillar's corner is none.
        public bool IsDiagonal(int c, int r, int dx, int dy) =>
            Solid(c, r) && Level(c, r + dy) && Level(c + dx, r) && Solid(c, r - dy) && Solid(c - dx, r) &&
            Solid(c + dx, r - dy) && Solid(c - dx, r + dy);

        private bool IsDiagonal(int c, int r) =>
            IsDiagonal(c, r, -1, -1) || IsDiagonal(c, r, 1, -1) || IsDiagonal(c, r, -1, 1) || IsDiagonal(c, r, 1, 1);

        private Run RunAt(int c, int r) => c < -Rim || r < -Rim || c >= _map.Columns + Rim || r >= _map.Rows + Rim
            ? null : _runAt[(r + Rim) * (_map.Columns + 2 * Rim) + c + Rim];

        // ---- Floor -------------------------------------------------------------------------------------------------

        // Higher terraces a little lighter, as the greybox shades them.
        private static Rgba FloorTint(int level) => White.Scale(Math.Min(1f, .92f + .04f * level));

        private void PlanUnder()
        {
            float x0 = _map.OriginX - UnderMargin, x1 = _map.OriginX + _map.Columns + UnderMargin;
            float y0 = Drawn(0f, 0f) - UnderMargin, y1 = Drawn(_map.Rows, 0f) + UnderMargin;
            Quad(Under, x0, y0, x1, y0, y1, y1, InkColour, InkColour);
        }

        private void PlanFloors()
        {
            for (int r = 0; r < _map.Rows; r++)
                for (int c = 0; c < _map.Columns; )
                {
                    byte cell = Cell(c, r);
                    OpenMapCell kind = OpenMap.KindOf(cell);
                    if (kind == OpenMapCell.Floor || Solid(c, r) && IsDiagonal(c, r))
                    {
                        int level = FloorLevel(c, r), width = 1;
                        while (c + width < _map.Columns && FloorLevel(c + width, r) == level)
                            width++;
                        float h = level * OpenMap.LevelLift;
                        Paved(c, r, c + width, r + 1, h, h, FloorTint(level));
                        c += width;
                    }
                    else
                    {
                        if (kind == OpenMapCell.Ramp)
                            Steps(c, r);
                        c++;
                    }
                }
        }

        // The level a cell draws as floor, or -1: a slanted wall's cell takes the floor's it stands on.
        private int FloorLevel(int c, int r)
        {
            if (Level(c, r))
                return OpenMap.LevelOf(Cell(c, r));
            if (!Solid(c, r) || !IsDiagonal(c, r))
                return -1;
            for (int dy = -1; dy <= 1; dy += 2)
                if (Level(c, r + dy))
                    return OpenMap.LevelOf(Cell(c, r + dy));
            return -1;
        }

        // The flat metal let into the floor: one texture over the footprint, its top the north.
        public void LayInlay(HallProp inlay)
        {
            float x0 = inlay.X - inlay.Width * .5f, x1 = x0 + inlay.Width, h = inlay.Level * OpenMap.LevelLift;
            float y0 = OpenMapGreybox.DrawnY(inlay.Y - inlay.Depth * .5f, h), y1 = OpenMapGreybox.DrawnY(inlay.Y + inlay.Depth * .5f, h);
            int a = Inlay.Vertex(x0, y0, 0f, 0f, White), b = Inlay.Vertex(x1, y0, 1f, 0f, White);
            int t = Inlay.Vertex(x1, y1, 1f, 1f, White), d = Inlay.Vertex(x0, y1, 0f, 1f, White);
            Inlay.Quad(a, b, t, d);
        }

        private void Steps(int c, int r)
        {
            int level = OpenMap.LevelOf(_map.Cell(c, r));
            Rgba tread = FloorTint(level), riser = tread.Scale(.55f);
            for (int s = 0; s < StepsPerCell; s++)
            {
                float y0 = r + s / (float)StepsPerCell, y1 = r + (s + 1) / (float)StepsPerCell, split = y0 + (y1 - y0) * RiserShare;
                Paved(c, y0, c + 1, split, Ground(c, r, y0), Ground(c, r, split), riser);
                Paved(c, split, c + 1, y1, Ground(c, r, split), Ground(c, r, y1), tread);
            }
        }

        private void Paved(float gx0, float gy0, float gx1, float gy1, float h0, float h1, Rgba colour)
        {
            float y0 = Drawn(gy0, h0), y1 = Drawn(gy1, h1);
            int a = FloorVertex(gx0, gy0, y0, colour), b = FloorVertex(gx1, gy0, y0, colour);
            int t = FloorVertex(gx1, gy1, y1, colour), d = FloorVertex(gx0, gy1, y1, colour);
            Floor.Quad(a, b, t, d);
        }

        private int FloorVertex(float gx, float gy, float y, Rgba colour) =>
            Floor.Vertex(gx + _map.OriginX, y, gx / FloorTile, gy / FloorTile, colour);

        // ---- Walls -------------------------------------------------------------------------------------------------

        private float Drawn(float row, float height) => OpenMapGreybox.DrawnY(row + _map.OriginY, height);

        private void PlanWalls()
        {
            for (int c = -Rim; c < _map.Columns + Rim; c++)
                for (int r = -Rim; r < _map.Rows + Rim; )
                {
                    if (Walkable(c, r))
                    {
                        r++;
                        continue;
                    }
                    int first = r;
                    while (r < _map.Rows + Rim && Solid(c, r))
                        r++;
                    PlanRun(c, first, r);
                }
        }

        private void PlanRun(int c, int first, int end)
        {
            var run = new Run
            {
                HasFoot = first > -Rim, HasBack = end < _map.Rows + Rim,
                FootWest = first, FootEast = first, BackWest = end, BackEast = end
            };
            for (int r = first; r < end; r++)
                _runAt[(r + Rim) * (_map.Columns + 2 * Rim) + c + Rim] = run;
            if (!run.HasFoot && !run.HasBack)
                return;
            if (IsDiagonal(c, first, -1, -1))
                run.FootWest = first + 1;
            else if (IsDiagonal(c, first, 1, -1))
                run.FootEast = first + 1;
            if (IsDiagonal(c, end - 1, -1, 1))
                run.BackWest = end - 1;
            else if (IsDiagonal(c, end - 1, 1, 1))
                run.BackEast = end - 1;

            float south = run.HasFoot ? Ground(c, first - 1, first) : 0f, north = run.HasBack ? Ground(c, end, end) : 0f;
            run.GroundSouth = south;
            if (run.HasBack)
            {
                run.EndWest = Drawn(run.BackWest, north + OpenMapGreybox.BlockRaise);
                run.EndEast = Drawn(run.BackEast, north + OpenMapGreybox.BlockRaise);
            }
            if (run.HasFoot)
            {
                run.FaceHeight = FullWall;
                if (run.HasBack)
                {
                    // Up to the ground behind, and as much more as the wall's thickness hides.
                    float step = Math.Max(0f, north - south);
                    float thick = Math.Min(run.BackWest - run.FootWest, run.BackEast - run.FootEast) * .5f;
                    float most = _island[first * _map.Columns + c] || thick < FullWall + 2f * TrimDepth ? IslandWall : FullWall;
                    run.FaceHeight = step + Math.Min(most, Math.Max(OpenMapGreybox.BlockRaise, thick - LeastTop));
                }
                run.FaceWest = Drawn(run.FootWest, south + run.FaceHeight);
                run.FaceEast = Drawn(run.FootEast, south + run.FaceHeight);
            }
            Rgba tint = White;
            if (run.HasFoot && run.HasBack && _island[first * _map.Columns + c])
                Plinth(c, run);
            else
            {
                Top(c, run);
                tint = CapTint;
            }
            run.Tint = tint;
            if (run.HasFoot)
            {
                Face(Wall, c, run.FootWest, run.FootEast, south, run.FaceHeight);
                Shade(c, run.FootWest, run.FootEast, south);
            }
            Caps(c, run);
        }

        // The ink over a run: from its face's top (or a cell's depth inside its back edge) to its back edge, or a cell past
        // its foot where there is no back.
        private void Top(int c, Run run)
        {
            float south0 = run.HasFoot ? run.FaceWest : run.EndWest - 1f, south1 = run.HasFoot ? run.FaceEast : run.EndEast - 1f;
            float north0 = run.HasBack ? run.EndWest : run.FaceWest + 1f, north1 = run.HasBack ? run.EndEast : run.FaceEast + 1f;
            float x = c + _map.OriginX;
            Flat(x, south0, x + 1f, south1, north1, north0, InkColour, InkColour);
        }

        // The paved top of a block that stands free on the floor (the bell's dais, a pillar), under its caps.
        private void Plinth(int c, Run run)
        {
            float x = c + _map.OriginX, u0 = c / FloorTile, u1 = (c + 1) / FloorTile;
            Rgba stone = White.Scale(.8f);
            int a = Floor.Vertex(x, run.FaceWest, u0, run.FaceWest * 2f / FloorTile, stone);
            int b = Floor.Vertex(x + 1f, run.FaceEast, u1, run.FaceEast * 2f / FloorTile, stone);
            int t = Floor.Vertex(x + 1f, run.EndEast, u1, run.EndEast * 2f / FloorTile, stone);
            int d = Floor.Vertex(x, run.EndWest, u0, run.EndWest * 2f / FloorTile, stone);
            Floor.Quad(a, b, t, d);
        }

        // A face: masonry whose top course ends at its upper edge, whatever its height.
        private void Face(OpenMapGreyboxMesh mesh, int c, float footWest, float footEast, float ground, float height)
        {
            float x = c + _map.OriginX, u0 = c / WallTile, u1 = (c + 1) / WallTile, v = 1f - height / WallTile;
            Rgba low = White.Scale(.72f);
            int a = mesh.Vertex(x, Drawn(footWest, ground), u0, v, low);
            int b = mesh.Vertex(x + 1f, Drawn(footEast, ground), u1, v, low);
            int t = mesh.Vertex(x + 1f, Drawn(footEast, ground + height), u1, 1f, White);
            int d = mesh.Vertex(x, Drawn(footWest, ground + height), u0, 1f, White);
            mesh.Quad(a, b, t, d);
        }

        // The soft dark a wall's foot lies in.
        private void Shade(int c, float footWest, float footEast, float ground)
        {
            float x = c + _map.OriginX, west = Drawn(footWest, ground), east = Drawn(footEast, ground);
            Flat(x, west - ShadeDepth, x + 1f, east - ShadeDepth, east, west,
                new Rgba(InkColour.R, InkColour.G, InkColour.B, 0), new Rgba(InkColour.R, InkColour.G, InkColour.B, ShadeAlpha));
        }

        private void Flat(float x0, float y0, float x1, float y1, float y2, float y3, Rgba south, Rgba north) =>
            Quad(Ink, x0, y0, x1, y1, y2, y3, south, north);

        private static void Quad(OpenMapGreyboxMesh mesh, float x0, float y0, float x1, float y1, float y2, float y3, Rgba south, Rgba north)
        {
            int a = mesh.Vertex(x0, y0, 0f, 0f, south), b = mesh.Vertex(x1, y1, 0f, 0f, south);
            int t = mesh.Vertex(x1, y2, 0f, 0f, north), d = mesh.Vertex(x0, y3, 0f, 0f, north);
            mesh.Quad(a, b, t, d);
        }

        // ---- Capping stones ----------------------------------------------------------------------------------------

        // Along a run's foot and its back, the rail on the floor's side; a wall too thin for both takes one over its whole top.
        private void Caps(int c, Run run)
        {
            if (IsThin(run))
            {
                Cap(Trim, c, run.FaceWest, run.FaceEast, run.EndWest, run.EndEast, run.Tint);
                return;
            }
            if (run.HasFoot)
                Cap(Trim, c, run.FaceWest, run.FaceEast, run.FaceWest + TrimDepth, run.FaceEast + TrimDepth, run.Tint);
            if (run.HasBack)
                Cap(Trim, c, run.EndWest, run.EndEast, run.EndWest - TrimDepth, run.EndEast - TrimDepth, run.Tint);
        }

        private static bool IsThin(Run run) => run.HasFoot && run.HasBack &&
            Math.Min(run.EndWest - run.FaceWest, run.EndEast - run.FaceEast) < 2f * TrimDepth;

        // A cap from its rail's drawn line to its inner one, up the screen or down it: the rail at its own width, the stones
        // over what is left.
        private void Cap(OpenMapGreyboxMesh mesh, int c, float west, float east, float innerWest, float innerEast, Rgba tint)
        {
            float rail = TrimDepth * RailShare * (innerWest + innerEast > west + east ? 1f : -1f), x = c + _map.OriginX;
            float u0 = c / TrimTile, u1 = (c + 1) / TrimTile;
            Across(mesh, x, west, east, west + rail, east + rail, u0, u1, 0f, RailShare, tint);
            Across(mesh, x, west + rail, east + rail, innerWest, innerEast, u0, u1, RailShare, 1f, tint);
        }

        private static void Across(OpenMapGreyboxMesh mesh, float x, float west0, float east0, float west1, float east1, float u0,
            float u1, float v0, float v1, Rgba tint)
        {
            int a = mesh.Vertex(x, west0, u0, v0, tint), b = mesh.Vertex(x + 1f, east0, u1, v0, tint);
            int t = mesh.Vertex(x + 1f, east1, u1, v1, tint), d = mesh.Vertex(x, west1, u0, v1, tint);
            mesh.Quad(a, b, t, d);
        }

        // The caps up the floor's west and east edges: on the stone beside each walkable cell, the rail on the floor's side.
        private void PlanSides()
        {
            for (int c = 0; c < _map.Columns; c++)
                for (int r = 0; r < _map.Rows; r++)
                {
                    if (Walkable(c, r))
                    {
                        Side(c, r, -1);
                        Side(c, r, 1);
                    }
                    // The hall's own wall goes on behind a block that stands against the map's rim.
                    else if (_island[r * _map.Columns + c] && (c == 0 || c == _map.Columns - 1))
                    {
                        int dx = c == 0 ? -1 : 1;
                        float height = RunAt(c, r).GroundSouth + OpenMapGreybox.BlockRaise;
                        Strip((dx > 0 ? c + 1 : c) + _map.OriginX, dx, Drawn(r, height), Drawn(r + 1, height), CapTint, false);
                    }
                }
        }

        private void Side(int c, int r, int dx)
        {
            int wall = c + dx;
            if (Walkable(wall, r) || IsDiagonal(wall, r))
                return;
            float edge = (dx > 0 ? c + 1 : c) + _map.OriginX;
            Run run = RunAt(wall, r);
            bool west = dx > 0;
            float y0, y1;
            if (run != null && run.HasFoot)
            {
                // Along the wall's own top, from its face's edge.
                run.TopAt(west, r, out y0);
                run.TopAt(west, r + 1, out y1);
                // Its own caps' rails close the ends.
                if (Walkable(wall, r - 1))
                    y0 += TrimDepth * RailShare;
                // Down the wall's side to the low cap of the wall before the floor.
                else if (Solid(c, r - 1))
                    y0 = Math.Min(y0, Drawn(r, Ground(c, r, r) + OpenMapGreybox.BlockRaise) - TrimDepth);
                if (Walkable(wall, r + 1))
                    y1 -= TrimDepth * RailShare;
                else if (!run.HasBack && Solid(c, r + 1))
                    y1 += TrimDepth;
            }
            else
            {
                y0 = Drawn(r, Ground(c, r, r) + OpenMapGreybox.BlockRaise);
                y1 = Drawn(r + 1, Ground(c, r, r + 1) + OpenMapGreybox.BlockRaise);
                // Up over the corner to the cap of the wall the floor ends at, or up a terrace's step.
                Run north = Walkable(c, r + 1) ? null : RunAt(c, r + 1);
                if (north != null && north.HasFoot && Solid(wall, r + 1))
                    y1 = (west ? north.FaceEast : north.FaceWest) + TrimDepth;
                else if (Walkable(c, r + 1))
                    y1 = Math.Max(y1, Drawn(r + 1, Ground(c, r + 1, r + 1) + OpenMapGreybox.BlockRaise));
                // Down over the corner of the wall before the floor.
                if (Solid(c, r - 1) && Solid(wall, r - 1))
                    y0 -= TrimDepth;
            }
            if (!(y1 > y0))
                return;
            Strip(edge, dx, y0, y1, run != null && (run.HasFoot || run.HasBack) ? run.Tint : CapTint, run != null && IsThin(run));
        }

        // A cap up one side of the floor from its edge outward: the rail, and the stones unless the top has its own.
        private void Strip(float edge, int dx, float y0, float y1, Rgba tint, bool railOnly)
        {
            float rail = TrimDepth * RailShare;
            Along(edge, edge + dx * rail, y0, y1, 0f, RailShare, tint);
            if (!railOnly)
                Along(edge + dx * rail, edge + dx * TrimDepth, y0, y1, RailShare, 1f, tint);
        }

        private void Along(float x0, float x1, float y0, float y1, float v0, float v1, Rgba tint)
        {
            float u0 = y0 * 2f / TrimTile, u1 = y1 * 2f / TrimTile;
            int a = Trim.Vertex(x0, y0, u0, v0, tint), b = Trim.Vertex(x1, y0, u0, v1, tint);
            int t = Trim.Vertex(x1, y1, u1, v1, tint), d = Trim.Vertex(x0, y1, u1, v0, tint);
            Trim.Quad(a, b, t, d);
        }

        // ---- Terraces ----------------------------------------------------------------------------------------------

        // Where floor stands over floor: the step's masonry, its shade, and the capping stones along its lip.
        private void PlanLedges()
        {
            for (int c = 0; c < _map.Columns; c++)
                for (int r = 1; r < _map.Rows; r++)
                {
                    if (!Walkable(c, r) || !Walkable(c, r - 1))
                        continue;
                    float upper = Ground(c, r, r), lower = Ground(c, r - 1, r);
                    if (upper - lower < .05f)
                        continue;
                    Face(Step, c, r, r, lower, upper - lower);
                    Shade(c, r, r, lower);
                    float lip = Drawn(r, upper);
                    Cap(Lip, c, lip, lip, lip + TrimDepth, lip + TrimDepth, White);
                }
        }
    }
}
