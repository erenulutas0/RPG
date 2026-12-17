using System;
using System.Linq;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/80 section (d) (task 34d): Core's services, where the scene and the simulation could part ways.
    public sealed class CodeReviewCoreTests
    {
        // d1: the scene's bell steps on the floor's horde clock (BellService reads EncounterController.FloorClockSeconds),
        // which stands still in the Forge, the descent and the walk out of the gate. With the lever - on by default since
        // docs/73 task 49 - the simulation's rule clock is that clock to the frame at the Choir's first toll.
        [Test]
        public void TheBellsClockIsTheHordesWithTheLever()
        {
            Assert.That(new DescentSimulation.FoundryLevers().RuleClockFollowsHorde, Is.True, "the lever is on by default (docs/73 task 49)");
            AutopilotCohort careful = AutopilotCohort.Cohorts.First(c => c.Name == "careful");
            int read = 0;
            for (int seed = 1; seed <= 12 && read < 3; seed++)
            {
                DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(careful, DescentSimulation.PlacedFinaleFloor, null).Copy("d1");
                levers.NewFloorsPlaced = true;
                DescentSimulation.FoundryResult four = FoundryBatch.FloorOf(DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers), 4);
                if (four == null || four.FirstTollHordeSeconds < 0f)
                    continue;
                read++;
                // Within three frames: the descent's whole second is gone; two frames remain (the horde's clock steps on a
                // frame or two the rule does not, docs/80 d1).
                Assert.That(four.FirstTollRuleSeconds, Is.EqualTo(four.FirstTollHordeSeconds).Within(3f / 60f),
                    $"seed {seed}: the rule clock against the horde's at the first toll");
            }
            Assert.That(read, Is.GreaterThan(0), "some careful Vanguard reached the Choir and heard a toll");
        }

        // d1 with the lever off (the research's way before docs/73 task 49): the simulation's rule clock runs ahead of the
        // horde's by the descent's and the Forge's frames. Pinned so that the lever still turns the old reading back on.
        [Test]
        public void WithoutTheLeverTheRuleClockRunsAhead()
        {
            AutopilotCohort careful = AutopilotCohort.Cohorts.First(c => c.Name == "careful");
            for (int seed = 1; seed <= 12; seed++)
            {
                DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(careful, DescentSimulation.PlacedFinaleFloor, null).Copy("d1 off");
                levers.NewFloorsPlaced = true;
                levers.RuleClockFollowsHorde = false;
                DescentSimulation.FoundryResult four = FoundryBatch.FloorOf(DescentSimulation.RunFoundry(DescentSimulation.Vanguard(), seed, levers), 4);
                if (four == null || four.FirstTollHordeSeconds < 0f)
                    continue;
                Assert.That(four.FirstTollRuleSeconds - four.FirstTollHordeSeconds, Is.GreaterThan(0.5f), $"seed {seed}");
                return;
            }
            Assert.Fail("no careful Vanguard reached the Choir's first toll on seeds 1-12");
        }

        // d1's size: the six-stage climb (placed floors, careful and clumsy, both shipped heroes, seeds 1-400) with the lever
        // off and on - floors 4 and 5's clears, the bell's tolls and strikes. Explicit: a reading for docs/80, run by name.
        [Test, Explicit("docs/80 d1's size: run it by name.")]
        public void TheLeversSize()
        {
            var md = new System.Text.StringBuilder();
            md.AppendLine("| Cohort | Hero | Lever | Reached 4 | Cleared 4 | Cleared 5 | Completed | Tolls a floor-4 run | Struck a floor-4 run | Floor 4 not cleared: outcome (killer) | Floor 4 P50 s |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            int[] seeds = FoundryBatch.Seeds(1, 400);
            foreach (string cohortName in new[] { "careful", "clumsy" })
            foreach (Func<DescentSimulation.FoundryHero> make in new Func<DescentSimulation.FoundryHero>[] { DescentSimulation.Vanguard, DescentSimulation.CinderArcanist })
            foreach (bool on in new[] { false, true })
            {
                AutopilotCohort cohort = AutopilotCohort.Cohorts.First(c => c.Name == cohortName);
                DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, DescentSimulation.PlacedFinaleFloor, PilotRealism.Named("typical")).Copy("d1 size");
                levers.NewFloorsPlaced = true;
                levers.RuleClockFollowsHorde = on;
                FoundryBatch.Batch batch = FoundryBatch.Run(make(), levers, seeds, Math.Max(1, Environment.ProcessorCount / 2));
                var fours = batch.Runs.Select(r => FoundryBatch.FloorOf(r, 4)).Where(f => f != null).ToList();
                int cleared4 = fours.Count(f => f.Outcome == DescentSimulation.FoundryOutcome.Cleared);
                int cleared5 = batch.Runs.Select(r => FoundryBatch.FloorOf(r, 5)).Count(f => f != null && f.Outcome == DescentSimulation.FoundryOutcome.Cleared);
                int done = batch.Runs.Count(r => FoundryBatch.FinaleOf(r) is DescentSimulation.FoundryResult x && x.WalkedOut);
                string ends = string.Join(", ", fours.Where(f => f.Outcome != DescentSimulation.FoundryOutcome.Cleared)
                    .GroupBy(f => f.Outcome + " (" + (f.Killer ?? "-") + ")").OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key + " " + g.Count()));
                md.AppendLine(System.FormattableString.Invariant(
                    $"| {cohortName} | {batch.Hero.Name} | {(on ? "on" : "off")} | {fours.Count} | {cleared4} | {cleared5} | {done} | {(fours.Count == 0 ? 0 : fours.Average(f => f.BellTolls)):0.00} | {(fours.Count == 0 ? 0 : fours.Average(f => f.BellStruck)):0.00} | {ends} | {(fours.Count == 0 ? 0 : fours.Select(f => f.FloorSeconds).OrderBy(x => x).ElementAt(fours.Count / 2)):0} |"));
            }
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? TestContext.CurrentContext.TestDirectory;
            System.IO.Directory.CreateDirectory(output);
            System.IO.File.WriteAllText(System.IO.Path.Combine(output, "d1-size.md"), md.ToString());
            TestContext.Progress.WriteLine(md.ToString());
        }
    }
}
