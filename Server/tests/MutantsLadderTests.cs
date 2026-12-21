using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// Rules of the rating, the leagues, the offers and the abuse report that the mutants of docs/73 task 67 showed no test held.
public sealed class MutantsLadderTests
{
    private const double Scale = 173.7178;

    // Steps 3 to 8 of Glickman's paper for one game, the volatility found by halving instead of the server's Illinois
    // steps: what the rating must be, reckoned another way.
    private static Glicko ByHalving(Glicko player, Glicko foe, double score)
    {
        double mu = (player.Rating - 1500) / Scale, phi = player.Deviation / Scale;
        double muJ = (foe.Rating - 1500) / Scale, phiJ = foe.Deviation / Scale;
        double g = 1 / Math.Sqrt(1 + 3 * phiJ * phiJ / (Math.PI * Math.PI));
        double e = 1 / (1 + Math.Exp(-g * (mu - muJ)));
        double v = 1 / (g * g * e * (1 - e));
        double delta = v * g * (score - e);
        double start = Math.Log(player.Volatility * player.Volatility);
        double Slope(double x) =>
            Math.Exp(x) * (delta * delta - phi * phi - v - Math.Exp(x)) / (2 * Math.Pow(phi * phi + v + Math.Exp(x), 2)) -
            (x - start) / (Glicko.Tau * Glicko.Tau);
        // The root next to the volatility before the fight: up from it when the fight was a surprise, down when it was not.
        double step = Slope(start) > 0 ? 0.01 : -0.01, end = start + step;
        while (Slope(end) > 0 == step > 0)
            end += step;
        double low = Math.Min(end, end - step), high = Math.Max(end, end - step);
        for (int i = 0; i < 200; i++)
        {
            double middle = (low + high) / 2;
            if (Slope(middle) > 0)
                low = middle;
            else
                high = middle;
        }
        double sigma = Math.Exp(low / 2);
        double phiNew = 1 / Math.Sqrt(1 / (phi * phi + sigma * sigma) + 1 / v);
        return new Glicko((mu + phiNew * phiNew * g * (score - e)) * Scale + 1500, Math.Min(350, phiNew * Scale), sigma);
    }

    // Expected results and upsets, sure players and new ones, calm and restless: the paper's equation each time. A sure
    // player's great upset raises the volatility (delta squared past phi squared plus v), the solver's other start.
    [Test]
    public void EveryFightMovesTheRatingAsThePapersEquationSays()
    {
        int upsets = 0;
        foreach (double rating in new[] { 900.0, 1400, 1500, 2100 })
        foreach (double deviation in new[] { 30.0, 110, 350 })
        foreach (double volatility in new[] { 0.03, 0.06, 0.2, 1.2 })
        foreach (Glicko foe in new[] { new Glicko(1500, 350, 0.06), new Glicko(1450, 30, 0.06), new Glicko(2300, 60, 0.06) })
        foreach (double score in new[] { 0, 0.5, 1 })
        {
            var player = new Glicko(rating, deviation, volatility);
            Glicko expected = ByHalving(player, foe, score), after = player.After(foe, score);
            string fight = $"{player} against {foe}: {score}";
            Assert.That(after.Rating, Is.EqualTo(expected.Rating).Within(1e-3), fight);
            Assert.That(after.Deviation, Is.EqualTo(expected.Deviation).Within(1e-3), fight);
            Assert.That(after.Volatility, Is.EqualTo(expected.Volatility).Within(1e-5), fight);
            upsets += after.Volatility > volatility ? 1 : 0;
        }
        Assert.That(upsets, Is.GreaterThan(5), "the volatility rises too");
    }

    [Test]
    public void AnIdleDayIsAPeriodWithoutGames()
    {
        var player = new Glicko(1600, 60, 0.06);
        Glicko day = player.After(Array.Empty<(Glicko, double)>());
        // The paper's step 6: 60 on the Glicko scale is 0.345388, and sqrt(0.345388^2 + 0.06^2) is 0.350561.
        Assert.That(day.Deviation, Is.EqualTo(0.350561 * Scale).Within(1e-3));
        Assert.That(player.Idle(1), Is.EqualTo(day));
        Glicko week = player;
        for (int i = 0; i < 7; i++)
            week = week.After(Array.Empty<(Glicko, double)>());
        Assert.That(player.Idle(7).Deviation, Is.EqualTo(week.Deviation).Within(1e-9), "seven days are seven periods");
        Assert.That(player.Idle(7).Rating, Is.EqualTo(1600));
        Assert.That(new Glicko(1500, 350, 0.06).After(Array.Empty<(Glicko, double)>()).Deviation, Is.EqualTo(350),
            "never past a new player's");
    }

    // E of the paper's worked example: 1500 against 1400/30, 1550/100 and 1700/300 is 0.639, 0.432 and 0.303.
    [Test]
    public void TheExpectedScoreIsThePapers()
    {
        var player = new Glicko(1500, 200, 0.06);
        Assert.That(player.Expected(new Glicko(1400, 30, 0.06)), Is.EqualTo(0.639).Within(0.0005));
        Assert.That(player.Expected(new Glicko(1550, 100, 0.06)), Is.EqualTo(0.432).Within(0.0005));
        Assert.That(player.Expected(new Glicko(1700, 300, 0.06)), Is.EqualTo(0.303).Within(0.0005));
    }

    // docs/55 section 3.5 and docs/73 section 5 (T34, T35), as written there.
    [Test]
    public void TheLeaguesNumbersAreTheDocuments()
    {
        Assert.That(new[] { Leagues.Count, Leagues.GroupSize, Leagues.FillTo, Leagues.WeeksPerSeason, Leagues.MovePercent },
            Is.EqualTo(new[] { 5, 50, 20, 4, 20 }));
        Assert.That(new[] { Leagues.AttackWin, Leagues.AttackDraw, Leagues.DefenceWin, Leagues.RivalWin, Leagues.RivalDraw },
            Is.EqualTo(new[] { 2, 1, 1, 1, 0 }));
        Assert.That(new[] { Leagues.RivalTargetMin, Leagues.RivalTargetMax, Leagues.MinPointsToRise }, Is.EqualTo(new[] { 4, 40, 10 }));
        Assert.That(Leagues.Epoch, Is.EqualTo(new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero)));
        Assert.That(Leagues.Epoch.DayOfWeek, Is.EqualTo(DayOfWeek.Monday));
        Assert.That(new[] { Matchmaking.OfferSize, Matchmaking.Pool }, Is.EqualTo(new[] { 3, 12 }));
        Assert.That(new[] { AbuseSignals.RepeatPair, AbuseSignals.OneWay, AbuseSignals.FeederLosses }, Is.EqualTo(new[] { 6, 5, 8 }));
    }

    [Test]
    public void AWeekBeforeTheEpochIsTheFirstSeasonsFirst()
    {
        DateTimeOffset before = Leagues.Epoch.AddDays(-7);
        Assert.That(Leagues.WeekNumber(before), Is.EqualTo(-1));
        Assert.That((Leagues.SeasonOf(before), Leagues.WeekOfSeason(before), Leagues.EndsSeason(before)), Is.EqualTo((1, 1, false)));
        Assert.That(Leagues.WeekNumber(Leagues.Epoch.AddDays(21)), Is.EqualTo(3));
    }

    [Test]
    public void TheWeeksShareGoesFromNoneToAThousand()
    {
        DateTimeOffset monday = Leagues.Epoch;
        Assert.That(Leagues.WeekShare(monday, monday.AddHours(-1)), Is.EqualTo(0), "not begun");
        Assert.That(Leagues.WeekShare(monday, monday), Is.EqualTo(0));
        Assert.That(Leagues.WeekShare(monday, monday.AddHours(84)), Is.EqualTo(500), "Thursday noon");
        Assert.That(Leagues.WeekShare(monday, monday.AddDays(7).AddTicks(-1)), Is.EqualTo(999));
        Assert.That(Leagues.WeekShare(monday, monday.AddDays(7)), Is.EqualTo(1000));
        Assert.That(Leagues.WeekShare(monday, monday.AddDays(30)), Is.EqualTo(1000), "a week closed late is a whole week");
    }

    [Test]
    public void TheTableGoesByPointsThenWinsThenFewerLossesThenId()
    {
        var players = new List<Leagues.Entry>
        {
            new("f", false, 9, 9, 0), new("e", false, 10, 4, 0), new("d", false, 10, 5, 2),
            new("c", false, 10, 5, 1), new("a", false, 10, 5, 1), new("b", false, 11, 0, 9),
        };
        Assert.That(Leagues.Standings("order", players, 0).Where(e => !e.IsRival).Select(e => e.Id),
            Is.EqualTo(new[] { "b", "a", "c", "d", "e", "f" }));
    }

    // A closed week's table is reckoned again from the group's id: the rivals drawn for an id may never change.
    [Test]
    public void AGroupsRivalsArePinned()
    {
        IReadOnlyList<Leagues.Entry> table = Leagues.Standings("pinned", Array.Empty<Leagues.Entry>(), 1000);
        Assert.That(string.Join(" ", table.Take(5).Select(e => $"{e.Id}:{e.Points}/{e.Wins}/{e.Losses}")), Is.EqualTo("rival-801#14:39/19/0 rival-43#16:35/17/0 rival-50#9:33/16/0 rival-704#1:32/16/0 rival-916#18:32/16/0"));
        var targets = Enumerable.Range(0, 100)
            .SelectMany(g => Leagues.Standings("span" + g, Array.Empty<Leagues.Entry>(), 1000)).Select(e => e.Points).ToList();
        Assert.That((targets.Min(), targets.Max()), Is.EqualTo((4, 40)), "the whole span, both ends");
        Assert.That(Leagues.Standings("pinned", Array.Empty<Leagues.Entry>(), 1500), Is.EqualTo(table), "a share past the week is the week");
        Assert.That(Leagues.Standings("pinned", Array.Empty<Leagues.Entry>(), -5).Select(e => e.Points), Has.All.Zero);
    }

    [Test]
    public void AFifthOfTheTableMovesAtLeastOne()
    {
        Assert.That(new[] { 1, 4, 9, 10, 20, 24, 25, 50 }.Select(Leagues.MoveCount), Is.EqualTo(new[] { 1, 1, 1, 2, 4, 4, 5, 10 }));
        // One place inside the fifth goes, one place past it stays: at the top and at the bottom.
        var table = Enumerable.Range(0, 20).Select(i => new Leagues.Entry("p" + i, false, 40 - i, 0, 0)).ToList();
        IReadOnlyDictionary<string, int> next = Leagues.NextLeagues(table, 2);
        Assert.That(new[] { "p0", "p3", "p4", "p15", "p16", "p19" }.Select(id => next[id]), Is.EqualTo(new[] { 3, 3, 2, 2, 1, 1 }));
    }

    // The week's reward for every league and band of places: first to third, fourth to tenth, the rest.
    [Test]
    public void TheWeeksRewardsAreTheTable()
    {
        string[][] table =
        {
            new[] { "efsun_scroll:1", "", "" },
            new[] { "forge_seal:1,efsun_scroll:2", "efsun_scroll:1", "" },
            new[] { "forge_seal:1,efsun_scroll:3", "efsun_scroll:2", "efsun_scroll:1" },
            new[] { "forge_seal:2,efsun_scroll:3", "forge_seal:1,efsun_scroll:2", "efsun_scroll:1" },
            new[] { "forge_seal:2,efsun_scroll:3", "forge_seal:1,efsun_scroll:2", "efsun_scroll:1" },
        };
        int[][] places = { new[] { 0, 2 }, new[] { 3, 9 }, new[] { 10, 49 } };
        for (int league = 0; league < table.Length; league++)
            for (int band = 0; band < 3; band++)
                foreach (int rank in places[band])
                    Assert.That(Leagues.Items(Leagues.WeekReward(league, rank, 1)), Is.EqualTo(table[league][band]), $"league {league}, place {rank + 1}");
        Assert.That(Leagues.ParseItems(""), Is.Empty);
        Assert.That(Leagues.SeasonReward(1, 0).Single(), Is.EqualTo(new Leagues.Item("frame_s1_league_0", 1)), "one frame");
    }

    // The offer is drawn from the twelve nearest, the nearest first, each drawn once.
    [Test]
    public void AnOfferIsDrawnFromTheTwelveNearestLessWhatIsDrawn()
    {
        var nearby = Enumerable.Range(0, 30).Select(i => new Matchmaking.Candidate("p" + i.ToString("00"), 1500 + 10 * i)).Reverse().ToList();
        var asked = new List<int>();
        IReadOnlyList<string> last = Matchmaking.Offer(1500, nearby, new HashSet<string>(), n => { asked.Add(n); return n - 1; }, 1000);
        Assert.That(asked, Is.EqualTo(new[] { 12, 11, 10 }));
        Assert.That(last, Is.EqualTo(new[] { "p11", "p10", "p09" }));
        Assert.That(Matchmaking.Offer(1500, nearby, new HashSet<string>(), _ => 0, 1000), Is.EqualTo(new[] { "p00", "p01", "p02" }));
        // The same distance below and above: by id, so the store's order never shows.
        var even = new[] { new Matchmaking.Candidate("b", 1490), new Matchmaking.Candidate("a", 1510) };
        Assert.That(Matchmaking.Offer(1500, even, new HashSet<string>(), _ => 0, 1000).Take(2), Is.EqualTo(new[] { "a", "b" }));
    }

    [Test]
    public void ARivalIsDrawnAgainUntilItIsNewAndTheOfferEndsWhenThereIsNone()
    {
        var draws = new Queue<int>(new[] { 7, 7, 3, 5, 9 });
        Assert.That(Matchmaking.Offer(1500, Array.Empty<Matchmaking.Candidate>(), new HashSet<string> { "rival-3" }, _ => draws.Dequeue(), 1000),
            Is.EqualTo(new[] { "rival-7", "rival-5", "rival-9" }));
        Assert.That(Matchmaking.Offer(1500, Array.Empty<Matchmaking.Candidate>(), new HashSet<string>(), _ => 0, 1), Is.EqualTo(new[] { "rival-0" }),
            "one rival in all: a short offer, never an endless one");
    }

    private static IEnumerable<AbuseSignals.Fight> Fights(string attacker, string defender, params int[] winners) =>
        winners.Select(w => new AbuseSignals.Fight(attacker, defender, w, DateTimeOffset.UnixEpoch));

    private static string Report(params IEnumerable<AbuseSignals.Fight>[] fights) =>
        string.Join("; ", AbuseSignals.Report(fights.SelectMany(f => f)).Select(s => $"{s.Kind} {s.PlayerA} {s.PlayerB} {s.Count}"));

    [Test]
    public void ARepeatedPairIsFlaggedAtSixMeetingsWhoeverAttacks()
    {
        Assert.That(Report(Fights("a", "b", 0, 1, 2), Fights("b", "a", 0, 1)), Is.Empty, "five meetings");
        Assert.That(Report(Fights("a", "b", 0, 1, 2), Fights("b", "a", 0, 1, 2)), Is.EqualTo("repeat_pair a b 6"));
        Assert.That(Report(Fights("a", "a", 0, 0, 0, 0, 0, 0, 0, 0)), Is.Empty, "a fight with oneself is no pair");
    }

    [Test]
    public void AOneWayPairIsFlaggedAtFiveWinsAndNoLossOnEitherSide()
    {
        Assert.That(Report(Fights("a", "b", 0, 0, 0, 0)), Is.Empty, "four wins");
        Assert.That(Report(Fights("a", "b", 0, 0, 0), Fights("b", "a", 1, 1)), Is.EqualTo("one_way a b 5"), "attacks and defences together");
        Assert.That(Report(Fights("b", "a", 0, 0, 0, 0, 0)), Is.EqualTo("one_way b a 5"));
        Assert.That(Report(Fights("a", "b", 0, 0, 0, 0, 0, 1)), Is.EqualTo("repeat_pair a b 6"), "one loss: not one-way");
        Assert.That(Report(Fights("b", "a", 0, 0, 0, 0, 0, 1)), Is.EqualTo("repeat_pair a b 6"));
    }

    [Test]
    public void AFeederIsADefenderWhoLostEightToOneOrTwoAttackers()
    {
        Assert.That(Report(Fights("a", "z", 0, 0, 0, 0), Fights("b", "z", 0, 0, 0)), Is.Empty, "seven losses");
        Assert.That(Report(Fights("a", "z", 0, 0, 0, 0), Fights("b", "z", 0, 0, 0, 0)), Is.EqualTo("feeder z a,b 8"));
        Assert.That(Report(Fights("a", "z", 0, 0, 0, 0), Fights("b", "z", 0, 0, 0), Fights("c", "z", 0)), Is.Empty, "a third attacker");
        Assert.That(Report(Fights("a", "z", 0, 0, 0, 0), Fights("b", "z", 0, 0, 0, 1)), Is.Empty, "a defence held is no loss");
    }
}
