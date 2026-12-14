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
}
