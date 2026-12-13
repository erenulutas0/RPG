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

public sealed record PlayerRecord(string PlayerId, string DisplayName, DateTimeOffset CreatedAt);

// A fight row; its two sides are FightSideRecords written in the same transaction.
public sealed record FightRecord(string FightId, string AttackerId, string? DefenderId, DateTimeOffset FoughtAt);

// Side 0 is the attacker, 1 the defender. BuildJson is the side's build as ids (a BuildData).
public sealed record FightSideRecord(string FightId, int Side, string BuildJson);
