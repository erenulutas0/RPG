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
    // docs/66 step M2 measured: floor 1 of the foundry on the Choir of Gears or the Ashen Observatory with its rule
    // (FoundryLevers.NewFloor, DescentSimulation.NewFloors.cs) against the shipped court, every hero asked, every cohort, a
    // human's hands, on the exploration seeds 1-2000 only (docs/56 rule 1: an exploration spends no confirmation block; the
    // next fresh block, 32001, is not this probe's). Each variant plays the whole climb asked - floor 1 on the new floor,
    // floors 2-3 and the finale as shipped - on the same seeds as the shipped climb, so every row reads against today:
    //
    // - floor 1's length, P10 / P50 / P90 (docs/65 7.2's 4:10-4:50);
    // - the picks earned and the health share as the Warden walks out, the Warden's fight and whether it fell;
    // - floor 1's deaths by cause - the bell, the ash, the horde, a hall's wave, an elite room's, the boss;
    // - the climb's completion (the four floors cleared);
    // - the rule's own readings: the bell's tolls struck, sheltered and outside, the tolls the pilot answered, could not
    //   reach a shelter for, or let pass, the health it took, the enemies it struck and felled; the ash's tides, the
    //   seconds the hero stood in it, the drain's ticks and the health they took;
    // - the targets (docs/66 M2's brief) and each P50's seed noise (a bootstrap over the seeds).
    //
    // Explicit, so a plain `dotnet test` skips it:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorsResearch.TheNewFloorsProbe"
    //
    // Environment, all optional: FOUNDRY_SEEDS (200), FOUNDRY_FIRST_SEED (1; the probe refuses a seed past 2000),
    // FOUNDRY_PARALLEL (half the processors), FOUNDRY_OUT (the repository's TestResults), FOUNDRY_FLOORS (4: the climb),
    // FOUNDRY_REALISM (typical; "none" for the frame-perfect pilot), NEW_HEROES (vanguard,ilya by default; nix too, or
    // "all"), NEW_COHORTS (cohort names; all five), NEW_VARIANTS ("choir,observatory" by default, each beside shipped;
    // "none" plays only NEW_SWEEP's), NEW_SHIPPED ("0" skips the shipped climb), NEW_BELL and NEW_ASH (the lever sets every
    // choir and observatory variant starts from, "Field=value,..." over BellLevers' and AshTideLevers' fields or the short
    // names below; the rules' defaults when unset), NEW_SWEEP (more variants, "key:floor=choir,warning=2,...;key:..." -
    // floor=choir or observatory, leash=0 to drop the horde's leash, rule=0 for the map alone, then the levers). Short
    // names: the bell's period, warning, speed, shadow, hero, enemy, boss; the ash's first, cycle, flood, rise, ebb, swell
    // (the warning), reach, band, last, drain, tick, slow. Writes new-floors-probe.md and a row a run in
    // new-floors-probe.csv.
    [Explicit("docs/66 M2's measurement: run it by name.")]
    public sealed class NewFloorsResearch
    {
        private sealed class Variant
        {
            public string Key;
            public string What;
            public DescentSimulation.NewFloor Floor;
            public BellLevers Bell;
            public AshTideLevers Ash;
            public bool Leash = true;
            public bool Rule = true;
        }

        private static readonly Dictionary<string, string> BellNames = new Dictionary<string, string>
        {
            { "period", nameof(BellLevers.PeriodSeconds) },
            { "warning", nameof(BellLevers.WarningSeconds) },
            { "speed", nameof(BellLevers.WaveSpeed) },
            { "shadow", nameof(BellLevers.ShadowHalfWidth) },
            { "hero", nameof(BellLevers.HeroShare) },
            { "enemy", nameof(BellLevers.EnemyShare) },
            { "boss", nameof(BellLevers.BossShare) }
        };

        private static readonly Dictionary<string, string> AshNames = new Dictionary<string, string>
        {
            { "first", nameof(AshTideLevers.FirstTideSeconds) },
            { "cycle", nameof(AshTideLevers.CycleSeconds) },
            { "flood", nameof(AshTideLevers.FloodSeconds) },
            { "rise", nameof(AshTideLevers.RiseUnitsPerSecond) },
            { "ebb", nameof(AshTideLevers.EbbUnitsPerSecond) },
            { "swell", nameof(AshTideLevers.WarningSeconds) },
            { "reach", nameof(AshTideLevers.TideReach) },
            { "band", nameof(AshTideLevers.BandDepth) },
            { "last", nameof(AshTideLevers.LastMinuteSeconds) },
            { "drain", nameof(AshTideLevers.DrainPerSecond) },
            { "tick", nameof(AshTideLevers.DrainTickSeconds) },
            { "slow", nameof(AshTideLevers.HeroPaceShare) }
        };

        // A lever set from "Field=value,..." on a copy of start: the field by its name or short name; a name neither set
        // knows throws. Only the given set's names are read (the other's are skipped, so one spec can carry both).
        private static T Levers<T>(T start, string spec, Dictionary<string, string> shortNames, Func<T, T> copy) where T : class
        {
            T levers = copy(start);
            if (string.IsNullOrWhiteSpace(spec))
                return levers;
            foreach (string part in spec.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0))
            {
                string[] pair = part.Split('=');
                if (pair.Length != 2)
                    throw new ArgumentException("A lever is Field=value: " + part);
                string word = pair[0].Trim();
                string name = shortNames.TryGetValue(word, out string full) ? full : word;
                var field = typeof(T).GetField(name);
                if (field == null)
                    continue;
                string value = pair[1].Trim();
                object parsed = field.FieldType == typeof(float) ? float.Parse(value, CultureInfo.InvariantCulture)
                    : field.FieldType == typeof(bool) ? bool.Parse(value)
                    : throw new ArgumentException(name + "'s type is not swept.");
                field.SetValue(levers, parsed);
            }
            return levers;
        }

        private static void CheckNames(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec))
                return;
            foreach (string part in spec.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0))
            {
                string word = part.Split('=')[0].Trim();
                if (word == "floor" || word == "leash" || word == "rule" || BellNames.ContainsKey(word) || AshNames.ContainsKey(word) ||
                    typeof(BellLevers).GetField(word) != null || typeof(AshTideLevers).GetField(word) != null)
                    continue;
                throw new ArgumentException("No lever " + word + " (" + part + ").");
            }
        }

        private static BellLevers BaseBell() => Bell(new BellLevers(), Environment.GetEnvironmentVariable("NEW_BELL"));
        private static AshTideLevers BaseAsh() => Ash(new AshTideLevers(), Environment.GetEnvironmentVariable("NEW_ASH"));

        private static BellLevers Bell(BellLevers start, string spec)
        {
            CheckNames(spec);
            BellLevers levers = Levers(start, spec, BellNames, l => l.Copy());
            levers.Check();
            return levers;
        }

        private static AshTideLevers Ash(AshTideLevers start, string spec)
        {
            CheckNames(spec);
            AshTideLevers levers = Levers(start, spec, AshNames, l => l.Copy());
            levers.Check();
            return levers;
        }

        private static string Describe(BellLevers b) => string.Format(CultureInfo.InvariantCulture,
            "a toll every {0:0.##} s, a {1:0.##} s swing, the front at {2:0.##} u/s, shadows {3:0.##} either side, the hero {4:0.##} / enemies {5:0.##} / the boss {6:0.##}",
            b.PeriodSeconds, b.WarningSeconds, b.WaveSpeed, b.ShadowHalfWidth, b.HeroShare, b.EnemyShare, b.BossShare);

        private static string Describe(AshTideLevers a) => string.Format(CultureInfo.InvariantCulture,
            "a tide every {0:0.##} s from {1:0.##} s for {2:0.##} s (a {3:0.##} s swell), its line {4:0.##} up the basin, the last {5:0.##} s's band {6:0.##} into the terrace, the hero {7:0.###} a second at {8:0.##} pace",
            a.CycleSeconds, a.FirstTideSeconds, a.FloodSeconds, a.WarningSeconds, a.TideReach, a.LastMinuteSeconds, a.BandDepth,
            a.DrainPerSecond, a.HeroPaceShare);

        private static IEnumerable<Variant> Variants()
        {
            string word = Environment.GetEnvironmentVariable("NEW_VARIANTS") ?? "choir,observatory";
            var named = word.Split(',').Select(w => w.Trim()).ToList();
            if (named.Contains("choir") || named.Contains("all"))
            {
                BellLevers bell = BaseBell();
                yield return new Variant
                {
                    Key = "choir", Floor = DescentSimulation.NewFloor.Choir, Bell = bell,
                    What = "the Choir of Gears (ChoirOfGearsLayout) with the bell: " + Describe(bell)
                };
            }
            if (named.Contains("observatory") || named.Contains("all"))
            {
                AshTideLevers ash = BaseAsh();
                yield return new Variant
                {
                    Key = "observatory", Floor = DescentSimulation.NewFloor.Observatory, Ash = ash,
                    What = "the Ashen Observatory (AshenObservatoryLayout) with the ash tide: " + Describe(ash)
                };
            }
            string sweep = Environment.GetEnvironmentVariable("NEW_SWEEP");
            if (string.IsNullOrWhiteSpace(sweep))
                yield break;
            foreach (string entry in sweep.Split(';').Select(e => e.Trim()).Where(e => e.Length > 0))
            {
                int colon = entry.IndexOf(':');
                string key = colon < 0 ? entry : entry.Substring(0, colon).Trim();
                string spec = colon < 0 ? string.Empty : entry.Substring(colon + 1);
                var pairs = spec.Split(',').Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
                string floorWord = pairs.Where(p => p.StartsWith("floor=", StringComparison.Ordinal)).Select(p => p.Substring(6)).FirstOrDefault();
                bool leash = !pairs.Contains("leash=0");
                bool rule = !pairs.Contains("rule=0");
                var floor = floorWord == "observatory" ? DescentSimulation.NewFloor.Observatory
                    : floorWord == "choir" ? DescentSimulation.NewFloor.Choir
                    : throw new ArgumentException("A sweep's variant names its floor=choir or floor=observatory: " + entry);
                string levers = string.Join(",", pairs.Where(p => !p.StartsWith("floor=", StringComparison.Ordinal) &&
                    !p.StartsWith("leash=", StringComparison.Ordinal) && !p.StartsWith("rule=", StringComparison.Ordinal)));
                var variant = new Variant { Key = key, Floor = floor, Leash = leash, Rule = rule };
                if (floor == DescentSimulation.NewFloor.Choir)
                {
                    variant.Bell = Bell(BaseBell(), levers);
                    variant.What = (rule ? "the Choir: " + Describe(variant.Bell) : "the Choir's map alone, no bell") + (leash ? string.Empty : "; no leash");
                }
                else
                {
                    variant.Ash = Ash(BaseAsh(), levers);
                    variant.What = (rule ? "the Observatory: " + Describe(variant.Ash) : "the Observatory's map alone, no ash") + (leash ? string.Empty : "; no leash");
                }
                yield return variant;
            }
        }

        private sealed class Row
        {
            public string Variant;
            public string Hero;
            public string Cohort;
            public DescentSimulation.FoundryResult Run;
        }

        [Test]
        public void TheNewFloorsProbe()
        {
            int seeds = Setting("FOUNDRY_SEEDS", 200);
            int first = Setting("FOUNDRY_FIRST_SEED", 1);
            Assert.That(first >= 1 && first + seeds - 1 <= 2000, Is.True,
                "M2's probe is an exploration: the seeds 1-2000 only (docs/56 rule 1), no confirmation block.");
            int parallel = Setting("FOUNDRY_PARALLEL", Math.Max(1, Environment.ProcessorCount / 2));
            int floors = Setting("FOUNDRY_FLOORS", DescentSimulation.FinaleFloor);
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            var variants = Variants().ToList();
            bool playShipped = Environment.GetEnvironmentVariable("NEW_SHIPPED") != "0";
            string cohortWord = Environment.GetEnvironmentVariable("NEW_COHORTS");
            var cohorts = AutopilotCohort.Cohorts.Where(c => string.IsNullOrEmpty(cohortWord) ||
                cohortWord.Split(',').Select(w => w.Trim()).Contains(c.Name)).ToList();
            var heroes = Heroes(Environment.GetEnvironmentVariable("NEW_HEROES") ?? "vanguard,ilya");
            int[] seedList = FoundryBatch.Seeds(first, seeds);

            var rows = new List<Row>();
            var options = new ParallelOptions { MaxDegreeOfParallelism = parallel };
            var started = DateTime.UtcNow;
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            {
                DescentSimulation.FoundryLevers shipped = FoundryCohorts.Levers(cohort, floors, realism);
                if (playShipped)
                    rows.AddRange(Play(hero, cohort.Name, "shipped", shipped, seedList, options));
                foreach (Variant variant in variants)
                {
                    DescentSimulation.FoundryLevers levers = DescentSimulation.NewFloorLevers(shipped, variant.Floor, variant.Key,
                        variant.Bell, variant.Ash);
                    levers.NewFloorLeash = variant.Leash;
                    levers.NewFloorRule = variant.Rule;
                    rows.AddRange(Play(hero, cohort.Name, variant.Key, levers, seedList, options));
                }
            }
            double minutes = (DateTime.UtcNow - started).TotalMinutes;
            File.WriteAllText(Path.Combine(output, "new-floors-probe.md"),
                Report(rows, variants, cohorts, heroes, seedList, floors, realism, minutes, playShipped));
            File.WriteAllText(Path.Combine(output, "new-floors-probe.csv"), Csv(rows, floors));
            Assert.That(rows.Count, Is.GreaterThan(0));
        }

        private static DescentSimulation.FoundryHero[] Heroes(string word)
        {
            var names = word.Split(',').Select(w => w.Trim().ToLowerInvariant()).ToList();
            var heroes = new List<DescentSimulation.FoundryHero>();
            if (names.Contains("all") || names.Contains("vanguard"))
                heroes.Add(DescentSimulation.Vanguard());
            if (names.Contains("all") || names.Contains("ilya"))
                heroes.Add(DescentSimulation.CinderArcanist());
            // Nix's own runs play its Daggers whether or not the roster's lever is on (docs/63 19.3).
            if (names.Contains("all") || names.Contains("nix"))
                heroes.Add(DescentSimulation.Riftblade());
            if (heroes.Count == 0)
                throw new ArgumentException("No hero in NEW_HEROES: " + word);
            return heroes.ToArray();
        }

        private static IEnumerable<Row> Play(DescentSimulation.FoundryHero hero, string cohort, string key,
            DescentSimulation.FoundryLevers levers, int[] seeds, ParallelOptions options)
        {
            var results = new DescentSimulation.FoundryResult[seeds.Length];
            Parallel.For(0, seeds.Length, options, i =>
            {
                DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, seeds[i], levers);
                for (DescentSimulation.FoundryResult floor = run; floor != null; floor = floor.NextFloor)
                {
                    floor.Kills.Clear();
                    floor.Kills.TrimExcess();
                    floor.WeaponWork.Clear();
                }
                results[i] = run;
            });
            return results.Select(r => new Row { Variant = key, Hero = hero.Id, Cohort = cohort, Run = r });
        }

        // One seed's new floor traced: NEW_TRACE_FLOOR (choir or observatory), NEW_TRACE_HERO (vanguard, ilya, nix),
        // NEW_TRACE_SEED (1), NEW_TRACE_COHORT (careful), NEW_BELL and NEW_ASH, FOUNDRY_REALISM (none by default),
        // FOUNDRY_FLOORS (1), into FOUNDRY_OUT as new-floor-trace-<floor>-<hero>-<cohort>-<seed>.txt.
        [Test]
        public void OneNewFloorRunTraced()
        {
            string floorWord = Environment.GetEnvironmentVariable("NEW_TRACE_FLOOR") ?? "choir";
            var floor = floorWord == "observatory" ? DescentSimulation.NewFloor.Observatory : DescentSimulation.NewFloor.Choir;
            DescentSimulation.FoundryHero hero = Heroes(Environment.GetEnvironmentVariable("NEW_TRACE_HERO") ?? "vanguard")[0];
            int seed = Setting("NEW_TRACE_SEED", 1);
            string cohortName = Environment.GetEnvironmentVariable("NEW_TRACE_COHORT") ?? "careful";
            AutopilotCohort.TryNamed(cohortName, out AutopilotCohort cohort);
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            DescentSimulation.FoundryLevers levers = DescentSimulation.NewFloorLevers(
                FoundryCohorts.Levers(cohort ?? AutopilotCohort.Careful, Setting("FOUNDRY_FLOORS", 1),
                    PilotRealism.Named(Environment.GetEnvironmentVariable("FOUNDRY_REALISM"))), floor, null, BaseBell(), BaseAsh());
            var lines = new List<string>();
            DescentSimulation.FoundryResult r = DescentSimulation.RunFoundry(hero, seed, levers, trace: lines.Add);
            lines.Add(FormattableString.Invariant(
                $"{r.FloorSeconds:0.000} end {r.Outcome} floor={r.NewFloorKey} level={r.Level} picks_at_warden={r.PicksAtGate} health_at_warden={r.HeroHealthAtGate:0.0}/{r.HeroMaximumAtGate:0.0} warden={r.WardenSeconds:0.0} death={r.DeathPhase} killer={r.Killer} tolls={r.BellTolls} struck={r.BellStruck} sheltered={r.BellSheltered} outside={r.BellOutside} bell_taken={r.BellTaken:0.0} answered={r.BellAnswered} unreachable={r.BellUnreachable} ignored={r.BellIgnored} bell_enemies={r.BellEnemiesStruck} bell_kills={r.BellKills} tides={r.AshTides} ash_s={r.AshSeconds:0.0} ash_taken={r.AshTaken:0.0} leashed={r.OpenLeashed}"));
            for (DescentSimulation.FoundryResult next = r.NextFloor; next != null; next = next.NextFloor)
                lines.Add(FormattableString.Invariant($"floor {next.Floor}: {next.FloorSeconds:0.000} end {next.Outcome} level={next.Level}"));
            File.WriteAllLines(Path.Combine(output, $"new-floor-trace-{DescentSimulation.KeyOf(floor)}-{hero.Name.ToLowerInvariant()}-{cohortName}-{seed}.txt"), lines);
            Assert.That(lines.Count, Is.GreaterThan(1));
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The readings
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

        // Floor 1's death by its killing blow: the floor's rule (bell, ash), the horde, a hall's or an elite room's wave, the
        // boss (its own blows and its slam); null for a floor 1 not died on.
        private static string Cause(DescentSimulation.FoundryResult floor)
        {
            if (floor.Outcome != DescentSimulation.FoundryOutcome.Died)
                return null;
            string killer = floor.Killer ?? string.Empty;
            if (killer == DescentSimulation.BellHarm)
                return "bell";
            if (killer == DescentSimulation.AshHarm)
                return "ash";
            if (killer.StartsWith("horde ", StringComparison.Ordinal))
                return "horde";
            if (killer.StartsWith("wave ", StringComparison.Ordinal))
            {
                int room = floor.DeathRoom - 1;
                return room >= 0 && room < floor.Kinds.Length && floor.Kinds[room] == RoomKind.Elite ? "elite" : "hall";
            }
            if (killer.StartsWith("escort ", StringComparison.Ordinal))
                return "boss";
            return "boss";
        }

        private static readonly string[] Causes = { "bell", "ash", "horde", "hall", "elite", "boss" };

        private static bool AtWarden(DescentSimulation.FoundryResult r) => r.LevelAtGate >= 0;
        private static float HealthAtWarden(DescentSimulation.FoundryResult r) => r.HeroHealthAtGate / Math.Max(1f, r.HeroMaximumAtGate);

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

        // The bootstrap SD of a P50 over the seeds (400 resamples of the runs, a fixed draw).
        private static float SeedNoise(IReadOnlyList<float> values)
        {
            if (values.Count < 2)
                return float.NaN;
            var random = new Random(66);
            var medians = new List<double>(400);
            var sample = new float[values.Count];
            for (int b = 0; b < 400; b++)
            {
                for (int i = 0; i < sample.Length; i++)
                    sample[i] = values[random.Next(values.Count)];
                medians.Add(Percentile(sample, .5f));
            }
            double mean = medians.Average();
            return (float)Math.Sqrt(medians.Sum(m => (m - mean) * (m - mean)) / (medians.Count - 1));
        }

        private static string F(float value, string format = "0") =>
            float.IsNaN(value) || float.IsInfinity(value) ? "-" : value.ToString(format, CultureInfo.InvariantCulture);

        private static string Signed(float value, string format = "0") =>
            float.IsNaN(value) || float.IsInfinity(value) ? "-" : (value > 0f ? "+" : string.Empty) + value.ToString(format, CultureInfo.InvariantCulture);

        private static string Mmss(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds))
                return "-";
            int whole = (int)Math.Round(seconds);
            return (whole / 60).ToString(CultureInfo.InvariantCulture) + ":" + (whole % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        private static string P3(List<float> values, Func<float, string> format) =>
            values.Count == 0 ? "-" : $"{format(Percentile(values, .1f))} / {format(Percentile(values, .5f))} / {format(Percentile(values, .9f))}";

        private static float Mean(IEnumerable<float> values)
        {
            var list = values.ToList();
            return list.Count == 0 ? float.NaN : list.Average();
        }

        private static string HeroName(string id) => id.Replace("hero_", string.Empty);

        private static List<DescentSimulation.FoundryResult> RunsOf(List<Row> rows, string hero, string cohort, string variant) =>
            rows.Where(r => r.Hero == hero && r.Cohort == cohort && r.Variant == variant).Select(r => r.Run).ToList();

        // One cell's headline numbers.
        private sealed class Cell
        {
            public float FloorP10, FloorP50, FloorP90, FloorNoise;
            public float Picks, PicksNoise, Health, HealthP25, HealthNoise;
            public float Warden;
            public int Reached, Fell, Cleared, Climbed, Runs;
            public Dictionary<string, int> Deaths = new Dictionary<string, int>();
        }

        private static Cell Read(List<DescentSimulation.FoundryResult> runs, int floors)
        {
            var cell = new Cell { Runs = runs.Count };
            var floor1 = runs.Where(r => r.Outcome == DescentSimulation.FoundryOutcome.Cleared).Select(r => r.FloorSeconds).ToList();
            cell.FloorP10 = Percentile(floor1, .1f);
            cell.FloorP50 = Percentile(floor1, .5f);
            cell.FloorP90 = Percentile(floor1, .9f);
            cell.FloorNoise = SeedNoise(floor1);
            var gated = runs.Where(AtWarden).ToList();
            var picks = gated.Select(r => (float)r.PicksAtGate).ToList();
            var health = gated.Select(HealthAtWarden).ToList();
            cell.Picks = Percentile(picks, .5f);
            cell.PicksNoise = SeedNoise(picks);
            cell.Health = Percentile(health, .5f);
            cell.HealthP25 = Percentile(health, .25f);
            cell.HealthNoise = SeedNoise(health);
            cell.Warden = Percentile(runs.Where(r => r.WardenSeconds >= 0f).Select(r => r.WardenSeconds).ToList(), .5f);
            cell.Reached = gated.Count;
            cell.Fell = runs.Count(r => r.WardenSeconds >= 0f);
            cell.Cleared = floor1.Count;
            cell.Climbed = runs.Count(r => Climbed(r, floors));
            foreach (string cause in Causes)
                cell.Deaths[cause] = runs.Count(r => Cause(r) == cause);
            return cell;
        }

        private static string Report(List<Row> rows, List<Variant> variants, List<AutopilotCohort> cohorts,
            DescentSimulation.FoundryHero[] heroes, int[] seeds, int floors, PilotRealism realism, double minutes, bool shipped)
        {
            var text = new StringBuilder();
            text.AppendLine("## docs/66 M2: the new floors probe in the simulation");
            text.AppendLine();
            text.AppendLine($"Seeds {seeds.First()}-{seeds.Last()} (exploration; docs/56 rule 1), heroes {string.Join(", ", heroes.Select(h => h.Name))}, cohorts {string.Join(", ", cohorts.Select(c => c.Name))}, " +
                            $"{(realism != null ? realism.Name + " hands" : "the frame-perfect pilot")}, {floors} floor(s). Every variant plays the same seeds as the shipped climb. " +
                            $"{rows.Count.ToString(CultureInfo.InvariantCulture)} runs in {minutes.ToString("0.0", CultureInfo.InvariantCulture)} minutes.");
            text.AppendLine();
            text.AppendLine("| Variant | What |");
            text.AppendLine("|---|---|");
            if (shipped)
                text.AppendLine("| shipped | today's floor 1 on the court: three halls, the Forge, two elite rooms, the gate's 3:30 hold, the Warden; the pit |");
            foreach (Variant variant in variants)
                text.AppendLine($"| {variant.Key} | {variant.What} |");
            text.AppendLine();

            var keys = (shipped ? new[] { "shipped" } : new string[0]).Concat(variants.Select(v => v.Key)).ToList();
            var cells = new Dictionary<(string, string, string), Cell>();
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            foreach (string key in keys)
                cells[(hero.Id, cohort.Name, key)] = Read(RunsOf(rows, hero.Id, cohort.Name, key), floors);

            text.AppendLine("### Floor 1 and the climb");
            text.AppendLine();
            text.AppendLine("Floor 1: the clears' active seconds, P10 / P50 / P90. At the Warden, as it walks out, P50: the picks earned (the level's offers and the bonus ones) and the health share (P25). " +
                            "Warden: the fights it fell in, P50 s; fell of reached. Floor 1's deaths by the killing blow. Of all seeds.");
            text.AppendLine();
            text.AppendLine("| Hero | Cohort | Variant | Floor 1 P10/P50/P90 | Picks at Warden | Health at Warden (P25) | Warden s | Warden fell | Floor 1 cleared | Climb completed | Deaths on floor 1: bell / ash / horde / hall / elite / boss |");
            text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            foreach (string key in keys)
            {
                Cell c = cells[(hero.Id, cohort.Name, key)];
                text.AppendLine($"| {HeroName(hero.Id)} | {cohort.Name} | {key} | {Mmss(c.FloorP10)} / {Mmss(c.FloorP50)} / {Mmss(c.FloorP90)} | {F(c.Picks)} | {F(c.Health, "0.00")} ({F(c.HealthP25, "0.00")}) | " +
                                $"{F(c.Warden, "0.0")} | {c.Fell}/{c.Reached} | {c.Cleared} | {c.Climbed} | {string.Join(" / ", Causes.Select(k => c.Deaths[k].ToString(CultureInfo.InvariantCulture)))} |");
            }
            text.AppendLine();

            // ---- The rule's readings ----
            text.AppendLine("### The rule's readings (floor 1, a run's mean)");
            text.AppendLine();
            text.AppendLine("The bell: tolls rung while the hero lived; the hero's reading of each front - struck / in a shadow / outside the hall; the tolls the pilot answered (it headed for a shelter), could reach no shelter for, or let pass by its habit; the health it took (the share of the hero's maximum); enemies struck, felled; strikes on the Warden. " +
                            "The ash: tides set out while the hero lived (the band's); seconds in the ash (P90); the drain's ticks; the health it took (share of the maximum); the seconds leaving it. Leashed: the horde enemies the leash retired.");
            text.AppendLine();
            text.AppendLine("| Hero | Cohort | Variant | Tolls | Struck / shadow / outside | Answered / unreachable / let pass | Bell took | Enemies struck / felled | Warden struck | Tides (band) | Ash s (P90) | Ticks | Ash took | Leaving s | Leashed |");
            text.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            foreach (string key in variants.Select(v => v.Key))
            {
                var runs = RunsOf(rows, hero.Id, cohort.Name, key);
                if (runs.Count == 0)
                    continue;
                float M(Func<DescentSimulation.FoundryResult, float> read) => Mean(runs.Select(read));
                text.AppendLine($"| {HeroName(hero.Id)} | {cohort.Name} | {key} | {F(M(r => r.BellTolls), "0.0")} | {F(M(r => r.BellStruck), "0.0")} / {F(M(r => r.BellSheltered), "0.0")} / {F(M(r => r.BellOutside), "0.0")} | " +
                                $"{F(M(r => r.BellAnswered), "0.0")} / {F(M(r => r.BellUnreachable), "0.0")} / {F(M(r => r.BellIgnored), "0.0")} | {F(M(r => r.BellTaken / Math.Max(1f, r.HeroMaximum)), "0.00")} | " +
                                $"{F(M(r => r.BellEnemiesStruck), "0")} / {F(M(r => r.BellKills), "0")} | {F(M(r => r.BellBossStruck), "0.0")} | {F(M(r => r.AshTides), "0.0")} ({F(M(r => r.AshBandTides), "0.0")}) | " +
                                $"{F(M(r => r.AshSeconds), "0.0")} ({F(Percentile(runs.Select(r => r.AshSeconds).ToList(), .9f), "0.0")}) | {F(M(r => r.AshTicks), "0.0")} | {F(M(r => r.AshTaken / Math.Max(1f, r.HeroMaximum)), "0.00")} | " +
                                $"{F(M(r => r.AshLeaveSeconds), "0.0")} | {F(M(r => r.OpenLeashed), "0")} |");
            }
            text.AppendLine();

            if (shipped)
            {
                text.AppendLine("### Against the targets (docs/66 M2's brief)");
                text.AppendLine();
                text.AppendLine("Each new floor's cell against the shipped court's, the same hero, cohort and seeds: picks at the Warden (P50, within 2), health at the Warden (P50, points, within 5), floor 1's P50 (4:10-4:50), " +
                                "the climb's completion (points; the clumsy cohort within about 3), floor 1's deaths to the rule (the careful pilot rarely, the clumsy more often). Noise: the bootstrap SD of the P50 over the seeds (picks / health points / floor s).");
                text.AppendLine();
                text.AppendLine("| Hero | Cohort | Variant | Picks Δ | Health Δ pts | Floor 1 P50 | Climb Δ pts | Rule deaths (of runs) | Noise: picks / health / floor |");
                text.AppendLine("|---|---|---|---|---|---|---|---|---|");
                foreach (var hero in heroes)
                foreach (AutopilotCohort cohort in cohorts)
                foreach (string key in variants.Select(v => v.Key))
                {
                    Cell c = cells[(hero.Id, cohort.Name, key)];
                    Cell s = cells[(hero.Id, cohort.Name, "shipped")];
                    if (c.Runs == 0 || s.Runs == 0)
                        continue;
                    float climbDelta = 100f * (c.Climbed - s.Climbed) / Math.Max(1, c.Runs);
                    int ruleDeaths = c.Deaths["bell"] + c.Deaths["ash"];
                    text.AppendLine($"| {HeroName(hero.Id)} | {cohort.Name} | {key} | {Signed(c.Picks - s.Picks)} | {Signed(100f * (c.Health - s.Health), "0.0")} | {Mmss(c.FloorP50)} | " +
                                    $"{(floors >= DescentSimulation.FinaleFloor ? Signed(climbDelta, "0.0") : "-")} | {ruleDeaths} | {F(c.PicksNoise, "0.00")} / {F(100f * c.HealthNoise, "0.0")} / {F(c.FloorNoise, "0.0")} |");
                }
                text.AppendLine();

                // The pooled read a variant: every playing cohort and hero.
                text.AppendLine("### A variant's read, every playing cohort and hero (careful, standing, first-card, clumsy)");
                text.AppendLine();
                text.AppendLine("| Variant | Picks Δ range | Health Δ range (pts) | Floor 1 P50 range | Clumsy climb Δ (pts, by hero) | Rule deaths careful / clumsy (of runs) | Bell or ash took, careful / clumsy (share of max, mean) |");
                text.AppendLine("|---|---|---|---|---|---|---|");
                var playing = cohorts.Where(c => c != AutopilotCohort.AutoFarmer).ToList();
                foreach (string key in variants.Select(v => v.Key))
                {
                    var picks = new List<float>();
                    var health = new List<float>();
                    var floor = new List<float>();
                    var clumsy = new List<string>();
                    int careDeaths = 0, clumsyDeaths = 0, careRuns = 0, clumsyRuns = 0;
                    var careTook = new List<float>();
                    var clumsyTook = new List<float>();
                    foreach (var hero in heroes)
                    foreach (AutopilotCohort cohort in playing)
                    {
                        Cell c = cells[(hero.Id, cohort.Name, key)];
                        Cell s = cells[(hero.Id, cohort.Name, "shipped")];
                        if (c.Runs == 0 || s.Runs == 0)
                            continue;
                        picks.Add(c.Picks - s.Picks);
                        health.Add(100f * (c.Health - s.Health));
                        floor.Add(c.FloorP50);
                        var runs = RunsOf(rows, hero.Id, cohort.Name, key);
                        float took = Mean(runs.Select(r => (r.BellTaken + r.AshTaken) / Math.Max(1f, r.HeroMaximum)));
                        if (cohort == AutopilotCohort.Careful)
                        {
                            careDeaths += c.Deaths["bell"] + c.Deaths["ash"];
                            careRuns += c.Runs;
                            careTook.Add(took);
                        }
                        if (cohort == AutopilotCohort.Clumsy)
                        {
                            clumsyDeaths += c.Deaths["bell"] + c.Deaths["ash"];
                            clumsyRuns += c.Runs;
                            clumsyTook.Add(took);
                            if (floors >= DescentSimulation.FinaleFloor)
                                clumsy.Add(HeroName(hero.Id) + " " + Signed(100f * (c.Climbed - s.Climbed) / Math.Max(1, c.Runs), "0.0"));
                        }
                    }
                    if (picks.Count == 0)
                        continue;
                    text.AppendLine($"| {key} | {Signed(picks.Min())} to {Signed(picks.Max())} | {Signed(health.Min(), "0.0")} to {Signed(health.Max(), "0.0")} | {Mmss(floor.Min())} to {Mmss(floor.Max())} | " +
                                    $"{(clumsy.Count > 0 ? string.Join(", ", clumsy) : "-")} | {careDeaths} of {careRuns} / {clumsyDeaths} of {clumsyRuns} | {F(Mean(careTook), "0.00")} / {F(Mean(clumsyTook), "0.00")} |");
                }
                text.AppendLine();
            }
            return text.ToString();
        }

        private static string Csv(List<Row> rows, int floors)
        {
            var text = new StringBuilder();
            text.AppendLine("variant,hero,cohort,seed,floor1,f1_outcome,f1_s,f1_cause,f1_phase,f1_killer,f1_level,level_at_warden,bonus_at_warden,altars,picks_at_warden,health_at_warden,warden_s,picks_at_end,floors_cleared,climbed,climb_s," +
                            "bell_tolls,bell_struck,bell_sheltered,bell_outside,bell_taken,bell_answered,bell_unreachable,bell_ignored,bell_enemies,bell_kills,bell_boss," +
                            "ash_tides,ash_band,ash_s,ash_ticks,ash_taken,ash_leave_s,leashed,horde_kills,chests,shelter_s,taken_horde,taken_wave,taken_warden,taken_slams,hero_max");
            foreach (Row row in rows)
            {
                DescentSimulation.FoundryResult r = row.Run;
                var all = Floors(r).ToList();
                string I(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
                text.AppendLine(string.Join(",", new[]
                {
                    row.Variant, HeroName(row.Hero), row.Cohort, r.Seed.ToString(CultureInfo.InvariantCulture), r.NewFloorKey ?? "court",
                    r.Outcome.ToString(), I(r.FloorSeconds), Cause(r) ?? "", r.DeathPhase ?? "", (r.Killer ?? "").Replace(",", " "),
                    r.Level.ToString(CultureInfo.InvariantCulture), r.LevelAtGate.ToString(CultureInfo.InvariantCulture),
                    r.BonusAtGate.ToString(CultureInfo.InvariantCulture), r.AltarsTaken.ToString(CultureInfo.InvariantCulture),
                    r.PicksAtGate.ToString(CultureInfo.InvariantCulture),
                    AtWarden(r) ? I(HealthAtWarden(r)) : "", I(r.WardenSeconds), r.PicksAtEnd.ToString(CultureInfo.InvariantCulture),
                    all.Count(f => f.Outcome == DescentSimulation.FoundryOutcome.Cleared).ToString(CultureInfo.InvariantCulture),
                    Climbed(r, floors) ? "1" : "0", I(all.Sum(f => f.FloorSeconds)),
                    r.BellTolls.ToString(CultureInfo.InvariantCulture), r.BellStruck.ToString(CultureInfo.InvariantCulture),
                    r.BellSheltered.ToString(CultureInfo.InvariantCulture), r.BellOutside.ToString(CultureInfo.InvariantCulture), I(r.BellTaken),
                    r.BellAnswered.ToString(CultureInfo.InvariantCulture), r.BellUnreachable.ToString(CultureInfo.InvariantCulture),
                    r.BellIgnored.ToString(CultureInfo.InvariantCulture), r.BellEnemiesStruck.ToString(CultureInfo.InvariantCulture),
                    r.BellKills.ToString(CultureInfo.InvariantCulture), r.BellBossStruck.ToString(CultureInfo.InvariantCulture),
                    r.AshTides.ToString(CultureInfo.InvariantCulture), r.AshBandTides.ToString(CultureInfo.InvariantCulture), I(r.AshSeconds),
                    r.AshTicks.ToString(CultureInfo.InvariantCulture), I(r.AshTaken), I(r.AshLeaveSeconds),
                    r.OpenLeashed.ToString(CultureInfo.InvariantCulture), r.HordeKills.ToString(CultureInfo.InvariantCulture),
                    r.ChestsOpened.ToString(CultureInfo.InvariantCulture), I(r.ShelterSeconds), I(r.TakenFromHorde), I(r.TakenFromWave),
                    I(r.TakenFromWarden), I(r.TakenFromSlams), I(r.HeroMaximum)
                }));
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
