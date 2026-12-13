using Cryptforge.Server.Rules;
using NUnit.Framework;

namespace Cryptforge.Server.Tests;

// The hidden rating and the offers (docs/73 task 09).
public sealed class RatingTests
{
    // Glickman, "Example of the Glicko-2 system" (2012): a 1500 / 200 / 0.06 player beats a 1400 / 30, loses to a
    // 1550 / 100 and to a 1700 / 300, with tau 0.5: 1464.06, 151.52, 0.05999.
    [Test]
    public void ThePapersWorkedExample()
    {
        var player = new Glicko(1500, 200, 0.06);
        Glicko after = player.After(new[]
        {
            (new Glicko(1400, 30, 0.06), 1.0),
            (new Glicko(1550, 100, 0.06), 0.0),
            (new Glicko(1700, 300, 0.06), 0.0),
        });
        Assert.That(after.Rating, Is.EqualTo(1464.06).Within(0.01));
        Assert.That(after.Deviation, Is.EqualTo(151.52).Within(0.01));
        Assert.That(after.Volatility, Is.EqualTo(0.05999).Within(0.00001));
    }

    [Test]
    public void IdlenessGrowsTheDeviationUpToANewPlayers()
    {
        var player = new Glicko(1600, 60, 0.06);
        Assert.That(player.Idle(0), Is.EqualTo(player));
        Assert.That(player.Idle(30).Deviation, Is.GreaterThan(player.Deviation));
        Assert.That(player.Idle(1_000_000).Deviation, Is.EqualTo(Glicko.MaxDeviation));
        Assert.That(player.After(Array.Empty<(Glicko, double)>()).Deviation, Is.GreaterThan(60));
    }

    [Test]
    public void AWinMovesBothSidesTheOtherWay()
    {
        Glicko a = Glicko.New, b = Glicko.New;
        Glicko aAfter = a.After(b, 1), bAfter = b.After(a, 0);
        Assert.That(aAfter.Rating, Is.GreaterThan(1500));
        Assert.That(bAfter.Rating, Is.LessThan(1500));
        Assert.That(aAfter.Rating - 1500, Is.EqualTo(1500 - bAfter.Rating).Within(1e-9), "equal players move by the same amount");
        Assert.That(a.After(b, 0.5).Rating, Is.EqualTo(1500).Within(1e-9));
        Assert.That(() => a.After(b, 0.7), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void AnOfferIsNearNeverSelfNeverExcludedAndRivalsFill()
    {
        var nearby = Enumerable.Range(0, 40).Select(i => new Matchmaking.Candidate("p" + i, 1000 + 25 * i)).ToList();
        var random = new Random(1);
        var excluded = new HashSet<string> { "p20", "p21" };
        for (int trial = 0; trial < 200; trial++)
        {
            IReadOnlyList<string> offer = Matchmaking.Offer(1500, nearby, excluded, random.Next, 1000);
            Assert.That(offer, Has.Count.EqualTo(3).And.Unique);
            Assert.That(offer, Has.None.AnyOf("p20", "p21"));
            Assert.That(offer.Select(id => nearby.Single(c => c.PlayerId == id).Rating),
                Has.All.InRange(1500 - 25 * 7, 1500 + 25 * 7), "from the 12 nearest");
        }
        IReadOnlyList<string> few = Matchmaking.Offer(1500, nearby.Take(1).ToList(), new HashSet<string>(), random.Next, 1000);
        Assert.That(few[0], Is.EqualTo("p0"));
        Assert.That(few.Skip(1), Has.All.StartsWith("rival-"), "rivals fill when players run short");
        IReadOnlyList<string> none = Matchmaking.Offer(1500, Array.Empty<Matchmaking.Candidate>(), new HashSet<string> { "rival-3" },
            _ => 3, 1000);
        Assert.That(none, Has.None.EqualTo("rival-3"));
    }

    // A season of 2,000 players with known strengths: every day each player takes offers drawn from its rating's
    // neighbours and fights five times, the result drawn from the true strengths; both sides' ratings move. After the
    // season the order is recovered, the ratings have not inflated, and no one was offered the same foe twice in a day.
    [Test]
    public void ASimulatedSeasonRecoversTheOrder()
    {
        const int players = 2000, days = 20;
        var random = new Random(2026);
        double[] strength = Enumerable.Range(0, players).Select(_ => 1500 + 300 * Gaussian(random)).ToArray();
        var rating = new Glicko[players];
        Array.Fill(rating, Glicko.New);
        int repeatedOffers = 0, offers = 0;
        for (int day = 0; day < days; day++)
        {
            int[] order = Enumerable.Range(0, players).OrderBy(i => rating[i].Rating).ToArray();
            int[] position = new int[players];
            for (int k = 0; k < players; k++)
                position[order[k]] = k;
            foreach (int p in Enumerable.Range(0, players).OrderBy(_ => random.Next()))
            {
                var offeredToday = new HashSet<string> { Id(p) };
                var queue = new Queue<string>();
                for (int fight = 0; fight < Tickets.PerDay; fight++)
                {
                    if (queue.Count == 0)
                    {
                        int at = position[p];
                        var nearby = new List<Matchmaking.Candidate>();
                        for (int k = Math.Max(0, at - 20); k < Math.Min(players, at + 21); k++)
                            nearby.Add(new Matchmaking.Candidate(Id(order[k]), rating[order[k]].Rating));
                        IReadOnlyList<string> offer = Matchmaking.Offer(rating[p].Rating, nearby, offeredToday, random.Next, 1000);
                        foreach (string foe in offer)
                        {
                            offers++;
                            if (!offeredToday.Add(foe))
                                repeatedOffers++;
                            queue.Enqueue(foe);
                        }
                    }
                    string chosen = queue.Dequeue();
                    if (chosen.StartsWith("rival-", StringComparison.Ordinal))
                        continue;
                    int q = int.Parse(chosen.AsSpan(1));
                    double pWin = 1 / (1 + Math.Pow(10, (strength[q] - strength[p]) / 400));
                    double score = random.NextDouble() < pWin ? 1 : 0;
                    Glicko before = rating[p];
                    rating[p] = before.After(rating[q], score);
                    rating[q] = rating[q].After(before, 1 - score);
                }
            }
        }
        double spearman = Spearman(strength, rating.Select(r => r.Rating).ToArray());
        double mean = rating.Average(r => r.Rating);
        TestContext.Progress.WriteLine($"season: Spearman {spearman:0.000}, mean rating {mean:0.0}, offers {offers}, repeated {repeatedOffers}");
        Assert.That(spearman, Is.GreaterThan(0.9), "the order of true strength is recovered");
        Assert.That(mean, Is.EqualTo(1500).Within(15), "no inflation");
        Assert.That(repeatedOffers, Is.EqualTo(0), "no one is offered the same foe twice in a day");
    }

    private static string Id(int i) => "p" + i;

    private static double Gaussian(Random random) =>
        Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

    private static double Spearman(double[] x, double[] y)
    {
        double[] rx = Ranks(x), ry = Ranks(y);
        double mx = rx.Average(), my = ry.Average();
        double cov = rx.Zip(ry, (a, b) => (a - mx) * (b - my)).Sum();
        return cov / Math.Sqrt(rx.Sum(a => (a - mx) * (a - mx)) * ry.Sum(b => (b - my) * (b - my)));
    }

    private static double[] Ranks(double[] values)
    {
        int[] order = Enumerable.Range(0, values.Length).OrderBy(i => values[i]).ToArray();
        var ranks = new double[values.Length];
        for (int k = 0; k < order.Length; k++)
            ranks[order[k]] = k;
        return ranks;
    }
}
