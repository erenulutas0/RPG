using System;
using Cryptforge.Core;

namespace Cryptforge.Economy
{
    // docs/75 section 10: the drops' serial and the magnet at the gate. The drops themselves are swept as the floor clears,
    // so none lies at a gate; the serial goes on, so the magnet's first serial still means what it meant.
    public sealed partial class GroundDrops
    {
        internal ClimbStateData.DropsData CaptureClimb() => new ClimbStateData.DropsData
        {
            added = _added,
            magnetFrom = _magnetFrom,
            pickupRadiusBits = ClimbBits.Of(PickupRadius),
            magnetRadiusBits = ClimbBits.Of(MagnetRadius)
        };

        internal void RestoreClimb(ClimbStateData.DropsData data)
        {
            if (_drops.Count > 0)
                throw new InvalidOperationException("Drops lie on the ground: a resume restores none.");
            if (data.added < 0 || data.magnetFrom < 0 || data.magnetFrom > data.added)
                throw new ArgumentOutOfRangeException(nameof(data));
            _added = data.added;
            _magnetFrom = data.magnetFrom;
            SetPickupRadius(ClimbBits.Float(data.pickupRadiusBits));
            float magnet = ClimbBits.Float(data.magnetRadiusBits);
            if (float.IsNaN(magnet) || float.IsInfinity(magnet) || magnet < 0f)
                throw new ArgumentOutOfRangeException(nameof(data));
            MagnetRadius = magnet;
        }
    }
}
