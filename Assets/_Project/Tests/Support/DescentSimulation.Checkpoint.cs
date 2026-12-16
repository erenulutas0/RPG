using System;

namespace Cryptforge.Tests
{
    // docs/75 (task 27): leave a climb at a gate and come back. A climb is played to a gate exactly as Play plays it (the
    // floors up to the gate, then the gate's Descend), written whole with GraphSnapshot, read back into a new object and
    // played on; the floors below the gate must be the uncut climb's, bit for bit. Play itself is untouched: the default
    // batch does not reach this file.
    internal static partial class DescentSimulation
    {
        // A climb stopped at a gate: the bytes a checkpoint holds, and the live objects the bytes refer to (GraphSnapshot's
        // externals: methods, runtime types and what the game's static fields hold, which a real resume finds in the build).
        public sealed class ClimbCheckpoint
        {
            public GraphSnapshot.Written Snapshot;
            public int Gate;
        }

        // The climb to the gate below floor `gate` (1 the first gate); null when the run ended before it.
        public static ClimbCheckpoint ClimbToGate(FoundryHero hero, int seed, FoundryLevers levers, int gate, FoundryFloor floor = null)
        {
            if (gate < 1)
                throw new ArgumentOutOfRangeException(nameof(gate));
            var run = new FoundryRun(hero ?? Vanguard(), floor ?? FoundryFloorOne(), levers ?? new FoundryLevers(), seed, null);
            return run.PlayToGate(gate) ? new ClimbCheckpoint { Snapshot = GraphSnapshot.Write(run), Gate = gate } : null;
        }

        // The climb read back from its checkpoint and played on: the floors below the gate, the first of them first.
        public static FoundryResult ResumeClimb(ClimbCheckpoint checkpoint)
        {
            var run = (FoundryRun)GraphSnapshot.Read(checkpoint.Snapshot);
            return run.Resume();
        }

        private sealed partial class FoundryRun
        {
            private FoundryResult _checkpointLast;
            private int _checkpointFloors;

            // Play's loop, stopped after the gate's Descend below floor `gate`.
            internal bool PlayToGate(int gate)
            {
                if (!BeginOpenMap() && !BeginOutworks())
                    AdvanceFloor();
                _checkpointLast = PlayFloor();
                _checkpointFloors = 1;
                for (int g = 1; g <= gate; g++)
                {
                    if (!(_checkpointFloors < _runLevers.Floors && _checkpointLast.Cleared && _authored.Next != null))
                        return false;
                    Descend();
                    if (g == gate)
                        return true;
                    _checkpointLast.NextFloor = PlayFloor();
                    _checkpointLast = _checkpointLast.NextFloor;
                    _checkpointFloors++;
                }
                return false;
            }

            // The rest of Play's loop from the floor below the gate.
            internal FoundryResult Resume()
            {
                FoundryResult below = PlayFloor();
                _checkpointLast.NextFloor = below;
                _checkpointLast = below;
                _checkpointFloors++;
                while (_checkpointFloors < _runLevers.Floors && _checkpointLast.Cleared && _authored.Next != null)
                {
                    Descend();
                    _checkpointLast.NextFloor = PlayFloor();
                    _checkpointLast = _checkpointLast.NextFloor;
                    _checkpointFloors++;
                }
                return below;
            }
        }
    }
}
