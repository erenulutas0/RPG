using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cryptforge.Server.Contracts;
using Cryptforge.Server.Host;
using Cryptforge.Server.Rules;
using Microsoft.Extensions.DependencyInjection;
using Cryptforge.Server.Host.Storage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Leagues, seasons and the rewards ledger through the host, on a fake clock (docs/73 task 10).
public sealed class LeagueTests
{
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    internal static Task<TestHost> Host() =>
        TestHost.Start("Production", builder => builder.Configuration["Server:LeagueCloser"] = "false");

    // Players made through the store, each with a defence (and so a rating).
    internal static List<string> Players(TestHost host, int count, string prefix = "p")
    {
        IStore store = host.App.Services.GetRequiredService<IStore>();
        List<string> ids = Enumerable.Range(0, count).Select(i => "p" + (prefix + i).PadLeft(32, '0')).ToList();
        store.Write(s =>
        {
            foreach ((string id, int i) in ids.Select((id, i) => (id, i)))
            {
                s.InsertPlayer(new PlayerRecord(id, "Player " + prefix + i, host.Clock.GetUtcNow()));
                BuildData build = i % 2 == 0 ? DefenceTicketTests.Vanguard() : DefenceTicketTests.Ilya();
                s.SetDefence(new DefenceRecord(id, RankedBuilds.ToJson(build), "0", 2, host.Clock.GetUtcNow()));
            }
            return 0;
        });
        return ids;
    }

    private static int _key;

    // Five fights for each player against its offered opponents, through the fight service.
    internal static void PlayADay(TestHost host, IEnumerable<string> players)
    {
        FightService fights = host.App.Services.GetRequiredService<FightService>();
        foreach (string id in players)
        {
            for (int t = 0; t < Tickets.PerDay; t++)
            {
                OfferRecord offer = fights.Offer(id, refresh: false).offer!;
                string opponent = offer.Opponents.Except(offer.Fought).First();
                FightService.Outcome outcome = fights.Fight(id, new FightRequest
                {
                    offerId = offer.OfferId, opponentId = opponent, build = DefenceTicketTests.Vanguard(),
                    rulesVersion = CoreIdentity.RulesVersion, rulesHash = CoreIdentity.Hex(CoreIdentity.RulesHash),
                }, "k" + Interlocked.Increment(ref _key));
                Assert.That(outcome.Reply, Is.Not.Null, outcome.Message);
            }
        }
    }

    internal static (int league, int season)? Stored(TestHost host, string id) =>
        host.App.Services.GetRequiredService<IStore>().Read(s => s.FindLeague(id));

    private static int LeagueNow(TestHost host, string id) =>
        host.App.Services.GetRequiredService<IStore>().Read(s => LeagueService.LeagueFor(s, id, Leagues.WeekStart(host.Clock.GetUtcNow())));

    [Test]
    public async Task ASeasonRunsEndToEnd()
    {
        await using TestHost host = await Host();
        LeagueService leagues = host.App.Services.GetRequiredService<LeagueService>();
        IStore store = host.App.Services.GetRequiredService<IStore>();
        List<string> players = Players(host, 30);
        Assert.That(Leagues.SeasonOf(Leagues.WeekStart(host.Clock.GetUtcNow())), Is.EqualTo(1));

        for (int week = 1; week <= Leagues.WeeksPerSeason; week++)
        {
            // Three days of five fights, then the rest of the week.
            for (int day = 0; day < 3; day++)
            {
                PlayADay(host, players);
                host.Clock.Advance(TimeSpan.FromDays(1));
            }
            string weekKey = Leagues.WeekKey(Leagues.WeekStart(host.Clock.GetUtcNow()));
            host.Clock.Advance(TimeSpan.FromDays(4));
            Assert.That(leagues.CloseDue(), Is.EqualTo(1), $"week {week} closes once");
            Assert.That(leagues.CloseDue(), Is.EqualTo(0));
            if (week == 1)
            {
                // The 30 players' group (league 0, no rivals at 30 entries) sends up the top fifth's players with at least
                // MinPointsToRise points (docs/73 section 5, T35).
                string group = store.Read(s => s.FindMember(players[0], weekKey))!.GroupId;
                IReadOnlyList<Leagues.Entry> table = store.Read(s => LeagueService.Table(group, s.GroupMembers(group), 1000));
                int rising = table.Take(Leagues.MoveCount(table.Count)).Count(e => e.Points >= Leagues.MinPointsToRise);
                int[] first = players.Select(id => Stored(host, id)!.Value.league).ToArray();
                Assert.That(rising, Is.GreaterThan(0), "three days of fights carry someone past ten points");
                Assert.That((first.Count(l => l == 1), first.Count(l => l == 0)), Is.EqualTo((rising, 30 - rising)));
            }
        }

        // Every claim stayed inside docs/55's bounds.
        int[] leaguesNow = players.Select(id => Stored(host, id)!.Value.league).ToArray();
        Assert.That(leaguesNow.Max(), Is.GreaterThanOrEqualTo(1));
        Assert.That(leaguesNow.Min(), Is.EqualTo(0));
        List<ClaimRecord> claims = players.SelectMany(id => store.Read(s => s.ListClaims(id, uncollectedOnly: false))).ToList();
        Assert.That(claims.Where(c => c.Kind == "week").Select(c => c.Period).Distinct().Count(), Is.EqualTo(4));
        Assert.That(claims.Count(c => c.Kind == "season"), Is.EqualTo(30), "every player active in the last week gets the season's frame");
        foreach (ClaimRecord claim in claims.Where(c => c.Kind == "week"))
        {
            IReadOnlyList<Leagues.Item> items = Leagues.ParseItems(claim.Items);
            Assert.That(items.Where(i => i.Id == Leagues.ForgeSeal).Sum(i => i.Count), Is.LessThanOrEqualTo(2));
            Assert.That(items.Where(i => i.Id == Leagues.EfsunScroll).Sum(i => i.Count), Is.LessThanOrEqualTo(3));
        }
        string top = players[Array.IndexOf(leaguesNow, leaguesNow.Max())];
        Assert.That(claims.Single(c => c.PlayerId == top && c.Kind == "season").Items, Is.EqualTo($"frame_s1_league_{leaguesNow.Max()}:1"));

        // Season 2: the soft reset reads every league one lower.
        Assert.That(Leagues.SeasonOf(Leagues.WeekStart(host.Clock.GetUtcNow())), Is.EqualTo(2));
        Assert.That(LeagueNow(host, top), Is.EqualTo(leaguesNow.Max() - 1));
    }

    // Nobody calls the server for six weeks: the first request after closes the one week that had play, exactly once,
    // and the player's league already reads the new season's reset.
    [Test]
    public async Task AWeekTurnsEvenWhenTheServerWasOff()
    {
        await using TestHost host = await Host();
        List<string> players = Players(host, 12);
        PlayADay(host, players);
        // One player well ahead (rivals now aim for 4-40 points each), so the week has a sure promotion to read below.
        host.App.Services.GetRequiredService<IStore>().Write(s =>
        {
            s.AddResult(players[0], "2026-12-14", 60, 30, 0, 0);
            return 0;
        });
        host.Clock.Advance(TimeSpan.FromDays(42));
        CreateAccountReply viewer = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, viewer);
        HttpResponseMessage response = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/league", session.token));
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        LeagueReply page = (await response.Content.ReadFromJsonAsync<LeagueReply>(Json))!;
        Assert.That((page.seasonId, page.weekOfSeason), Is.EqualTo((2, 3)));
        IStore store = host.App.Services.GetRequiredService<IStore>();
        Assert.That(store.Read(s => s.IsWeekClosed("2026-12-14")), Is.True);
        Assert.That(host.App.Services.GetRequiredService<LeagueService>().CloseDue(), Is.EqualTo(0), "nothing closes twice");
        string promoted = players.First(id => Stored(host, id)!.Value.league == 1);
        Assert.That(LeagueNow(host, promoted), Is.EqualTo(0), "season 1's league 1 reads 0 in season 2");
        // Each player has at most one claim for the closed week (whether it has one depends on its rank's reward band).
        foreach (string id in players)
            Assert.That(store.Read(s => s.ListClaims(id, uncollectedOnly: false)).Count(c => c.Kind == "week"), Is.LessThanOrEqualTo(1));
    }

    // A claim pays once: collected one or many times, in a row or at once, it is marked once and answers the same.
    [Test]
    public async Task AClaimPaysOnceWhateverIsRetried()
    {
        await using TestHost host = await Host();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        IStore store = host.App.Services.GetRequiredService<IStore>();
        store.Write(s =>
        {
            s.InsertClaim(new ClaimRecord("c-week", account.playerId, "week", "2026-12-14", "forge_seal:1,efsun_scroll:2", host.Clock.GetUtcNow(), null));
            // The same period twice is one claim.
            s.InsertClaim(new ClaimRecord("c-again", account.playerId, "week", "2026-12-14", "forge_seal:9", host.Clock.GetUtcNow(), null));
            return 0;
        });
        HttpResponseMessage list = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/claims", session.token));
        ClaimsReply open = (await list.Content.ReadFromJsonAsync<ClaimsReply>(Json))!;
        Assert.That(open.claims.Single().items.Select(i => (i.id, i.count)), Is.EqualTo(new[] { ("forge_seal", 1), ("efsun_scroll", 2) }));

        HttpResponseMessage[] collects = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
            host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/arena/claims/c-week/collect", session.token))));
        DateTimeOffset? first = store.Read(s => s.FindClaim(account.playerId, "c-week"))!.CollectedAt;
        host.Clock.Advance(TimeSpan.FromMinutes(5));
        HttpResponseMessage later = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/arena/claims/c-week/collect", session.token));
        foreach (HttpResponseMessage r in collects.Append(later))
        {
            ClaimView view = (await r.Content.ReadFromJsonAsync<ClaimView>(Json))!;
            Assert.That((view.claimId, view.collected, view.items.Length), Is.EqualTo(("c-week", true, 2)));
        }
        Assert.That(store.Read(s => s.FindClaim(account.playerId, "c-week"))!.CollectedAt, Is.EqualTo(first), "marked once");
        ClaimsReply after = (await (await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/claims", session.token)))
            .Content.ReadFromJsonAsync<ClaimsReply>(Json))!;
        Assert.That(after.claims, Is.Empty);

        CreateAccountReply other = await AccountTests.CreateAccount(host.Client);
        SessionReply otherSession = await AccountTests.SignIn(host.Client, other);
        HttpResponseMessage stolen = await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Post, "/v1/arena/claims/c-week/collect", otherSession.token));
        Assert.That(stolen.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), "a claim is its player's alone");
    }

    // Sixty players active in one league and week: a group of fifty and a group of ten, the small one filled with rivals.
    [Test]
    public async Task GroupsHoldFiftyAndSmallOnesAreFilled()
    {
        await using TestHost host = await Host();
        List<string> players = Players(host, 60);
        PlayADay(host, players);
        IStore store = host.App.Services.GetRequiredService<IStore>();
        IReadOnlyList<(string groupId, int league)> groups = store.Read(s => s.Groups("2026-12-14"));
        Assert.That(groups, Has.Count.EqualTo(2));
        int[] sizes = groups.Select(g => store.Read(s => s.GroupMembers(g.groupId)).Count).ToArray();
        Assert.That(sizes, Is.EqualTo(new[] { 50, 10 }));
        IReadOnlyList<Leagues.Entry> small = store.Read(s => LeagueService.Table(groups[1].groupId, s.GroupMembers(groups[1].groupId), 1000));
        Assert.That((small.Count, small.Count(e => e.IsRival)), Is.EqualTo((20, 10)));
    }

    [Test]
    public async Task TheLeaguePageShowsTheGroupWithRivalsMarked()
    {
        await using TestHost host = await Host();
        CreateAccountReply account = await AccountTests.CreateAccount(host.Client);
        SessionReply session = await AccountTests.SignIn(host.Client, account);
        LeagueReply before = (await (await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/league", session.token)))
            .Content.ReadFromJsonAsync<LeagueReply>(Json))!;
        Assert.That((before.league, before.standings.Length, before.weekEndsAt), Is.EqualTo(("league_0", 0, "2026-12-21T00:00:00Z")));
        await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Put, "/v1/arena/defence", session.token,
            new DefenceRequest { build = DefenceTicketTests.Vanguard() }));
        PlayADay(host, new[] { account.playerId });
        LeagueReply page = (await (await host.Client.SendAsync(AccountTests.Authorized(HttpMethod.Get, "/v1/arena/league", session.token)))
            .Content.ReadFromJsonAsync<LeagueReply>(Json))!;
        Assert.That(page.standings, Has.Length.EqualTo(Leagues.FillTo));
        StandingRow me = page.standings.Single(r => r.isMe);
        Assert.That((me.displayName, me.wins + me.losses <= Tickets.PerDay), Is.EqualTo((account.displayName, true)));
        Assert.That(page.standings.Count(r => r.isRival), Is.EqualTo(Leagues.FillTo - 1));
        Assert.That(page.standings.Where(r => r.isRival).Select(r => r.displayName), Has.All.Not.Empty);
        Assert.That(page.moveCount, Is.EqualTo(4));
    }

    // docs/73 section 5, T34: a win against a generated rival pays 1, a draw nothing; against a player 2 and 1.
    [Test]
    public async Task ARivalPaysLessThanAPlayer()
    {
        await using TestHost host = await Host();
        List<string> players = Players(host, 3, "r");
        IStore store = host.App.Services.GetRequiredService<IStore>();
        DateTimeOffset now = host.Clock.GetUtcNow();
        string week = Leagues.WeekKey(Leagues.WeekStart(now));
        store.Write(s =>
        {
            LeagueService.Record(s, players[0], null, 0, now);
            LeagueService.Record(s, players[1], null, -1, now);
            LeagueService.Record(s, players[2], players[0], 0, now);
            LeagueService.Record(s, players[2], players[1], -1, now);
            return 0;
        });
        Assert.That(store.Read(s => s.FindMember(players[0], week))!.Points, Is.EqualTo(Leagues.RivalWin));
        Assert.That(store.Read(s => s.FindMember(players[1], week))!.Points, Is.EqualTo(Leagues.RivalDraw));
        Assert.That(store.Read(s => s.FindMember(players[2], week))!.Points, Is.EqualTo(Leagues.AttackWin + Leagues.AttackDraw));
    }

    // The promise of the start (task 16): ended weeks are closed before the first request, so a backlog after a night off is not a
    // fight's to close. .NET 9 ran a job's first turn inside the host's start; .NET 10 runs it beside it, and only a slow store shows it.
    [Test]
    public async Task EndedWeeksAreClosedBeforeTheServerTakesARequest()
    {
        using var db = new TempDatabase();
        var clock = new FakeClock(new DateTimeOffset(2026, 12, 14, 9, 30, 0, TimeSpan.Zero));
        string week = Leagues.WeekKey(Leagues.WeekStart(clock.GetUtcNow()));
        SqliteStore seeded = SqliteStore.OpenAndMigrate(db.Path);
        seeded.Write(s =>
        {
            s.InsertPlayer(new PlayerRecord("p1", "One", clock.GetUtcNow()));
            return s.JoinGroup("p1", week, 0, Leagues.GroupSize);
        });
        clock.Advance(TimeSpan.FromDays(9));
        await using WebApplication app = ServerApp.Build(Array.Empty<string>(), b =>
        {
            b.WebHost.UseUrls("http://127.0.0.1:0");
            b.Configuration["Server:Database"] = db.Path;
            b.Configuration["Server:RetentionJob"] = "false";
            b.Services.AddSingleton<TimeProvider>(clock);
            b.Services.AddSingleton<IStore>(new SleepyStore(seeded));
        });
        await app.StartAsync();
        Assert.That(seeded.Read(s => s.IsWeekClosed(week)), Is.True);
        await app.StopAsync();
    }

    // Each look takes a while, as on a cold disk.
    private sealed class SleepyStore(IStore inner) : IStore
    {
        public T Read<T>(Func<IStoreSession, T> work)
        {
            Thread.Sleep(700);
            return inner.Read(work);
        }

        public T Write<T>(Func<IStoreSession, T> work) => inner.Write(work);
        public Task<T> WriteAsync<T>(Func<IStoreSession, T> work, CancellationToken cancellation) => inner.WriteAsync(work, cancellation);
    }
}
