using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // Presentation only, docs/72: what the Bell Thrall and the Lens Stalker draw on the floor, in the floor rules' projection
    // (FloorRuleShapes), under every actor. NewFloorEnemyService steps the clocks; this reads them.
    // - The ring. Through the warning the band the ring will cross, from the Thrall's inner radius to his outer, fills with
    //   the game's "this will hurt" red-orange, its outer edge pulsing; the disc beside him that the ring never touches is
    //   edged in the shelters' indigo. Then the ring runs: a bright band at the front, pale as the great bell's wave.
    // - The spot. A white-gold circle where the hero stood, a disc growing in it to its edge as the burn nears, and a thin
    //   thread of light from the lens to it; a flash as it burns.
    // A floor has one elite post, so there is one of each; a second standing beside him (a development wave) is stepped and
    // hurts as he does, undrawn. Every shape is built once, the first time it is needed; nothing is allocated a frame.
    [DefaultExecutionOrder(100)]
    public sealed class NewFloorEnemyView : MonoBehaviour
    {
        internal const int BandOrder = -13;
        internal const int EdgeOrder = -12;
        internal const int FrontOrder = -11;
        internal const float FrontWidth = .34f;
        internal const float FlashSeconds = .35f;
        // Where the lens hangs over the Stalker's floor point in the focus drawings, seen from the front and from behind (both
        // look left), and the thread's width there.
        internal static readonly Vector2 LensFront = new Vector2(-.44f, .66f);
        internal static readonly Vector2 LensRear = new Vector2(-.42f, 1.27f);
        internal const float ThreadWidth = .07f;
        private static readonly Color Ember = new Color(1f, .32f, .12f, 1f);
        private static readonly Color Safe = new Color(.55f, .5f, 1f, 1f);
        private static readonly Color Sound = new Color(1f, .93f, .74f, 1f);
        private static readonly Color Sun = new Color(1f, .91f, .64f, 1f);
        private static readonly Color SunHot = new Color(1f, .98f, .9f, 1f);

        private NewFloorEnemyService _service;
        private ArenaView _arena;
        private Transform _ring, _spot;
        private MeshRenderer _band, _outer, _inner, _front, _spotEdge, _spotFill, _thread;
        private Material _bandMaterial, _outerMaterial, _innerMaterial, _frontMaterial, _spotEdgeMaterial, _spotFillMaterial,
            _threadMaterial;
        private Mesh _bandMesh, _outerMesh, _innerMesh, _frontMesh, _spotEdgeMesh, _spotFillMesh, _threadMesh;
        private readonly Vector3[] _threadVertices = new Vector3[4];
        private readonly Vector3[] _frontVertices = new Vector3[(FrontSegments + 1) * 2];
        private const int FrontSegments = 72;
        private float _flash;
        private Vector2 _flashAt;

        // For tests and captures: what is on show.
        public bool IsWarningShown => _ring != null && _ring.gameObject.activeSelf && _band.enabled;
        public float ShownFront { get; private set; } = -1f;
        public bool IsSpotShown => _spot != null && _spot.gameObject.activeSelf;
        public float ShownFill { get; private set; }

        internal void Initialize(NewFloorEnemyService service)
        {
            _service = service;
            _arena = FindFirstObjectByType<ArenaView>();
            service.SpotBurnt += OnSpotBurnt;
        }

        private void OnSpotBurnt(LensStalker stalker, float paid)
        {
            _flash = FlashSeconds;
            _flashAt = new Vector2(stalker.Clock.SpotX, stalker.Clock.SpotY);
        }

        private void LateUpdate() => Refresh(Time.deltaTime);

        // The frame's look (internal for the allocation test).
        internal void Refresh(float deltaTime)
        {
            BellThrall thrall = null;
            LensStalker stalker = null;
            bool onFloor = enabled && _service != null && _arena != null && _arena.OpenMap != null && _arena.IsOpenMapShown;
            for (int i = 0; onFloor && i < ActingEnemy.StandingCount; i++)
            {
                ActingEnemy enemy = ActingEnemy.StandingAt(i);
                if (!enemy.IsActing || !enemy.Body.IsAlive)
                    continue;
                if (thrall == null && enemy is BellThrall ringer && ringer.Clock.IsRooted)
                    thrall = ringer;
                else if (stalker == null && enemy is LensStalker hunter && hunter.Clock.IsFocusing)
                    stalker = hunter;
            }
            if (_flash > 0f)
                _flash -= deltaTime;
            DrawRing(thrall);
            DrawSpot(stalker, onFloor);
        }

        private void DrawRing(BellThrall thrall)
        {
            ShownFront = -1f;
            if (thrall == null)
            {
                if (_ring != null && _ring.gameObject.activeSelf)
                    _ring.gameObject.SetActive(false);
                return;
            }
            BellThrallClock clock = thrall.Clock;
            if (_ring == null)
                BuildRing(clock.Levers);
            if (!_ring.gameObject.activeSelf)
                _ring.gameObject.SetActive(true);
            _ring.localPosition = Ground(thrall.transform.position.x, ArenaFloor.FloorY(thrall.transform.position.y));
            float beat = .5f + .5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(9f, 22f, clock.WarningProgress));
            bool warning = clock.IsWarning;
            float left = warning ? 1f : 1f - clock.RingProgress;
            _band.enabled = true;
            Color band = Ember;
            band.a = warning ? .06f + .16f * clock.WarningProgress : .16f * left;
            _bandMaterial.color = band;
            Color outer = Ember;
            outer.a = (warning ? .45f + .5f * beat : .8f) * left;
            _outerMaterial.color = outer;
            Color inner = Safe;
            inner.a = .6f + .35f * beat;
            _innerMaterial.color = inner;
            float front = clock.Front;
            _front.enabled = front >= 0f;
            if (!_front.enabled)
                return;
            ShownFront = front;
            SetFront(front);
            Color sound = Sound;
            sound.a = .95f - .35f * clock.RingProgress;
            _frontMaterial.color = sound;
        }

        private void DrawSpot(LensStalker stalker, bool onFloor)
        {
            ShownFill = 0f;
            bool flash = _flash > 0f && onFloor && stalker == null;
            if (stalker == null && !flash)
            {
                if (_spot != null && _spot.gameObject.activeSelf)
                    _spot.gameObject.SetActive(false);
                return;
            }
            if (_spot == null)
                BuildSpot(stalker != null ? stalker.Clock.Levers.SpotRadius : LensStalkerRule.SpotRadius);
            if (!_spot.gameObject.activeSelf)
                _spot.gameObject.SetActive(true);
            Vector2 at = stalker != null ? new Vector2(stalker.Clock.SpotX, stalker.Clock.SpotY) : _flashAt;
            Vector3 centre = Ground(at.x, at.y);
            _spotEdge.transform.localPosition = centre;
            _spotFill.transform.localPosition = centre;
            if (flash)
            {
                float t = _flash / FlashSeconds;
                _spotFill.transform.localScale = new Vector3(1f, 1f, 1f);
                _spotEdgeMaterial.color = new Color(SunHot.r, SunHot.g, SunHot.b, t);
                _spotFillMaterial.color = new Color(SunHot.r, SunHot.g, SunHot.b, .85f * t);
                _thread.enabled = false;
                return;
            }
            float p = stalker.Clock.SpotProgress;
            ShownFill = p;
            float beat = .5f + .5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(9f, 24f, p));
            _spotEdgeMaterial.color = new Color(Sun.r, Sun.g, Sun.b, .6f + .4f * beat);
            _spotFillMaterial.color = new Color(Sun.r, Sun.g, Sun.b, .25f + .5f * p);
            float scale = Mathf.Max(.12f, p);
            _spotFill.transform.localScale = new Vector3(scale, scale, 1f);
            _thread.enabled = true;
            _threadMaterial.color = new Color(SunHot.r, SunHot.g, SunHot.b, .12f + .5f * p);
            Vector2 hangs = LensFront;
            if (stalker.TryGetComponent(out EnemyActView act))
            {
                hangs = act.FacesRear ? LensRear : LensFront;
                if (act.FacesMirrored)
                    hangs.x = -hangs.x;
            }
            Vector3 lens = Ground(stalker.transform.position.x, ArenaFloor.FloorY(stalker.transform.position.y)) + (Vector3)hangs;
            Vector3 along = centre - lens;
            Vector3 across = new Vector3(-along.y, along.x, 0f).normalized;
            _threadVertices[0] = lens + across * (ThreadWidth * .5f);
            _threadVertices[1] = lens - across * (ThreadWidth * .5f);
            _threadVertices[2] = centre + across * ThreadWidth;
            _threadVertices[3] = centre - across * ThreadWidth;
            _threadMesh.SetVertices(_threadVertices);
        }

        private Vector3 Ground(float x, float y) => FloorRuleShapes.Drawn(x, y, _arena.OpenMap.Height(x, y));

        // The front's ring at its distance, its width kept (a scaled ring's would grow with it).
        private void SetFront(float front)
        {
            float inner = Mathf.Max(0f, front - FrontWidth * .5f), outer = front + FrontWidth * .5f;
            for (int i = 0; i <= FrontSegments; i++)
            {
                float a = i * 2f * Mathf.PI / FrontSegments, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                _frontVertices[i * 2] = FloorRuleShapes.Drawn(cos * inner, sin * inner, 0f);
                _frontVertices[i * 2 + 1] = FloorRuleShapes.Drawn(cos * outer, sin * outer, 0f);
            }
            _frontMesh.SetVertices(_frontVertices);
        }

        private Transform Holder(string name)
        {
            Transform holder = new GameObject(name).transform;
            holder.SetParent(_arena.transform, false);
            return holder;
        }

        private void BuildRing(BellThrallLevers levers)
        {
            Material sprites = SharedSpriteMaterial.For(_arena);
            _ring = Holder("Bell Thrall Ring (docs/72)");
            float inner = levers.InnerRadius, outer = levers.OuterRadius;
            _bandMesh = FloorRuleShapes.Ring("Thrall Band", (inner + outer) * .5f, outer - inner, FrontSegments);
            _band = FloorRuleShapes.Renderer(_ring, "Thrall Band", _bandMesh, sprites, BandOrder, out _bandMaterial);
            _outerMesh = FloorRuleShapes.Ring("Thrall Outer Edge", outer, .09f, FrontSegments);
            _outer = FloorRuleShapes.Renderer(_ring, "Thrall Outer Edge", _outerMesh, sprites, EdgeOrder, out _outerMaterial);
            _innerMesh = FloorRuleShapes.Ring("Thrall Safe Edge", inner, .09f, 48);
            _inner = FloorRuleShapes.Renderer(_ring, "Thrall Safe Edge", _innerMesh, sprites, EdgeOrder, out _innerMaterial);
            _frontMesh = FloorRuleShapes.Ring("Thrall Front", outer, FrontWidth, FrontSegments);
            _front = FloorRuleShapes.Renderer(_ring, "Thrall Front", _frontMesh, sprites, FrontOrder, out _frontMaterial);
        }

        private void BuildSpot(float radius)
        {
            Material sprites = SharedSpriteMaterial.For(_arena);
            _spot = Holder("Lens Stalker Spot (docs/72)");
            _spotFillMesh = FloorRuleShapes.Disc("Stalker Spot Fill", radius, 40, 255, 170);
            _spotFill = FloorRuleShapes.Renderer(_spot, "Stalker Spot Fill", _spotFillMesh, sprites, BandOrder, out _spotFillMaterial);
            _spotEdgeMesh = FloorRuleShapes.Ring("Stalker Spot Edge", radius, .08f, 48);
            _spotEdge = FloorRuleShapes.Renderer(_spot, "Stalker Spot Edge", _spotEdgeMesh, sprites, EdgeOrder, out _spotEdgeMaterial);
            var colours = new Color32[4];
            for (int i = 0; i < 4; i++)
                colours[i] = new Color32(255, 255, 255, 255);
            _threadMesh = FloorRuleShapes.Mesh("Stalker Thread", _threadVertices, colours, new[] { 0, 2, 1, 1, 2, 3 },
                new Bounds(Vector3.zero, new Vector3(200f, 200f, 1f)));
            // The light passes in front of what stands between the lens and the floor: over the actors, as the drops' numbers.
            _thread = FloorRuleShapes.Renderer(_spot, "Stalker Thread", _threadMesh, sprites, GroundedSorting.ActorOrder + 1,
                out _threadMaterial);
        }

        private void OnDestroy()
        {
            if (_service != null)
                _service.SpotBurnt -= OnSpotBurnt;
            foreach (Object o in new Object[]
                     {
                         _bandMesh, _outerMesh, _innerMesh, _frontMesh, _spotEdgeMesh, _spotFillMesh, _threadMesh, _bandMaterial,
                         _outerMaterial, _innerMaterial, _frontMaterial, _spotEdgeMaterial, _spotFillMaterial, _threadMaterial
                     })
                if (o != null)
                    Destroy(o);
        }
    }
}
