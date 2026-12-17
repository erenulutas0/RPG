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
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cryptforge.Server.Soak;

// The server for hours (docs/73 task 35). The real host in this process on a loopback port; players (the game's
// ArenaClient over HTTP) fight their tickets, upload saves and look at their league, paced over the day. The server's
// clock runs Speed times the wall's (an hour of the day a wall minute), from a Wednesday of the season's last week, so
// days pass and tickets come back, and the season turns about two thirds of the way in. Inside the run: a graceful
// restart, an online backup, the season's turn. Every minute: the process's memory, handles and threads, the database's
// and WAL's size, the fights and the fight call's P95, as the client sees it and as the server's request log has it. At the end every answer is checked against the database, as the
// drill does: nothing missing, doubled or unanswered.
public static class SoakRun
{
    public sealed record Options(int Players, double Minutes, string Folder, double RestartAt, double BackupAt, double Speed = 60);

    // P95Ms: the fight call as the client sees it; ServerP95Ms: as the server's own request log has it (task 42h).
    public sealed record Minute(int At, long Fights, long FightsInMinute, double P95Ms, double ServerP95Ms, double WorkingSetMb, double ManagedMb,
        int Handles, int Threads, double DatabaseMb, double WalMb, long Errors, string Note);

    public sealed record Report(Options Options, IReadOnlyList<Minute> Minutes, int Stored, int Missing, int Doubled, int Unanswered,
        bool BackupOk, bool SeasonTurned, double Seconds);

    // Wednesday 2027-01-06 00:00 UTC: the five days to Monday 2027-01-11, the end of week 4 of season 1 (Leagues.Epoch
    // 2026-12-14), are two wall hours at 60 times, so the season turns two hours in.
    public static readonly DateTimeOffset Start = new(2027, 1, 6, 0, 0, 0, TimeSpan.Zero);

    private sealed class Player
    {
        public ArenaClient Client = null!;
        public readonly RecordingStore Store = new();
        public readonly Dictionary<string, string> Answers = new(StringComparer.Ordinal);
        public long Revision;
        public int Index;
    }

    public static async Task<Report> Run(Options options, TextWriter progress, CancellationToken cancellation = default)
    {
        Directory.CreateDirectory(options.Folder);
        string database = Path.Combine(options.Folder, "soak.db");
        foreach (string f in new[] { database, database + "-wal", database + "-shm" })
        {
            if (File.Exists(f))
                File.Delete(f);
        }
        var wall = Stopwatch.StartNew();
        var clock = new ScaledClock(Start, options.Speed, wall);
        var requestLog = new ServerRequestLog();
        WebApplication server = Host(database, clock, "http://127.0.0.1:0", requestLog);
        await server.StartAsync(cancellation);
        var address = new Uri(server.Urls.First());
        progress.WriteLine($"server at {address}; the clock runs x{options.Speed} from {Start:yyyy-MM-dd HH:mm} UTC");

        using var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = 64, PooledConnectionLifetime = TimeSpan.FromMinutes(1) })
        {
            BaseAddress = address,
            Timeout = TimeSpan.FromSeconds(60),
        };
        var transport = new HttpClientTransport(http);
        var json = new TextJson();
        var players = Enumerable.Range(0, options.Players).Select(i => new Player { Index = i }).ToList();
        foreach (Player p in players)
            p.Client = new ArenaClient(transport, json, new ClientClock(clock), p.Store,
                new ClientOptions { MaxAttempts = 3, FirstDelay = TimeSpan.FromMilliseconds(200), MaxDelay = TimeSpan.FromSeconds(2) });
        await ForEach(players, 32, async p =>
        {
            Ensure(await p.Client.CreateAccount(), "create");
            Ensure(await p.Client.SetDefence(Build(p.Index)), "defence");
        });
        progress.WriteLine($"{options.Players} players with defences");

        long fights = 0, errors = 0;
        var latencies = new ConcurrentQueue<double>();
        var stop = new CancellationTokenSource();
        var end = TimeSpan.FromMinutes(options.Minutes);

        async Task Play(Player p)
        {
            var random = new Random(p.Index);
            await Task.Delay(random.Next(0, 60_000), stop.Token).ContinueWith(_ => { });
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    // A pending fight is resent on the player's next turn, after its wait like any other (task 42h: the
                    // resend came at once, again and again, and a fight kept pending by ticket_empty was resent until the
                    // day turned - every player's at the same instant, the herd of 2,000 fights in a day's first minute).
                    if (p.Client.HasPendingFight)
                    {
                        CallResult<FightReply>? resumed = await p.Client.ResumePendingFight();
                        if (resumed is { IsOk: true })
                        {
                            p.Answers[p.Store.LastKey] = resumed.Value.fightId;
                            Interlocked.Increment(ref fights);
                        }
                        else if (resumed is not null && !p.Client.HasPendingFight)
                            p.Answers[p.Store.LastKey] = "refused:" + resumed.ErrorCode;
                    }
                    else
                    {
                        CallResult<OpponentsReply> offer = await p.Client.Opponents();
                        if (offer.IsOk && offer.Value.opponents.Length > 0)
                        {
                            long started = Stopwatch.GetTimestamp();
                            CallResult<FightReply> fight = await p.Client.Fight(new FightRequest
                            {
                                offerId = offer.Value.offerId, opponentId = offer.Value.opponents[0].opponentId, build = Build(p.Index + random.Next(1000)),
                                rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
                            });
                            latencies.Enqueue(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                            if (fight.IsOk)
                            {
                                p.Answers[p.Store.LastKey] = fight.Value.fightId;
                                Interlocked.Increment(ref fights);
                            }
                            else
                            {
                                if (fight.Status >= 500 && fight.ErrorCode != ErrorCodes.Busy)
                                    Interlocked.Increment(ref errors);
                                if (!p.Client.HasPendingFight)
                                    p.Answers[p.Store.LastKey] = "refused:" + fight.ErrorCode;
                            }
                        }
                        else if (offer.Status >= 500 && offer.ErrorCode != ErrorCodes.Busy)
                            Interlocked.Increment(ref errors);
                        if (random.Next(5) == 0)
                        {
                            byte[] save = new byte[4096];
                            random.NextBytes(save);
                            CallResult<SaveUploadReply> saved = await p.Client.UploadSave(p.Revision, save);
                            if (saved.IsOk)
                                p.Revision = saved.Value.header.revision;
                        }
                        if (random.Next(4) == 0)
                        {
                            CallResult<LeagueReply> league = await p.Client.League();
                            if (!league.IsOk && league.Status >= 500)
                                Interlocked.Increment(ref errors);
                            CallResult<ClaimsReply> claims = await p.Client.Claims();
                            foreach (ClaimView claim in claims.IsOk ? claims.Value.claims.Where(c => !c.collected) : Array.Empty<ClaimView>())
                                await p.Client.Collect(claim.claimId);
                        }
                    }
                }
                catch (InvalidOperationException) when (stop.IsCancellationRequested)
                {
                }
                // Five tickets a day of the server's: a player comes back about every two of its hours (two wall minutes).
                await Task.Delay(TimeSpan.FromMilliseconds(random.Next(60_000, 180_000) / options.Speed * 60), stop.Token).ContinueWith(_ => { });
            }
        }

        Task load = Task.WhenAll(players.Select(Play));
        var minutes = new List<Minute>();
        bool restarted = false, backedUp = false, backupOk = false;
        long lastFights = 0;
        string seasonWeek = Leagues.WeekKey(Leagues.WeekStart(Start));
        bool turned = false;
        using var self = Process.GetCurrentProcess();
        for (int m = 1; wall.Elapsed < end; m++)
        {
            await Task.Delay(TimeSpan.FromMinutes(m) - wall.Elapsed > TimeSpan.Zero ? TimeSpan.FromMinutes(m) - wall.Elapsed : TimeSpan.Zero, cancellation);
            string note = "";
            if (!restarted && m >= options.RestartAt)
            {
                var down = Stopwatch.StartNew();
                await server.StopAsync();
                await server.DisposeAsync();
                server = Host(database, clock, address.GetLeftPart(UriPartial.Authority), requestLog);
                await server.StartAsync(cancellation);
                restarted = true;
                note = $"restarted gracefully ({down.Elapsed.TotalMilliseconds:0} ms down)";
            }
            if (!backedUp && m >= options.BackupAt)
            {
                var output = new StringWriter();
                string backup = Path.Combine(options.Folder, "soak-backup.db");
                if (File.Exists(backup))
                    File.Delete(backup);
                backupOk = Admin.Run(new[] { "backup", backup }, output, database) == 0;
                backedUp = true;
                note = (note.Length > 0 ? note + "; " : "") + $"backup online: {(backupOk ? "ok" : "FAILED")} ({Mb(backup):0.0} MB)";
            }
            if (!turned && Leagues.WeekStart(clock.GetUtcNow()) != Leagues.WeekStart(Start))
            {
                turned = true;
                note = (note.Length > 0 ? note + "; " : "") + $"the season turned (server time {clock.GetUtcNow():yyyy-MM-dd HH:mm})";
            }
            var window = new List<double>();
            while (latencies.TryDequeue(out double ms))
                window.Add(ms);
            window.Sort();
            self.Refresh();
            long now = Interlocked.Read(ref fights);
            var row = new Minute(m, now, now - lastFights, window.Count == 0 ? 0 : window[Math.Min(window.Count - 1, (int)(0.95 * window.Count))],
                ServerRequestLog.P95(requestLog.TakeFights()), self.WorkingSet64 / 1048576.0, GC.GetTotalMemory(false) / 1048576.0, self.HandleCount, self.Threads.Count, Mb(database),
                Mb(database + "-wal"), Interlocked.Read(ref errors), note);
            lastFights = now;
            minutes.Add(row);
            progress.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{row.At,4} min: {row.Fights} fights (+{row.FightsInMinute}), P95 {row.P95Ms:0.0} ms (server {row.ServerP95Ms:0.0} ms), {row.WorkingSetMb:0} MB, {row.Handles} handles, db {row.DatabaseMb:0.0} MB {note}"));
        }
        stop.Cancel();
        await load;
        await server.StopAsync();
        await server.DisposeAsync();
        SqliteConnection.ClearAllPools();

        var stored = new Dictionary<string, string>(StringComparer.Ordinal);
        int doubled;
        bool seasonClosed;
        using (var connection = new SqliteConnection($"Data Source={database};Mode=ReadOnly;Pooling=False"))
        {
            connection.Open();
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = "SELECT player_id || ':' || idem_key, fight_id FROM fight_keys;";
                using SqliteDataReader reader = command.ExecuteReader();
                while (reader.Read())
                    stored[reader.GetString(0)] = reader.GetString(1);
            }
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = "SELECT (SELECT count(*) FROM fights f WHERE NOT EXISTS (SELECT 1 FROM fight_keys k WHERE k.fight_id = f.fight_id)) + " +
                                      "(SELECT count(*) - count(DISTINCT fight_id) FROM fight_keys);";
                doubled = Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
            using (SqliteCommand command = connection.CreateCommand())
            {
                command.CommandText = "SELECT count(*) FROM weeks_closed WHERE week = $w;";
                command.Parameters.AddWithValue("$w", seasonWeek);
                seasonClosed = Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture) == 1;
            }
        }
        var answers = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Player p in players)
            foreach (KeyValuePair<string, string> a in p.Answers)
                answers[p.Store.PlayerId + ":" + a.Key] = a.Value;
        int missing = answers.Count(a => !a.Value.StartsWith("refused:", StringComparison.Ordinal) && (!stored.TryGetValue(a.Key, out string? f) || f != a.Value));
        // A fight still pending when the run stopped was cut by the stop itself, not lost: it is resent on the next launch.
        var pending = new HashSet<string>(players.Where(p => p.Client.HasPendingFight).Select(p => p.Store.PlayerId + ":" + p.Store.LastKey), StringComparer.Ordinal);
        int unanswered = stored.Count(s => (!answers.TryGetValue(s.Key, out string? got) || got != s.Value) && !pending.Contains(s.Key));
        return new Report(options, minutes, stored.Count, missing, doubled, unanswered, backupOk, turned && seasonClosed, wall.Elapsed.TotalSeconds);
    }

    public static string Markdown(Report r)
    {
        var md = new StringBuilder();
        md.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"{r.Options.Players} players, {r.Minutes.Count} minutes, the server's clock x{r.Options.Speed}; a restart at minute {r.Options.RestartAt}, an online backup at {r.Options.BackupAt}."));
        md.AppendLine();
        md.AppendLine("| Minute | Fights | In the minute | P95 ms (client) | P95 ms (server's log) | Working set MB | Managed MB | Handles | Threads | Database MB | WAL MB | Server errors | Note |");
        md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (Minute m in r.Minutes)
            md.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {m.At} | {m.Fights} | {m.FightsInMinute} | {m.P95Ms:0.0} | {m.ServerP95Ms:0.0} | {m.WorkingSetMb:0} | {m.ManagedMb:0.0} | {m.Handles} | {m.Threads} | {m.DatabaseMb:0.0} | {m.WalMb:0.0} | {m.Errors} | {m.Note} |"));
        md.AppendLine();
        md.AppendLine($"Fights stored {r.Stored}; missing {r.Missing}, doubled {r.Doubled}, unanswered {r.Unanswered}; backup {(r.BackupOk ? "ok" : "FAILED")}; " +
                      $"the season turned and closed once: {(r.SeasonTurned ? "yes" : "NO")}.");
        return md.ToString();
    }

    private static double Mb(string file) => File.Exists(file) ? new FileInfo(file).Length / 1048576.0 : 0;

    private static WebApplication Host(string database, TimeProvider clock, string url, ServerRequestLog requestLog) =>
        ServerApp.Build(Array.Empty<string>(), builder =>
        {
            builder.Environment.EnvironmentName = "Production";
            builder.Logging.AddProvider(requestLog);
            builder.WebHost.UseUrls(url);
            builder.Services.AddSingleton(clock);
            builder.Configuration["Server:Database"] = database;
            builder.Configuration["Server:RetentionJob"] = "false";
            foreach (string limit in new[] { "PerAddress", "PerToken", "AccountsPerAddressPerHour", "SessionsPerAddress", "UploadsPerDay" })
                builder.Configuration["Server:Limits:" + limit] = "100000000";
        });

    private static BuildData Build(int i) => RankedBuilds.Data(ArenaRivals.Ranked(35, i));

    private static void Ensure<T>(CallResult<T> result, string what)
    {
        if (!result.IsOk)
            throw new InvalidOperationException($"{what}: {result.Outcome} {result.Status} {result.ErrorCode}");
    }

    private static async Task ForEach(List<Player> players, int workers, Func<Player, Task> work)
    {
        int next = -1;
        await Task.WhenAll(Enumerable.Range(0, workers).Select(async _ =>
        {
            int i;
            while ((i = Interlocked.Increment(ref next)) < players.Count)
                await work(players[i]);
        }));
    }

    // The server's clock: Start plus the wall's time times Speed. Timers (the league closer's minute tick) run on the wall.
    private sealed class ScaledClock : TimeProvider
    {
        private readonly DateTimeOffset _start;
        private readonly double _speed;
        private readonly Stopwatch _wall;
        public ScaledClock(DateTimeOffset start, double speed, Stopwatch wall)
        {
            _start = start;
            _speed = speed;
            _wall = wall;
        }
        public override DateTimeOffset GetUtcNow() => _start + TimeSpan.FromTicks((long)(_wall.Elapsed.Ticks * _speed));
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

    private sealed class RecordingStore : IClientStore
    {
        private StoredAccount? _account;
        private PendingFight? _pending;
        public string LastKey { get; private set; } = "";
        public string PlayerId => _account?.playerId ?? "";
        public StoredAccount LoadAccount() => _account!;
        public void SaveAccount(StoredAccount account) => _account = account;
        public PendingFight LoadPendingFight() => _pending!;
        public void SavePendingFight(PendingFight pending)
        {
            _pending = pending;
            LastKey = pending.key;
        }
        public void ClearPendingFight() => _pending = null;
    }
}

// The server's own request log (task 42h): the host's one line per request ("Cryptforge.Requests": method, route
// template, status, milliseconds), read as a log provider receives it. The fight call's time here is the server's, from
// the request's arrival to its answer; the soak's other P95 is the client's, which adds the client's queue for a
// connection and the network.
public sealed class ServerRequestLog : Microsoft.Extensions.Logging.ILoggerProvider
{
    public const string FightRoute = "/v1/arena/fights";
    private readonly ConcurrentQueue<double> _fights = new();

    public Microsoft.Extensions.Logging.ILogger CreateLogger(string category) =>
        category == "Cryptforge.Requests" ? new Reader(this) : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

    public void Dispose()
    {
    }

    // The fight calls' times logged since the last take, in milliseconds, sorted.
    public double[] TakeFights()
    {
        var taken = new List<double>();
        while (_fights.TryDequeue(out double ms))
            taken.Add(ms);
        taken.Sort();
        return taken.ToArray();
    }

    public static double P95(double[] sorted) => sorted.Length == 0 ? 0 : sorted[Math.Min(sorted.Length - 1, (int)(0.95 * sorted.Length))];

    private sealed class Reader : Microsoft.Extensions.Logging.ILogger
    {
        private readonly ServerRequestLog _owner;
        public Reader(ServerRequestLog owner) => _owner = owner;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel level) => level >= Microsoft.Extensions.Logging.LogLevel.Information;

        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel level, Microsoft.Extensions.Logging.EventId id, TState state, Exception? exception,
            Func<TState, Exception?, string> format)
        {
            if (state is not IReadOnlyList<KeyValuePair<string, object?>> fields)
                return;
            string? method = null, route = null;
            double? ms = null;
            foreach (KeyValuePair<string, object?> field in fields)
            {
                switch (field.Key)
                {
                    case "Method":
                        method = field.Value as string;
                        break;
                    case "Route":
                        route = field.Value as string;
                        break;
                    case "Milliseconds":
                        ms = Convert.ToDouble(field.Value, CultureInfo.InvariantCulture);
                        break;
                }
            }
            if (method == "POST" && route == FightRoute && ms is { } value)
                _owner._fights.Enqueue(value);
        }
    }
}
