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

    void InsertSession(SessionRecord session);
    SessionRecord? FindSession(string tokenHash);
    void RevokeSession(string tokenHash, DateTimeOffset at);
    void RevokeSessions(string playerId, DateTimeOffset at);

    void InsertFight(FightRecord fight);
    void InsertFightSide(FightSideRecord side);
    FightRecord? FindFight(string fightId);
    IReadOnlyList<FightSideRecord> FightSides(string fightId);
    long CountFights();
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

// A session: the SHA-256 of its token, whose player, until when; RevokedAt once revoked.
public sealed record SessionRecord(string TokenHash, string PlayerId, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt = null);

// A fight row; its two sides are FightSideRecords written in the same transaction.
public sealed record FightRecord(string FightId, string AttackerId, string? DefenderId, DateTimeOffset FoughtAt);

// Side 0 is the attacker, 1 the defender. BuildJson is the side's build as ids (a BuildData).
public sealed record FightSideRecord(string FightId, int Side, string BuildJson);
