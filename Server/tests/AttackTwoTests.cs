using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Cryptforge.Server.Client;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 25: the second list attacked (docs/73 section 5), each finding a test that failed before its fix.
public sealed class AttackTwoTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    // 1. The storage ceiling clears by itself once room is made: it reads the pages in use, not the file's length (SQLite
    // never shrinks its file without VACUUM, and the WAL keeps its largest size), and it never counts a full disk as load.
    [Test]
    public async Task TheStorageCeilingClearsOnceRoomIsMadeAndIsNotBusy()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:Limits:MaxDatabaseMb"] = "1";
            b.Configuration["Server:LeagueCloser"] = "false";
        });
        CreateAccountReply filler = await AccountTests.CreateAccount(host.Client);
        IStore store = host.App.Services.GetRequiredService<IStore>();
        store.Write(s =>
        {
            for (int i = 1; i <= 3; i++)
                s.InsertSave(new SaveRecord(filler.playerId, i, 512 * 1024, new string('a', 64), host.Clock.GetUtcNow(), RandomNumberGenerator.GetBytes(512 * 1024)));
            return 0;
        });
        Dictionary<string, double> before = (await host.Metrics.GetFromJsonAsync<Dictionary<string, double>>("/metricz"))!;
        await Task.Delay(TimeSpan.FromSeconds(5.2));
        HttpResponseMessage refused = await host.Client.PostAsync("/v1/accounts", null);
        Assert.That((await refused.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code, Is.EqualTo(ErrorCodes.StorageFull));
        Dictionary<string, double> after = (await host.Metrics.GetFromJsonAsync<Dictionary<string, double>>("/metricz"))!;
        Assert.That(after["busy"], Is.EqualTo(before["busy"]), "a full disk is not a busy store");
        Assert.That(after["storage_full"], Is.GreaterThan(before["storage_full"]));

        // The operator deletes the filler: the file keeps its size, the pages are free.
        Assert.That(Admin.Run(new[] { "delete-player", filler.playerId }, new StringWriter(), host.Database.Path), Is.EqualTo(0));
        await Task.Delay(TimeSpan.FromSeconds(5.2));
        HttpResponseMessage again = await host.Client.PostAsync("/v1/accounts", null);
        Assert.That(again.StatusCode, Is.EqualTo(HttpStatusCode.Created), "room was made: " + await again.Content.ReadAsStringAsync());
    }

    // 2. admin restore checks that the server can read the backup before it replaces anything.
    [Test]
    public void ARestoreTheServerCannotReadReplacesNothing()
    {
        using var live = new TempDatabase();
        SqliteStore.OpenAndMigrate(live.Path).Fold();
        SqliteConnection.ClearAllPools();
        string before = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(live.Path)));
        using var foreign = new TempDatabase();
        using (var connection = new SqliteConnection($"Data Source={foreign.Path};Pooling=False"))
        {
            connection.Open();
            using SqliteCommand command = connection.CreateCommand();
            command.CommandText = "PRAGMA journal_mode=DELETE; CREATE TABLE orders (id INTEGER PRIMARY KEY);";
            command.ExecuteNonQuery();
        }
        var output = new StringWriter();
        Assert.That(Admin.Run(new[] { "restore", foreign.Path }, output, live.Path), Is.EqualTo(1));
        Assert.That(output.ToString(), Does.Contain("not one this server understands"));
        SqliteConnection.ClearAllPools();
        Assert.That(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(live.Path))), Is.EqualTo(before), "the live database is untouched");
    }

    // 3. Turning the metrics port on keeps the public port the host was given by http_ports (the .NET container images
    // set ASPNETCORE_HTTP_PORTS), instead of falling back to localhost:5000.
    [Test]
    public async Task TheMetricsPortKeepsTheHttpPorts()
    {
        using var db = new TempDatabase();
        int publicPort = FreePort(), metricsPort = FreePort();
        WebApplication app = ServerApp.Build(Array.Empty<string>(), b =>
        {
            b.WebHost.UseSetting("http_ports", publicPort.ToString(System.Globalization.CultureInfo.InvariantCulture));
            b.Configuration["Server:Database"] = db.Path;
            b.Configuration["Server:RetentionJob"] = "false";
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Configuration["Server:MetricsPort"] = metricsPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        });
        await app.StartAsync();
        try
        {
            Assert.That(app.Urls.Any(u => u.EndsWith(":" + publicPort, StringComparison.Ordinal)), Is.True, string.Join(", ", app.Urls));
            using var http = new HttpClient();
            Assert.That((await http.GetAsync($"http://127.0.0.1:{publicPort}/healthz")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await http.GetAsync($"http://127.0.0.1:{metricsPort}/metricz")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }

    private static int FreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    // A Play Games server auth code works once, as Google's do.
    private sealed class OneShotVerifier : IPlayGamesVerifier
    {
        private readonly HashSet<string> _used = new();
        public string? Verify(string authCode)
        {
            lock (_used)
            {
                if (!_used.Add(authCode) || !authCode.StartsWith(FakePlayGamesVerifier.Prefix, StringComparison.Ordinal))
                    return null;
            }
            string id = authCode[FakePlayGamesVerifier.Prefix.Length..];
            int hash = id.IndexOf('#');
            return hash > 0 ? id[..hash] : id;
        }
    }

    // Drops the answer of the first sign-in by Play Games after the server handled it.
    private sealed class LosesAnAnswer : ITransport
    {
        private readonly ITransport _inner;
        public bool Armed;
        public LosesAnAnswer(ITransport inner) => _inner = inner;
        public async Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            TransportResponse response = await _inner.Send(request, cancellation);
            if (Armed && request.Path == "/v1/sessions/play-games")
            {
                Armed = false;
                throw new TransportException("the answer was lost");
            }
            return response;
        }
    }

    private sealed class Phone : IClientStore
    {
        public StoredAccount? Account;
        private PendingFight? _pending;
        public StoredAccount LoadAccount() => Account!;
        public void SaveAccount(StoredAccount account) => Account = account;
        public PendingFight LoadPendingFight() => _pending!;
        public void SavePendingFight(PendingFight pending) => _pending = pending;
        public void ClearPendingFight() => _pending = null;
    }

    private sealed class TextJson : IJson
    {
        public string Write<T>(T value) => JsonSerializer.Serialize(value, Json);
        public T Read<T>(string text) => JsonSerializer.Deserialize<T>(text, Json)!;
    }

    private sealed class Clock : IClock
    {
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public Task Delay(TimeSpan delay, CancellationToken cancellation) => Task.CompletedTask;
    }

    // 4. A sign-in by a single-use code whose answer is lost is never resent with the same code (the server would refuse
    // it as unknown and the phone would read "no account"): the phone reads "offline" and the game asks for a new code.
    [Test]
    public async Task ASingleUseCodeIsNeverResent()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Services.AddSingleton<IPlayGamesVerifier>(new OneShotVerifier());
        });
        var old = new Phone();
        var first = new ArenaClient(new HttpClientTransport(host.Client), new TextJson(), new Clock(), old);
        Assert.That((await first.CreateAccount()).IsOk);
        Assert.That((await first.LinkPlayGames(FakePlayGamesVerifier.Prefix + "pg-z#1")).IsOk);

        var network = new LosesAnAnswer(new HttpClientTransport(host.Client)) { Armed = true };
        var fresh = new ArenaClient(network, new TextJson(), new Clock(), new Phone());
        AccountCheck lost = await fresh.CheckAccount(FakePlayGamesVerifier.Prefix + "pg-z#2");
        Assert.That(lost.State, Is.EqualTo(AccountState.Offline), "a lost answer is not \"no account\"");
        AccountCheck found = await fresh.CheckAccount(FakePlayGamesVerifier.Prefix + "pg-z#3");
        Assert.That(found.State, Is.EqualTo(AccountState.PlayGamesAccountFound));
        Assert.That(found.PlayGamesPlayerId, Is.EqualTo(old.Account!.playerId));
    }
}
