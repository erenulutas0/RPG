namespace Cryptforge.Server.Rules;

// Every piece of SQL sits behind this one interface (docs/73 section 2). The host has one implementation, SQLite; tests
// use it on a temporary file. A request is one call of Read or Write, and one call is one transaction: everything the
// work did is committed together or not at all.
public interface IStore
{
    // A read-only transaction.
    T Read<T>(Func<IStoreSession, T> work);

    // A write transaction (SQLite's BEGIN IMMEDIATE). Throws StoreBusyException when the database stays locked past the
    // store's patience; the host answers that as 503 "busy".
    T Write<T>(Func<IStoreSession, T> work);

    // The same for a request: it waits for its turn without holding a thread, and leaves the queue when cancelled. Work
    // that has begun is never cut short.
    Task<T> WriteAsync<T>(Func<IStoreSession, T> work, CancellationToken cancellation) => Task.FromResult(Write(work));
}

// What a transaction can do. It grows task by task; each method is one statement or a few, never business rules.
public interface IStoreSession
{
    void InsertPlayer(PlayerRecord player);
    PlayerRecord? FindPlayer(string playerId);
    long CountPlayers();
    void SetDisplayName(string playerId, string displayName);
    // The player linked to a Play Games id's hash, or null.
    string? FindPlayerByPlayGames(string playGamesIdHash);
    void SetPlayGames(string playerId, string playGamesIdHash);
    // For the operator (Admin's find-player and show-player): at most `limit` players whose name holds the part, compared by
    // DisplayNames.Folded, a whole name first.
    IReadOnlyList<PlayerFacts> FindPlayersByName(string part, int limit);
    PlayerFacts? FactsOf(string playerId);
    // Removes every row of the player (task 05): its sessions and its own fights go; a fight it shared with another
    // player stays in that player's history with this side nameless. False when there was no such player.
    bool DeletePlayer(string playerId);

    void InsertSession(SessionRecord session);
    SessionRecord? FindSession(string tokenHash);
    void RevokeSession(string tokenHash, DateTimeOffset at);
    void RevokeSessions(string playerId, DateTimeOffset at);
    // The new secret's hash; the Play Games link is dropped with the old secret.
    bool SetSecretHash(string playerId, string secretHash);

    // The save backup (task 06): revisions of the game's save, newest last; only the newest few are kept.
    SaveRecord? NewestSave(string playerId);
    SaveRecord? FindSave(string playerId, long revision, bool withData);
    IReadOnlyList<SaveRecord> ListSaves(string playerId);
    void InsertSave(SaveRecord save);
    // Deletes all but the newest `keep` revisions of the player's save.
    void PruneSaves(string playerId, int keep);

    // The ranked defence (task 07): one per player, stored as ids, re-resolved at every fight. Setting one also gives
    // the player a rating if it has none (task 09).
    void SetDefence(DefenceRecord defence);
    DefenceRecord? FindDefence(string playerId);

    // Ranked tickets used on a UTC day ("yyyy-MM-dd").
    int TicketsUsed(string playerId, string day);
    // Uses one more ticket on the day and returns how many are now used.
    int UseTicket(string playerId, string day);

    // The hidden rating (task 09). Every player with a defence has one.
    RatingRecord? FindRating(string playerId);
    void SetRating(RatingRecord rating);
    // Creates a new player's rating when it has none.
    void EnsureRating(string playerId);
    // Players with a defence whose rating is near: up to `perSide` at or above and `perSide` below, never `excludeId`.
    IReadOnlyList<Matchmaking.Candidate> NearbyRatings(double rating, string excludeId, int perSide);

    // The player's current offer (task 09), or null.
    OfferRecord? FindOffer(string playerId);
    void SetOffer(OfferRecord offer);

    // Leagues (task 10). A player's tier and the season it was set in (null when it never played a week).
    (int league, int season)? FindLeague(string playerId);
    void SetLeague(string playerId, int league, int season);
    LeagueMemberRecord? FindMember(string playerId, string week);
    // Joins the week's first group of the league with room (up to `groupSize`), opening a new group when all are full.
    LeagueMemberRecord JoinGroup(string playerId, string week, int league, int groupSize);
    void AddResult(string playerId, string week, int points, int wins, int losses, int draws);
    IReadOnlyList<LeagueMemberRecord> GroupMembers(string groupId);

    // Everyone who played in a league in any week from `firstWeek` to `lastWeek` (week keys, inclusive).
    IReadOnlyList<string> PlayersOfWeeks(string firstWeek, string lastWeek);

    // Every week the player played in a league, oldest first (for the export).
    IReadOnlyList<LeagueMemberRecord> PlayerWeeks(string playerId);
    // The week's groups and their leagues, in group order.
    IReadOnlyList<(string groupId, int league)> Groups(string week);
    // Weeks before `before` that have members and are not closed yet, oldest first.
    IReadOnlyList<string> OpenWeeks(string before);
    bool IsWeekClosed(string week);
    void CloseWeek(string week, DateTimeOffset at);

    // The rewards ledger (task 10): one claim per player, kind and period; collected once.
    void InsertClaim(ClaimRecord claim);
    IReadOnlyList<ClaimRecord> ListClaims(string playerId, bool uncollectedOnly);
    ClaimRecord? FindClaim(string playerId, string claimId);
    void MarkCollected(string claimId, DateTimeOffset at);

    void InsertFight(FightRecord fight);
    void InsertFightSide(FightSideRecord side);
    FightRecord? FindFight(string fightId);
    IReadOnlyList<FightSideRecord> FightSides(string fightId);
    long CountFights();
    // The player's fights, newest first, from the player's side.
    IReadOnlyList<FightListItem> ListFights(string playerId);

    // One page of the same list, in the same order: the fights after (foughtAt, fightId), at most `limit`.
    IReadOnlyList<FightListItem> ListFightsAfter(string playerId, DateTimeOffset? foughtAt, string? fightId, int limit);
    // Retention (task 13): deletes fights fought before a moment, with their matches, sides and keys; how many.
    int DeleteFightsBefore(DateTimeOffset before);

    // At most `limit` of the fights before `before`, the oldest first: retention's batch (task 20).
    int DeleteFightsBefore(DateTimeOffset before, int limit);

    // The save quota (task 20): accepted uploads on a UTC day.
    int UploadsOn(string playerId, string day);
    void CountUpload(string playerId, string day);
    // Names drawn again on a UTC day (DisplayNames.DrawsPerDay). The name an account begins with is not counted.
    int NamesDrawnOn(string playerId, string day);
    void CountNameDrawn(string playerId, string day);
    // Retention: the days' own rows - tickets used, offers, uploads and names counted - of every UTC day before `today`; none is read
    // once its day is over. How many went.
    int DeletePastDays(string today);
    // When anyone last did anything here: the newest fight, sign-in or account.
    DateTimeOffset? LastSeen();
    // What the retention's clock watch last found (ClockWatch): the wall clock it trusted, and whether it waits; null before its first turn.
    (DateTimeOffset? Trusted, bool Waits)? Clock();
    void KeepClock(DateTimeOffset? trusted, bool waits);

    // Sessions that can never be used again (expired or signed out), except each player's newest, which dates its last
    // sign-in for the idle-account retention.
    int DeleteSpentSessions(DateTimeOffset now);
    // Accounts to remove: created before `unusedBefore` with no defence, save or fight; with no defence and no fight (saves
    // only) and the last activity - the later of the last sign-in (or creation, when none) and the last save upload -
    // before `savesOnlyIdleBefore` (task 42g, T36); or whose last activity is before `idleBefore`.
    IReadOnlyList<string> DeadAccounts(DateTimeOffset unusedBefore, DateTimeOffset savesOnlyIdleBefore, DateTimeOffset idleBefore);
    // Deletes the player only when the rule above still holds for it, asked inside this write. False when it no longer
    // does (it signed in or uploaded since the list was read) or there was no such player.
    bool DeleteDeadAccount(string playerId, DateTimeOffset unusedBefore, DateTimeOffset savesOnlyIdleBefore, DateTimeOffset idleBefore);
    // Every fight between two players (no rival, no deleted side) since a moment: the abuse report's input (task 12).
    IReadOnlyList<AbuseSignals.Fight> PlayerFightsSince(DateTimeOffset since);

    // A fight's match (task 07): what replays it and what the phone plays.
    void InsertMatch(MatchRecord match);
    MatchRecord? FindMatch(string fightId);

    // The Idempotency-Key of a fight request (task 07): the same key twice is one fight and one ticket.
    FightKeyRecord? FindFightKey(string playerId, string key);
    void InsertFightKey(FightKeyRecord key);
}

// The store gave up waiting for a lock. Safe to retry with backoff.
public sealed class StoreBusyException : Exception
{
    public StoreBusyException(Exception inner) : base("The database is busy.", inner)
    {
    }
}

// SecretHash is the SHA-256 of the player's secret (Credentials.Hash); PlayGamesIdHash the SHA-256 of the linked Play
// Games id, or null. Neither is ever the clear value.
public sealed record PlayerRecord(string PlayerId, string DisplayName, DateTimeOffset CreatedAt, string SecretHash = "",
    string? PlayGamesIdHash = null);

// What the operator sees of a player: no credential, not even its hash. LastSignIn is null for one that never signed in;
// Fights counts both sides, LastFightBegun only the player's own attacks (being attacked is no sign of its owner).
public sealed record PlayerFacts(string PlayerId, string DisplayName, DateTimeOffset CreatedAt, DateTimeOffset? LastSignIn,
    bool PlayGamesLinked, long Saves, DateTimeOffset? LastUpload, long Fights, DateTimeOffset? LastFightBegun);

// A session: the SHA-256 of its token, whose player, until when; RevokedAt once revoked.
public sealed record SessionRecord(string TokenHash, string PlayerId, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt = null);

// A fight row; its two sides are FightSideRecords written in the same transaction. AttackerId or DefenderId is null
// when that player deleted their account, or (DefenderIsRival) when the defender was a generated rival. Winner is the
// winning side, 0 the attacker and 1 the defender, or -1 for a draw (still level after five rounds).
public sealed record FightRecord(string FightId, string? AttackerId, string? DefenderId, DateTimeOffset FoughtAt,
    bool DefenderIsRival = false, int Winner = 0);

// One fight as a player's history lists it. OpponentName is the rival's name for a rival, null for a deleted player.
public sealed record FightListItem(string FightId, DateTimeOffset FoughtAt, int Side, bool Won, string? OpponentName,
    bool OpponentIsRival, bool Draw = false);

// A fight's match: the seed the server drew, the rules it was fought under (version and content hash, 16 hex digits),
// the match's fingerprint (16 hex digits), the rounds each side won, the "why" (comma-separated stable ids), the event
// log (EventLogCodec, LogVersion) and a rival's display name (null for a player).
public sealed record MatchRecord(string FightId, int Seed, int RulesVersion, string RulesHash, string Fingerprint,
    int AttackerRounds, int DefenderRounds, string Why, int LogVersion, byte[] EventLog, string? RivalName);

// An Idempotency-Key: whose, the key, the SHA-256 of the request it came with, and the fight it made.
public sealed record FightKeyRecord(string PlayerId, string Key, string RequestHash, string FightId, DateTimeOffset CreatedAt);

// Side 0 is the attacker, 1 the defender. BuildJson is the side's build as ids (a BuildData).
public sealed record FightSideRecord(string FightId, int Side, string BuildJson);

// One revision of a player's save. Data is the save's bytes (empty when a listing leaves them out); Sha256 is its hash
// in 64 lower-case hex digits.
public sealed record SaveRecord(string PlayerId, long Revision, int Size, string Sha256, DateTimeOffset UploadedAt, byte[] Data);

// A player's ranked defence: the BuildData as JSON, its content hash (16 hex digits), the rules version it was set
// under (kept for audits; the fight re-resolves it under its own rules) and when.
public sealed record DefenceRecord(string PlayerId, string BuildJson, string BuildHash, int RulesVersion, DateTimeOffset UpdatedAt);

// A hidden Glicko-2 rating, how many rated fights it has had and the UTC day of the last.
public sealed record RatingRecord(string PlayerId, Glicko Glicko, int Games, string? LastDay);

// A player's offer: its id, the UTC day and time it was made, the offered ids in order, those already fought, and every
// id offered to the player on that day (so a refresh never brings one back).
public sealed record OfferRecord(string PlayerId, string OfferId, string Day, DateTimeOffset OfferedAt, IReadOnlyList<string> Opponents,
    IReadOnlyList<string> Fought, IReadOnlyList<string> OfferedToday);

// A player's membership in a week's group, and its results that week.
public sealed record LeagueMemberRecord(string PlayerId, string Week, int League, string GroupId, int Points, int Wins, int Losses, int Draws);

// A reward claim: kind "week" or "season", the period ("2026-12-14" or "season-1"), the items ("forge_seal:2,..."),
// when it was made and when the phone collected it.
public sealed record ClaimRecord(string ClaimId, string PlayerId, string Kind, string Period, string Items, DateTimeOffset CreatedAt,
    DateTimeOffset? CollectedAt);
