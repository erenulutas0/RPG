using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // Presentation only, for docs/65 step B4a's open map (development/open-map.txt; EncounterController owns the phase,
    // HeroMovementInput the jump and the pad's leap): docs/62 section 13's jump drawn as the probe's - the hero's body lifted
    // along its arc while its shadow keeps the ground (CombatantView.Lift), as B4b's pad leap lifts it, a short dust ring
    // where it lands and where an edge stopped one short - on the open map's ground, lifted by its height as every actor is
    // (FoundrySurface.Lift). The greybox itself is the arena's (OpenMapView), the objectives' marks OpenMapObjectivesView's;
    // the ready cue is JumpReadyView's. Runs after the drawings place themselves (order 101, as OutworksView), so a drawing
    // beside the body rises in the frame the body does.
    [DefaultExecutionOrder(101)]
    public sealed class OpenMapRunView : MonoBehaviour
    {
        private const int Segments = 40;
        private const int EdgeDust = 0, LandingDust = 1;
        private static readonly Color Dust = new Color(.8f, .74f, .64f, 1f);

        private CombatSetup _setup;
        private EncounterController _encounters;
        private CombatantView _heroView;
        private ArenaView _arena;
        private HeroJump _jump;
        private Material _material;
        private readonly LineRenderer[] _dust = new LineRenderer[2];
        private readonly float[] _dustAge = { float.PositiveInfinity, float.PositiveInfinity };

        // For tests and captures: the body's lift shown, and the dust rings standing - an edge stop's, a landing's.
        public float ShownLift { get; private set; }
        public bool IsEdgeDustShown => _dust[EdgeDust] != null && _dust[EdgeDust].enabled;
        public bool IsLandingDustShown => _dust[LandingDust] != null && _dust[LandingDust].enabled;
        public Vector3 LandingDustPosition => _dust[LandingDust] != null ? _dust[LandingDust].transform.position : Vector3.zero;

        internal void Initialize(CombatSetup setup, Transform hero)
        {
            _setup = setup;
            _encounters = setup.Encounters;
            _heroView = hero != null ? hero.GetComponent<CombatantView>() : null;
            _arena = FindFirstObjectByType<ArenaView>();
            _material = SharedSpriteMaterial.For(_arena);
            for (int d = 0; d < _dust.Length; d++)
            {
                var holder = new GameObject(d == EdgeDust ? "Open Map Edge Dust" : "Open Map Landing Dust");
                holder.transform.SetParent(transform, false);
                LineRenderer ring = holder.AddComponent<LineRenderer>();
                ring.sharedMaterial = _material;
                ring.useWorldSpace = false;
                ring.loop = false;
                ring.startWidth = ring.endWidth = .05f;
                ring.numCapVertices = 2;
                ring.sortingOrder = 0;
                ring.positionCount = Segments + 1;
                for (int s = 0; s <= Segments; s++)
                {
                    float a = s * Mathf.PI * 2f / Segments;
                    ring.SetPosition(s, new Vector3(Mathf.Cos(a), ArenaFloor.WorldY(Mathf.Sin(a)), 0f));
                }
                ring.enabled = false;
                _dust[d] = ring;
            }
            _jump = _encounters.Jump;
            if (_jump != null)
            {
                _jump.Launched += OnJumpLaunched;
                _jump.Landed += OnJumpLanded;
            }
            Refresh();
        }

        private void OnJumpLaunched()
        {
            if (_jump.IsEdgeStop)
                ShowDust(EdgeDust, _jump.EdgeX, _jump.EdgeY);
        }

        private void OnJumpLanded() => ShowDust(LandingDust, _jump.LandingX, _jump.LandingY);

        private void ShowDust(int dust, float floorX, float floorY)
        {
            if (_dust[dust] == null)
                return;
            var flat = new Vector3(floorX, ArenaFloor.WorldY(floorY), 0f);
            Vector3 region = _arena != null ? _arena.transform.position : Vector3.zero;
            _dust[dust].transform.position = flat + region + Vector3.up * FoundrySurface.Lift(flat + region, region);
            _dustAge[dust] = 0f;
            StepDust(dust, 0f);
        }

        // A dust ring's beat, on unscaled time, as the probe's (OutworksView): it widens and fades over JumpRule.DustSeconds.
        private void StepDust(int dust, float deltaTime)
        {
            LineRenderer ring = _dust[dust];
            if (ring == null || float.IsPositiveInfinity(_dustAge[dust]))
                return;
            _dustAge[dust] += deltaTime;
            float t = _dustAge[dust] / JumpRule.DustSeconds;
            if (t >= 1f)
            {
                _dustAge[dust] = float.PositiveInfinity;
                ring.enabled = false;
                return;
            }
            float radius = (dust == EdgeDust ? .75f : .55f) * (.33f + .67f * t);
            ring.transform.localScale = new Vector3(radius, radius, 1f);
            Color colour = Dust;
            colour.a = 1f - t;
            ring.startColor = ring.endColor = colour;
            ring.enabled = true;
        }

        private void LateUpdate() => Refresh();

        internal void Refresh()
        {
            if (_encounters == null)
                return;
            bool shown = enabled && _encounters.IsInOpenMap && _setup.Run != null && !_setup.Run.HasEnded;
            // The jump, or docs/65 B4b's pad leap - never both at once - lifts the body off its shadow.
            HeroLeap leap = _encounters.Leap;
            ShownLift = shown ? Mathf.Max(_jump != null ? _jump.Lift : 0f, leap != null ? leap.Lift : 0f) : 0f;
            if (_heroView != null && _heroView.Lift != ShownLift)
                _heroView.Lift = ShownLift;
            for (int d = 0; d < _dust.Length; d++)
                StepDust(d, Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (_heroView != null)
                _heroView.Lift = 0f;
            if (_jump != null)
            {
                _jump.Launched -= OnJumpLaunched;
                _jump.Landed -= OnJumpLanded;
            }
        }
    }
}
