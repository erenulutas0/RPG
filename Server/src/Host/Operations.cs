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
    public static readonly Counter<long> JobFailures = Meter.CreateCounter<long>("job_failures");
    public static readonly Histogram<double> Latency = Meter.CreateHistogram<double>("request_ms");

    // The same numbers, kept here for GET /metricz.
    private static long _requests, _fights, _accounts, _errors, _rateLimited, _busy, _jobFailures, _storageFull;
    private static readonly double[] RecentLatency = new double[1024];
    private static long _latencyCount;

    public static void CountFight()
    {
        Fights.Add(1);
        Interlocked.Increment(ref _fights);
    }

    // The ceiling's answer (task 20), counted.
    public const string StorageFullMessage = "The server's storage is full; this waits until an operator makes room.";

    public static IResult StorageFull()
    {
        CountStorageFull();
        return ApiErrors.Reply(Contracts.ErrorCodes.StorageFull, StorageFullMessage);
    }

    public static void CountStorageFull() => Interlocked.Increment(ref _storageFull);

    public static void CountJobFailure()
    {
        JobFailures.Add(1);
        Interlocked.Increment(ref _jobFailures);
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
            // An exception after the answer started passes the error middleware (it cannot rewrite a started answer) and
            // the connection is cut; it is still logged and counted, as a 500 (task 42, the review of task 17).
            bool failed = false;
            try
            {
                await next(context);
            }
            catch (Exception)
            {
                failed = true;
                throw;
            }
            finally
            {
                Record(context, started, failed);
            }
        });

        void Record(HttpContext context, long started, bool failed)
        {
            double ms = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            string route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "(none)";
            int status = LoggedStatus(context, failed);
            Requests.Add(1);
            Latency.Record(ms);
            Interlocked.Increment(ref _requests);
            long n = Interlocked.Increment(ref _latencyCount);
            RecentLatency[(n - 1) % RecentLatency.Length] = ms;
            if (CountsAsError(status))
            {
                Refusals.Add(1);
                Interlocked.Increment(ref _errors);
            }
            // By the error's code (task 25); a status with no code of ours (the framework's own) by the status.
            string? code = context.Items.TryGetValue(ApiErrors.CodeItem, out object? c) ? c as string : null;
            if (code == Contracts.ErrorCodes.RateLimited || code is null && status == StatusCodes.Status429TooManyRequests)
                Interlocked.Increment(ref _rateLimited);
            if (code == Contracts.ErrorCodes.Busy || code is null && status == StatusCodes.Status503ServiceUnavailable)
                Interlocked.Increment(ref _busy);
            log.LogInformation("request {Method} {Route} {Status} {Milliseconds}", context.Request.Method, route, status, Math.Round(ms, 1));
        }
    }

    // The status the log records: a client that hung up mid-answer is 499 (nginx's "client closed request") whatever the
    // server was doing - it is not the server's error (the review of task 42); an exception otherwise is a 500.
    public const int ClientClosedRequest = 499;

    public static int LoggedStatus(HttpContext context, bool failed) =>
        context.RequestAborted.IsCancellationRequested ? ClientClosedRequest
        : failed ? StatusCodes.Status500InternalServerError
        : context.Response.StatusCode;

    // Counted in "errors" and "refusals": every status from 400, except a client's hang-up.
    public static bool CountsAsError(int status) => status >= 400 && status != ClientClosedRequest;

    // GET /metricz on its own loopback port only (Server:MetricsPort, task 19: behind a reverse proxy on the same machine
    // every caller is loopback, so "loopback only" on the public port was public). Off without the port; and on the
    // public port it is the fallback's 404, as any unknown path.
    public static void MapMetrics(this WebApplication app, int port)
    {
        if (port <= 0)
            return;
        app.MapGet("/metricz", (HttpContext context) =>
        {
            IPAddress? from = context.Connection.RemoteIpAddress;
            if (context.Connection.LocalPort != port || from is null || !IPAddress.IsLoopback(from))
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
                ["job_failures"] = Interlocked.Read(ref _jobFailures),
                ["storage_full"] = Interlocked.Read(ref _storageFull),
                ["database_mb"] = Math.Round(context.RequestServices.GetRequiredService<StorageGuard>().Bytes / 1048576.0, 1),
                ["p50_ms"] = Math.Round(Percentile(0.5), 2),
                ["p95_ms"] = Math.Round(Percentile(0.95), 2),
            });
        });
    }
}

// Retention (docs/73 task 13; docs/55 4.3): fights older than 90 days go with their matches, sides and keys; accounts
// that never played (no defence, no save, no fight) go after 30 days; accounts with saves but no defence and no fight go
// after 90 days without a sign-in (task 42g); accounts with no sign-in for 400 days go too.
public sealed class Retention
{
    public static readonly TimeSpan FightsKept = TimeSpan.FromDays(90);
    public static readonly TimeSpan UnusedAccountKept = TimeSpan.FromDays(30);
    // An account with no defence and no fight - saves only - goes after 90 days without a sign-in (task 42g, T36): a
    // filler's saves no longer keep its accounts 400 days.
    public static readonly TimeSpan SavesOnlyAccountKept = TimeSpan.FromDays(90);
    public static readonly TimeSpan IdleAccountKept = TimeSpan.FromDays(400);

    // Old fights go in short transactions (task 20): a day of 50,000 never holds the write lock long, and the fights'
    // requests take their turns between batches (SqliteStore's writer gate). Measured on 4.5 million fights a fixed
    // batch of 250 still held the lock up to 390 ms (the fights' ids are random, so their rows are spread over the file),
    // so the batch adapts: halved when one takes more than SlowBatchMs, grown by half when one takes under FastBatchMs,
    // between MinBatch and the configured size's four times.
    public const int DefaultBatch = 250;
    public const int MinBatch = 10;
    public const double SlowBatchMs = 40;
    public const double FastBatchMs = 15;

    private readonly IStore _store;
    private readonly TimeProvider _clock;
    private readonly int _batch;

    public Retention(IStore store, TimeProvider clock, int batch = DefaultBatch)
    {
        _store = store;
        _clock = clock;
        _batch = Math.Max(1, batch);
    }

    public sealed record Result(int Fights, int Accounts);

    // The last run's batches and its longest, in milliseconds (for the README's measure and the tests).
    public int Batches { get; private set; }
    public double LongestBatchMs { get; private set; }
    // A test seam: runs between the list of dead accounts and each delete (the review of task 42g).
    public Action<string>? BeforeDelete { get; set; }

    // stop: ends the run after the batch or the account in hand; the next run goes on from there.
    public Result Run(CancellationToken stop = default)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        int fights = 0, deleted;
        Batches = 0;
        LongestBatchMs = 0;
        int size = _batch;
        do
        {
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            int asked = size;
            deleted = _store.Write(s => s.DeleteFightsBefore(now - FightsKept, asked));
            double ms = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            LongestBatchMs = Math.Max(LongestBatchMs, ms);
            Batches++;
            fights += deleted;
            if (deleted < asked || stop.IsCancellationRequested)
                break;
            if (ms > SlowBatchMs)
                size = Math.Max(MinBatch, size / 2);
            else if (ms < FastBatchMs)
                size = Math.Min(_batch * 4, size + size / 2 + 1);
        }
        while (true);
        if (stop.IsCancellationRequested)
            return new Result(fights, 0);
        _store.Write(s => s.DeleteSpentSessions(now));
        _store.Write(s => s.DeletePastDays(Tickets.Day(now)));
        IReadOnlyList<string> dead = _store.Read(s => s.DeadAccounts(now - UnusedAccountKept, now - SavesOnlyAccountKept, now - IdleAccountKept));
        int accounts = 0;
        foreach (string playerId in dead)
        {
            if (stop.IsCancellationRequested)
                break;
            BeforeDelete?.Invoke(playerId);
            if (_store.Write(s => s.DeleteDeadAccount(playerId, now - UnusedAccountKept, now - SavesOnlyAccountKept, now - IdleAccountKept)))
                accounts++;
        }
        return new Result(fights, accounts);
    }
}

// Runs the retention once a day.
public sealed class RetentionJob : BackgroundService
{
    private readonly Retention _retention;
    private readonly ILogger _log;
    private readonly TimeSpan _retry;
    private readonly IHostApplicationLifetime _life;

    public RetentionJob(Retention retention, ILoggerFactory logs, IConfiguration configuration, IHostApplicationLifetime life)
    {
        _life = life;
        _retention = retention;
        _log = logs.CreateLogger("Cryptforge.Jobs");
        _retry = BackgroundJob.RetryDelay(configuration);
    }

    // On a thread of its own from the first turn: a day of 50,000 old fights takes 20 seconds, and neither the start nor a
    // stop may wait for it. (The league closer's first turn is inside the start on purpose.) A run ends when a stop
    // begins: stoppingToken comes only after the services before this one have stopped, the listener's last requests among
    // them, and retention would take the write lock from those meanwhile.
    protected override Task ExecuteAsync(CancellationToken stoppingToken) =>
        Task.Run(() => BackgroundJob.Loop("retention", () => _retention.Run(_life.ApplicationStopping), TimeSpan.FromDays(1), _retry, _log,
            stoppingToken), CancellationToken.None);
}

// The loop of a background job (task 17): a failure of any kind is logged by type and stack (never its message), counted
// in "job_failures", and tried again after a short delay - it never stops the host. Busy is not a failure: the next turn.
public static class BackgroundJob
{
    public static TimeSpan RetryDelay(IConfiguration configuration) =>
        TimeSpan.FromSeconds(int.TryParse(configuration["Server:JobRetrySeconds"], out int s) && s > 0 ? s : 60);

    // One turn; false when the next one should come after the retry delay.
    public static bool Turn(string name, Action work, ILogger log)
    {
        try
        {
            work();
            return true;
        }
        catch (StoreBusyException)
        {
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            Operations.CountJobFailure();
            log.LogError("{Job} failed: {Type}\n{Stack}", name, e.GetType().FullName, e.StackTrace ?? "");
        }
        return false;
    }

    // wait: how long until the loop's first turn (none by default).
    public static async Task Loop(string name, Action work, TimeSpan every, TimeSpan retry, ILogger log, CancellationToken stoppingToken,
        TimeSpan wait = default)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (wait > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(wait, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
            wait = Turn(name, work, log) ? every : retry;
        }
    }
}
