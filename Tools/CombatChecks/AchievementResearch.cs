using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Cryptforge.Core;
using Cryptforge.Progression.Achievements;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/76 section 4 (task 28, again from the adapter by task 50): the achievements fed from the simulation. A "player" of a
    // cohort plays runs one after another (today's climb: floors 1-3 and the finale, the shipped heroes), each run's record
    // turned into the engine's events by the adapter's record front-end (AchievementRecord, the same feed the telemetry's
    // front-end writes through); when each achievement comes, by run, and how often a single run meets it. The record keeps
    // floor-level facts and the burn's and the pit's kills, not each hit and kill by weapon or cast: the achievements that
    // read those are not measured here (AchievementRecord.Reads).
    //   ACH_PLAYERS (40 a hero and cohort), ACH_RUNS (60), FOUNDRY_PARALLEL (9), FOUNDRY_REALISM (typical), FOUNDRY_OUT.
    [Explicit("docs/76 tasks 28 and 50: the achievements over simulated players; run it by name.")]
    public sealed class AchievementResearch
    {
        private static int Setting(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

        private sealed class Row
        {
            public string Cohort;
            public string Hero;
            public string Id;
            public readonly List<int> Runs = new List<int>();
            public readonly List<float> Minutes = new List<float>();
            // Runs whose own events (a fresh engine) grant it, of every run played.
            public int RunsMeeting;
            public int RunsPlayed;
        }

        [Test]
        public void WhenEachIsEarned()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int players = Setting("ACH_PLAYERS", 40);
            int runs = Setting("ACH_RUNS", 60);
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            var options = new ParallelOptions { MaxDegreeOfParallelism = Setting("FOUNDRY_PARALLEL", 9) };
            List<AchievementDefinition> catalogue = AchievementCatalogue.All();
            var reads = new HashSet<string>(AchievementRecord.Reads, StringComparer.Ordinal);
            string[] cohortNames = { "careful", "first-card", "clumsy" };
            var rows = new List<Row>();
            foreach (string cohortName in cohortNames)
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
            {
                AutopilotCohort cohort = AutopilotCohort.Cohorts.First(c => c.Name == cohortName);
                DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, DescentSimulation.FinaleFloor, realism);
                var earned = new Dictionary<string, (int run, float minutes)>[players];
                var meeting = new Dictionary<string, int>[players];
                Parallel.For(0, players, options, p =>
                {
                    var engine = new AchievementEngine(catalogue);
                    var at = new Dictionary<string, (int, float)>(StringComparer.Ordinal);
                    var met = new Dictionary<string, int>(StringComparer.Ordinal);
                    float played = 0;
                    for (int r = 0; r < runs; r++)
                    {
                        int seed = 1 + p * runs + r;
                        DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, seed, levers);
                        for (DescentSimulation.FoundryResult f = run; f != null; f = f.NextFloor)
                            played += Math.Max(0, f.FloorSeconds);
                        var events = new List<AchievementEvent>();
                        AchievementRecord.Feed(run, hero.Id, $"p{p}-r{r}", events.Add);
                        var alone = new AchievementEngine(catalogue);
                        foreach (AchievementEvent e in events)
                        {
                            foreach (string id in engine.Feed(e))
                                at[id] = (r + 1, played / 60f);
                            foreach (string id in alone.Feed(e))
                                met[id] = met.TryGetValue(id, out int n) ? n + 1 : 1;
                        }
                    }
                    earned[p] = at;
                    meeting[p] = met;
                });
                foreach (AchievementDefinition d in catalogue.Where(d => reads.Contains(d.Id) && (d.HeroId == null || d.HeroId == hero.Id)))
                {
                    var row = new Row { Cohort = cohortName, Hero = hero.Id, Id = d.Id, RunsPlayed = players * runs };
                    foreach (Dictionary<string, (int run, float minutes)> player in earned)
                    {
                        if (!player.TryGetValue(d.Id, out (int run, float minutes) got))
                            continue;
                        row.Runs.Add(got.run);
                        row.Minutes.Add(got.minutes);
                    }
                    row.RunsMeeting = meeting.Sum(m => m.TryGetValue(d.Id, out int n) ? n : 0);
                    rows.Add(row);
                }
                TestContext.Progress.WriteLine($"{cohortName} {hero.Id} done");
            }
            var md = new StringBuilder();
            md.AppendLine($"{players} simulated players a hero and cohort, {runs} runs each (today's climb, {realismWord} hands), fed through " +
                          "the adapter's record front-end. Earned by: the players who earned it in their runs; run: the median run it came in, " +
                          "among them; minutes: the simulated play time by then (the owner plays a floor in 7-9 minutes against the pilots' 4-5, " +
                          "so a person's is about 1.7 times); a run: the share of single runs whose own events grant it.").AppendLine();
            md.AppendLine("| Achievement | Hero | Cohort | Earned by | Median run | Median minutes | A run |");
            md.AppendLine("|---|---|---|---|---|---|---|");
            foreach (Row row in rows.OrderBy(r => r.Id, StringComparer.Ordinal).ThenBy(r => r.Hero).ThenBy(r => Array.IndexOf(cohortNames, r.Cohort)))
            {
                var sortedRuns = row.Runs.OrderBy(x => x).ToList();
                var sortedMinutes = row.Minutes.OrderBy(x => x).ToList();
                md.AppendLine($"| {row.Id} | {row.Hero} | {row.Cohort} | {row.Runs.Count} of {players} | " +
                              (sortedRuns.Count > 0 ? sortedRuns[sortedRuns.Count / 2].ToString(CultureInfo.InvariantCulture) : "-") + " | " +
                              (sortedMinutes.Count > 0 ? sortedMinutes[sortedMinutes.Count / 2].ToString("0", CultureInfo.InvariantCulture) : "-") + " | " +
                              (100.0 * row.RunsMeeting / row.RunsPlayed).ToString("0.0", CultureInfo.InvariantCulture) + " % |");
            }
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "achievements");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "achievements-earned.md"), md.ToString());
            TestContext.Progress.WriteLine(md.ToString());
        }
    }
}
