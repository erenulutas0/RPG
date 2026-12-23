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
    // docs/71 N1 measured: Choirmaster Nine at the Choir's gate (FoundryLevers.NewFloorBoss, DescentSimulation.Nine.cs)
    // against the Warden stand-in at the same gate on the same seeds, every cohort asked, on docs/56's exploration seeds
    // 1-2000 only (no confirmation block). Placements (BOSSES_PLACEMENT):
    //
    // - "tiered" (default): B0b's six-stage climb (FoundryLevers.NewFloorsTiered: floors 4-5 x1.05 a floor above floor 3),
    //   the Choir at floor 4 - the stand-in at TieredChoirWardenShare, Nine at his share - played to BOSSES_FLOORS (4; 6 for
    //   the whole climb);
    // - "f1": M2's floor 1 on the Choir (new-floor.txt's greybox placement), floor 1's Warden or Nine (NineFloorOneShare),
    //   floor 1's blow and weapon scales, to BOSSES_FLOORS (1).
    //
    // Variants (BOSSES_VARIANTS, comma separated): "stand-in", "nine" (his constants), and docs/64's words off "nine":
    // "nine:share=4.7:blow=0.45:weapon=0.45:beat=1.25:beat2=1:breath=2.5:breath2=2:toll=0.14:onnine=0.05:hush=1:r=2:
    // db=0.1:downbeats=2:feet=1.5:chapels=1". Every variant is read against "stand-in" on the same seeds.
    //
    // Reads: his fight (walk-out to fall; P50 (P10-P90), the share in 45-65 s), the floor's clears and the climb's
    // completion against the stand-in (paired bootstrap, 90 % interval), his tolls and the hero's readings of them (struck in
    // the open / in the hushed shadow / out of the hall, sheltered; the pilot's unreachable shadows), the downbeats, the
    // tolls that struck him and what they took, his baton (at his feet), the killing blows in his fight.
    //
    // Explicit:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorBossesResearch.TheGateBosses"
    //
    // Environment, all optional: FOUNDRY_SEEDS (200), FOUNDRY_FIRST_SEED (1; refuses a seed past 2000), FOUNDRY_PARALLEL (8),
    // FOUNDRY_OUT (the repository's TestResults), FOUNDRY_REALISM (typical; "none" the frame-perfect pilot), BOSSES_HEROES
    // ("shipped": the Vanguard and Ilya on the release roster; "six": all six), BOSSES_GATES (the shipped gates' shares in
    // NewHeroesResearch's words, docs/70's g3h), BOSSES_COHORTS (careful,standing,first-card,clumsy), BOSSES_PLACEMENT,
    // BOSSES_FLOORS, BOSSES_VARIANTS (stand-in,nine), BOSSES_TAG. Writes <tag>new-floor-bosses.md and a row a run in
    // <tag>new-floor-bosses.csv.
    [Explicit("docs/71 N1's measurement: run it by name.")]
    public sealed partial class NewFloorBossesResearch
    {
        private sealed class Variant
        {
            public string Key;
            public string What;
            public bool Nine;
            public float Share;
            public float Blow;
            public float Weapon;
            public float Walk;
            public ChoirmasterLevers Levers;
        }

        private sealed class Row
        {
            public string Variant;
            public string Hero;
            public string Cohort;
            public DescentSimulation.FoundryResult[] Floors;
        }

        private static readonly string[] NewHeroIds = { BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };

        private static Variant Parse(string key)
        {
            if (key == "stand-in")
                return new Variant { Key = key, What = "the Forge Warden stands in at the Choir's gate (B0, M2)" };
            if (key == "nine")
                return new Variant { Key = key, Nine = true, What = "Choirmaster Nine at his constants (DescentSimulation.NineGateShare, NineFloorOneShare; ChoirmasterRule)" };
            if (!key.StartsWith("nine:", StringComparison.Ordinal))
                throw new ArgumentException("A variant is stand-in, nine or nine:word=value:...: " + key);
            var v = new Variant { Key = key, Nine = true, Levers = new ChoirmasterLevers() };
            foreach (string part in key.Substring(5).Split(new[] { ':' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] pair = part.Split('=');
                float value = float.Parse(pair[1], CultureInfo.InvariantCulture);
                switch (pair[0])
                {
                    case "share": v.Share = value; break;
                    case "blow": v.Blow = value; break;
                    case "weapon": v.Weapon = value; break;
                    case "walk": v.Walk = value; break;
                    case "beat": v.Levers.BeatSeconds = value; break;
                    case "beat2": v.Levers.BeatSecondsPhaseTwo = value; break;
                    case "breath": v.Levers.BreathSeconds = value; break;
                    case "breath2": v.Levers.BreathSecondsPhaseTwo = value; break;
                    case "toll": v.Levers.TollShare = value; break;
                    case "onnine": v.Levers.TollOnNine = value; break;
                    case "hush": v.Levers.Hush = (int)value; break;
                    case "r": v.Levers.DownbeatRadius = value; break;
                    case "db": v.Levers.DownbeatShare = value; break;
                    case "downbeats": v.Levers.Downbeats = (int)value; break;
                    case "tele": v.Levers.DownbeatTelegraph = value; break;
                    case "feet": v.Levers.FeetReach = value; break;
                    case "recovery": v.Levers.BatonRecovery = value; break;
                    case "hold": v.Levers.BatonHold = (int)value; break;
                    case "chapels": v.Levers.OutsideShelters = value > 0f; break;
                    default: throw new ArgumentException("Unknown word: " + part);
                }
            }
            v.Levers.Check();
            v.What = "Choirmaster Nine, " + key.Substring(5).Replace(":", ", ");
            return v;
        }

        [Test]
        public void TheGateBosses()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int seeds = Setting("FOUNDRY_SEEDS", 200);
            int first = Setting("FOUNDRY_FIRST_SEED", 1);
            Assert.That(first >= 1 && first + seeds - 1 <= 2000, Is.True,
                "N1's probe is an exploration: the seeds 1-2000 only (docs/56 rule 1), no confirmation block.");
            int parallel = Setting("FOUNDRY_PARALLEL", 8);
            string placement = Environment.GetEnvironmentVariable("BOSSES_PLACEMENT") ?? "tiered";
            if (placement != "tiered" && placement != "f1")
                throw new ArgumentException("BOSSES_PLACEMENT is tiered or f1: " + placement);
            int gateFloor = placement == "f1" ? 1 : DescentSimulation.PlacedChoirFloor;
            int floors = Setting("BOSSES_FLOORS", gateFloor);
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            string tag = Environment.GetEnvironmentVariable("BOSSES_TAG") ?? string.Empty;
            string roster = Environment.GetEnvironmentVariable("BOSSES_HEROES") ?? "shipped";
            if (roster != "shipped" && roster != "six")
                throw new ArgumentException("BOSSES_HEROES is shipped or six: " + roster);
            string cohortWord = Environment.GetEnvironmentVariable("BOSSES_COHORTS") ?? "careful,standing,first-card,clumsy";
            var cohorts = AutopilotCohort.Cohorts.Where(c => cohortWord.Split(',').Select(w => w.Trim()).Contains(c.Name)).ToList();
            var heroes = roster == "six"
                ? new[]
                {
                    DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist(), DescentSimulation.Riftblade(),
                    DescentSimulation.Bastion(), DescentSimulation.Voltwright(), DescentSimulation.Beaconkeeper()
                }
                : new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() };
            var variants = (Environment.GetEnvironmentVariable("BOSSES_VARIANTS") ?? "stand-in,nine")
                .Split(',').Select(w => w.Trim()).Where(w => w.Length > 0).Select(Parse).ToList();
            if (!variants.Any(v => v.Key == "stand-in"))
                variants.Insert(0, Parse("stand-in"));
            string gates = Environment.GetEnvironmentVariable("BOSSES_GATES") ?? string.Empty;
            Action<DescentSimulation.FoundryLevers> gateShares = NewHeroesResearch.GateShares(gates);
            if (gateShares != null && placement == "f1")
                throw new ArgumentException("BOSSES_GATES is read on the tiered climb only.");
            int[] seedList = FoundryBatch.Seeds(first, seeds);

            var rows = new List<Row>();
            var options = new ParallelOptions { MaxDegreeOfParallelism = parallel };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            {
                foreach (Variant v in variants)
                {
                    DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, floors, realism).Copy(v.Key);
                    if (roster == "six")
                    {
                        levers.RiftbladeOnRoster = true;
                        levers.NewHeroesOnRoster = NewHeroIds;
                    }
                    if (placement == "f1")
                    {
                        levers = DescentSimulation.NewFloorLevers(levers, DescentSimulation.NewFloor.Choir, v.Key);
                        if (v.Nine)
                        {
                            levers.WardenHealthShare = v.Share > 0f ? v.Share : DescentSimulation.NineFloorOneShare;
                            if (v.Blow > 0f)
                                levers.WardenBlowScale = v.Blow;
                            if (v.Weapon > 0f)
                                levers.WardenWeaponScale = v.Weapon;
                        }
                    }
                    else
                    {
                        levers.NewFloorsPlaced = true;
                        levers.NewFloorsTiered = true;
                        levers.NineHealthShare = v.Share;
                        levers.NineBlowScale = v.Blow > 0f || v.Share <= 0f ? v.Blow : 1f; // a share named alone: the rule's own blow, as docs/71 read it
                        levers.NineWeaponScale = v.Weapon > 0f || v.Share <= 0f ? v.Weapon : DescentSimulation.NineFittedWeaponScale;
                    }
                    levers.NewFloorBoss = v.Nine ? DescentSimulation.NewFloorBoss.Own : DescentSimulation.NewFloorBoss.None;
                    levers.NineLevers = v.Levers;
                    levers.NineWalk = v.Walk;
                    gateShares?.Invoke(levers);
                    rows.AddRange(Play(hero, cohort.Name, v.Key, levers, seedList, options, gateShares != null));
                }
                TestContext.Progress.WriteLine($"{hero.Name} {cohort.Name}: {watch.Elapsed.TotalMinutes:0.0} min");
            }
            File.WriteAllText(Path.Combine(output, tag + "new-floor-bosses.md"),
                Report(rows, variants, cohorts, heroes, seedList, realism, roster, gates, placement, gateFloor, floors, watch.Elapsed.TotalMinutes));
            File.WriteAllText(Path.Combine(output, tag + "new-floor-bosses.csv"), Csv(rows, gateFloor, floors));
            Assert.That(rows.Count, Is.GreaterThan(0));
        }

        // The validator's rows for his fight (ChoirOfGearsValidator.ValidateNine: R4-breath, R4-hush) at his levers and at
        // the 2.5 s phase-two breath (the fallback), to <tag>nine-rows.md.
        [Test]
        public void TheChoirsRowsForNine()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var text = new StringBuilder("# docs/71 N1: the Choir's rows for Choirmaster Nine\n\n");
            foreach (var (name, levers) in new[]
                     {
                         ("his levers (breath 2.5 s / 2.0 s)", new ChoirmasterLevers()),
                         ("the fallback (phase-two breath 2.5 s)", new ChoirmasterLevers { BreathSecondsPhaseTwo = 2.5f })
                     })
            {
                NineValidation v = ChoirOfGearsValidator.ValidateNine(null, levers);
                text.Append("## ").Append(name).Append("\n\n").Append(v.Report()).Append('\n');
            }
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, (Environment.GetEnvironmentVariable("BOSSES_TAG") ?? string.Empty) + "nine-rows.md"), text.ToString());
        }

        // One run traced (the first variant of BOSSES_VARIANTS other than the stand-in, else the stand-in): the Vanguard
        // (BOSSES_HERO "ilya" for Ilya), the first cohort, FOUNDRY_FIRST_SEED, on the tiered climb to floor 4 (from floor 4's
        // descent on) or with BOSSES_PLACEMENT f1 on M2's floor 1 (the whole floor), to <tag>new-floor-bosses-trace.txt.
        [Test]
        public void OneFightTraced()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int seed = Setting("FOUNDRY_FIRST_SEED", 1);
            Assert.That(seed >= 1 && seed <= 2000, Is.True);
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            string cohortWord = (Environment.GetEnvironmentVariable("BOSSES_COHORTS") ?? "careful").Split(',')[0].Trim();
            AutopilotCohort cohort = AutopilotCohort.Cohorts.First(c => c.Name == cohortWord);
            var variants = (Environment.GetEnvironmentVariable("BOSSES_VARIANTS") ?? "nine").Split(',').Select(w => w.Trim())
                .Where(w => w.Length > 0).Select(Parse).ToList();
            Variant v = variants.FirstOrDefault(x => x.Nine) ?? variants[0];
            bool f1 = Environment.GetEnvironmentVariable("BOSSES_PLACEMENT") == "f1";
            DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, f1 ? 1 : DescentSimulation.PlacedChoirFloor, realism).Copy(v.Key);
            if (f1)
            {
                levers = DescentSimulation.NewFloorLevers(levers, DescentSimulation.NewFloor.Choir, v.Key);
                if (v.Nine)
                    levers.WardenHealthShare = v.Share > 0f ? v.Share : DescentSimulation.NineFloorOneShare;
            }
            else
            {
                levers.NewFloorsPlaced = true;
                levers.NewFloorsTiered = true;
            }
            levers.NineHealthShare = v.Share;
            levers.NineBlowScale = v.Blow > 0f || v.Share <= 0f ? v.Blow : 1f; // a share named alone: the rule's own blow, as docs/71 read it
            levers.NineWeaponScale = v.Weapon > 0f || v.Share <= 0f ? v.Weapon : DescentSimulation.NineFittedWeaponScale;
            levers.NineWalk = v.Walk;
            levers.NewFloorBoss = v.Nine ? DescentSimulation.NewFloorBoss.Own : DescentSimulation.NewFloorBoss.None;
            levers.NineLevers = v.Levers;
            var lines = new List<string>();
            bool four = false;
            DescentSimulation.FoundryHero hero = (Environment.GetEnvironmentVariable("BOSSES_HERO") ?? "vanguard") == "ilya"
                ? DescentSimulation.CinderArcanist() : DescentSimulation.Vanguard();
            DescentSimulation.RunFoundry(hero, seed, levers, trace: line =>
            {
                if (f1 || line.Contains(" floor_descend floor=4 "))
                    four = true;
                if (four)
                    lines.Add(line);
            });
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            File.WriteAllLines(Path.Combine(output, (Environment.GetEnvironmentVariable("BOSSES_TAG") ?? string.Empty) + "new-floor-bosses-trace.txt"), lines);
        }

        private static IEnumerable<Row> Play(DescentSimulation.FoundryHero hero, string cohort, string key,
            DescentSimulation.FoundryLevers levers, int[] seeds, ParallelOptions options, bool gloamChain)
        {
            var results = new DescentSimulation.FoundryResult[seeds.Length][];
            Parallel.For(0, seeds.Length, options, i =>
            {
                DescentSimulation.FoundryResult run = DescentSimulation.RunFoundry(hero, seeds[i], levers,
                    gloamChain ? DescentSimulation.GloamChain(levers) : null);
                var floors = new List<DescentSimulation.FoundryResult>();
                for (DescentSimulation.FoundryResult floor = run; floor != null; floor = floor.NextFloor)
                {
                    floor.Kills.Clear();
                    floor.Kills.TrimExcess();
                    floor.WeaponWork.Clear();
                    floors.Add(floor);
                }
                results[i] = floors.ToArray();
            });
            return results.Select(r => new Row { Variant = key, Hero = hero.Id, Cohort = cohort, Floors = r });
        }

        // ---- The readings --------------------------------------------------------------------------------------------

        private static bool Cleared(DescentSimulation.FoundryResult floor) => floor.Outcome == DescentSimulation.FoundryOutcome.Cleared;

        private static DescentSimulation.FoundryResult At(Row row, int n) => n >= 1 && n <= row.Floors.Length ? row.Floors[n - 1] : null;

        private static bool Climbed(Row row, int floors) => row.Floors.Length == floors && row.Floors.All(Cleared);

        // The gate floor's results where the boss walked out (the fight met).
        private static List<DescentSimulation.FoundryResult> Met(IEnumerable<Row> rows, int n) =>
            rows.Select(r => At(r, n)).Where(f => f != null && f.LevelAtGate >= 0).ToList();

        private static List<float> Fights(IEnumerable<Row> rows, int n) =>
            rows.Select(r => At(r, n)).Where(f => f != null && f.WardenSeconds >= 0f).Select(f => f.WardenSeconds).ToList();

        // The killing blow of a death in the gate's fight: his toll, his downbeat, his baton (or the stand-in's hammer and
        // slam: "boss"), the horde, his escort, the floor's bell, else "other".
        private static string Killer(DescentSimulation.FoundryResult f)
        {
            string k = f.Killer ?? string.Empty;
            if (k == DescentSimulation.NineTollHarm)
                return "toll";
            if (k == DescentSimulation.NineDownbeatHarm)
                return "downbeat";
            if (k == DescentSimulation.ChoirmasterNine.Name)
                return "baton";
            if (k == "Warden slam" || k == DescentSimulation.Warden.Name)
                return "boss";
            if (k.StartsWith("horde ", StringComparison.Ordinal))
                return "horde";
            if (k.StartsWith("escort ", StringComparison.Ordinal))
                return "escort";
            if (k == DescentSimulation.BellHarm)
                return "bell";
            return "other";
        }

        private static readonly string[] Killers = { "toll", "downbeat", "baton", "boss", "horde", "escort", "bell", "other" };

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

        private static string F(double value, string format = "0.0") =>
            double.IsNaN(value) || double.IsInfinity(value) ? "-" : value.ToString(format, CultureInfo.InvariantCulture);

        private static string Signed(double value) =>
            double.IsNaN(value) ? "-" : (value > 0 ? "+" : string.Empty) + value.ToString("0.0", CultureInfo.InvariantCulture);

        private static string Percent(int count, int of) => of == 0 ? "-" : (100.0 * count / of).ToString("0.0", CultureInfo.InvariantCulture) + " %";

        private static string Fight(List<float> values) =>
            values.Count == 0 ? "-" : $"{F(Percentile(values, .5f))} ({F(Percentile(values, .1f), "0")}-{F(Percentile(values, .9f), "0")}; {Percent(values.Count(v => v >= 45f && v <= 65f), values.Count)})";

        private static double Mean(IEnumerable<DescentSimulation.FoundryResult> fights, Func<DescentSimulation.FoundryResult, double> of)
        {
            var list = fights.ToList();
            return list.Count == 0 ? double.NaN : list.Average(of);
        }

        private static string HeroName(string id) => id.Replace("hero_", string.Empty);

        // A paired bootstrap of the difference of two rates over the same seeds (b - a, points), 2,000 resamples, a fixed draw.
        private static (double Point, double Low, double High) Paired(IReadOnlyList<bool> a, IReadOnlyList<bool> b)
        {
            int n = a.Count;
            if (n == 0 || b.Count != n)
                return (double.NaN, double.NaN, double.NaN);
            double point = 100.0 * (b.Count(x => x) - a.Count(x => x)) / n;
            var random = new Random(71);
            var draws = new double[2000];
            for (int k = 0; k < draws.Length; k++)
            {
                int sum = 0;
                for (int i = 0; i < n; i++)
                {
                    int j = random.Next(n);
                    sum += (b[j] ? 1 : 0) - (a[j] ? 1 : 0);
                }
                draws[k] = 100.0 * sum / n;
            }
            Array.Sort(draws);
            return (point, draws[(int)(.05 * (draws.Length - 1))], draws[(int)(.95 * (draws.Length - 1))]);
        }

        private static List<Row> Cell(List<Row> rows, string variant, string[] heroes, string cohort) =>
            rows.Where(r => r.Variant == variant && heroes.Contains(r.Hero) && r.Cohort == cohort)
                .OrderBy(r => r.Hero, StringComparer.Ordinal).ThenBy(r => r.Floors[0].Seed).ToList();

        private static string Report(List<Row> rows, List<Variant> variants, List<AutopilotCohort> cohorts,
            DescentSimulation.FoundryHero[] heroes, int[] seeds, PilotRealism realism, string roster, string gates, string placement,
            int gate, int floors, double minutes)
        {
            var md = new StringBuilder();
            md.AppendLine("# docs/71 N1: Choirmaster Nine against the Warden stand-in").AppendLine();
            md.AppendLine($"Seeds {seeds[0]}-{seeds[seeds.Length - 1]} a hero, {(realism != null ? realism.Name : "frame-perfect")} hands, roster `{roster}`{(gates.Length > 0 ? ", gates `" + gates + "`" : string.Empty)}, placement `{placement}` (the Choir's gate on floor {gate}), played to floor {floors}; cohorts {string.Join(", ", cohorts.Select(c => c.Name))}; {minutes:0} min. Research only.").AppendLine();
            foreach (Variant v in variants)
                md.AppendLine($"- `{v.Key}`: {v.What}");
            md.AppendLine();
            var heroIds = heroes.Select(h => h.Id).ToList();
            var groups = heroIds.Select(h => (Name: HeroName(h), Ids: new[] { h })).ToList();
            if (heroIds.Count > 1)
                groups.Add(("pooled", heroIds.ToArray()));

            md.AppendLine($"## The rows (docs/71 2.6), each variant against `stand-in`").AppendLine();
            md.AppendLine($"The gate fight on floor {gate} (walk-out to fall, P50 (P10-P90; share in 45-65 s)); floor {gate} cleared of the runs that reached it; the climb to floor {floors} completed, and its change against the stand-in in points of all runs (paired by seed, 90 % interval); per fight met: his tolls, the hero struck (open / hushed / out of the hall), sheltered of read, the pilot's unreachable shadows, the downbeats landed of marked, the tolls on him and the share of his maximum they took, his baton's landings (at his feet).").AppendLine();
            md.AppendLine("| Variant | Hero | Cohort | Fight s | Cleared floor | Completed | Change (90 % CI) | Tolls | Struck (o / h / x) | Sheltered | Unreachable | Downbeats | On him (health) | Baton (feet) |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (Variant v in variants)
            foreach (var g in groups)
            foreach (AutopilotCohort c in cohorts)
            {
                var rs = Cell(rows, v.Key, g.Ids, c.Name);
                var bs = Cell(rows, "stand-in", g.Ids, c.Name);
                var reached = rs.Select(r => At(r, gate)).Where(f => f != null).ToList();
                var a = bs.Select(r => Climbed(r, floors)).ToList();
                var b = rs.Select(r => Climbed(r, floors)).ToList();
                var change = v.Key == "stand-in" ? (double.NaN, double.NaN, double.NaN) : Paired(a, b);
                var met = Met(rs, gate);
                string nine = v.Nine && met.Count > 0
                    ? $"{F(Mean(met, f => f.NineTolls), "0.00")} | {F(Mean(met, f => f.NineStruck), "0.00")} ({F(Mean(met, f => f.NineStruck - f.NineStruckHushed - f.NineStruckOutside), "0.00")} / {F(Mean(met, f => f.NineStruckHushed), "0.00")} / {F(Mean(met, f => f.NineStruckOutside), "0.00")}) | " +
                      $"{Percent(met.Sum(f => f.NineSheltered), met.Sum(f => f.NineSheltered + f.NineStruck))} | {F(Mean(met, f => f.NineUnreachable), "0.000")} | " +
                      $"{F(Mean(met, f => f.NineDownbeatHits), "0.00")} of {F(Mean(met, f => f.NineDownbeats), "0.0")} | " +
                      $"{F(Mean(met, f => f.NineBossTolled), "0.00")} ({F(Mean(met, f => f.NineMaximum > 0f ? f.NineBossTollTaken / f.NineMaximum : 0f) * 100.0, "0.0")} %) | " +
                      $"{F(Mean(met, f => f.NineBatonHits), "0.0")} ({F(Mean(met, f => f.NineBatonFeetHits), "0.0")})"
                    : "- | - | - | - | - | - | -";
                md.AppendLine($"| {v.Key} | {g.Name} | {c.Name} | {Fight(Fights(rs, gate))} | {Percent(reached.Count(Cleared), reached.Count)} | " +
                              $"{Percent(b.Count(x => x), b.Count)} | {(v.Key == "stand-in" ? "-" : $"{Signed(change.Item1)} ({Signed(change.Item2)} to {Signed(change.Item3)})")} | {nine} |");
            }
            md.AppendLine();

            md.AppendLine($"## The fight in detail (per fight met, the heroes pooled)").AppendLine();
            md.AppendLine("Fights met; the health share as he walks out (P50); his phase two's second (P50 of the fights that reached it); per fight: the breaths answered, let pass, the shadows found hollow (first-card), the hushes (those the pilot walked out of before the breath); the health his tolls took from the hero (share of maximum); the deaths in his fight by the killing blow (toll / downbeat / baton / stand-in / horde / escort / floor's bell / other).").AppendLine();
            md.AppendLine("| Variant | Cohort | Fights met | Health at gate | Phase two at | Answered | Let pass | Hollow | Hushes (left early) | Toll took | Deaths in the fight |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (Variant v in variants)
            foreach (AutopilotCohort c in cohorts)
            {
                var rs = Cell(rows, v.Key, heroIds.ToArray(), c.Name);
                var met = Met(rs, gate);
                var died = met.Where(f => f.DiedAtWarden).ToList();
                var health = met.Where(f => f.HeroMaximumAtGate > 0f).Select(f => f.HeroHealthAtGate / f.HeroMaximumAtGate).ToList();
                var phase = met.Where(f => f.NinePhaseTwoAt >= 0f).Select(f => f.NinePhaseTwoAt).ToList();
                md.AppendLine($"| {v.Key} | {c.Name} | {met.Count} | {F(Percentile(health, .5f), "0.00")} | {F(Percentile(phase, .5f))} | " +
                              $"{F(Mean(met, f => f.NineAnswered), "0.00")} | {F(Mean(met, f => f.NineIgnored), "0.00")} | {F(Mean(met, f => f.NineHollowFound), "0.00")} | {F(Mean(met, f => f.NineHushes), "0.00")} ({F(Mean(met, f => f.NineHushLeft), "0.00")}) | " +
                              $"{F(Mean(met, f => f.HeroMaximumAtGate > 0f ? f.NineTollTaken / f.HeroMaximumAtGate : 0f) * 100.0, "0.0")} % | " +
                              $"{died.Count}: {string.Join(" / ", Killers.Select(k => died.Count(f => Killer(f) == k)))} |");
            }
            md.AppendLine();

            md.AppendLine("## The floor and the climb").AppendLine();
            md.AppendLine($"Each floor cleared of reaching, the floor's length (P50 of those that cleared it), floor {gate}'s length against the stand-in (P50).").AppendLine();
            md.Append("| Variant | Cohort |");
            for (int n = 1; n <= floors; n++)
                md.Append($" Cleared {n} |");
            md.AppendLine($" Floor {gate} s |");
            md.Append("|---|---|");
            for (int n = 1; n <= floors; n++)
                md.Append("---|");
            md.AppendLine("---|");
            foreach (Variant v in variants)
            foreach (AutopilotCohort c in cohorts)
            {
                var rs = Cell(rows, v.Key, heroIds.ToArray(), c.Name);
                md.Append($"| {v.Key} | {c.Name} |");
                for (int n = 1; n <= floors; n++)
                {
                    var r = rs.Select(x => At(x, n)).Where(f => f != null).ToList();
                    md.Append($" {Percent(r.Count(Cleared), r.Count)} |");
                }
                var len = rs.Select(x => At(x, gate)).Where(f => f != null && Cleared(f)).Select(f => f.FloorSeconds).ToList();
                md.AppendLine($" {F(Percentile(len, .5f))} |");
            }
            md.AppendLine();
            return md.ToString();
        }

        private static string Csv(List<Row> rows, int gate, int floors)
        {
            var text = new StringBuilder();
            text.AppendLine("option,hero,cohort,seed,completed,gate_reached,gate_cleared,fight_s,health_at_gate,tolls,struck,struck_hushed,struck_outside,sheltered,unreachable,ignored,downbeats,downbeat_hits,boss_tolled,boss_toll_share,baton_hits,baton_feet,toll_taken_share,killer,death_phase,taken_boss,taken_marks,fight_horde,fight_escort,health_after,floors_cleared");
            foreach (Row r in rows)
            {
                var f = At(r, gate);
                string Num(double x, string format = "0.###") => x.ToString(format, CultureInfo.InvariantCulture);
                text.AppendLine(string.Join(",", r.Variant, HeroName(r.Hero), r.Cohort, r.Floors[0].Seed.ToString(CultureInfo.InvariantCulture),
                    Climbed(r, floors) ? "1" : "0",
                    f != null && f.LevelAtGate >= 0 ? "1" : "0", f != null && Cleared(f) ? "1" : "0",
                    f != null ? Num(f.WardenSeconds, "0.00") : "",
                    f != null && f.HeroMaximumAtGate > 0f ? Num(f.HeroHealthAtGate / f.HeroMaximumAtGate) : "",
                    f?.NineTolls ?? 0, f?.NineStruck ?? 0, f?.NineStruckHushed ?? 0, f?.NineStruckOutside ?? 0, f?.NineSheltered ?? 0,
                    f?.NineUnreachable ?? 0, f?.NineIgnored ?? 0, f?.NineDownbeats ?? 0, f?.NineDownbeatHits ?? 0, f?.NineBossTolled ?? 0,
                    f != null && f.NineMaximum > 0f ? Num(f.NineBossTollTaken / f.NineMaximum) : "",
                    f?.NineBatonHits ?? 0, f?.NineBatonFeetHits ?? 0,
                    f != null && f.HeroMaximumAtGate > 0f ? Num(f.NineTollTaken / f.HeroMaximumAtGate) : "",
                    ((f?.Killer) ?? string.Empty).Replace(',', ';'), f?.DeathPhase ?? string.Empty,
                    // N1b's readings of the gate floor (shares of the hero's maximum at the gate): the boss's weapon, his
                    // marks (the stand-in's slam, Nine's downbeat), the horde and the escort in his fight; the hero's
                    // health as the floor ended; the floors cleared.
                    f != null && f.HeroMaximumAtGate > 0f ? Num(f.TakenFromWarden / f.HeroMaximumAtGate) : "",
                    f != null && f.HeroMaximumAtGate > 0f ? Num(f.TakenFromSlams / f.HeroMaximumAtGate) : "",
                    f != null && f.HeroMaximumAtGate > 0f ? Num(f.FightTakenFromHorde / f.HeroMaximumAtGate) : "",
                    f != null && f.HeroMaximumAtGate > 0f ? Num(f.FightTakenFromEscort / f.HeroMaximumAtGate) : "",
                    f != null && Cleared(f) && f.HeroMaximum > 0f ? Num(f.HeroHealth / f.HeroMaximum) : "",
                    r.Floors.Count(Cleared).ToString(CultureInfo.InvariantCulture)));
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
