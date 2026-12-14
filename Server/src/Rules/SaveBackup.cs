namespace Cryptforge.Server.Rules;

// The save backup (docs/73 task 06): the game's save as an opaque blob with a revision. An upload names the revision it
// was based on; the server takes it only when that is still the newest, so no phone ever overwrites a revision it has
// not seen. Otherwise the answer is a conflict with both headers, and the player chooses. Only the newest five are kept.
public static class SaveBackup
{
    public const int MaxBytes = 512 * 1024;
    public const int Keep = 5;
    // Task 20 (docs/73 section 5, T36): twenty accepted uploads a UTC day for each account (Server:Limits:UploadsPerDay).
    public const int UploadsPerDay = 20;

    public enum Outcome
    {
        // Stored as the next revision.
        Accepted,
        // The same bytes on the same base are already the newest: a retry whose first answer was lost. Nothing new.
        AlreadyStored,
        // The base is not the newest revision: the player must choose.
        Conflict,
        // Task 20: the account's uploads for the UTC day are spent (UploadsPerDay); nothing stored.
        OverQuota,
    }

    // newest: the player's newest stored revision (null when there is none). Returns the outcome and, when accepted,
    // the revision the upload becomes.
    public static (Outcome outcome, long revision) Decide(SaveRecord? newest, long baseRevision, string uploadSha256)
    {
        long current = newest?.Revision ?? 0;
        if (baseRevision == current)
            return (Outcome.Accepted, current + 1);
        if (newest is not null && baseRevision == current - 1 &&
            string.Equals(newest.Sha256, uploadSha256, StringComparison.Ordinal))
            return (Outcome.AlreadyStored, current);
        return (Outcome.Conflict, current);
    }
}
