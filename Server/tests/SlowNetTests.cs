using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Cryptforge.Server.Client;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// LIST-6 task 85's neighbour, task 86: a slow net and a slow disk. Between the client (ArenaClient over HttpClientTransport)
// and the real host sits a network that takes half a round trip each way, sends a body at a given bandwidth, and loses a
// share of requests or of answers (a lost answer: the server did the work, the phone never hears it); the store's every write
// is held a while longer, as a slow disk's fsync would. One player then plays a session: a new account, a 200 KB save, a
// defence, opponents, three fights, the tickets and the fights' list. The player's wait for each call is measured with the
// client's own retries and backoff, and the server is read after: one fight a ticket, never two for one request.
public sealed class SlowNetTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private sealed class TextJson : IJson
    {
        public string Write<T>(T value) => JsonSerializer.Serialize(value, Json);
        public T Read<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;
    }

    private sealed class MemoryStore : IClientStore
    {
        public StoredAccount? Account;
        public PendingFight? Pending;
        public StoredAccount LoadAccount() => Account!;
        public void SaveAccount(StoredAccount account) => Account = account;
        public PendingFight LoadPendingFight() => Pending!;
        public void SavePendingFight(PendingFight pending) => Pending = pending;
        public void ClearPendingFight() => Pending = null;
    }

    // The token's time from the host's fake clock; the backoff's waits are real, so the player's wait is what a phone feels.
    private sealed class RealWaits : IClock
    {
        private readonly FakeClock _clock;
        public RealWaits(FakeClock clock) => _clock = clock;
        public DateTimeOffset UtcNow => _clock.GetUtcNow();
        public Task Delay(TimeSpan delay, CancellationToken cancellation) => Task.Delay(delay, cancellation);
    }

    // The network: half the round trip each way, the bodies at the bandwidth, and a share of requests or answers lost. A lost
    // one waits out the HttpClient's own timeout, as a phone does.
    public sealed class Net : DelegatingHandler
    {
        private readonly Random _dice;
        public int RoundTripMs;
        public int BytesPerSecond = 125_000;
        public double LoseRequest;
        public double LoseAnswer;
        public int Sent;
        public int Lost;

        public Net(int seed) : base(new SocketsHttpHandler()) => _dice = new Random(seed);

        private double Roll()
        {
            lock (_dice)
                return _dice.NextDouble();
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref Sent);
            if (StreamBodies && request.Content != null)
            {
                // The body reaches the server as slowly as it leaves the phone: the server's own limits see it.
                byte[] bytes = await request.Content.ReadAsByteArrayAsync(cancellation);
                var slow = new SlowBody(bytes, BytesPerSecond);
                foreach (var h in request.Content.Headers)
                    if (!h.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                        slow.Headers.TryAddWithoutValidation(h.Key, h.Value);
                request.Content = slow;
                await Task.Delay(RoundTripMs / 2, cancellation);
            }
            else
            {
                long up = request.Content != null ? (await request.Content.ReadAsByteArrayAsync(cancellation)).Length : 0;
                await Task.Delay(RoundTripMs / 2 + (int)(1000 * up / BytesPerSecond), cancellation);
            }
            if (Roll() < LoseRequest)
            {
                Interlocked.Increment(ref Lost);
                await Task.Delay(Timeout.Infinite, cancellation);
            }
            HttpResponseMessage response = await base.SendAsync(request, cancellation);
            byte[] body = await response.Content.ReadAsByteArrayAsync(cancellation);
            await Task.Delay(RoundTripMs / 2 + (int)(1000L * body.Length / BytesPerSecond), cancellation);
            if (Roll() < LoseAnswer)
            {
                Interlocked.Increment(ref Lost);
                response.Dispose();
                await Task.Delay(Timeout.Infinite, cancellation);
            }
            var copy = new HttpResponseMessage(response.StatusCode) { Content = new ByteArrayContent(body), RequestMessage = request };
            foreach (var h in response.Headers)
                copy.Headers.TryAddWithoutValidation(h.Key, h.Value);
            foreach (var h in response.Content.Headers)
                copy.Content.Headers.TryAddWithoutValidation(h.Key, h.Value);
            response.Dispose();
            return copy;
        }

        // When set, a request's body is written to the server's socket a kilobyte at a time at the bandwidth, instead of being
        // held and then sent whole (the server then sees only the delay, never a slow body).
        public bool StreamBodies;
    }

    // A body that writes itself a kilobyte at a time, each after the time the bandwidth gives it.
    private sealed class SlowBody : HttpContent
    {
        private readonly byte[] _bytes;
        private readonly int _bytesPerSecond;

        public SlowBody(byte[] bytes, int bytesPerSecond)
        {
            _bytes = bytes;
            _bytesPerSecond = bytesPerSecond;
        }

        protected override Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, System.Net.TransportContext? context, CancellationToken cancellation)
        {
            for (int at = 0; at < _bytes.Length; at += 1024)
            {
                int n = Math.Min(1024, _bytes.Length - at);
                await Task.Delay((int)(1000L * n / _bytesPerSecond), cancellation);
                await stream.WriteAsync(_bytes.AsMemory(at, n), cancellation);
                await stream.FlushAsync(cancellation);
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _bytes.Length;
            return true;
        }
    }

    // Every write held this long inside its transaction, as a slow disk's fsync holds the lock.
    private sealed class SlowStore : IStore
    {
        private readonly IStore _inner;
        private readonly int _ms;
        public SlowStore(IStore inner, int ms)
        {
            _inner = inner;
            _ms = ms;
        }

        public T Read<T>(Func<IStoreSession, T> work) => _inner.Read(work);
        public T Write<T>(Func<IStoreSession, T> work) => _inner.Write(Slowly(work));
        public Task<T> WriteAsync<T>(Func<IStoreSession, T> work, CancellationToken cancellation) => _inner.WriteAsync(Slowly(work), cancellation);

        private Func<IStoreSession, T> Slowly<T>(Func<IStoreSession, T> work) => s =>
        {
            if (_ms > 0)
                Thread.Sleep(_ms);
            return work(s);
        };
    }

    public sealed class Session
    {
        public readonly List<(string Call, double Seconds, string Outcome)> Calls = new();
        public int Sent, Lost, FightsOk, FightsStored, TicketsUsed, Pending;
        public string? Broken;
    }

    // One player's session over the given network and disk; the client's HttpClient gives up on a call after timeoutSeconds.
    public static async Task<Session> Play(int roundTripMs, double loss, int diskMs, int timeoutSeconds = 10, int bytesPerSecond = 125_000, int seed = 1,
        bool streamBodies = false, int serverRequestSeconds = 0)
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:LeagueCloser"] = "false";
            if (serverRequestSeconds > 0)
                b.Configuration["Server:Limits:RequestSeconds"] = serverRequestSeconds.ToString(CultureInfo.InvariantCulture);
            b.Services.AddSingleton<IStore>(services =>
                new SlowStore(SqliteStore.OpenAndMigrate(services.GetRequiredService<IConfiguration>()["Server:Database"]!), diskMs));
        });
        var net = new Net(seed) { RoundTripMs = roundTripMs, BytesPerSecond = bytesPerSecond, LoseRequest = loss / 2, LoseAnswer = loss / 2, StreamBodies = streamBodies };
        using var http = new HttpClient(net) { BaseAddress = host.Client.BaseAddress, Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
        var store = new MemoryStore();
        var client = new ArenaClient(new HttpClientTransport(http), new TextJson(), new RealWaits(host.Clock), store);
        var session = new Session();

        async Task<CallResult<T>> Time<T>(string name, Func<Task<CallResult<T>>> call)
        {
            var watch = Stopwatch.StartNew();
            CallResult<T> result = await call();
            session.Calls.Add((name, watch.Elapsed.TotalSeconds, result.Outcome + (string.IsNullOrEmpty(result.ErrorCode) ? "" : " " + result.ErrorCode)));
            return result;
        }

        if (!(await Time("account", () => client.CreateAccount())).IsOk)
        {
            session.Broken = "no account";
            return Finish();
        }
        await Time("save 200 KB", () => client.UploadSave(0, Enumerable.Range(0, 200 * 1024).Select(i => (byte)(i * 31)).ToArray()));
        await Time("defence", () => client.SetDefence(DefenceTicketTests.Vanguard()));
        CallResult<OpponentsReply> offer = await Time("opponents", () => client.Opponents());
        for (int i = 0; i < 3 && offer.IsOk; i++)
        {
            var request = new FightRequest
            {
                offerId = offer.Value.offerId, opponentId = offer.Value.opponents[i % offer.Value.opponents.Length].opponentId,
                build = DefenceTicketTests.Ilya(), rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
            };
            CallResult<FightReply> fight = await Time("fight", () => client.HasPendingFight ? client.ResumePendingFight() : client.Fight(request));
            if (fight.IsOk)
                session.FightsOk++;
            // A fight never answered is resent with its key until it is (the game's way); twice more here.
            for (int again = 0; again < 2 && client.HasPendingFight; again++)
            {
                CallResult<FightReply> resumed = await Time("fight resent", () => client.ResumePendingFight());
                if (resumed.IsOk)
                    session.FightsOk++;
            }
            offer = await Time("opponents", () => client.Opponents());
        }
        await Time("tickets", () => client.Tickets());
        await Time("fights' list", () => client.FightHistory());
        session.Pending = client.HasPendingFight ? 1 : 0;
        return Finish();

        Session Finish()
        {
            session.Sent = net.Sent;
            session.Lost = net.Lost;
            if (store.Account != null)
            {
                (session.FightsStored, session.TicketsUsed) = host.App.Services.GetRequiredService<IStore>().Read(s =>
                    ((int)s.CountFights(), s.TicketsUsed(store.Account.playerId, Tickets.Day(host.Clock.GetUtcNow()))));
            }
            return session;
        }
    }

    // With the tests: a net of 200 ms that loses one call in five, and a slow disk. Every fight the server stored was paid for
    // by one ticket, none was stored twice, and the client heard of each one it stored (none pending at the end).
    [Test]
    public async Task ALossyNetAndASlowDiskFightEachFightOnce()
    {
        Session s = await Play(200, .2, 100, timeoutSeconds: 3, seed: 3);
        string calls = string.Join("; ", s.Calls.Select(c => $"{c.Call} {c.Seconds:0.0} s {c.Outcome}"));
        Assert.That(s.Broken, Is.Null, calls);
        Assert.That(s.FightsStored, Is.EqualTo(s.TicketsUsed), "one ticket a fight: " + calls);
        Assert.That(s.FightsStored, Is.EqualTo(s.FightsOk + s.Pending), "every stored fight heard of, or still pending: " + calls);
        Assert.That(s.FightsStored, Is.LessThanOrEqualTo(3), "never two for one request: " + calls);
        Assert.That(s.Lost, Is.GreaterThan(0), "the net lost some");
    }

    // A phone on a slow link (64 kbit/s, 8,000 bytes a second): the 200 KB save takes 25 s to send, so a call's time limit
    // decides whether it ever arrives. SLOW_OUT gets the lines.
    [Test, Explicit("LIST-6 task 86: the save on a slow link; run it by name.")]
    public async Task TheSaveOnASlowLink()
    {
        var lines = new StringBuilder();
        foreach ((int timeout, bool stream, int server) in new[] { (10, false, 15), (40, false, 15), (40, true, 15), (60, true, 15), (60, true, 60) })
        {
            Session s = await Play(800, 0, 0, timeoutSeconds: timeout, bytesPerSecond: 8000, seed: 9, streamBodies: stream, serverRequestSeconds: server);
            var save = s.Calls.First(c => c.Call == "save 200 KB");
            lines.Append(CultureInfo.InvariantCulture, $"| 800 ms | 64 kbit/s | {(stream ? "streamed to the server" : "held, then sent whole")} | {timeout} s | {server} s | {save.Outcome} after {save.Seconds:0} s | {s.Sent} calls sent | {s.Calls.Sum(c => c.Seconds):0} s the session |\n");
        }
        string folder = Environment.GetEnvironmentVariable("SLOW_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "slow");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "slow-link.md"), lines.ToString());
        TestContext.Progress.WriteLine(lines.ToString());
    }

    // The table of the README: the player's wait for each kind of call, at four round trips, with and without loss, on a fast
    // and a slow disk. SLOW_OUT (default: the test folder's "slow") gets the table.
    [Test, Explicit("LIST-6 task 86: the slow net's table; run it by name.")]
    public async Task TheSlowNetsTable()
    {
        string folder = Environment.GetEnvironmentVariable("SLOW_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "slow");
        Directory.CreateDirectory(folder);
        var table = new StringBuilder("| Round trip | loss | disk write | account | save 200 KB | fight (mean) | whole session | calls sent / lost | fights stored / tickets / heard | pending |\n|---|---|---|---|---|---|---|---|---|---|\n");
        foreach (int rtt in new[] { 50, 200, 800, 3000 })
        foreach (double loss in new[] { 0d, .1d })
        foreach (int disk in new[] { 0, 200 })
        {
            Session s = await Play(rtt, loss, disk, timeoutSeconds: 10, seed: rtt + disk);
            double Of(string call) => s.Calls.Where(c => c.Call == call).Select(c => c.Seconds).DefaultIfEmpty(double.NaN).Average();
            string fights = s.Calls.Where(c => c.Call.StartsWith("fight", StringComparison.Ordinal) && c.Call != "fights' list")
                .Select(c => c.Seconds).DefaultIfEmpty(double.NaN).Average().ToString("0.0", CultureInfo.InvariantCulture);
            table.Append(CultureInfo.InvariantCulture, $"| {rtt} ms | {loss:P0} | {disk} ms | {Of("account"):0.0} s | {Of("save 200 KB"):0.0} s | {fights} s | {s.Calls.Sum(c => c.Seconds):0} s | {s.Sent} / {s.Lost} | {s.FightsStored} / {s.TicketsUsed} / {s.FightsOk} | {s.Pending} |\n");
            Assert.That(s.FightsStored, Is.EqualTo(s.TicketsUsed));
            Assert.That(s.FightsStored, Is.EqualTo(s.FightsOk + s.Pending));
            File.WriteAllText(Path.Combine(folder, "slow-net.md"), table.ToString());
        }
        TestContext.Progress.WriteLine(table.ToString());
    }
}
