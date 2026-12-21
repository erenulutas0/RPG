using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.UI;
using UnityEngine;

namespace Cryptforge.Core
{
    // The foundry pit's eruptions in the scene (PitEruptionRule): the clock runs while a wave stands and nothing holds the
    // fight - no open choice, no boss reveal - and only pauses between waves (it first started over, and since a wave
    // rarely lasts the period, the phone saw one eruption in a whole run, 2026-10-24); a pause that falls inside the
    // warning starts the warning over, whole, as the glow goes with the fight (PitEruptionClock.Stop, 2026-12-04). On the
    // spill it burns the hero and every standing enemy inside the rim's band. Nothing happens off the foundry or once the
    // run has ended. It runs after every strike of the frame and after the altars (AltarService says the whole order).
    [DefaultExecutionOrder(11)]
    public sealed class PitEruptionService : MonoBehaviour
    {
        private CombatSetup _setup;
        private Health _hero;
        private ArenaView _arena;
        private PitEruptionClock _clock;

        public PitEruptionClock Clock => _clock;
        // The fight the pit watches, for the view's held-enemy markers.
        public EncounterController Encounters => _setup != null ? _setup.Encounters : null;
        public bool IsActive => _clock != null;
        // Floor 1's spill (docs/77 section 4); a test's to change.
        internal PitEruptionTuning FloorOne { get; set; } = PitEruptionRule.FloorOne;
        // True while a fight is running the clock.
        public bool IsRunning { get; private set; }
        public event Action Erupted;
        // The pit as the telemetry's killer (run_end's cause killed_by:pit_eruption) when its spill fells the hero.
        public const string KillerId = "pit_eruption";
        // True while the spill's burn lands on the hero: that blow has no attacker (DamageContext.Source), so whoever hears
        // the hero's damage reads the pit as its cause here (CombatSetup.OnHeroDamaged).
        public bool IsBurningHero { get; private set; }
        // What the last spill burnt, for telemetry.
        public bool LastHeroBurnt { get; private set; }
        public int LastEnemiesBurnt { get; private set; }
        public int LastEnemiesKilled { get; private set; }

        internal void Initialize(CombatSetup setup, Health hero)
        {
            _setup = setup;
            _hero = hero;
            var arena = _arena = FindFirstObjectByType<ArenaView>();
            if (arena == null || !arena.IsFoundryRegion)
                return;
            _clock = new PitEruptionClock();
            // Through the warning the rim's slag holds the pack standing in the band, so a hero who steps out leaves it there.
            setup.Encounters.PackHeld = (x, y) => IsRunning && _clock.IsWarning && PitEruptionRule.InBand(x, y);
        }

        private void Update()
        {
            if (_clock == null)
                return;
            var encounter = _setup.Encounters;
            _clock.Tuning = PitEruptionRule.On(encounter.FloorNumber, FloorOne);
            // docs/65 B4a: the court's pit is the court's; it does not run while a run plays on the open map. docs/66 M0: nor
            // on a floor whose sites play another hazard or none (IFloorSites.Hazard; the court's is the pit's eruption).
            IsRunning = !_setup.Run.HasEnded && encounter.AllAliveCount > 0 && !encounter.IsInSwarmRoom &&
                        (_arena == null || (!_arena.IsOpenMapShown && Erupts(_arena.Geometry)));
            if (!IsRunning)
            {
                // The glow goes with the fight: a stop inside the warning starts the warning over when the fight comes back.
                _clock.Stop();
                return;
            }
            if (Time.deltaTime <= 0f || _setup.Choices.IsOpen || encounter.IsRevealHeld || !_clock.Step(Time.deltaTime))
                return;
            LastHeroBurnt = _hero.IsAlive && PitEruptionRule.InBand(_hero.transform.position.x, ArenaFloor.FloorY(_hero.transform.position.y));
            LastEnemiesBurnt = 0;
            LastEnemiesKilled = 0;
            if (LastHeroBurnt)
            {
                IsBurningHero = true;
                try
                {
                    _hero.ApplyDamage(new DamageContext(_clock.HeroBurn(_hero.Maximum)));
                }
                finally
                {
                    IsBurningHero = false;
                }
            }
            // The wave's enemies and the horde's alike: the rim burns whatever stands on it.
            for (int i = 0; i < encounter.EnemyCount; i++)
            {
                Health enemy = encounter.EnemyAt(i);
                if (enemy == null || !enemy.IsAlive)
                    continue;
                Vector3 p = enemy.transform.position;
                if (!PitEruptionRule.InBand(p.x, ArenaFloor.FloorY(p.y)))
                    continue;
                float share = ReferenceEquals(enemy, encounter.GateBoss) ? PitEruptionRule.BossShare : PitEruptionRule.EnemyShare;
                enemy.ApplyDamage(new DamageContext(enemy.Maximum * share));
                LastEnemiesBurnt++;
                if (!enemy.IsAlive)
                    LastEnemiesKilled++;
            }
            Erupted?.Invoke();
        }

        // Whether the floor in play erupts: its sites' hazard is the pit's (IFloorSites.Hazard).
        public static bool Erupts(ArenaGeometry geometry) =>
            geometry.Sites != null && geometry.Sites.Hazard == FloorHazard.PitEruption;
    }
}
