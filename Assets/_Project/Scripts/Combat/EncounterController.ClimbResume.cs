using System;
using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 11 (step 2b): a climb resumed at its checkpoint's floor. Initialize enters that floor as a deeper start
    // does (DescentFloor: the floor of that number on the chain, the halls the floors above it add), with its first encounter
    // deferred. This sets back what a deeper start does not know: the floor the climb began on, the rooms its earlier floors
    // cleared, and the encounters begun over the climb with the last one's clock (EncounterProgress). Nothing is decided
    // again: the floor-kind decisions (a new floor, the open map, the Outworks) are floor 1's alone, and a deeper start
    // decides none of them.
    public sealed partial class EncounterController
    {
        // The halls the floors above floorNumber add to the round, as Initialize's deeper start counts them on this run's
        // chain: what a checkpoint of that floor must hold.
        internal int HallsBefore(int floorNumber)
        {
            if (_floor == null)
                return 0;
            DescentFloor(_floor, floorNumber, PlacesNewFloors, out _, out int halls);
            return halls;
        }

        internal ClimbStateData.EncounterData CaptureProgress() =>
            _fight != null ? _fight.CaptureClimb() : new ClimbStateData.EncounterData();

        // After Initialize at the checkpoint's floor and before its first encounter.
        internal void RestoreClimb(int startFloor, int roomsOnEarlierFloors, int hallsOnEarlierFloors,
            ClimbStateData.EncounterData progress)
        {
            if (_floorProgress == null || !_firstEncounterPending)
                throw new InvalidOperationException("A climb is restored after Initialize and before its first encounter.");
            if (startFloor < 1 || startFloor >= FloorNumber || roomsOnEarlierFloors < 0)
                throw new ArgumentOutOfRangeException(nameof(startFloor),
                    $"The climb began on floor {startFloor} with {roomsOnEarlierFloors} rooms behind it; this run is on floor {FloorNumber}.");
            if (hallsOnEarlierFloors != _hallsOnEarlierFloors)
                throw new InvalidOperationException(
                    $"The deeper start opened {_hallsOnEarlierFloors} halls; the checkpoint {hallsOnEarlierFloors}.");
            StartFloorNumber = startFloor;
            _roomsClearedOnEarlierFloors = roomsOnEarlierFloors;
            _fight.RestoreClimb(progress ?? throw new ArgumentNullException(nameof(progress)));
        }
    }
}
