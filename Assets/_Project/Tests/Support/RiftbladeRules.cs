using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Tests
{
    // docs/46's Riftblade (Nix Vane): what stays research once the hero was built in the scene (2026-12-06). The rules the
    // simulation measured on 2026-11-11 moved into Scripts/Combat as they stood and are the scene's and the simulation's
    // one body now - BleedRule and BleedState, MomentumRule and MomentumState (WeaponRuntime.Momentum's primed crit),
    // Phase Dash as HeroDash with its guard (PhaseDashRule, HealthState.SetGuarded) and the autopilot's dash rules
    // (PhaseDashRule.Surrounded, SkillFootwork.BlowDueWithin). Left here, read by the research alone (RiftbladeResearch):
    // Sever, docs/46's "later" active measured as the variant, and the clock it runs on.

    // Sever, docs/46's "later" active, measured as the variant (docs/46 section 2, "What Sever would need later"): a
    // marked execute on the heaviest enemy within Reach, every CooldownSeconds. The mark is the Daggers' design options' D
    // (+30 % from every weapon for 3 s), the execute their E (x2 under 30 % of the target's maximum health), in the one
    // damage path every weapon's landing takes; a wound's tick takes neither. The gate boss is marked and executed as any
    // enemy (docs/40's "Elite/boss strong"). It deals nothing of its own, so nothing falls to it outside the execute's x2.
    internal static class SeverRule
    {
        public const float CooldownSeconds = 18f;
        public const float Reach = 3f;
        public const float MarkSeconds = 3f;
        public const float MarkShare = .3f;
        public const float ExecuteBelow = .3f;
        public const float ExecuteDamage = 2f;

        // What a landing of amount deals on a marked enemy at health of maximum: the mark's share more, and the execute's
        // x2 on that below ExecuteBelow. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float DamageOn(float amount, float health, float maximum)
        {
            float marked = amount * (1f + MarkShare);
            return health < maximum * ExecuteBelow ? marked * ExecuteDamage : marked;
        }
    }

    // Sever's cooldown: a plain clock (TrySpend, Tick) for the research's variant, which no AbilityKind carries. Phase Dash
    // runs on skill 1's AbilityRuntime (AbilityKind.Dash) since the scene build.
    internal sealed class ActiveClock
    {
        public float Cooldown { get; }
        public float Remaining { get; private set; }
        public int Uses { get; private set; }
        public bool IsReady => Remaining <= 0f;

        public ActiveClock(float cooldown)
        {
            if (!(cooldown > 0f) || float.IsInfinity(cooldown))
                throw new ArgumentOutOfRangeException(nameof(cooldown));
            Cooldown = cooldown;
        }

        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (Remaining > 0f)
                Remaining = Math.Max(0f, Remaining - deltaTime);
        }

        public bool TrySpend()
        {
            if (!IsReady)
                return false;
            Remaining = Cooldown;
            Uses++;
            return true;
        }
    }
}
