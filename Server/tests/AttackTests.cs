using System.Net;
using Cryptforge.Server.Host;
using System.Net.Http.Headers;
using System.Text;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Task 16 (docs/73): the server attacked by its own author. Each finding has a test here that failed before its fix.
public sealed class AttackTests
{
    private static readonly string[] Routes =
    {
        "POST /v1/handshake", "POST /v1/accounts", "POST /v1/sessions", "POST /v1/sessions/play-games",
        "GET /v1/account", "POST /v1/account/name", "POST /v1/account/play-games", "GET /v1/account/export",
        "GET /v1/save", "PUT /v1/save", "GET /v1/save/history", "GET /v1/save/1", "GET /v1/save/-1", "GET /v1/save/99999999999999999999",
        "GET /v1/arena/defence", "PUT /v1/arena/defence", "GET /v1/arena/tickets", "GET /v1/arena/opponents",
        "POST /v1/arena/opponents/refresh", "POST /v1/arena/fights", "GET /v1/arena/fights", "GET /v1/arena/fights/x",
        "GET /v1/arena/fights/%00", "GET /v1/arena/league", "GET /v1/arena/claims", "POST /v1/arena/claims/x/collect",
        "POST /v1/arena/claims/%2e%2e/collect", "GET /healthz", "DELETE /v1/sessions", "DELETE /v1/account",
    };

    private static readonly string[] Bodies =
    {
        "", "null", "{}", "[]", "\"x\"", "1e999", "{\"build\":null}", "{\"build\":{\"lines\":null,\"skills\":[null]}}",
        "{\"playerId\":null,\"secret\":null}", "{\"offerId\":1,\"opponentId\":[],\"build\":7}",
        "{\"rulesVersion\":99999999999999999999}", "{\"data\":\"not base64!\",\"baseRevision\":-5}",
        "{\"build\":{\"heroId\":\"" + new string('h', 100_000) + "\"}}", new string('[', 5000) + new string(']', 5000),
        "{\"a\":" + new string('{', 2000) + new string('}', 2000) + "}", "\uFEFF{}", "{\"x\":\"\\uD800\"}",
    };

    [Test]
    public async Task NoMalformedRequestGetsA500()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        var failures = new List<string>();
        foreach (string route in Routes)
        {
            string[] parts = route.Split(' ');
            foreach (string body in Bodies)
            {
                foreach (string? token in new[] { session.token, null, "garbage", new string('f', 64) })
                {
                    foreach (string type in new[] { "application/json", "text/plain" })
                    {
                        using var request = new HttpRequestMessage(new HttpMethod(parts[0]), parts[1]);
                        if (token is not null)
                            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                        if (parts[0] != "GET")
                            request.Content = new StringContent(body, Encoding.UTF8, type);
                        request.Headers.TryAddWithoutValidation("Idempotency-Key", body.Length < 64 ? "k" + body.Length : "");
                        using HttpResponseMessage response = await host.Client.SendAsync(request);
                        if ((int)response.StatusCode >= 500)
                            failures.Add($"{route} [{body[..Math.Min(40, body.Length)]}] token={(token == session.token ? "ok" : token ?? "none")[..Math.Min(8, (token ?? "none").Length)]} {type}: {(int)response.StatusCode}");
                    }
                }
                if (route == "DELETE /v1/account")
                    break;
            }
        }
        Assert.That(failures, Is.Empty);
    }

    // Finding 1: the per-address limits keyed IPv6 callers by the whole address, and a single machine usually holds a
    // whole /64 - it could rotate addresses and create accounts (T3) or flood (T13) without limit. A dual-stack socket
    // also gave one IPv4 caller a second key as an IPv4-mapped IPv6 address.
    [Test]
    public void OneIPv6NetworkIsOneCallerToTheLimits()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Limits.AddressKey(IPAddress.Parse("2001:db8:1:2::1")), Is.EqualTo(Limits.AddressKey(IPAddress.Parse("2001:db8:1:2:ffff:abcd:1234:9"))));
            Assert.That(Limits.AddressKey(IPAddress.Parse("2001:db8:1:2::1")), Is.Not.EqualTo(Limits.AddressKey(IPAddress.Parse("2001:db8:1:3::1"))));
            Assert.That(Limits.AddressKey(IPAddress.Parse("::ffff:203.0.113.7")), Is.EqualTo(Limits.AddressKey(IPAddress.Parse("203.0.113.7"))));
            Assert.That(Limits.AddressKey(IPAddress.Parse("203.0.113.7")), Is.Not.EqualTo(Limits.AddressKey(IPAddress.Parse("203.0.113.8"))));
            Assert.That(Limits.AddressKey(null), Is.EqualTo("unknown"));
        });
    }

    // Finding 2: the free refresh had no daily bound and each one appended its three foes to the stored "offered today"
    // list, rewriting the whole row. At the per-token limit (120 a minute) one player could grow that row to ~18 MB by
    // the end of a day and rewrite it on every request, holding the single writer for everyone.
    [Test]
    public async Task RefreshingAllDayKeepsTheOfferRowSmall()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        HttpResponseMessage set = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = DefenceTicketTests.Vanguard() }));
        Assert.That(set.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        for (int i = 0; i < 300; i++)
            await FightTests.Offer(host, session.token, refresh: true);
        IStore store = host.App.Services.GetRequiredService<IStore>();
        OfferRecord offer = store.Read(s => s.FindOffer(account.playerId))!;
        Assert.That(offer.OfferedToday.Count, Is.LessThanOrEqualTo(FightService.MaxOfferedPerDay));
        // Past the bound a refresh answers with the current offer and writes nothing.
        OpponentsReply again = await FightTests.Offer(host, session.token, refresh: true);
        Assert.That(again.offerId, Is.EqualTo(offer.OfferId));
        // The next UTC day starts afresh (15 hours: past midnight, inside the token's 24).
        host.Clock.Advance(TimeSpan.FromHours(15));
        Assert.That((await FightTests.Offer(host, session.token, refresh: true)).offerId, Is.Not.EqualTo(offer.OfferId));
    }
}
