using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Cryptforge.Core;
using Cryptforge.Progression.Trials;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/89: how often each trial of the day is met in one try by a player with nothing of its own - no gear, no relic,
    // skill 1 alone, the Forged tier - on the first map alone, with a typical human's hands. Explicit; a part at a time:
    //
    //   TRIAL_KINDS=trial_glass_hammer,trial_iron_shell TRIAL_SEEDS=100 TRIAL_FIRST_SEED=1 TRIAL_OUT=E:/lead-tmp/next/daily
    //   dotnet test Tools/CombatChecks -c Release --filter "FullyQualifiedName~DailyTrialResearch"
    //
    // Also optional: TRIAL_FLOORS (1; 4 plays the whole shipped climb), TRIAL_COHORTS (careful,first-card,clumsy),
    // TRIAL_PARALLEL (4). "plain" among the kinds is the kind's hero without a trial, for comparison ("plain-ilya" hers). Seeds
    // are plain numbers, not days: a day's own seed is one more draw of the same rules.
    [Explicit("The trial of the day's odds: run it by name.")]
    public sealed class DailyTrialResearch
    {
        [Test]
        public void HowOftenEachTrialIsMet()
        {
            string[] names = List("TRIAL_KINDS", "plain,plain-ilya," + string.Join(",", TrialCatalogue.All.Select(k => k.Id)));
            string[] cohorts = List("TRIAL_COHORTS", "careful,first-card,clumsy");
            int count = Setting("TRIAL_SEEDS", 60), first = Setting("TRIAL_FIRST_SEED", 1), floors = Setting("TRIAL_FLOORS", 1);
            var parallel = new ParallelOptions { MaxDegreeOfParallelism = Setting("TRIAL_PARALLEL", 4) };
            string output = Environment.GetEnvironmentVariable("TRIAL_OUT") ?? Path.GetTempPath();
            Directory.CreateDirectory(output);
            var csv = new StringBuilder("kind,cohort,seed,floor1,seconds,foes,captains,burn,gold,level,evolutions,altars,health,maximum,completed,skill,pit,chests\n");
            var table = new StringBuilder("| Kind | Cohort | Runs | First map cleared | Goals met in one try |\n|---|---|---|---|---|\n");
            foreach (string name in names)
            {
                TrialKind kind = TrialCatalogue.Find(name);
                foreach (string cohort in cohorts)
                {
                    DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(AutopilotCohort.Cohorts.First(c => c.Name == cohort),
                        floors, PilotRealism.Typical());
                    var runs = new DescentSimulation.FoundryResult[count];
                    Parallel.For(0, count, parallel, i => runs[i] = DescentSimulation.RunFoundry(
                        kind != null ? DescentSimulation.TrialHero(kind)
                            : name == "plain-ilya" ? DescentSimulation.CinderArcanist() : DescentSimulation.Vanguard(),
                        first + i, levers, DescentSimulation.TrialFloor(kind)));
                    foreach (DescentSimulation.FoundryResult r in runs)
                    {
                        DescentSimulation.FoundryResult last = r;
                        while (last.NextFloor != null)
                            last = last.NextFloor;
                        csv.AppendLine(string.Join(",", name, cohort, r.Seed, r.Cleared ? 1 : 0, N(r.FloorSeconds), r.Kills.Count,
                            r.Kills.Count(k => k.Kind == "Grunt Captain"),
                            r.Kills.Count(k => k.By == DescentSimulation.FoundryKill.KilledByBurn), r.GoldAtEnd, r.Level, r.Evolutions,
                            r.AltarsTaken, N(r.HeroHealth), N(r.HeroMaximum), last.Floor == 4 && last.WalkedOut ? 1 : 0,
                            r.Kills.Count(k => k.By == DescentSimulation.FoundryKill.KilledByAbility),
                            r.Kills.Count(k => k.By == DescentSimulation.FoundryKill.KilledByPit), r.ChestsOpened));
                    }
                    table.AppendLine(Row(name, cohort, kind, runs));
                }
            }
            string file = Path.Combine(output, $"trials-{names[0]}-{first}-{floors}");
            File.WriteAllText(file + ".csv", csv.ToString());
            File.WriteAllText(file + ".md", table.ToString());
        }

        // The calendar's own days, each on its own seed and with its own goal: how many of the three cohorts meet it in one try.
        // A day's seed is the same for every try, so a day no cohort meets is looked at by hand (it is listed).
        //   TRIAL_FIRST_DAY=355 (2026-12-22) TRIAL_DAYS=400
        [Test]
        public void EveryDayOfTheCalendarCanBeMet()
        {
            int first = Setting("TRIAL_FIRST_DAY", 355), days = Setting("TRIAL_DAYS", 400);
            string[] cohorts = { "careful", "first-card", "clumsy" };
            var met = new bool[days, cohorts.Length];
            Parallel.For(0, days * cohorts.Length, new ParallelOptions { MaxDegreeOfParallelism = Setting("TRIAL_PARALLEL", 4) }, i =>
            {
                DailyTrial trial = TrialCalendar.For(first + i / cohorts.Length);
                met[i / cohorts.Length, i % cohorts.Length] = Met(trial.Objective, DescentSimulation.RunFoundry(
                    DescentSimulation.TrialHero(trial.Kind), trial.Seed, FoundryCohorts.Levers(AutopilotCohort.Cohorts.First(c =>
                        c.Name == cohorts[i % cohorts.Length]), 1, PilotRealism.Typical()), DescentSimulation.TrialFloor(trial.Kind)));
            });
            var report = new StringBuilder();
            var byCount = new int[cohorts.Length + 1];
            for (int day = 0; day < days; day++)
            {
                int count = Enumerable.Range(0, cohorts.Length).Count(c => met[day, c]);
                byCount[count]++;
                DailyTrial trial = TrialCalendar.For(first + day);
                if (count == 0)
                    report.AppendLine($"{trial.Day} {trial.Kind.Id} {trial.Objective.Goal} {trial.Objective.Target} {trial.Seed}");
            }
            report.Insert(0, $"days {days} from {first}; met by 0/1/2/3 cohorts: {string.Join("/", byCount)}\n");
            string output = Environment.GetEnvironmentVariable("TRIAL_OUT") ?? Path.GetTempPath();
            File.WriteAllText(Path.Combine(output, $"trial-days-{first}-{days}.txt"), report.ToString());
            Assert.That(byCount[0], Is.LessThanOrEqualTo(days / 50), report.ToString());
        }

        // Whether a floor-1 run met the goal, as TrialProgress reads the scene's: at any moment, a death after it or not.
        internal static bool Met(TrialObjective objective, DescentSimulation.FoundryResult r)
        {
            switch (objective.Goal)
            {
                case TrialGoal.ClearFoundry: return r.Cleared;
                case TrialGoal.ClearHealthy: return r.Cleared && r.HeroHealth * 100f >= r.HeroMaximum * objective.Target;
                case TrialGoal.FellFoes: return r.Kills.Count >= objective.Target;
                case TrialGoal.SkillFoes:
                    return r.Kills.Count(k => k.By == DescentSimulation.FoundryKill.KilledByAbility) >= objective.Target;
                case TrialGoal.PitFoes:
                    return r.Kills.Count(k => k.By == DescentSimulation.FoundryKill.KilledByPit) >= objective.Target;
                case TrialGoal.FellCaptains: return r.Kills.Count(k => k.Kind == "Grunt Captain") >= objective.Target;
                case TrialGoal.GatherGold: return r.GoldAtEnd >= objective.Target;
                case TrialGoal.ReachLevel: return r.Level >= objective.Target;
                case TrialGoal.OpenChests: return r.ChestsOpened >= objective.Target;
                default: throw new ArgumentOutOfRangeException(nameof(objective));
            }
        }

        // A row of docs/89's table: the first map cleared, and each goal met, in one try.
        private static string Row(string name, string cohort, TrialKind kind, DescentSimulation.FoundryResult[] runs)
        {
            string Share(Func<DescentSimulation.FoundryResult, bool> met) =>
                N(100f * runs.Count(met) / runs.Length) + " %";
            string goals = kind == null ? "-" : string.Join("; ", kind.Objectives.Select(o => $"{o.Goal} {o.Target}: {Share(r => Met(o, r))}"));
            return $"| {name} | {cohort} | {runs.Length} | {Share(r => r.Cleared)} | {goals} |";
        }

        private static string N(float value) => value.ToString("0.#", CultureInfo.InvariantCulture);

        private static int Setting(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), out int value) && value > 0 ? value : fallback;

        private static string[] List(string name, string fallback) =>
            (Environment.GetEnvironmentVariable(name) is string set && set.Length > 0 ? set : fallback)
            .Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
    }
}
