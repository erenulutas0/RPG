using System.Linq;
using Cryptforge.Core;
using Cryptforge.Progression.Trials;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/89 in the simulation: each kind played by a player with nothing of its own - no gear, no relic, skill 1 alone. The
    // odds are DailyTrialResearch's (explicit); these few runs hold that every goal of every kind can be met, on the
    // calendar's own seeds, and that a trial changes the run only through its twist.
    public sealed class DailyTrialSimulationTests
    {
        private static DescentSimulation.FoundryResult Play(TrialKind kind, int seed) =>
            DescentSimulation.RunFoundry(DescentSimulation.TrialHero(kind), seed,
                FoundryCohorts.Levers(AutopilotCohort.Cohorts.First(cohort => cohort.Name == "careful"), 1, PilotRealism.Typical()),
                DescentSimulation.TrialFloor(kind));

        [Test]
        public void EveryGoalIsMetWithinFourDaysTriesOfItsOwn()
        {
            foreach (TrialKind kind in TrialCatalogue.All)
            foreach (TrialObjective objective in kind.Objectives)
            {
                int[] days = Enumerable.Range(350, 200).Where(day =>
                {
                    DailyTrial trial = TrialCalendar.For(day);
                    return trial.Kind == kind && trial.Objective.Equals(objective);
                }).Take(4).ToArray();
                Assert.That(days.Length, Is.EqualTo(4));
                Assert.That(days.Any(day => DailyTrialResearch.Met(objective, Play(kind, TrialCalendar.SeedOf(day)))), Is.True,
                    $"{kind.Id}: {objective.Goal} {objective.Target}");
            }
        }

        [Test]
        public void ADaysRunIsTheSameEveryTry()
        {
            DailyTrial trial = TrialCalendar.For(355);
            DescentSimulation.FoundryResult one = Play(trial.Kind, trial.Seed), two = Play(trial.Kind, trial.Seed);
            Assert.That((one.FloorSeconds, one.Kills.Count, one.GoldAtEnd, one.HeroHealth, one.Level),
                Is.EqualTo((two.FloorSeconds, two.Kills.Count, two.GoldAtEnd, two.HeroHealth, two.Level)));
        }

        [Test]
        public void TheCurseIsTheSecondFloorsOwnAndOnTheFirstAlone()
        {
            DescentSimulation.FoundryFloor plain = DescentSimulation.FoundryFloorOne();
            foreach (TrialKind kind in TrialCatalogue.All)
            {
                DescentSimulation.FoundryFloor floor = DescentSimulation.TrialFloor(kind);
                Assert.That((floor.ModifierDamagePercent, floor.ModifierGoldPercent), Is.EqualTo(kind.CursesFirstFloor
                    ? (floor.Next.ModifierDamagePercent, floor.Next.ModifierGoldPercent) : (0f, 0f)));
                Assert.That((floor.Next.ModifierDamagePercent, floor.Next.ModifierGoldPercent),
                    Is.EqualTo((plain.Next.ModifierDamagePercent, plain.Next.ModifierGoldPercent)));
            }
            // The words name the curse by these numbers (TrialWords.Twist).
            Assert.That((plain.Next.ModifierDamagePercent, plain.Next.ModifierGoldPercent), Is.EqualTo((.2f, .5f)));
        }
    }
}
