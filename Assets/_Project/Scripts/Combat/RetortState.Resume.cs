using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: the Bastion's halo at the gate - the bank, all it has banked and the flares - set back as it stood.
    public sealed partial class RetortState
    {
        internal ClimbStateData.RetortData CaptureClimb() => new ClimbStateData.RetortData
        {
            held = true, bankBits = ClimbBits.Of(Bank), bankedBits = ClimbBits.Of(Banked), flares = Flares
        };

        internal void RestoreClimb(ClimbStateData.RetortData data)
        {
            Bank = ClimbBits.Float(data.bankBits);
            Banked = ClimbBits.Float(data.bankedBits);
            Flares = data.flares;
        }
    }
}
