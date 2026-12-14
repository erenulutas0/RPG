namespace Cryptforge.Server.Host.Storage;

// The schema, as numbered migrations. The database's PRAGMA user_version is the number of the last one applied; each
// migration runs in its own transaction with the version bump, so a crash leaves the database at a whole version.
// Never edit a shipped migration: add the next one.
public static class Migrations
{
    public sealed record Migration(int Version, string Description, string Sql);

    public static readonly IReadOnlyList<Migration> All = new[]
    {
        new Migration(1, "players", """
            CREATE TABLE players (
                player_id     TEXT PRIMARY KEY NOT NULL,
                display_name  TEXT NOT NULL,
                created_at    TEXT NOT NULL
            ) STRICT;
            """),
        new Migration(2, "fights and their two sides", """
            CREATE TABLE fights (
                fight_id      TEXT PRIMARY KEY NOT NULL,
                attacker_id   TEXT NOT NULL REFERENCES players(player_id),
                defender_id   TEXT REFERENCES players(player_id),
                fought_at     TEXT NOT NULL
            ) STRICT;
            CREATE INDEX fights_attacker ON fights(attacker_id, fought_at);
            CREATE INDEX fights_defender ON fights(defender_id, fought_at);
            CREATE TABLE fight_sides (
                fight_id      TEXT NOT NULL REFERENCES fights(fight_id) ON DELETE CASCADE,
                side          INTEGER NOT NULL CHECK (side IN (0, 1)),
                build_json    TEXT NOT NULL,
                PRIMARY KEY (fight_id, side)
            ) STRICT;
            """),
    };

    public static int Latest => All[^1].Version;
}
