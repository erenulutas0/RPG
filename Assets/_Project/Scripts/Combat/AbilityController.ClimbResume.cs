using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 15 (development/resume.txt): what the hero's skills did over the climb before its gate, for run_end's
    // keys alone. The skills themselves are restored apart (AbilityRuntime.RestoreClimb).
    public sealed partial class AbilityController
    {
        internal void CaptureClimb(ClimbStateData.CountersData data)
        {
            data.kitSkillDealtBits = ClimbBits.Of(KitSkillDealt);
            data.retortCashedBits = ClimbBits.Of(RetortCashed);
            data.barrageShells = BarrageShells;
            data.barrageHits = BarrageHits;
            data.barrageDealtBits = ClimbBits.Of(BarrageDealt);
            data.anchorDealtBits = ClimbBits.Of(AnchorDealt);
            data.flareDealtBits = ClimbBits.Of(FlareDealt);
            data.dashesMade = DashesMade;
        }

        internal void RestoreClimb(ClimbStateData.CountersData data)
        {
            KitSkillDealt = ClimbBits.Sum(data.kitSkillDealtBits);
            RetortCashed = ClimbBits.Sum(data.retortCashedBits);
            BarrageShells = ClimbBits.Count(data.barrageShells);
            BarrageHits = ClimbBits.Count(data.barrageHits);
            BarrageDealt = ClimbBits.Sum(data.barrageDealtBits);
            AnchorDealt = ClimbBits.Sum(data.anchorDealtBits);
            FlareDealt = ClimbBits.Sum(data.flareDealtBits);
            DashesMade = ClimbBits.Count(data.dashesMade);
        }
    }
}
