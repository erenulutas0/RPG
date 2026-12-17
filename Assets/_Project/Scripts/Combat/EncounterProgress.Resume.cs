using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: the encounters begun over the climb and the last one's clock and hits, set back as they stood.
    public sealed partial class EncounterProgress
    {
        internal ClimbStateData.EncounterData CaptureClimb() => new ClimbStateData.EncounterData
        {
            encounterNumber = EncounterNumber,
            hitsTaken = HitsTaken,
            elapsedBits = ClimbBits.Of(Elapsed),
            cleared = IsCleared,
            waitedBits = ClimbBits.Of(_waited)
        };

        internal void RestoreClimb(ClimbStateData.EncounterData data)
        {
            EncounterNumber = data.encounterNumber;
            HitsTaken = data.hitsTaken;
            Elapsed = ClimbBits.Float(data.elapsedBits);
            IsCleared = data.cleared;
            _waited = ClimbBits.Float(data.waitedBits);
        }
    }
}
