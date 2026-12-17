using System;
using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 11 (step 2b): the chests at the gate and set back on a resumed climb. The index is the chests' stream
    // across the climb (ChestRule.RewardFor and the book's draw read it), so the resumed floor's chests hold what the uncut
    // climb's would; the counters are the run's report's. A chest left closed at the gate is not kept: the resumed floor
    // enters without the descent's wait, and its first room places its own chest at once (the uncut climb's does so a
    // second later). Section 10's table left this MonoBehaviour's state out; the simulation carries its own stand-in.
    public sealed partial class ChestSpawner
    {
        // The chests placed so far in this run, counted across floors (-1: none), for tests.
        internal int ChestIndex => _chestIndex;

        internal ClimbStateData.ChestData CaptureClimb() => new ClimbStateData.ChestData
        {
            held = true, index = _chestIndex, opened = ChestsOpened, booksTaken = BooksTaken
        };

        // Before the resumed floor's first encounter. A checkpoint written without a spawner holds none: nothing is set.
        internal void RestoreClimb(ClimbStateData.ChestData data)
        {
            if (data == null || !data.held)
                return;
            if (data.index < -1 || data.opened < 0 || data.booksTaken < 0)
                throw new ArgumentOutOfRangeException(nameof(data));
            _chestIndex = data.index;
            ChestsOpened = data.opened;
            BooksTaken = data.booksTaken;
        }
    }
}
