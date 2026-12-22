using System;
using System.Collections.Generic;

namespace Cryptforge.Combat
{
    // docs/70's three shared weapons in the scene (built 2026-12-07 behind development/shared-weapons.txt; docs/70 "Built in the
    // scene"): what the hero's attacker hands over beyond a strike, through the rules' own bodies, and what they did over the
    // run. Set on the hero's AttackController (Shared) by CombatSetup with the switch alone; null on every enemy's and on the
    // hero's without it, so no other run reaches any of it.
    // - The Gravity Anvil (an Area weapon, struck as the Staff and the Mortar are): after its strike, the target and every enemy
    //   of its ring are dazed GravityAnvilRule.DazeOn of its seconds (an elite half, a gate boss none) - SlowStatus's daze,
    //   docs/57's: no walk, no swing, held through the boss's reveal - the simulation's PinStruck.
    // - The Searing Lance (WeaponBehavior.Pierce): AttackController gathers its line (Targeting.CollectAlong); the enemies on
    //   it past the target are counted here.
    // - Ember Mines (WeaponBehavior.Mines): AttackController owns the field and steps it; a spot off the floor falls at the
    //   hero's feet (OnGround), and each lay and burst is counted and heard here.
    public sealed partial class SharedWeaponsKit
    {
        // The id of the weapon behind a runtime (the loadout's slot holding it, or the run's own weapon in the legacy engine);
        // whether an enemy is the gate boss standing, or an enemy of an elite room's wave (the simulation's Foe.GateBoss and
        // Foe.Elite); the fight's hold the daze waits on; and whether a floor point is ground a mine may lie on (the map of the
        // moment, ArenaView.Geometry). Each handed over by CombatSetup; a null answers no, none, or ground everywhere.
        public Func<WeaponRuntime, string> IdOf { get; set; }
        public Func<IDamageable, bool> IsGateBoss { get; set; }
        public Func<IDamageable, bool> IsElite { get; set; }
        public Func<bool> FightHold { get; set; }
        public Func<float, float, bool> OnGround { get; set; }

        // Over the run (run_end's keys, the simulation's FoundryResult): the enemies the Anvil pinned and the seconds of its
        // pins; the enemies the Lance's line reached past its target; the mines laid, burst, and the enemies their bursts
        // reached.
        public int AnvilDazed { get; private set; }
        public float AnvilDazeSeconds { get; private set; }
        public int LancePierced { get; private set; }
        public int MinesLaid { get; private set; }
        public int MinesBurst { get; private set; }
        public int MineCaught { get; private set; }

        // For the look (SharedWeaponsView): an enemy pinned for its seconds; a mine laid at a floor point; a mine burst at a
        // floor point with the burst's radius.
        public event Action<Health, float> Pinned;
        public event Action<float, float> MineLaid;
        public event Action<float, float, float> MineBurst;

        // After a crowd weapon's strike (AttackPattern.HoldsACrowd): the Anvil's pin on its target and every enemy of the
        // strike's circle; nothing for any other weapon (GravityAnvilRule.DazeOf by id).
        internal void Struck(WeaponRuntime weapon, Health target, IReadOnlyList<IDamageable> circle)
        {
            float seconds = GravityAnvilRule.DazeOf(IdOf != null ? IdOf(weapon) : null);
            if (seconds <= 0f)
                return;
            Pin(target, seconds);
            if (circle == null)
                return;
            for (int i = 0; i < circle.Count; i++)
                if (!ReferenceEquals(circle[i], target))
                    Pin(circle[i] as Health, seconds);
        }

        private void Pin(Health enemy, float seconds)
        {
            if (enemy == null || !enemy.IsAlive)
                return;
            float daze = GravityAnvilRule.DazeOn(seconds, IsGateBoss != null && IsGateBoss(enemy), IsElite != null && IsElite(enemy));
            if (daze <= 0f)
                return;
            SlowStatus status = SlowStatus.On(enemy, FightHold);
            if (status == null)
                return;
            status.State.Daze(daze);
            AnvilDazed++;
            AnvilDazeSeconds += daze;
            Pinned?.Invoke(enemy, daze);
        }

        // The Lance's line gathered: count enemies on it, the target among them or not.
        internal void Gathered(int onLine, bool targetAmong) => LancePierced += Math.Max(0, onLine - (targetAmong ? 1 : 0));

        // Whether a mine may lie at this floor point.
        internal bool Ground(float x, float y) => OnGround == null || OnGround(x, y);

        internal void Laid(float x, float y)
        {
            MinesLaid++;
            MineLaid?.Invoke(x, y);
        }

        internal void Burst(float x, float y, float radius, int reached)
        {
            MinesBurst++;
            MineCaught += reached;
            MineBurst?.Invoke(x, y, radius);
        }
    }
}
