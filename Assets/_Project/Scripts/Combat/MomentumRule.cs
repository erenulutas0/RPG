using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // Quicksilver Stride, the Riftblade's passive (docs/46 section 2, built 2026-12-06): once StrideUnits are walked - the
    // hero's real displacement on the floor's metric as its walk step moves it, a steer into a wall walking nothing, Phase
    // Dash's travel walking - and CooldownSeconds have passed since the last, the next strike of the weapon that carries the
    // stride (the Daggers alone) crits unless its rhythm already does: WeaponRuntime.TryAttack's order is rhythm, primed,
    // rolled, so a rhythm crit never spends it, and a primed strike draws no rolled chance. Spending it starts the walk from
    // 0 and the clock again. At the foundry's walk (3.5 units a second) 2.5 units take 0.7 s, so the 1.2 s binds.
    //
    // Pure, and one body for the scene and the foundry simulation: the walk is fed at the walk step from the hero's position
    // before and after it (HeroMovementInput, order -60; the simulation's RiftWalk at the same point of its frame), and the
    // clock runs on combat time - a pause, an open choice and the boss's reveal hold it. Moved as it stood from the
    // simulation's research (docs/46, 2026-11-11), the clock now held through the reveal as every other clock of the fight.
    public static class MomentumRule
    {
        public const float StrideUnits = 2.5f;
        public const float CooldownSeconds = 1.2f;
        // The primed crit's multiplier where a weapon's pattern authors none: a rolled crit's 2.
        public const float CritMultiplier = 2f;

        // The floor distance between two positions of the hero, before and after its walk step: the square root of
        // ArenaFloor.FloorDistanceSquared, in one body that is never inlined (the stamina lesson, docs/21: one copy of the
        // arithmetic for the scene's HeroMovementInput and the simulation).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float Stride(float fromX, float fromY, float toX, float toY) =>
            (float)Math.Sqrt(ArenaFloor.FloorDistanceSquared(toX, toY, fromX, fromY));

        // The primed crit's multiplier on a weapon of this pattern: its own where it authors one (the Daggers' 2), else
        // CritMultiplier.
        public static float MultiplierOf(AttackPattern pattern) =>
            pattern.CritMultiplier > 1f ? pattern.CritMultiplier : CritMultiplier;
    }

    // The stride tracker: the units walked toward the next primed crit and the seconds since the last was spent, both capped
    // at what priming needs, so that nothing is banked. One per run of a hero with Quicksilver Stride; the weapon that
    // carries the stride reads and spends it in its strike (WeaponRuntime.Momentum).
    public sealed partial class MomentumState
    {
        private const float Slack = 1e-4f;

        public float Walked { get; private set; }
        // The hero starts with the clock run out: the first crit waits for the walk alone.
        public float SinceSpent { get; private set; } = MomentumRule.CooldownSeconds;
        public int Spent { get; private set; }
        public bool IsPrimed => Walked >= MomentumRule.StrideUnits - Slack && SinceSpent >= MomentumRule.CooldownSeconds - Slack;

        // docs/46's Quicksilver Flurry (the Riftblade's skill 2, built 2026-12-09; RiftbladeSkillRule): the skill's runtime
        // where the run carries it, handed over by the composition root (CombatSetup) and the simulation alike; null
        // otherwise. While its seconds hold (IsActive) every strike of the weapon carrying this stride takes the primed crit.
        public AbilityRuntime Flurry { get; set; }
        public bool Flurrying => Flurry != null && Flurry.IsActive;

        public void Walk(float units)
        {
            if (float.IsNaN(units) || float.IsInfinity(units) || units < 0f)
                throw new ArgumentOutOfRangeException(nameof(units));
            Walked = Math.Min(MomentumRule.StrideUnits, Walked + units);
        }

        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            SinceSpent = Math.Min(MomentumRule.CooldownSeconds, SinceSpent + deltaTime);
        }

        // A strike of the weapon carrying the stride, as it comes (WeaponRuntime.TryAttack, before the primed crit is read):
        // inside Quicksilver Flurry's window the stride is walked and clocked full, so the strike takes the primed crit unless
        // its rhythm crits first (then it stays primed). Nothing outside the window. One body, never inlined, for the scene's
        // strike and the simulation's (moved from the research's HeroAttacks, docs/46, 2026-12-06).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void PrimeForFlurry()
        {
            if (!Flurrying)
                return;
            Walk(MomentumRule.StrideUnits);
            Tick(MomentumRule.CooldownSeconds);
        }

        // The primed crit landed: the walk and the clock start again. False, and nothing changed, when nothing was primed.
        public bool Spend()
        {
            if (!IsPrimed)
                return false;
            Walked = 0f;
            SinceSpent = 0f;
            Spent++;
            return true;
        }
    }
}
