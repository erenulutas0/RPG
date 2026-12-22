using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 16 (development/resume.txt): what docs/70's shared weapons did over the climb before its gate, for
    // run_end's keys alone. The Ember Mines' field is restored apart (EmberMineField.RestoreClimb).
    public sealed partial class SharedWeaponsKit
    {
        internal void CaptureClimb(ClimbStateData.CountersData data)
        {
            data.anvilDazed = AnvilDazed;
            data.anvilDazeSecondsBits = ClimbBits.Of(AnvilDazeSeconds);
            data.lancePierced = LancePierced;
            data.minesLaid = MinesLaid;
            data.minesBurst = MinesBurst;
            data.mineCaught = MineCaught;
        }

        internal void RestoreClimb(ClimbStateData.CountersData data)
        {
            AnvilDazed = ClimbBits.Count(data.anvilDazed);
            AnvilDazeSeconds = ClimbBits.Sum(data.anvilDazeSecondsBits);
            LancePierced = ClimbBits.Count(data.lancePierced);
            MinesLaid = ClimbBits.Count(data.minesLaid);
            MinesBurst = ClimbBits.Count(data.minesBurst);
            MineCaught = ClimbBits.Count(data.mineCaught);
        }
    }
}
