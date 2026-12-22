using System.Net;
using Cryptforge.Server.Host;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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
        "POST /v1/arena/claims/%2e%2e/collect", "GET /healthz", "POST /v1/account/secret", "DELETE /v1/sessions/all", "DELETE /v1/sessions", "DELETE /v1/account",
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

    // Finding 3 (review): a player's first fight of a week joined that week's group at the league stored before the
    // previous week was closed - weeks closed only on the minute tick or a league read - so fighting at Monday 00:00
    // dodged a demotion (and an honest early fighter lost a promotion).
    [Test]
    public async Task TheFirstFightOfAWeekJoinsAtTheLeagueTheLastWeekEarned()
    {
        await using TestHost host = await LeagueTests.Host();
        List<string> players = LeagueTests.Players(host, 30, "w");
        LeagueTests.PlayADay(host, players);
        host.Clock.Set(new DateTimeOffset(2026, 12, 21, 0, 0, 1, TimeSpan.Zero));
        LeagueTests.PlayADay(host, players);
        host.App.Services.GetRequiredService<LeagueService>().CloseDue();
        IStore store = host.App.Services.GetRequiredService<IStore>();
        var wrong = players.Where(p => store.Read(s => s.FindMember(p, "2026-12-21"))!.League != LeagueTests.Stored(host, p)!.Value.league).ToList();
        Assert.That(wrong, Is.Empty);
    }

    // Finding 4 (review): deleting a player left its id in other players' offers (opponents, fought, offered today),
    // where it stayed until their offer was replaced - and as an unfought card it kept a stuck offer that could not be
    // fought or replaced.
    [Test]
    public async Task ADeletedPlayerLeavesNoOneElsesOffer()
    {
        await using TestHost host = await LeagueTests.Host();
        List<string> ids = LeagueTests.Players(host, 2, "d");
        string gone = ids[0], stays = ids[1];
        IStore store = host.App.Services.GetRequiredService<IStore>();
        store.Write(s =>
        {
            s.SetOffer(new OfferRecord(stays, "o0000000000000001", Tickets.Day(host.Clock.GetUtcNow()), host.Clock.GetUtcNow(),
                new[] { gone, "rival-1", "rival-2" }, new[] { "rival-1" }, new[] { "rival-7", gone, "rival-1", "rival-2" }));
            return s.DeletePlayer(gone);
        });
        OfferRecord after = store.Read(s => s.FindOffer(stays))!;
        Assert.Multiple(() =>
        {
            Assert.That(after.Opponents, Is.EqualTo(new[] { "rival-1", "rival-2" }));
            Assert.That(after.Fought, Is.EqualTo(new[] { "rival-1" }));
            Assert.That(after.OfferedToday, Is.EqualTo(new[] { "rival-7", "rival-1", "rival-2" }));
        });
    }

    // Finding 5 (review): every sign-in left a session row for the life of the account (retention removed only fights
    // and accounts) - a script signing in 20 times a minute added ~28,800 rows a day from one address.
    [Test]
    public async Task RetentionRemovesSpentSessionsButKeepsTheIdleClock()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply first = await AccountTests.SignIn(host.Client, account);
        // A defence, so the account is not an unused one that retention removes after 30 days.
        HttpResponseMessage set = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", first.token,
            new DefenceRequest { build = DefenceTicketTests.Vanguard() }));
        Assert.That(set.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        for (int day = 0; day < 40; day++)
        {
            await AccountTests.SignIn(host.Client, account);
            host.Clock.Advance(TimeSpan.FromDays(1));
        }
        SessionReply live = await AccountTests.SignIn(host.Client, account);
        host.App.Services.GetRequiredService<Retention>().Run();
        long rows = CountSessions(host);
        // Left: the live session, and yesterday's, whose 24 hours end exactly now - nothing older.
        Assert.That(rows, Is.EqualTo(2), "only sessions still usable stay (the newest also dates the last sign-in)");
        HttpResponseMessage me = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account", live.token));
        Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        // The idle clock still counts from that sign-in: 399 days later the account stays, 401 days later it goes.
        host.Clock.Advance(TimeSpan.FromDays(399));
        Assert.That(host.App.Services.GetRequiredService<Retention>().Run().Accounts, Is.EqualTo(0));
        host.Clock.Advance(TimeSpan.FromDays(2));
        Assert.That(host.App.Services.GetRequiredService<Retention>().Run().Accounts, Is.EqualTo(1));
    }

    internal static long CountSessions(TestHost host)
    {
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={host.Database.Path};Pooling=False");
        connection.Open();
        using Microsoft.Data.Sqlite.SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sessions";
        return (long)command.ExecuteScalar()!;
    }

    // Finding 8 (review): linking Play Games replaced an existing link silently, so whoever held a token for a while
    // could link their own Play Games account and sign in as that player for good.
    [Test]
    public async Task ALinkedAccountCannotBeRelinkedToAnotherPlayGamesAccount()
    {
        await using TestHost host = await TestHost.Start("Production", builder => builder.Configuration["Server:FakePlayGames"] = "true");
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        var mine = new PlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "owner" };
        var thief = new PlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "thief" };
        Assert.That((await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/play-games", session.token, AccountTests.Link(account, mine)))).StatusCode,
            Is.EqualTo(HttpStatusCode.OK));
        // Linking the same one again is fine; another one is refused.
        Assert.That((await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/play-games", session.token, AccountTests.Link(account, mine)))).StatusCode,
            Is.EqualTo(HttpStatusCode.OK));
        HttpResponseMessage relink = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/play-games", session.token, AccountTests.Link(account, thief)));
        Assert.That(relink.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        HttpResponseMessage signIn = await host.Client.PostAsync("/v1/sessions/play-games",
            JsonContent.Create(thief, options: new System.Text.Json.JsonSerializerOptions { IncludeFields = true }));
        Assert.That(signIn.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    // Finding 9 (review): the export, "everything the server holds" about the player, left out its league weeks and its
    // reward claims (the hidden rating is a question for a lawyer: Server/PRIVACY.md, question 4).
    [Test]
    public async Task TheExportHoldsTheLeagueWeeksAndTheClaims()
    {
        await using TestHost host = await LeagueTests.Host();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        Assert.That((await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = DefenceTicketTests.Vanguard() }))).StatusCode, Is.EqualTo(HttpStatusCode.OK));
        LeagueTests.PlayADay(host, new[] { account.playerId });
        host.Clock.Advance(TimeSpan.FromHours(15) + TimeSpan.FromDays(6));
        host.App.Services.GetRequiredService<LeagueService>().CloseDue();
        IStore store = host.App.Services.GetRequiredService<IStore>();
        // A claim of its own, whatever the closed week's reward band gave it.
        store.Write(s =>
        {
            s.InsertClaim(new ClaimRecord("c" + new string('0', 31) + "1", account.playerId, "week", "2026-12-07",
                Leagues.Items(new[] { new Leagues.Item("gold", 5) }), host.Clock.GetUtcNow(), null));
            return 0;
        });
        session = await AccountTests.SignIn(host.Client, account);
        HttpResponseMessage response = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account/export", session.token));
        AccountExport export = (await response.Content.ReadFromJsonAsync<AccountExport>(new System.Text.Json.JsonSerializerOptions { IncludeFields = true }))!;
        Assert.That(export.leagueWeeks.Select(w => w.week), Is.EqualTo(new[] { "2026-12-14" }));
        Assert.That(export.leagueWeeks[0].wins + export.leagueWeeks[0].losses + export.leagueWeeks[0].draws, Is.EqualTo(Tickets.PerDay));
        Assert.That(export.claims.Length, Is.EqualTo(store.Read(s => s.ListClaims(account.playerId, uncollectedOnly: false)).Count));
        Assert.That(export.claims, Is.Not.Empty);
    }

    // Finding 10 (review): the season's reward was issued only to the players of its last week's groups, so a player who
    // played weeks 1 to 3 of a season and rested in week 4 got no season frame.
    [Test]
    public async Task EveryoneWhoPlayedInASeasonGetsItsReward()
    {
        await using TestHost host = await LeagueTests.Host();
        List<string> early = LeagueTests.Players(host, 3, "e");
        List<string> late = LeagueTests.Players(host, 3, "l");
        LeagueTests.PlayADay(host, early.Concat(late));
        host.Clock.Set(new DateTimeOffset(2027, 1, 5, 9, 0, 0, TimeSpan.Zero));
        LeagueTests.PlayADay(host, late);
        host.Clock.Set(new DateTimeOffset(2027, 1, 11, 0, 5, 0, TimeSpan.Zero));
        host.App.Services.GetRequiredService<LeagueService>().CloseDue();
        IStore store = host.App.Services.GetRequiredService<IStore>();
        foreach (string id in early.Concat(late))
            Assert.That(store.Read(s => s.ListClaims(id, uncollectedOnly: false)).Count(c => c.Kind == "season"), Is.EqualTo(1), id);
    }

    // T37: a stolen secret or token could not be shut out - there was no "sign out everywhere" and no new secret.
    [Test]
    public async Task ANewSecretShutsOutEveryOldSessionAndTheOldSecret()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply mine = await AccountTests.SignIn(host.Client, account);
        SessionReply thiefs = await AccountTests.SignIn(host.Client, account);

        var options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
        string fresh = new string('a', 64);
        // A token alone cannot do it: the current secret is required.
        HttpResponseMessage guessed = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/secret", thiefs.token,
            new RenewSecretRequest { secret = new string('0', 64), newSecret = new string('b', 64) }));
        Assert.That(guessed.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        HttpResponseMessage rotated = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/secret", mine.token,
            new RenewSecretRequest { secret = account.secret, newSecret = fresh }));
        Assert.That(rotated.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        var renewed = new CreateAccountReply { playerId = account.playerId, secret = fresh };

        foreach (string token in new[] { mine.token, thiefs.token })
        {
            HttpResponseMessage me = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account", token));
            Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
        HttpResponseMessage oldSecret = await host.Client.PostAsJsonAsync("/v1/sessions",
            new SessionRequest { playerId = account.playerId, secret = account.secret }, options);
        Assert.That(oldSecret.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        await AccountTests.SignIn(host.Client, renewed);
    }

    [Test]
    public async Task SigningOutEverywhereEndsEverySession()
    {
        await using TestHost host = await TestHost.Start();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply[] sessions = { await AccountTests.SignIn(host.Client, account), await AccountTests.SignIn(host.Client, account) };
        HttpResponseMessage all = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Delete, "/v1/sessions/all", sessions[0].token));
        Assert.That(all.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        foreach (SessionReply session in sessions)
        {
            HttpResponseMessage me = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/account", session.token));
            Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
        await AccountTests.SignIn(host.Client, account);
    }

    // Review 2, finding 2: a Play Games link made with a stolen token survived a new secret and signing out
    // everywhere, and could never be undone. A new secret now clears the link (the owner links again).
    [Test]
    public async Task ANewSecretAlsoUndoesAPlayGamesLink()
    {
        await using TestHost host = await TestHost.Start("Production", builder => builder.Configuration["Server:FakePlayGames"] = "true");
        var options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply stolen = await AccountTests.SignIn(host.Client, account);
        var thief = new PlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "thief" };
        Assert.That((await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/play-games", stolen.token, AccountTests.Link(account, thief)))).StatusCode,
            Is.EqualTo(HttpStatusCode.OK));

        SessionReply mine = await AccountTests.SignIn(host.Client, account);
        Assert.That((await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/secret", mine.token,
            new RenewSecretRequest { secret = account.secret, newSecret = new string('c', 64) }))).StatusCode, Is.EqualTo(HttpStatusCode.NoContent));

        HttpResponseMessage viaThief = await host.Client.PostAsync("/v1/sessions/play-games", JsonContent.Create(thief, options: options));
        Assert.That(viaThief.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        // The owner can link its own now.
        SessionReply again = await AccountTests.SignIn(host.Client, new CreateAccountReply { playerId = account.playerId, secret = new string('c', 64) });
        Assert.That((await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/account/play-games", again.token,
            new LinkPlayGamesRequest { authCode = FakePlayGamesVerifier.Prefix + "owner", secret = new string('c', 64) }))).StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    // Review 2, finding 4: past the day's bound a refresh kept the current offer even when no one left in it could be
    // fought (a defence the current rules refuse) - the player was stuck until midnight.
    [Test]
    public async Task PastTheBoundAnOfferOfNoOneFightableIsStillReplaced()
    {
        await using TestHost host = await LeagueTests.Host();
        List<string> ids = LeagueTests.Players(host, 2, "u");
        string me = ids[0], broken = ids[1];
        IStore store = host.App.Services.GetRequiredService<IStore>();
        DateTimeOffset now = host.Clock.GetUtcNow();
        BuildData invalid = DefenceTicketTests.Vanguard();
        invalid.heroId = "no_such_hero";
        string today = Tickets.Day(now);
        store.Write(s =>
        {
            s.SetDefence(new DefenceRecord(broken, RankedBuilds.ToJson(invalid), "0", 2, now));
            var offered = Enumerable.Range(0, FightService.MaxOfferedPerDay - 1).Select(i => "rival-" + i).Append(broken).ToArray();
            s.SetOffer(new OfferRecord(me, "o00000000000000aa", today, now, new[] { broken }, Array.Empty<string>(), offered));
            return 0;
        });
        FightService fights = host.App.Services.GetRequiredService<FightService>();
        OfferRecord? refreshed = fights.Offer(me, refresh: true).offer;
        Assert.That(refreshed!.OfferId, Is.Not.EqualTo("o00000000000000aa"));
        Assert.That(refreshed.Opponents, Does.Not.Contain(broken));
        // Without a refresh, too.
        store.Write(s =>
        {
            s.SetOffer(new OfferRecord(me, "o00000000000000bb", today, now, new[] { broken }, Array.Empty<string>(),
                Enumerable.Range(0, FightService.MaxOfferedPerDay - 1).Select(i => "rival-" + i).Append(broken).ToArray()));
            return 0;
        });
        Assert.That(fights.Offer(me, refresh: false).offer!.OfferId, Is.Not.EqualTo("o00000000000000bb"));
    }

    // Review 2, finding 6: weeks before the epoch count as season 1, but its reward looked only from the epoch's week.
    [Test]
    public async Task APlayerOfTheWeekBeforeTheEpochGetsSeasonOnesReward()
    {
        await using TestHost host = await LeagueTests.Host();
        host.Clock.Set(new DateTimeOffset(2026, 12, 8, 9, 0, 0, TimeSpan.Zero));
        List<string> before = LeagueTests.Players(host, 2, "b");
        LeagueTests.PlayADay(host, before);
        host.Clock.Set(new DateTimeOffset(2027, 1, 5, 9, 0, 0, TimeSpan.Zero));
        List<string> last = LeagueTests.Players(host, 2, "z");
        LeagueTests.PlayADay(host, last);
        host.Clock.Set(new DateTimeOffset(2027, 1, 11, 0, 5, 0, TimeSpan.Zero));
        host.App.Services.GetRequiredService<LeagueService>().CloseDue();
        IStore store = host.App.Services.GetRequiredService<IStore>();
        foreach (string id in before.Concat(last))
            Assert.That(store.Read(s => s.ListClaims(id, uncollectedOnly: false)).Count(c => c.Kind == "season"), Is.EqualTo(1), id);
    }
}
