using System;
using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: the pit's clock at the gate. Made once a run, it runs on across the gate (docs/75 section 2).
    public sealed partial class PitEruptionClock
    {
        internal int CaptureClimb() => ClimbBits.Of(Seconds);

        internal void RestoreClimb(int secondsBits)
        {
            float seconds = ClimbBits.Float(secondsBits);
            if (float.IsNaN(seconds) || seconds < 0f || seconds >= PitEruptionRule.Period)
                throw new ArgumentOutOfRangeException(nameof(secondsBits));
            Seconds = seconds;
        }
    }
}
