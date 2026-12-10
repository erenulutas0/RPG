using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // Presentation only, docs/66 M1's Ashen Observatory (development/new-floor.txt "observatory"; AshTideService owns the
    // clock's reading, the drain and the slow), in the greybox's flat style on the open map (OpenMapView), every shape on
    // the floor in its projection at its ground's height (FloorRuleShapes, OpenMap.Height):
    // - the ash: a pale band over every walkable cell from the basin's south wall to the tide's front (AshTideReading.FrontY),
    //   rising and ebbing with it, over the middle terrace's southern band and its stairways too when the last minute's
    //   tide reaches there;
    // - the next tide's stop: a dashed line across the hall where the tide on the floor, or the next one, stops
    //   (AshTideReading.StopY) - pale for a tide's line, ember for the last minute's band, its stretch of the middle terrace
    //   tinted ember while that tide is still to come;
    // - the warning (AshTidePhase.Warning, WarningSeconds before a rise): the ash's edge swelling along the basin's south
    //   wall, and the dashed line beating.
    // docs/71 A2, the Starved Astronomer's called tide (AshTideService.Called): from his call the floor's dashed line gives way
    // to the called line at AstronomerRule.CallLineY, ember and beating through the call's warning, steady while the ash
    // rises and holds; the ash is drawn to the called front over the middle terrace's cells too (the called ash, its own
    // cells from the floor's farthest reach to the line), and after his fall it ebbs back off the floor with the called front.
    // The called line and cells are built as he walks out (AshTideService.CallPrepared), never at the call.
    // Every shape is built once; a frame sets a few colours and scales and, while the front moves, the ash's vertices in
    // place (nothing allocated). Under the open map's view, so it goes dark with the greybox when the floor is left.
    [DefaultExecutionOrder(100)]
    public sealed class AshTideView : MonoBehaviour
    {
        internal const int AshOrder = -15;
        internal const int LineOrder = -14;
        internal const float DashLength = .7f;
        internal const float DashGap = .45f;
        internal const float DashWidth = .14f;
        private static readonly Color AshColour = new Color(.86f, .84f, .8f, .62f);
        private static readonly Color LineColour = new Color(.95f, .93f, .88f, .85f);
        private static readonly Color BandColour = new Color(1f, .5f, .2f, .9f);
        private static readonly Color BandTint = new Color(1f, .45f, .18f, .16f);
        private static readonly Color SwellColour = new Color(.9f, .88f, .84f, .7f);
        // docs/71 A2: the called line's ember (the floor's band line's colour, a little hotter).
        private static readonly Color CalledLineColour = new Color(1f, .42f, .16f, .95f);

        private AshTideService _service;
        private ArenaView _arena;
        private OpenMap _map;
        private AshTide _tide;
        private Transform _holder;
        // The ash's cells: each walkable cell from the basin's south wall to the farthest reach, its west and east, south
        // and north edges and its ground's height; four vertices each, moved as the front moves.
        private float[] _cellX0, _cellX1, _cellY0, _cellY1, _cellH;
        private Vector3[] _ashVertices;
        private MeshRenderer _ash, _lineNormal, _lineBand, _bandTint, _swell;
        private Material _ashMaterial, _lineNormalMaterial, _lineBandMaterial, _bandTintMaterial, _swellMaterial;
        private Mesh _ashMesh, _lineNormalMesh, _lineBandMesh, _bandTintMesh, _swellMesh;
        private float _shownFront = float.NaN;
        private float _warningSeconds;
        // docs/71 A2: the called ash's cells (from the floor's farthest reach to the called line) and the called line, built as
        // the Astronomer walks out.
        private float[] _calledX0, _calledX1, _calledY0, _calledY1, _calledH;
        private Vector3[] _calledVertices;
        private MeshRenderer _calledAsh, _calledLine;
        private Material _calledAshMaterial, _calledLineMaterial;
        private Mesh _calledAshMesh, _calledLineMesh;
        private float _calledShownFront = float.NaN;
        private int _calledCovered;

        // For tests and captures: the ash's front as drawn (the basin's south wall when dry), the cells it covers, whether the
        // tide's line, the band's line and the warning show.
        public float ShownFront { get; private set; }
        public int ShownAshCells { get; private set; }
        public int AshCellCount => _cellH != null ? _cellH.Length : 0;
        public bool IsAshShown => _ash != null && _ash.enabled;
        public bool IsLineShown => _lineNormal != null && _lineNormal.enabled;
        public bool IsBandLineShown => _lineBand != null && _lineBand.enabled;
        public bool IsWarningShown => _swell != null && _swell.enabled;
        // docs/71 A2: whether the called line shows (from the call to his fall), and the called ash's cells covered now.
        public bool IsCalledLineShown => _calledLine != null && _calledLine.enabled;
        public int ShownCalledCells => _calledCovered;

        internal void Initialize(AshTideService service)
        {
            _service = service;
            if (service == null)
                return;
            // docs/71 M3: a placed floor 5's tide binds as its map comes into play; the view is built then, on that map.
            // docs/71 A2: the called line and ash, as the Astronomer walks out.
            service.CallPrepared += BuildCalled;
            if (!service.IsActive)
            {
                service.Bound += Build;
                return;
            }
            Build();
        }

        // Every shape built once, on the tide and under the open map's view in play.
        private void Build()
        {
            if (_holder != null || _service == null || !_service.IsActive)
                return;
            AshTideService service = _service;
            _arena = FindFirstObjectByType<ArenaView>();
            _map = _arena.OpenMap;
            _tide = service.Tide;
            _warningSeconds = Mathf.Max(.01f, _tide.Levers.WarningSeconds);
            Material sprites = SharedSpriteMaterial.For(_arena);
            _holder = new GameObject("Ash Tide (docs/66 M1)").transform;
            _holder.SetParent(_arena.OpenMapView != null ? _arena.OpenMapView.transform : _arena.transform, false);

            _ashMesh = BuildAsh();
            _ash = FloorRuleShapes.Renderer(_holder, "Ash", _ashMesh, sprites, AshOrder, out _ashMaterial);
            _ashMaterial.color = AshColour;
            _bandTintMesh = BuildCells("Ash Band Tint", _tide.BreakY, _tide.BandStopY);
            _bandTint = FloorRuleShapes.Renderer(_holder, "Ash Band Tint", _bandTintMesh, sprites, AshOrder, out _bandTintMaterial);
            _lineNormalMesh = BuildDashes("Ash Line", _tide.NormalStopY);
            _lineNormal = FloorRuleShapes.Renderer(_holder, "Ash Tide Line", _lineNormalMesh, sprites, LineOrder, out _lineNormalMaterial);
            _lineBandMesh = BuildDashes("Ash Band Line", _tide.BandStopY);
            _lineBand = FloorRuleShapes.Renderer(_holder, "Ash Band Line", _lineBandMesh, sprites, LineOrder, out _lineBandMaterial);
            _swellMesh = BuildSwell();
            _swell = FloorRuleShapes.Renderer(_holder, "Ash Swell", _swellMesh, sprites, LineOrder, out _swellMaterial);
            _swell.transform.localPosition = FloorRuleShapes.Drawn(0f, _tide.BasinSouthY, _map.Height(0f, _tide.BasinSouthY + .01f));
            if (service.Called != null)
                BuildCalled();
            Refresh();
        }

        // docs/71 A2: the called line at the called tide's line and the called ash's cells above the floor's farthest reach,
        // built once (the first fight on this map), hidden until the call.
        private void BuildCalled()
        {
            if (_holder == null || _calledLine != null || _service == null || _service.Called == null)
                return;
            Material sprites = SharedSpriteMaterial.For(_arena);
            float line = _service.Called.LineY;
            var x0 = new List<float>();
            var x1 = new List<float>();
            var y0 = new List<float>();
            var y1 = new List<float>();
            var h = new List<float>();
            Cells(_tide.FarthestY, line, x0, x1, y0, y1, h);
            _calledX0 = x0.ToArray();
            _calledX1 = x1.ToArray();
            _calledY0 = y0.ToArray();
            _calledY1 = y1.ToArray();
            _calledH = h.ToArray();
            int cells = _calledH.Length;
            _calledVertices = new Vector3[cells * 4];
            var colours = new Color32[_calledVertices.Length];
            var triangles = new int[cells * 6];
            for (int c = 0; c < cells; c++)
            {
                Vector3 south = FloorRuleShapes.Drawn(_calledX0[c], _calledY0[c], _calledH[c]);
                for (int k = 0; k < 4; k++)
                {
                    _calledVertices[c * 4 + k] = south;
                    colours[c * 4 + k] = new Color32(255, 255, 255, 255);
                }
                Quad(triangles, c);
            }
            _calledAshMesh = FloorRuleShapes.Mesh("Called Ash", _calledVertices, colours, triangles, MapBounds());
            _calledAsh = FloorRuleShapes.Renderer(_holder, "Called Ash", _calledAshMesh, sprites, AshOrder, out _calledAshMaterial);
            _calledAshMaterial.color = AshColour;
            _calledAsh.enabled = false;
            _calledLineMesh = BuildDashes("Called Line", line);
            _calledLine = FloorRuleShapes.Renderer(_holder, "Called Tide Line", _calledLineMesh, sprites, LineOrder, out _calledLineMaterial);
            _calledLineMaterial.color = CalledLineColour;
            _calledLine.enabled = false;
        }

        // The ash's cells (every walkable cell whose row lies between the basin's south wall and the farthest reach), each
        // collapsed to its south edge until the front covers it.
        private Mesh BuildAsh()
        {
            var x0 = new List<float>();
            var x1 = new List<float>();
            var y0 = new List<float>();
            var y1 = new List<float>();
            var h = new List<float>();
            Cells(_tide.BasinSouthY, _tide.FarthestY, x0, x1, y0, y1, h);
            _cellX0 = x0.ToArray();
            _cellX1 = x1.ToArray();
            _cellY0 = y0.ToArray();
            _cellY1 = y1.ToArray();
            _cellH = h.ToArray();
            int cells = _cellH.Length;
            _ashVertices = new Vector3[cells * 4];
            var colours = new Color32[_ashVertices.Length];
            var triangles = new int[cells * 6];
            for (int c = 0; c < cells; c++)
            {
                Vector3 south = FloorRuleShapes.Drawn(_cellX0[c], _cellY0[c], _cellH[c]);
                for (int k = 0; k < 4; k++)
                {
                    _ashVertices[c * 4 + k] = south;
                    colours[c * 4 + k] = new Color32(255, 255, 255, 255);
                }
                Quad(triangles, c);
            }
            return FloorRuleShapes.Mesh("Ash", _ashVertices, colours, triangles, MapBounds());
        }

        // A static mesh of every walkable cell between two floor lines, white (its material tints it).
        private Mesh BuildCells(string name, float fromY, float toY)
        {
            var x0 = new List<float>();
            var x1 = new List<float>();
            var y0 = new List<float>();
            var y1 = new List<float>();
            var h = new List<float>();
            Cells(fromY, toY, x0, x1, y0, y1, h);
            var vertices = new Vector3[h.Count * 4];
            var colours = new Color32[vertices.Length];
            var triangles = new int[h.Count * 6];
            for (int c = 0; c < h.Count; c++)
            {
                vertices[c * 4] = FloorRuleShapes.Drawn(x0[c], y0[c], h[c]);
                vertices[c * 4 + 1] = FloorRuleShapes.Drawn(x1[c], y0[c], h[c]);
                vertices[c * 4 + 2] = FloorRuleShapes.Drawn(x0[c], y1[c], h[c]);
                vertices[c * 4 + 3] = FloorRuleShapes.Drawn(x1[c], y1[c], h[c]);
                for (int k = 0; k < 4; k++)
                    colours[c * 4 + k] = new Color32(255, 255, 255, 255);
                Quad(triangles, c);
            }
            return FloorRuleShapes.Mesh(name, vertices, colours, triangles, MapBounds());
        }

        // Every walkable cell whose row lies between the two floor lines: its edges and its ground's height at its centre.
        private void Cells(float fromY, float toY, List<float> x0, List<float> x1, List<float> y0, List<float> y1, List<float> h)
        {
            int firstRow = Mathf.Max(0, _map.RowOf(fromY)), lastRow = Mathf.Min(_map.Rows - 1, _map.RowOf(toY - .001f));
            for (int row = firstRow; row <= lastRow; row++)
                for (int column = 0; column < _map.Columns; column++)
                {
                    if (!OpenMap.IsWalkable(_map.Cell(column, row)))
                        continue;
                    float cx = _map.CentreX(column), cy = _map.CentreY(row);
                    x0.Add(cx - .5f);
                    x1.Add(cx + .5f);
                    y0.Add(Mathf.Max(cy - .5f, fromY));
                    y1.Add(Mathf.Min(cy + .5f, toY));
                    h.Add(_map.Height(cx, cy));
                }
        }

        private static void Quad(int[] triangles, int cell)
        {
            int a = cell * 4, t = cell * 6;
            triangles[t] = a;
            triangles[t + 1] = a + 2;
            triangles[t + 2] = a + 1;
            triangles[t + 3] = a + 1;
            triangles[t + 4] = a + 2;
            triangles[t + 5] = a + 3;
        }

        // A dashed line across the hall at a floor line, a dash wherever its middle stands on walkable ground, at that
        // ground's height.
        private Mesh BuildDashes(string name, float y)
        {
            var vertices = new List<Vector3>();
            var colours = new List<Color32>();
            var triangles = new List<int>();
            float west = _map.OriginX, east = _map.OriginX + _map.Columns;
            for (float x = west + .2f; x + DashLength <= east - .2f; x += DashLength + DashGap)
            {
                float mid = x + DashLength * .5f;
                if (!_map.Contains(mid, y, 0f))
                    continue;
                float h = _map.Height(mid, y + .01f);
                int a = vertices.Count;
                vertices.Add(FloorRuleShapes.Drawn(x, y - DashWidth * .5f, h));
                vertices.Add(FloorRuleShapes.Drawn(x + DashLength, y - DashWidth * .5f, h));
                vertices.Add(FloorRuleShapes.Drawn(x, y + DashWidth * .5f, h));
                vertices.Add(FloorRuleShapes.Drawn(x + DashLength, y + DashWidth * .5f, h));
                for (int k = 0; k < 4; k++)
                    colours.Add(new Color32(255, 255, 255, 255));
                triangles.Add(a);
                triangles.Add(a + 2);
                triangles.Add(a + 1);
                triangles.Add(a + 1);
                triangles.Add(a + 2);
                triangles.Add(a + 3);
            }
            return FloorRuleShapes.Mesh(name, vertices.ToArray(), colours.ToArray(), triangles.ToArray(), MapBounds());
        }

        // The warning's swell: a strip a unit deep along the basin's south wall, from its local origin, scaled north.
        private Mesh BuildSwell()
        {
            float west = _map.OriginX, east = _map.OriginX + _map.Columns;
            var vertices = new[]
            {
                FloorRuleShapes.Drawn(west, 0f, 0f), FloorRuleShapes.Drawn(east, 0f, 0f),
                FloorRuleShapes.Drawn(west, 1f, 0f), FloorRuleShapes.Drawn(east, 1f, 0f)
            };
            var colours = new[]
            {
                new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255),
                new Color32(255, 255, 255, 40), new Color32(255, 255, 255, 40)
            };
            return FloorRuleShapes.Mesh("Ash Swell", vertices, colours, new[] { 0, 2, 1, 1, 2, 3 },
                new Bounds(Vector3.zero, new Vector3(_map.Columns, 2f, 1f)));
        }

        private Bounds MapBounds()
        {
            Vector3 centre = FloorRuleShapes.Drawn(_map.OriginX + _map.Columns * .5f, _map.OriginY + _map.Rows * .5f, 1f);
            return new Bounds(centre, new Vector3(_map.Columns + 2f, _map.Rows * .5f + 4f, 1f));
        }

        private void LateUpdate() => Refresh();

        // The frame's look (internal for the allocation test).
        internal void Refresh()
        {
            if (_service == null || !_service.IsActive || _holder == null)
                return;
            bool running = enabled && _service.IsRunning;
            AshTideReading reading = _service.Reading;
            float front = running && reading.AshOnFloor ? reading.FrontY : _tide.BasinSouthY;
            // docs/71 A2: the called front where it lies farther north (CalledTide.FrontY's max), through his fall's ebb.
            float called = enabled ? _service.CalledFrontY : float.NaN;
            if (!float.IsNaN(called) && called > front)
                front = called;
            DrawAsh(front);
            DrawCalledAsh(front);
            CalledTidePhase phase = enabled ? _service.CalledPhase : CalledTidePhase.Quiet;
            bool calling = phase == CalledTidePhase.Warning || phase == CalledTidePhase.Rising || phase == CalledTidePhase.Holding;
            float beat = .5f + .5f * Mathf.Sin(Time.unscaledTime * 12f);
            bool warning = running && reading.Phase == AshTidePhase.Warning;
            bool band = reading.ReachesBand;
            // From his call the floor's line jumps to the called line (ember, beating through the call's warning).
            _lineNormal.enabled = running && !band && !calling;
            _lineBand.enabled = running && band && !calling;
            if (_calledLine != null)
            {
                _calledLine.enabled = calling;
                if (calling)
                {
                    Color ember = CalledLineColour;
                    if (phase == CalledTidePhase.Warning)
                        ember.a *= .45f + .55f * beat;
                    _calledLineMaterial.color = ember;
                }
            }
            Color line = band ? BandColour : LineColour;
            if (warning)
                line.a *= .55f + .45f * beat;
            (band ? _lineBandMaterial : _lineNormalMaterial).color = line;
            _bandTint.enabled = running && band && !reading.AshOnFloor && !calling;
            if (_bandTint.enabled)
                _bandTintMaterial.color = new Color(BandTint.r, BandTint.g, BandTint.b, BandTint.a * (warning ? .6f + .8f * beat : 1f));
            warning &= !calling;
            _swell.enabled = warning;
            if (warning)
            {
                float rising = 1f - Mathf.Clamp01(reading.SecondsToRise / _warningSeconds);
                _swell.transform.localScale = new Vector3(1f, .35f + 1.4f * rising * (.75f + .25f * beat), 1f);
                _swellMaterial.color = new Color(SwellColour.r, SwellColour.g, SwellColour.b, SwellColour.a * (.5f + .5f * rising));
            }
        }

        // The ash up to the front: each cell's north edge at the front where it cuts the cell, the cell collapsed to its south
        // edge where the front has not reached it. Only when the front has moved.
        private void DrawAsh(float front)
        {
            ShownFront = front;
            if (front == _shownFront)
            {
                _ash.enabled = ShownAshCells > 0;
                return;
            }
            _shownFront = front;
            int covered = 0;
            for (int c = 0; c < _cellH.Length; c++)
            {
                float top = Mathf.Min(_cellY1[c], front), h = _cellH[c];
                int v = c * 4;
                if (top <= _cellY0[c])
                {
                    Vector3 south = FloorRuleShapes.Drawn(_cellX0[c], _cellY0[c], h);
                    _ashVertices[v] = _ashVertices[v + 1] = _ashVertices[v + 2] = _ashVertices[v + 3] = south;
                    continue;
                }
                _ashVertices[v] = FloorRuleShapes.Drawn(_cellX0[c], _cellY0[c], h);
                _ashVertices[v + 1] = FloorRuleShapes.Drawn(_cellX1[c], _cellY0[c], h);
                _ashVertices[v + 2] = FloorRuleShapes.Drawn(_cellX0[c], top, h);
                _ashVertices[v + 3] = FloorRuleShapes.Drawn(_cellX1[c], top, h);
                covered++;
            }
            ShownAshCells = covered;
            _ashMesh.SetVertices(_ashVertices);
            _ash.enabled = covered > 0;
        }

        // docs/71 A2: the called ash's cells up to the front, as DrawAsh draws the floor's (only when the front has moved).
        private void DrawCalledAsh(float front)
        {
            if (_calledAsh == null)
                return;
            if (front == _calledShownFront)
            {
                _calledAsh.enabled = _calledCovered > 0;
                return;
            }
            _calledShownFront = front;
            int covered = 0;
            for (int c = 0; c < _calledH.Length; c++)
            {
                float top = Mathf.Min(_calledY1[c], front), h = _calledH[c];
                int v = c * 4;
                if (top <= _calledY0[c])
                {
                    Vector3 south = FloorRuleShapes.Drawn(_calledX0[c], _calledY0[c], h);
                    _calledVertices[v] = _calledVertices[v + 1] = _calledVertices[v + 2] = _calledVertices[v + 3] = south;
                    continue;
                }
                _calledVertices[v] = FloorRuleShapes.Drawn(_calledX0[c], _calledY0[c], h);
                _calledVertices[v + 1] = FloorRuleShapes.Drawn(_calledX1[c], _calledY0[c], h);
                _calledVertices[v + 2] = FloorRuleShapes.Drawn(_calledX0[c], top, h);
                _calledVertices[v + 3] = FloorRuleShapes.Drawn(_calledX1[c], top, h);
                covered++;
            }
            _calledCovered = covered;
            _calledAshMesh.SetVertices(_calledVertices);
            _calledAsh.enabled = covered > 0;
        }

        private void OnDestroy()
        {
            if (_service != null)
            {
                _service.Bound -= Build;
                _service.CallPrepared -= BuildCalled;
            }
            Object[] owned = { _ashMesh, _lineNormalMesh, _lineBandMesh, _bandTintMesh, _swellMesh, _ashMaterial,
                _lineNormalMaterial, _lineBandMaterial, _bandTintMaterial, _swellMaterial, _calledAshMesh, _calledLineMesh,
                _calledAshMaterial, _calledLineMaterial };
            foreach (Object o in owned)
                if (o != null)
                    Destroy(o);
        }
    }
}
