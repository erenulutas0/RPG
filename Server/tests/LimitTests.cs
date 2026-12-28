using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Limits and abuse (docs/73 task 12). Each test names the THREATS.md entry it covers.
public sealed class LimitTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    private static Task<TestHost> WithLimits(params (string key, string value)[] limits) =>
        TestHost.Start("Production", builder =>
        {
            foreach ((string key, string value) in limits)
                builder.Configuration["Server:Limits:" + key] = value;
        });

    private static async Task<string> Code(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code;

    // T3: account spam from one address.
    [Test]
    public async Task AccountCreationIsLimitedPerAddress()
    {
        await using TestHost host = await WithLimits(("AccountsPerAddressAtOnce", "3"), ("AccountsPerAddressPerHour", "1"));
        for (int i = 0; i < 3; i++)
            Assert.That((await host.Client.PostAsync("/v1/accounts", null)).StatusCode, Is.EqualTo(HttpStatusCode.Created));
        HttpResponseMessage fourth = await host.Client.PostAsync("/v1/accounts", null);
        Assert.That(fourth.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That(await Code(fourth), Is.EqualTo(ErrorCodes.RateLimited));
        Assert.That(fourth.Headers.RetryAfter, Is.Not.Null, "Retry-After tells the phone when");
    }

    // docs/270: a class, a dormitory, a cafe is one address. Thirty of them get in at once, and the next waits minutes, not
    // the rest of an hour.
    [Test]
    public async Task AClassBehindOneAddressGetsInAndTheNextWaitsMinutes()
    {
        Limits.Settings shipped = Limits.Settings.From(new ConfigurationBuilder().Build());
        await using TestHost host = await WithLimits(
            ("AccountsPerAddressAtOnce", shipped.AccountsPerAddressAtOnce.ToString(CultureInfo.InvariantCulture)),
            ("AccountsPerAddressPerHour", shipped.AccountsPerAddressPerHour.ToString(CultureInfo.InvariantCulture)));
        for (int i = 0; i < 30; i++)
            Assert.That((await host.Client.PostAsync("/v1/accounts", null)).StatusCode, Is.EqualTo(HttpStatusCode.Created), "phone " + (i + 1));
        HttpResponseMessage next = await host.Client.PostAsync("/v1/accounts", null);
        Assert.That(next.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That(next.Headers.RetryAfter!.Delta!.Value, Is.LessThanOrEqualTo(TimeSpan.FromMinutes(6)));
    }

    [Test]
    public async Task APlaceIsFreedAsTheHourPassesNotAtItsEnd()
    {
        // 3,600 an hour is one a second.
        await using TestHost host = await WithLimits(("AccountsPerAddressAtOnce", "2"), ("AccountsPerAddressPerHour", "3600"));
        for (int i = 0; i < 2; i++)
            await host.Client.PostAsync("/v1/accounts", null);
        HttpResponseMessage refused = await host.Client.PostAsync("/v1/accounts", null);
        if (refused.StatusCode == HttpStatusCode.Created)
            Assert.Inconclusive("the machine took a second over two calls");
        await Task.Delay(refused.Headers.RetryAfter!.Delta!.Value + TimeSpan.FromMilliseconds(500));
        Assert.That((await host.Client.PostAsync("/v1/accounts", null)).StatusCode, Is.EqualTo(HttpStatusCode.Created));
    }

    // What keeps thirty at once from being thirty every six minutes: one place comes back, and the next is refused again.
    [Test]
    public async Task OnePlaceIsFreedAtATimeNotTheWholeBudget()
    {
        // 900 an hour is one in four seconds: long enough to ask twice inside one.
        await using TestHost host = await WithLimits(("AccountsPerAddressAtOnce", "3"), ("AccountsPerAddressPerHour", "900"));
        for (int i = 0; i < 3; i++)
            Assert.That((await host.Client.PostAsync("/v1/accounts", null)).StatusCode, Is.EqualTo(HttpStatusCode.Created));
        HttpResponseMessage refused = await host.Client.PostAsync("/v1/accounts", null);
        Assert.That(refused.StatusCode, Is.EqualTo(HttpStatusCode.TooManyRequests));
        await Task.Delay(refused.Headers.RetryAfter!.Delta!.Value + TimeSpan.FromMilliseconds(500));
        var asked = System.Diagnostics.Stopwatch.StartNew();
        HttpStatusCode one = (await host.Client.PostAsync("/v1/accounts", null)).StatusCode, two = (await host.Client.PostAsync("/v1/accounts", null)).StatusCode;
        if (asked.Elapsed > TimeSpan.FromSeconds(3))
            Assert.Inconclusive("the machine took a whole period over two calls");
        Assert.That((one, two), Is.EqualTo((HttpStatusCode.Created, HttpStatusCode.TooManyRequests)));
    }

    // T2: guessing a secret.
    [Test]
    public async Task SignInAttemptsAreLimitedPerAddress()
    {
        await using TestHost host = await WithLimits(("SessionsPerAddress", "5"));
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        var wrong = new SessionRequest { playerId = account.playerId, secret = Credentials.NewSecret() };
        for (int i = 0; i < 5; i++)
            Assert.That((await host.Client.PostAsJsonAsync("/v1/sessions", wrong, Json)).StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        HttpResponseMessage limited = await host.Client.PostAsJsonAsync("/v1/sessions",
            new SessionRequest { playerId = account.playerId, secret = account.secret }, Json);
        Assert.That(await Code(limited), Is.EqualTo(ErrorCodes.RateLimited), "even the right secret waits out the window");
    }

    // T13: one token hammering the API.
    [Test]
    public async Task OneTokenIsLimited()
    {
        await using TestHost host = await WithLimits(("PerToken", "10"));
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        int ok = 0, limited = 0;
        for (int i = 0; i < 15; i++)
        {
            HttpResponseMessage response = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account", session.token));
            if (response.StatusCode == HttpStatusCode.OK)
                ok++;
            else if (response.StatusCode == HttpStatusCode.TooManyRequests)
                limited++;
        }
        Assert.That((ok, limited), Is.EqualTo((10, 5)));
        // Another token from the same address is not held back by the first one's limit.
        SessionReply other = await AccountTests.SignIn(host.Client, await AccountTests.CreateAccount(host.Client));
        Assert.That((await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account", other.token))).StatusCode,
            Is.EqualTo(HttpStatusCode.OK));
    }

    // T13: one address hammering the API, signed in or not.
    [Test]
    public async Task OneAddressIsLimited()
    {
        await using TestHost host = await WithLimits(("PerAddress", "20"));
        var statuses = new List<HttpStatusCode>();
        for (int i = 0; i < 25; i++)
            statuses.Add((await host.Client.GetAsync("/healthz")).StatusCode);
        Assert.That(statuses.Count(s => s == HttpStatusCode.OK), Is.EqualTo(20));
        Assert.That(statuses.Count(s => s == HttpStatusCode.TooManyRequests), Is.EqualTo(5));
    }

    // T14: a body past the server's limit, on any endpoint, is 413 - never a 500 or a huge allocation.
    [Test]
    public async Task ABodyPastTheServersLimitIs413()
    {
        await using TestHost host = await WithLimits(("MaxBodyBytes", "65536"));
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        // Chunked, so no Content-Length warns the endpoint first: Kestrel's own limit stops the read. The server answers
        // and closes while the client may still be sending, which can reset the connection before the client reads the
        // answer: a reset is retried (the race is the socket's, not the server's).
        HttpResponseMessage? response = null;
        for (int attempt = 0; response is null; attempt++)
        {
            var request = AccountTests.Authorized(HttpMethod.Put, "/v1/save", session.token);
            request.Content = new StreamContent(new MemoryStream(Encoding.UTF8.GetBytes("{\"baseRevision\":0,\"data\":\"" + new string('A', 200_000) + "\"}")));
            request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            request.Headers.TransferEncodingChunked = true;
            try
            {
                response = await host.Client.SendAsync(request);
            }
            catch (HttpRequestException) when (attempt < 5)
            {
            }
        }
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
        Assert.That(await Code(response), Is.EqualTo(ErrorCodes.PayloadTooLarge));
    }

    // T16: text that would break a query built by concatenation is only ever a parameter.
    [Test]
    public async Task InjectionStringsAreJustValues()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        string[] payloads = { "' OR '1'='1", "x'); DROP TABLE players; --", "\"; DELETE FROM sessions; --", "p%' OR 1=1 --" };
        foreach (string payload in payloads)
        {
            HttpResponseMessage signIn = await host.Client.PostAsJsonAsync("/v1/sessions", new SessionRequest { playerId = payload, secret = payload }, Json);
            Assert.That(signIn.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized), payload);
            HttpResponseMessage fight = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get,
                "/v1/arena/fights/" + Uri.EscapeDataString(payload), session.token));
            Assert.That(fight.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), payload);
            HttpResponseMessage claim = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post,
                "/v1/arena/claims/" + Uri.EscapeDataString(payload) + "/collect", session.token));
            Assert.That(claim.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), payload);
        }
        Assert.That((await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account", session.token))).StatusCode,
            Is.EqualTo(HttpStatusCode.OK), "the account and its session are still there");
    }

    // T9: collusion and win-trading are reported, never banned.
    [Test]
    public void TheAbuseReportFlagsPairsAndFeeders()
    {
        DateTimeOffset at = new(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
        var fights = new List<AbuseSignals.Fight>();
        // "boost" beats "feed" seven days running; "feed" never wins.
        for (int d = 0; d < 7; d++)
            fights.Add(new AbuseSignals.Fight("boost", "feed", 0, at.AddDays(d)));
        // "feed2" loses eight defences, all to "boost2".
        for (int i = 0; i < 8; i++)
            fights.Add(new AbuseSignals.Fight("boost2", "feed2", 0, at.AddHours(i * 20)));
        // Ordinary play: many players, mixed results, no pair more than twice.
        var random = new Random(12);
        for (int i = 0; i < 400; i++)
        {
            string a = "p" + random.Next(100), b = "q" + random.Next(100);
            fights.Add(new AbuseSignals.Fight(a, b, random.Next(2), at.AddMinutes(i)));
        }
        IReadOnlyList<AbuseSignals.Signal> report = AbuseSignals.Report(fights);
        Assert.That(report.Select(s => (s.Kind, s.PlayerA, s.PlayerB)), Is.SupersetOf(new[]
        {
            ("one_way", "boost", "feed"), ("repeat_pair", "boost", "feed"), ("feeder", "feed2", "boost2"),
            ("one_way", "boost2", "feed2"), ("repeat_pair", "boost2", "feed2"),
        }));
        Assert.That(report.Where(s => s.PlayerA.StartsWith('p') || s.PlayerA.StartsWith('q')), Is.Empty, "ordinary play is not flagged");
    }
}
