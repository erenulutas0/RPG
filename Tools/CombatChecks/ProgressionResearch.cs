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
    // docs/67's measurement: progression and time pressure (the owner's phone session of 2026-12-06). Today's game
    // (`shipped`) against docs/67's lever (FoundryLevers.Progression: the danger curve, the horde's pay past the clock, the
    // overlevel, the sweep's share) and its variants, the whole climb (floors 1-3 and the finale) with human hands, every
    // playing cohort and docs/67's pilots (FoundryLevers.ProgressionPilot), the Vanguard, Ilya and Nix, on the exploration
    // seeds 1-2000 only (docs/56 rule 1: no confirmation block is spent here). Each option plays the same seeds as `shipped`.
    //
    // Pilots (PROGRESSION_PILOTS): the cohorts by name (careful, standing, first-card, clumsy, auto-farmer); `farmer` (the
    // careful pilot staying at the last hall before the gate while its health holds half its maximum); `farm-N` (the farmer
    // leaving too once the floor's clock reads 300 + 60 N s - the power a minute against its risk); `no-pickup` (the
    // first-card pilot walking to no drop: docs/67's rusher); `slow` (the careful pilot lingering 360 s a floor among its
    // marked halls: the owner's 7-9 minute floors). A key may change a number: "farmer~hp=.4", "slow~budget=240~hands=slow",
    // "slow~linger=80" (seconds a hall), "farm-3~hp=.35", "careful~cohort=clumsy".
    //
    // Options (PROGRESSION_OPTIONS): `shipped` (today), `aa-f1` (docs/56's A/A from floor 1), `lever`
    // (ProgressionLever.Proposed), and a key changing the lever's
    // numbers: "lever~hstep=1.05~hrise=.005~dstep=1.03~drise=.004~step=15~crowd=180~rate=8~champ=40/200/3/1.5/5~hold=1
    // ~over=.5~sweep=.5~knee=300~hin=1~din=.5~tin=.5~rin=1~magnet=3~reveal=1" (magnet: the gate's magnet's reach, 0 none;
    // reveal: the boss's reveal pulls every drop lying, research only - docs/67 section 14).
    //
    // Explicit, so a plain `dotnet test` skips it:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~ProgressionResearch"
    //
    // Environment, all optional: FOUNDRY_SEEDS (200), FOUNDRY_FIRST_SEED (1; refused past 2000 unless PROGRESSION_CONFIRM
    // names the fresh block it reads, "<first>-<last>", for one candidate beside `shipped`), FOUNDRY_PARALLEL (the processors),
    // FOUNDRY_OUT (the repository's TestResults), FOUNDRY_REALISM (typical), PROGRESSION_OPTIONS (shipped,lever),
    // PROGRESSION_PILOTS (careful,standing,first-card,clumsy,auto-farmer,farmer,no-pickup,slow), PROGRESSION_HEROES
    // (vanguard,ilya,nix). Writes progression.md and progression.csv (a row a run; paired_bootstrap.py reads its `cohort`
    // column for the docs/56 read), rewritten after each option.
    [Explicit("docs/67's measurement: run it by name.")]
    public sealed class ProgressionResearch
    {
        private const int Floors = 4;

        private sealed class Option
        {
            public string Key;
            public string What;
            public ProgressionLever Lever;
            public Action<DescentSimulation.FoundryLevers> Set = _ => { };
        }

        private sealed class Pilot
        {
            public string Key;
            public AutopilotCohort Cohort;
            public DescentSimulation.ProgressionPilot Habit;
            public PilotRealism Hands;
        }

        private sealed class FloorRead
        {
            public string Outcome = "-";
            public float Seconds = -1f;
            public float ClockAtGate = -1f;
            public int LevelAtGate = -1;
            public int PicksAtGate = -1;
            public int LevelEnd = -1;
            public float Boss = -1f;
            public float Gap = -1f;
            public float Drought = -1f;
            public float DroughtFrom = -1f;
            public int DroughtKills;
            public int[] Offers = new int[4];
            public int Stuck;
            public int Over;
            public int Champions;
            public float FarmSeconds;
            public float FarmFrom = -1f;
            public float FarmTo = -1f;
            public int FarmFromLevel = -1;
            public int FarmToLevel = -1;
            public int FarmKneeLevel = -1;
            public float Linger;
            public int Danger = -1;
            public float HealthAtGate = -1f;
            public float MaximumAtGate = -1f;
            public int Kills;
        }

        private sealed class RunRead
        {
            public string Option;
            public string Pilot;
            public string Hero;
            public int Seed;
            public bool Completed;
            public int DiedOn;
            public string DeathPhase = string.Empty;
            public string Killer = string.Empty;
            public float DeathClock = -1f;
            public float Climb;
            public readonly FloorRead[] Floor = { new FloorRead(), new FloorRead(), new FloorRead(), new FloorRead() };
        }

        private static IEnumerable<Pilot> Pilots(string[] keys, PilotRealism hands)
        {
            foreach (string key in keys)
            {
                string[] parts = key.Split('~');
                string head = parts[0];
                var pilot = new Pilot { Key = key, Cohort = AutopilotCohort.Careful, Hands = hands };
                if (AutopilotCohort.TryNamed(head, out AutopilotCohort cohort))
                    pilot.Cohort = cohort;
                else if (head == "farmer")
                    pilot.Habit = new DescentSimulation.ProgressionPilot { Name = key, FarmHealth = .5f };
                else if (head.StartsWith("farm-", StringComparison.Ordinal))
                    pilot.Habit = new DescentSimulation.ProgressionPilot
                    {
                        Name = key, FarmHealth = .5f,
                        FarmUntilClock = HordeClock.TargetSeconds + 60f * int.Parse(head.Substring(5), CultureInfo.InvariantCulture)
                    };
                else if (head == "no-pickup")
                {
                    pilot.Cohort = AutopilotCohort.FirstCard;
                    pilot.Habit = new DescentSimulation.ProgressionPilot { Name = key, NoPickup = true };
                }
                else if (head == "slow")
                {
                    pilot.Habit = new DescentSimulation.ProgressionPilot { Name = key, LingerBudget = 360f };
                }
                else
                    throw new ArgumentException("No pilot " + key);
                for (int i = 1; i < parts.Length; i++)
                {
                    string[] kv = parts[i].Split('=');
                    string value = kv.Length > 1 ? kv[1] : string.Empty;
                    switch (kv[0])
                    {
                        case "hp": pilot.Habit.FarmHealth = F(value); break;
                        case "until": pilot.Habit.FarmUntilClock = F(value); break;
                        case "linger": pilot.Habit.LingerSeconds = F(value); pilot.Habit.LingerBudget = 0f; break;
                        case "budget": pilot.Habit.LingerBudget = F(value); break;
                        case "reach": pilot.Habit.FarmDropReach = F(value); break;
                        case "hands": pilot.Hands = PilotRealism.Named(value); break;
                        case "cohort":
                            Assert.That(AutopilotCohort.TryNamed(value, out AutopilotCohort named), Is.True, value);
                            pilot.Cohort = named;
                            break;
                        default: throw new ArgumentException($"No pilot number {kv[0]} in {key}.");
                    }
                }
                yield return pilot;
            }
        }

        private static Option Named(string key)
        {
            if (key == "shipped")
                return new Option { Key = key, What = "today's game: HordeClock's overrun, no pay past it, the cap at level 8" };
            // docs/56's A/A from floor 1 (FoundryLevers.NudgeFloor): today's game, the pilot's dice one unread draw on.
            if (key == "aa-f1")
                return new Option { Key = key, What = "A/A: today's game, one unread draw of the pilot's dice on entering floor 1", Set = l => l.NudgeFloor = 1 };
            string[] parts = key.Split('~');
            if (parts[0] != "lever")
                throw new ArgumentException("No option " + key);
            ProgressionLever lever = ProgressionLever.Proposed();
            FloorDanger d = lever.Danger;
            bool reveal = false;
            for (int i = 1; i < parts.Length; i++)
            {
                string[] kv = parts[i].Split('=');
                string value = kv.Length > 1 ? kv[1] : string.Empty;
                switch (kv[0])
                {
                    case "knee": d.KneeSeconds = F(value); break;
                    case "hin": d.HealthGrowth = F(value); break;
                    case "din": d.DamageGrowth = F(value); break;
                    case "tin": d.TargetGrowth = F(value); break;
                    case "rin": d.RateGrowth = F(value); break;
                    case "step": d.StepSeconds = F(value); break;
                    case "hstep": d.HealthStep = F(value); break;
                    case "dstep": d.DamageStep = F(value); break;
                    case "hrise": d.HealthStepRise = F(value); break;
                    case "drise": d.DamageStepRise = F(value); break;
                    case "hold": d.HoldsAtGate = value != "0"; break;
                    case "crowd": d.CrowdSeconds = F(value); break;
                    case "rate": d.FillRate = F(value); break;
                    case "champ":
                    {
                        string[] c = value.Split('/');
                        d.ChampionPermillePerMinute = int.Parse(c[0], CultureInfo.InvariantCulture);
                        if (c.Length > 1) d.ChampionPermilleCap = int.Parse(c[1], CultureInfo.InvariantCulture);
                        if (c.Length > 2) d.ChampionHealth = F(c[2]);
                        if (c.Length > 3) d.ChampionDamage = F(c[3]);
                        if (c.Length > 4) d.ChampionExperience = int.Parse(c[4], CultureInfo.InvariantCulture);
                        break;
                    }
                    case "over": lever.OverlevelShare = F(value); break;
                    case "sweep": lever.SweepExperienceShare = F(value); break;
                    // docs/67 section 14: the gate's magnet's reach (0, none), and the rejected pull of every drop at the reveal.
                    case "magnet": lever.MagnetRadius = F(value); break;
                    case "reveal": reveal = value != "0"; break;
                    default: throw new ArgumentException($"No lever number {kv[0]} in {key}.");
                }
            }
            return new Option
            {
                Key = key, Lever = lever, What = Describe(lever) + (reveal ? "; the reveal pulls every drop lying" : string.Empty),
                Set = l => l.RevealPullsDrops = reveal
            };
        }

        private static string Describe(ProgressionLever lever)
        {
            FloorDanger d = lever.Danger;
            return string.Format(CultureInfo.InvariantCulture,
                "the horde pays always; inside the knee ({0:0} s) health +{1:0.##}, damage +{2:0.##}, crowd +{3:0.##}, rate +{4:0.##}; " +
                "past it health x({5:0.###} + {17:0.####} k) and damage x({6:0.###} + {18:0.####} k) at the k-th step of {7:0.#} s, without a seam, the crowd to the cap and the rate to {8:0.#}/s over {9:0} s, " +
                "champions {10}/1000 a minute to {11}/1000 (x{12:0.##} health, x{13:0.##} damage, x{14} experience); {19}; overlevels fill the offer at {15:0.##}; sweep {16:0.##} of the experience; the gate's magnet {20:0.##}",
                d.KneeSeconds, d.HealthGrowth, d.DamageGrowth, d.TargetGrowth, d.RateGrowth, d.HealthStep, d.DamageStep, d.StepSeconds,
                d.FillRate, d.CrowdSeconds, d.ChampionPermillePerMinute, d.ChampionPermilleCap, d.ChampionHealth, d.ChampionDamage,
                d.ChampionExperience, lever.OverlevelShare, lever.SweepExperienceShare, d.HealthStepRise, d.DamageStepRise,
                d.HoldsAtGate ? "held as the gate opens" : "climbing through the boss fight", lever.MagnetRadius);
        }

        private static DescentSimulation.FoundryHero HeroNamed(string name)
        {
            switch (name)
            {
                case "vanguard": return DescentSimulation.Vanguard();
                case "ilya": return DescentSimulation.CinderArcanist();
                case "nix": return DescentSimulation.Riftblade();
                default: throw new ArgumentException("No hero " + name);
            }
        }

        [Test]
        public void TheProgressionProbe()
        {
            int count = Setting("FOUNDRY_SEEDS", 200);
            int first = Setting("FOUNDRY_FIRST_SEED", 1);
            string confirm = Environment.GetEnvironmentVariable("PROGRESSION_CONFIRM");
            string optionWord = Environment.GetEnvironmentVariable("PROGRESSION_OPTIONS") ?? "shipped,lever";
            if (string.IsNullOrEmpty(confirm))
                Assert.That(first >= 1 && first + count - 1 <= 2000, Is.True,
                    "docs/67's probe: the exploration seeds 1-2000 only (docs/56 rule 1); a confirmation names its block in PROGRESSION_CONFIRM.");
            else
            {
                Assert.That(confirm, Is.EqualTo($"{first}-{first + count - 1}"), "The confirmation reads exactly the block it names.");
                Assert.That(first, Is.GreaterThan(2000), "A confirmation block is fresh: past the exploration seeds.");
                Assert.That(List(optionWord).Count(o => o != "shipped" && !o.StartsWith("aa-", StringComparison.Ordinal)), Is.EqualTo(1),
                    "One candidate a confirmation (docs/56 rule 4), beside `shipped` and the A/A.");
            }
            int parallel = Setting("FOUNDRY_PARALLEL", Environment.ProcessorCount);
            int[] seeds = FoundryBatch.Seeds(first, count);
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            Option[] options = List(optionWord).Select(Named).ToArray();
            string handsWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism hands = handsWord == "frame-perfect" ? null : PilotRealism.Named(handsWord);
            string realismName = hands != null ? hands.Name : "frame-perfect";
            Pilot[] pilots = Pilots(List(Environment.GetEnvironmentVariable("PROGRESSION_PILOTS") ??
                                         "careful,standing,first-card,clumsy,auto-farmer,farmer,no-pickup,slow"), hands).ToArray();
            string[] heroes = List(Environment.GetEnvironmentVariable("PROGRESSION_HEROES") ?? "vanguard,ilya,nix");

            var reads = new List<RunRead>();
            foreach (Option option in options)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                foreach (Pilot pilot in pilots)
                foreach (string heroName in heroes)
                {
                    DescentSimulation.FoundryHero hero = HeroNamed(heroName);
                    DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(pilot.Cohort, Floors, pilot.Hands)
                        .Copy($"{pilot.Key}, {option.Key}, {realismName}");
                    levers.Progression = option.Lever?.Copy();
                    option.Set(levers);
                    levers.ProgressionPilot = pilot.Habit;
                    levers.CountsProgression = true;
                    var cell = new RunRead[seeds.Length];
                    Parallel.For(0, seeds.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, parallel) }, i =>
                        cell[i] = Read(option.Key, pilot.Key, hero.Name, seeds[i],
                            DescentSimulation.RunFoundry(hero, seeds[i], levers, DescentSimulation.GloamChain(levers))));
                    reads.AddRange(cell);
                }
                TestContext.Progress.WriteLine($"{option.Key}: {watch.Elapsed.TotalSeconds:0} s");
                File.WriteAllText(Path.Combine(output, "progression.csv"), Csv(reads, realismName, pilots));
                File.WriteAllText(Path.Combine(output, "progression.md"), Report(reads, options, pilots, heroes, first, count, realismName));
            }
            Assert.That(reads.Count, Is.EqualTo(options.Length * pilots.Length * heroes.Length * count), "every seed ran");
        }

        private static RunRead Read(string option, string pilot, string hero, int seed, DescentSimulation.FoundryResult run)
        {
            var read = new RunRead { Option = option, Pilot = pilot, Hero = hero, Seed = seed };
            int index = 0;
            for (DescentSimulation.FoundryResult floor = run; floor != null && index < Floors; floor = floor.NextFloor, index++)
            {
                FloorRead f = read.Floor[index];
                bool finale = FoundryBatch.IsFinale(floor);
                f.Outcome = finale && floor.WalkedOut ? "WalkedOut" : floor.Outcome.ToString();
                f.Seconds = floor.FloorSeconds;
                read.Climb += floor.FloorSeconds;
                f.ClockAtGate = floor.ClockAtGate;
                f.LevelAtGate = floor.LevelAtGate;
                f.PicksAtGate = floor.LevelAtGate >= 0 ? floor.PicksAtGate : -1;
                f.LevelEnd = floor.Level;
                f.Boss = floor.WardenSeconds;
                f.Gap = floor.LongestGap;
                f.Drought = floor.LongestDrought;
                f.DroughtKills = floor.LongestDroughtKills;
                f.DroughtFrom = floor.LongestDroughtFrom;
                Array.Copy(floor.OffersByCards, f.Offers, 4);
                f.Stuck = floor.StuckLevels;
                f.Over = floor.Overlevels;
                f.Champions = floor.Champions;
                f.FarmSeconds = floor.FarmSeconds;
                f.FarmFrom = floor.FarmFromClock;
                f.FarmTo = floor.FarmToClock;
                f.FarmFromLevel = floor.FarmFromLevel;
                f.FarmToLevel = floor.FarmToLevel;
                f.FarmKneeLevel = floor.FarmKneeLevel;
                f.Linger = floor.LingerTotal;
                f.Danger = floor.DangerAtEnd;
                f.HealthAtGate = floor.HeroHealthAtGate;
                f.MaximumAtGate = floor.HeroMaximumAtGate;
                f.Kills = floor.HordeKills + floor.WaveKills;
                if (finale && floor.WalkedOut)
                    read.Completed = true;
                if (floor.Outcome == DescentSimulation.FoundryOutcome.Died)
                {
                    read.DiedOn = index + 1;
                    read.DeathPhase = floor.DeathPhase ?? string.Empty;
                    read.Killer = floor.Killer ?? string.Empty;
                    read.DeathClock = finale ? -1f : Math.Max(floor.Clock, 0f);
                }
            }
            return read;
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The report
        // ---------------------------------------------------------------------------------------------------------------

        private static string Report(List<RunRead> reads, Option[] options, Pilot[] pilots, string[] heroes, int first, int count, string hands)
        {
            var md = new StringBuilder();
            md.AppendLine($"# docs/67: progression and time pressure ({DateTime.Now:yyyy-MM-dd HH:mm})").AppendLine();
            md.AppendLine($"Seeds {first}-{first + count - 1}, {hands}, the whole climb (floors 1-3 and the finale), " +
                          $"heroes {string.Join(", ", heroes)}. Options:").AppendLine();
            foreach (Option option in options)
                md.AppendLine($"- `{option.Key}`: {option.What}");
            md.AppendLine();

            // 1. Completion, and the paired change against `shipped` (the Vanguard and Ilya a seed together; Nix alone).
            md.AppendLine("## Completion (the finale walked out of) and the paired change against `shipped`").AppendLine();
            md.AppendLine("| Pilot | Hero | " + string.Join(" | ", options.Select(o => $"`{o.Key}`")) + " | change vs `shipped` (90 % CI, points) |");
            md.AppendLine("|---|---|" + string.Concat(options.Select(_ => "---|")) + "---|");
            foreach (Pilot pilot in pilots)
            {
                foreach (string[] group in HeroGroups(heroes))
                {
                    var cells = new List<string>();
                    foreach (Option option in options)
                    {
                        var set = Of(reads, option.Key, pilot.Key, group);
                        cells.Add(set.Count == 0 ? "-" : Pct(set.Count(r => r.Completed), set.Count));
                    }
                    var changes = options.Where(o => o.Key != "shipped").Select(o => o.Key + " " + Paired(reads, o.Key, pilot.Key, group)).ToArray();
                    md.AppendLine($"| {pilot.Key} | {string.Join("+", group.Select(HeroLabel))} | {string.Join(" | ", cells)} | {string.Join("; ", changes)} |");
                }
            }
            md.AppendLine();

            foreach (Option option in options)
            {
                md.AppendLine($"## `{option.Key}`").AppendLine();
                md.AppendLine("Each cell: P50 (P10-P90) of the runs that played the floor; levels and picks as the gate boss walked out and at the floor's end; " +
                              "the longest stretch without a level-up in which the hero killed at 0.5 a second or more (a drought), and the share of floors with one over 60 s; " +
                              "offers by their number of cards, and the levels left without an offer.").AppendLine();
                md.AppendLine("| Pilot | Hero | Done | Floor s (1 / 2 / 3) | Level at gate (1 / 2 / 3) | Level at end (1 / 2 / 3 / finale) | Boss s (1 / 2 / 3) | Drought P50 / P90 s (1 / 2 / 3) | Floors with a drought > 60 s | Offers of 1 / 2 / 3 cards | Runs with levels left unoffered | Overlevels a run | Champions a run |");
                md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
                foreach (Pilot pilot in pilots)
                foreach (string hero in heroes.Select(HeroLabel))
                {
                    var set = Of(reads, option.Key, pilot.Key, new[] { hero });
                    if (set.Count == 0)
                        continue;
                    string seconds = string.Join(" / ", Enumerable.Range(0, 3).Select(f => Spread(set.Where(r => r.Floor[f].Seconds >= 0f).Select(r => (double)r.Floor[f].Seconds))));
                    string gate = string.Join(" / ", Enumerable.Range(0, 3).Select(f => P50(set.Where(r => r.Floor[f].LevelAtGate >= 0).Select(r => (double)r.Floor[f].LevelAtGate))));
                    string end = string.Join(" / ", Enumerable.Range(0, 4).Select(f => P50(set.Where(r => r.Floor[f].LevelEnd >= 0 && r.Floor[f].Seconds >= 0f).Select(r => (double)r.Floor[f].LevelEnd))));
                    string boss = string.Join(" / ", Enumerable.Range(0, 3).Select(f => Spread(set.Where(r => r.Floor[f].Boss >= 0f).Select(r => (double)r.Floor[f].Boss))));
                    string drought = string.Join(" / ", Enumerable.Range(0, 3).Select(f =>
                    {
                        var d = set.Where(r => r.Floor[f].Seconds >= 0f).Select(r => (double)Math.Max(0f, r.Floor[f].Drought)).ToList();
                        return d.Count == 0 ? "-" : $"{Q(d, .5):0} / {Q(d, .9):0}";
                    }));
                    int played = set.Sum(r => Enumerable.Range(0, 3).Count(f => r.Floor[f].Seconds >= 0f));
                    int dry = set.Sum(r => Enumerable.Range(0, 3).Count(f => r.Floor[f].Drought > 60f));
                    long[] offers = new long[4];
                    foreach (RunRead r in set)
                        foreach (FloorRead f in r.Floor)
                            for (int c = 0; c < 4; c++)
                                offers[c] += f.Offers[c];
                    long total = offers.Sum();
                    string offered = total == 0 ? "-" : $"{Pct(offers[1], total)} / {Pct(offers[2], total)} / {Pct(offers[3], total)}";
                    int stuck = set.Count(r => r.Floor.Any(f => f.Stuck > 0));
                    string over = Mean(set.Select(r => (double)r.Floor.Sum(f => f.Over)));
                    string champs = Mean(set.Select(r => (double)r.Floor.Sum(f => f.Champions)));
                    md.AppendLine($"| {pilot.Key} | {hero} | {Pct(set.Count(r => r.Completed), set.Count)} | {seconds} | {gate} | {end} | {boss} | {drought} | {Pct(dry, played)} | {offered} | {Pct(stuck, set.Count)} | {over} | {champs} |");
                }
                md.AppendLine();

                md.AppendLine("Deaths: by floor (1 / 2 / 3 / finale), by phase, and by the floor's clock at death (before 5:00, 5-6, 6-7, 7-8, 8+ minutes); " +
                              "an overtime death is one with the clock at 5:00 or past.").AppendLine();
                md.AppendLine("| Pilot | Hero | Died | By floor | Phases | By clock (<5 / 5-6 / 6-7 / 7-8 / 8+ min) | Overtime deaths | Top killers |");
                md.AppendLine("|---|---|---|---|---|---|---|---|");
                foreach (Pilot pilot in pilots)
                foreach (string hero in heroes.Select(HeroLabel))
                {
                    var set = Of(reads, option.Key, pilot.Key, new[] { hero });
                    if (set.Count == 0)
                        continue;
                    var died = set.Where(r => r.DiedOn > 0).ToList();
                    string byFloor = string.Join(" / ", Enumerable.Range(1, 4).Select(f => died.Count(r => r.DiedOn == f).ToString(CultureInfo.InvariantCulture)));
                    string phases = string.Join(", ", died.GroupBy(r => r.DeathPhase).OrderByDescending(g => g.Count()).Take(4).Select(g => $"{g.Key} {g.Count()}"));
                    var clocked = died.Where(r => r.DeathClock >= 0f).ToList();
                    int[] minutes = new int[5];
                    foreach (RunRead r in clocked)
                        minutes[r.DeathClock < 300f ? 0 : Math.Min(4, 1 + (int)((r.DeathClock - 300f) / 60f))]++;
                    string killers = string.Join(", ", died.GroupBy(r => r.Killer).OrderByDescending(g => g.Count()).Take(3).Select(g => $"{g.Key} {g.Count()}"));
                    md.AppendLine($"| {pilot.Key} | {hero} | {died.Count} | {byFloor} | {phases} | {string.Join(" / ", minutes)} | {clocked.Count(r => r.DeathClock >= 300f)} | {killers} |");
                }
                md.AppendLine();

                // The farmers: what the stay past the clock bought against its risk.
                var farmers = pilots.Where(p => p.Habit != null && p.Habit.Farms).ToArray();
                if (farmers.Length > 0)
                {
                    md.AppendLine("The farmers' stay at the last hall before the gate, every floor of 1-3 it farmed: its seconds past the clock (5:00), the levels it gained over the stay, " +
                                  "the levels it gained past 5:00 a minute past 5:00 (over the stays that crossed it), the level at the gate (P50, 1 / 2 / 3), the runs that died with the stay begun on that floor, " +
                                  "and completion.").AppendLine();
                    md.AppendLine("| Pilot | Hero | Stay past 5:00, P50 s | Levels over the stay, P50 | Levels a minute past 5:00 | Level at gate (1 / 2 / 3) | Died on a farmed floor | Done |");
                    md.AppendLine("|---|---|---|---|---|---|---|---|");
                    foreach (Pilot pilot in farmers)
                    foreach (string hero in heroes.Select(HeroLabel))
                    {
                        var set = Of(reads, option.Key, pilot.Key, new[] { hero });
                        if (set.Count == 0)
                            continue;
                        var stays = set.SelectMany(r => r.Floor.Take(3).Where(f => f.FarmFrom >= 0f && f.FarmTo >= 0f)).ToList();
                        var past = stays.Select(f => (double)Math.Max(0f, f.FarmTo - Math.Max(f.FarmFrom, 300f))).ToList();
                        var gained = stays.Select(f => (double)(f.FarmToLevel - f.FarmFromLevel)).ToList();
                        var crossed = stays.Where(f => f.FarmKneeLevel >= 0 && f.FarmTo > 300f).ToList();
                        double pastMinutes = crossed.Sum(f => (f.FarmTo - Math.Max(f.FarmFrom, 300f)) / 60.0);
                        string perMinute = pastMinutes <= 0 ? "-" : (crossed.Sum(f => f.FarmToLevel - f.FarmKneeLevel) / pastMinutes).ToString("0.00", CultureInfo.InvariantCulture);
                        string gate = string.Join(" / ", Enumerable.Range(0, 3).Select(f => P50(set.Where(r => r.Floor[f].LevelAtGate >= 0).Select(r => (double)r.Floor[f].LevelAtGate))));
                        int diedFarming = set.Count(r => r.DiedOn >= 1 && r.DiedOn <= 3 && r.Floor[r.DiedOn - 1].FarmFrom >= 0f);
                        md.AppendLine($"| {pilot.Key} | {hero} | {P50(past)} | {P50(gained)} | {perMinute} | {gate} | {diedFarming} | {Pct(set.Count(r => r.Completed), set.Count)} |");
                    }
                    md.AppendLine();
                }
            }
            return md.ToString();
        }

        private static IEnumerable<string[]> HeroGroups(string[] heroes)
        {
            var pair = heroes.Where(h => h == "vanguard" || h == "ilya").Select(HeroLabel).ToArray();
            if (pair.Length > 0)
                yield return pair;
            foreach (string h in heroes.Where(h => h != "vanguard" && h != "ilya"))
                yield return new[] { HeroLabel(h) };
        }

        private static string HeroLabel(string key) => key == "vanguard" ? "Vanguard" : key == "ilya" ? "Ilya" : key == "nix" ? "Nix" : key;

        private static List<RunRead> Of(List<RunRead> reads, string option, string pilot, string[] heroes) =>
            reads.Where(r => r.Option == option && r.Pilot == pilot && heroes.Contains(r.Hero)).ToList();

        // docs/56's read: the change in completion points against `shipped`, the seeds resampled with every hero of a seed
        // together, 10,000 times, a fixed generator so the table repeats.
        private static string Paired(List<RunRead> reads, string option, string pilot, string[] heroes)
        {
            var a = Of(reads, option, pilot, heroes).ToDictionary(r => (r.Hero, r.Seed), r => r.Completed);
            var b = Of(reads, "shipped", pilot, heroes).ToDictionary(r => (r.Hero, r.Seed), r => r.Completed);
            var seeds = a.Keys.Select(k => k.Seed).Distinct().OrderBy(s => s).ToList();
            var d = new List<int>();
            foreach (int seed in seeds)
            {
                int change = 0;
                foreach (string hero in heroes)
                {
                    if (!a.TryGetValue((hero, seed), out bool x) || !b.TryGetValue((hero, seed), out bool y))
                        return "-";
                    change += (x ? 1 : 0) - (y ? 1 : 0);
                }
                d.Add(change);
            }
            if (d.Count == 0)
                return "-";
            int runs = d.Count * heroes.Length;
            var rng = new Random(56);
            var boots = new int[10000];
            for (int i = 0; i < boots.Length; i++)
            {
                int sum = 0;
                for (int j = 0; j < d.Count; j++)
                    sum += d[rng.Next(d.Count)];
                boots[i] = sum;
            }
            Array.Sort(boots);
            Func<double, string> pts = x => (x >= 0 ? "+" : string.Empty) + (100.0 * x / runs).ToString("0.00", CultureInfo.InvariantCulture);
            return $"{pts(d.Sum())} ({pts(boots[500])} to {pts(boots[9499])})";
        }

        private static string Csv(List<RunRead> reads, string hands, Pilot[] pilots)
        {
            var csv = new StringBuilder();
            var head = new List<string> { "option", "realism", "cohort", "hero", "seed", "finale_outcome", "completed", "died_floor", "death_phase", "killer", "death_clock", "climb_s" };
            for (int f = 1; f <= Floors; f++)
                head.AddRange(new[]
                {
                    $"f{f}_outcome", $"f{f}_s", $"f{f}_clock_gate", $"f{f}_level_gate", $"f{f}_picks_gate", $"f{f}_level_end", $"f{f}_boss_s",
                    $"f{f}_gap_s", $"f{f}_drought_s", $"f{f}_drought_from", $"f{f}_drought_kills", $"f{f}_offers0", $"f{f}_offers1", $"f{f}_offers2", $"f{f}_offers3",
                    $"f{f}_stuck", $"f{f}_over", $"f{f}_champions", $"f{f}_farm_s", $"f{f}_farm_from", $"f{f}_farm_to", $"f{f}_farm_from_level",
                    $"f{f}_farm_to_level", $"f{f}_farm_knee_level", $"f{f}_linger_s", $"f{f}_danger_end", $"f{f}_hp_gate", $"f{f}_max_gate", $"f{f}_kills"
                });
            csv.AppendLine(string.Join(",", head));
            foreach (RunRead r in reads)
            {
                var row = new List<string>
                {
                    r.Option, hands, r.Pilot, r.Hero, I(r.Seed), r.Floor[3].Outcome, r.Completed ? "1" : "0", I(r.DiedOn), r.DeathPhase.Replace(',', ';'),
                    r.Killer.Replace(',', ';'), N(r.DeathClock), N(r.Climb)
                };
                foreach (FloorRead f in r.Floor)
                    row.AddRange(new[]
                    {
                        f.Outcome, N(f.Seconds), N(f.ClockAtGate), I(f.LevelAtGate), I(f.PicksAtGate), I(f.LevelEnd), N(f.Boss), N(f.Gap), N(f.Drought),
                        N(f.DroughtFrom), I(f.DroughtKills), I(f.Offers[0]), I(f.Offers[1]), I(f.Offers[2]), I(f.Offers[3]), I(f.Stuck), I(f.Over), I(f.Champions),
                        N(f.FarmSeconds), N(f.FarmFrom), N(f.FarmTo), I(f.FarmFromLevel), I(f.FarmToLevel), I(f.FarmKneeLevel), N(f.Linger), I(f.Danger),
                        N(f.HealthAtGate), N(f.MaximumAtGate), I(f.Kills)
                    });
                csv.AppendLine(string.Join(",", row));
            }
            return csv.ToString();
        }

        private static string I(int value) => value.ToString(CultureInfo.InvariantCulture);
        private static string N(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
        private static float F(string text) => float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

        private static string Pct(double part, double whole) =>
            whole <= 0 ? "-" : (100.0 * part / whole).ToString("0.0", CultureInfo.InvariantCulture) + " %";

        private static double Q(List<double> values, double q)
        {
            if (values.Count == 0)
                return double.NaN;
            var sorted = values.OrderBy(v => v).ToList();
            int i = (int)Math.Floor(q * (sorted.Count - 1));
            return sorted[i];
        }

        private static string P50(IEnumerable<double> values)
        {
            var list = values.ToList();
            return list.Count == 0 ? "-" : Q(list, .5).ToString("0", CultureInfo.InvariantCulture);
        }

        private static string Spread(IEnumerable<double> values)
        {
            var list = values.ToList();
            return list.Count == 0 ? "-" : string.Format(CultureInfo.InvariantCulture, "{0:0} ({1:0}-{2:0})", Q(list, .5), Q(list, .1), Q(list, .9));
        }

        private static string Mean(IEnumerable<double> values)
        {
            var list = values.ToList();
            return list.Count == 0 ? "-" : list.Average().ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string[] List(string text) =>
            text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();

        private static int Setting(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), out int value) && value > 0 ? value : fallback;

        private static string RepositoryRoot()
        {
            string directory = TestContext.CurrentContext.TestDirectory;
            while (directory != null && !Directory.Exists(Path.Combine(directory, "Assets", "_Project")))
                directory = Path.GetDirectoryName(directory);
            return directory ?? TestContext.CurrentContext.TestDirectory;
        }
    }
}
