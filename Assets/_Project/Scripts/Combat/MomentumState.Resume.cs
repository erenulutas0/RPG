using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: the Riftblade's stride at the gate - the units walked, the clock since the last primed crit and
    // the crits spent - set back as they stood. Quicksilver Flurry's runtime is handed to it afresh by whoever builds the run.
    public sealed partial class MomentumState
    {
        internal ClimbStateData.MomentumData CaptureClimb() => new ClimbStateData.MomentumData
        {
            held = true, walkedBits = ClimbBits.Of(Walked), sinceSpentBits = ClimbBits.Of(SinceSpent), spent = Spent
        };

        internal void RestoreClimb(ClimbStateData.MomentumData data)
        {
            Walked = ClimbBits.Float(data.walkedBits);
            SinceSpent = ClimbBits.Float(data.sinceSpentBits);
            Spent = data.spent;
        }
    }
}
