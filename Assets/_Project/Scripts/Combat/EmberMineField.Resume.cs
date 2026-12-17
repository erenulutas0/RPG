using System;
using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: the Ember Mines' field at the gate. Its mines go out with their floor (Clear), but the count of
    // mines laid runs on across the climb, and it is the next spot's turn (EmberMineRule.Spot): a field begun again at 0
    // would lay the resumed floor's mines elsewhere. Found by the proof, not in docs/75 section 2's list.
    public sealed partial class EmberMineField
    {
        internal ClimbStateData.MinesData CaptureClimb()
        {
            if (Count > 0)
                throw new InvalidOperationException("Mines lie on the floor: a checkpoint is written after they go out.");
            return new ClimbStateData.MinesData { held = true, laid = Laid, expired = Expired, replaced = Replaced };
        }

        internal void RestoreClimb(ClimbStateData.MinesData data)
        {
            if (!data.held || data.laid < 0 || data.expired < 0 || data.replaced < 0)
                throw new ArgumentOutOfRangeException(nameof(data));
            Count = 0;
            Laid = data.laid;
            Expired = data.expired;
            Replaced = data.replaced;
        }
    }
}
