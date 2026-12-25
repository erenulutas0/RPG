using Cryptforge.Server.Host;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Cryptforge.Server.Tests;

// The real host on a free local port with a fake clock, talked to over HTTP (no test-host package is allowed).
public sealed class TestHost : IAsyncDisposable
{
    public WebApplication App { get; }
    public HttpClient Client { get; }
    // The metrics' own loopback port (Server:MetricsPort, task 19).
    public HttpClient Metrics { get; }
    public int MetricsPort { get; }
    public FakeClock Clock { get; }
    public TempDatabase Database { get; }

    private TestHost(WebApplication app, HttpClient client, FakeClock clock, TempDatabase database, int metricsPort)
    {
        App = app;
        Client = client;
        MetricsPort = metricsPort;
        Metrics = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{metricsPort}") };
        Clock = clock;
        Database = database;
    }

    public static async Task<TestHost> Start(string environment = "Production", Action<WebApplicationBuilder>? configure = null)
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero));
        var database = new TempDatabase();
        int metricsPort = FreePort();
        WebApplication app = ServerApp.Build(Array.Empty<string>(), builder =>
        {
            builder.Configuration["Server:MetricsPort"] = metricsPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
            builder.Environment.EnvironmentName = environment;
            builder.Configuration["Server:Database"] = database.Path;
            builder.Configuration["Server:StorePatienceMs"] = "300";
            builder.Configuration["Server:RetentionJob"] = "false";
            // Every test talks from 127.0.0.1: rate limits high unless a test sets its own.
            ServerSettings.LiftCallerLimits(builder.Configuration);
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddSingleton<TimeProvider>(clock);
            configure?.Invoke(builder);
        });
        await app.StartAsync();
        string publicUrl = app.Urls.First(u => !u.EndsWith(":" + metricsPort, StringComparison.Ordinal));
        return new TestHost(app, new HttpClient { BaseAddress = new Uri(publicUrl) }, clock, database, metricsPort);
    }

    private static int _port = 20000 + Random.Shared.Next(9000);

    // A port for a listener the test starts itself. One the system hands out (port 0) comes from the range it also gives to every outgoing
    // call, and a call of another test took it before the host did (GitHub, 2026-12-24). These lie under that range on Linux (32768) and
    // on Windows (49152), and none is given twice.
    public static int FreePort()
    {
        while (true)
        {
            int port = 20000 + Interlocked.Increment(ref _port) % 10000;
            try
            {
                var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, port);
                listener.Start();
                listener.Stop();
                return port;
            }
            catch (System.Net.Sockets.SocketException)
            {
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await App.StopAsync();
        await App.DisposeAsync();
        Database.Dispose();
    }
}

// A database file in its own temporary folder, removed afterwards (with its -wal and -shm files).
public sealed class TempDatabase : IDisposable
{
    private readonly string _folder;

    public string Path { get; }

    public TempDatabase()
    {
        _folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cryptforge-server-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
        Path = System.IO.Path.Combine(_folder, "arena.db");
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // A file still held by a pooled connection on Windows; the temp folder is cleaned later.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

// A clock the tests move by hand. UTC.
public sealed class FakeClock : TimeProvider
{
    private DateTimeOffset _now;

    public FakeClock(DateTimeOffset start) => _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;

    public void Set(DateTimeOffset to) => _now = to;
}
