using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 20 (docs/73 section 5, T36): twenty accepted save uploads a UTC day; a ceiling on the database file past which new
// accounts and uploads answer 503 storage_full while fights go on; retention in batches.
public sealed class QuotaTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private static async Task<HttpResponseMessage> Upload(TestHost host, string token, long baseRevision, byte fill) =>
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/save", token,
            new SaveUploadRequest { baseRevision = baseRevision, data = Convert.ToBase64String(Enumerable.Repeat(fill, 64).ToArray()) }));

    [Test]
    public async Task TwentyUploadsADayAndTheNextTomorrow()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:Limits:UploadsPerDay"] = "20");
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        long revision = 0;
        for (int i = 0; i < SaveBackup.UploadsPerDay; i++)
        {
            HttpResponseMessage ok = await Upload(host, session.token, revision, (byte)i);
            Assert.That(ok.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"upload {i + 1}");
            revision = (await ok.Content.ReadFromJsonAsync<SaveUploadReply>(Json))!.header.revision;
        }
        // A retry of the last (its answer lost) is not a new upload and still answers OK.
        Assert.That((await Upload(host, session.token, revision - 1, (byte)(SaveBackup.UploadsPerDay - 1))).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        HttpResponseMessage over = await Upload(host, session.token, revision, 200);
        Assert.That(over.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That((await over.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.UploadQuota));
        // The next UTC day (15 hours on: past midnight, inside the token's 24).
        host.Clock.Advance(TimeSpan.FromHours(15));
        Assert.That((await Upload(host, session.token, revision, 201)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task PastTheCeilingNoNewAccountsOrUploadsButFightsGoOn()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:Limits:MaxDatabaseMb"] = "1";
            b.Configuration["Server:LeagueCloser"] = "false";
        });
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        Assert.That((await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = DefenceTicketTests.Vanguard() }))).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        // Fill the file past a megabyte (saves straight into the store: the ceiling is the file's size, whatever filled it).
        IStore store = host.App.Services.GetRequiredService<IStore>();
        store.Write(s =>
        {
            for (int i = 1; i <= 3; i++)
                s.InsertSave(new SaveRecord(account.playerId, i, 512 * 1024, new string('a', 64), host.Clock.GetUtcNow(), new byte[512 * 1024]));
            return 0;
        });
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        await Task.Delay(TimeSpan.FromSeconds(5.2));
        HttpResponseMessage refused = await host.Client.PostAsync("/v1/accounts", null);
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        Assert.That((await refused.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.StorageFull));
        HttpResponseMessage upload = await Upload(host, session.token, 3, 7);
        Assert.That((await upload.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.StorageFull));
        // A fight goes on.
        FightService fights = host.App.Services.GetRequiredService<FightService>();
        OfferRecord offer = fights.Offer(account.playerId, false).offer!;
        FightService.Outcome fought = fights.Fight(account.playerId, new FightRequest
        {
            offerId = offer.OfferId, opponentId = offer.Opponents[0], build = DefenceTicketTests.Vanguard(),
            rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
        }, "full-1");
        Assert.That(fought.Reply, Is.Not.Null, fought.Message);
        Dictionary<string, double> metrics = (await host.Metrics.GetFromJsonAsync<Dictionary<string, double>>("/metricz"))!;
        Assert.That(metrics["storage_full"], Is.GreaterThanOrEqualTo(2));
        Assert.That(metrics["database_mb"], Is.GreaterThanOrEqualTo(1));
    }

    [Test]
    public async Task RetentionDeletesInBatches()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:RetentionBatch"] = "400");
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        IStore store = host.App.Services.GetRequiredService<IStore>();
        DateTimeOffset now = host.Clock.GetUtcNow();
        store.Write(s =>
        {
            s.SetDefence(new DefenceRecord(account.playerId, RankedBuilds.ToJson(DefenceTicketTests.Vanguard()), "0", 2, now));
            for (int i = 0; i < 2_000; i++)
                s.InsertFight(new FightRecord("f" + i.ToString("x32", System.Globalization.CultureInfo.InvariantCulture), account.playerId, null,
                    now.AddDays(-100).AddSeconds(i), true, 0));
            for (int i = 0; i < 10; i++)
                s.InsertFight(new FightRecord("g" + i.ToString("x32", System.Globalization.CultureInfo.InvariantCulture), account.playerId, null,
                    now.AddDays(-1).AddSeconds(i), true, 0));
            return 0;
        });
        Retention retention = host.App.Services.GetRequiredService<Retention>();
        Assert.That(retention.Run().Fights, Is.EqualTo(2_000));
        // The batch adapts to its time, so the count is not fixed; never one transaction for all of them.
        Assert.That(retention.Batches, Is.GreaterThan(1).And.LessThanOrEqualTo(2_000 / Retention.MinBatch + 1));
        Assert.That(store.Read(s => s.CountFights()), Is.EqualTo(10));
    }
}
