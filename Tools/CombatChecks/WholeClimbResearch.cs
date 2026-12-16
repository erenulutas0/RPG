using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 29, docs/77: the whole game read once. Until now each part was measured alone; here the six-stage climb
    // runs with everything built and switched on together - the six heroes (the Riftblade and docs/69's three on the roster,
    // so the shared weapons join the pool, docs/70), skills 1-3, docs/71's placed floors with their own bosses and the
    // Astronomer, docs/72's crowds on floors 4 and 5, tiered - for four cohorts with a human's hands.
    //   WHOLE_SEEDS (2000), WHOLE_FIRST (1), FOUNDRY_PARALLEL (9), FOUNDRY_REALISM (typical), FOUNDRY_OUT; WHOLE_COHORTS;
    //   WHOLE_LEVER (none, or a word of Levers' list below, for the worst five's trials).
    [Explicit("docs/77 task 29: the whole climb; run it by name.")]
    public sealed class WholeClimbResearch
    {
        private static int Setting(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

        internal static DescentSimulation.FoundryHero[] Heroes() => new[]
        {
            DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist(), DescentSimulation.Riftblade(),
            DescentSimulation.Bastion(), DescentSimulation.Voltwright(), DescentSimulation.Beaconkeeper()
        };

        // Everything on: NewFloorEnemiesResearch's "all" (docs/72) on docs/71's placed, tiered climb with its bosses, the
        // six heroes' roster (the shared weapons with them) and skills 1-3. `lever` tries one change (docs/77 section 6).
        internal static DescentSimulation.FoundryLevers Levers(AutopilotCohort cohort, PilotRealism realism, string lever)
        {
            DescentSimulation.FoundryLevers levers = NewFloorEnemiesResearch.Levers(cohort, DescentSimulation.PlacedFinaleFloor, realism, "all");
            levers = levers.Copy("whole" + (lever == "none" ? "" : "-" + lever));
            levers.RiftbladeOnRoster = true;
            levers.NewHeroesOnRoster = new[] { BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };
            levers.Skills = 3;
            levers.LogsPicks = false;
            ApplyLever(levers, lever);
            return levers;
        }

        // The worst five's trial levers (filled in once the first read names them; "none" is today's).
        internal static void ApplyLever(DescentSimulation.FoundryLevers levers, string lever)
        {
            switch (lever)
            {
                case "none":
                    return;
                // The floor-1 Warden's fight is short of its 45-65 s band (P50 38 s): its health share x1.3.
                case "warden-health":
                    levers.WardenHealthShare = DescentSimulation.FloorOneGateShare * 1.3f;
                    return;
                // The Bastion forgives the clumsy far more than the Vanguard does (92 % against 36 %): Retort's share x0.7.
                case "retort":
                    return; // the hero's kit: HeroLever
                // The Gravity Anvil is a must-pick (+27.6 points held against not): its daze halved.
                case "anvil-daze":
                    levers.AnvilDazeSeconds = GravityAnvilRule.DazeSeconds * 0.5f;
                    return;
                default:
                    throw new ArgumentException("No such lever: " + lever);
            }
        }

        // A trial lever that lives on the hero rather than the run: Retort's share is the Bastion's kit's.
        internal static void HeroLever(DescentSimulation.FoundryHero hero, string lever)
        {
            if (lever == "retort" && hero.Kit != null && hero.Id == BastionRule.HeroId)
                hero.Kit.RetortShare = BastionRule.RetortShare * 0.7f;
        }

        internal sealed class Climb
        {
            public string Hero, Cohort, Weapons, Tomes, Killer, DeathPhase;
            public int Seed, Reached, DiedOn, Level;
            public bool Done;
            public float[] FloorSeconds = new float[DescentSimulation.PlacedFinaleFloor];
            public float[] BossSeconds = new float[DescentSimulation.PlacedFinaleFloor];
            public float Total;
        }

        internal static Climb Read(DescentSimulation.FoundryResult first, string hero, string cohort, int seed)
        {
            var climb = new Climb { Hero = hero, Cohort = cohort, Seed = seed };
            for (int i = 0; i < climb.BossSeconds.Length; i++)
            {
                climb.FloorSeconds[i] = -1f;
                climb.BossSeconds[i] = -1f;
            }
            DescentSimulation.FoundryResult last = first;
            for (DescentSimulation.FoundryResult floor = first; floor != null; floor = floor.NextFloor)
            {
                int i = floor.Floor - 1;
                if (i >= 0 && i < climb.FloorSeconds.Length)
                {
                    climb.FloorSeconds[i] = floor.FloorSeconds;
                    climb.BossSeconds[i] = floor.BossSeconds;
                }
                climb.Total += floor.FloorSeconds;
                climb.Reached = floor.Floor;
                last = floor;
            }
            climb.Done = last.Floor == DescentSimulation.PlacedFinaleFloor && last.Cleared;
            if (last.Outcome == DescentSimulation.FoundryOutcome.Died)
            {
                climb.DiedOn = last.Floor;
                climb.Killer = last.Killer ?? "(unknown)";
                climb.DeathPhase = last.DeathPhase ?? "";
            }
            climb.Level = last.Level;
            climb.Weapons = last.Weapons ?? "";
            climb.Tomes = last.Tomes ?? "";
            return climb;
        }

        [Test]
        public void TheWholeClimb()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int seeds = Setting("WHOLE_SEEDS", 2000);
            int first = Setting("WHOLE_FIRST", 1);
            Assert.That(first >= 1 && first + seeds - 1 <= 2000, Is.True, "an exploration: seeds 1-2000 only (docs/56 rule 1)");
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            string cohortWord = Environment.GetEnvironmentVariable("WHOLE_COHORTS") ?? "careful,standing,first-card,clumsy";
            List<AutopilotCohort> cohorts = AutopilotCohort.Cohorts.Where(c => cohortWord.Split(',').Select(w => w.Trim()).Contains(c.Name)).ToList();
            string lever = Environment.GetEnvironmentVariable("WHOLE_LEVER") ?? "none";
            var options = new ParallelOptions { MaxDegreeOfParallelism = Setting("FOUNDRY_PARALLEL", 9) };
            int[] seedList = FoundryBatch.Seeds(first, seeds);
            var climbs = new List<Climb>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (DescentSimulation.FoundryHero hero in Heroes())
            foreach (AutopilotCohort cohort in cohorts)
            {
                HeroLever(hero, lever);
                DescentSimulation.FoundryLevers levers = Levers(cohort, realism, lever);
                var played = new Climb[seedList.Length];
                Parallel.For(0, seedList.Length, options, i => played[i] = Read(DescentSimulation.RunFoundry(hero, seedList[i], levers), hero.Id, cohort.Name, seedList[i]));
                climbs.AddRange(played);
                TestContext.Progress.WriteLine($"{hero.Name} {cohort.Name}: {watch.Elapsed.TotalMinutes:0.0} min");
            }
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "whole-climb");
            Directory.CreateDirectory(output);
            string tag = lever == "none" ? "" : lever + "-";
            File.WriteAllText(Path.Combine(output, tag + "whole-climb.csv"), Csv(climbs));
            File.WriteAllText(Path.Combine(output, tag + "whole-climb.md"), Report(climbs, cohorts, first, seeds, realismWord, lever, watch.Elapsed.TotalMinutes));
            Assert.That(climbs.Count, Is.GreaterThan(0));
        }

        private static string Csv(List<Climb> climbs)
        {
            var csv = new StringBuilder("hero,cohort,seed,done,reached,died_on,killer,phase,level,total_s," +
                                        string.Join(",", Enumerable.Range(1, DescentSimulation.PlacedFinaleFloor).Select(f => $"floor{f}_s,boss{f}_s")) +
                                        ",weapons,tomes\n");
            foreach (Climb c in climbs)
            {
                csv.Append($"{c.Hero},{c.Cohort},{c.Seed},{(c.Done ? 1 : 0)},{c.Reached},{c.DiedOn},{c.Killer},{c.DeathPhase},{c.Level},{c.Total:0.0},");
                csv.Append(string.Join(",", Enumerable.Range(0, DescentSimulation.PlacedFinaleFloor).Select(i => $"{c.FloorSeconds[i]:0.0},{c.BossSeconds[i]:0.0}")));
                csv.Append($",\"{c.Weapons}\",\"{c.Tomes}\"\n");
            }
            return csv.ToString();
        }

        private static string P(double share) => (share * 100).ToString("0.0", CultureInfo.InvariantCulture) + " %";

        private static string T(double seconds) => seconds < 0 ? "-" : $"{(int)(seconds / 60)}:{(int)(seconds % 60):00}";

        private static double Quantile(List<float> values, double q)
        {
            if (values.Count == 0)
                return -1;
            values.Sort();
            return values[Math.Min(values.Count - 1, (int)(q * values.Count))];
        }

        private static string Report(List<Climb> climbs, List<AutopilotCohort> cohorts, int first, int seeds, string realism, string lever, double minutes)
        {
            var md = new StringBuilder();
            string[] heroes = climbs.Select(c => c.Hero).Distinct().ToArray();
            md.AppendLine($"Seeds {first}-{first + seeds - 1}, {heroes.Length} heroes x {cohorts.Count} cohorts, {realism} hands, lever `{lever}`: " +
                          $"{climbs.Count:N0} climbs in {minutes:0} minutes.").AppendLine();

            md.AppendLine("#### Completion (the finale cleared)").AppendLine();
            md.AppendLine("| Hero | " + string.Join(" | ", cohorts.Select(c => c.Name)) + " | all |");
            md.AppendLine("|---|" + string.Join("|", cohorts.Select(_ => "---")) + "|---|");
            foreach (string hero in heroes)
            {
                var mine = climbs.Where(c => c.Hero == hero).ToList();
                md.AppendLine($"| {hero} | " + string.Join(" | ", cohorts.Select(co => P(mine.Where(c => c.Cohort == co.Name).Average(c => c.Done ? 1.0 : 0.0)))) +
                              $" | {P(mine.Average(c => c.Done ? 1.0 : 0.0))} |");
            }
            md.AppendLine();

            md.AppendLine("#### Where the climbs end: deaths by floor, of all climbs").AppendLine();
            md.AppendLine("| Cohort | " + string.Join(" | ", Enumerable.Range(1, DescentSimulation.PlacedFinaleFloor).Select(f => $"floor {f}")) + " | timed out or stopped | done |");
            md.AppendLine("|---|" + string.Join("|", Enumerable.Range(1, DescentSimulation.PlacedFinaleFloor).Select(_ => "---")) + "|---|---|");
            foreach (AutopilotCohort co in cohorts)
            {
                var mine = climbs.Where(c => c.Cohort == co.Name).ToList();
                md.AppendLine($"| {co.Name} | " + string.Join(" | ", Enumerable.Range(1, DescentSimulation.PlacedFinaleFloor).Select(f => P(mine.Count(c => c.DiedOn == f) / (double)mine.Count))) +
                              $" | {P(mine.Count(c => !c.Done && c.DiedOn == 0) / (double)mine.Count)} | {P(mine.Count(c => c.Done) / (double)mine.Count)} |");
            }
            md.AppendLine();

            md.AppendLine("#### The ten deadliest killers (all deaths)").AppendLine();
            var deaths = climbs.Where(c => c.DiedOn > 0).ToList();
            md.AppendLine("| Killer | Deaths | Share | Floors |");
            md.AppendLine("|---|---|---|---|");
            foreach (var k in deaths.GroupBy(c => c.Killer).OrderByDescending(g => g.Count()).Take(10))
                md.AppendLine($"| {k.Key} | {k.Count():N0} | {P(k.Count() / (double)Math.Max(1, deaths.Count))} | " +
                              string.Join(", ", k.GroupBy(c => c.DiedOn).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}")) + " |");
            md.AppendLine();

            md.AppendLine("#### Lengths: floors (cleared) and boss fights, P50 / P90").AppendLine();
            md.AppendLine("| Floor | Floor P50 / P90 | Boss P50 / P90 | Cleared |");
            md.AppendLine("|---|---|---|---|");
            for (int f = 0; f < DescentSimulation.PlacedFinaleFloor; f++)
            {
                var floors = climbs.Where(c => c.Reached > f + 1 || (c.Reached == f + 1 && c.Done)).Select(c => c.FloorSeconds[f]).Where(s => s >= 0).ToList();
                var bosses = climbs.Where(c => c.Reached > f + 1 || (c.Reached == f + 1 && c.Done)).Select(c => c.BossSeconds[f]).Where(s => s >= 0).ToList();
                md.AppendLine($"| {f + 1} | {T(Quantile(floors, 0.5))} / {T(Quantile(floors, 0.9))} | {T(Quantile(bosses, 0.5))} / {T(Quantile(bosses, 0.9))} | {floors.Count:N0} |");
            }
            var whole = climbs.Where(c => c.Done).Select(c => c.Total).ToList();
            md.AppendLine().AppendLine($"The whole climb, done ones: P50 {T(Quantile(whole, 0.5))}, P90 {T(Quantile(whole, 0.9))}.").AppendLine();

            md.AppendLine("#### Weapons and tomes held at the end, and winning").AppendLine();
            md.AppendLine("| Held | Climbs holding it | Their completion | Climbs without | Their completion | Gap |");
            md.AppendLine("|---|---|---|---|---|---|");
            foreach ((string name, Func<Climb, string> field) in new (string, Func<Climb, string>)[] { ("weapon", c => c.Weapons), ("tome", c => c.Tomes) })
            {
                var items = climbs.SelectMany(c => Items(field(c))).Distinct().OrderBy(x => x, StringComparer.Ordinal);
                foreach (string item in items)
                {
                    var with = climbs.Where(c => Items(field(c)).Contains(item)).ToList();
                    var without = climbs.Where(c => !Items(field(c)).Contains(item)).ToList();
                    if (with.Count < 50 || without.Count == 0)
                        continue;
                    double a = with.Average(c => c.Done ? 1.0 : 0.0), b = without.Average(c => c.Done ? 1.0 : 0.0);
                    md.AppendLine($"| {name} {item} | {with.Count:N0} | {P(a)} | {without.Count:N0} | {P(b)} | {((a - b) * 100).ToString("+0.0;-0.0", CultureInfo.InvariantCulture)} |");
                }
            }
            md.AppendLine();
            return md.ToString();
        }

        // The ids in a result's "id level, id level" text.
        private static HashSet<string> Items(string text) =>
            new HashSet<string>((text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim().Split(' ')[0]).Where(p => p.Length > 0));
    }
}
