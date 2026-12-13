using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Text.Json;
using Cryptforge.Server.Rules;

namespace Cryptforge.Server.Host;

// What an operator sees (docs/73 task 13): one structured log line per request - the route's template (never a path
// with ids in it), the status and the time - and counters. Nothing personal: no player id, no token, no address.
public static class Operations
{
    public const string MeterName = "Cryptforge.Server";

    public static readonly Meter Meter = new(MeterName);
    public static readonly Counter<long> Requests = Meter.CreateCounter<long>("requests");
    public static readonly Counter<long> Fights = Meter.CreateCounter<long>("fights");
    public static readonly Counter<long> Accounts = Meter.CreateCounter<long>("accounts_created");
    public static readonly Counter<long> Refusals = Meter.CreateCounter<long>("errors");
    public static readonly Histogram<double> Latency = Meter.CreateHistogram<double>("request_ms");

    // The same numbers, kept here for GET /metricz.
    private static long _requests, _fights, _accounts, _errors, _rateLimited, _busy;
    private static readonly double[] RecentLatency = new double[1024];
    private static long _latencyCount;

    public static void CountFight()
    {
        Fights.Add(1);
        Interlocked.Increment(ref _fights);
    }

    public static void CountAccount()
    {
        Accounts.Add(1);
        Interlocked.Increment(ref _accounts);
    }

    // Logs and counts every request. The log carries the endpoint's route template, so "/v1/arena/fights/{fightId}"
    // and never the id itself.
    public static void UseRequestLog(this WebApplication app)
    {
        ILogger log = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Cryptforge.Requests");
        app.Use(async (context, next) =>
        {
            long started = Stopwatch.GetTimestamp();
            await next(context);
            double ms = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            string route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "(none)";
            int status = context.Response.StatusCode;
            Requests.Add(1);
            Latency.Record(ms);
            Interlocked.Increment(ref _requests);
            long n = Interlocked.Increment(ref _latencyCount);
            RecentLatency[(n - 1) % RecentLatency.Length] = ms;
            if (status >= 400)
            {
                Refusals.Add(1);
                Interlocked.Increment(ref _errors);
            }
            if (status == StatusCodes.Status429TooManyRequests)
                Interlocked.Increment(ref _rateLimited);
            if (status == StatusCodes.Status503ServiceUnavailable)
                Interlocked.Increment(ref _busy);
            log.LogInformation("request {Method} {Route} {Status} {Milliseconds}", context.Request.Method, route, status, Math.Round(ms, 1));
        });
    }

    // GET /metricz, answered only to the machine itself (loopback): the counters since start and the last 1,024
    // requests' latency.
    public static void MapMetrics(this WebApplication app) =>
        app.MapGet("/metricz", (HttpContext context) =>
        {
            IPAddress? from = context.Connection.RemoteIpAddress;
            if (from is null || !IPAddress.IsLoopback(from))
                return ApiErrors.Reply(Contracts.ErrorCodes.NotFound, "No such endpoint.");
            double[] recent;
            lock (RecentLatency)
                recent = RecentLatency.Take((int)Math.Min(Interlocked.Read(ref _latencyCount), RecentLatency.Length)).OrderBy(x => x).ToArray();
            double Percentile(double p) => recent.Length == 0 ? 0 : recent[Math.Min(recent.Length - 1, (int)(p * recent.Length))];
            return Results.Json(new Dictionary<string, double>
            {
                ["requests"] = Interlocked.Read(ref _requests),
                ["fights"] = Interlocked.Read(ref _fights),
                ["accounts_created"] = Interlocked.Read(ref _accounts),
                ["errors"] = Interlocked.Read(ref _errors),
                ["rate_limited"] = Interlocked.Read(ref _rateLimited),
                ["busy"] = Interlocked.Read(ref _busy),
                ["p50_ms"] = Math.Round(Percentile(0.5), 2),
                ["p95_ms"] = Math.Round(Percentile(0.95), 2),
            });
        });
}

// Retention (docs/73 task 13; docs/55 4.3): fights older than 90 days go with their matches, sides and keys; accounts
// that never played (no defence, no save, no fight) go after 30 days; accounts with no sign-in for 400 days go too.
public sealed class Retention
{
    public static readonly TimeSpan FightsKept = TimeSpan.FromDays(90);
    public static readonly TimeSpan UnusedAccountKept = TimeSpan.FromDays(30);
    public static readonly TimeSpan IdleAccountKept = TimeSpan.FromDays(400);

    private readonly IStore _store;
    private readonly TimeProvider _clock;

    public Retention(IStore store, TimeProvider clock)
    {
        _store = store;
        _clock = clock;
    }

    public sealed record Result(int Fights, int Accounts);

    public Result Run()
    {
        DateTimeOffset now = _clock.GetUtcNow();
        int fights = _store.Write(s => s.DeleteFightsBefore(now - FightsKept));
        _store.Write(s => s.DeleteSpentSessions(now));
        IReadOnlyList<string> dead = _store.Read(s => s.DeadAccounts(now - UnusedAccountKept, now - IdleAccountKept));
        foreach (string playerId in dead)
            _store.Write(s => s.DeletePlayer(playerId));
        return new Result(fights, dead.Count);
    }
}

// Runs the retention once a day.
public sealed class RetentionJob : BackgroundService
{
    private readonly Retention _retention;

    public RetentionJob(Retention retention) => _retention = retention;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                _retention.Run();
            }
            catch (StoreBusyException)
            {
                // Tomorrow, or the next start.
            }
            try
            {
                await Task.Delay(TimeSpan.FromDays(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
