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
        Execute("INSERT INTO players (player_id, display_name, created_at) VALUES ($id, $name, $at);",
            ("$id", player.PlayerId), ("$name", player.DisplayName), ("$at", Time(player.CreatedAt)));

    public PlayerRecord? FindPlayer(string playerId)
    {
        using SqliteCommand command = Command("SELECT player_id, display_name, created_at FROM players WHERE player_id = $id;",
            ("$id", playerId));
        using SqliteDataReader reader = command.ExecuteReader();
        return reader.Read() ? new PlayerRecord(reader.GetString(0), reader.GetString(1), ParseTime(reader.GetString(2))) : null;
    }

    public long CountPlayers() => Count("SELECT COUNT(*) FROM players;");

    public void InsertFight(FightRecord fight) =>
        Execute("INSERT INTO fights (fight_id, attacker_id, defender_id, fought_at) VALUES ($id, $a, $d, $at);",
            ("$id", fight.FightId), ("$a", fight.AttackerId), ("$d", fight.DefenderId), ("$at", Time(fight.FoughtAt)));

    public void InsertFightSide(FightSideRecord side) =>
        Execute("INSERT INTO fight_sides (fight_id, side, build_json) VALUES ($id, $side, $build);",
            ("$id", side.FightId), ("$side", side.Side), ("$build", side.BuildJson));

    public FightRecord? FindFight(string fightId)
    {
        using SqliteCommand command = Command(
            "SELECT fight_id, attacker_id, defender_id, fought_at FROM fights WHERE fight_id = $id;", ("$id", fightId));
        using SqliteDataReader reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        return new FightRecord(reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2),
            ParseTime(reader.GetString(3)));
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
