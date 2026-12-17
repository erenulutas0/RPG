using Cryptforge.Core;

namespace Cryptforge.Progression
{
    // docs/75 section 10: a stat's three sums captured as they stand and set back, the value recomputed through the one body
    // AddModifier uses (Recompute). The sums are what the picks added in their order; set back by their bits they are the
    // same sums, so no pick is replayed.
    public sealed partial class ModifiableStat
    {
        internal ClimbStateData.StatData CaptureClimb() => new ClimbStateData.StatData
        {
            flatBits = ClimbBits.Of(_flat), percentBits = ClimbBits.Of(_percent), factorBits = ClimbBits.Of(_factor)
        };

        internal void RestoreClimb(ClimbStateData.StatData data)
        {
            _flat = ClimbBits.Float(data.flatBits);
            _percent = ClimbBits.Float(data.percentBits);
            _factor = ClimbBits.Float(data.factorBits);
            Recompute();
        }
    }
}
