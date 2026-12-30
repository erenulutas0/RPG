// The first phone, as it went out (docs/273). Never edited: PhoneOne/README.md.
#nullable disable
#pragma warning disable
using System;

namespace PhoneOne.Contracts
{
    // Every error the server answers: a stable code the phone translates, and an English message for logs and people
    // (docs/73 section 2). The HTTP status says the class of the error; the code says which one.
    [Serializable]
    public sealed class ErrorReply
    {
        public string code = "";
        public string message = "";
    }

    // The stable codes. A code, once shipped, never changes meaning; new ones are added, old ones are never reused.
    public static class ErrorCodes
    {
        // 400: the request is malformed: missing fields, bad hex, a body the server cannot read.
        public const string BadRequest = "bad_request";
        // 401: no token, or a token that is wrong, expired or revoked; or wrong account credentials.
        public const string Unauthorized = "unauthorized";
        // 401 to a Play Games sign-in: the code was good, and no account is linked to that Play Games account (any more).
        public const string PlayGamesUnlinked = "play_games_unlinked";
        // 404: the thing asked for does not exist (or is not the caller's to see).
        public const string NotFound = "not_found";
        // 409: an Idempotency-Key reused with a different request.
        public const string IdempotencyConflict = "idempotency_conflict";
        // 409: a save uploaded on a revision that is no longer the newest; the reply carries both headers.
        public const string SaveConflict = "save_conflict";
        // 409: the Play Games account is already linked to another player.
        public const string PlayGamesTaken = "play_games_taken";
        // 413: a body over the endpoint's limit (a save over 512 KB).
        public const string PayloadTooLarge = "payload_too_large";
        // Task 20: twenty accepted save uploads a UTC day for an account (429, not retried; tomorrow again).
        public const string UploadQuota = "upload_quota";
        // Task 20: the database is past its ceiling - new accounts and uploads are refused (503, not retried); fights go on.
        public const string StorageFull = "storage_full";
        // 422: a ranked build the rules refuse: an unknown id, a weapon the hero cannot carry, wrong skills or lines, a
        // handicap. Refused, never repaired.
        public const string InvalidBuild = "invalid_build";
        // 422: a fight against someone not in the player's current offer.
        public const string OpponentNotOffered = "opponent_not_offered";
        // 422: no defence set yet, so the player cannot be offered or fight.
        public const string NoDefence = "no_defence";
        // 426: the app, its arena rules version or its rules hash is not one this server plays; the phone must update.
        public const string UpdateRequired = "update_required";
        // 429: today's five tickets are spent.
        public const string TicketEmpty = "ticket_empty";
        // 429: too many requests from this token or address.
        public const string RateLimited = "rate_limited";
        // 503: the database is busy; retry with backoff.
        public const string Busy = "busy";
        // 500: anything else. The message never carries internals.
        public const string Internal = "internal";

        // Every code above, for tests and for the phone's translation table.
        public static readonly string[] All =
        {
            BadRequest, Unauthorized, PlayGamesUnlinked, NotFound, IdempotencyConflict, SaveConflict, PlayGamesTaken, PayloadTooLarge, UploadQuota, StorageFull, InvalidBuild,
            OpponentNotOffered, NoDefence, UpdateRequired, TicketEmpty, RateLimited, Busy, Internal,
        };
    }
}
