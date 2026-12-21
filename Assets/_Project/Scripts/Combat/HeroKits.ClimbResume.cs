using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 16 (development/resume.txt): what each hero's kit did over the climb before its gate, for run_end's keys
    // alone, into the checkpoint and back. What the fight reads (the retort's bank, the kindling) is RetortState's and
    // KindleState's own; the enemy marked is gone with its floor.
    public abstract partial class HeroKit
    {
        internal virtual void CaptureClimb(ClimbStateData.CountersData data) => data.passiveKills = PassiveKills;

        internal virtual void RestoreClimb(ClimbStateData.CountersData data) => PassiveKills = ClimbBits.Count(data.passiveKills);
    }

    public sealed partial class BastionKit
    {
        internal override void CaptureClimb(ClimbStateData.CountersData data)
        {
            base.CaptureClimb(data);
            data.armourPreventedBits = ClimbBits.Of(ArmourPrevented);
            data.retortDealtBits = ClimbBits.Of(RetortDealt);
        }

        internal override void RestoreClimb(ClimbStateData.CountersData data)
        {
            base.RestoreClimb(data);
            ArmourPrevented = ClimbBits.Sum(data.armourPreventedBits);
            RetortDealt = ClimbBits.Sum(data.retortDealtBits);
        }
    }

    public sealed partial class VoltwrightKit
    {
        internal override void CaptureClimb(ClimbStateData.CountersData data)
        {
            base.CaptureClimb(data);
            data.arcJumps = ArcJumps;
            data.arcDealtBits = ClimbBits.Of(ArcDealt);
            data.overclockSecondsBits = ClimbBits.Of(OverclockSeconds);
        }

        internal override void RestoreClimb(ClimbStateData.CountersData data)
        {
            base.RestoreClimb(data);
            ArcJumps = ClimbBits.Count(data.arcJumps);
            ArcDealt = ClimbBits.Sum(data.arcDealtBits);
            OverclockSeconds = ClimbBits.Sum(data.overclockSecondsBits);
        }
    }

    public sealed partial class BeaconkeeperKit
    {
        internal override void CaptureClimb(ClimbStateData.CountersData data)
        {
            base.CaptureClimb(data);
            data.kindleDealtBits = ClimbBits.Of(KindleDealt);
            data.marks = Marks;
            data.markDealtBits = ClimbBits.Of(MarkDealt);
            data.markedKills = MarkedKills;
        }

        internal override void RestoreClimb(ClimbStateData.CountersData data)
        {
            base.RestoreClimb(data);
            KindleDealt = ClimbBits.Sum(data.kindleDealtBits);
            Marks = ClimbBits.Count(data.marks);
            MarkDealt = ClimbBits.Sum(data.markDealtBits);
            MarkedKills = ClimbBits.Count(data.markedKills);
        }
    }
}
