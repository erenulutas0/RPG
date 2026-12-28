using Cryptforge.Server.LeagueSim;
using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The league simulation (docs/73 task 18) kept from rotting, and two facts it must hold whatever the numbers: the same
// seed is the same run, and a week's rewards never pass docs/55 3.5's top.
public sealed class LeagueSimTests
{
    [Test]
    public void ASmallLeagueRunsTheSameForTheSameSeed()
    {
        LeagueSimulation.Report a = LeagueSimulation.Run(60, 8, 1), b = LeagueSimulation.Run(60, 8, 1);
        Assert.That(LeagueSimulation.Markdown(a), Is.EqualTo(LeagueSimulation.Markdown(b)));
        Assert.That(a.Players.Max(p => p.Seals), Is.LessThanOrEqualTo(8 * 2), "two Forge Seals a week at most");
        Assert.That(a.Players.Max(p => p.Scrolls), Is.LessThanOrEqualTo(8 * 3), "three Efsun Scrolls a week at most");
        Assert.That(a.Players.All(p => p.Leagues.Count == 8 && p.Leagues.All(l => l >= 0 && l < Leagues.Count)));
    }

    // The builds' order is found with an eighth of the fights here: the season's rules are asked for, not its numbers.
    [OneTimeSetUp]
    public void FewerFights() => SeasonSimulation.Rounds = 1;

    // LIST-8 task 143 (docs/274).
    [Test]
    public void ASeasonIsTheSameForTheSameSeedAndACheatIsHisTwinInEverythingElse()
    {
        SeasonSimulation.Report Season(SeasonSimulation.Way way) => SeasonSimulation.Run(new SeasonSimulation.Settings(3, 120, 5, Cheat: way, Cheats: 4));
        SeasonSimulation.Report honest = Season(SeasonSimulation.Way.Honest), again = Season(SeasonSimulation.Way.Honest), open = Season(SeasonSimulation.Way.OpenDoor);
        Assert.That(SeasonSimulation.Shape(new[] { again }), Is.EqualTo(SeasonSimulation.Shape(new[] { honest })));
        Assert.That(open.Players.Select(p => (p.Skill, p.Habit, p.Gone, p.Marked, p.Attack)), Is.EqualTo(honest.Players.Select(p => (p.Skill, p.Habit, p.Gone, p.Marked, p.Attack))));
        Assert.That(open.Players.Where(p => p.Marked).Select(p => p.Defence), Is.All.Zero);
        SeasonSimulation.Report copies = Season(SeasonSimulation.Way.Copies);
        Assert.That(copies.Players.Select(p => (p.Skill, p.Habit, p.Gone, p.Marked, p.Defence)), Is.EqualTo(honest.Players.Select(p => (p.Skill, p.Habit, p.Gone, p.Marked, p.Defence))));
        Assert.That(copies.Players.Where(p => p.Marked).Select(p => p.Attack), Is.All.EqualTo(SeasonSimulation.Builds.Count - 1));
        Assert.That(honest.Players.Where(p => p.Marked).Select(p => p.Fought), Is.All.EqualTo(5 * 4 * 5).Or.EqualTo(5 * 7 * 5), "five weeks of every ticket, on four days or on seven");
    }

    // The card shows the whole defence and the attack goes out after it: who plays the duel beforehand wins nearly always. Settled before the offer it is one build, the
    // best there is, and what is left is the choice among the foes on offer: of three here, for in so small a world, where a new offer may be asked for twelve times a day,
    // somebody whom it beats nine times of ten is always found.
    [Test]
    public void WhoAnswersTheCardWinsByItAndNotWhereTheBuildIsSettledFirst()
    {
        double Won(SeasonSimulation.Way way, bool first)
        {
            var marked = SeasonSimulation.Run(new SeasonSimulation.Settings(3, 120, 2, Cheat: way, Cheats: 3, Ladder: new SeasonSimulation.Ladder("tried", BuildFirst: first, Asks: 0))).Players.Where(p => p.Marked).ToList();
            return marked.Sum(p => p.Won) / (double)marked.Sum(p => p.Fought);
        }
        double honest = Won(SeasonSimulation.Way.Honest, false), thinks = Won(SeasonSimulation.Way.Thinks, false), answers = Won(SeasonSimulation.Way.Answers, false), settled = Won(SeasonSimulation.Way.Answers, true);
        TestContext.WriteLine($"honest {honest:0.00}, thinks {thinks:0.00}, answers {answers:0.00}, settled {settled:0.00}");
        Assert.That(answers, Is.GreaterThan(0.85));
        Assert.That(thinks, Is.LessThan(answers));
        Assert.That(settled, Is.LessThan(answers - 0.1));
    }

    // One foe is given: who waits for a sure one sees one a day at most, and of the days' foes he fights only those.
    [Test]
    public void WhereOneFoeIsGivenNobodyLooksForAnother()
    {
        List<SeasonSimulation.Player> Marked(SeasonSimulation.Way way) =>
            SeasonSimulation.Run(new SeasonSimulation.Settings(3, 120, 2, Cheat: way, Cheats: 3, Ladder: new SeasonSimulation.Ladder("tried", BuildFirst: true, Asks: 0, Dealt: true))).Players.Where(p => p.Marked).ToList();
        List<SeasonSimulation.Player> waits = Marked(SeasonSimulation.Way.Waits), honest = Marked(SeasonSimulation.Way.Honest);
        Assert.That(honest.Concat(waits).Select(p => p.Offer.Count), Is.All.LessThanOrEqualTo(1));
        Assert.That(waits.Sum(p => p.Fought), Is.LessThan(honest.Sum(p => p.Fought)));
        Assert.That(waits.Select(p => p.Asked), Is.All.Zero);
    }

    // Where the first fifteen count, who dives wins no more than those and loses nearly all the rest; and the patient one that lets no ticket go to waste fights as often as the honest.
    [Test]
    public void WhoDivesThrowsOnlyWhatDoesNotCountAndWhoSpendsFightsEveryTicket()
    {
        List<SeasonSimulation.Player> Marked(SeasonSimulation.Way way, int counted, bool spends) =>
            SeasonSimulation.Run(new SeasonSimulation.Settings(3, 120, 2, Cheat: way, Cheats: 3, Spends: spends, Ladder: new SeasonSimulation.Ladder("tried", BuildFirst: true, Counted: counted))).Players.Where(p => p.Marked).ToList();
        List<SeasonSimulation.Player> honest = Marked(SeasonSimulation.Way.Honest, 15, false), dives = Marked(SeasonSimulation.Way.Dives, 15, false), spends = Marked(SeasonSimulation.Way.Waits, 15, true);
        Assert.That(dives.Sum(p => p.Fought), Is.EqualTo(honest.Sum(p => p.Fought)));
        Assert.That(dives.Sum(p => p.Won), Is.LessThan(honest.Sum(p => p.Won)));
        Assert.That(spends.Sum(p => p.Fought), Is.EqualTo(honest.Sum(p => p.Fought)));
        Assert.That(Marked(SeasonSimulation.Way.Dives, int.MaxValue, false).Sum(p => p.Won), Is.EqualTo(Marked(SeasonSimulation.Way.Honest, int.MaxValue, false).Sum(p => p.Won)), "every fight counts: nothing to throw away");
    }

    // Fifteen fights won and lost in turn, then five won: the first fifteen bring eight wins, the best fifteen thirteen.
    [Test]
    public void AWeeksPointsAreTheServersUnlessAnotherRuleIsTried()
    {
        var today = SeasonSimulation.Ladder.Today;
        Assert.That(new[] { 0, 1, 2 }.Select(w => SeasonSimulation.Worth(today, w, 1900)), Is.EqualTo(new[] { Leagues.AttackWin, 0, Leagues.AttackDraw }));
        Assert.That(new[] { 0, 1, 2 }.Select(w => SeasonSimulation.Worth(today, w, null)), Is.EqualTo(new[] { Leagues.RivalWin, 0, Leagues.RivalDraw }));
        var byFoe = new SeasonSimulation.Ladder("by the foe", ByRating: true);
        Assert.That(new[] { 900.0, 1449, 1450, 1599, 1600, 2300 }.Select(r => SeasonSimulation.Worth(byFoe, 0, r)), Is.EqualTo(new[] { 1, 1, 2, 2, 3, 3 }));
        List<int> got = Enumerable.Range(0, 20).Select(i => i >= 15 || i % 2 == 0 ? 2 : 0).ToList();
        Assert.That(SeasonSimulation.Counts(today, got), Is.EqualTo(26));
        Assert.That(SeasonSimulation.Counts(new SeasonSimulation.Ladder("first", Counted: 15), got), Is.EqualTo(16));
        Assert.That(SeasonSimulation.Counts(new SeasonSimulation.Ladder("best", Counted: 15, Best: true), got), Is.EqualTo(26));
        SeasonSimulation.Report week = SeasonSimulation.Run(new SeasonSimulation.Settings(3, 120, 1, Ladder: new SeasonSimulation.Ladder("first", Counted: 15)));
        Assert.That(week.Players.Max(p => p.PointsAll - p.ByDefence), Is.LessThanOrEqualTo(30));
        Assert.That(week.Players.Max(p => p.Won), Is.GreaterThan(15));
    }

    [Test]
    public void TheMovesOfTheSeasonsLadderAreTheServersUnlessAnotherRuleIsTried()
    {
        var random = new Random(4);
        for (int t = 0; t < 300; t++)
        {
            int people = random.Next(1, 51), league = random.Next(Leagues.Count);
            var table = Leagues.Standings("g" + t, Enumerable.Range(0, people).Select(i => new Leagues.Entry("p" + i, false, random.Next(40), random.Next(20), random.Next(20))).ToList(), 1000);
            IReadOnlyDictionary<string, int> real = Leagues.NextLeagues(table, league);
            for (int rank = 0; rank < table.Count; rank++)
                if (!table[rank].IsRival)
                    Assert.That(SeasonSimulation.Next(SeasonSimulation.Ladder.Today, table, rank, league), Is.EqualTo(real[table[rank].Id]));
        }
    }
}
