using System;
using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: the hero's health at the gate (there is no heal at the gate) and set back exactly, after the stat
    // sheet's binding has set the maximum: the health held, the maximum, armour's share, a ward still up, Phase Dash's guard
    // and the gear's healing factor. Changed is raised once, for whatever shows it.
    public sealed partial class HealthState
    {
        internal ClimbStateData.HealthData CaptureClimb() => new ClimbStateData.HealthData
        {
            maximumBits = ClimbBits.Of(Maximum),
            currentBits = ClimbBits.Of(Current),
            damageReductionBits = ClimbBits.Of(DamageReduction),
            wardBits = ClimbBits.Of(Ward),
            guarded = Guarded,
            healingReceivedBits = ClimbBits.Of(HealingReceived)
        };

        internal void RestoreClimb(ClimbStateData.HealthData data)
        {
            float maximum = ClimbBits.Float(data.maximumBits), current = ClimbBits.Float(data.currentBits);
            if (!(maximum > 0f) || float.IsInfinity(maximum) || !(current > 0f) || current > maximum)
                throw new ArgumentOutOfRangeException(nameof(data), "A resumed hero is alive, within its maximum.");
            Maximum = maximum;
            Current = current;
            SetDamageReduction(ClimbBits.Float(data.damageReductionBits));
            Ward = 0f;
            RaiseWard(ClimbBits.Float(data.wardBits));
            Guarded = data.guarded;
            SetHealingReceived(ClimbBits.Float(data.healingReceivedBits));
            Changed?.Invoke();
        }
    }
}
