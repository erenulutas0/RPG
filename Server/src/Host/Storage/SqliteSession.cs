using System.Globalization;
using Cryptforge.Server.Rules;
using Microsoft.Data.Sqlite;

namespace Cryptforge.Server.Host.Storage;

// One transaction's statements. Parameters always; times stored as ISO 8601 UTC text with milliseconds.
internal sealed class SqliteSession : IStoreSession
{
    private readonly SqliteConnection _connection;
    private readonly SqliteTransaction _transaction;

    public SqliteSession(SqliteConnection connection, SqliteTransaction transaction)
    {
        _connection = connection;
        _transaction = transaction;
    }

    public void InsertPlayer(PlayerRecord player) =>
        Execute("INSERT INTO players (player_id, display_name, created_at, secret_hash, play_games_hash) " +
                "VALUES ($id, $name, $at, $secret, $games);",
            ("$id", player.PlayerId), ("$name", player.DisplayName), ("$at", Time(player.CreatedAt)),
            ("$secret", player.SecretHash), ("$games", player.PlayGamesIdHash));

    public PlayerRecord? FindPlayer(string playerId)
    {
        using SqliteCommand command = Command(
            "SELECT player_id, display_name, created_at, secret_hash, play_games_hash FROM players WHERE player_id = $id;",
            ("$id", playerId));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read()
            ? new PlayerRecord(reader.GetString(0), reader.GetString(1), ParseTime(reader.GetString(2)), reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetString(4))
            : null;
    }

    public long CountPlayers() => Count("SELECT COUNT(*) FROM players;");

    public void SetDisplayName(string playerId, string displayName) =>
        Execute("UPDATE players SET display_name = $name WHERE player_id = $id;", ("$id", playerId), ("$name", displayName));

    public string? FindPlayerByPlayGames(string playGamesIdHash)
    {
        using SqliteCommand command = Command("SELECT player_id FROM players WHERE play_games_hash = $h;", ("$h", playGamesIdHash));
        return command.ExecuteScalar() as string;
    }

    public void SetPlayGames(string playerId, string playGamesIdHash) =>
        Execute("UPDATE players SET play_games_hash = $h WHERE player_id = $id;", ("$id", playerId), ("$h", playGamesIdHash));

    private const string Facts =
        "SELECT p.player_id, p.display_name, p.created_at, (SELECT MAX(x.created_at) FROM sessions x WHERE x.player_id = p.player_id), " +
        "p.play_games_hash IS NOT NULL, (SELECT COUNT(*) FROM saves s WHERE s.player_id = p.player_id), " +
        "(SELECT MAX(s.uploaded_at) FROM saves s WHERE s.player_id = p.player_id), " +
        "(SELECT COUNT(*) FROM fights f WHERE f.attacker_id = p.player_id OR f.defender_id = p.player_id), " +
        "(SELECT MAX(f.fought_at) FROM fights f WHERE f.attacker_id = p.player_id) FROM players p ";

    // Not LIKE: SQLite's folds ASCII letters only, and has wildcards.
    public IReadOnlyList<PlayerFacts> FindPlayersByName(string part, int limit)
    {
        _connection.CreateFunction("folded", (string name) => DisplayNames.Folded(name), isDeterministic: true);
        // The players first and the facts of those few after: not the facts of everyone.
        return ReadFacts("WHERE p.player_id IN (SELECT player_id FROM players WHERE instr(folded(display_name), $part) > 0 " +
                         "ORDER BY folded(display_name) <> $part, display_name, player_id LIMIT $limit) " +
                         "ORDER BY folded(p.display_name) <> $part, p.display_name, p.player_id;",
            ("$part", DisplayNames.Folded(part)), ("$limit", limit));
    }

    public PlayerFacts? FactsOf(string playerId) => ReadFacts("WHERE p.player_id = $id;", ("$id", playerId)).SingleOrDefault();

    private List<PlayerFacts> ReadFacts(string which, params (string name, object? value)[] parameters)
    {
        using SqliteCommand command = Command(Facts + which, parameters);
        using SqliteDataReader reader = command.ExecuteReader();
        DateTimeOffset? At(int column) => reader.IsDBNull(column) ? null : ParseTime(reader.GetString(column));
        var players = new List<PlayerFacts>();
        while (reader.Read())
        {
            players.Add(new PlayerFacts(reader.GetString(0), reader.GetString(1), ParseTime(reader.GetString(2)), At(3), reader.GetInt64(4) != 0,
                reader.GetInt64(5), At(6), reader.GetInt64(7), At(8)));
        }
        return players;
    }

    public void InsertSession(SessionRecord session) =>
        Execute("INSERT INTO sessions (token_hash, player_id, created_at, expires_at, revoked_at) VALUES ($t, $p, $c, $e, $r);",
            ("$t", session.TokenHash), ("$p", session.PlayerId), ("$c", Time(session.CreatedAt)), ("$e", Time(session.ExpiresAt)),
            ("$r", session.RevokedAt is { } r ? Time(r) : null));

    public SessionRecord? FindSession(string tokenHash)
    {
        using SqliteCommand command = Command(
            "SELECT token_hash, player_id, created_at, expires_at, revoked_at FROM sessions WHERE token_hash = $t;", ("$t", tokenHash));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read()
            ? new SessionRecord(reader.GetString(0), reader.GetString(1), ParseTime(reader.GetString(2)), ParseTime(reader.GetString(3)),
                reader.IsDBNull(4) ? null : ParseTime(reader.GetString(4)))
            : null;
    }

    public void RevokeSession(string tokenHash, DateTimeOffset at) =>
        Execute("UPDATE sessions SET revoked_at = $at WHERE token_hash = $t AND revoked_at IS NULL;", ("$t", tokenHash), ("$at", Time(at)));

    public void RevokeSessions(string playerId, DateTimeOffset at) =>
        Execute("UPDATE sessions SET revoked_at = $at WHERE player_id = $p AND revoked_at IS NULL;", ("$p", playerId), ("$at", Time(at)));

    public SaveRecord? NewestSave(string playerId) =>
        ReadSaves("SELECT player_id, revision, size, sha256, uploaded_at, x'' FROM saves WHERE player_id = $p " +
                  "ORDER BY revision DESC LIMIT 1;", ("$p", playerId)).FirstOrDefault();

    public SaveRecord? FindSave(string playerId, long revision, bool withData) =>
        ReadSaves($"SELECT player_id, revision, size, sha256, uploaded_at, {(withData ? "data" : "x''")} FROM saves " +
                  "WHERE player_id = $p AND revision = $r;", ("$p", playerId), ("$r", revision)).FirstOrDefault();

    public IReadOnlyList<SaveRecord> ListSaves(string playerId) =>
        ReadSaves("SELECT player_id, revision, size, sha256, uploaded_at, x'' FROM saves WHERE player_id = $p " +
                  "ORDER BY revision DESC;", ("$p", playerId));

    public void InsertSave(SaveRecord save) =>
        Execute("INSERT INTO saves (player_id, revision, size, sha256, uploaded_at, data) VALUES ($p, $r, $size, $sha, $at, $data);",
            ("$p", save.PlayerId), ("$r", save.Revision), ("$size", save.Size), ("$sha", save.Sha256),
            ("$at", Time(save.UploadedAt)), ("$data", save.Data));

    public void PruneSaves(string playerId, int keep) =>
        Execute("DELETE FROM saves WHERE player_id = $p AND revision NOT IN " +
                "(SELECT revision FROM saves WHERE player_id = $p ORDER BY revision DESC LIMIT $keep);",
            ("$p", playerId), ("$keep", keep));

    private List<SaveRecord> ReadSaves(string sql, params (string name, object? value)[] parameters)
    {
        using SqliteCommand command = Command(sql, parameters);
        using SqliteDataReader reader = command.ExecuteReader();
        var saves = new List<SaveRecord>();
        while (reader.Read())
        {
            saves.Add(new SaveRecord(reader.GetString(0), reader.GetInt64(1), reader.GetInt32(2), reader.GetString(3),
                ParseTime(reader.GetString(4)), (byte[])reader.GetValue(5)));
        }
        return saves;
    }

    // A player with a defence can be offered, so it always has a rating: the store keeps that true on every path.
    public void SetDefence(DefenceRecord defence)
    {
        Execute("INSERT INTO defences (player_id, build_json, build_hash, rules_version, updated_at) VALUES ($p, $b, $h, $v, $at) " +
                "ON CONFLICT (player_id) DO UPDATE SET build_json = $b, build_hash = $h, rules_version = $v, updated_at = $at;",
            ("$p", defence.PlayerId), ("$b", defence.BuildJson), ("$h", defence.BuildHash), ("$v", defence.RulesVersion),
            ("$at", Time(defence.UpdatedAt)));
        EnsureRating(defence.PlayerId);
    }

    public DefenceRecord? FindDefence(string playerId)
    {
        using SqliteCommand command = Command(
            "SELECT player_id, build_json, build_hash, rules_version, updated_at FROM defences WHERE player_id = $p;", ("$p", playerId));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read()
            ? new DefenceRecord(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3), ParseTime(reader.GetString(4)))
            : null;
    }

    public int TicketsUsed(string playerId, string day)
    {
        using SqliteCommand command = Command("SELECT used FROM tickets WHERE player_id = $p AND day = $d;", ("$p", playerId), ("$d", day));
        return command.ExecuteScalar() is long used ? (int)used : 0;
    }

    public int UseTicket(string playerId, string day)
    {
        using SqliteCommand command = Command(
            "INSERT INTO tickets (player_id, day, used) VALUES ($p, $d, 1) " +
            "ON CONFLICT (player_id, day) DO UPDATE SET used = used + 1 RETURNING used;", ("$p", playerId), ("$d", day));
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    public RatingRecord? FindRating(string playerId)
    {
        using SqliteCommand command = Command(
            "SELECT player_id, rating, deviation, volatility, games, last_day FROM ratings WHERE player_id = $p;", ("$p", playerId));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read()
            ? new RatingRecord(reader.GetString(0), new Glicko(reader.GetDouble(1), reader.GetDouble(2), reader.GetDouble(3)),
                reader.GetInt32(4), reader.IsDBNull(5) ? null : reader.GetString(5))
            : null;
    }

    public void SetRating(RatingRecord rating) =>
        Execute("INSERT INTO ratings (player_id, rating, deviation, volatility, games, last_day) VALUES ($p, $r, $d, $v, $g, $day) " +
                "ON CONFLICT (player_id) DO UPDATE SET rating = $r, deviation = $d, volatility = $v, games = $g, last_day = $day;",
            ("$p", rating.PlayerId), ("$r", rating.Glicko.Rating), ("$d", rating.Glicko.Deviation), ("$v", rating.Glicko.Volatility),
            ("$g", rating.Games), ("$day", rating.LastDay));

    public void EnsureRating(string playerId) =>
        Execute("INSERT INTO ratings (player_id, rating, deviation, volatility, games, last_day) VALUES ($p, $r, $d, $v, 0, NULL) " +
                "ON CONFLICT (player_id) DO NOTHING;",
            ("$p", playerId), ("$r", Glicko.New.Rating), ("$d", Glicko.New.Deviation), ("$v", Glicko.New.Volatility));

    public IReadOnlyList<Matchmaking.Candidate> NearbyRatings(double rating, string excludeId, int perSide)
    {
        var found = new List<Matchmaking.Candidate>(2 * perSide);
        foreach (string sql in new[]
                 {
                     "SELECT r.player_id, r.rating FROM ratings r JOIN defences d ON d.player_id = r.player_id " +
                     "WHERE r.rating >= $r AND r.player_id <> $x ORDER BY r.rating LIMIT $n;",
                     "SELECT r.player_id, r.rating FROM ratings r JOIN defences d ON d.player_id = r.player_id " +
                     "WHERE r.rating < $r AND r.player_id <> $x ORDER BY r.rating DESC LIMIT $n;",
                 })
        {
            using SqliteCommand command = Command(sql, ("$r", rating), ("$x", excludeId), ("$n", perSide));
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
                found.Add(new Matchmaking.Candidate(reader.GetString(0), reader.GetDouble(1)));
        }
        return found;
    }

    public OfferRecord? FindOffer(string playerId)
    {
        using SqliteCommand command = Command(
            "SELECT player_id, offer_id, day, offered_at, opponents, fought, offered_today FROM offers WHERE player_id = $p;", ("$p", playerId));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read()
            ? new OfferRecord(reader.GetString(0), reader.GetString(1), reader.GetString(2), ParseTime(reader.GetString(3)),
                List(reader.GetString(4)), List(reader.GetString(5)), List(reader.GetString(6)))
            : null;
    }

    public void SetOffer(OfferRecord offer) =>
        Execute("INSERT INTO offers (player_id, offer_id, day, offered_at, opponents, fought, offered_today) " +
                "VALUES ($p, $o, $day, $at, $opp, $f, $t) ON CONFLICT (player_id) DO UPDATE SET offer_id = $o, day = $day, " +
                "offered_at = $at, opponents = $opp, fought = $f, offered_today = $t;",
            ("$p", offer.PlayerId), ("$o", offer.OfferId), ("$day", offer.Day), ("$at", Time(offer.OfferedAt)),
            ("$opp", string.Join(",", offer.Opponents)), ("$f", string.Join(",", offer.Fought)), ("$t", string.Join(",", offer.OfferedToday)));

    public (int league, int season)? FindLeague(string playerId)
    {
        using SqliteCommand command = Command("SELECT league, season FROM player_leagues WHERE player_id = $p;", ("$p", playerId));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read() ? (reader.GetInt32(0), reader.GetInt32(1)) : null;
    }

    public void SetLeague(string playerId, int league, int season) =>
        Execute("INSERT INTO player_leagues (player_id, league, season) VALUES ($p, $l, $s) " +
                "ON CONFLICT (player_id) DO UPDATE SET league = $l, season = $s;", ("$p", playerId), ("$l", league), ("$s", season));

    public LeagueMemberRecord? FindMember(string playerId, string week) =>
        Members("SELECT player_id, week, league, group_id, points, wins, losses, draws FROM league_members " +
                "WHERE player_id = $p AND week = $w;", ("$p", playerId), ("$w", week)).FirstOrDefault();

    public LeagueMemberRecord JoinGroup(string playerId, string week, int league, int groupSize)
    {
        string? group;
        using (SqliteCommand open = Command("SELECT group_id FROM league_groups WHERE week = $w AND league = $l AND members < $n " +
                                            "ORDER BY group_id LIMIT 1;", ("$w", week), ("$l", league), ("$n", groupSize)))
            group = open.ExecuteScalar() as string;
        if (group is null)
        {
            long existing = Count2("SELECT COUNT(*) FROM league_groups WHERE week = $w AND league = $l;", ("$w", week), ("$l", league));
            group = $"g{week}-{league}-{existing:D4}";
            Execute("INSERT INTO league_groups (group_id, week, league, members) VALUES ($g, $w, $l, 0);",
                ("$g", group), ("$w", week), ("$l", league));
        }
        Execute("UPDATE league_groups SET members = members + 1 WHERE group_id = $g;", ("$g", group));
        Execute("INSERT INTO league_members (player_id, week, league, group_id, points, wins, losses, draws) " +
                "VALUES ($p, $w, $l, $g, 0, 0, 0, 0);", ("$p", playerId), ("$w", week), ("$l", league), ("$g", group));
        return new LeagueMemberRecord(playerId, week, league, group, 0, 0, 0, 0);
    }

    public void AddResult(string playerId, string week, int points, int wins, int losses, int draws) =>
        Execute("UPDATE league_members SET points = points + $pt, wins = wins + $w, losses = losses + $l, draws = draws + $d " +
                "WHERE player_id = $p AND week = $wk;",
            ("$p", playerId), ("$wk", week), ("$pt", points), ("$w", wins), ("$l", losses), ("$d", draws));

    public IReadOnlyList<string> PlayersOfWeeks(string firstWeek, string lastWeek)
    {
        using SqliteCommand command = Command("SELECT DISTINCT player_id FROM league_members WHERE week >= $a AND week <= $b ORDER BY player_id;",
            ("$a", firstWeek), ("$b", lastWeek));
        using SqliteDataReader reader = command.ExecuteReader();
        var ids = new List<string>();
        while (reader.Read())
            ids.Add(reader.GetString(0));
        return ids;
    }

    public IReadOnlyList<LeagueMemberRecord> PlayerWeeks(string playerId) =>
        Members("SELECT player_id, week, league, group_id, points, wins, losses, draws FROM league_members WHERE player_id = $p " +
                "ORDER BY week;", ("$p", playerId));

    public IReadOnlyList<LeagueMemberRecord> GroupMembers(string groupId) =>
        Members("SELECT player_id, week, league, group_id, points, wins, losses, draws FROM league_members WHERE group_id = $g " +
                "ORDER BY player_id;", ("$g", groupId));

    public IReadOnlyList<(string groupId, int league)> Groups(string week)
    {
        using SqliteCommand command = Command("SELECT group_id, league FROM league_groups WHERE week = $w ORDER BY group_id;", ("$w", week));
        using SqliteDataReader reader = command.ExecuteReader();
        var groups = new List<(string, int)>();
        while (reader.Read())
            groups.Add((reader.GetString(0), reader.GetInt32(1)));
        return groups;
    }

    public IReadOnlyList<string> OpenWeeks(string before)
    {
        using SqliteCommand command = Command(
            "SELECT DISTINCT week FROM league_groups WHERE week < $b AND week NOT IN (SELECT week FROM weeks_closed) ORDER BY week;",
            ("$b", before));
        using SqliteDataReader reader = command.ExecuteReader();
        var weeks = new List<string>();
        while (reader.Read())
            weeks.Add(reader.GetString(0));
        return weeks;
    }

    public bool IsWeekClosed(string week) => Count2("SELECT COUNT(*) FROM weeks_closed WHERE week = $w;", ("$w", week)) > 0;

    public void CloseWeek(string week, DateTimeOffset at) =>
        Execute("INSERT INTO weeks_closed (week, closed_at) VALUES ($w, $at);", ("$w", week), ("$at", Time(at)));

    public void InsertClaim(ClaimRecord claim) =>
        Execute("INSERT INTO claims (claim_id, player_id, kind, period, items, created_at, collected_at) " +
                "VALUES ($c, $p, $k, $per, $i, $at, NULL) ON CONFLICT (player_id, kind, period) DO NOTHING;",
            ("$c", claim.ClaimId), ("$p", claim.PlayerId), ("$k", claim.Kind), ("$per", claim.Period), ("$i", claim.Items),
            ("$at", Time(claim.CreatedAt)));

    public IReadOnlyList<ClaimRecord> ListClaims(string playerId, bool uncollectedOnly) =>
        Claims("SELECT claim_id, player_id, kind, period, items, created_at, collected_at FROM claims WHERE player_id = $p" +
               (uncollectedOnly ? " AND collected_at IS NULL" : "") + " ORDER BY created_at, claim_id;", ("$p", playerId));

    public ClaimRecord? FindClaim(string playerId, string claimId) =>
        Claims("SELECT claim_id, player_id, kind, period, items, created_at, collected_at FROM claims " +
               "WHERE player_id = $p AND claim_id = $c;", ("$p", playerId), ("$c", claimId)).FirstOrDefault();

    public void MarkCollected(string claimId, DateTimeOffset at) =>
        Execute("UPDATE claims SET collected_at = $at WHERE claim_id = $c AND collected_at IS NULL;", ("$c", claimId), ("$at", Time(at)));

    private List<LeagueMemberRecord> Members(string sql, params (string name, object? value)[] parameters)
    {
        using SqliteCommand command = Command(sql, parameters);
        using SqliteDataReader reader = command.ExecuteReader();
        var members = new List<LeagueMemberRecord>();
        while (reader.Read())
        {
            members.Add(new LeagueMemberRecord(reader.GetString(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3),
                reader.GetInt32(4), reader.GetInt32(5), reader.GetInt32(6), reader.GetInt32(7)));
        }
        return members;
    }

    private List<ClaimRecord> Claims(string sql, params (string name, object? value)[] parameters)
    {
        using SqliteCommand command = Command(sql, parameters);
        using SqliteDataReader reader = command.ExecuteReader();
        var claims = new List<ClaimRecord>();
        while (reader.Read())
        {
            claims.Add(new ClaimRecord(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
                ParseTime(reader.GetString(5)), reader.IsDBNull(6) ? null : ParseTime(reader.GetString(6))));
        }
        return claims;
    }

    private long Count2(string sql, params (string name, object? value)[] parameters)
    {
        using SqliteCommand command = Command(sql, parameters);
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static IReadOnlyList<string> List(string text) => text.Length == 0 ? Array.Empty<string>() : text.Split(',');

    public void InsertFight(FightRecord fight) =>
        Execute("INSERT INTO fights (fight_id, attacker_id, defender_id, defender_is_rival, winner, fought_at) " +
                "VALUES ($id, $a, $d, $rival, $winner, $at);",
            ("$id", fight.FightId), ("$a", fight.AttackerId), ("$d", fight.DefenderId), ("$rival", fight.DefenderIsRival ? 1 : 0),
            ("$winner", fight.Winner), ("$at", Time(fight.FoughtAt)));

    public void InsertFightSide(FightSideRecord side) =>
        Execute("INSERT INTO fight_sides (fight_id, side, build_json) VALUES ($id, $side, $build);",
            ("$id", side.FightId), ("$side", side.Side), ("$build", side.BuildJson));

    public FightRecord? FindFight(string fightId)
    {
        using SqliteCommand command = Command(
            "SELECT fight_id, attacker_id, defender_id, fought_at, defender_is_rival, winner FROM fights WHERE fight_id = $id;",
            ("$id", fightId));
        using SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        return new FightRecord(reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2), ParseTime(reader.GetString(3)), reader.GetInt32(4) == 1,
            reader.GetInt32(5));
    }

    public IReadOnlyList<FightSideRecord> FightSides(string fightId)
    {
        using SqliteCommand command = Command(
            "SELECT fight_id, side, build_json FROM fight_sides WHERE fight_id = $id ORDER BY side;", ("$id", fightId));
        using SqliteDataReader reader = command.ExecuteReader();
        var sides = new List<FightSideRecord>(2);
        while (reader.Read())
            sides.Add(new FightSideRecord(reader.GetString(0), reader.GetInt32(1), reader.GetString(2)));
        return sides;
    }

    public long CountFights() => Count("SELECT COUNT(*) FROM fights;");

    public IReadOnlyList<FightListItem> ListFights(string playerId) => ListFightsAfter(playerId, null, null, -1);

    public IReadOnlyList<FightListItem> ListFightsAfter(string playerId, DateTimeOffset? foughtAt, string? fightId, int limit)
    {
        // Newest first, ties by id; a page starts after the last one's (fought_at, fight_id). LIMIT -1 is no limit.
        using SqliteCommand command = Command(
            "SELECT f.fight_id, f.fought_at, CASE WHEN f.attacker_id = $p THEN 0 ELSE 1 END AS side, f.winner, " +
            "CASE WHEN f.attacker_id = $p THEN COALESCE(d.display_name, m.rival_name) ELSE a.display_name END, " +
            "CASE WHEN f.attacker_id = $p THEN f.defender_is_rival ELSE 0 END " +
            "FROM fights f LEFT JOIN players a ON a.player_id = f.attacker_id LEFT JOIN players d ON d.player_id = f.defender_id " +
            "LEFT JOIN matches m ON m.fight_id = f.fight_id " +
            "WHERE (f.attacker_id = $p OR f.defender_id = $p) " +
            "AND ($at IS NULL OR f.fought_at < $at OR (f.fought_at = $at AND f.fight_id > $id)) " +
            "ORDER BY f.fought_at DESC, f.fight_id LIMIT $limit;",
            ("$p", playerId), ("$at", foughtAt is null ? null : Time(foughtAt.Value)), ("$id", fightId ?? ""), ("$limit", limit));
        using SqliteDataReader reader = command.ExecuteReader();
        var items = new List<FightListItem>();
        while (reader.Read())
        {
            int side = reader.GetInt32(2);
            int winner = reader.GetInt32(3);
            items.Add(new FightListItem(reader.GetString(0), ParseTime(reader.GetString(1)), side, winner == side,
                reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetInt32(5) == 1, winner == -1));
        }
        return items;
    }

    public void InsertMatch(MatchRecord match) =>
        Execute("INSERT INTO matches (fight_id, seed, rules_version, rules_hash, fingerprint, attacker_rounds, defender_rounds, why, " +
                "log_version, event_log, rival_name) VALUES ($f, $seed, $v, $h, $fp, $ar, $dr, $why, $lv, $log, $rival);",
            ("$f", match.FightId), ("$seed", match.Seed), ("$v", match.RulesVersion), ("$h", match.RulesHash), ("$fp", match.Fingerprint),
            ("$ar", match.AttackerRounds), ("$dr", match.DefenderRounds), ("$why", match.Why), ("$lv", match.LogVersion),
            ("$log", match.EventLog), ("$rival", match.RivalName));

    public MatchRecord? FindMatch(string fightId)
    {
        using SqliteCommand command = Command(
            "SELECT fight_id, seed, rules_version, rules_hash, fingerprint, attacker_rounds, defender_rounds, why, log_version, " +
            "event_log, rival_name FROM matches WHERE fight_id = $f;", ("$f", fightId));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read()
            ? new MatchRecord(reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetString(3), reader.GetString(4),
                reader.GetInt32(5), reader.GetInt32(6), reader.GetString(7), reader.GetInt32(8), (byte[])reader.GetValue(9),
                reader.IsDBNull(10) ? null : reader.GetString(10))
            : null;
    }

    public FightKeyRecord? FindFightKey(string playerId, string key)
    {
        using SqliteCommand command = Command(
            "SELECT player_id, idem_key, request_hash, fight_id, created_at FROM fight_keys WHERE player_id = $p AND idem_key = $k;",
            ("$p", playerId), ("$k", key));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read()
            ? new FightKeyRecord(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), ParseTime(reader.GetString(4)))
            : null;
    }

    public void InsertFightKey(FightKeyRecord key) =>
        Execute("INSERT INTO fight_keys (player_id, idem_key, request_hash, fight_id, created_at) VALUES ($p, $k, $h, $f, $at);",
            ("$p", key.PlayerId), ("$k", key.Key), ("$h", key.RequestHash), ("$f", key.FightId), ("$at", Time(key.CreatedAt)));

    public int DeleteFightsBefore(DateTimeOffset before)
    {
        using SqliteCommand command = Command("DELETE FROM fights WHERE fought_at < $b;", ("$b", Time(before)));
        return command.ExecuteNonQuery();
    }

    public int DeleteSpentSessions(DateTimeOffset now)
    {
        using SqliteCommand command = Command(
            "DELETE FROM sessions WHERE (expires_at < $now OR revoked_at IS NOT NULL) " +
            "AND created_at < (SELECT MAX(x.created_at) FROM sessions x WHERE x.player_id = sessions.player_id);", ("$now", Time(now)));
        return command.ExecuteNonQuery();
    }

    public DateTimeOffset? LastSeen()
    {
        using SqliteCommand command = Command("SELECT MAX(t) FROM (SELECT MAX(fought_at) AS t FROM fights UNION ALL " +
                                              "SELECT MAX(created_at) FROM sessions UNION ALL SELECT MAX(created_at) FROM players);");
        return command.ExecuteScalar() is string at ? ParseTime(at) : null;
    }

    public (DateTimeOffset? Trusted, bool Waits)? Clock()
    {
        using SqliteCommand command = Command("SELECT trusted_at, waits FROM clock WHERE id = 1;");
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read() ? (reader.IsDBNull(0) ? null : ParseTime(reader.GetString(0)), reader.GetInt64(1) != 0) : null;
    }

    public void KeepClock(DateTimeOffset? trusted, bool waits) =>
        Execute("INSERT INTO clock (id, trusted_at, waits) VALUES (1, $t, $w) ON CONFLICT (id) DO UPDATE SET trusted_at = $t, waits = $w;",
            ("$t", trusted is null ? DBNull.Value : Time(trusted.Value)), ("$w", waits ? 1 : 0));

    public int DeletePastDays(string today)
    {
        int rows = 0;
        foreach (string table in new[] { "tickets", "offers", "upload_days", "name_days" })
        {
            using SqliteCommand command = Command($"DELETE FROM {table} WHERE day < $d;", ("$d", today));
            rows += command.ExecuteNonQuery();
        }
        return rows;
    }

    public int DeleteFightsBefore(DateTimeOffset before, int limit)
    {
        using SqliteCommand command = Command(
            "DELETE FROM fights WHERE fight_id IN (SELECT fight_id FROM fights WHERE fought_at < $b ORDER BY fought_at LIMIT $n);",
            ("$b", Time(before)), ("$n", limit));
        return command.ExecuteNonQuery();
    }

    public int UploadsOn(string playerId, string day)
    {
        using SqliteCommand command = Command("SELECT uploads FROM upload_days WHERE player_id = $p AND day = $d;", ("$p", playerId), ("$d", day));
        return command.ExecuteScalar() is long n ? (int)n : 0;
    }

    public void CountUpload(string playerId, string day)
    {
        Execute("INSERT INTO upload_days (player_id, day, uploads) VALUES ($p, $d, 1) " +
                "ON CONFLICT (player_id, day) DO UPDATE SET uploads = uploads + 1;", ("$p", playerId), ("$d", day));
        // Only today's count matters: yesterday's and older go.
        Execute("DELETE FROM upload_days WHERE player_id = $p AND day < $d;", ("$p", playerId), ("$d", day));
    }

    public int NamesDrawnOn(string playerId, string day)
    {
        using SqliteCommand command = Command("SELECT names FROM name_days WHERE player_id = $p AND day = $d;", ("$p", playerId), ("$d", day));
        return command.ExecuteScalar() is long n ? (int)n : 0;
    }

    public void CountNameDrawn(string playerId, string day)
    {
        Execute("INSERT INTO name_days (player_id, day, names) VALUES ($p, $d, 1) " +
                "ON CONFLICT (player_id, day) DO UPDATE SET names = names + 1;", ("$p", playerId), ("$d", day));
        Execute("DELETE FROM name_days WHERE player_id = $p AND day < $d;", ("$p", playerId), ("$d", day));
    }

    // The retention's rule over the players row `p`: one text, so the list and the delete ask the same question.
    private static string DeadRule()
    {
        // The last sign-in: the newest session (retention keeps each player's newest), or the creation when none.
        const string lastSignIn = "COALESCE((SELECT MAX(created_at) FROM sessions x WHERE x.player_id = p.player_id), p.created_at)";
        // A save upload is activity too: the clock of a saves-only account runs from the later of the last sign-in and
        // the last upload (the review of task 42g, T36).
        const string lastActive = "MAX(" + lastSignIn + ", COALESCE((SELECT MAX(s.uploaded_at) FROM saves s WHERE s.player_id = p.player_id), ''))";
        const string neverFought = "NOT EXISTS (SELECT 1 FROM defences d WHERE d.player_id = p.player_id) " +
                                   " AND NOT EXISTS (SELECT 1 FROM fights f WHERE f.attacker_id = p.player_id OR f.defender_id = p.player_id)";
        return "((p.created_at < $unused AND " + neverFought + " AND NOT EXISTS (SELECT 1 FROM saves s WHERE s.player_id = p.player_id)) " +
               "OR (" + neverFought + " AND " + lastActive + " < $savesOnly) " +
               "OR " + lastActive + " < $idle)";
    }

    public IReadOnlyList<string> DeadAccounts(DateTimeOffset unusedBefore, DateTimeOffset savesOnlyIdleBefore, DateTimeOffset idleBefore)
    {
        using SqliteCommand command = Command(
            "SELECT p.player_id FROM players p WHERE " + DeadRule() + " ORDER BY p.player_id;",
            ("$unused", Time(unusedBefore)), ("$savesOnly", Time(savesOnlyIdleBefore)), ("$idle", Time(idleBefore)));
        using SqliteDataReader reader = command.ExecuteReader();
        var ids = new List<string>();
        while (reader.Read())
            ids.Add(reader.GetString(0));
        return ids;
    }

    public bool DeleteDeadAccount(string playerId, DateTimeOffset unusedBefore, DateTimeOffset savesOnlyIdleBefore, DateTimeOffset idleBefore)
    {
        // The rule is asked again inside the delete's own write: a player who signed in or uploaded since the list was
        // read is kept.
        using SqliteCommand command = Command(
            "SELECT 1 FROM players p WHERE p.player_id = $p AND " + DeadRule() + ";", ("$p", playerId),
            ("$unused", Time(unusedBefore)), ("$savesOnly", Time(savesOnlyIdleBefore)), ("$idle", Time(idleBefore)));
        if (command.ExecuteScalar() is null)
            return false;
        return DeletePlayer(playerId);
    }

    public IReadOnlyList<AbuseSignals.Fight> PlayerFightsSince(DateTimeOffset since)
    {
        using SqliteCommand command = Command(
            "SELECT attacker_id, defender_id, winner, fought_at FROM fights WHERE attacker_id IS NOT NULL AND defender_id IS NOT NULL " +
            "AND fought_at >= $since ORDER BY fought_at;", ("$since", Time(since)));
        using SqliteDataReader reader = command.ExecuteReader();
        var fights = new List<AbuseSignals.Fight>();
        while (reader.Read())
            fights.Add(new AbuseSignals.Fight(reader.GetString(0), reader.GetString(1), reader.GetInt32(2), ParseTime(reader.GetString(3))));
        return fights;
    }

    // A new secret also drops the Play Games link: one made with a stolen token must not outlive it (task 16).
    public bool SetSecretHash(string playerId, string secretHash)
    {
        using SqliteCommand command = Command("UPDATE players SET secret_hash = $h, play_games_hash = NULL WHERE player_id = $p;",
            ("$h", secretHash), ("$p", playerId));
        return command.ExecuteNonQuery() == 1;
    }

    public bool DeletePlayer(string playerId)
    {
        // Fights only this player had a person in - against a rival, or against a player already deleted - go with it.
        Execute("DELETE FROM fights WHERE (attacker_id = $p AND (defender_id IS NULL OR defender_id = $p)) " +
                "OR (defender_id = $p AND attacker_id IS NULL);", ("$p", playerId));
        // Fights shared with another player stay in that player's history; this side becomes nameless.
        Execute("UPDATE fights SET attacker_id = NULL WHERE attacker_id = $p;", ("$p", playerId));
        Execute("UPDATE fights SET defender_id = NULL WHERE defender_id = $p;", ("$p", playerId));
        // Other players' offers name it in comma lists, which no key cascades: take it out of each (task 16).
        var holders = new List<string>();
        using (SqliteCommand offers = Command(
                   "SELECT player_id FROM offers WHERE player_id <> $p AND instr(',' || opponents || ',' || fought || ',' || " +
                   "offered_today || ',', ',' || $p || ',') > 0;", ("$p", playerId)))
        using (SqliteDataReader reader = offers.ExecuteReader())
        {
            while (reader.Read())
                holders.Add(reader.GetString(0));
        }
        foreach (string holder in holders)
        {
            OfferRecord offer = FindOffer(holder)!;
            SetOffer(offer with
            {
                Opponents = offer.Opponents.Where(id => id != playerId).ToArray(),
                Fought = offer.Fought.Where(id => id != playerId).ToArray(),
                OfferedToday = offer.OfferedToday.Where(id => id != playerId).ToArray(),
            });
        }
        // The player's own rows; tables that hang off the player cascade (sessions, and later tables by their own key).
        using SqliteCommand command = Command("DELETE FROM players WHERE player_id = $p;", ("$p", playerId));
        return command.ExecuteNonQuery() == 1;
    }

    // ISO 8601 UTC with milliseconds: sorts as text in time order.
    internal static string Time(DateTimeOffset time) =>
        time.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    internal static DateTimeOffset ParseTime(string text) =>
        DateTimeOffset.ParseExact(text, "yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    private SqliteCommand Command(string sql, params (string name, object? value)[] parameters)
    {
        SqliteCommand command = _connection.CreateCommand();
        command.Transaction = _transaction;
        command.CommandText = sql;
        foreach ((string name, object? value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    private void Execute(string sql, params (string name, object? value)[] parameters)
    {
        using SqliteCommand command = Command(sql, parameters);
        command.ExecuteNonQuery();
    }

    private long Count(string sql)
    {
        using SqliteCommand command = Command(sql);
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }
}
