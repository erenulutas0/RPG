using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Deleting and exporting an account (docs/73 task 05).
public sealed class DeleteExportTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    private static readonly DateTimeOffset At = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private static async Task<(CreateAccountReply account, SessionReply session)> Player(TestHost host)
    {
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        return (account, await AccountTests.SignIn(host.Client, account));
    }

    // A against a rival, B attacking A, A attacking B, B against a rival. The fights are written through the store,
    // because the fight endpoint is task 07's.
    private static void Fights(TestHost host, string a, string b)
    {
        IStore store = host.App.Services.GetRequiredService<IStore>();
        store.Write(s =>
        {
            Fight(s, "a-vs-rival", a, null, rival: true, winner: 0, At);
            Fight(s, "b-attacks-a", b, a, rival: false, winner: 1, At.AddMinutes(1));
            Fight(s, "a-attacks-b", a, b, rival: false, winner: 0, At.AddMinutes(2));
            Fight(s, "b-vs-rival", b, null, rival: true, winner: 1, At.AddMinutes(3));
            return 0;
        });
    }

    private static void Fight(IStoreSession s, string id, string attacker, string? defender, bool rival, int winner, DateTimeOffset at)
    {
        s.InsertFight(new FightRecord(id, attacker, defender, at, rival, winner));
        s.InsertFightSide(new FightSideRecord(id, 0, "{\"heroId\":\"hero_vanguard\"}"));
        s.InsertFightSide(new FightSideRecord(id, 1, "{\"heroId\":\"hero_cinder_arcanist\"}"));
    }

    [Test]
    public async Task DeletingRemovesEveryRowWithThePlayersId()
    {
        await using TestHost host = await TestHost.Start();
        (CreateAccountReply a, SessionReply aSession) = await Player(host);
        (CreateAccountReply b, SessionReply bSession) = await Player(host);
        Fights(host, a.playerId, b.playerId);
        await AccountTests.SignIn(host.Client, a);
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Contain(a.playerId), "the scan sees the player before");

        HttpResponseMessage deleted = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Delete, "/v1/account", aSession.token));
        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        // Every column of every table - including tables later tasks add, since the scan lists them at run time.
        string after = AccountTests.DumpAllText(host.Database.Path);
        Assert.That(after, Does.Not.Contain(a.playerId));
        Assert.That(after, Does.Not.Contain(Credentials.Hash(a.secret)));
        Assert.That(TablesWithRows(host.Database.Path), Does.Contain("players"), "B is still there");

        // A cannot come back: the token and the secret are dead.
        HttpResponseMessage me = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account", aSession.token));
        Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        HttpResponseMessage again = await host.Client.PostAsJsonAsync("/v1/sessions",
            new SessionRequest { playerId = a.playerId, secret = a.secret }, Json);
        Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));

        // B's history keeps both fights with A, A's side nameless; A's fight against a rival is gone; B's stays.
        AccountExport? export = await (await host.Client.SendAsync(
            AccountTests.Authorized(HttpMethod.Get, "/v1/account/export", bSession.token))).Content.ReadFromJsonAsync<AccountExport>(Json);
        Assert.That(export!.fights.Select(f => f.fightId), Is.EqualTo(new[] { "b-vs-rival", "a-attacks-b", "b-attacks-a" }));
        FightSummary attacked = export.fights.Single(f => f.fightId == "a-attacks-b");
        Assert.That((attacked.side, attacked.result, attacked.opponentName, attacked.opponentIsRival),
            Is.EqualTo(("defender", "loss", "", false)));
        FightSummary attacking = export.fights.Single(f => f.fightId == "b-attacks-a");
        Assert.That((attacking.side, attacking.result, attacking.opponentName), Is.EqualTo(("attacker", "loss", "")));
        IStore store = host.App.Services.GetRequiredService<IStore>();
        Assert.That(store.Read(s => s.FindFight("a-vs-rival")), Is.Null);
        Assert.That(store.Read(s => s.FightSides("a-vs-rival")), Is.Empty);
        Assert.That(store.Read(s => s.FightSides("a-attacks-b")), Has.Count.EqualTo(2), "the shared fight keeps both builds");
    }

    // When both players of a fight are deleted, nothing of the fight is left.
    [Test]
    public async Task AFightGoesWithTheLastOfItsPlayers()
    {
        await using TestHost host = await TestHost.Start();
        (CreateAccountReply a, SessionReply aSession) = await Player(host);
        (CreateAccountReply b, SessionReply bSession) = await Player(host);
        Fights(host, a.playerId, b.playerId);
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Delete, "/v1/account", aSession.token));
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Delete, "/v1/account", bSession.token));
        Assert.That(TablesWithRows(host.Database.Path), Is.Empty, "no player, session, fight or side survives");
    }

    [Test]
    public async Task ExportHoldsTheAccountAndItsFights()
    {
        await using TestHost host = await TestHost.Start();
        (CreateAccountReply a, SessionReply aSession) = await Player(host);
        (CreateAccountReply b, _) = await Player(host);
        Fights(host, a.playerId, b.playerId);
        HttpResponseMessage response = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account/export", aSession.token));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        AccountExport? export = await response.Content.ReadFromJsonAsync<AccountExport>(Json);
        Assert.That(export!.account.playerId, Is.EqualTo(a.playerId));
        Assert.That(export.account.displayName, Is.EqualTo(a.displayName));
        Assert.That(export.exportedAt, Is.Not.Empty);
        Assert.That(export.fights.Select(f => (f.fightId, f.side, f.result, f.opponentName, f.opponentIsRival)), Is.EqualTo(new[]
        {
            ("a-attacks-b", "attacker", "win", b.displayName, false),
            ("b-attacks-a", "defender", "win", b.displayName, false),
            ("a-vs-rival", "attacker", "win", "", true),
        }));
        string raw = await response.Content.ReadAsStringAsync();
        Assert.That(raw, Does.Not.Contain(a.secret));
    }

    [Test]
    public async Task DeleteAndExportNeedTheToken()
    {
        await using TestHost host = await TestHost.Start();
        Assert.That((await host.Client.DeleteAsync("/v1/account")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await host.Client.GetAsync("/v1/account/export")).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    // Migration 4 rebuilds the fights table: fights written under schema 3 survive it with their sides.
    [Test]
    public void TheFightsRebuildKeepsOlderFights()
    {
        using var db = new TempDatabase();
        var store = new Cryptforge.Server.Host.Storage.SqliteStore(db.Path);
        store.MigrateTo(3);
        using (var connection = new SqliteConnection($"Data Source={db.Path};Pooling=False"))
        {
            connection.Open();
            using SqliteCommand insert = connection.CreateCommand();
            insert.CommandText =
                "PRAGMA foreign_keys=ON;" +
                "INSERT INTO players (player_id, display_name, created_at) VALUES ('p1', 'One', '2026-12-14T00:00:00.000Z');" +
                "INSERT INTO fights (fight_id, attacker_id, defender_id, fought_at) VALUES ('f1', 'p1', NULL, '2026-12-14T00:00:00.000Z');" +
                "INSERT INTO fight_sides (fight_id, side, build_json) VALUES ('f1', 0, '{}'), ('f1', 1, '{}');";
            insert.ExecuteNonQuery();
        }
        store.MigrateTo(Cryptforge.Server.Host.Storage.Migrations.Latest);
        Assert.That(store.Read(s => s.FindFight("f1")), Is.EqualTo(new FightRecord("f1", "p1", null,
            new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero), DefenderIsRival: true, Winner: 0)));
        Assert.That(store.Read(s => s.FightSides("f1")), Has.Count.EqualTo(2));
        // Foreign keys are back on after the rebuild: a side for a missing fight is refused.
        Assert.That(() => store.Write(s =>
        {
            s.InsertFightSide(new FightSideRecord("missing", 0, "{}"));
            return 0;
        }), Throws.InstanceOf<SqliteException>());
    }

    private static List<string> TablesWithRows(string path)
    {
        SqliteConnection.ClearAllPools();
        using var connection = new SqliteConnection($"Data Source={path};Pooling=False");
        connection.Open();
        var tables = new List<string>();
        using (SqliteCommand list = connection.CreateCommand())
        {
            list.CommandText = "SELECT name FROM sqlite_schema WHERE type = 'table' AND name NOT LIKE 'sqlite_%';";
            using SqliteDataReader reader = list.ExecuteReader();
            while (reader.Read())
                tables.Add(reader.GetString(0));
        }
        return tables.Where(t =>
        {
            using SqliteCommand count = connection.CreateCommand();
            count.CommandText = $"SELECT COUNT(*) FROM \"{t}\";";
            return Convert.ToInt64(count.ExecuteScalar()) > 0;
        }).ToList();
    }
}
