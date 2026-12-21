using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The third attack (docs/73 task 64's night, 2026-12-22), over the wire: each finding has a test here that failed before
// its fix. The operator's half is OperatorTests.
public sealed class AttackThreeTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private static Task<TestHost> PlayGamesHost(Action<WebApplicationBuilder>? more = null) => TestHost.Start("Production", b =>
    {
        b.Configuration["Server:FakePlayGames"] = "true";
        b.Configuration["Server:LeagueCloser"] = "false";
        more?.Invoke(b);
    });

    // A JSON body whose first byte is sent at once and whose rest waits: the request is inside its endpoint meanwhile.
    private sealed class HeldBody : HttpContent
    {
        private readonly byte[] _bytes;
        private readonly TaskCompletionSource _go = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public HeldBody(object body)
        {
            _bytes = JsonSerializer.SerializeToUtf8Bytes(body, body.GetType(), Json);
            Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        public void Release() => _go.TrySetResult();

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(_bytes.AsMemory(0, 1));
            await stream.FlushAsync();
            await _go.Task;
            await stream.WriteAsync(_bytes.AsMemory(1));
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _bytes.Length;
            return true;
        }
    }

    private static async Task<HttpResponseMessage> While(TestHost host, HttpMethod method, string path, string token, object body, Func<Task> meanwhile)
    {
        using var held = new HeldBody(body);
        using var request = new HttpRequestMessage(method, path) { Content = held };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Task<HttpResponseMessage> answer = host.Client.SendAsync(request);
        await Task.Delay(300); // past the token check, waiting for the body
        await meanwhile();
        held.Release();
        return await answer;
    }

    private static async Task Renew(TestHost host, CreateAccountReply account, string token, string newSecret)
    {
        HttpResponseMessage renewed = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/secret", token,
            new RenewSecretRequest { secret = account.secret, newSecret = newSecret }));
        Assert.That(renewed.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
    }

    // The token was checked before the body was read, and the caller decides how long its body takes. A thief holding a
    // Play Games link half sent finished it after the owner had renewed the secret: every session was dead, and the
    // thief's own Play Games account was linked - a sign-in for good, the very thing the renewal drops links for.
    [Test]
    public async Task ALinkHeldOpenDoesNotOutliveTheOwnersNewSecret()
    {
        await using TestHost host = await PlayGamesHost();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        string stolen = (await AccountTests.SignIn(host.Client, account)).token;
        var mine = new PlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "thief" };
        HttpResponseMessage linked = await While(host, HttpMethod.Post, "/v1/account/play-games", stolen, AccountTests.Link(account, mine),
            () => Renew(host, account, stolen, Credentials.NewSecret()));
        Assert.That(linked.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        HttpResponseMessage thief = await host.Client.PostAsJsonAsync("/v1/sessions/play-games", mine, Json);
        Assert.That(thief.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), "no sign-in for the thief");
    }

    // The same hole for every write: a request held open past "sign out everywhere" still wrote.
    [Test]
    public async Task AWriteHeldOpenPastASignOutIsRefused()
    {
        await using TestHost host = await PlayGamesHost();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        IStore store = host.App.Services.GetRequiredService<IStore>();

        async Task<HttpStatusCode> Held(HttpMethod method, string path, object body)
        {
            string token = (await AccountTests.SignIn(host.Client, account)).token;
            return (await While(host, method, path, token, body, async () =>
                await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Delete, "/v1/sessions/all", token)))).StatusCode;
        }

        Assert.That(await Held(HttpMethod.Put, "/v1/save", new SaveUploadRequest { data = Convert.ToBase64String(new byte[] { 1 }) }),
            Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(store.Read(s => s.NewestSave(account.playerId)), Is.Null);
        Assert.That(await Held(HttpMethod.Put, "/v1/arena/defence", new DefenceRequest { build = DefenceTicketTests.Vanguard() }),
            Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(store.Read(s => s.FindDefence(account.playerId)), Is.Null);
    }

    // An account deleted while another of its requests was under way made that request break a foreign key: a 500, retried
    // four times by the phone, instead of the 401 every request of a deleted account gets.
    [Test]
    public async Task ARequestThatOutlivesItsAccountIs401NotA500()
    {
        await using TestHost host = await PlayGamesHost();
        foreach ((HttpMethod method, string path, object body) in new (HttpMethod, string, object)[]
                 {
                     (HttpMethod.Put, "/v1/save", new SaveUploadRequest { data = Convert.ToBase64String(new byte[] { 1 }) }),
                     (HttpMethod.Put, "/v1/arena/defence", new DefenceRequest { build = DefenceTicketTests.Vanguard() }),
                 })
        {
            CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
            string token = (await AccountTests.SignIn(host.Client, account)).token;
            HttpResponseMessage answer = await While(host, method, path, token, body, async () =>
                await host.Client.SendAsync(AccountTests.Deletion(account, token)));
            Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), path);
        }
    }

    // A store that lets a test act between a request's transactions.
    private sealed class SteppedStore : IStore
    {
        private readonly IStore _inner;
        public Action? AfterNextRead;
        public SteppedStore(IStore inner) => _inner = inner;

        public T Read<T>(Func<IStoreSession, T> work)
        {
            T result = _inner.Read(work);
            Interlocked.Exchange(ref AfterNextRead, null)?.Invoke();
            return result;
        }

        public T Write<T>(Func<IStoreSession, T> work) => _inner.Write(work);
    }

    // A sign-in read the secret in one transaction and wrote its session in another: a renewal between the two left the
    // old secret a session of 24 hours, though "the old secret and every session stop working at once". The Play Games
    // sign-in the same with the link the renewal drops. And an account deleted between them was a 500.
    [Test]
    public async Task ASignInNeverOutlivesTheSecretItWasMadeWith([Values("secret", "link", "deleted")] string what)
    {
        SteppedStore? stepped = null;
        await using TestHost host = await PlayGamesHost(b => b.Services.AddSingleton<IStore>(services =>
            stepped = new SteppedStore(SqliteStore.OpenAndMigrate(services.GetRequiredService<IConfiguration>()["Server:Database"]!))));
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        var code = new PlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "same" };
        string token = (await AccountTests.SignIn(host.Client, account)).token;
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/play-games", token, AccountTests.Link(account, code)));

        stepped!.AfterNextRead = () => stepped.Write(s =>
        {
            if (what == "deleted")
                return s.DeletePlayer(account.playerId);
            s.SetSecretHash(account.playerId, Credentials.Hash(Credentials.NewSecret()));
            s.RevokeSessions(account.playerId, host.Clock.GetUtcNow());
            return true;
        });
        HttpResponseMessage session = what == "link"
            ? await host.Client.PostAsJsonAsync("/v1/sessions/play-games", code, Json)
            : await host.Client.PostAsJsonAsync("/v1/sessions", new SessionRequest { playerId = account.playerId, secret = account.secret }, Json);
        Assert.That(session.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    private static async Task<string> Raw(TestHost host, string request, bool thenHangUp, int waitMs = 5000)
    {
        using var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, host.Client.BaseAddress!.Port);
        NetworkStream stream = tcp.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(request));
        if (thenHangUp)
        {
            tcp.Client.Shutdown(SocketShutdown.Send);
        }
        using var timeout = new CancellationTokenSource(waitMs);
        var answer = new StringBuilder();
        var buffer = new byte[4096];
        try
        {
            int read;
            while ((read = await stream.ReadAsync(buffer, timeout.Token)) > 0)
                answer.Append(Encoding.UTF8.GetString(buffer, 0, read));
        }
        catch (Exception e) when (e is OperationCanceledException or IOException)
        {
        }
        return answer.ToString();
    }

    // A body the client never finished - a phone that lost its signal mid-upload, or anyone at all - was an unhandled
    // exception: a 500 and a stack trace in the error log for each, so a script could bury the operator's real failures.
    [Test]
    public async Task ABrokenBodyIsTheClientsErrorAndLeavesNoStackInTheLog()
    {
        var capture = new ReviewTests.Capture();
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Logging.AddProvider(capture);
        });
        const string head = "POST /v1/sessions HTTP/1.1\r\nHost: x\r\nContent-Type: application/json\r\n";
        await Raw(host, head + "Content-Length: 100\r\n\r\n{\"playerId\":", thenHangUp: true);
        string chunked = await Raw(host, head + "Transfer-Encoding: chunked\r\n\r\nzz\r\n{}\r\n", thenHangUp: false, waitMs: 1500);
        for (int i = 0; i < 40 && capture.All().Split("request POST /v1/sessions").Length < 3; i++)
            await Task.Delay(50);
        Assert.Multiple(() =>
        {
            Assert.That(chunked, Does.StartWith("HTTP/1.1 400").And.Contain("bad_request"));
            Assert.That(capture.All(), Does.Not.Contain("unhandled"));
            Assert.That(capture.All(), Does.Not.Contain("request POST /v1/sessions 500"));
        });
    }

    // A request past its time was answered 503 with no body at all, while every error is promised to be an ErrorReply.
    [Test]
    public async Task ARequestPastItsTimeIsAnErrorReply()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Configuration["Server:Limits:RequestSeconds"] = "1";
        });
        string answer = await Raw(host, "POST /v1/sessions HTTP/1.1\r\nHost: x\r\nContent-Type: application/json\r\nContent-Length: 100\r\n\r\n{",
            thenHangUp: false, waitMs: 4000);
        Assert.That(answer, Does.StartWith("HTTP/1.1 503").And.Contain("\"code\":\"busy\""));
    }

    // A path that looks like a file missed the fallback and got a bare 404.
    [Test]
    public async Task AnUnknownPathWithADotIsAnErrorReplyToo()
    {
        await using TestHost host = await TestHost.Start();
        HttpResponseMessage response = await host.Client.GetAsync("/v1/robots.txt");
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That((await response.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.NotFound));
    }

    // Deleted meant forgotten by the tables, not by the file: SQLite leaves a deleted row's bytes in the page until
    // something is written over them, and an online backup copies those pages. The save, the player's id and the secret's
    // hash were all still there to read.
    [Test]
    public async Task ADeletedAccountIsGoneFromTheFileItself()
    {
        await using TestHost host = await TestHost.Start("Production", b => b.Configuration["Server:LeagueCloser"] = "false");
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        await AccountTests.CreateAccount(host.Client);
        string token = (await AccountTests.SignIn(host.Client, account)).token;
        byte[] save = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Range(0, 3000).Select(i => "THE-PLAYERS-SAVE-" + i)));
        HttpResponseMessage stored = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/save", token,
            new SaveUploadRequest { data = Convert.ToBase64String(save) }));
        Assert.That(stored.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var sqlite = (SqliteStore)host.App.Services.GetRequiredService<IStore>();
        string FileText()
        {
            Assert.That(sqlite.Fold(), Is.True);
            using var stream = new FileStream(host.Database.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return Encoding.Latin1.GetString(bytes);
        }
        Assert.That(FileText(), Does.Contain("THE-PLAYERS-SAVE-").And.Contain(account.playerId), "the scan sees the account before");
        HttpResponseMessage deleted = await host.Client.SendAsync(AccountTests.Deletion(account, token));
        Assert.That(deleted.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        string after = FileText();
        Assert.Multiple(() =>
        {
            Assert.That(after.Contains("THE-PLAYERS-SAVE-", StringComparison.Ordinal), Is.False, "the save");
            Assert.That(after.Contains(account.playerId, StringComparison.Ordinal), Is.False, "the id");
            Assert.That(after.Contains(Credentials.Hash(account.secret), StringComparison.Ordinal), Is.False, "the secret's hash");
        });
    }

    // A disk that is full (SQLite's error 13) was a 500 "internal", which the phone retries four times, each time.
    [Test]
    public async Task AFullDiskIsStorageFullNotAFailure()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Services.AddSingleton<IStore>(services => new FullDisk(SqliteStore.OpenAndMigrate(
                services.GetRequiredService<IConfiguration>()["Server:Database"]!)));
        });
        HttpResponseMessage response = await host.Client.PostAsync("/v1/accounts", null);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        Assert.That((await response.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.StorageFull));
    }

    // Every waiting writer held a thread. While another process kept the write lock (an admin command, a long checkpoint) a
    // few hundred requests - one script's, or an evening's players - took the whole pool: reads and /healthz waited too, and
    // the load run saw no answer at all for a minute.
    [Test]
    public async Task WaitingWritersDoNotStopTheReads()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Configuration["Server:StorePatienceMs"] = "6000";
        });
        string token = (await AccountTests.SignIn(host.Client, await AccountTests.CreateAccount(host.Client))).token;
        using var http = new HttpClient { BaseAddress = host.Client.BaseAddress };
        Task<HttpResponseMessage>[] writers;
        TimeSpan slowest = TimeSpan.Zero;
        using (var admin = new SqliteConnection($"Data Source={host.Database.Path};Pooling=False"))
        {
            admin.Open();
            using SqliteCommand hold = admin.CreateCommand();
            hold.CommandText = "BEGIN IMMEDIATE;";
            hold.ExecuteNonQuery();
            writers = Enumerable.Range(0, 200).Select(_ => http.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/name", token))).ToArray();
            await Task.Delay(500);
            for (int i = 0; i < 5; i++)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                HttpResponseMessage read = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account", token));
                Assert.That(read.StatusCode, Is.EqualTo(HttpStatusCode.OK));
                slowest = watch.Elapsed > slowest ? watch.Elapsed : slowest;
            }
            hold.CommandText = "ROLLBACK;";
            hold.ExecuteNonQuery();
        }
        HttpResponseMessage[] answers = await Task.WhenAll(writers);
        Assert.That(slowest, Is.LessThan(TimeSpan.FromSeconds(1)));
        Assert.That(answers.Select(a => a.StatusCode), Is.All.EqualTo(HttpStatusCode.OK), "and every writer got its turn");
    }

    private sealed class FullDisk : IStore
    {
        private readonly IStore _inner;
        public FullDisk(IStore inner) => _inner = inner;
        public T Read<T>(Func<IStoreSession, T> work) => _inner.Read(work);
        public T Write<T>(Func<IStoreSession, T> work) =>
            _inner.Write<T>(_ => throw new SqliteException("database or disk is full", 13));
    }
}
