using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // Presentation only, docs/71 A2: the Starved Astronomer's lens (WardenSlamService.Lens, LensSweep) on the Observatory's
    // open map while he is fought, in the greybox's flat style and the floor's projection (FloorRuleShapes, OpenMap.Height):
    // - the beam: a strip of his lens's white-gold (#FFE8A3) from where he stands along the beam's unit (AstronomerRule's
    //   table, LensSweep.UnitX / UnitY) to its reach, LensSweep.HalfWidth either side, stopped at the first solid cell along
    //   it (the walls' shadow, OpenMap.SolidBetween: the strike reads the shadow at the hero, this only draws it); lit while
    //   it strikes, a dim ash-grey outline while the lens focuses a sun spot (dark and still);
    // - the dwell, the light resting on the hero: as the hero's dwell grows (WardenSlamService.HeroDwell against
    //   AstronomerRule.DwellSeconds) the beam brightens and widens and a white-gold disc swells under the hero, full the frame
    //   it burns - the beam's "it must rest on you" read;
    // - the warning: a pale wedge of LensSweep.WedgeTenths ahead of the beam in the way it turns next (its fan from the
    //   table's units, no trigonometry), its leading edge a bright line - where the beam will be in about a second;
    // - phase two's flare: a ring flaring round his lens while the beam stands at a full turn (LensSweep.Flaring), the wedge
    //   already pointing the way it will turn back.
    // Every shape is built once, as he is first fought; a frame moves its vertices in place and sets a few colours and scales
    // (nothing allocated). Under the open map's view, so it goes dark with the greybox when the floor is left.
    [DefaultExecutionOrder(100)]
    public sealed class LensSweepView : MonoBehaviour
    {
        // The beam's strip in steps along it (each vertex at its ground's height), the wedge's rays.
        internal const int Steps = 12;
        internal const int WedgeRays = 10;
        // Over the ash (-15, its lines -14) and the floor's rule shapes, under every actor.
        internal const int WedgeOrder = -13;
        internal const int BeamOrder = -12;
        internal const int FocusOrder = -11;
        internal const float EdgeWidth = .12f;
        internal const float FocusRadius = .75f;
        internal const float FlareRadius = 1.1f;
        // How much wider the beam grows and how much brighter as the light rests its dwell on the hero.
        internal const float DwellWiden = .35f;
        // The beam's lit gold, its ember-free burn as it strikes, its dark (focused) ash-grey; the wedge's pale fill and its
        // bright leading edge.
        internal static readonly Color Gold = new Color(1f, .91f, .64f, 1f);
        private static readonly Color Dark = new Color(.5f, .48f, .46f, .35f);
        private static readonly Color WedgeColour = new Color(1f, .95f, .8f, .16f);
        private static readonly Color EdgeColour = new Color(1f, .86f, .5f, .9f);

        private WardenSlamService _service;
        private ArenaView _arena;
        private Transform _holder;
        private Mesh _beamMesh, _wedgeMesh, _edgeMesh, _focusMesh, _flareMesh;
        private MeshRenderer _beam, _wedge, _edge, _focus, _flare;
        private Material _beamMaterial, _wedgeMaterial, _edgeMaterial, _focusMaterial, _flareMaterial;
        private readonly Vector3[] _beamVertices = new Vector3[(Steps + 1) * 2];
        private readonly Vector3[] _wedgeVertices = new Vector3[WedgeRays + 2];
        private readonly Vector3[] _edgeVertices = new Vector3[(Steps + 1) * 2];

        // For tests and captures: whether the beam shows and is lit, the length drawn (short of the reach behind a wall),
        // whether the wedge and its edge show, the dwell drawn on the hero (0-1), whether the flare shows.
        public bool IsBeamShown => _beam != null && _holder.gameObject.activeSelf && _beam.enabled;
        public bool IsBeamLit { get; private set; }
        public float ShownLength { get; private set; }
        public bool IsWedgeShown => _wedge != null && _holder.gameObject.activeSelf && _wedge.enabled;
        public float ShownDwell { get; private set; }
        public bool IsFocusShown => _focus != null && _holder.gameObject.activeSelf && _focus.enabled;
        public bool IsFlareShown => _flare != null && _holder.gameObject.activeSelf && _flare.enabled;

        internal void Initialize(WardenSlamService service) => _service = service;

        private void LateUpdate() => Refresh();

        // The frame's look (internal for the allocation test).
        internal void Refresh()
        {
            LensSweep lens = _service != null ? _service.Lens : null;
            OpenMap map = _service != null ? _service.LensMap : null;
            // Hidden behind the result screen too (docs/71 15.8), as the service withdraws his mark at the run's end.
            if (!enabled || lens == null || map == null || !_service.TurnsLens || _service.RunEnded)
            {
                IsBeamLit = false;
                ShownDwell = 0f;
                if (_holder != null && _holder.gameObject.activeSelf)
                    _holder.gameObject.SetActive(false);
                return;
            }
            if (_holder == null)
                Build();
            if (_holder == null)
                return;
            if (!_holder.gameObject.activeSelf)
                _holder.gameObject.SetActive(true);

            float bx = _service.LensX, by = _service.LensY;
            float ux = lens.UnitX, uy = lens.UnitY;
            float reach = lens.Reach;
            ShownLength = LitLength(map, bx, by, ux, uy, reach);
            bool lit = lens.Lit;
            IsBeamLit = lit;
            float dwell = lit && _service.HeroInLane && !_service.HeroShaded
                ? Mathf.Clamp01(_service.HeroDwell / AstronomerRule.DwellSeconds) : 0f;
            ShownDwell = dwell;
            float half = lens.HalfWidth * (1f + DwellWiden * dwell);
            Strip(_beamVertices, map, bx, by, ux, uy, ShownLength, half);
            _beamMesh.SetVertices(_beamVertices);
            _beam.enabled = true;
            float beat = .5f + .5f * Mathf.Sin(Time.unscaledTime * 14f);
            Color beam = lit ? Gold : Dark;
            if (lit)
                beam.a = lens.Flaring ? .6f + .3f * beat : .5f + .45f * dwell;
            _beamMaterial.color = beam;

            // The wedge: ahead of the beam in the way it turns next (through a flare, the way it will turn back).
            bool wedge = lit;
            _wedge.enabled = _edge.enabled = wedge;
            if (wedge)
            {
                int from = lens.Tenths, span = lens.WedgeTenths * lens.NextDirection;
                float h = map.Height(bx, by);
                _wedgeVertices[0] = FloorRuleShapes.Drawn(bx, by, h);
                for (int k = 0; k <= WedgeRays; k++)
                {
                    int tenths = from + span * k / WedgeRays;
                    float px = bx + AstronomerRule.BeamUnitX(tenths) * reach, py = by + AstronomerRule.BeamUnitY(tenths) * reach;
                    _wedgeVertices[k + 1] = FloorRuleShapes.Drawn(px, py, map.Height(px, py));
                }
                _wedgeMesh.SetVertices(_wedgeVertices);
                Color fill = WedgeColour;
                fill.a *= lens.Flaring ? .8f + .8f * beat : 1f;
                _wedgeMaterial.color = fill;
                int lead = from + span;
                Strip(_edgeVertices, map, bx, by, AstronomerRule.BeamUnitX(lead), AstronomerRule.BeamUnitY(lead), reach, EdgeWidth * .5f);
                _edgeMesh.SetVertices(_edgeVertices);
                Color edge = EdgeColour;
                edge.a *= .7f + .3f * beat;
                _edgeMaterial.color = edge;
            }

            // The light resting on the hero: a disc swelling under it with its dwell.
            Health hero = _service.Hero;
            _focus.enabled = dwell > 0f && hero != null;
            if (_focus.enabled)
            {
                Vector3 p = hero.transform.position;
                float hy = ArenaFloor.FloorY(p.y);
                _focus.transform.localPosition = FloorRuleShapes.Drawn(p.x, hy, map.Height(p.x, hy));
                float scale = FocusRadius * (.45f + .55f * dwell);
                _focus.transform.localScale = new Vector3(scale, scale, 1f);
                Color focus = Gold;
                focus.a = .3f + .6f * dwell;
                _focusMaterial.color = focus;
            }

            // Phase two's flare round his lens.
            _flare.enabled = lens.Flaring;
            if (_flare.enabled)
            {
                _flare.transform.localPosition = FloorRuleShapes.Drawn(bx, by, map.Height(bx, by));
                float progress = lens.FlareProgress;
                float scale = 1f + .6f * progress;
                _flare.transform.localScale = new Vector3(scale, scale, 1f);
                Color flare = Gold;
                flare.a = .95f - .5f * progress;
                _flareMaterial.color = flare;
            }
        }

        // How far along the beam its light reaches before a solid cell stops it (the whole reach with none): the line from his
        // lens tested by OpenMap.SolidBetween, the stop found to a fiftieth of the reach. Presentation: the strike reads the
        // shadow at the walker (LensSweep.Shaded).
        internal static float LitLength(OpenMap map, float bx, float by, float ux, float uy, float reach)
        {
            if (!map.SolidBetween(bx, by, bx + ux * reach, by + uy * reach))
                return reach;
            float clear = 0f, stopped = reach;
            for (int i = 0; i < 6; i++)
            {
                float mid = (clear + stopped) * .5f;
                if (map.SolidBetween(bx, by, bx + ux * mid, by + uy * mid))
                    stopped = mid;
                else
                    clear = mid;
            }
            return clear;
        }

        // A strip along a unit from (x, y), length long and half wide either side, each pair of vertices at its ground's
        // height.
        private static void Strip(Vector3[] vertices, OpenMap map, float x, float y, float ux, float uy, float length, float half)
        {
            float nx = -uy * half, ny = ux * half;
            for (int s = 0; s <= Steps; s++)
            {
                float t = length * s / Steps;
                float cx = x + ux * t, cy = y + uy * t;
                float h = map.Height(cx, cy);
                vertices[s * 2] = FloorRuleShapes.Drawn(cx + nx, cy + ny, h);
                vertices[s * 2 + 1] = FloorRuleShapes.Drawn(cx - nx, cy - ny, h);
            }
        }

        // Every shape once, under the open map's view, as he is first fought.
        private void Build()
        {
            _arena = FindFirstObjectByType<ArenaView>();
            if (_arena == null)
                return;
            Material sprites = SharedSpriteMaterial.For(_arena);
            _holder = new GameObject("Lens Sweep (docs/71 A2)").transform;
            _holder.SetParent(_arena.OpenMapView != null ? _arena.OpenMapView.transform : _arena.transform, false);
            Bounds bounds = new Bounds(Vector3.zero, new Vector3(1000f, 1000f, 1f));

            _beamMesh = FloorRuleShapes.Mesh("Lens Beam", _beamVertices, StripColours(255, 150), StripTriangles(), bounds);
            _beam = FloorRuleShapes.Renderer(_holder, "Lens Beam", _beamMesh, sprites, BeamOrder, out _beamMaterial);
            _edgeMesh = FloorRuleShapes.Mesh("Lens Wedge Edge", _edgeVertices, StripColours(255, 200), StripTriangles(), bounds);
            _edge = FloorRuleShapes.Renderer(_holder, "Lens Wedge Edge", _edgeMesh, sprites, BeamOrder, out _edgeMaterial);

            var wedgeColours = new Color32[_wedgeVertices.Length];
            wedgeColours[0] = new Color32(255, 255, 255, 255);
            for (int k = 1; k < wedgeColours.Length; k++)
                wedgeColours[k] = new Color32(255, 255, 255, 120);
            var wedgeTriangles = new int[WedgeRays * 3];
            for (int k = 0; k < WedgeRays; k++)
            {
                wedgeTriangles[k * 3] = 0;
                wedgeTriangles[k * 3 + 1] = k + 1;
                wedgeTriangles[k * 3 + 2] = k + 2;
            }
            _wedgeMesh = FloorRuleShapes.Mesh("Lens Wedge", _wedgeVertices, wedgeColours, wedgeTriangles, bounds);
            _wedge = FloorRuleShapes.Renderer(_holder, "Lens Wedge", _wedgeMesh, sprites, WedgeOrder, out _wedgeMaterial);

            _focusMesh = FloorRuleShapes.Disc("Lens Focus", 1f, 20, 255, 90);
            _focus = FloorRuleShapes.Renderer(_holder, "Lens Focus", _focusMesh, sprites, FocusOrder, out _focusMaterial);
            _focus.enabled = false;
            _flareMesh = FloorRuleShapes.Ring("Lens Flare", FlareRadius, .16f, 32);
            _flare = FloorRuleShapes.Renderer(_holder, "Lens Flare", _flareMesh, sprites, FocusOrder, out _flareMaterial);
            _flare.enabled = false;
        }

        // A strip's colours: its near pair at near alpha falling to far at the tip.
        private static Color32[] StripColours(byte near, byte far)
        {
            var colours = new Color32[(Steps + 1) * 2];
            for (int s = 0; s <= Steps; s++)
            {
                byte a = (byte)(near + (far - near) * s / Steps);
                colours[s * 2] = colours[s * 2 + 1] = new Color32(255, 255, 255, a);
            }
            return colours;
        }

        private static int[] StripTriangles()
        {
            var triangles = new int[Steps * 6];
            for (int s = 0; s < Steps; s++)
            {
                int a = s * 2, t = s * 6;
                triangles[t] = a;
                triangles[t + 1] = a + 2;
                triangles[t + 2] = a + 1;
                triangles[t + 3] = a + 1;
                triangles[t + 4] = a + 2;
                triangles[t + 5] = a + 3;
            }
            return triangles;
        }

        private void OnDestroy()
        {
            Object[] owned = { _beamMesh, _wedgeMesh, _edgeMesh, _focusMesh, _flareMesh, _beamMaterial, _wedgeMaterial,
                _edgeMaterial, _focusMaterial, _flareMaterial };
            foreach (Object o in owned)
                if (o != null)
                    Destroy(o);
        }
    }
}
