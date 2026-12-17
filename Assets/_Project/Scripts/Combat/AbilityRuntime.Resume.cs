using System;
using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: a skill's clocks at the gate - its cooldown as the gear left it, what is left of it, the effect's
    // seconds and the uses - set back as they stood. Cooldowns carry over the gate (docs/75 section 2). The kind is kept to
    // check that the slot holds the same skill.
    public sealed partial class AbilityRuntime
    {
        internal ClimbStateData.AbilityData CaptureClimb() => new ClimbStateData.AbilityData
        {
            held = true,
            kind = (int)Kind,
            cooldownBits = ClimbBits.Of(Cooldown),
            remainingBits = ClimbBits.Of(Remaining),
            activeLeftBits = ClimbBits.Of(ActiveLeft),
            usesMade = UsesMade
        };

        internal void RestoreClimb(ClimbStateData.AbilityData data)
        {
            if (!data.held || data.kind != (int)Kind)
                throw new InvalidOperationException($"The checkpoint's skill is {(AbilityKind)data.kind}, this slot's {Kind}.");
            float cooldown = ClimbBits.Float(data.cooldownBits), remaining = ClimbBits.Float(data.remainingBits),
                active = ClimbBits.Float(data.activeLeftBits);
            if (!(cooldown > 0f) || float.IsInfinity(cooldown) || float.IsNaN(remaining) || remaining < 0f || float.IsNaN(active) ||
                active < 0f || data.usesMade < 0)
                throw new ArgumentOutOfRangeException(nameof(data));
            Cooldown = cooldown;
            Remaining = remaining;
            ActiveLeft = active;
            UsesMade = data.usesMade;
        }
    }
}
