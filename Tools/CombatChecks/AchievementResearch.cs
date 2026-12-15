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
    // docs/76 (task 28): the achievements fed from the simulation. A "player" of a cohort plays runs one after another
    // (today's climb: floors 1-3 and the finale, the shipped heroes), each run's floors turned into the engine's events
    // from what a floor's result holds; when each achievement comes, by run. The simulation keeps floor-level facts (floors
    // entered and cleared, altars, chests, the Warden's harm, evolutions, deaths, the finale's walk-out), not each hit and
    // kill: the achievements that read those are listed as not measured here.
    //   ACH_PLAYERS (40 a hero and cohort), ACH_RUNS (60), FOUNDRY_PARALLEL (9), FOUNDRY_REALISM (typical), FOUNDRY_OUT.
    [Explicit("docs/76 task 28: the achievements over simulated players; run it by name.")]
    public sealed class AchievementResearch
    {
        private static int Setting(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

        private static readonly string[] FloorIds = { AchievementCatalogue.Foundry, AchievementCatalogue.Vaults, "floor_gloam_gardens", "floor_final_swarm" };

        // One run's events, from its floors' results.
        internal static IEnumerable<AchievementEvent> Events(DescentSimulation.FoundryResult first, string runId, string hero)
        {
            long seq = 0, ms = 0;
            AchievementEvent Make(string kind, string floor, string subject = null, long value = 0, string group = null, params string[] tags) =>
                new AchievementEvent(kind, runId, ++seq, ms, hero, floor, subject, null, group, value, tags);
            yield return Make(AchievementEvents.RunStarted, FloorIds[0]);
            DescentSimulation.FoundryResult last = first;
            float alive = 0;
            for (DescentSimulation.FoundryResult floor = first; floor != null; floor = floor.NextFloor)
            {
                string id = FloorIds[Math.Min(FloorIds.Length - 1, Math.Max(0, floor.Floor - 1))];
                bool finale = floor.Floor >= DescentSimulation.FinaleFloor;
                yield return Make(AchievementEvents.FloorEntered, id, id);
                for (int i = 0; i < floor.AltarsTaken; i++)
                    yield return Make(AchievementEvents.AltarTaken, id);
                for (int i = 0; i < floor.ChestsOpened; i++)
                    yield return Make(AchievementEvents.ChestOpened, id);
                alive += Math.Max(0, floor.FloorSeconds);
                ms = (long)(alive * 1000);
                yield return Make(AchievementEvents.Survived, id, null, (long)alive);
                if (floor.Floor == 1 && floor.TakenFromWarden > 0)
                    yield return Make(AchievementEvents.PlayerDamaged, id, null, (long)floor.TakenFromWarden, null, "boss");
                if (floor.Cleared && !finale)
                {
                    yield return Make(AchievementEvents.BossKilled, id, floor.Floor == 1 ? AchievementCatalogue.Warden : "boss_floor_" + floor.Floor);
                    yield return Make(AchievementEvents.FloorCompleted, id, id);
                }
                if (floor.Cleared && finale)
                    yield return Make(AchievementEvents.ExtractCompleted, id, "swarm", (long)floor.FloorSeconds);
                last = floor;
            }
            for (int i = 0; i < Evolutions(last); i++)
                yield return Make(AchievementEvents.WeaponEvolved, FloorIds[0]);
            yield return Make(AchievementEvents.RunEnded, FloorIds[0], last.Outcome == DescentSimulation.FoundryOutcome.Died ? "death" : "end");
        }

        private static int Evolutions(DescentSimulation.FoundryResult last) => Math.Max(0, last.Evolutions);

        // What the simulation's events can reach: the rest read hits, kills, statuses or inputs the results do not hold.
        internal static readonly HashSet<string> Measured = new HashSet<string>(StringComparer.Ordinal)
        {
            "ach_vanguard_first_shift", "ach_vanguard_no_easy_debt", "ach_vanguard_the_unbroken_watch", "ach_first_footstep",
            "ach_a_better_bargain", "ach_what_could_go_wrong", "ach_no_more_waiting", "ach_upward_bound", "ach_one_more_page",
            "ach_a_quiet_bell", "ach_another_tomorrow", "ach_found_not_bought"
        };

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
            string[] cohortNames = { "careful", "first-card", "clumsy" };
            var rows = new List<(string cohort, string hero, string id, List<int> runs, List<float> minutes)>();
            foreach (string cohortName in cohortNames)
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
            {
                AutopilotCohort cohort = AutopilotCohort.Cohorts.First(c => c.Name == cohortName);
                DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, DescentSimulation.FinaleFloor, realism);
                var earned = new Dictionary<string, (int run, float minutes)>[players];
                Parallel.For(0, players, options, p =>
                {
                    var engine = new AchievementEngine(catalogue);
                    var at = new Dictionary<string, (int, float)>(StringComparer.Ordinal);
                    float played = 0;
                    for (int r = 0; r < runs; r++)
                    {
                        int seed = 1 + p * runs + r;
                        DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, seed, levers);
                        for (DescentSimulation.FoundryResult f = run; f != null; f = f.NextFloor)
                            played += Math.Max(0, f.FloorSeconds);
                        foreach (AchievementEvent e in Events(run, $"p{p}-r{r}", hero.Id))
                            foreach (string id in engine.Feed(e))
                                at[id] = (r + 1, played / 60f);
                    }
                    earned[p] = at;
                });
                foreach (AchievementDefinition d in catalogue.Where(d => Measured.Contains(d.Id) && (d.HeroId == null || d.HeroId == hero.Id)))
                {
                    var got = earned.Where(e => e.ContainsKey(d.Id)).Select(e => e[d.Id]).ToList();
                    rows.Add((cohortName, hero.Id, d.Id, got.Select(g => g.run).ToList(), got.Select(g => g.minutes).ToList()));
                }
                TestContext.Progress.WriteLine($"{cohortName} {hero.Id} done");
            }
            var md = new StringBuilder();
            md.AppendLine($"{players} simulated players a hero and cohort, {runs} runs each (today's climb, {realismWord} hands). " +
                          "Run: the median run the achievement came in, among the players who earned it; minutes: the simulated play " +
                          "time by then (the owner plays a floor in 7-9 minutes against the pilots' 4-5, so a person's is about 1.7 times).").AppendLine();
            md.AppendLine("| Achievement | Hero | Cohort | Earned by | Median run | Median minutes |");
            md.AppendLine("|---|---|---|---|---|---|");
            foreach (var row in rows.OrderBy(r => r.id, StringComparer.Ordinal).ThenBy(r => r.hero).ThenBy(r => Array.IndexOf(cohortNames, r.cohort)))
            {
                var sortedRuns = row.runs.OrderBy(x => x).ToList();
                var sortedMinutes = row.minutes.OrderBy(x => x).ToList();
                md.AppendLine($"| {row.id} | {row.hero} | {row.cohort} | {row.runs.Count} of {players} | " +
                              (sortedRuns.Count > 0 ? sortedRuns[sortedRuns.Count / 2].ToString(CultureInfo.InvariantCulture) : "-") + " | " +
                              (sortedMinutes.Count > 0 ? sortedMinutes[sortedMinutes.Count / 2].ToString("0", CultureInfo.InvariantCulture) : "-") + " |");
            }
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "achievements");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "achievements-earned.md"), md.ToString());
            TestContext.Progress.WriteLine(md.ToString());
        }
    }
}
