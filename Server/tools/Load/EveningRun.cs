using System.Diagnostics;
using System.Globalization;
using System.Net;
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

// The first evening (LIST-8 task 142, docs/270): so many phones open the game for the first time within some hours, half of them on a bad net,
// against the real host with its own limits, each phone from the address the world would see it at. Time runs faster: a second here is Speed
// seconds there, and what the server allows in an hour or a minute is lifted by as much. So a crowd within a minute is only played truly at
// speed=1: faster, the minute's window covers Speed minutes of the evening.
public static class EveningRun
{
    // Mobile: the share of phones that come over a carrier; Addresses: how many addresses those carriers show the world.
    // Minutes: all come within the first so many minutes of the evening (0: over all of it). Fights: what each fights at once.
    public sealed record Options(int Phones, int Hours, double Speed, int Addresses, string Folder, double Mobile = .6, int Minutes = 0,
        int Fights = 5, double BadNet = .5, double Loss = .1, int BadRoundTripMs = 800, int GoodRoundTripMs = 60);

    public sealed record Report(Options Options, int Came, int In, int InAtOnce, int TurnedAway, int Offline, int GhostAccounts, long Calls, long Limited, long Busy, long Dropped,
        double Seconds, double P50Ms, double P95Ms, double P99Ms, int Fought, int Fights);

    private sealed class Phone
    {
        public required string Address;
        public required bool Bad;
        public required int Seed;
        public double ComesAt;
        public int Tries;
        public bool In, Fought;
        public int Fights;
        public string Last = "";
    }

    private sealed class Counts
    {
        public long Calls, Limited, Busy, Dropped;
        public readonly List<double> Served = new();
    }

    public static async Task<Report> Run(Options o, TextWriter progress)
    {
        Directory.CreateDirectory(o.Folder);
        string database = Path.Combine(o.Folder, "evening.db");
        foreach (string f in new[] { database, database + "-wal", database + "-shm" })
            File.Delete(f);

        var dice = new Random(142);
        var phones = new List<Phone>();
        for (int i = 0; i < o.Phones; i++)
        {
            bool mobile = dice.NextDouble() < o.Mobile;
            phones.Add(new Phone
            {
                Seed = i,
                Bad = dice.NextDouble() < o.BadNet,
                // A carrier's address, or a household's own.
                Address = mobile ? Address("100.70", dice.Next(o.Addresses)) : Address("11.0", i),
                // An evening swells and ebbs: half a sine over the hours.
                ComesAt = Math.Acos(1 - 2 * dice.NextDouble()) / Math.PI * (o.Minutes > 0 ? o.Minutes * 60 : o.Hours * 3600),
            });
        }
        var counts = new Counts();
        var watch = Stopwatch.StartNew();
        await using (WebApplication app = Host(o, database))
        {
            await app.StartAsync();
            using var http = new HttpClient(new SocketsHttpHandler { MaxConnectionsPerServer = 2000 }) { BaseAddress = new Uri(app.Urls.First()), Timeout = TimeSpan.FromSeconds(60) };
            var started = Stopwatch.StartNew();
            await Task.WhenAll(phones.Select(async phone =>
            {
                var client = new ArenaClient(new Net(phone, o, counts, http), new TextJson(), new Clock(o.Speed), new Store());
                do
                {
                    double wait = phone.ComesAt / o.Speed - started.Elapsed.TotalSeconds;
                    if (wait > 0)
                        await Task.Delay(TimeSpan.FromSeconds(wait));
                    await Evening(phone, client, o.Fights);
                    // Turned away or no answer: he presses the button again after five minutes, three times in all.
                    phone.ComesAt = Math.Max(started.Elapsed.TotalSeconds * o.Speed, phone.ComesAt) + 300;
                }
                while (!phone.In && phone.Tries < 3);
            }));
            await app.StopAsync();
        }
        progress.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{o.Addresses} addresses: {phones.Count(p => p.In)} of {phones.Count} in, {watch.Elapsed.TotalSeconds:0} s"));
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        int accounts = Accounts(database);
        double[] served = counts.Served.Order().ToArray();
        double P(double q) => served.Length == 0 ? 0 : served[Math.Min(served.Length - 1, (int)(q * served.Length))];
        int @in = phones.Count(p => p.In);
        return new Report(o, phones.Count, @in, phones.Count(p => p.In && p.Tries == 1), phones.Count(p => !p.In && p.Last == ErrorCodes.RateLimited),
            phones.Count(p => !p.In && p.Last != ErrorCodes.RateLimited), accounts - @in, counts.Calls, counts.Limited, counts.Busy, counts.Dropped,
            watch.Elapsed.TotalSeconds, P(.5), P(.95), P(.99), phones.Count(p => p.Fought), phones.Sum(p => p.Fights));
    }

    private static string Address(string network, int n) =>
        string.Create(CultureInfo.InvariantCulture, $"{network}.{n / 250}.{n % 250 + 1}");

    private static WebApplication Host(Options o, string database) => ServerApp.Build(Array.Empty<string>(), builder =>
    {
        builder.Environment.EnvironmentName = "Production";
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["Server:Database"] = database;
        builder.Configuration["Server:RetentionJob"] = "false";
        builder.Configuration["Server:LeagueCloser"] = "false";
        // As behind the proxy of Server/deploy: each phone is its own caller.
        builder.Configuration["Server:TrustedProxies"] = "127.0.0.1,::1";
        void Lift(string name, int each) => builder.Configuration["Server:Limits:" + name] = ((int)(each * o.Speed)).ToString(CultureInfo.InvariantCulture);
        Lift("PerAddress", 300);
        Lift("PerToken", 120);
        Lift("SessionsPerAddress", 20);
        Lift("AccountsPerAddressPerHour", 10);
        // An IPv6 network's; here every phone has an IPv4 address, whose own budget is the smaller.
        Lift("AccountsPerNetworkPerHour", 150);
    });

    // What a phone asks for in its first evening: an account, a build to defend with, five fights, the league, its save.
    private static async Task Evening(Phone phone, ArenaClient client, int fights)
    {
        phone.Tries++;
        CallResult<CreateAccountReply> made = await client.CreateAccount();
        if (!made.IsOk)
        {
            phone.Last = made.ErrorCode ?? "";
            return;
        }
        phone.In = true;
        await client.SetDefence(LoadRun.Build(phone.Seed));
        for (int i = 0; i < fights; i++)
        {
            CallResult<OpponentsReply> offer = await client.Opponents();
            if (!offer.IsOk || offer.Value.opponents.Length == 0)
                continue;
            CallResult<FightReply> fight = await client.Fight(new FightRequest
            {
                offerId = offer.Value.offerId, opponentId = offer.Value.opponents[0].opponentId, build = LoadRun.Build(phone.Seed * 7 + i),
                rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
            });
            phone.Fights += fight.IsOk ? 1 : 0;
        }
        phone.Fought = phone.Fights == fights;
        await client.League();
        var save = new byte[2048];
        new Random(phone.Seed).NextBytes(save);
        await client.UploadSave(0, save);
    }

    private static int Accounts(string database)
    {
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection("Data Source=" + database + ";Pooling=False");
        connection.Open();
        using Microsoft.Data.Sqlite.SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT count(*) FROM players";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    // The phone's net: half a round trip each way, a call lost now and then on the bad one - the question or its answer - which the phone
    // gives up on after its ten seconds. Its address goes in the header a proxy would write.
    private sealed class Net : ITransport
    {
        private readonly Phone _phone;
        private readonly Options _options;
        private readonly Random _dice;
        private readonly HttpClient _http;
        private readonly Counts _counts;

        public Net(Phone phone, Options options, Counts counts, HttpClient http) =>
            (_phone, _options, _dice, _counts, _http) = (phone, options, new Random(phone.Seed * 31 + 7), counts, http);

        private Task Wait(double milliseconds) => Task.Delay(TimeSpan.FromMilliseconds(milliseconds / _options.Speed));

        public async Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            int trip = _phone.Bad ? _options.BadRoundTripMs : _options.GoodRoundTripMs;
            double lost = _phone.Bad ? _dice.NextDouble() / _options.Loss : 9;
            await Wait(trip / 2.0);
            if (lost < .5)
            {
                await Wait(10_000);
                throw new TransportException("lost on the way");
            }
            using var message = new HttpRequestMessage(new HttpMethod(request.Method), request.Path);
            if (request.Body != null)
                message.Content = new StringContent(request.Body, Encoding.UTF8, "application/json");
            foreach (KeyValuePair<string, string> h in request.Headers)
                message.Headers.TryAddWithoutValidation(h.Key, h.Value);
            message.Headers.TryAddWithoutValidation("X-Forwarded-For", _phone.Address);
            long started = Stopwatch.GetTimestamp();
            HttpResponseMessage response;
            string body;
            try
            {
                response = await _http.SendAsync(message, cancellation);
                body = await response.Content.ReadAsStringAsync(cancellation);
            }
            catch (HttpRequestException e)
            {
                // The host itself let go: as HttpClientTransport says it, and counted, for no net of ours did it.
                Interlocked.Increment(ref _counts.Dropped);
                throw new TransportException("the server hung up", e);
            }
            double took = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            Interlocked.Increment(ref _counts.Calls);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                Interlocked.Increment(ref _counts.Limited);
            if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
                Interlocked.Increment(ref _counts.Busy);
            lock (_counts.Served)
                _counts.Served.Add(took);
            await Wait(trip / 2.0);
            if (lost < 1)
            {
                await Wait(10_000);
                throw new TransportException("the answer was lost");
            }
            using HttpResponseMessage answered = response;
            return new TransportResponse
            {
                Status = (int)response.StatusCode, Body = body,
                RetryAfterSeconds = (int)((response.Headers.RetryAfter?.Delta?.TotalSeconds ?? 0) * _options.Speed),
            };
        }
    }

    // The phone's own waits run as fast as the rest.
    private sealed class Clock : IClock
    {
        private readonly double _speed;
        public Clock(double speed) => _speed = speed;
        public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
        public Task Delay(TimeSpan delay, CancellationToken cancellation) => Task.Delay(delay / _speed, cancellation);
    }

    private sealed class TextJson : IJson
    {
        private static readonly JsonSerializerOptions Options = new() { IncludeFields = true };
        public string Write<T>(T value) => JsonSerializer.Serialize(value, Options);
        public T Read<T>(string text) => JsonSerializer.Deserialize<T>(text, Options)!;
    }

    private sealed class Store : IClientStore
    {
        private StoredAccount? _account;
        private PendingFight? _pending;
        public StoredAccount LoadAccount() => _account!;
        public void SaveAccount(StoredAccount account) => _account = account;
        public PendingFight LoadPendingFight() => _pending!;
        public void SavePendingFight(PendingFight pending) => _pending = pending;
        public void ClearPendingFight() => _pending = null;
    }

    public static string Markdown(IReadOnlyList<Report> reports)
    {
        var text = new StringBuilder();
        text.AppendLine("| Phones | Carriers' addresses | Phones an address | In at the first press | In at last | Turned away | No answer | Accounts nobody holds | Calls | 429 | 503 | Hung up | P50 / P95 / P99 ms | Fought all its fights | Seconds |");
        text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (Report r in reports)
            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"| {r.Came:N0} | {r.Options.Addresses} | {r.Options.Phones * r.Options.Mobile / r.Options.Addresses:0.#} | {100.0 * r.InAtOnce / r.Came:0.0} % | {100.0 * r.In / r.Came:0.0} % | {r.TurnedAway} | {r.Offline} | " +
                $"{r.GhostAccounts} | {r.Calls:N0} | {r.Limited:N0} | {r.Busy} | {r.Dropped} | {r.P50Ms:0.0} / {r.P95Ms:0.0} / {r.P99Ms:0.0} | {100.0 * r.Fought / r.Came:0.0} % | {r.Seconds:0} |"));
        return text.ToString();
    }
}
