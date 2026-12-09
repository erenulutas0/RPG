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

        // For tests and captures: the ash's front as drawn (the basin's south wall when dry), the cells it covers, whether the
        // tide's line, the band's line and the warning show.
        public float ShownFront { get; private set; }
        public int ShownAshCells { get; private set; }
        public int AshCellCount => _cellH != null ? _cellH.Length : 0;
        public bool IsAshShown => _ash != null && _ash.enabled;
        public bool IsLineShown => _lineNormal != null && _lineNormal.enabled;
        public bool IsBandLineShown => _lineBand != null && _lineBand.enabled;
        public bool IsWarningShown => _swell != null && _swell.enabled;

        internal void Initialize(AshTideService service)
        {
            _service = service;
            if (service == null)
                return;
            // docs/71 M3: a placed floor 5's tide binds as its map comes into play; the view is built then, on that map.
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
            Refresh();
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
            DrawAsh(front);
            float beat = .5f + .5f * Mathf.Sin(Time.unscaledTime * 12f);
            bool warning = running && reading.Phase == AshTidePhase.Warning;
            bool band = reading.ReachesBand;
            _lineNormal.enabled = running && !band;
            _lineBand.enabled = running && band;
            Color line = band ? BandColour : LineColour;
            if (warning)
                line.a *= .55f + .45f * beat;
            (band ? _lineBandMaterial : _lineNormalMaterial).color = line;
            _bandTint.enabled = running && band && !reading.AshOnFloor;
            if (_bandTint.enabled)
                _bandTintMaterial.color = new Color(BandTint.r, BandTint.g, BandTint.b, BandTint.a * (warning ? .6f + .8f * beat : 1f));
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

        private void OnDestroy()
        {
            if (_service != null)
                _service.Bound -= Build;
            Object[] owned = { _ashMesh, _lineNormalMesh, _lineBandMesh, _bandTintMesh, _swellMesh, _ashMaterial,
                _lineNormalMaterial, _lineBandMaterial, _bandTintMaterial, _swellMaterial };
            foreach (Object o in owned)
                if (o != null)
                    Destroy(o);
        }
    }
}
