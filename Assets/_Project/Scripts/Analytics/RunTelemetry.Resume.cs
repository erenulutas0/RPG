using System;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Analytics
{
    // docs/75 section 13 (step 2d, development/resume.txt only): the run's counters carried through the gate's checkpoint, so
    // a climb killed and resumed reports one run. CaptureClimb writes them at the gate (CombatSetup.CaptureClimbState); the
    // resume hands them to Resume(runId, floor, carried), which sets them back before run_resume is written.
    //
    // The times across a kill: the run's clock stops at the checkpoint (the gate's Descend) and goes on at the resume. The
    // wall-clock gap between the kill and the next launch counts nowhere, not as background either, and neither does the
    // play between the Descend and the kill: that floor is played again from its start, as the run's state is, and only
    // the killed part's run_interrupted holds its seconds.
    public sealed partial class RunTelemetry
    {
        // The resumed offer's index (UpgradeOffer.Index) the killed launch already wrote upgrade_offered for; -1 for none.
        private int _offerReportedBeforeResume = -1;

        // The counters as they stand: every one run_end and first_death read over the whole run, the floor's since its last
        // floor_complete (the checkpoint and descent before the floor below count in it), and the offer still open whose
        // upgrade_offered is written. Not held where nothing is recorded (before Begin, after the run's end).
        internal ClimbStateData.TelemetryData CaptureClimb()
        {
            var data = new ClimbStateData.TelemetryData();
            if (!IsRecording)
                return data;
            data.held = true;
            data.kills = _kills;
            data.floorsCompleted = _floorsCompleted;
            data.roomsCompleted = _roomsCompleted;
            data.floorRoomsCompleted = _floorRoomsCompleted;
            data.hordeKills = _hordeKills;
            data.activeBits = ClimbBits.OfDouble(_runTime.Active);
            data.choiceBits = ClimbBits.OfDouble(_runTime.Choice);
            data.pauseBits = ClimbBits.OfDouble(_runTime.Pause);
            data.backgroundBits = ClimbBits.OfDouble(RunBackgroundSeconds());
            data.floorActiveBits = ClimbBits.OfDouble(_floorTime.Active);
            data.floorChoiceBits = ClimbBits.OfDouble(_floorTime.Choice);
            data.floorPauseBits = ClimbBits.OfDouble(_floorTime.Pause);
            data.burnSeen = _burnSeen;
            data.burnKills = _burnKills;
            data.burnSpreads = _burnSpreads;
            data.bleedsOpened = _bleedsOpened;
            data.bleedKills = _bleedKills;
            data.dashTurned = _dashTurned;
            data.dashSlamsTurned = _dashSlamsTurned;
            data.dashHoldBits = ClimbBits.OfDouble(_dashHold);
            data.skillUses = (int[])_skillUses.Clone();
            data.lifetimeRunKnown = _lifetimeRun.HasValue;
            data.lifetimeRun = _lifetimeRun ?? 0;
            UpgradeOffer open = _upgrades.CurrentOffer;
            data.offerReported = open != null && ReferenceEquals(open, _reportedOffer) ? open.Index : -1;
            return data;
        }

        // Counters no run can hold (a damaged or hand-edited checkpoint): refused before the run's log begins.
        private static void CheckCarried(ClimbStateData.TelemetryData data)
        {
            if (data.kills < 0 || data.floorsCompleted < 0 || data.roomsCompleted < 0 || data.floorRoomsCompleted < 0 ||
                data.hordeKills < 0 || data.burnKills < 0 || data.burnSpreads < 0 || data.bleedsOpened < 0 || data.bleedKills < 0 ||
                data.dashTurned < 0 || data.dashSlamsTurned < 0 || data.lifetimeRun < 0)
                throw new ArgumentOutOfRangeException(nameof(data), "A carried counter is negative.");
            if (data.skillUses == null || data.skillUses.Length > SkillSlots)
                throw new ArgumentOutOfRangeException(nameof(data), "The carried skills' uses are not the run's slots.");
            for (int i = 0; i < data.skillUses.Length; i++)
                if (data.skillUses[i] < 0)
                    throw new ArgumentOutOfRangeException(nameof(data), "A carried skill's uses are negative.");
            if (!IsSeconds(data.activeBits) || !IsSeconds(data.choiceBits) || !IsSeconds(data.pauseBits) || !IsSeconds(data.backgroundBits) ||
                !IsSeconds(data.floorActiveBits) || !IsSeconds(data.floorChoiceBits) || !IsSeconds(data.floorPauseBits) ||
                !IsSeconds(data.dashHoldBits))
                throw new ArgumentOutOfRangeException(nameof(data), "A carried time is not a number of seconds.");
        }

        private static bool IsSeconds(long bits)
        {
            double seconds = ClimbBits.Double(bits);
            return !double.IsNaN(seconds) && !double.IsInfinity(seconds) && seconds >= 0d;
        }

        private void SetCarried(ClimbStateData.TelemetryData data)
        {
            _kills = data.kills;
            _floorsCompleted = data.floorsCompleted;
            _roomsCompleted = data.roomsCompleted;
            _floorRoomsCompleted = data.floorRoomsCompleted;
            _hordeKills = data.hordeKills;
            _runTime.Active = ClimbBits.Double(data.activeBits);
            _runTime.Choice = ClimbBits.Double(data.choiceBits);
            _runTime.Pause = ClimbBits.Double(data.pauseBits);
            _backgroundSeconds = ClimbBits.Double(data.backgroundBits);
            _floorTime.Active = ClimbBits.Double(data.floorActiveBits);
            _floorTime.Choice = ClimbBits.Double(data.floorChoiceBits);
            _floorTime.Pause = ClimbBits.Double(data.floorPauseBits);
            _burnSeen = data.burnSeen;
            _burnKills = data.burnKills;
            _burnSpreads = data.burnSpreads;
            _bleedsOpened = data.bleedsOpened;
            _bleedKills = data.bleedKills;
            _dashTurned = data.dashTurned;
            _dashSlamsTurned = data.dashSlamsTurned;
            _dashHold = ClimbBits.Double(data.dashHoldBits);
            Array.Clear(_skillUses, 0, _skillUses.Length);
            Array.Copy(data.skillUses, _skillUses, data.skillUses.Length);
            _lifetimeRun = data.lifetimeRunKnown ? data.lifetimeRun : (long?)null;
            _offerReportedBeforeResume = data.offerReported;
        }
    }
}
