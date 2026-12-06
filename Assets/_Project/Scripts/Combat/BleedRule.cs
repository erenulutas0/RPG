using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // Bleed, the Riftblade's status (docs/46 section 2, built 2026-12-06): the game's second damage over time beside Burn.
    // Pure, so the scene's BleedStatus and the foundry simulation bleed through one body.
    //
    // The contract. A wound is WoundShare of a crit of the Daggers - the rhythm's, a rolled one or Quicksilver Stride's
    // primed one - as it landed on the strike's own target, after the shares it took (EliteRule's x2 on an elite,
    // WeaponRuntime.LastLanding); its ticks take no share again, and no splash, splinter, pulse or tick opens one. Wounds
    // pool on the enemy: each adds its worth and sets the bleed back to its whole TicksPerWound, and every TickSeconds of
    // the bleed's own clock a tick pays the pool spread over the ticks left, the last paying what is left - so every wound
    // is paid in full unless the enemy falls first. No cap. A fresh bleed's clock starts at its wound; a pooled one keeps
    // its own. Moved as it stood from the simulation's research (docs/46, 2026-11-11: Tests/Support/RiftbladeRules.cs).
    public static class BleedRule
    {
        public const float WoundShare = .6f;
        public const float DurationSeconds = 3f;
        public const float TickSeconds = .5f;
        // DurationSeconds in ticks: a pool set back to full is paid over the next six ticks of its own clock, all within the
        // 3 s (the sixth falls at most 3 s on, whatever the clock's phase).
        public const int TicksPerWound = 6;

        // A wound of a crit that landed landing, at share of it (WoundShare in the game; the research reads 0.4 and 0.8).
        // One body, never inlined, for the scene and the simulation.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float WoundOf(float landing, float share) => landing * share;

        // What one tick of a pool pays with this many ticks left: the pool spread over them; the last pays what is left.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float TickOf(float pool, int ticksLeft) => ticksLeft <= 1 ? pool : pool / ticksLeft;
    }

    // One enemy's bleed: its pool, the ticks left to pay it and how far the next tick is. Plain state, as BurnState; the
    // scene's BleedStatus and the simulation tick it on combat time and deal what it returns as the hero's damage.
    public sealed class BleedState
    {
        // A hair of slack, so frames that sum to a tick in float - thirty of 1/60 s - still pay it.
        private const float TickSlack = 1e-4f;
        private float _tickClock;

        // What the pool has left to pay, and the ticks it has left to pay it in; none once the bleed is out.
        public float Pool { get; private set; }
        public int TicksLeft { get; private set; }
        public int Wounds { get; private set; }
        public bool IsBleeding => TicksLeft > 0;

        // A wound joins the pool and sets the bleed back to its whole TicksPerWound; a fresh bleed's tick clock starts now,
        // a pooled one keeps its own.
        public void Wound(float worth)
        {
            if (float.IsNaN(worth) || float.IsInfinity(worth) || worth < 0f)
                throw new ArgumentOutOfRangeException(nameof(worth));
            if (!IsBleeding)
            {
                _tickClock = 0f;
                Pool = 0f;
            }
            Pool += worth;
            TicksLeft = BleedRule.TicksPerWound;
            Wounds++;
        }

        // Advances the bleed by deltaTime of combat time and returns what its whole ticks pay.
        public float Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (!IsBleeding)
                return 0f;
            _tickClock += deltaTime;
            float paid = 0f;
            while (TicksLeft > 0 && _tickClock >= BleedRule.TickSeconds - TickSlack)
            {
                _tickClock -= BleedRule.TickSeconds;
                float pay = BleedRule.TickOf(Pool, TicksLeft);
                Pool -= pay;
                TicksLeft--;
                paid += pay;
            }
            if (TicksLeft == 0)
                Clear();
            return paid;
        }

        // Tick, unless the fight is held (the boss's reveal, EncounterController.FightHold): a held bleed pays nothing and
        // keeps its pool, its ticks and its progress to the next, as if no time had passed (BurnState.Tick's hold).
        public float Tick(float deltaTime, bool held) => held ? 0f : Tick(deltaTime);

        // The bleed stanched: the pool goes unpaid (the enemy or the hero fell, or the run ended).
        public void Clear()
        {
            Pool = 0f;
            TicksLeft = 0;
            _tickClock = 0f;
        }
    }
}
