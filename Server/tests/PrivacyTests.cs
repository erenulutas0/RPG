using System.Text.RegularExpressions;
using Cryptforge.Server.Host.Storage;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Server/PRIVACY.md (docs/73 task 15) lists every column of the database; this keeps the list and the schema equal,
// so a new column cannot reach a release without a row saying what it holds, why, how long and who sees it.
public sealed class PrivacyTests
{
    [Test]
    public void EveryColumnIsInPrivacyMdAndEveryRowThereIsAColumn()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path);
        var schema = new SortedSet<string>(StringComparer.Ordinal);
        using (var connection = new SqliteConnection($"Data Source={db.Path};Pooling=False"))
        {
            connection.Open();
            using SqliteCommand tables = connection.CreateCommand();
            tables.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'";
            var names = new List<string>();
            using (SqliteDataReader r = tables.ExecuteReader())
            {
                while (r.Read())
                    names.Add(r.GetString(0));
            }
            foreach (string table in names)
            {
                using SqliteCommand columns = connection.CreateCommand();
                columns.CommandText = $"SELECT name FROM pragma_table_info('{table}')";
                using SqliteDataReader r = columns.ExecuteReader();
                while (r.Read())
                    schema.Add(table + "." + r.GetString(0));
            }
        }

        var listed = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string line in File.ReadLines(PrivacyMd()))
        {
            Match row = Regex.Match(line, @"^\| ([a-z0-9_]+\.[a-z0-9_]+) \|");
            if (row.Success)
                Assert.That(listed.Add(row.Groups[1].Value), Is.True, $"{row.Groups[1].Value} is listed twice");
        }

        Assert.Multiple(() =>
        {
            Assert.That(schema.Except(listed), Is.Empty, "columns missing from Server/PRIVACY.md");
            Assert.That(listed.Except(schema), Is.Empty, "rows in Server/PRIVACY.md that are no column");
        });
    }

    private static string PrivacyMd()
    {
        for (DirectoryInfo? d = new(TestContext.CurrentContext.TestDirectory); d is not null; d = d.Parent)
        {
            string candidate = Path.Combine(d.FullName, "PRIVACY.md");
            if (File.Exists(candidate) && File.Exists(Path.Combine(d.FullName, "Cryptforge.Server.sln")))
                return candidate;
        }
        throw new FileNotFoundException("Server/PRIVACY.md");
    }
}
