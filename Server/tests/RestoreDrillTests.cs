using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The runbook's worst day, rehearsed whole: a backup taken while players fight, the database lost, the backup put back, the
// server started on it - and the players go on.
public sealed class RestoreDrillTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private sealed record Player(CreateAccountReply Account, string Token);

    private static async Task<(HttpStatusCode status, string body)> Send(HttpClient http, HttpMethod method, string path, string token, object? body = null, string? key = null)
    {
        using HttpRequestMessage request = AccountTests.Authorized(method, path, token);
        if (body is not null)
            request.Content = new StringContent(JsonSerializer.Serialize(body, body.GetType(), Json), Encoding.UTF8, "application/json");
        if (key is not null)
            request.Headers.Add("Idempotency-Key", key);
        using HttpResponseMessage response = await http.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task<(FightRequest request, string key, FightReply reply)?> Fight(HttpClient http, string token, string key)
    {
        (HttpStatusCode offered, string offerBody) = await Send(http, HttpMethod.Get, "/v1/arena/opponents", token);
        Assert.That(offered, Is.EqualTo(HttpStatusCode.OK), offerBody);
        var offer = JsonSerializer.Deserialize<OpponentsReply>(offerBody, Json)!;
        var request = new FightRequest
        {
            offerId = offer.offerId, opponentId = offer.opponents[0].opponentId, build = DefenceTicketTests.Vanguard(),
            rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
        };
        (HttpStatusCode status, string body) = await Send(http, HttpMethod.Post, "/v1/arena/fights", token, request, key);
        return status == HttpStatusCode.OK ? (request, key, JsonSerializer.Deserialize<FightReply>(body, Json)!) : null;
    }

    [Test]
    public async Task ABackupTakenUnderLoadBringsTheArenaBack()
    {
        await using TestHost host = await LeagueTests.Host();
        var players = new List<Player>();
        for (int i = 0; i < 12; i++)
        {
            CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
            string token = (await AccountTests.SignIn(host.Client, account)).token;
            players.Add(new Player(account, token));
            Assert.That((await Send(host.Client, HttpMethod.Put, "/v1/arena/defence", token, new DefenceRequest { build = DefenceTicketTests.Vanguard() })).status,
                Is.EqualTo(HttpStatusCode.OK));
        }
        byte[] save = Encoding.UTF8.GetBytes("the save of the night before");
        await Send(host.Client, HttpMethod.Put, "/v1/save", players[0].Token, new SaveUploadRequest { data = Convert.ToBase64String(save) });
        // Known to be in the backup: fought before it began.
        var before = (await Fight(host.Client, players[0].Token, "before"))!.Value;

        // Everyone fights while the backup copies.
        string backup = host.Database.Path + ".night";
        var made = new ConcurrentBag<string>();
        Task load = Task.WhenAll(players.Skip(1).Select((p, n) => Task.Run(async () =>
        {
            for (int i = 0; i < 5; i++)
            {
                if (await Fight(host.Client, p.Token, $"k{n}-{i}") is { } fight)
                    made.Add(fight.reply.fightId);
            }
        })));
        int copied = await Task.Run(() => Admin.Run(new[] { "backup", backup }, TextWriter.Null, host.Database.Path));
        await load;
        Assert.That(copied, Is.EqualTo(0));
        Assert.That(made, Has.Count.EqualTo(55));
        await host.App.StopAsync();
        SqliteConnection.ClearAllPools();

        // The disk's bad day: the database's pages are garbage.
        byte[] bytes = File.ReadAllBytes(host.Database.Path);
        Array.Fill(bytes, (byte)0x5A, 0, Math.Min(bytes.Length, 64 * 1024));
        File.WriteAllBytes(host.Database.Path, bytes);
        var output = new StringWriter();
        Assert.That(Admin.Run(new[] { "restore", backup }, output, host.Database.Path, host.Clock), Is.EqualTo(0), output.ToString());

        await using TestHost again = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:Database"] = host.Database.Path;
            b.Configuration["Server:StorePatienceMs"] = "10000";
        });
        Assert.That((await again.Client.GetAsync("/readyz")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        foreach (Player p in players)
        {
            // The token of before the loss still stands, and the secret still signs in.
            Assert.That((await Send(again.Client, HttpMethod.Get, "/v1/account", p.Token)).status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await AccountTests.SignIn(again.Client, p.Account)).token, Is.Not.Empty);
        }
        var download = JsonSerializer.Deserialize<SaveDownloadReply>((await Send(again.Client, HttpMethod.Get, "/v1/save", players[0].Token)).body, Json)!;
        Assert.That(Convert.FromBase64String(download.data), Is.EqualTo(save));
        // The key of a fight in the backup still answers that fight, and every fight in it replays to its fingerprint.
        (HttpStatusCode status, string body) = await Send(again.Client, HttpMethod.Post, "/v1/arena/fights", players[0].Token, before.request, before.key);
        Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
        Assert.That(JsonSerializer.Deserialize<FightReply>(body, Json)!.fingerprint, Is.EqualTo(before.reply.fingerprint));
        IStore store = again.App.Services.GetRequiredService<IStore>();
        string[] kept = made.Append(before.reply.fightId).Where(id => store.Read(s => s.FindFight(id)) is not null).ToArray();
        Assert.That(kept, Has.Length.EqualTo((int)store.Read(s => s.CountFights())).And.Contain(before.reply.fightId), "whole fights only, none unknown");
        foreach (string id in kept)
            Assert.That(Admin.Run(new[] { "replay", id }, output, host.Database.Path, host.Clock), Is.EqualTo(0), output.ToString());
        // And the arena goes on: a new fight by a player with tickets left.
        Assert.That(await Fight(again.Client, players[0].Token, "after"), Is.Not.Null);
    }
}
