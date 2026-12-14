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
    public FakeClock Clock { get; }
    public TempDatabase Database { get; }

    private TestHost(WebApplication app, HttpClient client, FakeClock clock, TempDatabase database)
    {
        App = app;
        Client = client;
        Clock = clock;
        Database = database;
    }

    public static async Task<TestHost> Start(string environment = "Production", Action<WebApplicationBuilder>? configure = null)
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero));
        var database = new TempDatabase();
        WebApplication app = ServerApp.Build(Array.Empty<string>(), builder =>
        {
            builder.Environment.EnvironmentName = environment;
            builder.Configuration["Server:Database"] = database.Path;
            builder.Configuration["Server:StorePatienceMs"] = "300";
            builder.Configuration["Server:RetentionJob"] = "false";
            // Every test talks from 127.0.0.1: rate limits high unless a test sets its own.
            foreach (string limit in new[] { "PerAddress", "PerToken", "AccountsPerAddressPerHour", "SessionsPerAddress" })
                builder.Configuration["Server:Limits:" + limit] = "1000000";
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddSingleton<TimeProvider>(clock);
            configure?.Invoke(builder);
        });
        await app.StartAsync();
        return new TestHost(app, new HttpClient { BaseAddress = new Uri(app.Urls.First()) }, clock, database);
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
