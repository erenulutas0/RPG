using Cryptforge.Server.Host.Storage;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 20: a foreign key whose child column leads no index makes every delete of a parent scan the whole child table -
// on a database of 4.5 million fights, retention's day of 50,000 deletes ran for hours on fight_keys.fight_id. Every
// foreign key's child columns must lead an index (or the primary key).
public sealed class SchemaTests
{
    [Test]
    public void EveryForeignKeyLeadsAnIndex()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path);
        using var connection = new SqliteConnection($"Data Source={db.Path};Pooling=False");
        connection.Open();
        List<string> Strings(string sql)
        {
            using SqliteCommand c = connection.CreateCommand();
            c.CommandText = sql;
            using SqliteDataReader r = c.ExecuteReader();
            var list = new List<string>();
            while (r.Read())
                list.Add(r.GetString(0));
            return list;
        }
        var missing = new List<string>();
        foreach (string table in Strings("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'"))
        {
            // The leading column of every index on the table (the primary key's own index included).
            var leading = new HashSet<string>(StringComparer.Ordinal);
            foreach (string index in Strings($"SELECT name FROM pragma_index_list('{table}')"))
            {
                List<string> columns = Strings($"SELECT name FROM pragma_index_info('{index}') ORDER BY seqno");
                if (columns.Count > 0)
                    leading.Add(columns[0]);
            }
            // A rowid table's integer primary key has no index of its own.
            leading.UnionWith(Strings($"SELECT name FROM pragma_table_info('{table}') WHERE pk = 1 AND type = 'INTEGER'"));
            foreach (string child in Strings($"SELECT \"from\" FROM pragma_foreign_key_list('{table}') WHERE seq = 0"))
            {
                if (!leading.Contains(child))
                    missing.Add(table + "." + child);
            }
        }
        Assert.That(missing, Is.Empty, "a foreign key without an index on its child column");
    }
}
