using Cryptforge.Combat;
using UnityEngine;

namespace Cryptforge.UI
{
    // docs/72: the Void Moth never lands, so its wings beat by the clock and not by the distance it walked: over the look's
    // standing and walking drawings (LateUpdate, after EnemyLookView) it lays level, up, level, down, and the body rides the
    // beat by a few texels. The map lifts every body by the ground under it (FoundryVisibilityView); a moth crossing a ledge
    // climbs to the new height at ClimbSpeed instead of jumping there. Its strike, its windup and its death stay the look's.
    // Each moth starts elsewhere in the beat, so a flock does not flap as one. Scaled time: a pause holds it in the air.
    // Nothing is allocated after Awake.
    [RequireComponent(typeof(EnemyLookView))]
    public sealed class VoidMothView : MonoBehaviour
    {
        // A whole beat of the wings, and how far the body rides it either way.
        public const float BeatSeconds = .36f;
        public const float Ride = .035f;
        // How fast it climbs or sinks to the height of the ground it has come over, in world units a second.
        public const float ClimbSpeed = 2.5f;

        private EnemyLookView _look;
        private SpriteRenderer _body;
        private Health _health;
        private CombatantView _combatant;
        private float _phase;
        // The height it flies at, NaN until it has read the ground it stood up over.
        private float _height = float.NaN;

        // The quarter of the beat on show: 0 level, 1 up, 2 level, 3 down; -1 while the look's own drawing shows.
        public int Quarter { get; private set; } = -1;

        private void Awake()
        {
            _look = GetComponent<EnemyLookView>();
            _health = GetComponent<Health>();
            _combatant = GetComponent<CombatantView>();
            _body = _look.Body;
        }

        // A flock spawns together: the golden ratio's steps spread its moths over the beat.
        private static int _stoodUp;

        private void OnEnable()
        {
            _phase = Mathf.Repeat(_stoodUp++ * .618034f, 1f);
            _height = float.NaN;
        }

        private void OnDisable()
        {
            if (_combatant != null)
                _combatant.Lift = 0f;
        }

        private void LateUpdate()
        {
            Quarter = -1;
            if (_body == null || _look.PaintedArt == null || (_health != null && !_health.IsAlive))
                return;
            _phase = Mathf.Repeat(_phase + Time.deltaTime / BeatSeconds, 1f);
            // Not while it fades in: the arrival raises the body itself.
            if (_combatant != null && _look.ArrivalProgress >= 1f)
                _combatant.Lift = Climb() + Ride * Mathf.Sin(_phase * 2f * Mathf.PI);
            int shown = _look.PaintedFrame;
            if (shown > 2)
                return;
            Quarter = Mathf.Min(3, (int)(_phase * 4f));
            _body.sprite = _look.PaintedArt.GetFrame(Quarter == 1 ? 1 : Quarter == 3 ? 2 : 0, _look.RearFacing).Body;
            if (_combatant != null)
                _combatant.MatchFlash();
        }

        // The height it flies at less the ground's under it: what is left of the last ledge it crossed.
        private float Climb()
        {
            Cryptforge.Art.IFloorMap map = FoundrySurface.OpenMapInPlay;
            if (map == null)
                return 0f;
            Vector3 at = transform.position;
            float ground = map.Height(at.x, ArenaFloor.FloorY(at.y));
            _height = float.IsNaN(_height) ? ground : Mathf.MoveTowards(_height, ground, ClimbSpeed * Time.deltaTime);
            return _height - ground;
        }
    }
}
