using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B5 measured: the Foundry's open floor (FoundryLevers.OpenFloor, DescentSimulation.OpenMap.cs) against the
    // shipped climb, both heroes, every cohort, a human's hands, on the exploration seeds 1-2000 only (docs/56 rule 1: an
    // exploration spends no confirmation block). Each variant plays the whole climb - floor 1 on the open map then its Forge
    // and Warden, floors 2-3 and the finale as today - on the same seeds as the shipped climb, so every row reads against
    // today:
    //
    // - power parity at the Warden (docs/65 7.2, the design's section A): the level, the picks earned (the level's offers and
    //   the bonus ones), the health share, and the Warden's fight - its length and whether it fell - against the shipped
    //   climb's own at today's gate;
    // - floor 1's time and the climb's, P10 / P50 / P90 (the design: a floor about 4:30, a climb of 13-16 minutes);
    // - the phase itself: its length, the key or the Bell, the objectives taken, the jumps, the experience by source;
    // - deaths by place; the chest scene's seconds from the shortcut's landing to the first strike, a role;
    // - the exploit pilots' income a minute against the careful pilot's (reported, never gated).
    //
    // The variants: the open floor on the seed's layout (OpenMapLayouts.ForSeed) and on each of the owner's three, and lever
    // sweeps of OpenPhaseLevers on the seed's layout - the Bell, the Keeper's time, the horde's experience share. Nothing is
    // tuned here; B6 reads this and tunes.
    //
    // Explicit, so a plain `dotnet test` skips it:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~OpenMapResearch.TheOpenMapProbe"
    //
    // Environment, all optional: FOUNDRY_SEEDS (200), FOUNDRY_FIRST_SEED (1; the probe refuses a seed past 2000),
    // FOUNDRY_PARALLEL (half the processors), FOUNDRY_OUT (the repository's TestResults), FOUNDRY_FLOORS (4: the climb),
    // OPEN_VARIANTS (comma separated variant keys; "all" by default), OPEN_COHORTS (comma separated cohort names; all five),
    // OPEN_EXPLOITS (comma separated exploit keys, "none" for none; all three by default), FOUNDRY_REALISM (typical by
    // default; "none" for the frame-perfect pilot). Writes open-map-probe.md and a row a run in open-map-probe.csv.
    //
    // docs/65 B6's fitting adds, all optional: OPEN_PHASE (a lever set every open variant and exploit pilot starts from, as
    // "Field=value,Field=value" over OpenPhaseLevers' fields or the short names below; OpenPhaseRule's defaults when unset),
    // OPEN_SWEEP (more variants, "key:Field=value,...;key:..."), OPEN_SHIPPED ("0" skips the shipped climb, for a sweep read
    // against an earlier run's), OPEN_EXPLOIT_VARIANTS (the variant keys the exploit pilots play on, "open" by default; on
    // another variant an exploit's key is "<exploit>@<variant>"). Short names: xp (HordeExperienceShare), pays
    // (HordePaysAfterBellSeconds), topup (StairTopUpPerSecond), keeperxp (KeeperExperienceShare), mend (ForgeMendFraction),
    // chest (ChestHealFraction), bell (BellSeconds), keeper (KeeperSeconds), crategold (CrateGold), secretgold (SecretGold).
    // OPEN_VARIANTS=none plays only OPEN_SWEEP's.
    [Explicit("docs/65 B5's measurement: run it by name.")]
    public sealed class OpenMapResearch
    {
        private sealed class Variant
        {
            public string Key;
            public string What;
            public string Group;
            public Func<DescentSimulation.FoundryLevers, DescentSimulation.FoundryLevers> Shape;
        }

        private static OpenPhaseLevers Phase(Action<OpenPhaseLevers> set)
        {
            OpenPhaseLevers levers = BasePhase();
            set(levers);
            levers.Check();
            return levers;
        }

        // OPEN_PHASE's lever set (OpenPhaseRule's defaults when unset), every open variant's start.
        private static OpenPhaseLevers BasePhase() => Levers(new OpenPhaseLevers(), Environment.GetEnvironmentVariable("OPEN_PHASE"));

        private static readonly Dictionary<string, string> ShortNames = new Dictionary<string, string>
        {
            { "xp", nameof(OpenPhaseLevers.HordeExperienceShare) },
            { "pays", nameof(OpenPhaseLevers.HordePaysAfterBellSeconds) },
            { "topup", nameof(OpenPhaseLevers.StairTopUpPerSecond) },
            { "keeperxp", nameof(OpenPhaseLevers.KeeperExperienceShare) },
            { "mend", nameof(OpenPhaseLevers.ForgeMendFraction) },
            { "chest", nameof(OpenPhaseLevers.ChestHealFraction) },
            { "bell", nameof(OpenPhaseLevers.BellSeconds) },
            { "keeper", nameof(OpenPhaseLevers.KeeperSeconds) },
            // docs/65 7.6, the owner's answer 3: the caches' gold a drop.
            { "crategold", nameof(OpenPhaseLevers.CrateGold) },
            { "secretgold", nameof(OpenPhaseLevers.SecretGold) }
        };

        // A lever set from "Field=value,Field=value" (OpenPhaseLevers' public fields by name, or a short name) on a copy.
        private static OpenPhaseLevers Levers(OpenPhaseLevers start, string spec)
        {
            OpenPhaseLevers levers = start.Copy();
            if (string.IsNullOrWhiteSpace(spec))
                return levers;
            foreach (string part in spec.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0))
            {
                string[] pair = part.Split('=');
                if (pair.Length != 2)
                    throw new ArgumentException("A lever is Field=value: " + part);
                string name = ShortNames.TryGetValue(pair[0].Trim(), out string full) ? full : pair[0].Trim();
                var field = typeof(OpenPhaseLevers).GetField(name);
                if (field == null)
                    throw new ArgumentException("OpenPhaseLevers has no " + name + ".");
                string value = pair[1].Trim();
                object parsed = field.FieldType == typeof(float) ? float.Parse(value, CultureInfo.InvariantCulture)
                    : field.FieldType == typeof(int) ? int.Parse(value, CultureInfo.InvariantCulture)
                    : field.FieldType == typeof(bool) ? bool.Parse(value)
                    : field.FieldType.IsEnum ? Enum.Parse(field.FieldType, value)
                    : throw new ArgumentException(name + "'s type is not swept.");
                field.SetValue(levers, parsed);
            }
            levers.Check();
            return levers;
        }

        private static IEnumerable<Variant> Variants()
        {
            string basis = Environment.GetEnvironmentVariable("OPEN_PHASE");
            yield return new Variant
            {
                Key = "open", Group = "layout",
                What = "the open floor as B3's rules and B5's pilot play it: the seed's layout (OpenMapLayouts.ForSeed), OpenPhaseRule's numbers" +
                       (string.IsNullOrWhiteSpace(basis) ? string.Empty : " with OPEN_PHASE's " + basis) + ", then the Forge, the Captain's post and the Warden as tuned today",
                Shape = levers => DescentSimulation.OpenFloorLevers(levers, null, "open", BasePhase())
            };
            foreach (string layout in new[] { "A", "B", "C" })
            {
                string key = "open-" + layout;
                string name = Cryptforge.Art.OpenMapLayouts.ByKey(layout).Name;
                yield return new Variant
                {
                    Key = key, Group = "layout", What = "open on layout " + layout + " (" + name + ") for every seed",
                    Shape = levers => DescentSimulation.OpenFloorLevers(levers, layout, key, BasePhase())
                };
            }
            foreach (float bell in new[] { 145f, 175f })
            {
                float b = bell;
                string key = "bell" + b.ToString("0", CultureInfo.InvariantCulture);
                yield return new Variant
                {
                    Key = key, Group = "sweep", What = "open with the Bell at " + Mmss(b) + " (OpenPhaseLevers.BellSeconds)",
                    Shape = levers => DescentSimulation.OpenFloorLevers(levers, null, key, Phase(p => p.BellSeconds = b))
                };
            }
            foreach (float keeper in new[] { 75f, 105f })
            {
                float k = keeper;
                string key = "keeper" + k.ToString("0", CultureInfo.InvariantCulture);
                yield return new Variant
                {
                    Key = key, Group = "sweep", What = "open with the Keeper at " + Mmss(k) + " (OpenPhaseLevers.KeeperSeconds)",
                    Shape = levers => DescentSimulation.OpenFloorLevers(levers, null, key, Phase(p => p.KeeperSeconds = k))
                };
            }
            foreach (float share in new[] { .3f, .4f, .5f })
            {
                float s = share;
                string key = "xp" + (s * 100f).ToString("0", CultureInfo.InvariantCulture);
                yield return new Variant
                {
                    Key = key, Group = "sweep",
                    What = "open with the phase's horde and Bell paying " + (s * 100f).ToString("0", CultureInfo.InvariantCulture) + " % of their experience (OpenPhaseLevers.HordeExperienceShare)",
                    Shape = levers => DescentSimulation.OpenFloorLevers(levers, null, key, Phase(p => p.HordeExperienceShare = s))
                };
            }
            // docs/65 B6: OPEN_SWEEP's variants, each a lever set on OPEN_PHASE's.
            string sweep = Environment.GetEnvironmentVariable("OPEN_SWEEP");
            if (string.IsNullOrWhiteSpace(sweep))
                yield break;
            foreach (string entry in sweep.Split(';').Select(e => e.Trim()).Where(e => e.Length > 0))
            {
                int colon = entry.IndexOf(':');
                string key = colon < 0 ? entry : entry.Substring(0, colon).Trim();
                string spec = colon < 0 ? string.Empty : entry.Substring(colon + 1);
                OpenPhaseLevers phase = Levers(BasePhase(), spec);
                yield return new Variant
                {
                    Key = key, Group = "fit", What = "open with " + (spec.Length == 0 ? "OPEN_PHASE's levers" : spec),
                    Shape = levers => DescentSimulation.OpenFloorLevers(levers, null, key, phase)
                };
            }
        }

        private sealed class Exploit
        {
            public string Key;
            public string What;
            public OpenMapPilot.Exploit Kind;
        }

        private static IEnumerable<Exploit> Exploits()
        {
            yield return new Exploit
            {
                Key = "camper", Kind = OpenMapPilot.Exploit.Camper,
                What = "sweeps every anvil, chest, crate and the secret, then stays " + OpenMapPilot.CampSeconds.ToString("0", CultureInfo.InvariantCulture) + " s past the Bell fighting the swarm where it stands"
            };
            yield return new Exploit
            {
                Key = "stair-waiter", Kind = OpenMapPilot.Exploit.StairWaiter,
                What = "walks to the stair at once and waits on it, fighting, until it opens"
            };
            yield return new Exploit
            {
                Key = "ledge-camper", Kind = OpenMapPilot.Exploit.LedgeCamper,
                What = "stands at the lip's take-off and drops into the chest's pocket whenever a follower comes within " + OpenMapPilot.HopReach.ToString("0", CultureInfo.InvariantCulture) + " units on foot, then walks back up by the ramp; leaves at the Bell"
            };
        }

        private sealed class Row
        {
            public string Variant;
            public string Hero;
            public string Cohort;
            public DescentSimulation.FoundryResult Run;
        }

        [Test]
        public void TheOpenMapProbe()
        {
            int seeds = Setting("FOUNDRY_SEEDS", 200);
            int first = Setting("FOUNDRY_FIRST_SEED", 1);
            Assert.That(first >= 1 && first + seeds - 1 <= 2000, Is.True,
                "B5's probe is an exploration: the seeds 1-2000 only (docs/56 rule 1), no confirmation block.");
            int parallel = Setting("FOUNDRY_PARALLEL", Math.Max(1, Environment.ProcessorCount / 2));
            int floors = Setting("FOUNDRY_FLOORS", DescentSimulation.FinaleFloor);
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            string variantWord = Environment.GetEnvironmentVariable("OPEN_VARIANTS") ?? "all";
            var variants = Variants().Where(v => variantWord == "all" || v.Group == "fit" ||
                variantWord.Split(',').Select(w => w.Trim()).Contains(v.Key)).ToList();
            bool playShipped = Environment.GetEnvironmentVariable("OPEN_SHIPPED") != "0";
            var exploitOn = (Environment.GetEnvironmentVariable("OPEN_EXPLOIT_VARIANTS") ?? "open").Split(',')
                .Select(w => w.Trim()).Where(w => w.Length > 0).ToList();
            string cohortWord = Environment.GetEnvironmentVariable("OPEN_COHORTS");
            var cohorts = AutopilotCohort.Cohorts.Where(c => string.IsNullOrEmpty(cohortWord) ||
                cohortWord.Split(',').Select(w => w.Trim()).Contains(c.Name)).ToList();
            string exploitWord = Environment.GetEnvironmentVariable("OPEN_EXPLOITS") ?? "all";
            var exploits = Exploits().Where(e => exploitWord == "all" ||
                exploitWord.Split(',').Select(w => w.Trim()).Contains(e.Key)).ToList();
            var heroes = new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() };
            int[] seedList = FoundryBatch.Seeds(first, seeds);

            var rows = new List<Row>();
            var options = new ParallelOptions { MaxDegreeOfParallelism = parallel };
            var started = DateTime.UtcNow;
            foreach (var hero in heroes)
            {
                foreach (AutopilotCohort cohort in cohorts)
                {
                    DescentSimulation.FoundryLevers shipped = FoundryCohorts.Levers(cohort, floors, realism);
                    var plays = new List<(string Key, DescentSimulation.FoundryLevers Levers)>();
                    if (playShipped)
                        plays.Add(("shipped", shipped));
                    foreach (Variant variant in variants)
                        plays.Add((variant.Key, Fit(variant.Shape(shipped), cohort, floors, realism)));
                    foreach (var play in plays)
                        rows.AddRange(Play(hero, cohort.Name, play.Key, play.Levers, seedList, options));
                }
                // The exploit pilots: the careful cohort's fight with their own objective rule, on the seed's layout - on `open`
                // (OPEN_PHASE's levers) and on each variant OPEN_EXPLOIT_VARIANTS names (as "<exploit>@<variant>").
                foreach (string on in exploitOn)
                {
                    Variant variant = variants.FirstOrDefault(v => v.Key == on);
                    if (variant == null && on != "open")
                        continue;
                    foreach (Exploit exploit in exploits)
                    {
                        string key = on == "open" ? exploit.Key : exploit.Key + "@" + on;
                        DescentSimulation.FoundryLevers start = FoundryCohorts.Levers(AutopilotCohort.Careful, floors, realism);
                        DescentSimulation.FoundryLevers levers = Fit(variant != null && on != "open"
                            ? variant.Shape(start)
                            : DescentSimulation.OpenFloorLevers(start, null, key, BasePhase()), AutopilotCohort.Careful, floors, realism);
                        levers.OpenFloorExploit = exploit.Kind;
                        rows.AddRange(Play(hero, AutopilotCohort.Careful.Name, key, levers, seedList, options));
                    }
                }
            }
            double minutes = (DateTime.UtcNow - started).TotalMinutes;

            File.WriteAllText(Path.Combine(output, "open-map-probe.md"),
                Report(rows, variants, exploits, cohorts, heroes, seedList, floors, realism, minutes));
            File.WriteAllText(Path.Combine(output, "open-map-probe.csv"), Csv(rows));
            Assert.That(rows.Count, Is.GreaterThan(0));
        }

        private static DescentSimulation.FoundryLevers Fit(DescentSimulation.FoundryLevers levers, AutopilotCohort cohort,
            int floors, PilotRealism realism)
        {
            levers.Cohort = cohort;
            levers.Floors = floors;
            levers.Realism = realism;
            return levers;
        }

        private static IEnumerable<Row> Play(DescentSimulation.FoundryHero hero, string cohort, string key,
            DescentSimulation.FoundryLevers levers, int[] seeds, ParallelOptions options)
        {
            var results = new DescentSimulation.FoundryResult[seeds.Length];
            Parallel.For(0, seeds.Length, options, i =>
            {
                DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, seeds[i], levers);
                // The report reads no kill or weapon log: let them go, so 25,000 climbs fit in memory.
                for (DescentSimulation.FoundryResult floor = run; floor != null; floor = floor.NextFloor)
                {
                    floor.Kills.Clear();
                    floor.Kills.TrimExcess();
                }
                results[i] = run;
            });
            return results.Select(r => new Row { Variant = key, Hero = hero.Id, Cohort = cohort, Run = r });
        }

        // One seed's open floor traced, as OutworksResearch.OneOutworksRunTraced: OPEN_TRACE_HERO (hero_vanguard or
        // hero_cinder_arcanist), OPEN_TRACE_SEED (1), OPEN_TRACE_COHORT (careful), OPEN_TRACE_LAYOUT (A, B, C; the seed's by
        // default), OPEN_TRACE_EXPLOIT (camper, stair-waiter, ledge-camper; none by default), FOUNDRY_REALISM (none by
        // default), FOUNDRY_FLOORS (1), into FOUNDRY_OUT as open-map-trace-<hero>-<cohort>-<layout>-<seed>.txt.
        [Test]
        public void OneOpenMapRunTraced()
        {
            string heroId = Environment.GetEnvironmentVariable("OPEN_TRACE_HERO") ?? "hero_vanguard";
            int seed = Setting("OPEN_TRACE_SEED", 1);
            string cohortName = Environment.GetEnvironmentVariable("OPEN_TRACE_COHORT") ?? "careful";
            string layout = Environment.GetEnvironmentVariable("OPEN_TRACE_LAYOUT");
            string exploitWord = Environment.GetEnvironmentVariable("OPEN_TRACE_EXPLOIT");
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            DescentSimulation.FoundryHero hero = heroId == "hero_cinder_arcanist"
                ? DescentSimulation.CinderArcanist()
                : DescentSimulation.Vanguard();
            AutopilotCohort.TryNamed(cohortName, out AutopilotCohort cohort);
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM");
            DescentSimulation.FoundryLevers levers = DescentSimulation.OpenFloorLevers(
                FoundryCohorts.Levers(cohort ?? AutopilotCohort.Careful, Setting("FOUNDRY_FLOORS", 1), PilotRealism.Named(realismWord)),
                string.IsNullOrEmpty(layout) ? null : layout);
            Exploit exploit = Exploits().FirstOrDefault(e => e.Key == exploitWord);
            if (exploit != null)
                levers.OpenFloorExploit = exploit.Kind;
            var lines = new List<string>();
            DescentSimulation.FoundryResult result = DescentSimulation.RunFoundry(hero, seed, levers, trace: lines.Add);
            lines.Add(FormattableString.Invariant($"{result.FloorSeconds:0.000} end {result.Outcome} layout={result.OpenLayout} level={result.Level} open={result.OpenSeconds:0.0} key={result.KeyUsed} bell={result.BellRung} escape={result.BellEscapeSeconds:0.0} anvils={result.AnvilsCaptured} chests={result.OpenChests} crates={result.OpenCrates} secret={result.OpenSecret} challenge={result.OpenChallenge} keeper={result.KeeperKilled} pads={result.PadLaunches} jumps={result.Jumps} edge_stops={result.JumpEdgeStops} level_at_warden={result.LevelAtGate} picks_at_warden={result.PicksAtGate} warden={result.WardenSeconds:0.0} death={result.DeathPhase}"));
            for (DescentSimulation.FoundryResult floor = result.NextFloor; floor != null; floor = floor.NextFloor)
                lines.Add(FormattableString.Invariant($"floor {floor.Floor}: {floor.FloorSeconds:0.000} end {floor.Outcome} level={floor.Level}"));
            string name = $"open-map-trace-{heroId}-{(exploit != null ? exploit.Key : cohortName)}-{result.OpenLayout}-{seed}.txt";
            File.WriteAllLines(Path.Combine(output, name), lines);
            Assert.That(lines.Count, Is.GreaterThan(1));
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The report
        // ---------------------------------------------------------------------------------------------------------------

        private static IEnumerable<DescentSimulation.FoundryResult> Floors(DescentSimulation.FoundryResult run)
        {
            for (DescentSimulation.FoundryResult floor = run; floor != null; floor = floor.NextFloor)
                yield return floor;
        }

        private static bool Climbed(DescentSimulation.FoundryResult run, int floors)
        {
            var all = Floors(run).ToList();
            return all.Count == floors && all.All(f => f.Outcome == DescentSimulation.FoundryOutcome.Cleared);
        }

        private static float ClimbSeconds(DescentSimulation.FoundryResult run) => Floors(run).Sum(f => f.FloorSeconds);

        private static float Percentile(IReadOnlyList<float> values, float p)
        {
            if (values.Count == 0)
                return float.NaN;
            var sorted = values.OrderBy(v => v).ToList();
            float index = p * (sorted.Count - 1);
            int low = (int)Math.Floor(index);
            int high = Math.Min(sorted.Count - 1, low + 1);
            return sorted[low] + (sorted[high] - sorted[low]) * (index - low);
        }

        private static string F(float value, string format = "0") =>
            float.IsNaN(value) || float.IsInfinity(value) ? "-" : value.ToString(format, CultureInfo.InvariantCulture);

        private static string Mmss(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds))
                return "-";
            int whole = (int)Math.Round(seconds);
            return (whole / 60).ToString(CultureInfo.InvariantCulture) + ":" + (whole % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        private static string Pct(int count, int of) =>
            of == 0 ? "-" : (100f * count / of).ToString("0", CultureInfo.InvariantCulture) + "%";

        private static string Share(int count, int of) => of == 0 ? "-" : count + " (" + Pct(count, of) + ")";

        private static string P3(List<float> values, Func<float, string> format) =>
            values.Count == 0 ? "-" : $"{format(Percentile(values, .1f))} / {format(Percentile(values, .5f))} / {format(Percentile(values, .9f))}";

        private static float Mean(IEnumerable<float> values)
        {
            var list = values.ToList();
            return list.Count == 0 ? float.NaN : list.Average();
        }

        private static List<DescentSimulation.FoundryResult> RunsOf(List<Row> rows, string hero, string cohort, string variant) =>
            rows.Where(r => r.Hero == hero && r.Cohort == cohort && r.Variant == variant).Select(r => r.Run).ToList();

        // The runs that cleared floor 1: their checkpoint's level and gold.
        private static List<DescentSimulation.FoundryResult> Checkpoint(IEnumerable<DescentSimulation.FoundryResult> runs) =>
            runs.Where(r => r.Outcome == DescentSimulation.FoundryOutcome.Cleared).ToList();

        private static string HeroName(string id) => id.Replace("hero_", string.Empty);

        // Where a run's climb ended in a death: the open phase, the Bell, the forge, the Warden (floor 1's boss), floor 1's
        // halls (shipped), floor 2, floor 3, the finale; null for a run that did not die.
        private static string DeathPlace(DescentSimulation.FoundryResult run)
        {
            foreach (DescentSimulation.FoundryResult floor in Floors(run))
            {
                if (floor.Outcome != DescentSimulation.FoundryOutcome.Died)
                    continue;
                if (floor.Floor == 1)
                {
                    string phase = floor.DeathPhase ?? string.Empty;
                    if (phase == DescentSimulation.OpenPhaseName)
                        return "open";
                    if (phase == DescentSimulation.OpenBellPhaseName)
                        return "open bell";
                    if (phase == "boss")
                        return "Warden";
                    if (phase == "forge" || phase == "exit")
                        return "forge/exit";
                    // docs/65 7.6: on the open floor the only room left after the swap that is no forge or boss is the
                    // Captain's post (its walk and its wave).
                    return floor.OpenLayout != null ? "open elite" : "floor 1 halls";
                }
                return floor.Floor == DescentSimulation.FinaleFloor ? "finale" : "floor " + floor.Floor;
            }
            return null;
        }

        private static readonly string[] Places = { "open", "open bell", "open elite", "floor 1 halls", "forge/exit", "Warden", "floor 2", "floor 3", "finale" };

        private static string Report(List<Row> rows, List<Variant> variants, List<Exploit> exploits, List<AutopilotCohort> cohorts,
            DescentSimulation.FoundryHero[] heroes, int[] seeds, int floors, PilotRealism realism, double minutes)
        {
            var text = new StringBuilder();
            text.AppendLine("## docs/65 B5: the open floor probe in the simulation");
            text.AppendLine();
            text.AppendLine($"Seeds {seeds.First()}-{seeds.Last()} (exploration; docs/56 rule 1), both heroes, cohorts {string.Join(", ", cohorts.Select(c => c.Name))}, " +
                            $"{(realism != null ? realism.Name + " hands" : "the frame-perfect pilot")}, {floors} floors (the climb with the finale). " +
                            $"Every variant plays the same seeds as the shipped climb. P50 unless named; times in active seconds. {rows.Count.ToString(CultureInfo.InvariantCulture)} climbs in {minutes.ToString("0.0", CultureInfo.InvariantCulture)} minutes.");
            text.AppendLine();
            text.AppendLine("| Variant | What |");
            text.AppendLine("|---|---|");
            text.AppendLine("| shipped | today's climb: floor 1's three halls, the Forge, two elite rooms and the gate's 3:30 hold before the Warden |");
            foreach (Variant variant in variants)
                text.AppendLine($"| {variant.Key} | {variant.What} |");
            foreach (Exploit exploit in exploits)
                text.AppendLine($"| {exploit.Key} | exploit pilot (the careful cohort's fight, the seed's layout): {exploit.What} |");
            text.AppendLine();

            // ---- The headline: power at the Warden, the floor and the climb ----
            text.AppendLine("### Power parity at the Warden, the floor and the climb");
            text.AppendLine();
            text.AppendLine("Floor 1: the clears' active seconds, P10 / P50 / P90. Climb: the four floors' active seconds summed over the runs that completed it, P10 / P50 / P90. Phase: floor 1's first frame to the stair held, P50. " +
                            "At the Warden, as floor 1's Warden walks out, P50 (P25-P75): the level, the picks earned (the level's offers and the bonus ones: anvils, altars, a challenge's card), the health share. " +
                            "Warden: the fights it fell in, walk-out to fall, P50; and the runs that reached it in which it fell. Cleared and completed: of all seeds.");
            text.AppendLine();
            text.AppendLine("| Hero | Cohort | Variant | Floor 1 P10/P50/P90 | Climb P10/P50/P90 | Phase P50 | Level at Warden | Picks at Warden | Health at Warden | Warden fight P50 | Warden fell | Floor 1 cleared | Climb completed |");
            text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var headline = new[] { "shipped" }.Concat(variants.Where(v => v.Group == "layout").Select(v => v.Key)).ToList();
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            foreach (string key in headline)
                text.AppendLine(HeadlineRow(rows, hero.Id, cohort.Name, key, floors));
            text.AppendLine();

            // ---- The sweeps ----
            var sweeps = variants.Where(v => v.Group == "sweep").Select(v => v.Key).ToList();
            if (sweeps.Count > 0)
            {
                text.AppendLine("### Lever sweeps on the seed's layout (OpenPhaseLevers)");
                text.AppendLine();
                text.AppendLine("The same columns, against `open` (the levers at OpenPhaseRule's values) and `shipped`.");
                text.AppendLine();
                text.AppendLine("| Hero | Cohort | Variant | Floor 1 P10/P50/P90 | Climb P10/P50/P90 | Phase P50 | Level at Warden | Picks at Warden | Health at Warden | Warden fight P50 | Warden fell | Floor 1 cleared | Climb completed |");
                text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
                foreach (var hero in heroes)
                foreach (AutopilotCohort cohort in cohorts)
                foreach (string key in new[] { "shipped", "open" }.Concat(sweeps))
                    if (rows.Any(r => r.Variant == key))
                        text.AppendLine(HeadlineRow(rows, hero.Id, cohort.Name, key, floors));
                text.AppendLine();
            }

            // ---- The phase itself ----
            text.AppendLine("### The phase itself");
            text.AppendLine();
            text.AppendLine("Of the runs that played the phase. Key / Bell: runs that left by the key before the Bell, runs that heard the Bell. Escape: Bell to the stair held, P50 / P90. " +
                            "Anvils (of 4), chests (of 3, the challenge's own a fourth), crates (of 8): a run, mean. Secret, challenge cleared: share of runs. Keeper: killed of the runs it walked on in, its fall on the phase's clock P50. " +
                            "Pads, jumps (landed; shortcut / escape / hop), edge stops: a run, mean. Level and health at the stair, P50. Leashed: horde enemies retired by the leash, a run, mean.");
            text.AppendLine();
            text.AppendLine("| Hero | Cohort | Variant | Key / Bell | Escape P50/P90 | Anvils | Chests | Crates | Secret | Challenge | Keeper killed | Keeper fell at | Pads | Jumps (sc/esc/hop) | Edge stops | Level / health at stair | Leashed |");
            text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            var phased = variants.Select(v => v.Key).ToList();
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            foreach (string key in phased.Where(k => k == "open" || k.StartsWith("open-", StringComparison.Ordinal)))
            {
                var runs = RunsOf(rows, hero.Id, cohort.Name, key).Where(r => r.OpenLayout != null).ToList();
                if (runs.Count == 0)
                    continue;
                var held = runs.Where(r => r.OpenSeconds >= 0f).ToList();
                var escape = runs.Where(r => r.BellEscapeSeconds >= 0f).Select(r => r.BellEscapeSeconds).ToList();
                var fell = runs.Where(r => r.KeeperKilled).Select(r => r.KeeperKilledAt).ToList();
                text.AppendLine($"| {HeroName(hero.Id)} | {cohort.Name} | {key} | {Pct(runs.Count(r => r.KeyUsed), runs.Count)} / {Pct(runs.Count(r => r.BellRung), runs.Count)} | " +
                                $"{F(Percentile(escape, .5f), "0.0")} / {F(Percentile(escape, .9f), "0.0")} s | {F(Mean(runs.Select(r => (float)r.AnvilsCaptured)), "0.00")} | " +
                                $"{F(Mean(runs.Select(r => (float)r.OpenChests)), "0.00")} | {F(Mean(runs.Select(r => (float)r.OpenCrates)), "0.0")} | {Pct(runs.Count(r => r.OpenSecret), runs.Count)} | " +
                                $"{Pct(runs.Count(r => r.OpenChallenge == (int)ChallengeState.Cleared), runs.Count)} | {Share(runs.Count(r => r.KeeperKilled), runs.Count(r => r.KeeperSpawned))} | {Mmss(Percentile(fell, .5f))} | " +
                                $"{F(Mean(runs.Select(r => (float)r.PadLaunches)), "0.0")} | {F(Mean(runs.Select(r => (float)r.Jumps)), "0.00")} ({F(Mean(runs.Select(r => (float)r.JumpShortcuts)), "0.00")}/{F(Mean(runs.Select(r => (float)r.JumpEscapes)), "0.00")}/{F(Mean(runs.Select(r => (float)r.JumpHops)), "0.00")}) | " +
                                $"{F(Mean(runs.Select(r => (float)r.JumpEdgeStops)), "0.00")} | {F(Percentile(held.Select(r => (float)r.LevelAtStair).ToList(), .5f))} / {F(Percentile(held.Select(r => r.HealthAtStair).ToList(), .5f), "0.00")} | " +
                                $"{F(Mean(runs.Select(r => (float)r.OpenLeashed)), "0.0")} |");
            }
            text.AppendLine();

            // ---- Experience by source ----
            text.AppendLine("### The phase's experience by source");
            text.AppendLine();
            text.AppendLine("Experience dropped in the phase a run, mean: the horde, the Keeper's pack, the challenge's wave, the Bell's swarm, the crates and the secret; the experience the run gained over the phase (collected, the ground swept at the swap), and the share of it the horde dropped. " +
                            "Against it, the shipped floor 1's experience at the Warden (P50).");
            text.AppendLine();
            text.AppendLine("| Hero | Cohort | Variant | Horde | Keeper | Challenge | Bell | Caches | Gained in phase | Horde's share | Gold in phase | Shipped experience at the Warden |");
            text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            {
                var shipped = RunsOf(rows, hero.Id, cohort.Name, "shipped").Where(r => r.LevelAtGate >= 0).Select(r => (float)ExperienceFor(r.LevelAtGate)).ToList();
                foreach (string key in phased.Where(k => k == "open" || k.StartsWith("xp", StringComparison.Ordinal)))
                {
                    var runs = RunsOf(rows, hero.Id, cohort.Name, key).Where(r => r.OpenExperience >= 0).ToList();
                    if (runs.Count == 0)
                        continue;
                    float gained = Mean(runs.Select(r => (float)r.OpenExperience));
                    float horde = Mean(runs.Select(r => (float)r.OpenXpHorde));
                    text.AppendLine($"| {HeroName(hero.Id)} | {cohort.Name} | {key} | {F(horde)} | {F(Mean(runs.Select(r => (float)r.OpenXpKeeper)))} | {F(Mean(runs.Select(r => (float)r.OpenXpChallenge)))} | " +
                                    $"{F(Mean(runs.Select(r => (float)r.OpenXpBell)))} | {F(Mean(runs.Select(r => (float)r.OpenXpCaches)))} | {F(gained)} | {F(horde / gained * 100f)}% | " +
                                    $"{F(Mean(runs.Select(r => (float)r.OpenGold)))} | {F(Percentile(shipped, .5f))} |");
                }
            }
            text.AppendLine();

            // ---- Floor 1's checkpoint ----
            text.AppendLine("### Floor 1's checkpoint: the level and the picks floor 2 begins at, and the gold");
            text.AppendLine();
            text.AppendLine("Of the runs that cleared floor 1: the level as it ended (floor 2 begins at it; a direct floor-2 start's is DescentStart.FloorTwoArrivalLevel, " +
                            DescentStart.FloorTwoArrivalLevel.ToString(CultureInfo.InvariantCulture) + "), P50 (P25-P75); the picks as it ended (the level's offers and the bonus ones - docs/65 7.6's floor-2 entry target, the owner's answer 4), P50 (P25-P75); and the gold the checkpoint extracts, P50 and P90, the P50 as a share of the shipped climb's.");
            text.AppendLine();
            text.AppendLine("| Hero | Cohort | Variant | Level at floor 2's entry | Picks at floor 2's entry | Gold at the checkpoint P50 / P90 | Gold against shipped's P50 |");
            text.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            {
                float shippedGold = Percentile(Checkpoint(RunsOf(rows, hero.Id, cohort.Name, "shipped")).Select(r => (float)r.GoldAtEnd).ToList(), .5f);
                foreach (string key in new[] { "shipped" }.Concat(variants.Where(v => v.Group == "layout").Select(v => v.Key)))
                {
                    var cleared = Checkpoint(RunsOf(rows, hero.Id, cohort.Name, key));
                    if (cleared.Count == 0)
                        continue;
                    var levels = cleared.Select(r => (float)r.Level).ToList();
                    var picks = cleared.Select(r => (float)r.PicksAtEnd).ToList();
                    var gold = cleared.Select(r => (float)r.GoldAtEnd).ToList();
                    text.AppendLine($"| {HeroName(hero.Id)} | {cohort.Name} | {key} | {F(Percentile(levels, .5f))} ({F(Percentile(levels, .25f))}-{F(Percentile(levels, .75f))}) | " +
                                    $"{F(Percentile(picks, .5f))} ({F(Percentile(picks, .25f))}-{F(Percentile(picks, .75f))}) | " +
                                    $"{F(Percentile(gold, .5f))} / {F(Percentile(gold, .9f))} | {F(Percentile(gold, .5f) / shippedGold * 100f)}% |");
                }
            }
            text.AppendLine();

            // ---- Deaths by place ----
            text.AppendLine("### Deaths by place");
            text.AppendLine();
            text.AppendLine("Climbs that ended in a death, by where: the open phase before the Bell, after it, the open floor's Captain's post after the swap (its walk and its wave), floor 1's halls (shipped), the forge or the exit, floor 1's Warden, floor 2, floor 3, the finale. Of all seeds.");
            text.AppendLine();
            text.AppendLine("| Hero | Cohort | Variant | " + string.Join(" | ", Places) + " | Phase deaths: killing blows |");
            text.AppendLine("|---|---|---|" + string.Concat(Places.Select(_ => "---|")) + "---|");
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            foreach (string key in new[] { "shipped" }.Concat(variants.Select(v => v.Key)))
            {
                var runs = RunsOf(rows, hero.Id, cohort.Name, key);
                if (runs.Count == 0)
                    continue;
                var places = runs.Select(DeathPlace).ToList();
                var phaseDeaths = runs.Where(r => r.DeathPhase == DescentSimulation.OpenPhaseName || r.DeathPhase == DescentSimulation.OpenBellPhaseName).ToList();
                string blows = phaseDeaths.Count == 0 ? "-" : string.Join(", ", phaseDeaths.GroupBy(r => r.Killer ?? "-").OrderByDescending(g => g.Count()).Select(g => g.Key + " " + g.Count()));
                text.AppendLine($"| {HeroName(hero.Id)} | {cohort.Name} | {key} | " + string.Join(" | ", Places.Select(p => places.Count(q => q == p).ToString(CultureInfo.InvariantCulture))) + $" | {blows} |");
            }
            text.AppendLine();

            // ---- The chest scene ----
            text.AppendLine("### The chest scene: the lip's shortcut");
            text.AppendLine();
            text.AppendLine("Every landing of the lip's shortcut jump in the layout variants (open, open-A/B/C), every cohort pooled, and the exploit pilots: the seconds from the landing to the first enemy strike, by the striker's role (docs/65 7.2's target: 2.5 s, 1.5-4, a role), and the landings no strike met before the stair.");
            text.AppendLine();
            text.AppendLine("| Pilots | Landings | Struck | Unstruck | First strike P10 / P50 / P90 | By role: count, P50 |");
            text.AppendLine("|---|---|---|---|---|---|");
            foreach (var group in new[] { ("cohorts", rows.Where(r => variants.Any(v => v.Group == "layout" && v.Key == r.Variant)).ToList()),
                         ("ledge camper", rows.Where(r => r.Variant == "ledge-camper").ToList()) })
            {
                var struck = group.Item2.Where(r => r.Run.ShortcutStrikeSeconds != null)
                    .SelectMany(r => r.Run.ShortcutStrikeSeconds.Zip(r.Run.ShortcutStrikers, (s, w) => (s, w))).ToList();
                int unstruck = group.Item2.Sum(r => r.Run.ShortcutUnstruck);
                if (struck.Count == 0 && unstruck == 0)
                {
                    text.AppendLine($"| {group.Item1} | 0 | - | - | - | - |");
                    continue;
                }
                var seconds = struck.Select(p => p.s).ToList();
                string roles = string.Join("; ", struck.GroupBy(p => p.w).OrderByDescending(g => g.Count())
                    .Select(g => g.Key + " " + g.Count() + ", " + F(Percentile(g.Select(p => p.s).ToList(), .5f), "0.00") + " s"));
                text.AppendLine($"| {group.Item1} | {struck.Count + unstruck} | {struck.Count} | {unstruck} | {P3(seconds, v => F(v, "0.00"))} | {roles} |");
            }
            text.AppendLine();

            // ---- The exploit pilots ----
            if (exploits.Count > 0)
            {
                text.AppendLine("### The exploit pilots (reported, not gated)");
                text.AppendLine();
                text.AppendLine("Experience and gold the run gained over the phase a minute of the phase, P50 (mean), beside the careful cohort's on `open` (the same seeds, layouts and hands; docs/65 7.2's target: at most 1.1 times the careful pilot's experience a minute). " +
                                "Unharmed: the longest stretch after the Bell without a hit, P50 / max (the target: not more than 30 s). Phase P50, deaths in the phase, level at the Warden P50, climb completed.");
                text.AppendLine();
                text.AppendLine("| Hero | Pilot | Phase P50 | Experience a minute | Gold a minute | Against careful's experience a minute | Unharmed after the Bell P50 / max | Deaths in phase | Level at Warden | Hops / jumps | Climb completed |");
                text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
                foreach (var hero in heroes)
                {
                    var careful = RunsOf(rows, hero.Id, AutopilotCohort.Careful.Name, "open").Where(r => r.OpenSeconds > 0f).ToList();
                    float carefulRate = Percentile(careful.Select(r => r.OpenExperience / r.OpenSeconds * 60f).ToList(), .5f);
                    foreach (string key in new[] { "open" }.Concat(exploits.Select(e => e.Key)))
                    {
                        var runs = RunsOf(rows, hero.Id, AutopilotCohort.Careful.Name, key);
                        if (runs.Count == 0)
                            continue;
                        var held = runs.Where(r => r.OpenSeconds > 0f).ToList();
                        var xp = held.Select(r => r.OpenExperience / r.OpenSeconds * 60f).ToList();
                        var gold = held.Select(r => r.OpenGold / r.OpenSeconds * 60f).ToList();
                        var unharmed = runs.Where(r => r.OpenUnharmedAfterBell >= 0f).Select(r => r.OpenUnharmedAfterBell).ToList();
                        int deaths = runs.Count(r => r.DeathPhase == DescentSimulation.OpenPhaseName || r.DeathPhase == DescentSimulation.OpenBellPhaseName);
                        text.AppendLine($"| {HeroName(hero.Id)} | {(key == "open" ? "careful (open)" : key)} | {Mmss(Percentile(held.Select(r => r.OpenSeconds).ToList(), .5f))} | " +
                                        $"{F(Percentile(xp, .5f))} ({F(Mean(xp))}) | {F(Percentile(gold, .5f))} ({F(Mean(gold))}) | x{F(Percentile(xp, .5f) / carefulRate, "0.00")} | " +
                                        $"{F(Percentile(unharmed, .5f), "0.0")} / {F(unharmed.Count > 0 ? unharmed.Max() : float.NaN, "0.0")} s | {deaths} | " +
                                        $"{F(Percentile(runs.Where(r => r.LevelAtGate >= 0).Select(r => (float)r.LevelAtGate).ToList(), .5f))} | " +
                                        $"{F(Mean(runs.Select(r => (float)r.JumpHops)), "0.0")} / {F(Mean(runs.Select(r => (float)r.Jumps)), "0.0")} | {Share(runs.Count(r => Climbed(r, floors)), runs.Count)} |");
                    }
                }
                text.AppendLine();
            }

            // ---- docs/65 7.2's targets, read off the table ----
            text.AppendLine("### docs/65 7.2's targets, as this run reads them");
            text.AppendLine();
            text.AppendLine("The playing cohorts (careful, standing, first-card, clumsy), both heroes, on `open` (the seed's layout) against `shipped`. A cell is the worst cohort-and-hero's value; \"met\" when every one meets the target.");
            text.AppendLine();
            text.AppendLine(Targets(rows, heroes, cohorts, floors));
            return text.ToString();
        }

        private static string HeadlineRow(List<Row> rows, string hero, string cohort, string key, int floors)
        {
            var runs = RunsOf(rows, hero, cohort, key);
            if (runs.Count == 0)
                return $"| {HeroName(hero)} | {cohort} | {key} | - | - | - | - | - | - | - | - | - | - |";
            var floor1 = runs.Where(r => r.Outcome == DescentSimulation.FoundryOutcome.Cleared).Select(r => r.FloorSeconds).ToList();
            var climb = runs.Where(r => Climbed(r, floors)).Select(ClimbSeconds).ToList();
            var phase = runs.Where(r => r.OpenSeconds >= 0f).Select(r => r.OpenSeconds).ToList();
            var gated = runs.Where(r => r.LevelAtGate >= 0).ToList();
            var levels = gated.Select(r => (float)r.LevelAtGate).ToList();
            var picks = gated.Select(r => (float)r.PicksAtGate).ToList();
            var bonus = gated.Select(r => (float)r.BonusAtGate).ToList();
            var health = gated.Where(r => r.HeroHealthAtGate >= 0f).Select(r => r.HeroHealthAtGate / Math.Max(1f, r.HeroMaximumAtGate)).ToList();
            var fight = runs.Where(r => r.WardenSeconds >= 0f).Select(r => r.WardenSeconds).ToList();
            int fell = runs.Count(r => r.WardenSeconds >= 0f);
            return $"| {HeroName(hero)} | {cohort} | {key} | {P3(floor1, Mmss)} | {P3(climb, Mmss)} | {Mmss(Percentile(phase, .5f))} | " +
                   $"{F(Percentile(levels, .5f))} ({F(Percentile(levels, .25f))}-{F(Percentile(levels, .75f))}) | " +
                   $"{F(Percentile(picks, .5f))} ({F(Percentile(picks, .25f))}-{F(Percentile(picks, .75f))}; bonus {F(Percentile(bonus, .5f))}) | " +
                   $"{F(Percentile(health, .5f), "0.00")} ({F(Percentile(health, .25f), "0.00")}-{F(Percentile(health, .75f), "0.00")}) | " +
                   $"{F(Percentile(fight, .5f), "0.0")} s | {Share(fell, gated.Count)} | {Share(floor1.Count, runs.Count)} | {Share(climb.Count, runs.Count)} |";
        }

        // The total experience a level asks (RunState's thresholds: 10 a level, 2 more each level).
        private static int ExperienceFor(int level) =>
            level <= 0 ? 0 : level * DescentSimulation.ExperiencePerLevel + DescentSimulation.ExperienceGrowth * level * (level - 1) / 2;

        private static string Targets(List<Row> rows, DescentSimulation.FoundryHero[] heroes, List<AutopilotCohort> cohorts, int floors)
        {
            var playing = cohorts.Where(c => c != AutopilotCohort.AutoFarmer).ToList();
            if (!rows.Any(r => r.Variant == "open") || playing.Count == 0)
                return "(the `open` variant was not played)";
            var lines = new StringBuilder();
            lines.AppendLine("| Read | Target | Measured (cohort, hero) | Status |");
            lines.AppendLine("|---|---|---|---|");
            var cells = new List<(string Who, List<DescentSimulation.FoundryResult> Open, List<DescentSimulation.FoundryResult> Shipped)>();
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in playing)
                cells.Add(($"{cohort.Name} {HeroName(hero.Id)}", RunsOf(rows, hero.Id, cohort.Name, "open"), RunsOf(rows, hero.Id, cohort.Name, "shipped")));

            string Range(Func<List<DescentSimulation.FoundryResult>, float> read, string format, out float low, out float high, out string lowWho, out string highWho)
            {
                low = float.PositiveInfinity;
                high = float.NegativeInfinity;
                lowWho = highWho = "-";
                foreach (var cell in cells)
                {
                    float value = read(cell.Open);
                    if (float.IsNaN(value))
                        continue;
                    if (value < low)
                    {
                        low = value;
                        lowWho = cell.Who;
                    }
                    if (value > high)
                    {
                        high = value;
                        highWho = cell.Who;
                    }
                }
                return $"{F(low, format)} ({lowWho}) to {F(high, format)} ({highWho})";
            }

            float Floor1(List<DescentSimulation.FoundryResult> runs) =>
                Percentile(runs.Where(r => r.Outcome == DescentSimulation.FoundryOutcome.Cleared).Select(r => r.FloorSeconds).ToList(), .5f);
            string floorRange = Range(Floor1, "0", out float floorLow, out float floorHigh, out _, out _);
            lines.AppendLine($"| Floor 1, P50 | 4:10-4:50 | {Mmss(floorLow)} to {Mmss(floorHigh)} ({floorRange}) | {(floorLow >= 250f && floorHigh <= 290f ? "met" : "off")} |");

            float ByBell(List<DescentSimulation.FoundryResult> runs) =>
                Percentile(runs.Where(r => r.OpenSeconds >= 0f && r.BellRung && !r.KeyUsed).Select(r => r.OpenSeconds).ToList(), .5f);
            Range(ByBell, "0", out float bellLow, out float bellHigh, out string bellLowWho, out string bellHighWho);
            lines.AppendLine($"| The phase to the stair, P50, by the Bell | 2:50-3:15 | {Mmss(bellLow)} ({bellLowWho}) to {Mmss(bellHigh)} ({bellHighWho}) | {(bellLow >= 170f && bellHigh <= 195f ? "met" : "off")} |");
            float ByKey(List<DescentSimulation.FoundryResult> runs) =>
                Percentile(runs.Where(r => r.KeyUsed).Select(r => r.OpenSeconds).ToList(), .1f);
            Range(ByKey, "0", out float keyLow, out _, out string keyLowWho, out _);
            lines.AppendLine($"| The phase by the key, P10 | no sooner than 2:00 | {Mmss(keyLow)} ({keyLowWho}) | {(float.IsInfinity(keyLow) || keyLow >= 120f ? "met" : "off")} |");

            var deltas = new List<(string Who, float Picks, float Health, float Fight, float Climb)>();
            foreach (var cell in cells)
            {
                float Gate(List<DescentSimulation.FoundryResult> runs, Func<DescentSimulation.FoundryResult, float> read) =>
                    Percentile(runs.Where(r => r.LevelAtGate >= 0).Select(read).ToList(), .5f);
                float picks = Gate(cell.Open, r => r.PicksAtGate) - Gate(cell.Shipped, r => r.PicksAtGate);
                float health = (Gate(cell.Open, r => r.HeroHealthAtGate / Math.Max(1f, r.HeroMaximumAtGate)) -
                                Gate(cell.Shipped, r => r.HeroHealthAtGate / Math.Max(1f, r.HeroMaximumAtGate))) * 100f;
                float fight = Percentile(cell.Open.Where(r => r.WardenSeconds >= 0f).Select(r => r.WardenSeconds).ToList(), .5f) -
                              Percentile(cell.Shipped.Where(r => r.WardenSeconds >= 0f).Select(r => r.WardenSeconds).ToList(), .5f);
                float climb = Percentile(cell.Open.Where(r => Climbed(r, floors)).Select(ClimbSeconds).ToList(), .5f);
                deltas.Add((cell.Who, picks, health, fight, climb));
            }
            (string Who, float Value) Worst(Func<(string Who, float Picks, float Health, float Fight, float Climb), float> read) =>
                deltas.Select(d => (d.Who, read(d))).Where(d => !float.IsNaN(d.Item2)).OrderByDescending(d => Math.Abs(d.Item2)).FirstOrDefault();
            var picksWorst = Worst(d => d.Picks);
            lines.AppendLine($"| Picks at the Warden against shipped's P50 | within 2 | {F(picksWorst.Value, "+0;-0;0")} ({picksWorst.Who}); every cell {string.Join(", ", deltas.Select(d => F(d.Picks, "+0;-0;0")))} | {(deltas.All(d => Math.Abs(d.Picks) <= 2f) ? "met" : "off")} |");
            var healthWorst = Worst(d => d.Health);
            lines.AppendLine($"| Health at the Warden against shipped's P50 | within 5 points | {F(healthWorst.Value, "+0.0;-0.0;0")} ({healthWorst.Who}) | {(deltas.All(d => Math.Abs(d.Health) <= 5f) ? "met" : "off")} |");
            var fightWorst = Worst(d => d.Fight);
            lines.AppendLine($"| The Warden's fight against shipped's P50 | within 4 s | {F(fightWorst.Value, "+0.0;-0.0;0")} s ({fightWorst.Who}) | {(deltas.All(d => Math.Abs(d.Fight) <= 4f) ? "met" : "off")} |");
            float climbLow = deltas.Min(d => d.Climb), climbHigh = deltas.Max(d => d.Climb);
            lines.AppendLine($"| The climb, P50 | 13-16 minutes (the design's section A) | {Mmss(climbLow)} to {Mmss(climbHigh)} | {(climbLow >= 780f && climbHigh <= 960f ? "met" : "off")} |");
            // docs/65 7.6, the owner's answer 4 (2026-12-05): floor 2's entry is read in picks (the level's offers and the bonus
            // ones as floor 1 ends) within 2 of shipped's P50, a cohort; the level is reported beside it.
            float EntryPicks(List<DescentSimulation.FoundryResult> runs) => Percentile(Checkpoint(runs).Select(r => (float)r.PicksAtEnd).ToList(), .5f);
            var entryDeltas = cells.Select(c => (c.Who, Delta: EntryPicks(c.Open) - EntryPicks(c.Shipped))).Where(d => !float.IsNaN(d.Delta)).ToList();
            if (entryDeltas.Count > 0)
            {
                var entryWorst = entryDeltas.OrderByDescending(d => Math.Abs(d.Delta)).First();
                lines.AppendLine($"| Picks at floor 2's entry against shipped's P50 | within 2, a cohort (the owner's answer 4) | {F(entryWorst.Delta, "+0;-0;0")} ({entryWorst.Who}); every cell {string.Join(", ", entryDeltas.Select(d => F(d.Delta, "+0;-0;0")))} | {(entryDeltas.All(d => Math.Abs(d.Delta) <= 2f) ? "met" : "off")} |");
            }
            float Entry(List<DescentSimulation.FoundryResult> runs) => Percentile(Checkpoint(runs).Select(r => (float)r.Level).ToList(), .5f);
            Range(Entry, "0", out float entryLow, out float entryHigh, out string entryLowWho, out string entryHighWho);
            lines.AppendLine($"| Level at floor 2's entry, P50 | (reported; {DescentStart.FloorTwoArrivalLevel} +- 1 before the owner's answer 4) | {F(entryLow)} ({entryLowWho}) to {F(entryHigh)} ({entryHighWho}); shipped {string.Join(", ", cells.Select(c => F(Entry(c.Shipped))))} | - |");
            var gold = cells.Select(c => (c.Who, Share: Percentile(Checkpoint(c.Open).Select(r => (float)r.GoldAtEnd).ToList(), .5f) /
                                                  Percentile(Checkpoint(c.Shipped).Select(r => (float)r.GoldAtEnd).ToList(), .5f) * 100f))
                .Where(g => !float.IsNaN(g.Share)).ToList();
            if (gold.Count > 0)
            {
                var goldLow = gold.OrderBy(g => g.Share).First();
                var goldHigh = gold.OrderBy(g => g.Share).Last();
                lines.AppendLine($"| Gold extractable at floor 1's checkpoint, P50 | 90-110 % of shipped's | {F(goldLow.Share)} % ({goldLow.Who}) to {F(goldHigh.Share)} % ({goldHigh.Who}) | {(goldLow.Share >= 90f && goldHigh.Share <= 110f ? "met" : "off")} |");
            }

            float BellDeaths(List<DescentSimulation.FoundryResult> runs)
            {
                int entries = runs.Count(r => r.BellRung && r.BellEntered);
                return entries == 0 ? float.NaN : 100f * runs.Count(r => r.DeathPhase == DescentSimulation.OpenBellPhaseName) / entries;
            }
            Range(BellDeaths, "0.0", out _, out float bellDeathHigh, out _, out string bellDeathWho);
            lines.AppendLine($"| Deaths after the Bell, of its entries | at most 3 % a cohort | {F(bellDeathHigh, "0.0")} % ({bellDeathWho}) | {(bellDeathHigh <= 3f || float.IsInfinity(bellDeathHigh) ? "met" : "off")} |");
            float Escape(List<DescentSimulation.FoundryResult> runs) =>
                Percentile(runs.Where(r => r.BellEscapeSeconds >= 0f).Select(r => r.BellEscapeSeconds).ToList(), .5f);
            Range(Escape, "0.0", out float escapeLow, out _, out string escapeWho, out _);
            lines.AppendLine($"| The Bell's escape, P50 | at least 8 s (the Bell must be felt) | {F(escapeLow, "0.0")} s ({escapeWho}) | {(escapeLow >= 8f ? "met" : "off")} |");

            var careful = cells.Where(c => c.Who.StartsWith("careful", StringComparison.Ordinal)).ToList();
            float carefulAnvils = careful.Count == 0 ? float.NaN : careful.Min(c => Percentile(c.Open.Select(r => (float)r.AnvilsCaptured).ToList(), .5f));
            lines.AppendLine($"| The careful pilot's anvils, P50 | at least 3 of 4 | {F(carefulAnvils)} | {(carefulAnvils >= 3f ? "met" : "off")} |");
            float carefulKeeper = careful.Count == 0 ? float.NaN : careful.Min(c => 100f * c.Open.Count(r => r.KeeperKilled) / Math.Max(1, c.Open.Count));
            lines.AppendLine($"| The careful pilot kills the Keeper | in at least 60 % of runs | {F(carefulKeeper)} % | {(carefulKeeper >= 60f ? "met" : "off")} |");
            float Uptime(List<DescentSimulation.FoundryResult> runs) => Percentile(runs.Select(r => r.Uptime).ToList(), .5f) * 100f;
            Range(Uptime, "0", out float uptimeLow, out _, out string uptimeWho, out _);
            lines.AppendLine($"| Uptime (floor 1: a wave or the horde standing) | a fight at least 75 % | {F(uptimeLow)} % ({uptimeWho}) | {(uptimeLow >= 75f ? "met" : "off")} |");

            foreach (string place in new[] { "open", "open bell", "open elite" })
            {
                int open = cells.Sum(c => c.Open.Count(r => DeathPlace(r) == place));
                lines.AppendLine($"| Deaths in the phase ({place}) | (reported) | {open} of {cells.Sum(c => c.Open.Count)} climbs | - |");
            }
            float Completion(List<DescentSimulation.FoundryResult> runs) => 100f * runs.Count(r => Climbed(r, floors)) / Math.Max(1, runs.Count);
            foreach (var cell in cells)
            {
                float change = Completion(cell.Open) - Completion(cell.Shipped);
                if (!cell.Who.StartsWith("standing", StringComparison.Ordinal))
                    lines.AppendLine($"| Four-floor completion against shipped, {cell.Who} | at least -0.5 points (exploration seeds; 200 seeds read about +-2 points of noise) | {F(change, "+0.0;-0.0;0")} points | {(change >= -.5f ? "met" : "off")} |");
            }
            // The clumsy cohort's easing, both heroes pooled: docs/65 7.2's "an easing of at most about 3 points" under the 60 %
            // ceiling (docs/57 13.8's 57.0 % is the game with skills 2 and 3, which this probe's levers do not play).
            var clumsyOpen = cells.Where(c => c.Who.StartsWith("clumsy", StringComparison.Ordinal)).SelectMany(c => c.Open).ToList();
            var clumsyShipped = cells.Where(c => c.Who.StartsWith("clumsy", StringComparison.Ordinal)).SelectMany(c => c.Shipped).ToList();
            if (clumsyOpen.Count > 0)
            {
                float easing = Completion(clumsyOpen) - Completion(clumsyShipped);
                lines.AppendLine($"| The clumsy cohort's pooled completion against shipped | an easing of at most about 3 points (docs/57 13.8's 60 % ceiling) | {F(Completion(clumsyOpen), "0.0")} % against {F(Completion(clumsyShipped), "0.0")} %: {F(easing, "+0.0;-0.0;0")} points | {(easing <= 3f ? "met" : "off")} |");
            }

            // The chest scene: the lip's shortcut on `open`, every playing cohort.
            var strikes = cells.SelectMany(c => c.Open).Where(r => r.ShortcutStrikeSeconds != null).SelectMany(r => r.ShortcutStrikeSeconds).ToList();
            float strikeP50 = Percentile(strikes, .5f);
            lines.AppendLine($"| The chest scene: the shortcut's landing to the first strike, P50 | 2.5 s (1.5-4), a role | {F(strikeP50, "0.0")} s over {strikes.Count} struck landings | {(strikeP50 >= 1.5f && strikeP50 <= 4f ? "met" : float.IsNaN(strikeP50) ? "-" : "off")} |");

            // The exploit pilots against the careful pilot on `open`: experience a minute, and the longest unharmed stretch after
            // the Bell.
            foreach (var hero in heroes)
            {
                var carefulOpen = RunsOf(rows, hero.Id, AutopilotCohort.Careful.Name, "open").Where(r => r.OpenSeconds > 0f).ToList();
                float carefulRate = Percentile(carefulOpen.Select(r => r.OpenExperience / r.OpenSeconds * 60f).ToList(), .5f);
                foreach (string exploit in new[] { "camper", "stair-waiter", "ledge-camper" })
                {
                    var runs = RunsOf(rows, hero.Id, AutopilotCohort.Careful.Name, exploit);
                    if (runs.Count == 0)
                        continue;
                    float rate = Percentile(runs.Where(r => r.OpenSeconds > 0f).Select(r => r.OpenExperience / r.OpenSeconds * 60f).ToList(), .5f);
                    float unharmed = runs.Where(r => r.OpenUnharmedAfterBell >= 0f).Select(r => r.OpenUnharmedAfterBell).DefaultIfEmpty(float.NaN).Max();
                    bool met = rate <= carefulRate * 1.1f && !(unharmed > 30f);
                    lines.AppendLine($"| The {exploit}, {HeroName(hero.Id)} | experience a minute at most 1.1 times careful's; unharmed after the Bell at most 30 s | x{F(rate / carefulRate, "0.00")}; unharmed at most {F(unharmed, "0.0")} s | {(met ? "met" : "off")} |");
                }
            }
            return lines.ToString();
        }

        private static string Csv(List<Row> rows)
        {
            var text = new StringBuilder();
            text.AppendLine("variant,hero,cohort,seed,layout,floor1_outcome,floor1_seconds,open_seconds,key_used,bell_rung,bell_escape,anvils,chests,crates,secret,challenge,keeper_spawned,keeper_killed,keeper_fell_at,keeper_leashes,pads,jumps,edge_stops,shortcuts,escapes,hops,mistimed,refusals,level_at_stair,health_at_stair,xp_horde,xp_keeper,xp_challenge,xp_bell,xp_caches,xp_top_up,xp_in_phase,gold_in_phase,leashed,unharmed_after_bell,level_at_warden,picks_at_warden,bonus_at_warden,altars_at_warden,health_at_warden,clock_at_warden,warden_fight,level_at_floor2,picks_at_floor2,gold_at_checkpoint,uptime,death_phase,death_place,killer,floors_cleared,climb_seconds,climb_outcome");
            foreach (Row row in rows)
            {
                DescentSimulation.FoundryResult run = row.Run;
                var floors = Floors(run).ToList();
                int cleared = floors.Count(f => f.Outcome == DescentSimulation.FoundryOutcome.Cleared);
                DescentSimulation.FoundryResult last = floors.Last();
                string I(int value) => value.ToString(CultureInfo.InvariantCulture);
                text.AppendLine(string.Join(",",
                    row.Variant, row.Hero, row.Cohort, I(run.Seed), run.OpenLayout ?? string.Empty, run.Outcome, F(run.FloorSeconds, "0.00"),
                    F(run.OpenSeconds, "0.00"), run.KeyUsed ? "1" : "0", run.BellRung ? "1" : "0", F(run.BellEscapeSeconds, "0.00"),
                    I(run.AnvilsCaptured), I(run.OpenChests), I(run.OpenCrates), run.OpenSecret ? "1" : "0", I(run.OpenChallenge),
                    run.KeeperSpawned ? "1" : "0", run.KeeperKilled ? "1" : "0", F(run.KeeperKilledAt, "0.00"), I(run.KeeperLeashes),
                    I(run.PadLaunches), I(run.Jumps), I(run.JumpEdgeStops), I(run.JumpShortcuts), I(run.JumpEscapes), I(run.JumpHops),
                    I(run.JumpsMistimed), I(run.JumpRefusals), I(run.LevelAtStair), F(run.HealthAtStair, "0.000"), I(run.OpenXpHorde),
                    I(run.OpenXpKeeper), I(run.OpenXpChallenge), I(run.OpenXpBell), I(run.OpenXpCaches), I(run.OpenXpTopUp), I(run.OpenExperience),
                    I(run.OpenGold), I(run.OpenLeashed), F(run.OpenUnharmedAfterBell, "0.00"), I(run.LevelAtGate), I(run.PicksAtGate),
                    I(run.BonusAtGate), I(run.AltarsAtGate),
                    F(run.HeroHealthAtGate >= 0f ? run.HeroHealthAtGate / Math.Max(1f, run.HeroMaximumAtGate) : -1f, "0.000"),
                    F(run.ClockAtGate, "0.00"), F(run.WardenSeconds, "0.00"),
                    I(run.Outcome == DescentSimulation.FoundryOutcome.Cleared ? run.Level : -1),
                    I(run.Outcome == DescentSimulation.FoundryOutcome.Cleared ? run.PicksAtEnd : -1),
                    I(run.Outcome == DescentSimulation.FoundryOutcome.Cleared ? run.GoldAtEnd : -1), F(run.Uptime, "0.000"), run.DeathPhase ?? string.Empty,
                    DeathPlace(run) ?? string.Empty, (run.Killer ?? string.Empty).Replace(',', ' '), I(cleared),
                    F(floors.Sum(f => f.FloorSeconds), "0.00"), last.Outcome + (last.RunEnd == RunOutcome.Victory ? " victory" : string.Empty)));
            }
            return text.ToString();
        }

        private static int Setting(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), out int value) ? value : fallback;

        private static string RepositoryRoot()
        {
            string directory = TestContext.CurrentContext.TestDirectory;
            while (directory != null && !Directory.Exists(Path.Combine(directory, "Assets", "_Project")))
                directory = Path.GetDirectoryName(directory);
            return directory ?? TestContext.CurrentContext.TestDirectory;
        }
    }
}
