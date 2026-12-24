using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// LIST-6 task 85: the server against a small model of itself. Thirty players, each with one or two phones, make random
// calls over real HTTP: accounts, sessions (signing in, out and out everywhere), a new secret, a new name, the account's view,
// the save backup (uploads from either phone, retries, conflicts, downloads by revision, the history) and deletion; now and
// then the clock moves on (tokens expire, days turn) or the host restarts on the same database. A phone may lose an answer:
// it never learns what the server did, as on a dropped connection, and goes on from what it knew. The model predicts each
// answer before it comes (its status and what it holds); the first answer that differs is the finding, with its seed and
// step, and the same seed plays the same calls again.
//
//   MODEL_SEED (1), MODEL_STEPS (1,000,000), MODEL_OUT (default: the test folder's "model") for the long run.
public sealed class ModelCheckTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private sealed class Phone
    {
        public string? Token;
        public long KnownRevision;
        public (long Base, byte[] Data)? LastUpload;
        public string? PendingSecret;
    }

    private sealed class Player
    {
        public string Id = "";
        public string Secret = "";
        public string Name = "";
        public bool Deleted;
        public readonly Phone[] Phones = { new(), new() };
        // The model of the server's state: its sessions (token -> expiry, revoked), its saves (newest five), the day's uploads.
        public readonly Dictionary<string, (DateTimeOffset Expires, bool Revoked)> Sessions = new();
        public readonly List<(long Revision, string Sha, byte[] Data)> Saves = new();
        public readonly Dictionary<string, int> UploadsOn = new();
    }

    private sealed class World : IAsyncDisposable
    {
        public readonly FakeClock Clock = new(new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero));
        public readonly TempDatabase Database = new();
        public WebApplication? App;
        public HttpClient? Client;

        public async Task Start()
        {
            var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int metrics = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            App = ServerApp.Build(Array.Empty<string>(), b =>
            {
                b.Configuration["Server:MetricsPort"] = metrics.ToString(CultureInfo.InvariantCulture);
                b.Environment.EnvironmentName = "Production";
                b.Configuration["Server:Database"] = Database.Path;
                b.Configuration["Server:StorePatienceMs"] = "300";
                b.Configuration["Server:RetentionJob"] = "false";
                ServerSettings.LiftCallerLimits(b.Configuration);
                // The day's uploads as a phone meets them (the lift above raises them for every other test).
                b.Configuration["Server:Limits:UploadsPerDay"] = Quota.ToString(CultureInfo.InvariantCulture);
                b.WebHost.UseUrls("http://127.0.0.1:0");
                b.Services.AddSingleton<TimeProvider>(Clock);
            });
            await App.StartAsync();
            Client = new HttpClient { BaseAddress = new Uri(App.Urls.First(u => !u.EndsWith(":" + metrics, StringComparison.Ordinal))) };
        }

        public async Task Stop()
        {
            Client?.Dispose();
            if (App is not null)
            {
                await App.StopAsync();
                await App.DisposeAsync();
            }
            App = null;
        }

        public async ValueTask DisposeAsync()
        {
            await Stop();
            Database.Dispose();
        }
    }

    public sealed class Outcome
    {
        public int Steps;
        public string? Difference;
        public readonly Dictionary<string, int> Calls = new();
    }

    private static string Day(DateTimeOffset t) => t.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Sha(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    // A "busy" answer (503: the write lock was not had within Server:StorePatienceMs, 300 ms here) did nothing, as its
    // message says; the phone tries again, as the client does. Counted, since on a loaded machine a disk's stall can cause it.
    public static int BusyRetries;

    // The day's upload quota in this host (Server:Limits:UploadsPerDay; 20 in production). A UTC day here is about 190 steps, a
    // player's one or two uploads: at 20 the 429 and the day's reset never came (task 98's review); at 3 they come often.
    private const int Quota = 3;

    private static async Task<(HttpStatusCode Status, string Body)> Call(World w, HttpMethod method, string path, string? token, object? body)
    {
        for (int attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(method, path);
            if (token is not null)
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body is not null)
                request.Content = new StringContent(JsonSerializer.Serialize(body, body.GetType(), Json), Encoding.UTF8, "application/json");
            using HttpResponseMessage reply = await w.Client!.SendAsync(request);
            string text = await reply.Content.ReadAsStringAsync();
            if (reply.StatusCode == HttpStatusCode.ServiceUnavailable && text.Contains("\"busy\"", StringComparison.Ordinal) && attempt < 10)
            {
                Interlocked.Increment(ref BusyRetries);
                await Task.Delay(50);
                continue;
            }
            return (reply.StatusCode, text);
        }
    }

    private static T Read<T>(string body) => JsonSerializer.Deserialize<T>(body, Json)!;

    private static bool Valid(Player p, string? token, DateTimeOffset now) =>
        token is not null && !p.Deleted && p.Sessions.TryGetValue(token, out var s) && !s.Revoked && s.Expires > now;

    public static async Task<Outcome> Run(int seed, int steps, Action<string>? log = null)
    {
        var dice = new Random(seed);
        var outcome = new Outcome();
        var players = new List<Player>();
        await using var w = new World();
        await w.Start();
        string? Fail(int step, string what, string detail) => outcome.Difference = $"seed {seed} step {step}: {what}: {detail}";

        for (int step = 1; step <= steps && outcome.Difference is null; step++)
        {
            outcome.Steps = step;
            DateTimeOffset now = w.Clock.GetUtcNow();
            int roll = dice.Next(1000);
            int live = players.Count(x => !x.Deleted);
            // Thirty living players: a deleted one is replaced, and a deleted account is still called now and then.
            if (live < 30 && (live == 0 || roll < 30))
            {
                Count(outcome, "create");
                var (status, body) = await Call(w, HttpMethod.Post, "/v1/accounts", null, new CreateAccountRequest { appVersion = "0.9.1" });
                if (status != HttpStatusCode.Created)
                    return Done(Fail(step, "create", $"{status} {body}"));
                var made = Read<CreateAccountReply>(body);
                players.Add(new Player { Id = made.playerId, Secret = made.secret, Name = made.displayName });
                continue;
            }
            if (roll < 34)
            {
                Count(outcome, "clock");
                w.Clock.Advance(TimeSpan.FromMinutes(dice.Next(1, 8 * 60)));
                continue;
            }
            if (roll < 36)
            {
                Count(outcome, "restart");
                await w.Stop();
                await w.Start();
                continue;
            }
            List<Player> living = players.Where(x => !x.Deleted).ToList();
            Player p = living.Count > 0 && dice.Next(20) != 0 ? living[dice.Next(living.Count)] : players[dice.Next(players.Count)];
            Phone phone = p.Phones[dice.Next(2)];
            bool lost = dice.Next(20) == 0;
            int kind = dice.Next(100);
            bool valid = Valid(p, phone.Token, now);
            string label;
            if (phone.Token is null || kind < 8)
            {
                label = "sign in";
                string secret = phone.PendingSecret ?? p.Secret;
                if (phone.PendingSecret is not null && dice.Next(2) == 0)
                    secret = p.Secret;
                if (dice.Next(25) == 0)
                    secret = new string('0', 64);
                var (status, body) = await Call(w, HttpMethod.Post, "/v1/sessions", null, new SessionRequest { playerId = p.Id, secret = secret });
                bool should = !p.Deleted && secret == p.Secret;
                if ((status == HttpStatusCode.OK) != should || (!should && status != HttpStatusCode.Unauthorized))
                    return Done(Fail(step, label, $"expected {(should ? 200 : 401)}, got {(int)status} {body}"));
                if (should)
                {
                    var session = Read<SessionReply>(body);
                    p.Sessions[session.token] = (now + TimeSpan.FromHours(24), false);
                    if (!lost)
                    {
                        phone.Token = session.token;
                        phone.PendingSecret = null;
                    }
                }
            }
            else if (kind < 20)
            {
                label = "account";
                var (status, body) = await Call(w, HttpMethod.Get, "/v1/account", phone.Token, null);
                if (!Check(valid, status, body, out string? why))
                    return Done(Fail(step, label, why!));
                if (valid)
                {
                    var view = Read<AccountReply>(body);
                    if (view.playerId != p.Id || view.displayName != p.Name)
                        return Done(Fail(step, label, $"expected {p.Id} '{p.Name}', got {view.playerId} '{view.displayName}'"));
                }
            }
            else if (kind < 25)
            {
                label = "name";
                var (status, body) = await Call(w, HttpMethod.Post, "/v1/account/name", phone.Token, null);
                if (!Check(valid, status, body, out string? why))
                    return Done(Fail(step, label, why!));
                if (valid)
                    p.Name = Read<AccountReply>(body).displayName;
            }
            else if (kind < 30)
            {
                label = "sign out";
                var (status, body) = await Call(w, HttpMethod.Delete, "/v1/sessions", phone.Token, null);
                if (!Check(valid, status, body, out string? why, HttpStatusCode.NoContent))
                    return Done(Fail(step, label, why!));
                if (valid)
                    p.Sessions[phone.Token!] = (p.Sessions[phone.Token!].Expires, true);
                if (!lost)
                    phone.Token = null;
            }
            else if (kind < 32)
            {
                label = "sign out everywhere";
                var (status, body) = await Call(w, HttpMethod.Delete, "/v1/sessions/all", phone.Token, null);
                if (!Check(valid, status, body, out string? why, HttpStatusCode.NoContent))
                    return Done(Fail(step, label, why!));
                if (valid)
                    foreach (string t in p.Sessions.Keys.ToList())
                        p.Sessions[t] = (p.Sessions[t].Expires, true);
            }
            else if (kind < 35)
            {
                label = "new secret";
                // A retry after a lost answer sends the same new secret again.
                string fresh = phone.PendingSecret ?? Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
                string old = p.Secret;
                var (status, body) = await Call(w, HttpMethod.Post, "/v1/account/secret", phone.Token,
                    new RenewSecretRequest { secret = old, newSecret = fresh });
                // Renewed when signed in with the right secret; a new secret the server already holds is a 204 that changes nothing.
                if (!Check(valid, status, body, out string? why, HttpStatusCode.NoContent))
                    return Done(Fail(step, label, why!));
                if (valid && fresh != p.Secret)
                {
                    p.Secret = fresh;
                    foreach (string t in p.Sessions.Keys.ToList())
                        p.Sessions[t] = (p.Sessions[t].Expires, true);
                }
                phone.PendingSecret = lost ? fresh : null;
                if (!lost)
                    phone.Token = null;
            }
            else if (kind < 65)
            {
                label = "upload";
                bool retry = phone.LastUpload is not null && dice.Next(4) == 0;
                (long baseRevision, byte[] data) = retry
                    ? phone.LastUpload!.Value
                    : (phone.KnownRevision, RandomNumberGenerator.GetBytes(dice.Next(1, 200)));
                phone.LastUpload = (baseRevision, data);
                var (status, body) = await Call(w, HttpMethod.Put, "/v1/save", phone.Token,
                    new SaveUploadRequest { baseRevision = baseRevision, data = Convert.ToBase64String(data) });
                if (!valid)
                {
                    if (status != HttpStatusCode.Unauthorized)
                        return Done(Fail(step, label, $"expected 401, got {(int)status} {body}"));
                    continue;
                }
                string sha = Sha(data);
                var newest = p.Saves.Count > 0 ? p.Saves[^1] : default;
                long current = p.Saves.Count > 0 ? newest.Revision : 0;
                string day = Day(now);
                HttpStatusCode expected;
                long expectedRevision;
                if (baseRevision == current)
                {
                    if (p.UploadsOn.GetValueOrDefault(day) >= Quota)
                    {
                        expected = HttpStatusCode.TooManyRequests;
                        Count(outcome, "upload refused by the day's quota (429)");
                        expectedRevision = current;
                    }
                    else
                    {
                        expected = HttpStatusCode.OK;
                        expectedRevision = current + 1;
                        p.UploadsOn[day] = p.UploadsOn.GetValueOrDefault(day) + 1;
                        p.Saves.Add((expectedRevision, sha, data));
                        if (p.Saves.Count > 5)
                            p.Saves.RemoveAt(0);
                    }
                }
                else if (p.Saves.Count > 0 && baseRevision == current - 1 && newest.Sha == sha)
                {
                    expected = HttpStatusCode.OK;
                    expectedRevision = current;
                }
                else
                {
                    expected = HttpStatusCode.Conflict;
                    expectedRevision = current;
                }
                if (status != expected)
                    return Done(Fail(step, label, $"base {baseRevision} against {current}: expected {(int)expected}, got {(int)status} {body}"));
                if (status == HttpStatusCode.OK)
                {
                    SaveHeader header = Read<SaveUploadReply>(body).header;
                    if (header.revision != expectedRevision || header.sha256 != p.Saves[^1].Sha || header.size != p.Saves[^1].Data.Length)
                        return Done(Fail(step, label, $"expected revision {expectedRevision}, got {header.revision} {header.sha256}"));
                    if (!lost)
                        phone.KnownRevision = header.revision;
                }
                else if (status == HttpStatusCode.Conflict)
                {
                    SaveHeader server = Read<SaveConflictReply>(body).server;
                    if (server.revision != current)
                        return Done(Fail(step, label, $"the conflict names revision {server.revision}, the newest is {current}"));
                    // The player chose the server's copy: the phone takes its revision.
                    if (!lost && dice.Next(2) == 0)
                        phone.KnownRevision = server.revision;
                }
            }
            else if (kind < 80)
            {
                label = "download";
                bool byRevision = p.Saves.Count > 0 && dice.Next(2) == 0;
                long asked = byRevision ? p.Saves[^1].Revision - dice.Next(7) : -1;
                var (status, body) = await Call(w, HttpMethod.Get, byRevision ? $"/v1/save/{asked}" : "/v1/save", phone.Token, null);
                if (!valid)
                {
                    if (status != HttpStatusCode.Unauthorized)
                        return Done(Fail(step, label, $"expected 401, got {(int)status} {body}"));
                    continue;
                }
                var want = byRevision ? p.Saves.FirstOrDefault(s => s.Revision == asked) : p.Saves.Count > 0 ? p.Saves[^1] : default;
                if (want.Data is null)
                {
                    if (status != HttpStatusCode.NotFound)
                        return Done(Fail(step, label, $"revision {asked}: expected 404, got {(int)status} {body}"));
                    continue;
                }
                if (status != HttpStatusCode.OK)
                    return Done(Fail(step, label, $"revision {want.Revision}: expected 200, got {(int)status} {body}"));
                var got = Read<SaveDownloadReply>(body);
                if (got.header.revision != want.Revision || got.data != Convert.ToBase64String(want.Data))
                    return Done(Fail(step, label, $"expected revision {want.Revision}, got {got.header.revision}"));
                if (!lost && !byRevision)
                    phone.KnownRevision = got.header.revision;
            }
            else if (kind < 88)
            {
                label = "history";
                var (status, body) = await Call(w, HttpMethod.Get, "/v1/save/history", phone.Token, null);
                if (!Check(valid, status, body, out string? why))
                    return Done(Fail(step, label, why!));
                if (valid)
                {
                    long[] got = Read<SaveHistoryReply>(body).revisions.Select(h => h.revision).ToArray();
                    long[] want = p.Saves.Select(s => s.Revision).Reverse().ToArray();
                    if (!got.SequenceEqual(want))
                        return Done(Fail(step, label, $"expected [{string.Join(",", want)}], got [{string.Join(",", got)}]"));
                }
            }
            else if (kind < 89)
            {
                label = "delete";
                bool right = dice.Next(4) != 0;
                var (status, body) = await Call(w, HttpMethod.Delete, "/v1/account", phone.Token,
                    new DeleteAccountRequest { secret = right ? p.Secret : new string('1', 64) });
                bool should = valid && right;
                if (should ? status != HttpStatusCode.NoContent : status != HttpStatusCode.Unauthorized)
                    return Done(Fail(step, label, $"expected {(should ? 204 : 401)}, got {(int)status} {body}"));
                if (should)
                {
                    p.Deleted = true;
                    Count(outcome, "deleted (204)");
                    p.Saves.Clear();
                }
            }
            else
            {
                // The second phone signs in to the same account, as a player with two devices does.
                label = "second phone";
                Phone other = p.Phones[phone == p.Phones[0] ? 1 : 0];
                if (other.Token is null && !p.Deleted)
                {
                    var (status, body) = await Call(w, HttpMethod.Post, "/v1/sessions", null, new SessionRequest { playerId = p.Id, secret = p.Secret });
                    if (status != HttpStatusCode.OK)
                        return Done(Fail(step, label, $"expected 200, got {(int)status} {body}"));
                    var session = Read<SessionReply>(body);
                    p.Sessions[session.token] = (now + TimeSpan.FromHours(24), false);
                    other.Token = session.token;
                }
            }
            Count(outcome, label);
            if (step % 50000 == 0)
                log?.Invoke($"step {step}: {players.Count} players, " + string.Join(", ", outcome.Calls.OrderBy(c => c.Key).Select(c => $"{c.Key} {c.Value}")));
        }
        return outcome;

        Outcome Done(string? _) => outcome;
    }

    private static void Count(Outcome o, string label) => o.Calls[label] = o.Calls.GetValueOrDefault(label) + 1;

    private static bool Check(bool valid, HttpStatusCode status, string body, out string? why, HttpStatusCode success = HttpStatusCode.OK)
    {
        HttpStatusCode expected = valid ? success : HttpStatusCode.Unauthorized;
        why = status == expected ? null : $"expected {(int)expected}, got {(int)status} {body}";
        return why is null;
    }

    // A short run on three seeds, part of every test run.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public async Task TheServerAndItsModelAgree(int seed)
    {
        Outcome o = await Run(seed, 1500);
        Assert.That(o.Difference, Is.Null, string.Join(", ", o.Calls.Select(c => $"{c.Key} {c.Value}")));
        Assert.That(o.Steps, Is.EqualTo(1500));
    }

    // The long run, by name: MODEL_SEED, MODEL_STEPS, MODEL_OUT.
    [Test, Explicit("LIST-6 task 85: a million steps; run it by name.")]
    public async Task AMillionSteps()
    {
        int seed = int.TryParse(Environment.GetEnvironmentVariable("MODEL_SEED"), out int s) ? s : 1;
        int steps = int.TryParse(Environment.GetEnvironmentVariable("MODEL_STEPS"), out int n) ? n : 1_000_000;
        string folder = Environment.GetEnvironmentVariable("MODEL_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "model");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, $"model-{seed}.txt");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Outcome o = await Run(seed, steps, line => File.AppendAllText(file, $"{watch.Elapsed.TotalMinutes:0.0} min {line}\n"));
        File.AppendAllText(file, $"{watch.Elapsed.TotalMinutes:0.0} min done: {o.Steps} steps, busy answers retried {BusyRetries}, difference: {o.Difference ?? "none"}\n" +
                                 string.Join(", ", o.Calls.OrderBy(c => c.Key).Select(c => $"{c.Key} {c.Value}")) + "\n");
        Assert.That(o.Difference, Is.Null);
    }
}
