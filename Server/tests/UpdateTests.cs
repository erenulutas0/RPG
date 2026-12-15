using System.Net;
using System.Security.Cryptography;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 21: a server update without losing anything - a start that refuses a database it does not understand, and a
// graceful stop. The drill itself is Server/tools/Drill (DrillTests).
public sealed class UpdateTests
{
    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private static void Sql(string path, string sql)
    {
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static void Refused(string path, string because)
    {
        string before = Hash(path);
        var refusal = Assert.Throws<DatabaseNotUnderstoodException>(() => SqliteStore.OpenAndMigrate(path))!;
        Assert.That(refusal.Message, Does.Contain(because));
        SqliteConnection.ClearAllPools();
        Assert.That(Hash(path), Is.EqualTo(before), "a refused file is not touched");
        Assert.That(File.Exists(path + "-wal"), Is.False, "nor is a WAL begun beside it");
    }

    [Test]
    public void AStartRefusesAFileThatIsNotSqlite()
    {
        using var db = new TempDatabase();
        File.WriteAllText(db.Path, "players.csv, not a database\n");
        Refused(db.Path, "not a SQLite database");
    }

    [Test]
    public void AStartRefusesASchemaNewerThanItsOwn()
    {
        using var db = new TempDatabase();
        SqliteStore.OpenAndMigrate(db.Path).Fold();
        SqliteConnection.ClearAllPools();
        Sql(db.Path, $"PRAGMA journal_mode=DELETE; PRAGMA user_version = {Migrations.Latest + 1};");
        Refused(db.Path, $"newer than this server's {Migrations.Latest}");
    }

    [Test]
    public void AStartRefusesTablesThatAreNotItsOwn()
    {
        using var other = new TempDatabase();
        Sql(other.Path, "PRAGMA journal_mode=DELETE; CREATE TABLE orders (id INTEGER PRIMARY KEY, total REAL);");
        Refused(other.Path, "not ours: table orders");

        using var cut = new TempDatabase();
        SqliteStore.OpenAndMigrate(cut.Path).Fold();
        SqliteConnection.ClearAllPools();
        Sql(cut.Path, "PRAGMA journal_mode=DELETE; DROP TABLE upload_days;");
        Refused(cut.Path, "missing table upload_days");
    }

    [Test]
    public void AStartTakesItsOwnOlderSchemaAndMigratesIt()
    {
        using var db = new TempDatabase();
        var old = new SqliteStore(db.Path);
        old.MigrateTo(5);
        old.Fold();
        SqliteConnection.ClearAllPools();
        Assert.That(SqliteStore.Understands(db.Path), Is.Null);
        Assert.That(SqliteStore.OpenAndMigrate(db.Path).SchemaVersion, Is.EqualTo(Migrations.Latest));
        Assert.That(SqliteStore.Understands(db.Path), Is.Null, "a fully migrated file is the server's own");
    }

    // A request in flight when the stop begins is answered; afterwards the WAL is empty, folded into the database.
    [Test]
    public async Task AGracefulStopAnswersWhatIsInFlightAndFoldsTheWal()
    {
        TestHost host = await TestHost.Start("Development");
        try
        {
            CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
            Assert.That(new FileInfo(host.Database.Path + "-wal").Length, Is.GreaterThan(0), "the account sits in the WAL");
            Task<HttpResponseMessage> slow = host.Client.PostAsync("/v1/dev/slow?ms=1500", null);
            await Task.Delay(300);
            await host.App.StopAsync();
            HttpResponseMessage answer = await slow;
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.OK), "the request in flight finished");
            var wal = new FileInfo(host.Database.Path + "-wal");
            Assert.That(!wal.Exists || wal.Length == 0, Is.True, "the WAL is folded in: emptied, or removed with the last connection");
            SqliteConnection.ClearAllPools();
            using var connection = new SqliteConnection($"Data Source={host.Database.Path};Mode=ReadOnly;Pooling=False");
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "SELECT count(*) FROM players WHERE player_id = $id;";
            command.Parameters.AddWithValue("$id", account.playerId);
            Assert.That(Convert.ToInt64(command.ExecuteScalar()), Is.EqualTo(1));
        }
        finally
        {
            host.Client.Dispose();
            await host.App.DisposeAsync();
            host.Database.Dispose();
        }
    }
}
