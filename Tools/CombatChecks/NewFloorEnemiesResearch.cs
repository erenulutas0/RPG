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
    // docs/72 section 6 measured (E1): the four enemies of floors 4 and 5 (DescentSimulation.NewFloorEnemies.cs) against
    // today's floors 4-5 as development/floors-4-5.txt plays them - the placed, tiered climb with Choirmaster Nine and the
    // Starved Astronomer at their shipped shares and the raised finale - on the same seeds, every cohort asked, on docs/56's
    // exploration seeds 1-2000 only (no confirmation block).
    //
    // Variants (ENEMIES_VARIANTS, comma separated): "base", and any of thrall, husher, moths, stalker joined by "+" ("all" for
    // the four), then docs/72's sweeps as words: "thrall:tperiod=6:tshare=0.1:thp=350", "all:mesc=1".
    //   Thrall   tfirst tperiod twarn touter tshare thp (health) twait=1 (no warning while the great bell swings)
    //   Husher   hfirst hnext hpillar hhp (x the Grunt's)
    //   Moth     mspeed mhp mreach mwalk=1 (it walks: no wings) mevery=0 (the horde's small ones, every n-th; 1) mesc=0 (the elite post's
    //            and the gate's small ones stay)
    //   Stalker  sstand severy swarn sshare sleap (distance) sleaps=0 (never) shp (health)
    //   Floor 5's gate, to read what would give back what the moths ease: aweapon (the Astronomer's sextant x; not named, the floor's own, 0.64 since docs/82)
    //
    // Explicit:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorEnemiesResearch.TheFourEnemies"
    //
    // Environment, all optional: FOUNDRY_SEEDS (200), FOUNDRY_FIRST_SEED (1; refuses a seed past 2000), FOUNDRY_PARALLEL (8),
    // FOUNDRY_OUT (the repository's TestResults), FOUNDRY_REALISM (typical; "none" the frame-perfect pilot), ENEMIES_COHORTS
    // (careful,standing,first-card,clumsy), ENEMIES_FLOORS (6, the whole climb), ENEMIES_VARIANTS (base,all), ENEMIES_TAG.
    // Writes <tag>new-floor-enemies.md and a row a run in <tag>new-floor-enemies.csv; several csv files of one block of seeds
    // each are read together by ENEMIES_MERGE (a list of files, ";" between them) with TheTablesFromRows.
    [Explicit("docs/72 E1's measurement: run it by name.")]
    public sealed class NewFloorEnemiesResearch
    {
        // What a run says, a floor of it: kept as numbers so a table reads from memory or from the csv alike.
        private static readonly string[] Columns =
        {
            "reached", "cleared", "seconds", "health_after", "taken", "elite_met", "elite_fell", "elite_seconds", "elite_reach_s",
            "elite_taken", "elite_leader_taken", "bell_tolls", "bell_struck", "bell_hushed_struck", "bell_hollow", "bell_unreachable",
            "warnings", "rings", "ring_struck", "ring_inside", "ring_in", "ring_out", "ring_ignored", "ring_bell", "mauls", "ring_taken",
            "spots", "spot_struck", "spot_ignored", "leaps", "leaps_spent", "leaps_up", "kicks", "spot_taken",
            "hushers", "hushes", "hush_s", "husher_fell", "husher_fell_hushing", "husher_left", "husher_on", "hushed_tolls",
            "small_taken", "small_kills", "grunt_taken", "fight_s", "horde_taken", "ash_s", "leashed",
            "horde_alive", "horde_grunts", "grunt_life", "grunt_fire", "horde_runners", "runner_life", "runner_fire", "small_life", "small_fire"
        };

        private sealed class Row
        {
            public string Variant;
            public string Hero;
            public string Cohort;
            public int Seed;
            public bool Completed;
            public string Killer = string.Empty;
            public int DeathFloor;
            public string DeathPhase = string.Empty;
            // Floors 4 and 5, Columns' order.
            public float[][] Floors = { new float[Columns.Length], new float[Columns.Length] };

            public float Of(int floor, string column) => Floors[floor - 4][Array.IndexOf(Columns, column)];
        }

        internal static void Apply(string key, DescentSimulation.FoundryLevers levers)
        {
            if (key == "base")
                return;
            string[] parts = key.Split(new[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string who in parts[0].Split('+'))
                switch (who)
                {
                    case "all": levers.NewFloorEnemies = true; break;
                    case "thrall": levers.NewFloorThrall = true; break;
                    case "husher": levers.NewFloorHusher = true; break;
                    case "moths": levers.NewFloorMoths = true; break;
                    case "stalker": levers.NewFloorStalker = true; break;
                    default: throw new ArgumentException("No such enemy: " + who);
                }
            var thrall = new BellThrallLevers();
            var husher = new HusherLevers();
            var stalker = new LensStalkerLevers();
            for (int i = 1; i < parts.Length; i++)
            {
                string[] pair = parts[i].Split('=');
                float value = float.Parse(pair[1], CultureInfo.InvariantCulture);
                switch (pair[0])
                {
                    case "tfirst": thrall.FirstSeconds = value; break;
                    case "tperiod": thrall.PeriodSeconds = value; break;
                    case "twarn": thrall.WarningSeconds = value; break;
                    case "touter": thrall.OuterRadius = value; break;
                    case "tshare": thrall.HeroShare = value; break;
                    case "thp": levers.ThrallHealth = value; break;
                    case "twait": levers.ThrallWaitsForTheBell = value > 0f; break;
                    case "hfirst": husher.FirstSeconds = value; break;
                    case "hnext": husher.NextSeconds = value; break;
                    case "hpillar": husher.PillarRange = value; break;
                    case "hhp": husher.HealthScale = value; break;
                    case "mspeed": levers.MothSpeed = value; break;
                    case "mevery": levers.MothEvery = (int)value; break;
                    case "mhp": levers.MothHealth = value; break;
                    case "mreach": levers.MothReach = value; break;
                    case "mwalk": levers.MothWalks = value > 0f; break;
                    case "mesc": levers.NewFloorMothEscorts = value > 0f; break;
                    case "sstand": stalker.StandRange = value; stalker.WalkRange = value + 2f; break;
                    case "severy": stalker.SpotEvery = value; break;
                    case "swarn": stalker.SpotWarning = value; break;
                    case "sshare": stalker.SpotShare = value; break;
                    case "sleap": stalker.LeapDistance = value; break;
                    case "sleaps": stalker.Leaps = value > 0f; break;
                    case "shp": levers.StalkerHealth = value; break;
                    case "aweapon": levers.AstronomerWeaponScale = value; break;
                    default: throw new ArgumentException("Unknown word: " + parts[i]);
                }
            }
            thrall.Check();
            husher.Check();
            stalker.Check();
            levers.ThrallLevers = thrall;
            levers.HusherLevers = husher;
            levers.StalkerLevers = stalker;
        }

        // Today's floors 4-5 (floors-4-5.txt) for a cohort, with a variant's enemies.
        internal static DescentSimulation.FoundryLevers Levers(AutopilotCohort cohort, int floors, PilotRealism realism, string key)
        {
            DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, floors, realism).Copy(key);
            levers.NewFloorsPlaced = true;
            levers.NewFloorsTiered = true;
            levers.NewFloorsFinaleRaised = true;
            levers.NewFloorBoss = DescentSimulation.NewFloorBoss.Own;
            levers.NewFloorAstronomer = true;
            Apply(key, levers);
            return levers;
        }

        [Test]
        public void TheFourEnemies()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int seeds = Setting("FOUNDRY_SEEDS", 200);
            int first = Setting("FOUNDRY_FIRST_SEED", 1);
            Assert.That(first >= 1 && first + seeds - 1 <= 2000, Is.True,
                "E1's probe is an exploration: the seeds 1-2000 only (docs/56 rule 1), no confirmation block.");
            int floors = Setting("ENEMIES_FLOORS", 6);
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            string cohortWord = Environment.GetEnvironmentVariable("ENEMIES_COHORTS") ?? "careful,standing,first-card,clumsy";
            var cohorts = AutopilotCohort.Cohorts.Where(c => cohortWord.Split(',').Select(w => w.Trim()).Contains(c.Name)).ToList();
            var variants = (Environment.GetEnvironmentVariable("ENEMIES_VARIANTS") ?? "base,all").Split(',').Select(w => w.Trim())
                .Where(w => w.Length > 0).ToList();
            var options = new ParallelOptions { MaxDegreeOfParallelism = Setting("FOUNDRY_PARALLEL", 8) };
            int[] seedList = FoundryBatch.Seeds(first, seeds);
            var rows = new List<Row>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
            foreach (AutopilotCohort cohort in cohorts)
            {
                foreach (string key in variants)
                {
                    DescentSimulation.FoundryLevers levers = Levers(cohort, floors, realism, key);
                    var played = new Row[seedList.Length];
                    Parallel.For(0, seedList.Length, options,
                        i => played[i] = Read(DescentSimulation.RunFoundry(hero, seedList[i], levers), key, hero.Id, cohort.Name, floors));
                    rows.AddRange(played);
                }
                TestContext.Progress.WriteLine($"{hero.Name} {cohort.Name}: {watch.Elapsed.TotalMinutes:0.0} min");
            }
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            string tag = Environment.GetEnvironmentVariable("ENEMIES_TAG") ?? string.Empty;
            File.WriteAllText(Path.Combine(output, tag + "new-floor-enemies.csv"), Csv(rows));
            File.WriteAllText(Path.Combine(output, tag + "new-floor-enemies.md"),
                Report(rows, $"{(realism != null ? realism.Name : "frame-perfect")} hands, played to floor {floors}, {watch.Elapsed.TotalMinutes:0} min"));
            Assert.That(rows.Count, Is.GreaterThan(0));
        }

        // The same tables from csv files already written (ENEMIES_MERGE): blocks of seeds, or variants, played apart.
        [Test]
        public void TheTablesFromRows()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string[] files = (Environment.GetEnvironmentVariable("ENEMIES_MERGE") ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            Assert.That(files, Is.Not.Empty, "ENEMIES_MERGE names the csv files");
            var rows = files.SelectMany(f => File.ReadLines(f).Skip(1).Select(FromCsv)).ToList();
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, (Environment.GetEnvironmentVariable("ENEMIES_TAG") ?? string.Empty) + "new-floor-enemies.md"),
                Report(rows, files.Length + " files"));
        }

        // One run traced from floor 4 on (ENEMIES_VARIANTS' first, ENEMIES_COHORTS' first, FOUNDRY_FIRST_SEED, ENEMIES_HERO
        // "ilya" for Ilya), to <tag>new-floor-enemies-trace.txt.
        [Test]
        public void OneClimbTraced()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            string cohortWord = (Environment.GetEnvironmentVariable("ENEMIES_COHORTS") ?? "careful").Split(',')[0].Trim();
            string key = (Environment.GetEnvironmentVariable("ENEMIES_VARIANTS") ?? "all").Split(',')[0].Trim();
            var lines = new List<string>();
            bool on = false;
            DescentSimulation.RunFoundry((Environment.GetEnvironmentVariable("ENEMIES_HERO") ?? "vanguard") == "ilya"
                    ? DescentSimulation.CinderArcanist() : DescentSimulation.Vanguard(),
                Setting("FOUNDRY_FIRST_SEED", 1),
                Levers(AutopilotCohort.Cohorts.First(c => c.Name == cohortWord), Setting("ENEMIES_FLOORS", 6), realism, key), trace: line =>
                {
                    on |= line.Contains(" floor_descend floor=4 ");
                    if (on)
                        lines.Add(line);
                });
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            File.WriteAllLines(Path.Combine(output, (Environment.GetEnvironmentVariable("ENEMIES_TAG") ?? string.Empty) + "new-floor-enemies-trace.txt"), lines);
        }

        private static Row Read(DescentSimulation.FoundryResult run, string key, string hero, string cohort, int floors)
        {
            var row = new Row { Variant = key, Hero = hero.Replace("hero_", string.Empty), Cohort = cohort, Seed = run.Seed };
            int n = 0;
            bool all = true;
            for (DescentSimulation.FoundryResult f = run; f != null; f = f.NextFloor)
            {
                n++;
                bool cleared = f.Outcome == DescentSimulation.FoundryOutcome.Cleared;
                all &= cleared;
                if (!cleared)
                {
                    row.DeathFloor = n;
                    row.Killer = (f.Killer ?? f.Outcome.ToString()).Replace(',', ';');
                    row.DeathPhase = (f.DeathPhase ?? string.Empty).Replace(',', ';');
                }
                if (n != 4 && n != 5)
                    continue;
                float max = Math.Max(1f, f.HeroMaximum);
                DescentSimulation.EliteFight? elite = f.EliteFights != null && f.EliteFights.Count > 0 ? f.EliteFights[0] : (DescentSimulation.EliteFight?)null;
                row.Floors[n - 4] = new[]
                {
                    1f, cleared ? 1f : 0f, f.FloorSeconds, cleared ? f.HeroHealth / max : 0f,
                    (f.TakenFromHorde + f.TakenFromWave + f.TakenFromWarden + f.TakenFromSlams + f.TakenFromHazards) / max,
                    f.EliteFought > 0f ? 1f : 0f, elite.HasValue ? 1f : 0f, elite?.Lifetime ?? 0f, elite?.InReach ?? 0f,
                    f.EliteTaken / max, f.EliteTakenFromLeader / max, f.BellTolls - f.NineTolls, f.BellStruck - f.NineStruck, f.BellStruckHushed,
                    f.BellHollowFound, f.BellUnreachable,
                    f.ThrallWarnings, f.ThrallRings, f.ThrallStruck, f.ThrallInside, f.ThrallWentIn, f.ThrallWentOut, f.ThrallIgnored,
                    f.ThrallWithTheBell, f.ThrallMauls, f.ThrallRingTaken / max,
                    f.StalkerSpots, f.StalkerStruck, f.StalkerIgnored, f.StalkerLeaps, f.StalkerLeapsSpent, f.StalkerLeapsUp, f.StalkerKicks,
                    f.StalkerSpotTaken / max,
                    f.Hushers, f.HusherHushes, f.HushSeconds, f.HusherFell, f.HusherFellHushing, f.HusherLeft, f.HusherWalkedOn, f.HushedTolls,
                    f.TakenFromSmall / max, f.SmallKills, f.TakenFromGrunts / max, Math.Max(0f, f.WardenSeconds), f.TakenFromHorde / max,
                    f.AshSeconds, f.OpenLeashed,
                    f.HordeMeanAlive, Count(f, "Grunt"), Life(f, "Grunt", false), Life(f, "Grunt", true), Count(f, "Runner"),
                    Life(f, "Runner", false), Life(f, "Runner", true),
                    Math.Max(Life(f, "Cinder Mite", false), Life(f, "Void Moth", false)), Math.Max(Life(f, "Cinder Mite", true), Life(f, "Void Moth", true))
                };
            }
            row.Completed = all && n == floors;
            return row;
        }

        // The horde's bodies of a kind felled on the floor, and their mean life or their mean seconds under fire.
        private static int Count(DescentSimulation.FoundryResult f, string kind) => f.Kills.Count(k => k.Horde && k.Kind == kind);

        private static float Life(DescentSimulation.FoundryResult f, string kind, bool underFire)
        {
            var of = f.Kills.Where(k => k.Horde && k.Kind == kind).ToList();
            return of.Count == 0 ? 0f : of.Average(k => underFire ? k.UnderFire : k.Lifetime);
        }

        // ---- The tables ----------------------------------------------------------------------------------------------

        private static string Report(List<Row> rows, string how)
        {
            var variants = rows.Select(r => r.Variant).Distinct().ToList();
            var cohorts = AutopilotCohort.Cohorts.Select(c => c.Name).Where(c => rows.Any(r => r.Cohort == c)).ToList();
            var heroes = rows.Select(r => r.Hero).Distinct().ToList();
            var md = new StringBuilder("# docs/72 E1: the four enemies of floors 4-5 against today's\n\n");
            md.AppendLine($"Seeds {rows.Min(r => r.Seed)}-{rows.Max(r => r.Seed)} a hero ({string.Join(", ", heroes)}), {how}. Every variant against `base` on the same seeds; the interval a seed-level bootstrap, both heroes of a seed together, 10,000 resamples, 90 %. Research only.\n");

            List<Row> Cell(string v, string c, string hero = null) => rows.Where(r => r.Variant == v && r.Cohort == c && (hero == null || r.Hero == hero))
                .OrderBy(r => r.Seed).ThenBy(r => r.Hero, StringComparer.Ordinal).ToList();

            md.AppendLine("## The climb (docs/56's bar: careful, first-card and clumsy at least -1.0, the bound at least -1.5; standing at most +1.0)\n");
            md.AppendLine("| Variant | Cohort | Completed | Change (90 % CI) | Bar | " + string.Join(" | ", heroes.Select(h => h + " change")) + " | Floor 4 cleared | Floor 5 cleared | Floor 4 s | Floor 5 s | Health after 4 / 5 |");
            md.AppendLine("|---|---|---|---|---|" + string.Concat(heroes.Select(_ => "---|")) + "---|---|---|---|---|");
            foreach (string v in variants)
            foreach (string c in cohorts)
            {
                var b = Cell(v, c);
                var a = Cell("base", c);
                string change = "-", bar = "-";
                if (v != "base" && a.Count == b.Count && a.Count > 0)
                {
                    var (point, low, high) = Paired(a, b);
                    change = $"{Signed(point)} ({Signed(low)} to {Signed(high)})";
                    bar = c == "standing" ? point <= 1.0 ? "pass" : "FAIL" : point >= -1.0 && low >= -1.5 ? "pass" : "FAIL";
                }
                string Hero(string h) => v == "base" ? "-" : Signed(Paired(Cell("base", c, h), Cell(v, c, h)).Point);
                md.AppendLine($"| {v} | {c} | {Percent(b.Count(r => r.Completed), b.Count)} | {change} | {bar} | " + string.Join(" | ", heroes.Select(Hero)) +
                              $" | {Cleared(b, 4)} | {Cleared(b, 5)} | {P50(b, 4, "seconds", "cleared")} | {P50(b, 5, "seconds", "cleared")} | {Mean(b, 4, "health_after", "cleared", "0.00")} / {Mean(b, 5, "health_after", "cleared", "0.00")} |");
            }

            md.AppendLine("\n## The elite fights (walk-in to fall, P50 (P10-P90) s; against base's P50 on the floor; health lost while the wave stood, % of maximum a fight met: in all / to the leader)\n");
            md.AppendLine("| Variant | Cohort | Floor 4 | x base | Met, fell | Lost | Floor 5 | x base | Met, fell | Lost |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (string v in variants)
            foreach (string c in cohorts)
            {
                var b = Cell(v, c);
                var a = Cell("base", c);
                string Side(int f)
                {
                    var s = Values(b, f, "elite_seconds", "elite_fell");
                    float mine = Percentile(s, .5f), theirs = Percentile(Values(a, f, "elite_seconds", "elite_fell"), .5f);
                    return $"{F(mine)} ({F(Percentile(s, .1f), "0")}-{F(Percentile(s, .9f), "0")}) | {F(mine / theirs, "0.00")} | {Values(b, f, "elite_met").Count(x => x > 0f)}, {s.Count} | {Mean(b, f, "elite_taken", "elite_met", "0.0", 100f)} / {Mean(b, f, "elite_leader_taken", "elite_met", "0.0", 100f)}";
                }
                md.AppendLine($"| {v} | {c} | {Side(4)} | {Side(5)} |");
            }

            md.AppendLine("\n## The Bell Thrall (a fight met)\n");
            md.AppendLine("| Variant | Cohort | Warnings | Rings | Struck | Inside as it starts | Went in / away | Let pass | With the great bell in 1 s | Mauls | Ring took % |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (string v in variants.Where(v => rows.Any(r => r.Variant == v && r.Of(4, "warnings") > 0f)))
            foreach (string c in cohorts)
            {
                var b = Cell(v, c);
                string M(string column, string format = "0.00", float by = 1f) => Mean(b, 4, column, "elite_met", format, by);
                md.AppendLine($"| {v} | {c} | {M("warnings")} | {M("rings")} | {M("ring_struck", "0.000")} | {M("ring_inside")} | {M("ring_in")} / {M("ring_out")} | {M("ring_ignored")} | {M("ring_bell", "0.000")} | {M("mauls")} | {M("ring_taken", "0.0", 100f)} |");
            }

            md.AppendLine("\n## The Lens Stalker (a fight met)\n");
            md.AppendLine("| Variant | Cohort | Spots | Struck | Let pass | Leaps | Spent on no ground | Up a level | Kicks | In the hero's reach s | Spot took % |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (string v in variants.Where(v => rows.Any(r => r.Variant == v && r.Of(5, "spots") > 0f)))
            foreach (string c in cohorts)
            {
                var b = Cell(v, c);
                string M(string column, string format = "0.00", float by = 1f) => Mean(b, 5, column, "elite_met", format, by);
                md.AppendLine($"| {v} | {c} | {M("spots")} | {M("spot_struck", "0.000")} | {M("spot_ignored")} | {M("leaps")} | {M("leaps_spent", "0.000")} | {M("leaps_up")} | {M("kicks")} | {Mean(b, 5, "elite_reach_s", "elite_fell", "0.0")} | {M("spot_taken", "0.0", 100f)} |");
            }

            md.AppendLine("\n## The great bell and the Husher (a floor 4 reached; the great bell before Nine takes it)\n");
            md.AppendLine("| Variant | Cohort | Tolls | Hero struck | ...in the hollow shadow | Hollow found | No shelter in reach | Hushers | Hushes | Pillar out s | Fell (hushing) | Leashed | Walked on | Tolls with a pillar out | Lost to Grunts and Hushers % |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (string v in variants)
            foreach (string c in cohorts)
            {
                var b = Cell(v, c);
                string M(string column, string format = "0.00", float by = 1f) => Mean(b, 4, column, "reached", format, by);
                md.AppendLine($"| {v} | {c} | {M("bell_tolls", "0.0")} | {M("bell_struck")} | {M("bell_hushed_struck", "0.000")} | {M("bell_hollow")} | {M("bell_unreachable")} | {M("hushers")} | {M("hushes")} | {M("hush_s", "0.0")} | {M("husher_fell")} ({M("husher_fell_hushing")}) | {M("husher_left")} | {M("husher_on")} | {M("hushed_tolls")} | {M("grunt_taken", "0.0", 100f)} |");
            }

            md.AppendLine("\n## The small ones on floor 5 (Wraiths in base, moths; escorts included; a floor 5 reached)\n");
            md.AppendLine("| Variant | Cohort | Felled | Took % of maximum | The horde took % | Leashed away | All blows took % |");
            md.AppendLine("|---|---|---|---|---|---|---|");
            foreach (string v in variants)
            foreach (string c in cohorts)
            {
                var b = Cell(v, c);
                string M(string column, string format = "0.0", float by = 1f) => Mean(b, 5, column, "reached", format, by);
                md.AppendLine($"| {v} | {c} | {M("small_kills")} | {M("small_taken", "0.0", 100f)} | {M("horde_taken", "0.0", 100f)} | {M("leashed")} | {M("taken", "0.0", 100f)} |");
            }

            md.AppendLine("\n## Floor 5's horde (a floor 5 reached: the living at once; felled, life s, under fire s)\n");
            md.AppendLine("| Variant | Cohort | Alive | Grunts | Runners | Small ones | Grunts' harm % |");
            md.AppendLine("|---|---|---|---|---|---|---|");
            foreach (string v in variants)
            foreach (string c in cohorts)
            {
                var b = Cell(v, c);
                string M(string column, string format = "0.0", float by = 1f) => Mean(b, 5, column, "reached", format, by);
                md.AppendLine($"| {v} | {c} | {M("horde_alive")} | {M("horde_grunts")}, {M("grunt_life")}, {M("grunt_fire", "0.00")} | {M("horde_runners")}, {M("runner_life")}, {M("runner_fire", "0.00")} | {M("small_kills")}, {M("small_life")}, {M("small_fire", "0.00")} | {M("grunt_taken", "0.0", 100f)} |");
            }

            md.AppendLine("\n## Deaths on floors 4 and 5 by the killing blow\n");
            md.AppendLine("| Variant | Cohort | Floor 4 | Floor 5 |");
            md.AppendLine("|---|---|---|---|");
            foreach (string v in variants)
            foreach (string c in cohorts)
            {
                var b = Cell(v, c);
                string Deaths(int f)
                {
                    var died = b.Where(r => r.DeathFloor == f).ToList();
                    return died.Count + (died.Count == 0 ? string.Empty : ": " + string.Join(", ", died.GroupBy(r => r.Killer).OrderByDescending(g => g.Count()).Take(6).Select(g => g.Key + " " + g.Count())));
                }
                md.AppendLine($"| {v} | {c} | {Deaths(4)} | {Deaths(5)} |");
            }
            return md.ToString();
        }

        private static List<float> Values(IEnumerable<Row> rows, int floor, string column, string of = null) =>
            rows.Where(r => r.Of(floor, "reached") > 0f && (of == null || r.Of(floor, of) > 0f)).Select(r => r.Of(floor, column)).ToList();

        private static string Mean(IEnumerable<Row> rows, int floor, string column, string of, string format, float by = 1f)
        {
            var values = Values(rows, floor, column, of);
            return values.Count == 0 ? "-" : F(values.Average(v => (double)v) * by, format);
        }

        private static string P50(IEnumerable<Row> rows, int floor, string column, string of) => F(Percentile(Values(rows, floor, column, of), .5f));

        private static string Cleared(List<Row> rows, int floor)
        {
            var reached = Values(rows, floor, "cleared");
            return Percent(reached.Count(x => x > 0f), reached.Count);
        }

        // The change of the completion rate in points of all runs (b - a) and its 90 % interval, docs/56's: seeds resampled,
        // every hero of a seed together, 10,000 resamples, a fixed draw.
        private static (double Point, double Low, double High) Paired(List<Row> a, List<Row> b)
        {
            if (a.Count == 0 || a.Count != b.Count)
                return (double.NaN, double.NaN, double.NaN);
            var bySeed = new Dictionary<int, int>();
            for (int i = 0; i < a.Count; i++)
            {
                if (a[i].Seed != b[i].Seed || a[i].Hero != b[i].Hero)
                    throw new InvalidOperationException("The runs do not pair.");
                bySeed.TryGetValue(a[i].Seed, out int sum);
                bySeed[a[i].Seed] = sum + (b[i].Completed ? 1 : 0) - (a[i].Completed ? 1 : 0);
            }
            int[] diff = bySeed.OrderBy(p => p.Key).Select(p => p.Value).ToArray();
            double point = 100.0 * diff.Sum() / a.Count;
            var random = new Random(72);
            var draws = new double[10000];
            for (int k = 0; k < draws.Length; k++)
            {
                int sum = 0;
                for (int i = 0; i < diff.Length; i++)
                    sum += diff[random.Next(diff.Length)];
                draws[k] = 100.0 * sum / a.Count;
            }
            Array.Sort(draws);
            return (point, draws[(int)(.05 * (draws.Length - 1))], draws[(int)(.95 * (draws.Length - 1))]);
        }

        private static float Percentile(List<float> values, float p)
        {
            if (values.Count == 0)
                return float.NaN;
            var sorted = values.OrderBy(v => v).ToList();
            float index = p * (sorted.Count - 1);
            int low = (int)Math.Floor(index);
            return sorted[low] + (sorted[Math.Min(sorted.Count - 1, low + 1)] - sorted[low]) * (index - low);
        }

        private static string F(double value, string format = "0.0") =>
            double.IsNaN(value) || double.IsInfinity(value) ? "-" : value.ToString(format, CultureInfo.InvariantCulture);

        private static string Signed(double value) =>
            double.IsNaN(value) ? "-" : (value > 0 ? "+" : string.Empty) + value.ToString("0.00", CultureInfo.InvariantCulture);

        private static string Percent(int count, int of) => of == 0 ? "-" : F(100.0 * count / of) + " %";

        private static string Csv(List<Row> rows)
        {
            var text = new StringBuilder("option,hero,cohort,seed,completed,death_floor,killer,death_phase");
            foreach (int f in new[] { 4, 5 })
                foreach (string column in Columns)
                    text.Append(",f").Append(f).Append('_').Append(column);
            text.Append('\n');
            foreach (Row r in rows)
            {
                text.Append(r.Variant).Append(',').Append(r.Hero).Append(',').Append(r.Cohort).Append(',').Append(r.Seed).Append(',')
                    .Append(r.Completed ? 1 : 0).Append(',').Append(r.DeathFloor).Append(',').Append(r.Killer).Append(',').Append(r.DeathPhase);
                foreach (float[] floor in r.Floors)
                    foreach (float value in floor)
                        text.Append(',').Append(value.ToString("0.####", CultureInfo.InvariantCulture));
                text.Append('\n');
            }
            return text.ToString();
        }

        private static Row FromCsv(string line)
        {
            string[] p = line.Split(',');
            var row = new Row
            {
                Variant = p[0], Hero = p[1], Cohort = p[2], Seed = int.Parse(p[3], CultureInfo.InvariantCulture), Completed = p[4] == "1",
                DeathFloor = int.Parse(p[5], CultureInfo.InvariantCulture), Killer = p[6], DeathPhase = p[7]
            };
            for (int f = 0; f < 2; f++)
                for (int k = 0; k < Columns.Length; k++)
                    row.Floors[f][k] = float.Parse(p[8 + f * Columns.Length + k], CultureInfo.InvariantCulture);
            return row;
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
