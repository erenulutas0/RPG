using System;
using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: the movement budget at the gate - the bar's length and what it holds - set back after the stat
    // sheet's binding. Changed is raised once, for whatever shows it.
    public sealed partial class HeroStamina
    {
        internal ClimbStateData.StaminaData CaptureClimb() => new ClimbStateData.StaminaData
        {
            barBits = ClimbBits.Of(Bar), currentBits = ClimbBits.Of(Current)
        };

        internal void RestoreClimb(ClimbStateData.StaminaData data)
        {
            float bar = ClimbBits.Float(data.barBits), current = ClimbBits.Float(data.currentBits);
            if (!(bar > 0f) || float.IsInfinity(bar) || float.IsNaN(current) || current < 0f || current > bar)
                throw new ArgumentOutOfRangeException(nameof(data));
            Bar = bar;
            Current = current;
            Changed?.Invoke();
        }
    }
}
