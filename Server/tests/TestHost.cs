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

    private TestHost(WebApplication app, HttpClient client, FakeClock clock)
    {
        App = app;
        Client = client;
        Clock = clock;
    }

    public static async Task<TestHost> Start(string environment = "Production", Action<WebApplicationBuilder>? configure = null)
    {
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero));
        WebApplication app = ServerApp.Build(Array.Empty<string>(), builder =>
        {
            builder.Environment.EnvironmentName = environment;
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddSingleton<TimeProvider>(clock);
            configure?.Invoke(builder);
        });
        await app.StartAsync();
        return new TestHost(app, new HttpClient { BaseAddress = new Uri(app.Urls.First()) }, clock);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await App.StopAsync();
        await App.DisposeAsync();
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
