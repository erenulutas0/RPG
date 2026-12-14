using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The league and season rules (docs/73 task 10).
public sealed class LeagueRuleTests
{
    [Test]
    public void WeeksTurnOnMondayAtMidnightUtc()
    {
        var sunday = new DateTimeOffset(2026, 12, 20, 23, 59, 59, TimeSpan.Zero);
        Assert.That(Leagues.WeekStart(sunday), Is.EqualTo(new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero)));
        Assert.That(Leagues.WeekStart(sunday.AddSeconds(1)), Is.EqualTo(new DateTimeOffset(2026, 12, 21, 0, 0, 0, TimeSpan.Zero)));
        // Monday 01:00 in Istanbul is still Sunday in UTC.
        var istanbul = new DateTimeOffset(2026, 12, 21, 1, 0, 0, TimeSpan.FromHours(3));
        Assert.That(Leagues.WeekStart(istanbul), Is.EqualTo(new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero)));
    }

    [Test]
    public void SeasonsAreFourWeeksFromTheEpoch()
    {
        DateTimeOffset week = Leagues.Epoch;
        var seen = new List<(int season, int week, bool ends)>();
        for (int i = 0; i < 9; i++)
        {
            seen.Add((Leagues.SeasonOf(week), Leagues.WeekOfSeason(week), Leagues.EndsSeason(week)));
            week = week.AddDays(7);
        }
        Assert.That(seen, Is.EqualTo(new[]
        {
            (1, 1, false), (1, 2, false), (1, 3, false), (1, 4, true),
            (2, 1, false), (2, 2, false), (2, 3, false), (2, 4, true), (3, 1, false),
        }));
    }

    [Test]
    public void ASmallGroupIsFilledToTwentyWithTheSameRivals()
    {
        var players = Enumerable.Range(0, 6).Select(i => new Leagues.Entry("p" + i, false, i * 2, i, 0)).ToList();
        IReadOnlyList<Leagues.Entry> table = Leagues.Standings("g1", players, 1000);
        Assert.That(table, Has.Count.EqualTo(Leagues.FillTo));
        Assert.That(table.Count(e => e.IsRival), Is.EqualTo(14));
        Assert.That(table.Where(e => e.IsRival).Select(e => e.Points), Has.All.InRange(Leagues.RivalTargetMin, Leagues.RivalTargetMax));
        Assert.That(Leagues.Standings("g1", players, 1000), Is.EqualTo(table), "the same group shows the same rivals");
        Assert.That(table.Select(e => e.Points), Is.Ordered.Descending);
        var full = Enumerable.Range(0, 30).Select(i => new Leagues.Entry("p" + i, false, i, 0, 0)).ToList();
        Assert.That(Leagues.Standings("g2", full, 1000), Has.None.Matches<Leagues.Entry>(e => e.IsRival), "no rivals from twenty up");
    }

    [Test]
    public void TheTopFifthGoesUpAndTheBottomFifthDown()
    {
        var table = Enumerable.Range(0, 20).Select(i => new Leagues.Entry("p" + i, false, 40 - i, 0, 0)).ToList();
        IReadOnlyDictionary<string, int> next = Leagues.NextLeagues(table, 2);
        Assert.That(next.Count(kv => kv.Value == 3), Is.EqualTo(4));
        Assert.That(next.Count(kv => kv.Value == 1), Is.EqualTo(4));
        Assert.That(next.Count(kv => kv.Value == 2), Is.EqualTo(12));
        Assert.That(Leagues.NextLeagues(table, Leagues.Count - 1).Values.Max(), Is.EqualTo(Leagues.Count - 1), "not past the top");
        Assert.That(Leagues.NextLeagues(table, 0).Values.Min(), Is.EqualTo(0), "not below the lowest");

        // Rivals never move, and a player with no points never goes up.
        var mixed = new List<Leagues.Entry> { new("rival-1#0", true, 9, 4, 0), new("idle", false, 0, 0, 0) };
        mixed.AddRange(Enumerable.Range(0, 3).Select(i => new Leagues.Entry("p" + i, false, 0, 0, 0)));
        IReadOnlyDictionary<string, int> after = Leagues.NextLeagues(mixed, 1);
        Assert.That(after.ContainsKey("rival-1#0"), Is.False);
        Assert.That(after["idle"], Is.EqualTo(1));
        Assert.That(Leagues.AfterSeason(0), Is.EqualTo(0));
        Assert.That(Leagues.AfterSeason(3), Is.EqualTo(2));
    }

    // Weekly rewards are boosters only and never more than docs/55 3.5's top: 2 Forge Seals and 3 Efsun Scrolls.
    [Test]
    public void RewardsAreBoundedBoostersAndCosmetics()
    {
        for (int league = 0; league < Leagues.Count; league++)
        {
            for (int rank = 0; rank < Leagues.GroupSize; rank++)
            {
                IReadOnlyList<Leagues.Item> items = Leagues.WeekReward(league, rank, 10);
                Assert.That(items.Select(i => i.Id), Is.SubsetOf(new[] { Leagues.ForgeSeal, Leagues.EfsunScroll }));
                Assert.That(items.Where(i => i.Id == Leagues.ForgeSeal).Sum(i => i.Count), Is.LessThanOrEqualTo(2));
                Assert.That(items.Where(i => i.Id == Leagues.EfsunScroll).Sum(i => i.Count), Is.LessThanOrEqualTo(3));
                Assert.That(Leagues.WeekReward(league, rank, 0), Is.Empty, "no points, no reward");
            }
        }
        Assert.That(Leagues.WeekReward(Leagues.Count - 1, 0, 10), Is.EqualTo(new[]
        {
            new Leagues.Item(Leagues.ForgeSeal, 2), new Leagues.Item(Leagues.EfsunScroll, 3),
        }));
        Assert.That(Leagues.SeasonReward(2, 3).Single().Id, Is.EqualTo("frame_s2_league_3"));
        string text = Leagues.Items(Leagues.WeekReward(4, 0, 1));
        Assert.That(Leagues.ParseItems(text), Is.EqualTo(Leagues.WeekReward(4, 0, 1)));
    }

    // docs/73 section 5, T35: a rival's points no longer depend on the best player. Each has its own target for the week
    // from the group's seed (4-40) and shows the share of it that has passed of the week - only ever rising, a full table
    // from Monday.
    [Test]
    public void ARivalsPointsRiseWithTheWeekToItsOwnTarget()
    {
        var one = new List<Leagues.Entry> { new("p0", false, 2, 1, 0) };
        int[] Rivals(int share) => Leagues.Standings("g7", one, share).Where(e => e.IsRival).OrderBy(e => e.Id).Select(e => e.Points).ToArray();
        int[] end = Rivals(1000);
        Assert.That(end, Has.All.InRange(4, 40));
        Assert.That(end.Distinct().Count(), Is.GreaterThan(5), "each rival its own target");
        int[] before = Rivals(0);
        foreach (int share in new[] { 100, 250, 500, 750, 999, 1000 })
        {
            int[] now = Rivals(share);
            Assert.That(now.Zip(before, (a, b) => a >= b), Has.All.True, "a rival's points only ever rise");
            before = now;
        }
        Assert.That(Rivals(500), Is.EqualTo(end.Select(t => t * 500 / 1000)));
        // The best player's score does not move them.
        var strong = new List<Leagues.Entry> { new("p0", false, 200, 100, 0) };
        Assert.That(Leagues.Standings("g7", strong, 1000).Where(e => e.IsRival).OrderBy(e => e.Id).Select(e => e.Points), Is.EqualTo(end));
    }

    // T35: one win no longer wins a thin group, and going up needs at least 10 points.
    [Test]
    public void OneWinNoLongerWinsAThinGroup()
    {
        var lone = new List<Leagues.Entry> { new("p0", false, Leagues.AttackWin, 1, 0) };
        IReadOnlyList<Leagues.Entry> table = Leagues.Standings("thin", lone, 1000);
        Assert.That(table.TakeWhile(e => e.Id != "p0").Count(), Is.GreaterThan(Leagues.MoveCount(table.Count) - 1));
        Assert.That(Leagues.NextLeagues(table, 1)["p0"], Is.LessThanOrEqualTo(1));
        // At the top of a table but under 10 points: stays.
        var weak = new List<Leagues.Entry> { new("a", false, 9, 4, 0), new("b", false, 1, 0, 0) };
        weak.AddRange(Enumerable.Range(0, 18).Select(i => new Leagues.Entry("z" + i, false, 0, 0, 0)));
        Assert.That(Leagues.NextLeagues(weak, 1)["a"], Is.EqualTo(1));
        weak[0] = new Leagues.Entry("a", false, Leagues.MinPointsToRise, 5, 0);
        Assert.That(Leagues.NextLeagues(weak, 1)["a"], Is.EqualTo(2));
    }
}

