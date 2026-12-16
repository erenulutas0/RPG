using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Cryptforge.Arena;
using Cryptforge.Server.Client;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Cryptforge.Server.Load;

// Simulated players over a compressed season (docs/73 task 14). The real host runs in this process on a loopback port,
// on a clock the run moves a day at a time; each player is an ArenaClient (the game's own client) over HTTP. Every day
// every player takes an offer and fights its five tickets, a fifth of them upload a save, and once a week each looks
// at its league (which closes the ended week). Measured: fights a second, the fight call's latency, the database's
// growth, and how throughput changes with the number of concurrent players (the first bottleneck).
public static class LoadRun
{
    // KeepDatabase: play against the database already in the folder (task 20's large one) instead of a new one.
    public sealed record Options(int Players, int Days, int Workers, string Folder, bool KeepDatabase = false);

    public sealed record Report(int Players, int Days, int Workers, long Fights, long Failed, double Seconds, double FightsPerSecond,
        double P50Ms, double P95Ms, double P99Ms, long DatabaseBytes, long WalBytes, long OtherCalls);

    public static async Task<Report> Run(Options options, TextWriter progress)
    {
        Directory.CreateDirectory(options.Folder);
        string database = Path.Combine(options.Folder, "load.db");
        foreach (string f in new[] { database, database + "-wal", database + "-shm" })
        {
            if (!options.KeepDatabase && File.Exists(f))
                File.Delete(f);
        }
        var clock = new SimulatedClock(new DateTimeOffset(2026, 12, 14, 6, 0, 0, TimeSpan.Zero));
        WebApplication app = ServerApp.Build(Array.Empty<string>(), builder =>
        {
            builder.Environment.EnvironmentName = "Production";
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddSingleton<TimeProvider>(clock);
            builder.Configuration["Server:Database"] = database;
            builder.Configuration["Server:RetentionJob"] = "false";
            builder.Configuration["Server:LeagueCloser"] = "false";
            foreach (string limit in new[] { "PerAddress", "PerToken", "AccountsPerAddressPerHour", "SessionsPerAddress" })
                builder.Configuration["Server:Limits:" + limit] = "100000000";
        });
        await app.StartAsync();
        try
        {
            using var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = options.Workers * 2 })
            {
                BaseAddress = new Uri(app.Urls.First()),
                Timeout = TimeSpan.FromSeconds(60),
            };
            var transport = new HttpClientTransport(http);
            var json = new TextJson();
            var players = new List<ArenaClient>(options.Players);
            for (int i = 0; i < options.Players; i++)
                players.Add(new ArenaClient(transport, json, new ClientClock(clock), new MemoryStore()));

            await ForEach(players, options.Workers, async (client, i) =>
            {
                Ensure(await client.CreateAccount(), "create");
                Ensure(await client.SetDefence(Build(i)), "defence");
            });
            progress.WriteLine($"{options.Players} players with defences");

            var revisions = new long[options.Players];
            var latencies = new ConcurrentBag<double>();
            long fights = 0, failed = 0, other = 0;
            var watch = Stopwatch.StartNew();
            for (int day = 0; day < options.Days; day++)
            {
                await ForEach(players, options.Workers, async (client, i) =>
                {
                    for (int t = 0; t < Tickets.PerDay; t++)
                    {
                        CallResult<OpponentsReply> offer = await client.Opponents();
                        Interlocked.Increment(ref other);
                        if (!offer.IsOk || offer.Value.opponents.Length == 0)
                        {
                            Interlocked.Increment(ref failed);
                            continue;
                        }
                        var started = Stopwatch.GetTimestamp();
                        CallResult<FightReply> fight = await client.Fight(new FightRequest
                        {
                            offerId = offer.Value.offerId, opponentId = offer.Value.opponents[0].opponentId, build = Build(i * 7 + t),
                            rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
                        });
                        latencies.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                        if (fight.IsOk)
                            Interlocked.Increment(ref fights);
                        else
                            Interlocked.Increment(ref failed);
                    }
                    if (i % 5 == day % 5)
                    {
                        CallResult<SaveUploadReply> saved = await client.UploadSave(revisions[i], Save(i, day));
                        if (saved.IsOk)
                            revisions[i] = saved.Value.header.revision;
                        Interlocked.Increment(ref other);
                    }
                    if (day % 7 == 6)
                    {
                        await client.League();
                        Interlocked.Increment(ref other);
                    }
                });
                clock.Advance(TimeSpan.FromDays(1));
                progress.WriteLine($"day {day + 1}: {Interlocked.Read(ref fights)} fights, {watch.Elapsed.TotalSeconds:0.0} s");
            }
            watch.Stop();
            double[] sorted = latencies.OrderBy(x => x).ToArray();
            double P(double q) => sorted.Length == 0 ? 0 : sorted[Math.Min(sorted.Length - 1, (int)(q * sorted.Length))];
            return new Report(options.Players, options.Days, options.Workers, fights, failed, watch.Elapsed.TotalSeconds,
                fights / watch.Elapsed.TotalSeconds, P(0.5), P(0.95), P(0.99), Size(database), Size(database + "-wal"), other);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        }
    }

    // What one fight costs inside the write transaction before any SQL: resolving both builds, the best-of-three and
    // encoding its event log - the part of FightService.Fight that holds the single write lock without touching the
    // database. Single-threaded, after a warm-up.
    public static (double SimulateMs, double EncodeMs) CoreCost(int fights)
    {
        ArenaRules rules = ArenaRules.Current;
        double simulate = 0, encode = 0;
        for (int i = -200; i < fights; i++)
        {
            ArenaBuild a = ArenaRivals.Ranked(77, i & 1023, rules), b = ArenaRivals.Ranked(78, (i * 7) & 1023, rules);
            var log = new DuelLog();
            long t0 = Stopwatch.GetTimestamp();
            DuelCore.BestOfThree(ArenaResolver.Resolve(a, rules), ArenaResolver.Resolve(b, rules), i, log);
            long t1 = Stopwatch.GetTimestamp();
            EventLogCodec.Encode(log);
            long t2 = Stopwatch.GetTimestamp();
            if (i < 0)
                continue;
            simulate += Stopwatch.GetElapsedTime(t0, t1).TotalMilliseconds;
            encode += Stopwatch.GetElapsedTime(t1, t2).TotalMilliseconds;
        }
        return (simulate / fights, encode / fights);
    }

    public static string Markdown(IReadOnlyList<Report> reports)
    {
        var text = new StringBuilder();
        text.AppendLine("| Players | Days | Concurrent | Fights | Failed | Seconds | Fights/s | P50 ms | P95 ms | P99 ms | Database | WAL |");
        text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (Report r in reports)
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {r.Players:N0} | {r.Days} | {r.Workers} | {r.Fights:N0} | {r.Failed} | {r.Seconds:0.0} | {r.FightsPerSecond:0} | " +
                $"{r.P50Ms:0.0} | {r.P95Ms:0.0} | {r.P99Ms:0.0} | {r.DatabaseBytes / 1048576.0:0.0} MB | {r.WalBytes / 1048576.0:0.0} MB |"));
        }
        return text.ToString();
    }

    private static void Ensure<T>(CallResult<T> result, string what)
    {
        if (!result.IsOk)
            throw new InvalidOperationException($"{what}: {result.Outcome} {result.ErrorCode} {result.Message}");
    }

    private static BuildData Build(int i) => RankedBuilds.Data(ArenaRivals.Ranked(77, i));

    private static byte[] Save(int player, int day)
    {
        var bytes = new byte[2048];
        new Random(player * 1000 + day).NextBytes(bytes);
        return bytes;
    }

    private static long Size(string file) => File.Exists(file) ? new FileInfo(file).Length : 0;

    private static async Task ForEach(List<ArenaClient> players, int workers, Func<ArenaClient, int, Task> work)
    {
        int next = -1;
        await Task.WhenAll(Enumerable.Range(0, workers).Select(async _ =>
        {
            int i;
            while ((i = Interlocked.Increment(ref next)) < players.Count)
                await work(players[i], i);
        }));
    }

    private sealed class SimulatedClock : TimeProvider
    {
        private long _ticks;
        public SimulatedClock(DateTimeOffset start) => _ticks = start.UtcTicks;
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);
        public void Advance(TimeSpan by) => Interlocked.Add(ref _ticks, by.Ticks);
    }

    private sealed class ClientClock : IClock
    {
        private readonly TimeProvider _clock;
        public ClientClock(TimeProvider clock) => _clock = clock;
        public DateTimeOffset UtcNow => _clock.GetUtcNow();
        public Task Delay(TimeSpan delay, CancellationToken cancellation) => Task.Delay(delay, cancellation);
    }

    private sealed class TextJson : IJson
    {
        private static readonly JsonSerializerOptions Options = new() { IncludeFields = true };
        public string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
        public T Read<T>(string text) => JsonSerializer.Deserialize<T>(text, Options)!;
    }

    private sealed class MemoryStore : IClientStore
    {
        private StoredAccount? _account;
        private PendingFight? _pending;
        public StoredAccount LoadAccount() => _account!;
        public void SaveAccount(StoredAccount account) => _account = account;
        public PendingFight LoadPendingFight() => _pending!;
        public void SavePendingFight(PendingFight pending) => _pending = pending;
        public void ClearPendingFight() => _pending = null;
    }
}
