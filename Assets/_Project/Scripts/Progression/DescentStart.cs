using System;
using Cryptforge.Core;

namespace Cryptforge.Progression
{
    // The map a run starts on (MapChoiceView, docs/53): the Foundry (floor 1), the Quicksilver Vaults (floor 2) or the
    // Gloam Gardens (floor 3). A hero that starts deeper is given the power it would typically have on arriving there by
    // the stairs: the level the simulation's careful pilot reaches by then, with every level-up of it still to choose, so
    // the existing level-up panel offers them one after another before the first wave. The offers are the run's own
    // (RunRandom by the run's seed and the offer's index), so the same seed offers the same cards.
    //
    // The levels are the Descent simulation's (Tests/Support/DescentSimulation*.cs, FoundryBatchReport with FOUNDRY_FLOORS=4,
    // FOUNDRY_COHORTS=1, FOUNDRY_LEVERS=0, FOUNDRY_REALISM=typical, seeds 1-200, on 2026-11-14's floors): the level a run
    // carries down its checkpoint, the careful cohort with a typical human's hands, both heroes pooled, P50 -
    //   floor 2: 31 (393 runs; P25 30, range 29-33; every cohort but the auto-farmer 30),
    //   floor 3: 44 (385 runs; range 42-46; every cohort but the auto-farmer 44).
    // Per hero, now that each run picks its hero beside its map (re-run the same day, docs/53): floor 2 the Vanguard 31 and
    // Ilya 30 (both P25-P75 30-31), floor 3 both 44 - one level apart at most, inside the spread, so both share these.
    // No gold comes with it: a run's gold buys nothing during the run and is banked into the profile's forge gold as the run
    // ends, so the gold a hero would have carried down would be forge gold the player never earned.
    public static class DescentStart
    {
        public const int FirstFloor = 1;
        // The deepest map a run may start on; the finale is never a start.
        public const int DeepestStart = 3;
        // The Descent's last floor, the finale (floors 1-3, then the Final Swarm): walking out of it completes the Descent,
        // which opens the next difficulty tier (ProfileTiers, docs/54 section 21).
        public const int FinaleFloor = 4;
        public const int FloorTwoArrivalLevel = 31;
        public const int FloorThreeArrivalLevel = 44;
        // docs/71 M3 (development/floors-4-5.txt): with the new floors placed the climb is six stages - floors 1-3, the Choir
        // of Gears (4), the Ashen Observatory (5), then the finale (6) - and the map choice offers starts down to floor 5.
        // Their arrival levels are docs/71 section 10.4's (B0b at x1.05, NewFloorsPlacedResearch on seeds 1-2000, docs/53's
        // method: the careful pilot's level as it walks down the checkpoint, both heroes pooled, P50): floor 4 53 (P25-P75
        // 52-54), floor 5 60 (60-62) - B0's to a level, every cohort's alike.
        public const int PlacedDeepestStart = 5;
        public const int PlacedFinaleFloor = 6;
        public const int FloorFourArrivalLevel = 53;
        public const int FloorFiveArrivalLevel = 60;

        // Whether a run may be asked to start on this floor.
        public static bool IsStart(int floorNumber) => floorNumber >= FirstFloor && floorNumber <= DeepestStart;

        // The same with the new floors placed (floorsPlaced: docs/71 M3's switch on) or not.
        public static bool IsStart(int floorNumber, bool floorsPlaced) =>
            floorNumber >= FirstFloor && floorNumber <= DeepestStartOf(floorsPlaced);

        // The deepest start: floor 3, or floor 5 with the new floors placed.
        public static int DeepestStartOf(bool floorsPlaced) => floorsPlaced ? PlacedDeepestStart : DeepestStart;

        // The Descent's last floor: the finale at floor 4, or at floor 6 with the new floors placed.
        public static int FinaleFloorOf(bool floorsPlaced) => floorsPlaced ? PlacedFinaleFloor : FinaleFloor;

        // Whether a floor cleared on the chain completes the climb: its finale cleared - floor 4 as shipped, floor 6 with
        // the new floors placed (docs/71 13.7). The one body every reader of "the Descent completed" asks (the profile's
        // records, the walk-out, the save's migration), so neither chain reads the other's floor 4 as its finale.
        public static bool CompletesClimb(int floorCleared, bool floorsPlaced) => floorCleared >= FinaleFloorOf(floorsPlaced);

        // The floor a clear on the chain writes into the shipped chain's depth record (PlayerProfile.DeepestFloorCleared,
        // ProfileTiers.DeepestFloorCleared(tier)), which every shipped reader takes in the shipped numbering (floor 4 the
        // finale): as shipped, the floor itself; with the new floors placed, floors 1-3 (the same floors on both chains)
        // themselves, the finale the shipped finale, and the Choir of Gears and the Ashen Observatory nothing (0) - they are
        // no floor of the shipped climb, and their clears are kept in the placed chain's own record.
        public static int ShippedRecordOf(int floorCleared, bool floorsPlaced)
        {
            if (!floorsPlaced || floorCleared <= DeepestStart)
                return floorCleared;
            return CompletesClimb(floorCleared, true) ? FinaleFloor : 0;
        }

        // The level a hero starting on this floor begins at: 0 (a fresh hero) on floor 1 or anything that is not a start.
        public static int CatchUpLevel(int startFloor)
        {
            switch (startFloor)
            {
                case 2: return FloorTwoArrivalLevel;
                case 3: return FloorThreeArrivalLevel;
                default: return 0;
            }
        }

        // The same with the new floors placed (floors 4 and 5 are starts then) or not (CatchUpLevel above).
        public static int CatchUpLevel(int startFloor, bool floorsPlaced)
        {
            if (!floorsPlaced)
                return CatchUpLevel(startFloor);
            switch (startFloor)
            {
                case 4: return FloorFourArrivalLevel;
                case 5: return FloorFiveArrivalLevel;
                default: return CatchUpLevel(startFloor);
            }
        }

        // Raises a fresh run to the start floor's level, its level-ups left to choose (RunState.PendingUpgrades), and
        // returns how many levels it gained. Nothing on floor 1, or once the run has ended or already stands that high.
        public static int CatchUp(RunState run, int startFloor) => CatchUp(run, startFloor, false);

        // The same with the new floors placed or not (CatchUpLevel(startFloor, floorsPlaced)).
        public static int CatchUp(RunState run, int startFloor, bool floorsPlaced)
        {
            if (run == null)
                throw new ArgumentNullException(nameof(run));
            int level = CatchUpLevel(startFloor, floorsPlaced);
            if (run.HasEnded || level <= run.Level)
                return 0;
            int before = run.Level;
            run.AddExperience(run.ExperienceToReach(level) - run.Experience);
            return run.Level - before;
        }
    }
}
