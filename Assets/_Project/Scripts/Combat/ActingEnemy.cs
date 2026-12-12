using System.Collections.Generic;
using UnityEngine;

namespace Cryptforge.Combat
{
    // docs/72: an enemy of floors 4 and 5 with an act of its own beside its walk and its strike - the Husher's hush, the Bell
    // Thrall's ring, the Lens Stalker's focus and leap. On its prefab beside its Health. NewFloorEnemyService steps the act's
    // clock (the enemy's own component holds it) at the point of the frame the foundry simulation steps it
    // (DescentSimulation.NewFloorEnemies.cs) and leaves here what the body shows: EnemyActView lays the act's drawing over
    // the walk's. Until the service has stepped it - the frame it walks in, off its floor - it fights as authored.
    [RequireComponent(typeof(Health))]
    public abstract class ActingEnemy : MonoBehaviour
    {
        // Every acting enemy standing on the floor, in the order they stood up: what the service steps and the views read.
        private static readonly List<ActingEnemy> Standing = new List<ActingEnemy>(4);

        private Health _health;

        public Health Body => _health != null ? _health : _health = GetComponent<Health>();
        // The frame it stood up on: the service leaves it unstepped through that frame.
        internal int StoodUpFrame { get; private set; } = -1;
        // Whether the service has stepped it since it stood up.
        public bool IsActing { get; internal set; }
        // The hero it fights, handed over with its first step.
        public Health Hero { get; internal set; }
        // The act's drawing the body shows now (EnemyActView's frames in order), -1 for none: the walk and the strike show.
        public int ActFrame { get; internal set; } = -1;
        // The floor point it turns to while the act shows; the hero's when it has none.
        public bool FacesPoint { get; internal set; }
        public Vector2 FacedPoint { get; internal set; }
        // How high the act lifts the body over its floor point (the leap's arc), in world units.
        public float Lift { get; internal set; }

        public static int StandingCount => Standing.Count;
        public static ActingEnemy StandingAt(int index) => Standing[index];

        // The act's clock back to its first second: a body stands up, new or from the pool.
        protected abstract void Restart();

        protected virtual void OnEnable()
        {
            Restart();
            IsActing = false;
            ActFrame = -1;
            FacesPoint = false;
            Lift = 0f;
            StoodUpFrame = Time.frameCount;
            if (!Standing.Contains(this))
                Standing.Add(this);
        }

        protected virtual void OnDisable() => Standing.Remove(this);
    }
}
