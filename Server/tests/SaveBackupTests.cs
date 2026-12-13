using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The save backup (docs/73 task 06).
public sealed class SaveBackupTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private static async Task<HttpResponseMessage> Upload(HttpClient client, string token, long baseRevision, byte[] data) =>
        await client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/save", token,
            new SaveUploadRequest { baseRevision = baseRevision, data = Convert.ToBase64String(data) }));

    private static async Task<SaveDownloadReply?> Download(HttpClient client, string token, string path = "/v1/save")
    {
        HttpResponseMessage response = await client.SendAsync(AccountTests.Authorized(HttpMethod.Get, path, token));
        return response.StatusCode == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync<SaveDownloadReply>(Json) : null;
    }

    private static string Sha(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    private static byte[] Bytes(int seed, int length = 200)
    {
        var data = new byte[length];
        new Random(seed).NextBytes(data);
        return data;
    }

    [Test]
    public void TheRuleTakesOnlyAnUploadOnTheNewest()
    {
        DateTimeOffset at = DateTimeOffset.UnixEpoch;
        var newest = new SaveRecord("p", 3, 10, "abc", at, Array.Empty<byte>());
        Assert.That(SaveBackup.Decide(null, 0, "x"), Is.EqualTo((SaveBackup.Outcome.Accepted, 1L)));
        Assert.That(SaveBackup.Decide(null, 1, "x"), Is.EqualTo((SaveBackup.Outcome.Conflict, 0L)));
        Assert.That(SaveBackup.Decide(newest, 3, "x"), Is.EqualTo((SaveBackup.Outcome.Accepted, 4L)));
        Assert.That(SaveBackup.Decide(newest, 2, "abc"), Is.EqualTo((SaveBackup.Outcome.AlreadyStored, 3L)), "a retried upload");
        Assert.That(SaveBackup.Decide(newest, 2, "other"), Is.EqualTo((SaveBackup.Outcome.Conflict, 3L)));
        Assert.That(SaveBackup.Decide(newest, 1, "abc"), Is.EqualTo((SaveBackup.Outcome.Conflict, 3L)), "only one step back");
        Assert.That(SaveBackup.Decide(newest, 4, "x"), Is.EqualTo((SaveBackup.Outcome.Conflict, 3L)), "a base from the future");
    }

    [Test]
    public async Task ASaveUploadsDownloadsAndKeepsTheNewestFive()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        Assert.That(await Download(host.Client, session.token), Is.Null, "nothing yet");

        var uploaded = new List<byte[]>();
        for (int i = 1; i <= 7; i++)
        {
            byte[] data = Bytes(i, 100 + i);
            uploaded.Add(data);
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            HttpResponseMessage response = await Upload(host.Client, session.token, i - 1, data);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"upload {i}");
            SaveHeader header = (await response.Content.ReadFromJsonAsync<SaveUploadReply>(Json))!.header;
            Assert.That((header.revision, header.size, header.sha256), Is.EqualTo(((long)i, data.Length, Sha(data))));
        }
        SaveDownloadReply? newest = await Download(host.Client, session.token);
        Assert.That(newest!.header.revision, Is.EqualTo(7));
        Assert.That(Convert.FromBase64String(newest.data), Is.EqualTo(uploaded[6]));

        HttpResponseMessage historyResponse = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/save/history", session.token));
        SaveHistoryReply? history = await historyResponse.Content.ReadFromJsonAsync<SaveHistoryReply>(Json);
        Assert.That(history!.revisions.Select(r => r.revision), Is.EqualTo(new long[] { 7, 6, 5, 4, 3 }));
        SaveDownloadReply? third = await Download(host.Client, session.token, "/v1/save/3");
        Assert.That(Convert.FromBase64String(third!.data), Is.EqualTo(uploaded[2]));
        Assert.That(await Download(host.Client, session.token, "/v1/save/2"), Is.Null, "pruned");

        HttpResponseMessage export = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account/export", session.token));
        AccountExport? exported = await export.Content.ReadFromJsonAsync<AccountExport>(Json);
        Assert.That(exported!.saves.Select(r => r.revision), Is.EqualTo(new long[] { 7, 6, 5, 4, 3 }), "the export lists the saves");
    }

    [Test]
    public async Task AConflictAnswersBothHeadersAndThePlayerChooses()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply phoneA = await AccountTests.SignIn(host.Client, account);
        SessionReply phoneB = await AccountTests.SignIn(host.Client, account);
        byte[] first = Bytes(1), fromA = Bytes(2), fromB = Bytes(3);
        Assert.That((await Upload(host.Client, phoneA.token, 0, first)).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await Upload(host.Client, phoneA.token, 1, fromA)).StatusCode, Is.EqualTo(HttpStatusCode.OK));

        // Phone B still thinks revision 1 is the newest.
        HttpResponseMessage conflict = await Upload(host.Client, phoneB.token, 1, fromB);
        Assert.That(conflict.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        SaveConflictReply? reply = await conflict.Content.ReadFromJsonAsync<SaveConflictReply>(Json);
        Assert.That(reply!.code, Is.EqualTo(ErrorCodes.SaveConflict));
        Assert.That((reply.server.revision, reply.server.sha256), Is.EqualTo((2L, Sha(fromA))));
        Assert.That((reply.upload.revision, reply.upload.sha256, reply.upload.size), Is.EqualTo((1L, Sha(fromB), fromB.Length)));
        Assert.That(Convert.FromBase64String((await Download(host.Client, phoneA.token))!.data), Is.EqualTo(fromA), "nothing overwritten");

        // B chooses its own: it uploads again on the server's revision.
        HttpResponseMessage kept = await Upload(host.Client, phoneB.token, reply.server.revision, fromB);
        Assert.That(kept.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(Convert.FromBase64String((await Download(host.Client, phoneA.token))!.data), Is.EqualTo(fromB));
        Assert.That(Convert.FromBase64String((await Download(host.Client, phoneA.token, "/v1/save/2"))!.data), Is.EqualTo(fromA),
            "A's revision is still in the history");
    }

    // An upload whose answer was lost is retried: the same bytes on the same base are one revision, not two.
    [Test]
    public async Task ARetriedUploadIsStoredOnce()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        byte[] data = Bytes(9);
        await Upload(host.Client, session.token, 0, data);
        HttpResponseMessage retry = await Upload(host.Client, session.token, 0, data);
        Assert.That(retry.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await retry.Content.ReadFromJsonAsync<SaveUploadReply>(Json))!.header.revision, Is.EqualTo(1));
        HttpResponseMessage history = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/save/history", session.token));
        Assert.That((await history.Content.ReadFromJsonAsync<SaveHistoryReply>(Json))!.revisions, Has.Length.EqualTo(1));
    }

    [Test]
    public async Task BadUploadsAreRefused()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        Assert.That((await Upload(host.Client, session.token, 0, Array.Empty<byte>())).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That((await Upload(host.Client, session.token, -1, Bytes(1))).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That((await Upload(host.Client, session.token, 0, new byte[SaveBackup.MaxBytes])).StatusCode, Is.EqualTo(HttpStatusCode.OK),
            "exactly 512 KB is allowed");
        Assert.That((await Upload(host.Client, session.token, 1, new byte[SaveBackup.MaxBytes + 1])).StatusCode,
            Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
        HttpResponseMessage notBase64 = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/save", session.token,
            new SaveUploadRequest { baseRevision = 1, data = "not base64!" }));
        Assert.That(notBase64.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That((await host.Client.PutAsJsonAsync("/v1/save", new SaveUploadRequest { data = "AA==" }, Json)).StatusCode,
            Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    // Saves are a player's own: another player cannot read them, and they go with the account.
    [Test]
    public async Task SavesArePrivateAndGoWithTheAccount()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply a = await AccountTests.CreateAccount(host.Client);
        CreateAccountReply b = await AccountTests.CreateAccount(host.Client);
        SessionReply aSession = await AccountTests.SignIn(host.Client, a);
        SessionReply bSession = await AccountTests.SignIn(host.Client, b);
        byte[] data = Bytes(5);
        await Upload(host.Client, aSession.token, 0, data);
        Assert.That(await Download(host.Client, bSession.token), Is.Null, "B has no save, and never sees A's");
        Assert.That(await Download(host.Client, bSession.token, "/v1/save/1"), Is.Null);
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Delete, "/v1/account", aSession.token));
        Assert.That(AccountTests.DumpAllText(host.Database.Path), Does.Not.Contain(a.playerId));
    }

    // Two phones of one player, at random: uploads (on what each phone last saw), downloads, and choices after a
    // conflict. Whatever the order, no upload is ever stored over a revision its phone had not seen, every stored
    // revision is the bytes its phone sent, and nothing is lost but by the keep-five rule.
    [Test]
    public async Task NoSequenceOfTwoPhonesLosesASaveSilently([Values(1, 2, 3, 4, 5)] int seed)
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        var phones = new[] { await AccountTests.SignIn(host.Client, account), await AccountTests.SignIn(host.Client, account) };
        long[] seen = { 0, 0 };
        var random = new Random(seed);
        // What the server holds, as the phones learn it: revision -> sha.
        var stored = new Dictionary<long, string>();
        long newest = 0;
        for (int step = 0; step < 60; step++)
        {
            int p = random.Next(2);
            if (random.Next(4) == 0)
            {
                SaveDownloadReply? down = await Download(host.Client, phones[p].token);
                if (down is not null)
                {
                    Assert.That(Sha(Convert.FromBase64String(down.data)), Is.EqualTo(stored[down.header.revision]));
                    seen[p] = down.header.revision;
                }
                continue;
            }
            byte[] data = Bytes(seed * 1000 + step, 50 + random.Next(200));
            HttpResponseMessage response = await Upload(host.Client, phones[p].token, seen[p], data);
            if (response.StatusCode == HttpStatusCode.OK)
            {
                SaveHeader header = (await response.Content.ReadFromJsonAsync<SaveUploadReply>(Json))!.header;
                Assert.That(seen[p], Is.EqualTo(newest), $"step {step}: accepted only on the newest revision");
                Assert.That(header.revision, Is.EqualTo(newest + 1));
                Assert.That(header.sha256, Is.EqualTo(Sha(data)));
                stored[header.revision] = header.sha256;
                newest = header.revision;
                seen[p] = newest;
            }
            else
            {
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), $"step {step}");
                SaveConflictReply conflict = (await response.Content.ReadFromJsonAsync<SaveConflictReply>(Json))!;
                Assert.That(seen[p], Is.Not.EqualTo(newest), $"step {step}: a conflict only when the phone is behind");
                Assert.That(conflict.server.revision, Is.EqualTo(newest));
                // The player chooses: keep the server's (the phone learns it) or keep its own (upload on it).
                seen[p] = conflict.server.revision;
                if (random.Next(2) == 0)
                {
                    HttpResponseMessage again = await Upload(host.Client, phones[p].token, seen[p], data);
                    Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                    SaveHeader header = (await again.Content.ReadFromJsonAsync<SaveUploadReply>(Json))!.header;
                    stored[header.revision] = header.sha256;
                    newest = header.revision;
                    seen[p] = newest;
                }
            }
        }
        // The server's history is exactly the newest five revisions the phones were told about, byte for byte.
        HttpResponseMessage historyResponse = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/save/history", phones[0].token));
        SaveHistoryReply history = (await historyResponse.Content.ReadFromJsonAsync<SaveHistoryReply>(Json))!;
        long[] expected = stored.Keys.OrderByDescending(r => r).Take(SaveBackup.Keep).ToArray();
        Assert.That(history.revisions.Select(r => r.revision), Is.EqualTo(expected));
        Assert.That(history.revisions.Select(r => r.sha256), Is.EqualTo(expected.Select(r => stored[r])));
    }
}
