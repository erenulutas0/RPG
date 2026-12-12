using System;
using Cryptforge.Combat;
using UnityEngine;

namespace Cryptforge.UI
{
    // docs/72: an acting enemy's own drawings (ActingEnemy: the hush, the ring, the focus, the leap) laid over the body after
    // its look has drawn the frame (LateUpdate), as CinderBloomView lays the open Bloom's. While an act shows, the enemy is
    // rooted, so its walk no longer turns it: it faces the act's point, or the hero, by the look's own thresholds. The act's
    // flashes are handed to the look (EnemyLookView.AddFlash), so a hit in the act flashes its silhouette. Nothing is
    // allocated after Awake.
    [RequireComponent(typeof(ActingEnemy))]
    public sealed class EnemyActView : MonoBehaviour
    {
        [Serializable]
        public struct Frame
        {
            public Sprite Body;
            public Sprite Flash;
        }

        // A turn needs the direction (on the floor, unit length) this far off an axis, as EnemyLookView's walk does.
        public const float TurnThreshold = .15f;

        // The act's drawings in the order the enemy names them (ActingEnemy.ActFrame), both looking left as the painted set.
        [SerializeField] private Frame[] _front = Array.Empty<Frame>();
        [SerializeField] private Frame[] _rear = Array.Empty<Frame>();

        private ActingEnemy _enemy;
        private EnemyLookView _look;
        private SpriteRenderer _body;
        private CombatantView _combatant;

        // The drawing on show, -1 while the look's own shows; how it faces.
        public int ShownFrame { get; private set; } = -1;
        public bool FacesRear { get; private set; }
        public bool FacesMirrored { get; private set; }
        public int FrameCount => _front.Length;

        private void Awake()
        {
            _enemy = GetComponent<ActingEnemy>();
            _look = GetComponent<EnemyLookView>();
            _combatant = GetComponent<CombatantView>();
            _body = _look != null ? _look.Body : null;
            if (_look == null)
                return;
            foreach (Frame frame in _front)
                _look.AddFlash(frame.Body, frame.Flash);
            foreach (Frame frame in _rear)
                _look.AddFlash(frame.Body, frame.Flash);
        }

        private void OnEnable() => ShownFrame = -1;

        private void LateUpdate()
        {
            ShownFrame = -1;
            if (_body == null)
                return;
            bool alive = _enemy.Body.IsAlive;
            if (_combatant != null)
                Raise(alive ? _enemy.Lift : 0f);
            int frame = _enemy.ActFrame;
            if (!alive || frame < 0 || frame >= _front.Length || frame >= _rear.Length)
            {
                FacesRear = _look.RearFacing;
                FacesMirrored = _look.Mirrored;
                return;
            }
            Turn();
            Sprite sprite = (FacesRear ? _rear : _front)[frame].Body;
            if (sprite == null)
                return;
            _body.sprite = sprite;
            Vector3 scale = _body.transform.localScale;
            scale.x = Mathf.Abs(scale.x) * (FacesMirrored ? -1f : 1f);
            _body.transform.localScale = scale;
            ShownFrame = frame;
            if (_combatant != null)
                _combatant.MatchFlash();
        }

        // The body over its floor point, its health bar with it.
        private void Raise(float lift)
        {
            float by = lift - _combatant.Lift;
            if (by == 0f)
                return;
            _combatant.Lift = lift;
            if (_look.Bar != null)
                _look.Bar.localPosition += Vector3.up * by;
        }

        private void Turn()
        {
            Vector3 at = transform.position;
            Vector2 to;
            if (_enemy.FacesPoint)
                to = _enemy.FacedPoint;
            else if (_enemy.Hero != null)
                to = new Vector2(_enemy.Hero.transform.position.x, ArenaFloor.FloorY(_enemy.Hero.transform.position.y));
            else
                return;
            var direction = new Vector2(to.x - at.x, to.y - ArenaFloor.FloorY(at.y));
            if (direction.sqrMagnitude < 1e-6f)
                return;
            direction.Normalize();
            if (Mathf.Abs(direction.x) > TurnThreshold)
                FacesMirrored = direction.x > 0f;
            if (Mathf.Abs(direction.y) > TurnThreshold)
                FacesRear = direction.y > 0f;
        }
    }
}
