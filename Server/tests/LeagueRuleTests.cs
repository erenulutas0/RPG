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
        IReadOnlyList<Leagues.Entry> table = Leagues.Standings("g1", players, 10);
        Assert.That(table, Has.Count.EqualTo(Leagues.FillTo));
        Assert.That(table.Count(e => e.IsRival), Is.EqualTo(14));
        Assert.That(table.Where(e => e.IsRival).Select(e => e.Points), Has.All.InRange(0, 10));
        Assert.That(Leagues.Standings("g1", players, 10), Is.EqualTo(table), "the same group shows the same rivals");
        Assert.That(table.Select(e => e.Points), Is.Ordered.Descending);
        var full = Enumerable.Range(0, 30).Select(i => new Leagues.Entry("p" + i, false, i, 0, 0)).ToList();
        Assert.That(Leagues.Standings("g2", full, 30), Has.None.Matches<Leagues.Entry>(e => e.IsRival), "no rivals from twenty up");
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
}
