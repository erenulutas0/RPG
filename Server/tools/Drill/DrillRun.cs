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

namespace Cryptforge.Server.Drill;

// The update drill (docs/73 task 21). The real host runs in this process on a loopback port, under today's arena table,
// and every player (the game's own ArenaClient, over HTTP) fights. A third of the way in, the server is stopped
// gracefully while fights are in flight - the update - and started again on the same port and database under the six
// heroes' table (Server:Rules=six), with the clock moved across the Monday 00:00 that ends a season: a rules change and a
// season's turn in the same minute. The players retry as the game does: a fight with no answer is resent with its key;
// a fight refused with update_required makes the player "update" to the new table. Afterwards the database is read
// against every answer the players got: no fight missing (answered but not stored), doubled (one key, two fights) or
// unanswered (stored, but its player never got it).
public static class DrillRun
{
    // DownSeconds: how long the server stays down between the stop and the start, as a real update's restart takes; long
    // enough that the clients' own retries give up and the game resends its fights with their keys.
    // Hard: the stop does not wait - StopAsync with its wait already cancelled, inside this process. Kestrel cuts the
    // connections with requests in flight, so a fight can be made and its answer lost, and the next start must still give
    // it to its player under the new table. It is not a process kill (task 42f): the process lives on, the requests'
    // own code runs to its end and the stop's callbacks run. A real kill inside an open write is
    // StoreTests.AKilledProcessLeavesNoHalfWrittenFight, which kills a process of its own.
    public sealed record Options(int Players, int FightsEach, string Folder, double DownSeconds = 8, bool Hard = false);

    public sealed record Report(bool Hard, int Players, int FightsEach, long Answered, long AnsweredBeforeStop, int InFlightAtStop, double StopMs,
        double DownMs, bool WalFolded, long UpdateRefusals, long OfflineResends, long ServerErrors, int StoredFights, int Missing,
        int Doubled, int Unanswered, int StillPending, int MatchesToday, int MatchesSix, string ReplayToday, string ReplaySix,
        bool WeekClosed, int SeasonClaims, int LeagueMembers, double Seconds, int MadeBeforeAnsweredAfter)
    {
        public bool Clean => Missing == 0 && Doubled == 0 && Unanswered == 0 && StillPending == 0 && ServerErrors == 0 && (WalFolded || Hard) &&
                             Answered == (long)Players * FightsEach;
    }

    // Sunday 2027-01-10 23:59 UTC: the Monday after ends the fourth week of season 1 (Leagues.Epoch 2026-12-14).
    public static readonly DateTimeOffset Start = new(2027, 1, 10, 23, 59, 0, TimeSpan.Zero);

    private sealed class Player
    {
        public readonly ArenaClient Client;
        public readonly RecordingStore Store;
        public ArenaRules Rules = ArenaRules.Current;
        public readonly int Index;
        // Every key this player sent, with the last answer it got for it: a fight id, or "refused:<code>".
        public readonly Dictionary<string, string> Answers = new(StringComparer.Ordinal);
        public int Answered;
        // Fights this player was answered after the restart.
        public readonly List<string> AnsweredAfter = new();

        public Player(ArenaClient client, RecordingStore store, int index)
        {
            Client = client;
            Store = store;
            Index = index;
        }
    }

    public static async Task<Report> Run(Options options, TextWriter progress)
    {
        Directory.CreateDirectory(options.Folder);
        string database = Path.Combine(options.Folder, "drill.db");
        foreach (string f in new[] { database, database + "-wal", database + "-shm" })
        {
            if (File.Exists(f))
                File.Delete(f);
        }
        var watch = Stopwatch.StartNew();
        var clock = new SimulatedClock(Start);
        WebApplication server = Host(database, clock, "current", "http://127.0.0.1:0");
        await server.StartAsync();
        var address = new Uri(server.Urls.First());
        progress.WriteLine($"server under today's table at {address}");

        using var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = 64, PooledConnectionLifetime = TimeSpan.FromSeconds(2) })
        {
            BaseAddress = address,
            Timeout = TimeSpan.FromSeconds(30),
        };
        var transport = new HttpClientTransport(http);
        var json = new TextJson();
        // Three tries a call: on Windows a refused loopback connection itself takes about two seconds, so the clients' own
        // retries span about six seconds there and well under one on Linux; the outage outlasts them on both.
        var clientOptions = new ClientOptions { MaxAttempts = 3, FirstDelay = TimeSpan.FromMilliseconds(100), MaxDelay = TimeSpan.FromSeconds(1) };
        var players = new List<Player>(options.Players);
        for (int i = 0; i < options.Players; i++)
        {
            var store = new RecordingStore();
            players.Add(new Player(new ArenaClient(transport, json, new ClientClock(clock), store, clientOptions), store, i));
        }
        await ForEach(players, 32, async p =>
        {
            Ensure(await p.Client.CreateAccount(), "create");
            Ensure(await p.Client.SetDefence(Build(p.Rules, p.Index)), "defence");
        });
        progress.WriteLine($"{options.Players} players with defences");

        long answered = 0, updateRefusals = 0, offlineResends = 0, serverErrors = 0;
        int inFlight = 0;
        var stopAt = new TaskCompletionSource();
        var stopped = new TaskCompletionSource();
        var restarted = new TaskCompletionSource();
        long target = (long)options.Players * options.FightsEach;
        // The first player asks for an offer and fights only once the server is down, so that a fight is always sent into the
        // outage: a graceful stop answers the fights in flight, and whether another one was just being sent is chance. The
        // others must bring the stop about without it.
        bool holdOne = options.Players > 1 && target >= 3;

        async Task Play(Player p)
        {
            int tries = 0;
            while (p.Answered < options.FightsEach && tries++ < options.FightsEach * 200)
            {
                CallResult<FightReply>? result;
                Interlocked.Increment(ref inFlight);
                try
                {
                    if (p.Client.HasPendingFight)
                    {
                        result = await p.Client.ResumePendingFight();
                    }
                    else
                    {
                        CallResult<OpponentsReply> offer = await p.Client.Opponents();
                        if (!offer.IsOk || offer.Value.opponents.Length == 0)
                        {
                            if (offer.Status >= 500)
                                Interlocked.Increment(ref serverErrors);
                            await Task.Delay(100);
                            continue;
                        }
                        if (holdOne && p.Index == 0)
                            await stopped.Task;
                        result = await p.Client.Fight(new FightRequest
                        {
                            offerId = offer.Value.offerId, opponentId = offer.Value.opponents[0].opponentId, build = Build(p.Rules, p.Index + 7 * p.Answered),
                            rulesVersion = p.Rules.Version, rulesHash = CoreIdentity.Hex(p.Rules.Hash),
                        });
                    }
                }
                finally
                {
                    Interlocked.Decrement(ref inFlight);
                }
                if (result is null)
                    continue;
                string key = p.Store.LastKey;
                switch (result.Outcome)
                {
                    case CallOutcome.Ok:
                        p.Answers[key] = result.Value.fightId;
                        p.Answered++;
                        if (restarted.Task.IsCompleted)
                            p.AnsweredAfter.Add(result.Value.fightId);
                        if (Interlocked.Increment(ref answered) == target / 3)
                            stopAt.TrySetResult();
                        break;
                    case CallOutcome.UpdateRequired:
                        // The app updates to the server's table; the fight it sent was never made (the key came first).
                        p.Answers[key] = "refused:" + result.ErrorCode;
                        p.Rules = ArenaRules.SixHeroes;
                        Interlocked.Increment(ref updateRefusals);
                        break;
                    case CallOutcome.Offline:
                        // Pending: resent with its key on the next turn of the loop.
                        Interlocked.Increment(ref offlineResends);
                        await Task.Delay(200);
                        break;
                    default:
                        if (result.Status >= 500 && result.ErrorCode != ErrorCodes.Busy)
                            Interlocked.Increment(ref serverErrors);
                        if (!p.Client.HasPendingFight)
                            p.Answers[key] = "refused:" + result.ErrorCode;
                        await Task.Delay(100);
                        break;
                }
            }
        }

        Task load = ForEach(players, Math.Min(64, options.Players), Play);
        await Task.WhenAny(stopAt.Task, load);
        long answeredBeforeStop = Interlocked.Read(ref answered);
        int inFlightAtStop = Volatile.Read(ref inFlight);
        progress.WriteLine($"{answeredBeforeStop} fights answered; stopping with {inFlightAtStop} calls in flight");
        var down = Stopwatch.StartNew();
        await server.StopAsync(options.Hard ? new CancellationToken(true) : CancellationToken.None);
        double stopMs = down.Elapsed.TotalMilliseconds;
        await server.DisposeAsync();
        stopped.TrySetResult();
        var wal = new FileInfo(database + "-wal");
        bool walFolded = !wal.Exists || wal.Length == 0;
        // The update: the clock crosses Monday 00:00 (the week's and the season's end) and the server comes back under
        // the six heroes' table, on the same port.
        await Task.Delay(TimeSpan.FromSeconds(options.DownSeconds));
        clock.Advance(TimeSpan.FromSeconds(90));
        server = Host(database, clock, "six", address.GetLeftPart(UriPartial.Authority));
        await server.StartAsync();
        restarted.TrySetResult();
        double downMs = down.Elapsed.TotalMilliseconds;
        progress.WriteLine($"stopped in {stopMs:0} ms, back under the six heroes' table after {downMs:0} ms; the WAL {(walFolded ? "was" : "was NOT")} folded");
        await load;
        progress.WriteLine($"{Interlocked.Read(ref answered)} fights answered");
        // Everyone looks at the league, which closes the ended week and season (the closer's minute tick is off).
        int claims = 0;
        await ForEach(players, 32, async p =>
        {
            CallResult<LeagueReply> league = await p.Client.League();
            if (!league.IsOk && league.Status >= 500)
                Interlocked.Increment(ref serverErrors);
            CallResult<ClaimsReply> mine = await p.Client.Claims();
            if (mine.IsOk)
                Interlocked.Add(ref claims, mine.Value.claims.Length);
        });
        await server.StopAsync();
        await server.DisposeAsync();
        SqliteConnection.ClearAllPools();

        // The database against the answers.
        var stored = new Dictionary<string, string>(StringComparer.Ordinal);
        int doubled = 0, matchesToday = 0, matchesSix = 0, members = 0, madeBefore = 0;
        bool weekClosed;
        string oldFight = "", sixFight = "";
        using (var connection = new SqliteConnection($"Data Source={database};Mode=ReadOnly;Pooling=False"))
        {
            connection.Open();
            foreach (string[] row in Rows(connection, "SELECT player_id || ':' || idem_key, fight_id FROM fight_keys;"))
                stored[row[0]] = row[1];
            doubled = Scalar(connection, "SELECT count(*) FROM fights f WHERE f.defender_is_rival IN (0, 1) AND NOT EXISTS (SELECT 1 FROM fight_keys k WHERE k.fight_id = f.fight_id);") +
                      Scalar(connection, "SELECT count(*) - count(DISTINCT fight_id) FROM fight_keys;");
            matchesToday = Scalar(connection, $"SELECT count(*) FROM matches WHERE rules_version = {ArenaRules.Current.Version};");
            matchesSix = Scalar(connection, $"SELECT count(*) FROM matches WHERE rules_version = {ArenaRules.SixHeroes.Version};");
            oldFight = Rows(connection, $"SELECT fight_id FROM matches WHERE rules_version = {ArenaRules.Current.Version} LIMIT 1;").FirstOrDefault()?[0] ?? "";
            sixFight = Rows(connection, $"SELECT fight_id FROM matches WHERE rules_version = {ArenaRules.SixHeroes.Version} LIMIT 1;").FirstOrDefault()?[0] ?? "";
            string week = Leagues.WeekKey(Leagues.WeekStart(Start));
            weekClosed = Scalar(connection, $"SELECT count(*) FROM weeks_closed WHERE week = '{week}';") == 1;
            members = Scalar(connection, $"SELECT count(*) FROM league_members WHERE week = '{week}';");
            var today = new HashSet<string>(Rows(connection, $"SELECT fight_id FROM matches WHERE rules_version = {ArenaRules.Current.Version};").Select(r => r[0]), StringComparer.Ordinal);
            madeBefore = players.Sum(p => p.AnsweredAfter.Count(today.Contains));
        }
        var answers = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Player p in players)
        {
            string id = p.Store.PlayerId;
            foreach (KeyValuePair<string, string> a in p.Answers)
                answers[id + ":" + a.Key] = a.Value;
        }
        int missing = answers.Count(a => !a.Value.StartsWith("refused:", StringComparison.Ordinal) &&
                                         (!stored.TryGetValue(a.Key, out string? fight) || fight != a.Value));
        int unanswered = stored.Count(s => !answers.TryGetValue(s.Key, out string? got) || got != s.Value);
        int stillPending = players.Count(p => p.Client.HasPendingFight);
        string Replay(string fight)
        {
            if (fight.Length == 0)
                return "none";
            var output = new StringWriter();
            int code = Admin.Run(new[] { "replay", fight }, output, database);
            return code == 0 && output.ToString().Contains(": same", StringComparison.Ordinal) ? "same" : "DIFFERENT";
        }
        return new Report(options.Hard, options.Players, options.FightsEach, Interlocked.Read(ref answered), answeredBeforeStop, inFlightAtStop, stopMs, downMs,
            walFolded, Interlocked.Read(ref updateRefusals), Interlocked.Read(ref offlineResends), Interlocked.Read(ref serverErrors),
            stored.Count, missing, doubled, unanswered, stillPending, matchesToday, matchesSix, Replay(oldFight), Replay(sixFight), weekClosed,
            claims, members, watch.Elapsed.TotalSeconds, madeBefore);
    }

    public static string Markdown(Report r)
    {
        var md = new StringBuilder();
        md.AppendLine("| Measure | Value |").AppendLine("|---|---|");
        void Row(string name, object value) => md.AppendLine(string.Create(CultureInfo.InvariantCulture, $"| {name} | {value} |"));
        Row("Stop", r.Hard
            ? "hard: StopAsync with its wait cancelled, connections cut in this process - not a process kill (that is StoreTests.AKilledProcessLeavesNoHalfWrittenFight)"
            : "graceful");
        Row("Players, fights each", $"{r.Players}, {r.FightsEach}");
        Row("Fights answered (of all)", $"{r.Answered} of {(long)r.Players * r.FightsEach}");
        Row("Answered before the stop", r.AnsweredBeforeStop);
        Row("Calls in flight when the stop began", r.InFlightAtStop);
        Row("Graceful stop, ms", r.StopMs.ToString("0", CultureInfo.InvariantCulture));
        Row("Down (stop begun to back up), ms", r.DownMs.ToString("0", CultureInfo.InvariantCulture));
        Row("WAL folded at the stop", r.WalFolded ? "yes" : r.Hard ? "no (a hard stop need not; the next start reads it)" : "NO");
        Row("Fights refused update_required (then the app updated)", r.UpdateRefusals);
        Row("Fights left without an answer, then resent with their key", r.OfflineResends);
        Row("Of them, fights made before the update and answered after it (by their key, under the new table)", r.MadeBeforeAnsweredAfter);
        Row("Server errors (5xx other than busy)", r.ServerErrors);
        Row("Fights stored", r.StoredFights);
        Row("Under today's table / the six heroes'", $"{r.MatchesToday} / {r.MatchesSix}");
        Row("admin replay, one of each", $"{r.ReplayToday} / {r.ReplaySix}");
        Row("**Missing** (answered, not stored)", r.Missing);
        Row("**Doubled** (one key, two fights, or a fight with no key)", r.Doubled);
        Row("**Unanswered** (stored, never given to its player)", r.Unanswered);
        Row("Still pending at the end", r.StillPending);
        Row("The season's last week closed once", r.WeekClosed ? "yes" : "NO");
        Row("Its league members / claims the players see (the week's and the season's)", $"{r.LeagueMembers} / {r.SeasonClaims}");
        Row("Wall time, s", r.Seconds.ToString("0.0", CultureInfo.InvariantCulture));
        Row("**Result**", r.Clean ? "clean" : "NOT CLEAN");
        return md.ToString();
    }

    private static WebApplication Host(string database, SimulatedClock clock, string rules, string url) =>
        ServerApp.Build(Array.Empty<string>(), builder =>
        {
            builder.Environment.EnvironmentName = "Production";
            builder.WebHost.UseUrls(url);
            builder.Services.AddSingleton<TimeProvider>(clock);
            builder.Configuration["Server:Database"] = database;
            builder.Configuration["Server:Rules"] = rules;
            builder.Configuration["Server:RetentionJob"] = "false";
            builder.Configuration["Server:LeagueCloser"] = "false";
            ServerSettings.LiftCallerLimits(builder.Configuration);
        });

    private static BuildData Build(ArenaRules rules, int i) => RankedBuilds.Data(ArenaRivals.Ranked(77, i, rules));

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

    private static List<string[]> Rows(SqliteConnection connection, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        using SqliteDataReader reader = command.ExecuteReader();
        var rows = new List<string[]>();
        while (reader.Read())
            rows.Add(Enumerable.Range(0, reader.FieldCount).Select(c => Convert.ToString(reader.GetValue(c), CultureInfo.InvariantCulture) ?? "").ToArray());
        return rows;
    }

    private static int Scalar(SqliteConnection connection, string sql)
    {
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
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

    // The phone's store, keeping the last fight key it was given.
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
