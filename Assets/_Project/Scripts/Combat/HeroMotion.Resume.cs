using System;
using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: where the hero stood at the gate and its walk, set back after the stat sheet's binding. A floor on
    // the same map starts where the hero held the gate; on another map the checkpoint holds that map's entry, where the
    // gate's Descend placed it.
    public sealed partial class HeroMotion
    {
        internal ClimbStateData.MotionData CaptureClimb() => new ClimbStateData.MotionData
        {
            xBits = ClimbBits.Of(X), yBits = ClimbBits.Of(Y), speedBits = ClimbBits.Of(Speed)
        };

        internal void RestoreClimb(ClimbStateData.MotionData data)
        {
            float x = ClimbBits.Float(data.xBits), y = ClimbBits.Float(data.yBits);
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
                throw new ArgumentOutOfRangeException(nameof(data));
            SetSpeed(ClimbBits.Float(data.speedBits));
            X = x;
            Y = y;
        }
    }
}
