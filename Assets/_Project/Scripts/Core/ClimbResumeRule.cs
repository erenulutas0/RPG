using System.Linq;
using Cryptforge.Progression;

namespace Cryptforge.Core
{
    // docs/75 sections 8, 14 and 15: whether the profile in hand lets this checkpoint's climb go on, one body for the scene
    // (CombatSetup.ResumeProblem) and the checks. The profile's climb ledger (ProfileGear.ClimbSeed) names the climb it banks:
    // another climb's would bank the resumed floors' loot again, and an ended one's is over. A profile read back at a revision
    // below the one the checkpoint saw is an older copy - every save since failed, or the file was damaged and the backup is a
    // save behind - whose ledger may name the climb before this one: the climb goes on, and what the copy lacks comes from the
    // checkpoint, the loot and gold from RunBank.RestoreClimb and the rest from RestoreProfile.
    public static class ClimbResumeRule
    {
        public static void CaptureProfile(PlayerProfile profile, int revision, ClimbStateData state)
        {
            state.profileRevision = revision;
            state.unlockedHeroIds = profile.UnlockedHeroIds.ToArray();
        }

        // What an older copy lacks of the gates above the resumed floor: their depth record and the heroes they unlocked.
        // Nothing for a profile that is not older.
        public static void RestoreProfile(PlayerProfile profile, int revision, ClimbStateData state, int floor, DifficultyTier tier)
        {
            if (revision >= state.profileRevision)
                return;
            if (floor > 1)
                profile.RecordFloorCleared(floor - 1, tier, state.placesNewFloors);
            foreach (string heroId in state.unlockedHeroIds)
                profile.UnlockHero(heroId);
        }

        // Why the climb of this seed cannot go on, or null. revision: that profile's (ProfileStore.RevisionInHand: a profile a
        // save of this session could not write is newer than the disk's, not older than the checkpoint).
        public static string LedgerProblem(ProfileGear gear, int revision, int seed, ClimbStateData state)
        {
            if (gear.ClimbSeed == seed)
                return gear.ClimbEnded ? "the profile's climb ledger says the climb ended" : null;
            return revision < state.profileRevision ? null : "the profile's climb ledger is another climb's";
        }
    }
}
