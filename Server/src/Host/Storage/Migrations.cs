namespace Cryptforge.Server.Host.Storage;

// The schema, as numbered migrations. The database's PRAGMA user_version is the number of the last one applied; each
// migration runs in its own transaction with the version bump, so a crash leaves the database at a whole version.
// Never edit a shipped migration: add the next one.
public static class Migrations
{
    // RebuildsTables: the migration rebuilds a table (new table, copy, drop, rename), so it runs with foreign keys off
    // and checks them all before it commits.
    public sealed record Migration(int Version, string Description, string Sql, bool RebuildsTables = false);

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
        new Migration(3, "accounts: secret hashes, the Play Games link, sessions", """
            ALTER TABLE players ADD COLUMN secret_hash TEXT NOT NULL DEFAULT '';
            ALTER TABLE players ADD COLUMN play_games_hash TEXT;
            CREATE UNIQUE INDEX players_play_games ON players(play_games_hash) WHERE play_games_hash IS NOT NULL;
            CREATE TABLE sessions (
                token_hash    TEXT PRIMARY KEY NOT NULL,
                player_id     TEXT NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                created_at    TEXT NOT NULL,
                expires_at    TEXT NOT NULL,
                revoked_at    TEXT
            ) STRICT;
            CREATE INDEX sessions_player ON sessions(player_id);
            """),
        // A deleted player's side stays in other players' history as a nameless fighter (task 05): the player columns
        // become nullable. The fight also records who won and whether its defender was a generated rival.
        new Migration(4, "fights: nullable sides for deleted players, the winner, the rival flag", """
            CREATE TABLE fights_rebuilt (
                fight_id            TEXT PRIMARY KEY NOT NULL,
                attacker_id         TEXT REFERENCES players(player_id),
                defender_id         TEXT REFERENCES players(player_id),
                defender_is_rival   INTEGER NOT NULL DEFAULT 0 CHECK (defender_is_rival IN (0, 1)),
                winner              INTEGER NOT NULL DEFAULT 0 CHECK (winner IN (0, 1)),
                fought_at           TEXT NOT NULL
            ) STRICT;
            INSERT INTO fights_rebuilt (fight_id, attacker_id, defender_id, defender_is_rival, winner, fought_at)
                SELECT fight_id, attacker_id, defender_id, CASE WHEN defender_id IS NULL THEN 1 ELSE 0 END, 0, fought_at FROM fights;
            DROP TABLE fights;
            ALTER TABLE fights_rebuilt RENAME TO fights;
            CREATE INDEX fights_attacker ON fights(attacker_id, fought_at);
            CREATE INDEX fights_defender ON fights(defender_id, fought_at);
            """, RebuildsTables: true),
        new Migration(5, "the save backup", """
            CREATE TABLE saves (
                player_id     TEXT NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                revision      INTEGER NOT NULL CHECK (revision >= 1),
                size          INTEGER NOT NULL,
                sha256        TEXT NOT NULL,
                uploaded_at   TEXT NOT NULL,
                data          BLOB NOT NULL,
                PRIMARY KEY (player_id, revision)
            ) STRICT;
            """),
        new Migration(6, "ranked defences and tickets", """
            CREATE TABLE defences (
                player_id     TEXT PRIMARY KEY NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                build_json    TEXT NOT NULL,
                build_hash    TEXT NOT NULL,
                rules_version INTEGER NOT NULL,
                updated_at    TEXT NOT NULL
            ) STRICT;
            CREATE TABLE tickets (
                player_id     TEXT NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                day           TEXT NOT NULL,
                used          INTEGER NOT NULL CHECK (used >= 0),
                PRIMARY KEY (player_id, day)
            ) STRICT;
            """),
        // A best of three can end level after five rounds (the core's draw), so the winner may be -1; each fight gets
        // its match and the Idempotency-Keys that made it.
        new Migration(7, "fights may be drawn; matches; idempotency keys", """
            CREATE TABLE fights_rebuilt (
                fight_id            TEXT PRIMARY KEY NOT NULL,
                attacker_id         TEXT REFERENCES players(player_id),
                defender_id         TEXT REFERENCES players(player_id),
                defender_is_rival   INTEGER NOT NULL DEFAULT 0 CHECK (defender_is_rival IN (0, 1)),
                winner              INTEGER NOT NULL DEFAULT 0 CHECK (winner IN (-1, 0, 1)),
                fought_at           TEXT NOT NULL
            ) STRICT;
            INSERT INTO fights_rebuilt SELECT fight_id, attacker_id, defender_id, defender_is_rival, winner, fought_at FROM fights;
            DROP TABLE fights;
            ALTER TABLE fights_rebuilt RENAME TO fights;
            CREATE INDEX fights_attacker ON fights(attacker_id, fought_at);
            CREATE INDEX fights_defender ON fights(defender_id, fought_at);
            CREATE TABLE matches (
                fight_id            TEXT PRIMARY KEY NOT NULL REFERENCES fights(fight_id) ON DELETE CASCADE,
                seed                INTEGER NOT NULL,
                rules_version       INTEGER NOT NULL,
                rules_hash          TEXT NOT NULL,
                fingerprint         TEXT NOT NULL,
                attacker_rounds     INTEGER NOT NULL,
                defender_rounds     INTEGER NOT NULL,
                why                 TEXT NOT NULL,
                log_version         INTEGER NOT NULL,
                event_log           BLOB NOT NULL,
                rival_name          TEXT
            ) STRICT;
            CREATE TABLE fight_keys (
                player_id           TEXT NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                idem_key            TEXT NOT NULL,
                request_hash        TEXT NOT NULL,
                fight_id            TEXT NOT NULL REFERENCES fights(fight_id) ON DELETE CASCADE,
                created_at          TEXT NOT NULL,
                PRIMARY KEY (player_id, idem_key)
            ) STRICT;
            """, RebuildsTables: true),
        new Migration(8, "hidden ratings and offers", """
            CREATE TABLE ratings (
                player_id     TEXT PRIMARY KEY NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                rating        REAL NOT NULL,
                deviation     REAL NOT NULL,
                volatility    REAL NOT NULL,
                games         INTEGER NOT NULL,
                last_day      TEXT
            ) STRICT;
            CREATE INDEX ratings_rating ON ratings(rating);
            CREATE TABLE offers (
                player_id     TEXT PRIMARY KEY NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                offer_id      TEXT NOT NULL,
                day           TEXT NOT NULL,
                offered_at    TEXT NOT NULL,
                opponents     TEXT NOT NULL,
                fought        TEXT NOT NULL,
                offered_today TEXT NOT NULL
            ) STRICT;
            """),
        new Migration(9, "leagues, seasons and the rewards ledger", """
            CREATE TABLE player_leagues (
                player_id     TEXT PRIMARY KEY NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                league        INTEGER NOT NULL,
                season        INTEGER NOT NULL
            ) STRICT;
            CREATE TABLE league_groups (
                group_id      TEXT PRIMARY KEY NOT NULL,
                week          TEXT NOT NULL,
                league        INTEGER NOT NULL,
                members       INTEGER NOT NULL
            ) STRICT;
            CREATE INDEX league_groups_week ON league_groups(week, league);
            CREATE TABLE league_members (
                player_id     TEXT NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                week          TEXT NOT NULL,
                league        INTEGER NOT NULL,
                group_id      TEXT NOT NULL REFERENCES league_groups(group_id),
                points        INTEGER NOT NULL,
                wins          INTEGER NOT NULL,
                losses        INTEGER NOT NULL,
                draws         INTEGER NOT NULL,
                PRIMARY KEY (player_id, week)
            ) STRICT;
            CREATE INDEX league_members_group ON league_members(group_id);
            CREATE INDEX league_members_week ON league_members(week);
            CREATE TABLE weeks_closed (
                week          TEXT PRIMARY KEY NOT NULL,
                closed_at     TEXT NOT NULL
            ) STRICT;
            CREATE TABLE claims (
                claim_id      TEXT PRIMARY KEY NOT NULL,
                player_id     TEXT NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                kind          TEXT NOT NULL,
                period        TEXT NOT NULL,
                items         TEXT NOT NULL,
                created_at    TEXT NOT NULL,
                collected_at  TEXT,
                UNIQUE (player_id, kind, period)
            ) STRICT;
            """),
        new Migration(10, "the save quota's daily count; fights by time for retention's batches", """
            CREATE TABLE upload_days (
                player_id     TEXT NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                day           TEXT NOT NULL,
                uploads       INTEGER NOT NULL,
                PRIMARY KEY (player_id, day)
            ) STRICT;
            CREATE INDEX fights_fought_at ON fights(fought_at);
            """),
        new Migration(11, "fight keys by fight: a fight's delete finds its key without scanning every key", """
            CREATE INDEX fight_keys_fight ON fight_keys(fight_id);
            """),
        new Migration(12, "the clock the retention last trusted, and whether it waits: a restart must not forget it", """
            CREATE TABLE clock (
                id            INTEGER PRIMARY KEY NOT NULL CHECK (id = 1),
                trusted_at    TEXT,
                waits         INTEGER NOT NULL
            ) STRICT;
            """),
        new Migration(13, "how many names a player drew today", """
            CREATE TABLE name_days (
                player_id     TEXT NOT NULL REFERENCES players(player_id) ON DELETE CASCADE,
                day           TEXT NOT NULL,
                names         INTEGER NOT NULL,
                PRIMARY KEY (player_id, day)
            ) STRICT;
            """),
    };

    public static int Latest => All[^1].Version;
}
