using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Migrating forward with rows in every table: StoreTests migrates empty databases from every version, and the first server
// ever updated will not have an empty one. Every table of every older version gets rows; every one of them must be there,
// column for column, at the newest schema, and the server must start on it and run each of its jobs.
public sealed class MigrationDataTests
{
    private const int PerTable = 3;

    // Parents before children, so a foreign key's value is there; the tables are found in the schema, so one added later is
    // filled without an edit here.
    private static void Fill(SqliteConnection connection)
    {
        List<string> tables = Strings(connection, "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name");
        var done = new HashSet<string>();
        while (done.Count < tables.Count)
        {
            string table = tables.First(t => !done.Contains(t) &&
                Strings(connection, $"SELECT \"table\" FROM pragma_foreign_key_list('{t}')").All(p => p == t || done.Contains(p)));
            List<string> foreign = Strings(connection, $"SELECT \"from\" FROM pragma_foreign_key_list('{table}')");
            List<string> columns = Strings(connection, $"SELECT name FROM pragma_table_info('{table}') ORDER BY cid");
            List<string> types = Strings(connection, $"SELECT type FROM pragma_table_info('{table}') ORDER BY cid");
            // The server keeps one clock.
            for (int row = 0; row < (table == "clock" ? 1 : PerTable); row++)
            {
                using SqliteCommand insert = connection.CreateCommand();
                insert.CommandText = $"INSERT INTO {table} ({string.Join(", ", columns)}) VALUES ({string.Join(", ", columns.Select((_, i) => "$" + i))});";
                for (int i = 0; i < columns.Count; i++)
                    insert.Parameters.AddWithValue("$" + i, Value(columns[i], types[i], foreign.Contains(columns[i]), row));
                insert.ExecuteNonQuery();
            }
            done.Add(table);
        }
    }

    private static object Value(string column, string type, bool foreign, int row) => column switch
    {
        // The keys other tables point at, the same in parent and child.
        "player_id" or "attacker_id" or "defender_id" => "p" + row,
        "fight_id" or "group_id" => column[0] + "-" + row,
        "week" or "period" => $"2026-12-{7 + 7 * row:D2}",
        "day" or "last_day" => $"2026-12-{10 + row:D2}",
        "build_json" => "{}",
        "opponents" or "fought" or "offered_today" => "rival-" + row,
        "items" => "forge_seal:1",
        "side" or "winner" or "defender_is_rival" => row % 2,
        _ when column.EndsWith("_at", StringComparison.Ordinal) => $"2026-12-{10 + row:D2}T09:30:00.123Z",
        _ => type switch { "INTEGER" => row + 1, "REAL" => 1500.25 + row, "BLOB" => new byte[] { 1, 2, (byte)row }, _ => column + row },
    };

    private static List<string> Strings(SqliteConnection connection, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        using SqliteDataReader reader = command.ExecuteReader();
        var list = new List<string>();
        while (reader.Read())
            list.Add(reader.GetString(0));
        return list;
    }

    // table -> its rows, each "column=value" for the given columns.
    private static Dictionary<string, List<string>> Dump(SqliteConnection connection, IReadOnlyDictionary<string, List<string>>? only = null)
    {
        var dump = new Dictionary<string, List<string>>();
        foreach (string table in Strings(connection, "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'"))
        {
            if (only is not null && !only.ContainsKey(table))
                continue;
            List<string> columns = only?[table] ?? Columns(connection, table);
            var rows = new List<string>();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = $"SELECT {string.Join(", ", columns)} FROM {table}";
            using SqliteDataReader reader = command.ExecuteReader();
            while (reader.Read())
            {
                rows.Add(string.Join("; ", columns.Select((c, i) => c + "=" + (reader.GetValue(i) is byte[] b ? Convert.ToHexString(b)
                    : Convert.ToString(reader.GetValue(i), System.Globalization.CultureInfo.InvariantCulture)))));
            }
            rows.Sort(StringComparer.Ordinal);
            dump[table] = rows;
        }
        return dump;
    }

    private static List<string> Columns(SqliteConnection connection, string table) =>
        Strings(connection, $"SELECT name FROM pragma_table_info('{table}') ORDER BY cid");

    private static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection($"Data Source={path};Pooling=False;Foreign Keys=True");
        connection.Open();
        return connection;
    }

    private static IEnumerable<int> Versions() => Migrations.All.Select(m => m.Version);

    [TestCaseSource(nameof(Versions))]
    public void EveryRowOfEveryOlderVersionReachesTheNewest(int from)
    {
        using var db = new TempDatabase();
        new SqliteStore(db.Path).MigrateTo(from);
        var columns = new Dictionary<string, List<string>>();
        Dictionary<string, List<string>> before;
        using (SqliteConnection connection = Open(db.Path))
        {
            Fill(connection);
            before = Dump(connection);
            foreach (string table in before.Keys)
                columns[table] = Columns(connection, table);
        }
        Assert.That(before.Where(t => t.Key != "clock").Select(t => t.Value.Count), Is.All.EqualTo(PerTable), "every table has rows");

        SqliteStore store = SqliteStore.OpenAndMigrate(db.Path);
        using (SqliteConnection connection = Open(db.Path))
        {
            Dictionary<string, List<string>> after = Dump(connection, columns);
            foreach ((string table, List<string> rows) in before)
                Assert.That(after.GetValueOrDefault(table), Is.EqualTo(rows), table);
            Assert.That(Strings(connection, "PRAGMA integrity_check"), Is.EqualTo(new[] { "ok" }));
            using SqliteCommand broken = connection.CreateCommand();
            broken.CommandText = "PRAGMA foreign_key_check";
            Assert.That(broken.ExecuteScalar(), Is.Null);
        }
        // The jobs run over the old rows, a year on: weeks close, fights and accounts go.
        var clock = new FakeClock(new DateTimeOffset(2028, 3, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.That(() => new LeagueService(store, clock).CloseDue(), Throws.Nothing);
        Retention.Result result = new Retention(store, clock).Run();
        Assert.That(result.Accounts, Is.EqualTo(PerTable), "every account is long idle");
        Assert.That(store.Read(s => s.CountFights()), Is.EqualTo(0));
    }
}
