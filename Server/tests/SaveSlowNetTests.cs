using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Cryptforge.Server.Client;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// LIST-7 task 112: a save that arrives on a slow net. The save's path has a time limit of its own (Limits:SaveSeconds), the
// phone's limit goes by the save's size, the save goes packed where that makes it smaller, and the saves on their way at once
// are counted (SaveSlots), so that many slow senders hold neither the server nor each other.
public sealed class SaveSlowNetTests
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

    private sealed class RealWaits : IClock
    {
        private readonly FakeClock _clock;
        public RealWaits(FakeClock clock) => _clock = clock;
        public DateTimeOffset UtcNow => _clock.GetUtcNow();
        public Task Delay(TimeSpan delay, CancellationToken cancellation) => Task.Delay(delay, cancellation);
    }

    // Bytes no gzip makes smaller: the worst save there is.
    private static byte[] Noise(int length, int seed = 1)
    {
        var bytes = new byte[length];
        new Random(seed).NextBytes(bytes);
        return bytes;
    }

    // A save as the game writes one: JSON, much of it the same words again.
    private static byte[] Profile(int length)
    {
        var text = new StringBuilder("{\"items\":[");
        var random = new Random(7);
        while (text.Length < length)
            text.Append(CultureInfo.InvariantCulture, $"{{\"id\":{random.Next(100000)},\"definition\":\"item_foundry_mail\",\"slot\":{random.Next(4)},\"level\":{random.Next(10)},\"lines\":[{random.Next(9)},{random.Next(9)}]}},");
        return Encoding.UTF8.GetBytes(text.ToString(0, length));
    }

    private static string Gzip(byte[] bytes)
    {
        using var packed = new MemoryStream();
        using (var gzip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true))
            gzip.Write(bytes);
        return Convert.ToBase64String(packed.ToArray());
    }

    private static async Task<(HttpClient http, string playerId)> Player(TestHost host)
    {
        CreateAccountReply account = (await (await host.Client.PostAsync("/v1/accounts", null)).Content.ReadFromJsonAsync<CreateAccountReply>(Json))!;
        SessionReply session = (await (await host.Client.PostAsJsonAsync("/v1/sessions",
            new SessionRequest { playerId = account.playerId, secret = account.secret }, Json)).Content.ReadFromJsonAsync<SessionReply>(Json))!;
        var http = new HttpClient { BaseAddress = host.Client.BaseAddress, Timeout = TimeSpan.FromMinutes(6) };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.token);
        return (http, account.playerId);
    }

    private static Task<HttpResponseMessage> Put(HttpClient http, object body, CancellationToken cancellation = default) =>
        http.PutAsJsonAsync("/v1/save", body, Json, cancellation);

    private static async Task<string> Code(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code;

    private static async Task<byte[]> Stored(HttpClient http) =>
        Convert.FromBase64String((await http.GetFromJsonAsync<SaveDownloadReply>("/v1/save", Json))!.data);

    // A body written to the socket a kilobyte at a time at the link's rate.
    private sealed class SlowJson : HttpContent
    {
        private readonly byte[] _bytes;
        private readonly int _bytesPerSecond;

        public SlowJson(object body, int bytesPerSecond)
        {
            _bytes = JsonSerializer.SerializeToUtf8Bytes(body, body.GetType(), Json);
            _bytesPerSecond = bytesPerSecond;
            Headers.ContentType = new MediaTypeHeaderValue("application/json");
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellation)
        {
            var clock = Stopwatch.StartNew();
            for (int at = 0; at < _bytes.Length; at += 1024)
            {
                int n = Math.Min(1024, _bytes.Length - at);
                double due = (at + n) * 1000d / _bytesPerSecond - clock.Elapsed.TotalMilliseconds;
                if (due > 1)
                    await Task.Delay((int)due, cancellation);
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

    // A body cut on its way: the server answers 503 "busy" and closes, and a phone still writing may see the closed line before
    // the answer. Either way it sends again (ArenaClient).
    private static async Task<bool> IsCut(HttpClient http, string path, HttpContent body)
    {
        try
        {
            using HttpResponseMessage answer = await http.PutAsync(path, body);
            return (int)answer.StatusCode == 503 && await Code(answer) == ErrorCodes.Busy;
        }
        catch (HttpRequestException e) when (e.InnerException is IOException)
        {
            return true;
        }
    }

    // ---- The save's own time ----

    // The request limit cuts every other call at a second; the save, two seconds on the way, arrives, and so does its answer.
    [Test]
    public async Task ASaveSlowerThanTheRequestLimitArrives()
    {
        await using TestHost host = await TestHost.Start(configure: b =>
        {
            b.Configuration["Server:Limits:RequestSeconds"] = "1";
            b.Configuration["Server:Limits:SaveSeconds"] = "60";
        });
        (HttpClient http, _) = await Player(host);
        byte[] save = Noise(60 * 1024);
        var watch = Stopwatch.StartNew();
        using HttpResponseMessage sent = await http.PutAsync("/v1/save", new SlowJson(new SaveUploadRequest { data = Convert.ToBase64String(save) }, 40_000));
        Assert.That(sent.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(watch.Elapsed.TotalSeconds, Is.GreaterThan(1.5), "the body took longer than the request limit");
        Assert.That(await Stored(http), Is.EqualTo(save));

        watch.Restart();
        Assert.That(await IsCut(http, "/v1/arena/defence", new SlowJson(new { padding = new string('x', 60_000) }, 12_000)), Is.True,
            "every other call keeps the request limit");
        Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(4), "five seconds of body, cut at one");
    }

    [Test]
    public async Task ASaveStillHasALimit()
    {
        await using TestHost host = await TestHost.Start(configure: b =>
        {
            b.Configuration["Server:Limits:RequestSeconds"] = "1";
            b.Configuration["Server:Limits:SaveSeconds"] = "2";
        });
        (HttpClient http, _) = await Player(host);
        var watch = Stopwatch.StartNew();
        Assert.That(await IsCut(http, "/v1/save", new SlowJson(new SaveUploadRequest { data = Convert.ToBase64String(Noise(90_000)) }, 12_000)), Is.True);
        Assert.That(watch.Elapsed.TotalSeconds, Is.InRange(1.8, 7), "ten seconds of body, cut at two");
        await Until(() => host.App.Services.GetRequiredService<SaveSlots>().InUse == 0);
    }

    // ---- Packed ----

    [Test]
    public async Task APackedSaveIsTheSaveItself()
    {
        await using TestHost host = await TestHost.Start();
        (HttpClient http, _) = await Player(host);
        byte[] save = Profile(200 * 1024);
        string packed = Gzip(save);
        Assert.That(packed.Length, Is.LessThan(save.Length / 3), "a profile packs well");
        using HttpResponseMessage first = await Put(http, new SaveUploadRequest { packed = packed, size = save.Length });
        Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        SaveHeader header = (await first.Content.ReadFromJsonAsync<SaveUploadReply>(Json))!.header;
        Assert.That((header.revision, header.size), Is.EqualTo((1L, save.Length)));
        Assert.That(await Stored(http), Is.EqualTo(save));

        // The same save sent plain on the same base is the same upload, not a second one: its hash is of the bytes themselves.
        using HttpResponseMessage again = await Put(http, new SaveUploadRequest { data = Convert.ToBase64String(save) });
        Assert.That((await again.Content.ReadFromJsonAsync<SaveUploadReply>(Json))!.header.revision, Is.EqualTo(1));
    }

    // A small body that unpacks to a large one is refused at the save's own size, and what is not whole is never stored.
    [Test]
    public async Task APackedBodyIsBoundedAndWhole()
    {
        await using TestHost host = await TestHost.Start();
        (HttpClient http, _) = await Player(host);
        string bomb = Gzip(new byte[64 * 1024 * 1024]);
        Assert.That(bomb.Length, Is.LessThan(100_000), "64 MB of zeros in a small body");
        byte[] save = Profile(10_000);
        string whole = Gzip(save);
        byte[] cut = Convert.FromBase64String(whole)[..^40];
        var cases = new (string what, SaveUploadRequest body, int status, string code)[]
        {
            ("a size past the most", new() { packed = bomb, size = 64 * 1024 * 1024 }, 413, ErrorCodes.PayloadTooLarge),
            ("more than it says", new() { packed = bomb, size = SaveBackup.MaxBytes }, 400, ErrorCodes.BadRequest),
            ("less than it says", new() { packed = whole, size = save.Length + 1 }, 400, ErrorCodes.BadRequest),
            ("one byte more", new() { packed = whole, size = save.Length - 1 }, 400, ErrorCodes.BadRequest),
            ("no size", new() { packed = whole }, 400, ErrorCodes.BadRequest),
            ("a size below nothing", new() { packed = whole, size = -5 }, 400, ErrorCodes.BadRequest),
            ("cut short", new() { packed = Convert.ToBase64String(cut), size = save.Length }, 400, ErrorCodes.BadRequest),
            ("no gzip", new() { packed = Convert.ToBase64String(save), size = save.Length }, 400, ErrorCodes.BadRequest),
            ("no base64", new() { packed = "not base64!", size = 5 }, 400, ErrorCodes.BadRequest),
            ("both", new() { data = Convert.ToBase64String(save), packed = whole, size = save.Length }, 400, ErrorCodes.BadRequest),
        };
        foreach ((string what, SaveUploadRequest body, int status, string code) in cases)
        {
            using HttpResponseMessage answer = await Put(http, body);
            Assert.That(((int)answer.StatusCode, await Code(answer)), Is.EqualTo((status, code)), what);
        }
        Assert.That((await http.GetFromJsonAsync<SaveHistoryReply>("/v1/save/history", Json))!.revisions, Is.Empty, "nothing was stored");
        // The bomb is stopped at the size it gives, not after it is unpacked.
        long before = GC.GetAllocatedBytesForCurrentThread();
        Assert.That(SaveEndpoints.Unpack(Convert.FromBase64String(bomb), SaveBackup.MaxBytes), Is.Null);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(2 * 1024 * 1024));
    }

    // The request as a phone built before the field sends it, letter for letter.
    [Test]
    public async Task AnInstalledPhonesRequestStillWorks()
    {
        await using TestHost host = await TestHost.Start();
        (HttpClient http, _) = await Player(host);
        byte[] save = Noise(2000);
        using HttpResponseMessage sent = await http.PutAsync("/v1/save", new StringContent(
            "{\"baseRevision\":0,\"data\":\"" + Convert.ToBase64String(save) + "\"}", Encoding.UTF8, "application/json"));
        Assert.That(sent.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await Stored(http), Is.EqualTo(save));
    }

    // ---- The phone's side ----

    // The bodies and time limits the client sends, with the server's answers put in its mouth.
    private sealed class Script : ITransport
    {
        public readonly List<(string path, SaveUploadRequest? save, int seconds)> Sent = new();
        public Func<SaveUploadRequest, TransportResponse> OnSave = _ => new TransportResponse { Status = 200, Body = "{\"header\":{\"revision\":1}}" };

        public Task<TransportResponse> Send(TransportRequest request, CancellationToken cancellation)
        {
            SaveUploadRequest? save = request.Method == "PUT" && request.Path == "/v1/save"
                ? JsonSerializer.Deserialize<SaveUploadRequest>(request.Body, Json) : null;
            Sent.Add((request.Path, save, request.TimeoutSeconds));
            return Task.FromResult(save != null ? OnSave(save) : request.Path == "/v1/sessions"
                ? new TransportResponse { Status = 200, Body = "{\"token\":\"t\",\"expiresInSeconds\":86400,\"expiresAt\":\"2027-01-01T00:00:00Z\"}" }
                : request.Path == "/v1/save/history"
                ? new TransportResponse { Status = 200, Body = "{\"revisions\":[{\"revision\":3,\"size\":204800},{\"revision\":2,\"size\":10}]}" }
                : new TransportResponse { Status = 200, Body = "{}" });
        }
    }

    private static ArenaClient Phone(ITransport transport) => new(transport, new TextJson(), new SystemClock(),
        new MemoryStore { Account = new StoredAccount { playerId = "p", secret = "s" } });

    [Test]
    public async Task ThePhonesTimeGoesByTheBytesItSends()
    {
        var script = new Script();
        ArenaClient phone = Phone(script);
        await phone.UploadSave(0, Noise(200 * 1024));
        await phone.UploadSave(0, Noise(SaveBackup.MaxBytes));
        await phone.UploadSave(0, Profile(200 * 1024));
        await phone.DownloadSave();
        await phone.Tickets();
        int[] seconds = script.Sent.Where(s => s.path != "/v1/sessions").Select(s => s.seconds).ToArray();
        // 200 KB is 273 KB of base64: 68 s at 32 kbit/s, and the phone waits longer than that.
        Assert.That(seconds[0], Is.InRange(200 * 1024 * 4 / 3 / 4000 + 10, 120));
        Assert.That(seconds[1], Is.EqualTo(230), "never past the most");
        Assert.That(seconds[2], Is.LessThan(seconds[0] / 2), "a packed save's time is its packed size's");
        Assert.That(seconds[3], Is.Zero, "the headers first, as every other call");
        Assert.That(seconds[4], Is.EqualTo(seconds[0]), "a download's time is the time of the save it brings");
        Assert.That(seconds[5], Is.Zero, "every other call has the transport's own limit");
        Assert.That(Limits.Settings.From(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build()).SaveSeconds,
            Is.GreaterThan(seconds.Max()), "the phone gives up before the server does");
    }

    // A new phone and a server from before the field: its data is empty, the answer is 400, and the plain bytes follow. Bytes a
    // gzip makes no smaller go plain at once.
    [Test]
    public async Task ThePhoneSendsPlainToAServerThatKnowsNoPackedSave()
    {
        var script = new Script
        {
            OnSave = save => save.data.Length == 0
                ? new TransportResponse { Status = 400, Body = "{\"code\":\"bad_request\",\"message\":\"A save is never empty.\"}" }
                : new TransportResponse { Status = 200, Body = "{\"header\":{\"revision\":1}}" },
        };
        byte[] save = Profile(5000);
        CallResult<SaveUploadReply> sent = await Phone(script).UploadSave(0, save);
        Assert.That(sent.IsOk, Is.True);
        SaveUploadRequest[] saves = script.Sent.Where(s => s.save != null).Select(s => s.save!).ToArray();
        Assert.That(saves.Select(s => (s.packed.Length > 0, s.data.Length > 0)), Is.EqualTo(new[] { (true, false), (false, true) }));
        Assert.That(Convert.FromBase64String(saves[1].data), Is.EqualTo(save));

        script.Sent.Clear();
        await Phone(script).UploadSave(0, Noise(5000));
        Assert.That(script.Sent.Where(s => s.save != null).Select(s => s.save!.packed.Length), Is.EqualTo(new[] { 0 }));
    }

    // Any other refusal is the answer: a conflict is not sent again plain.
    [Test]
    public async Task AConflictIsNotSentTwice()
    {
        var script = new Script { OnSave = _ => new TransportResponse { Status = 409, Body = "{\"code\":\"save_conflict\",\"server\":{\"revision\":3}}" } };
        CallResult<SaveUploadReply> sent = await Phone(script).UploadSave(0, Profile(5000));
        Assert.That((sent.ErrorCode, sent.Conflict.server.revision), Is.EqualTo((ErrorCodes.SaveConflict, 3L)));
        Assert.That(script.Sent.Count(s => s.save != null), Is.EqualTo(1));
    }

    // The transport's call limit bounds an ordinary call; a call that names its own may take longer than it, or be cut sooner.
    [Test]
    public async Task TheTransportKeepsEachCallsOwnLimit()
    {
        await using TestHost host = await TestHost.Start();
        using var slow = new HttpClient(new Late(TimeSpan.FromSeconds(1.5))) { BaseAddress = host.Client.BaseAddress };
        var transport = new HttpClientTransport(slow, TimeSpan.FromSeconds(.5));
        Task<TransportResponse> Send(int seconds) => transport.Send(new TransportRequest { Path = "/healthz", TimeoutSeconds = seconds }, default);
        Assert.ThrowsAsync<TransportException>(() => Send(0));
        Assert.That((await Send(20)).Status, Is.EqualTo(200));
        Assert.ThrowsAsync<TransportException>(() => Send(1));
        using var stop = new CancellationTokenSource(200);
        Assert.CatchAsync<OperationCanceledException>(() => transport.Send(new TransportRequest { Path = "/healthz", TimeoutSeconds = 20 }, stop.Token),
            "the game's own cancel is a cancel, not a timeout");
    }

    private sealed class Late : DelegatingHandler
    {
        private readonly TimeSpan _wait;
        public Late(TimeSpan wait) : base(new SocketsHttpHandler()) => _wait = wait;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            await Task.Delay(_wait, cancellation);
            return await base.SendAsync(request, cancellation);
        }
    }

    // ---- Many at once ----

    private static IPAddress Ip(string text) => IPAddress.Parse(text);

    [Test]
    public void TheSlotsAreCountedOverallByAddressAndByPlayer()
    {
        var slots = new SaveSlots(3, 2);
        var cut = new List<string>();
        IDisposable? Take(string player, string address, string name) => slots.TryTake(player, Ip(address), () => cut.Add(name));
        IDisposable a = Take("a", "10.0.0.1", "a1")!, again = Take("a", "10.0.1.1", "a2")!;
        Assert.That(a, Is.Not.Null);
        Assert.That(again, Is.Not.Null);
        IDisposable b = Take("b", "10.0.0.1", "b")!;
        Assert.That(b, Is.Not.Null);
        Assert.That(Take("c", "10.0.0.1", "c"), Is.Null, "two an address");
        Assert.That(Take("c", "10.0.2.1", "c"), Is.Not.Null, "three in all: the network with two gives its oldest up");
        Assert.That(cut, Is.EqualTo(new[] { "a1" }));
        Assert.That(slots.InUse, Is.EqualTo(3));
        a.Dispose();
        Assert.That(slots.InUse, Is.EqualTo(3), "its slot was given already");
        Assert.That(Take("d", "10.0.3.1", "d"), Is.Null, "one each: nobody gives way");
        again.Dispose();
        again.Dispose();
        Assert.That(slots.InUse, Is.EqualTo(2), "given back once");
        b.Dispose();
        slots.DropOlderThan(TimeSpan.Zero);
        Assert.That((slots.InUse, string.Join(",", cut)), Is.EqualTo((0, "a1,c")), "the stop cuts what is still on its way, and only that");
    }

    // A review's find (LIST-7 task 125): two connections that died without a word kept a player out for four minutes.
    [Test]
    public void ThePlayersThirdSaveTakesTheOldestsPlace()
    {
        var slots = new SaveSlots(10, 2);
        var cut = new List<int>();
        for (int i = 1; i <= 4; i++)
        {
            int n = i;
            Assert.That(slots.TryTake("a", Ip("10.0.0." + i), () => cut.Add(n)), Is.Not.Null, "try " + i);
        }
        Assert.That(cut, Is.EqualTo(new[] { 1, 2 }), "the oldest first");
        Assert.That(slots.InUse, Is.EqualTo(2));
        Assert.That(slots.TryTake("b", Ip("10.0.0.4"), () => { }), Is.Not.Null);
        Assert.That(slots.TryTake("a", Ip("10.0.0.4"), () => { }), Is.Null, "his place at another address does not make room at a full one");
        Assert.That(cut, Has.Count.EqualTo(2), "and is not lost for nothing");
    }

    // A review's find (LIST-7 task 125): one machine with an IPv6 /48 filled every place with uploads at 250 bytes a second, and no
    // other player's save went through. At the shipped numbers: 300 slow senders of one /48, each in a /64 of its own, and then a
    // hundred players of a hundred other networks.
    [Test]
    public void OneNetworkCannotShutTheOthersOut()
    {
        Limits.Settings shipped = Limits.Settings.From(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        var slots = new SaveSlots(shipped.SavesAtOnce, shipped.SavesAtOncePerAddress);
        int cut = 0;
        int held = Enumerable.Range(0, 300).Count(i => slots.TryTake("slow" + i, Ip($"2001:db8:1:{i:x}::1"), () => cut++) is not null);
        Assert.That((held, cut), Is.EqualTo((shipped.SavesAtOnce, 0)), "alone, one network may use what there is");
        for (int i = 0; i < 100; i++)
            Assert.That(slots.TryTake("player" + i, Ip($"2001:db8:{i + 2:x}::1"), () => Assert.Fail("a player was cut")), Is.Not.Null, "player " + i);
        Assert.That(cut, Is.EqualTo(100));
        for (int i = 0; i < 300; i++)
            slots.TryTake("again" + i, Ip($"2001:db8:1:{i:x}::2"), () => cut++);
        Assert.That(slots.InUse, Is.EqualTo(shipped.SavesAtOnce));
    }

    // Over HTTP: two slow uploads of one player, then a third call of the same player. The oldest is cut and the call answered.
    [Test]
    public async Task AThirdCallOfThePlayerIsAnsweredAndAHangUpGivesItsSlotBack()
    {
        await using TestHost host = await TestHost.Start();
        var slots = host.App.Services.GetRequiredService<SaveSlots>();
        (HttpClient http, _) = await Player(host);
        using var hangUp = new CancellationTokenSource();
        var body = new SaveUploadRequest { data = Convert.ToBase64String(Noise(100_000)) };
        Task first = http.PutAsync("/v1/save", new SlowJson(body, 5000), hangUp.Token);
        await Until(() => slots.InUse == 1);
        Task second = http.PutAsync("/v1/save", new SlowJson(body, 5000), hangUp.Token);
        await Until(() => slots.InUse == 2);
        using HttpResponseMessage third = await Put(http, new SaveUploadRequest { data = Convert.ToBase64String(Noise(100)) });
        Assert.That(third.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.CatchAsync(() => first, "the oldest was cut");
        Assert.That(second.IsCompleted, Is.False, "the other goes on");
        Assert.That((await Stored(http)).Length, Is.EqualTo(100), "a download has its place too");
        hangUp.Cancel();
        Assert.CatchAsync(() => second);
        await Until(() => slots.InUse == 0);
    }

    // The endpoint counts the caller's own address as the proxy tells it, against the two numbers of the settings.
    [Test]
    public async Task AnAddressPastItsNumberIsToldToWait()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:TrustedProxies"] = "127.0.0.1,::1";
            b.Configuration["Server:Limits:SavesAtOnce"] = "50";
            b.Configuration["Server:Limits:SavesAtOncePerAddress"] = "2";
        });
        var slots = host.App.Services.GetRequiredService<SaveSlots>();
        async Task<HttpClient> From(string address)
        {
            HttpClient http = (await Player(host)).http;
            http.DefaultRequestHeaders.Add("X-Forwarded-For", address);
            return http;
        }
        using var hangUp = new CancellationTokenSource();
        var body = new SaveUploadRequest { data = Convert.ToBase64String(Noise(100_000)) };
        Task[] slow = { (await From("203.0.113.5")).PutAsync("/v1/save", new SlowJson(body, 5000), hangUp.Token),
            (await From("203.0.113.5")).PutAsync("/v1/save", new SlowJson(body, 5000), hangUp.Token) };
        await Until(() => slots.InUse == 2);
        var small = new SaveUploadRequest { data = Convert.ToBase64String(Noise(100)) };
        using HttpResponseMessage neighbour = await Put(await From("203.0.113.5"), small);
        Assert.That(((int)neighbour.StatusCode, await Code(neighbour), neighbour.Headers.RetryAfter!.Delta),
            Is.EqualTo((503, ErrorCodes.Busy, (TimeSpan?)TimeSpan.FromSeconds(5))));
        using HttpResponseMessage another = await Put(await From("203.0.113.6"), small);
        Assert.That(another.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        hangUp.Cancel();
        foreach (Task t in slow)
            Assert.CatchAsync(() => t);
        await Until(() => slots.InUse == 0);
    }

    // A save that needs minutes does not hold the server's stop for its whole thirty seconds.
    [Test]
    public async Task ASlowSaveDoesNotHoldTheStop()
    {
        await using TestHost host = await TestHost.Start();
        var slots = host.App.Services.GetRequiredService<SaveSlots>();
        (HttpClient http, _) = await Player(host);
        Task slow = http.PutAsync("/v1/save", new SlowJson(new SaveUploadRequest { data = Convert.ToBase64String(Noise(200 * 1024)) }, 4000));
        await Until(() => slots.InUse == 1);
        var watch = Stopwatch.StartNew();
        await host.App.StopAsync();
        Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(20), "cut at ten seconds, not at the stop's thirty");
        Assert.CatchAsync(() => slow);
    }

    private static async Task Until(Func<bool> what)
    {
        var watch = Stopwatch.StartNew();
        while (!what())
        {
            Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(20), "waited 20 s");
            await Task.Delay(20);
        }
    }

    // Two hundred phones on 32 kbit/s, each in the middle of its save, and the others play on: the calls of eight fast players,
    // before and while. SLOW_OUT gets the line.
    private static async Task<(double[] before, double[] during, int slowDone, long mostMemory)> TwoHundredSlowSenders(TimeSpan each, bool toTheEnd)
    {
        // The shipped numbers (TestHost lifts them), and a network of his own for each player.
        Limits.Settings shipped = Limits.Settings.From(new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:TrustedProxies"] = "127.0.0.1,::1";
            b.Configuration["Server:Limits:SavesAtOnce"] = shipped.SavesAtOnce.ToString(CultureInfo.InvariantCulture);
            b.Configuration["Server:Limits:SavesAtOncePerAddress"] = shipped.SavesAtOncePerAddress.ToString(CultureInfo.InvariantCulture);
        });
        var slots = host.App.Services.GetRequiredService<SaveSlots>();
        async Task<List<HttpClient>> Players(int count, int network)
        {
            var made = new List<HttpClient>();
            for (int i = 0; i < count; i++)
            {
                made.Add((await Player(host)).http);
                made[i].DefaultRequestHeaders.Add("X-Forwarded-For", $"10.{network}.{i}.1");
            }
            return made;
        }
        List<HttpClient> senders = await Players(200, 1), players = await Players(8, 2);
        byte[] small = Noise(4000);

        async Task<double[]> Calls()
        {
            var watch = Stopwatch.StartNew();
            double[][] times = await Task.WhenAll(players.Select(async http =>
            {
                var mine = new List<double>();
                for (int n = 0; watch.Elapsed < each; n++)
                {
                    var one = Stopwatch.StartNew();
                    using HttpResponseMessage answer = n % 10 == 9
                        ? await Put(http, new SaveUploadRequest { baseRevision = 0, data = Convert.ToBase64String(small) })
                        : await http.GetAsync(n % 2 == 0 ? "/v1/arena/tickets" : "/v1/account");
                    Assert.That((int)answer.StatusCode, Is.EqualTo(200));
                    mine.Add(one.Elapsed.TotalMilliseconds);
                }
                return mine.ToArray();
            }));
            return times.SelectMany(t => t).Order().ToArray();
        }

        double[] before = await Calls();
        using var stop = new CancellationTokenSource();
        Task<HttpResponseMessage>[] slow = senders.Select((http, i) => http.PutAsync("/v1/save",
            new SlowJson(new SaveUploadRequest { data = Convert.ToBase64String(Noise(200 * 1024, i)) }, 4000), stop.Token)).ToArray();
        await Until(() => slots.InUse >= 200);
        double[] during = await Calls();
        Assert.That(slow.Count(t => t.IsCompleted), Is.Zero, "every slow save was on its way all the while");
        long memory = GC.GetTotalMemory(false);
        int done = 0;
        if (toTheEnd)
        {
            foreach (HttpResponseMessage answer in await Task.WhenAll(slow))
                done += answer.StatusCode == HttpStatusCode.OK ? 1 : 0;
        }
        else
        {
            stop.Cancel();
            await Task.WhenAll(slow.Select(t => t.ContinueWith(_ => { }, TaskScheduler.Default)));
        }
        foreach (HttpClient http in senders.Concat(players))
            http.Dispose();
        return (before, during, done, memory);
    }

    private static double At(double[] sorted, double share) => sorted[(int)Math.Min(sorted.Length - 1, sorted.Length * share)];

    [Test]
    public async Task TwoHundredSlowSendersDoNotSlowTheOthers()
    {
        (double[] before, double[] during, _, _) = await TwoHundredSlowSenders(TimeSpan.FromSeconds(3), toTheEnd: false);
        TestContext.Progress.WriteLine(FormattableString.Invariant(
            $"P50 {At(before, .5):0.0} -> {At(during, .5):0.0} ms, P95 {At(before, .95):0.0} -> {At(during, .95):0.0} ms, {before.Length} -> {during.Length} calls"));
        // Loose, for a busy machine: a queue behind the slow bodies would be seconds long.
        Assert.That(At(during, .95), Is.LessThan(Math.Max(250, At(before, .95) * 5)));
    }

    // The task's own numbers: 200 KB at 32 kbit/s where one call in twenty is lost, packed and not, and two hundred slow senders
    // to their end. SLOW_OUT gets the lines.
    [Test, Explicit("LIST-7 task 112: the save at 32 kbit/s; run it by name (about four minutes).")]
    public async Task TheSaveAtThirtyTwoKilobits()
    {
        var lines = new StringBuilder("| The save | a call lost | first seeds | arrived | calls sent | the save took (median, longest) |\n|---|---|---|---|---|---|\n");
        foreach ((string what, byte[] save) in new[] { ("200 KB no gzip makes smaller", Noise(200 * 1024)), ("200 KB as the game writes it", Profile(200 * 1024)) })
        {
            (bool ok, int sent, double seconds)[] runs = await Task.WhenAll(Enumerable.Range(1, 40).Select(async seed =>
            {
                await using TestHost host = await TestHost.Start();
                var net = new SlowNetTests.Net(seed) { RoundTripMs = 300, BytesPerSecond = 4000, StreamBodies = true };
                using var http = new HttpClient(net) { BaseAddress = host.Client.BaseAddress };
                var client = new ArenaClient(new HttpClientTransport(http, TimeSpan.FromSeconds(10)), new TextJson(), new RealWaits(host.Clock), new MemoryStore());
                Assert.That((await client.CreateAccount()).IsOk, Is.True);
                await client.Tickets();
                net.LoseRequest = net.LoseAnswer = .025;
                int before = net.Sent;
                var watch = Stopwatch.StartNew();
                CallResult<SaveUploadReply> result = await client.UploadSave(0, save);
                return (result.IsOk && result.Value.header.size == save.Length, net.Sent - before, watch.Elapsed.TotalSeconds);
            }));
            double[] took = runs.Select(r => r.seconds).Order().ToArray();
            lines.Append(CultureInfo.InvariantCulture, $"| {what} | 5 % | 1-40 | {runs.Count(r => r.ok)} of {runs.Length} | {runs.Sum(r => r.sent)} | {At(took, .5):0} s, {took[^1]:0} s |\n");
            Assert.That(runs.Count(r => r.ok), Is.EqualTo(runs.Length), what);
        }
        (double[] quiet, double[] during, int done, long memory) = await TwoHundredSlowSenders(TimeSpan.FromSeconds(30), toTheEnd: true);
        lines.Append(FormattableString.Invariant($"\n200 slow senders (200 KB at 32 kbit/s): {done} arrived; the others' calls P50 {At(quiet, .5):0.0} -> {At(during, .5):0.0} ms, P95 {At(quiet, .95):0.0} -> {At(during, .95):0.0} ms, P99 {At(quiet, .99):0.0} -> {At(during, .99):0.0} ms ({quiet.Length} -> {during.Length} calls in 30 s); managed memory while they send {memory / 1048576d:0} MB, both sides\n"));
        string folder = Environment.GetEnvironmentVariable("SLOW_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "slow");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "save-32kbit.md"), lines.ToString());
        TestContext.Progress.WriteLine(lines.ToString());
        Assert.That(done, Is.EqualTo(200));
    }
}
