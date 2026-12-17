using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: a dash at the gate - its travel and guard left, the guard read for the frame, the heading and the
    // dashes made - set back as they stood.
    public sealed partial class HeroDash
    {
        internal ClimbStateData.DashData CaptureClimb() => new ClimbStateData.DashData
        {
            held = true,
            travelLeftBits = ClimbBits.Of(TravelLeft),
            guardLeftBits = ClimbBits.Of(GuardLeft),
            guarded = Guarded,
            headingXBits = ClimbBits.Of(HeadingX),
            headingYBits = ClimbBits.Of(HeadingY),
            dashes = Dashes
        };

        internal void RestoreClimb(ClimbStateData.DashData data)
        {
            TravelLeft = ClimbBits.Float(data.travelLeftBits);
            GuardLeft = ClimbBits.Float(data.guardLeftBits);
            Guarded = data.guarded;
            HeadingX = ClimbBits.Float(data.headingXBits);
            HeadingY = ClimbBits.Float(data.headingYBits);
            Dashes = data.dashes;
        }
    }
}
