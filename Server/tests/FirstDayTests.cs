using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Host.Storage;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// LIST-8 task 144 (docs/273), after a second reader: what the first day's server wrote down must be read by every later one. The golden conversation
// begins with an empty database and lets today's server fill it, so a changed hash would sign everybody in there and nobody at home. Here the rows are
// literal, as that day's server left them. And what stands in no message's body: how long to wait, how much one may ask, how long a token lives.
public sealed class FirstDayTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };
    private static readonly DateTimeOffset At = new(2026, 12, 14, 9, 30, 0, TimeSpan.Zero);

    // SHA-256 of sixty-four letters a, worked out by sha256sum and not by this code.
    private static readonly string Secret = new('a', 64);
    private const string Kept = "ffe054fe7ae0cb6dc65c3af9b61d5209f439851db43d0ba5997337df154668eb";
    private static readonly string Player = "p" + new string('1', 32);

    private static void AnAccountOfTheFirstDay(TestHost host) => host.App.Services.GetRequiredService<IStore>().Write(s =>
    {
        s.InsertPlayer(new PlayerRecord(Player, "Bold Anvil 1", At, Kept));
        return 0;
    });

    // Whoever changes how a secret is kept must go on reading how it was kept: every phone's account hangs on this row.
    [Test]
    public async Task AnAccountOfTheFirstDaySignsIn()
    {
        await using TestHost host = await TestHost.Start();
        AnAccountOfTheFirstDay(host);
        HttpResponseMessage answer = await host.Client.PostAsJsonAsync("/v1/sessions", new SessionRequest { playerId = Player, secret = Secret }, Json);
        Assert.That(answer.StatusCode, Is.EqualTo(HttpStatusCode.Created).Or.EqualTo(HttpStatusCode.OK), "every account made before this server is lost: " + await answer.Content.ReadAsStringAsync());
        SessionReply session = (await answer.Content.ReadFromJsonAsync<SessionReply>(Json))!;
        // The phone counts this on its own clock; ten times too long and it goes on with a dead token.
        Assert.That(session.expiresInSeconds, Is.EqualTo(24 * 3600));
        Assert.That(DateTimeOffset.Parse(session.expiresAt, CultureInfo.InvariantCulture) - host.Clock.GetUtcNow(), Is.EqualTo(TimeSpan.FromSeconds(session.expiresInSeconds)));
    }

    [Test]
    public async Task AnAccountLinkedOnTheFirstDayIsFoundByPlayGames()
    {
        await using TestHost host = await TestHost.Start(configure: b => b.Services.AddSingleton<IPlayGamesVerifier>(new FakePlayGamesVerifier()));
        AnAccountOfTheFirstDay(host);
        // The person's id with Google, "one" here, by sha256sum.
        host.App.Services.GetRequiredService<IStore>().Write(s =>
        {
            s.SetPlayGames(Player, "7692c3ad3540bb803c020b3aee66cd8887123234ea0c6e7143c0add73ff431ed");
            return 0;
        });
        HttpResponseMessage answer = await host.Client.PostAsJsonAsync("/v1/sessions/play-games", new PlayGamesRequest { authCode = "fake-play-games:one" }, Json);
        Assert.That(answer.IsSuccessStatusCode, Is.True, "the way back to an account by Play Games is shut: " + await answer.Content.ReadAsStringAsync());
    }

    // The answer to a fight was lost, the server was changed, the phone asks again with what it kept. What the old server noted of the request must still be
    // what this one makes of it: otherwise the phone is told "another request", forgets the fight, and the ticket is gone. A new field of a request may go
    // into the note only where it is not empty.
    [Test]
    public void TheNoteOfAFightRequestIsStillReadTheSameWay()
    {
        var request = new FightRequest
        {
            offerId = "offer-1", opponentId = "rival-7", rulesVersion = 6, rulesHash = "29e94166e03fadb2",
            build = new BuildData { heroId = "hero_vanguard", weaponId = "weapon_staff", policy = "balanced", skillIds = new[] { "a", "bc" }, lineTypes = new[] { "x", "y" } },
        };
        Assert.That(FightService.RequestHash(request), Is.EqualTo("6bb5491c9c3a97d6186c29fada18d403579c3c2c65a28dc6c9ee80f2ee05578c"));
    }

    // What the phone does with "busy": it tries again after half a second, one, two - unless it is told to wait longer than eight seconds, which it takes for a no.
    [Test]
    public async Task ABusyServerNamesNoWaitThePhoneWouldNotWait()
    {
        await using TestHost host = await TestHost.Start(configure: b => b.Configuration["Server:StorePatienceMs"] = "300");
        using var holding = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holder = new SqliteStore(host.Database.Path);
        Task held = Task.Run(() => holder.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("holder", "H", At));
            holding.Set();
            release.Wait(TimeSpan.FromSeconds(20));
            return 0;
        }));
        Assert.That(holding.Wait(TimeSpan.FromSeconds(10)), Is.True);
        try
        {
            HttpResponseMessage busy = await host.Client.PostAsync("/v1/accounts", null);
            Assert.That(((int)busy.StatusCode, (await busy.Content.ReadFromJsonAsync<ErrorReply>(Json))!.code), Is.EqualTo((503, ErrorCodes.Busy)));
            Assert.That(busy.Headers.RetryAfter?.Delta ?? TimeSpan.Zero, Is.LessThanOrEqualTo(new PhoneOne.Client.ClientOptions().MaxDelay));
        }
        finally
        {
            release.Set();
            await held;
        }
    }

    // The same for a request past its own time (Limits, WriteTimeoutResponse): a phone whose words come too slowly is told "busy" and asks again.
    [Test]
    public async Task ARequestPastItsTimeNamesNoSuchWaitEither()
    {
        await using TestHost host = await TestHost.Start("Production", b =>
        {
            b.Configuration["Server:LeagueCloser"] = "false";
            b.Configuration["Server:Limits:RequestSeconds"] = "1";
        });
        using var socket = new TcpClient();
        await socket.ConnectAsync(host.Client.BaseAddress!.Host, host.Client.BaseAddress.Port);
        NetworkStream stream = socket.GetStream();
        await stream.WriteAsync("POST /v1/sessions HTTP/1.1\r\nHost: x\r\nContent-Type: application/json\r\nContent-Length: 100\r\n\r\n{"u8.ToArray());
        using var enough = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var answer = new StringBuilder();
        var part = new byte[4096];
        while (!answer.ToString().Contains("\"code\"", StringComparison.Ordinal))
        {
            int read = await stream.ReadAsync(part, enough.Token);
            if (read == 0)
                break;
            answer.Append(Encoding.UTF8.GetString(part, 0, read));
        }
        Assert.That(answer.ToString(), Does.StartWith("HTTP/1.1 503").And.Contain("\"code\":\"busy\""));
        Match wait = Regex.Match(answer.ToString(), @"^Retry-After: (.+?)\r?$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        Assert.That(wait.Success ? int.Parse(wait.Groups[1].Value, CultureInfo.InvariantCulture) : 0, Is.LessThanOrEqualTo(new PhoneOne.Client.ClientOptions().MaxDelay.TotalSeconds));
    }

    // Phones behind one address share it (docs/270). These are what the first phones were let out with: more may be given, less shuts somebody out, and
    // whoever wants less finds this line first.
    [Test]
    public void NoLimitIsTighterThanOnTheFirstDay()
    {
        Limits.Settings s = Limits.Settings.From(new ConfigurationBuilder().Build());
        foreach ((string name, long now, long then) in new (string, long, long)[]
                 {
                     ("PerAddress", s.PerAddress, 300), ("PerToken", s.PerToken, 120), ("AccountsPerAddressPerHour", s.AccountsPerAddressPerHour, 10),
                     ("AccountsPerNetworkPerHour", s.AccountsPerNetworkPerHour, 150), ("SessionsPerAddress", s.SessionsPerAddress, 20),
                     ("RequestSeconds", s.RequestSeconds, 15), ("SaveSeconds", s.SaveSeconds, 240), ("MaxBodyBytes", s.MaxBodyBytes, 1024 * 1024), ("UploadsPerDay", s.UploadsPerDay, 20),
                     ("NamesPerDay", s.NamesPerDay, 3),
                 })
            Assert.That(now, Is.GreaterThanOrEqualTo(then), name);
    }
}
