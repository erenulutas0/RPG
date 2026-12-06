using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cryptforge.Combat
{
    // Bleed on one enemy in the scene (BleedRule, BleedState; the Riftblade, docs/46, behind development/nix.txt). Added to
    // an enemy on its first wound - a crit of the Riftblade's Daggers (CombatSetup.OpenWound) - it ticks the pool on combat
    // time - a pause, an open choice and the boss's reveal hold it - and deals each tick as the hero's damage, so a bleed
    // kill drops and pays like any other. It stops when the enemy or the hero falls and when the run ends (StanchAll), as a
    // burn does (BurnStatus). A tick is no landing: no share is taken again and the Mirror Sentry's guard lets it through.
    public sealed class BleedStatus : MonoBehaviour
    {
        // Every bleed in the scene, so a run's end can stanch them all at once.
        private static readonly List<BleedStatus> Live = new List<BleedStatus>();
        private Health _health;
        private IDamageable _source;
        private Func<bool> _hold;

        public BleedState State { get; } = new BleedState();
        public bool IsBleeding => State.IsBleeding;

        // Every wound opened, every tick that dealt damage, and every enemy a tick felled - for the run's telemetry, the
        // marks and the tests.
        public static event Action<Health, float> Wounded;
        public static event Action<Health, float> Bled;
        public static event Action<Health> BleedKill;

        // The enemy's bleed, added on its first wound. Null for a missing or fallen enemy, and for one off the floor: a
        // strike's StruckWith lands after its TryAttack returns, when the strike's own kill may have released the body, and
        // a bleed put on it then would ride the horde's pool into its next life (BurnStatus.On's rule).
        public static BleedStatus On(Health enemy)
        {
            if (enemy == null || !enemy.IsAlive || !enemy.isActiveAndEnabled)
                return null;
            if (!enemy.TryGetComponent(out BleedStatus status))
            {
                status = enemy.gameObject.AddComponent<BleedStatus>();
                status._health = enemy;
                enemy.Died += status.OnDied;
                Live.Add(status);
            }
            return status;
        }

        // A wound of worth (BleedRule.WoundOf) joins the pool and sets the bleed back to its whole six ticks. source is whose
        // damage the bleed deals; hold the encounter's fight hold (EncounterController.FightHold): while it reads true the
        // bleed waits.
        public void Wound(float worth, IDamageable source, Func<bool> hold = null)
        {
            if (_health == null || !_health.IsAlive || !(worth > 0f))
                return;
            State.Wound(worth);
            _source = source;
            if (hold != null)
                _hold = hold;
            Wounded?.Invoke(_health, worth);
        }

        // The run has ended (CombatSetup, on Run.Ended): every bleed stops, so nothing dies behind the result screen and no
        // bleed kill advances a wave, opens a gate or clears a floor after a defeat or an extract.
        public static void StanchAll()
        {
            for (int i = 0; i < Live.Count; i++)
                Live[i].State.Clear();
        }

        private void Update() => Tick(Time.deltaTime);

        // One frame of the bleed on combat time (Update's; tests call it to count a frame's allocations).
        internal void Tick(float deltaTime)
        {
            if (!State.IsBleeding || _health == null || !_health.IsAlive || deltaTime <= 0f)
                return;
            // A bleed is the hero's damage: once the hero has fallen, it deals no more.
            if (_source is Health hero && !hero.IsAlive)
            {
                State.Clear();
                return;
            }
            float damage = State.Tick(deltaTime, _hold != null && _hold());
            if (damage <= 0f)
                return;
            _health.ApplyDamage(new DamageContext(damage, _source, isTick: true));
            Bled?.Invoke(_health, damage);
            if (!_health.IsAlive)
                BleedKill?.Invoke(_health);
        }

        private void OnDied() => State.Clear();

        private void OnDestroy()
        {
            Live.Remove(this);
            if (_health != null)
                _health.Died -= OnDied;
        }
    }
}
