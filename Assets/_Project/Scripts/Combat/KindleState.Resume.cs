using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: the Beaconkeeper's kindling at the gate - the stacks and the shots - set back. Its target is an
    // enemy of the floor above, gone with it: the next shot finds a new target and starts the stacks again, as it would have.
    public sealed partial class KindleState
    {
        internal ClimbStateData.KindleData CaptureClimb() => new ClimbStateData.KindleData
        {
            held = true, stacks = Stacks, kindledShots = KindledShots
        };

        internal void RestoreClimb(ClimbStateData.KindleData data)
        {
            _target = null;
            Stacks = data.stacks;
            KindledShots = data.kindledShots;
        }
    }
}
