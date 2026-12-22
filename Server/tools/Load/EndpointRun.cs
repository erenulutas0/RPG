using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Cryptforge.Server.Load;

// Each endpoint on its own (but for the few a player calls once in its life or that end the caller's session): how many requests a second it answers with a number of concurrent callers and how long the
// slowest hundredth waits, against the real host over HTTP on a loopback port (docs/73, the night of 2026-12-22). Then the
// three jobs that hold the single write lock longest, and what a stuck writer does to everyone else. LoadRun is the other
// view: whole players, whole days.
public static class EndpointRun
{
    public sealed record Options(int Players, int Workers, double Seconds, string Folder);

    public sealed record Row(string Endpoint, long Requests, long Failed, double PerSecond, double P50Ms, double P99Ms, double MaxMs);

    // CloseWeekMs: closing a week in which every player played. DeleteMs: deleting one player among all their offers.
    // ForgetDaysMs: retention's past days. StuckHealthMs: the slowest /healthz while `Workers` x 8 writers wait on a held lock.
    public sealed record Report(IReadOnlyList<Row> Rows, double CloseWeekMs, double DeleteMs, double ForgetDaysMs, double StuckHealthMs);

    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private sealed class Player
    {
        public string Id = "", Secret = "", Token = "", FightId = "";
        public long Revision;
    }

    public static async Task<Report> Run(Options options, TextWriter progress)
    {
        Directory.CreateDirectory(options.Folder);
        string database = Path.Combine(options.Folder, "endpoints.db");
        foreach (string f in new[] { database, database + "-wal", database + "-shm" })
            File.Delete(f);
        var clock = new LoadRun.SimulatedClock(new DateTimeOffset(2026, 12, 14, 6, 0, 0, TimeSpan.Zero));
        WebApplication app = ServerApp.Build(Array.Empty<string>(), builder =>
        {
            builder.Environment.EnvironmentName = "Production";
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Services.AddSingleton<TimeProvider>(clock);
            builder.Configuration["Server:Database"] = database;
            builder.Configuration["Server:RetentionJob"] = "false";
            builder.Configuration["Server:LeagueCloser"] = "false";
            ServerSettings.LiftCallerLimits(builder.Configuration);
        });
        await app.StartAsync();
        try
        {
            using var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = options.Workers * 10 })
            {
                BaseAddress = new Uri(app.Urls.First()), Timeout = TimeSpan.FromSeconds(60),
            };
            IStore store = app.Services.GetRequiredService<IStore>();
            var players = new Player[options.Players];

            async Task<(int status, string body)> Send(HttpMethod method, string path, string? token = null, object? body = null, string? key = null)
            {
                using var request = new HttpRequestMessage(method, path);
                if (token is not null)
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                if (key is not null)
                    request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
                if (body is not null)
                    request.Content = new StringContent(JsonSerializer.Serialize(body, body.GetType(), Json), Encoding.UTF8, "application/json");
                using HttpResponseMessage response = await http.SendAsync(request);
                return ((int)response.StatusCode, await response.Content.ReadAsStringAsync());
            }

            T Read<T>((int status, string body) answer) => answer.status < 300
                ? JsonSerializer.Deserialize<T>(answer.body, Json)!
                : throw new InvalidOperationException(answer.status + " " + answer.body);

            var rows = new List<Row>();
            // `call` gets a number that no other call of the measure has; at most `count` calls, at most the options' seconds.
            async Task Measure(string name, Func<int, Task<bool>> call, int count = int.MaxValue)
            {
                var times = new ConcurrentBag<double>();
                long failed = 0;
                int next = -1;
                var watch = Stopwatch.StartNew();
                await Task.WhenAll(Enumerable.Range(0, options.Workers).Select(async _ =>
                {
                    int i;
                    while (watch.Elapsed.TotalSeconds < options.Seconds && (i = Interlocked.Increment(ref next)) < count)
                    {
                        long started = Stopwatch.GetTimestamp();
                        bool ok = await call(i);
                        times.Add(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                        if (!ok)
                            Interlocked.Increment(ref failed);
                    }
                }));
                double seconds = watch.Elapsed.TotalSeconds;
                double[] sorted = times.Order().ToArray();
                double P(double q) => sorted[Math.Min(sorted.Length - 1, (int)(q * sorted.Length))];
                rows.Add(new Row(name, sorted.Length, failed, sorted.Length / seconds, P(0.5), P(0.99), sorted[^1]));
                progress.WriteLine($"{name}: {sorted.Length / seconds:0} a second, {failed} failed");
            }

            Player At(int i) => players[i % players.Length];
            Func<int, Task<bool>> Get(string path) => async i => (await Send(HttpMethod.Get, path, At(i).Token)).status == 200;

            await Measure("GET /healthz", async _ => (await Send(HttpMethod.Get, "/healthz")).status == 200);
            await Measure("GET /readyz", async _ => (await Send(HttpMethod.Get, "/readyz")).status == 200);
            await Measure("POST /v1/handshake", async _ => (await Send(HttpMethod.Post, "/v1/handshake", body: new HandshakeRequest
            {
                appVersion = "1.0", wireVersion = WireVersion.Current,
                rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
            })).status == 200);
            // The players: made whole, not for a time.
            var setUp = Stopwatch.StartNew();
            int made = -1;
            await Task.WhenAll(Enumerable.Range(0, options.Workers).Select(async _ =>
            {
                int i;
                while ((i = Interlocked.Increment(ref made)) < players.Length)
                {
                    var account = Read<CreateAccountReply>(await Send(HttpMethod.Post, "/v1/accounts"));
                    var session = Read<SessionReply>(await Send(HttpMethod.Post, "/v1/sessions", body: new SessionRequest { playerId = account.playerId, secret = account.secret }));
                    players[i] = new Player { Id = account.playerId, Secret = account.secret, Token = session.token };
                    await Send(HttpMethod.Put, "/v1/arena/defence", session.token, new DefenceRequest { build = LoadRun.Build(i) });
                }
            }));
            progress.WriteLine($"{players.Length} players with defences in {setUp.Elapsed.TotalSeconds:0.0} s");

            await Measure("POST /v1/sessions", async i => (await Send(HttpMethod.Post, "/v1/sessions",
                body: new SessionRequest { playerId = At(i).Id, secret = At(i).Secret })).status == 200);
            await Measure("GET /v1/account", Get("/v1/account"));
            await Measure("POST /v1/account/name", async i => (await Send(HttpMethod.Post, "/v1/account/name", At(i).Token)).status == 200);
            await Measure("PUT /v1/arena/defence", async i => (await Send(HttpMethod.Put, "/v1/arena/defence", At(i).Token,
                new DefenceRequest { build = LoadRun.Build(i) })).status == 200);
            await Measure("GET /v1/arena/tickets", Get("/v1/arena/tickets"));
            string save = Convert.ToBase64String(new byte[16 * 1024].Select((_, n) => (byte)(n * 31 >> 3)).ToArray());
            // One upload a player at a time, so none conflicts: a player's next one comes a whole round later.
            await Measure("PUT /v1/save (16 KB)", async i =>
            {
                Player p = At(i);
                (int status, string body) answer = await Send(HttpMethod.Put, "/v1/save", p.Token, new SaveUploadRequest { baseRevision = p.Revision, data = save });
                if (answer.status != 200)
                    return false;
                p.Revision = Read<SaveUploadReply>(answer).header.revision;
                return true;
            });
            foreach (Player p in players)
            {
                if (p.Revision == 0)
                    p.Revision = Read<SaveUploadReply>(await Send(HttpMethod.Put, "/v1/save", p.Token, new SaveUploadRequest { data = save })).header.revision;
            }
            await Measure("GET /v1/save (16 KB)", Get("/v1/save"));
            await Measure("GET /v1/save/history", Get("/v1/save/history"));
            await Measure("GET /v1/arena/opponents (new)", Get("/v1/arena/opponents"), players.Length);
            foreach (Player p in players)
                await Send(HttpMethod.Get, "/v1/arena/opponents", p.Token);
            await Measure("GET /v1/arena/opponents", Get("/v1/arena/opponents"));
            async Task<bool> Fight(int i)
            {
                Player p = At(i);
                var offer = Read<OpponentsReply>(await Send(HttpMethod.Get, "/v1/arena/opponents", p.Token));
                (int status, string body) answer = await Send(HttpMethod.Post, "/v1/arena/fights", p.Token, new FightRequest
                {
                    offerId = offer.offerId, opponentId = offer.opponents[0].opponentId, build = LoadRun.Build(i),
                    rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
                }, "k" + i.ToString(CultureInfo.InvariantCulture));
                if (answer.status != 200)
                    return false;
                p.FightId = Read<FightReply>(answer).fightId;
                return true;
            }
            // Each call is an offer and a fight, as a phone does; every player's first ticket is spent whole, so each has a
            // fight to read below.
            await Measure("offer + POST /v1/arena/fights", Fight, players.Length * Tickets.PerDay);
            foreach ((Player p, int i) in players.Select((p, i) => (p, i)))
            {
                if (p.FightId.Length == 0)
                    await Fight(i + players.Length * Tickets.PerDay);
            }
            await Measure("GET /v1/arena/fights/{id}", async i => (await Send(HttpMethod.Get, "/v1/arena/fights/" + At(i).FightId, At(i).Token)).status == 200);
            await Measure("GET /v1/arena/fights", Get("/v1/arena/fights"));
            await Measure("GET /v1/arena/league", Get("/v1/arena/league"));
            await Measure("GET /v1/arena/claims", Get("/v1/arena/claims"));
            await Measure("GET /v1/account/export", Get("/v1/account/export"));
            await Measure("POST /v1/arena/opponents/refresh", async i => (await Send(HttpMethod.Post, "/v1/arena/opponents/refresh", At(i).Token)).status == 200);

            await Measure("GET /v1/arena/defence", Get("/v1/arena/defence"));
            var extra = new ConcurrentQueue<CreateAccountReply>();
            await Measure("POST /v1/accounts", async _ =>
            {
                (int status, string body) answer = await Send(HttpMethod.Post, "/v1/accounts");
                if (answer.status == 201)
                    extra.Enqueue(Read<CreateAccountReply>(answer));
                return answer.status == 201;
            });
            var leaving = new List<(string token, string secret)>();
            foreach (CreateAccountReply account in extra.Take(players.Length))
                leaving.Add((Read<SessionReply>(await Send(HttpMethod.Post, "/v1/sessions", body: new SessionRequest { playerId = account.playerId, secret = account.secret })).token,
                    account.secret));
            await Measure("DELETE /v1/account", async i => (await Send(HttpMethod.Delete, "/v1/account", leaving[i].token,
                new DeleteAccountRequest { secret = leaving[i].secret })).status == 204, leaving.Count);

            // A writer stuck on the database (an admin command, a long checkpoint): waiting writers, and who else waits.
            double stuck = 0;
            using (var holder = new SqliteConnection($"Data Source={database};Pooling=False"))
            {
                holder.Open();
                using SqliteCommand hold = holder.CreateCommand();
                hold.CommandText = "BEGIN IMMEDIATE;";
                hold.ExecuteNonQuery();
                Task[] writers = Enumerable.Range(0, options.Workers * 8).Select(i => (Task)Send(HttpMethod.Post, "/v1/account/name", At(i).Token)).ToArray();
                var held = Stopwatch.StartNew();
                while (held.Elapsed.TotalSeconds < Math.Min(5, options.Seconds * 2))
                {
                    long started = Stopwatch.GetTimestamp();
                    await Send(HttpMethod.Get, "/healthz");
                    stuck = Math.Max(stuck, Stopwatch.GetElapsedTime(started).TotalMilliseconds);
                    await Task.Delay(20);
                }
                hold.CommandText = "ROLLBACK;";
                hold.ExecuteNonQuery();
                await Task.WhenAll(writers);
            }
            progress.WriteLine($"a stuck writer: the slowest /healthz {stuck:0} ms");

            // The long holds of the write lock.
            double Timed(Action work)
            {
                long started = Stopwatch.GetTimestamp();
                work();
                return Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            }
            double delete = Enumerable.Range(0, Math.Min(20, players.Length / 2)).Select(i => Timed(() => store.Write(s => s.DeletePlayer(players[i].Id)))).Average();
            clock.Advance(TimeSpan.FromDays(7));
            double close = Timed(() => app.Services.GetRequiredService<LeagueService>().CloseDue());
            double forget = Timed(() => store.Write(s => s.DeletePastDays(Tickets.Day(clock.GetUtcNow()))));
            return new Report(rows, close, delete, forget, stuck);
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
            SqliteConnection.ClearAllPools();
        }
    }

    public static string Markdown(Report report)
    {
        var text = new StringBuilder();
        text.AppendLine("| Endpoint | Requests/s | P50 ms | P99 ms | Max ms | Requests | Failed |");
        text.AppendLine("|---|---|---|---|---|---|---|");
        foreach (Row r in report.Rows)
        {
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| `{r.Endpoint}` | {r.PerSecond:N0} | {r.P50Ms:0.0} | {r.P99Ms:0.0} | {r.MaxMs:0} | {r.Requests:N0} | {r.Failed} |"));
        }
        text.AppendLine();
        text.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"The write lock: closing the week {report.CloseWeekMs:0} ms, deleting a player {report.DeleteMs:0.0} ms, forgetting past days {report.ForgetDaysMs:0} ms. " +
            $"The slowest /healthz beside a stuck writer: {report.StuckHealthMs:0} ms."));
        return text.ToString();
    }
}
