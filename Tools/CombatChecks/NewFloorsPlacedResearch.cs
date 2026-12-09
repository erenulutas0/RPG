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
    // docs/71 section 5's B0 measured: the six-stage climb (FoundryLevers.NewFloorsPlaced, DescentSimulation.NewFloorsPlaced.cs)
    // - floors 1-3 on the court, floor 4 the Choir of Gears, floor 5 the Ashen Observatory, each with the Warden stand-in
    // at its gate, then the Final Swarm - against the shipped four-stage climb on the same seeds, every cohort asked, a
    // human's hands, on the exploration seeds 1-2000 only (docs/56 rule 1; the next fresh block, 32001, is not this
    // probe's). Variants:
    //
    // - "shipped": today's climb (floors 1-3 and the finale, FOUNDRY_FLOORS 4);
    // - "kept": the six stages, the finale as authored (1 / 0.92);
    // - "raised": the six stages, the finale re-read at floor 6 (ClimbScaling.Raised, x1.96);
    // - "tiered": the six stages at B0b's tiers and refitted shares (FoundryLevers.NewFloorsTiered; docs/71 section 10);
    // - PLACED_SHARES' variants (the fit): "key:choir=S,observatory=S;..." - the six stages at those stand-in shares, the
    //   finale kept, played to PLACED_FLOORS (6; 5 stops after the Observatory).
    //
    // Reads: the arrival levels (docs/53's method: the level a run carries down the checkpoint, the floor above's level at
    // its end, for the runs that cleared it), the stand-in's fight on floors 4 and 5 (walk-out to fall) and floor 3's gate
    // fight beside it, the health at each gate, the climb's completion and length (the sum of its floors' active seconds)
    // by cohort, the deaths by floor, the finale both ways (paired by seed) and a check that the placement changes nothing
    // above floor 4 (floors 1-3 by seed against shipped).
    //
    // Explicit, so a plain `dotnet test` skips it:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorsPlacedResearch.TheSixStageClimb"
    //
    // Environment, all optional: FOUNDRY_SEEDS (200), FOUNDRY_FIRST_SEED (1; refuses a seed past 2000), FOUNDRY_PARALLEL (6),
    // FOUNDRY_OUT (the repository's TestResults), FOUNDRY_REALISM (typical; "none" for the frame-perfect pilot),
    // PLACED_HEROES ("shipped": the Vanguard and Ilya on today's release roster; "six": all six on the roster, docs/69 6),
    // PLACED_COHORTS (careful,standing,first-card,clumsy), PLACED_VARIANTS (shipped,kept,raised; "none" plays only
    // PLACED_SHARES'), PLACED_SHARES (docs/71 section 10 adds B0b's growth=G, from=F and clock=S to a variant's words),
    // PLACED_GATES (the shipped gates' shares, NewHeroesResearch's GATE_SHARES words), PLACED_FLOORS (6), PLACED_TAG
    // (prefixes the file names). Writes
    // <tag>placed-climb.md and a row a run in <tag>placed-climb.csv.
    [Explicit("docs/71 B0's measurement: run it by name.")]
    public sealed class NewFloorsPlacedResearch
    {
        private sealed class Variant
        {
            public string Key;
            public string What;
            public bool Placed;
            public bool Raised;
            public float Choir;
            public float Observatory;
            public bool Court;
            public bool Swapped;
            public int Floors;
            // B0b (docs/71 section 10): the new floors' growth above a floor, and the horde's clock cap on floors 4-5.
            public float Growth;
            public int From;
            public float Clock;
            public bool Tiered;
        }

        private sealed class Row
        {
            public string Variant;
            public string Hero;
            public string Cohort;
            public DescentSimulation.FoundryResult[] Floors;
        }

        private static readonly string[] NewHeroIds = { BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };

        private static IEnumerable<Variant> Variants(int placedFloors)
        {
            string word = Environment.GetEnvironmentVariable("PLACED_VARIANTS") ?? "shipped,kept,raised";
            var named = word.Split(',').Select(w => w.Trim()).ToList();
            if (named.Contains("shipped"))
                yield return new Variant { Key = "shipped", What = "today's climb: floors 1-3, the finale as floor 4", Floors = DescentSimulation.FinaleFloor };
            if (named.Contains("kept"))
                yield return new Variant
                {
                    Key = "kept", Placed = true, Floors = DescentSimulation.PlacedFinaleFloor,
                    What = "six stages, the stand-in at the fitted shares, the finale as authored"
                };
            if (named.Contains("raised"))
                yield return new Variant
                {
                    Key = "raised", Placed = true, Raised = true, Floors = DescentSimulation.PlacedFinaleFloor,
                    What = "six stages, the stand-in at the fitted shares, the finale re-read at floor 6 (x1.96)"
                };
            if (named.Contains("tiered"))
                yield return new Variant
                {
                    Key = "tiered", Placed = true, Tiered = true, Floors = DescentSimulation.PlacedFinaleFloor,
                    What = FormattableString.Invariant($"six stages, B0b's tiers (FoundryLevers.NewFloorsTiered: floors 4-5 x{DescentSimulation.PlacedTierGrowth:0.##} a floor above floor {DescentSimulation.PlacedTierFrom}, the stand-in at {DescentSimulation.TieredChoirWardenShare:0.##} / {DescentSimulation.TieredObservatoryWardenShare:0.##}), the finale as authored")
                };
            if (named.Contains("court"))
                yield return new Variant
                {
                    Key = "court", Placed = true, Court = true, Floors = placedFloors,
                    What = $"the control: floors 4 and 5 the Gardens' pattern on the court, no rule, at the same tiers and shares, to floor {placedFloors}"
                };
            if (named.Contains("swapped"))
                yield return new Variant
                {
                    Key = "swapped", Placed = true, Swapped = true, Floors = placedFloors,
                    What = $"the control: the Observatory at floor 4, the Choir at floor 5 (each floor's share), to floor {placedFloors}"
                };
            string sweep = Environment.GetEnvironmentVariable("PLACED_SHARES");
            if (string.IsNullOrWhiteSpace(sweep))
                yield break;
            foreach (string entry in sweep.Split(';').Select(e => e.Trim()).Where(e => e.Length > 0))
            {
                int colon = entry.IndexOf(':');
                string key = colon < 0 ? entry : entry.Substring(0, colon).Trim();
                var variant = new Variant { Key = key, Placed = true, Floors = placedFloors };
                foreach (string part in (colon < 0 ? string.Empty : entry.Substring(colon + 1)).Split(',').Select(p => p.Trim()).Where(p => p.Length > 0))
                {
                    string[] pair = part.Split('=');
                    float value = float.Parse(pair[1], CultureInfo.InvariantCulture);
                    if (pair[0] == "choir")
                        variant.Choir = value;
                    else if (pair[0] == "observatory")
                        variant.Observatory = value;
                    else if (pair[0] == "court")
                        variant.Court = value > 0f;
                    else if (pair[0] == "swap")
                        variant.Swapped = value > 0f;
                    else if (pair[0] == "growth")
                        variant.Growth = value;
                    else if (pair[0] == "from")
                        variant.From = (int)value;
                    else if (pair[0] == "clock")
                        variant.Clock = value;
                    else
                        throw new ArgumentException("A share is choir=S or observatory=S (court=1, swap=1 the controls; growth=G, from=F, clock=S B0b's tiers): " + part);
                }
                int from = variant.From > 0 ? variant.From : 3;
                string tiers = variant.Growth > 0f
                    ? FormattableString.Invariant($", floors 4-5 growing x{variant.Growth:0.###} a floor above floor {from} (health x{ClimbScaling.HealthAbove(4, from, variant.Growth):0.###} / x{ClimbScaling.HealthAbove(5, from, variant.Growth):0.###})")
                    : string.Empty;
                if (variant.Clock > 0f)
                    tiers += FormattableString.Invariant($", the horde's clock capped at {variant.Clock:0} s on floors 4-5");
                variant.What = FormattableString.Invariant(
                    $"six stages{(variant.Court ? " (floors 4-5 on the court)" : variant.Swapped ? " (swapped)" : string.Empty)}, the stand-in at {(variant.Choir > 0f ? variant.Choir : DescentSimulation.PlacedChoirWardenShare):0.##} / {(variant.Observatory > 0f ? variant.Observatory : DescentSimulation.PlacedObservatoryWardenShare):0.##}{tiers}, to floor {placedFloors}");
                yield return variant;
            }
        }

        [Test]
        public void TheSixStageClimb()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int seeds = Setting("FOUNDRY_SEEDS", 200);
            int first = Setting("FOUNDRY_FIRST_SEED", 1);
            Assert.That(first >= 1 && first + seeds - 1 <= 2000, Is.True,
                "B0's probe is an exploration: the seeds 1-2000 only (docs/56 rule 1), no confirmation block.");
            int parallel = Setting("FOUNDRY_PARALLEL", 6);
            int placedFloors = Setting("PLACED_FLOORS", DescentSimulation.PlacedFinaleFloor);
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            string tag = Environment.GetEnvironmentVariable("PLACED_TAG") ?? string.Empty;
            string roster = Environment.GetEnvironmentVariable("PLACED_HEROES") ?? "shipped";
            if (roster != "shipped" && roster != "six")
                throw new ArgumentException("PLACED_HEROES is shipped or six: " + roster);
            string cohortWord = Environment.GetEnvironmentVariable("PLACED_COHORTS") ?? "careful,standing,first-card,clumsy";
            var cohorts = AutopilotCohort.Cohorts.Where(c => cohortWord.Split(',').Select(w => w.Trim()).Contains(c.Name)).ToList();
            var heroes = roster == "six"
                ? new[]
                {
                    DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist(), DescentSimulation.Riftblade(),
                    DescentSimulation.Bastion(), DescentSimulation.Voltwright(), DescentSimulation.Beaconkeeper()
                }
                : new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() };
            var variants = Variants(placedFloors).ToList();
            int[] seedList = FoundryBatch.Seeds(first, seeds);
            // PLACED_GATES (docs/71 section 10): the shipped gates' shares in NewHeroesResearch's GATE_SHARES words (docs/70
            // section 7's g3h: "f1=15:blow=0.4:weapon=0.4;f2=13.5:blow=0.36:weapon=0.36;f3=7.2:blow=0.46:weapon=0.46"); the
            // runs then climb GloamChain, which reads them, and the placement continues it from floor 3.
            string gates = Environment.GetEnvironmentVariable("PLACED_GATES") ?? string.Empty;
            Action<DescentSimulation.FoundryLevers> gateShares = NewHeroesResearch.GateShares(gates);
            string rosterName = gateShares != null ? roster + "`, gates `" + gates : roster;

            var rows = new List<Row>();
            var options = new ParallelOptions { MaxDegreeOfParallelism = parallel };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            {
                foreach (Variant variant in variants)
                {
                    DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, variant.Floors, realism).Copy(variant.Key);
                    if (roster == "six")
                    {
                        levers.RiftbladeOnRoster = true;
                        levers.NewHeroesOnRoster = NewHeroIds;
                    }
                    levers.NewFloorsPlaced = variant.Placed;
                    levers.NewFloorsFinaleRaised = variant.Raised;
                    levers.NewFloorsChoirShare = variant.Choir;
                    levers.NewFloorsObservatoryShare = variant.Observatory;
                    levers.NewFloorsOnCourt = variant.Court;
                    levers.NewFloorsSwapped = variant.Swapped;
                    levers.NewFloorsTierGrowth = variant.Growth;
                    levers.NewFloorsTierFrom = variant.From;
                    levers.NewFloorsHordeClockCap = variant.Clock;
                    levers.NewFloorsTiered = variant.Tiered;
                    gateShares?.Invoke(levers);
                    rows.AddRange(Play(hero, cohort.Name, variant.Key, levers, seedList, options, gateShares != null));
                }
                TestContext.Progress.WriteLine($"{hero.Name} {cohort.Name}: {watch.Elapsed.TotalMinutes:0.0} min");
            }
            File.WriteAllText(Path.Combine(output, tag + "placed-climb.md"),
                Report(rows, variants, cohorts, heroes, seedList, realism, rosterName, watch.Elapsed.TotalMinutes));
            File.WriteAllText(Path.Combine(output, tag + "placed-climb.csv"), Csv(rows));
            Assert.That(rows.Count, Is.GreaterThan(0));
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

        // ---------------------------------------------------------------------------------------------------------------
        // The readings
        // ---------------------------------------------------------------------------------------------------------------

        private static bool Cleared(DescentSimulation.FoundryResult floor) =>
            floor.Outcome == DescentSimulation.FoundryOutcome.Cleared;

        // The floor numbered n's result (1-based), or null where the run never reached it.
        private static DescentSimulation.FoundryResult At(Row row, int n) => n >= 1 && n <= row.Floors.Length ? row.Floors[n - 1] : null;

        private static bool Climbed(Row row, int floors) => row.Floors.Length == floors && row.Floors.All(Cleared);

        // docs/53's arrival level on floor n: the level the run carried down the checkpoint (floor n - 1's at its end), for
        // the runs that cleared floor n - 1 and went down.
        private static List<float> Arrivals(IEnumerable<Row> rows, int n) =>
            rows.Select(r => At(r, n - 1)).Where(f => f != null && Cleared(f) && f.NextFloor != null).Select(f => (float)f.Level).ToList();

        private static List<float> GateFights(IEnumerable<Row> rows, int n) =>
            rows.Select(r => At(r, n)).Where(f => f != null && f.WardenSeconds >= 0f).Select(f => f.WardenSeconds).ToList();

        private static List<float> GateHealth(IEnumerable<Row> rows, int n) =>
            rows.Select(r => At(r, n)).Where(f => f != null && f.HeroMaximumAtGate > 0f).Select(f => f.HeroHealthAtGate / f.HeroMaximumAtGate).ToList();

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

        private static string Signed(double value, string format = "0.0") =>
            double.IsNaN(value) ? "-" : (value > 0 ? "+" : string.Empty) + value.ToString(format, CultureInfo.InvariantCulture);

        private static string Mmss(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds))
                return "-";
            int whole = (int)Math.Round(seconds);
            return (whole / 60).ToString(CultureInfo.InvariantCulture) + ":" + (whole % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        private static string Level(List<float> values) =>
            values.Count == 0 ? "-" : $"{F(Percentile(values, .5f))} ({F(Percentile(values, .25f))}-{F(Percentile(values, .75f))}, {F(values.Min())}-{F(values.Max())}; {values.Count})";

        private static string Fight(List<float> values) =>
            values.Count == 0 ? "-" : $"{F(Percentile(values, .5f), "0.0")} ({F(Percentile(values, .1f), "0")}-{F(Percentile(values, .9f), "0")}; {Percent(values.Count(v => v >= 45f && v <= 65f), values.Count)} in band)";

        private static string Percent(int count, int of) => of == 0 ? "-" : (100.0 * count / of).ToString("0", CultureInfo.InvariantCulture) + " %";

        private static string HeroName(string id) => id.Replace("hero_", string.Empty);

        // A floor's death by its killing blow: the floor's rule (the bell, the ash), the horde, a hall's or an elite room's
        // wave, the gate boss (its blows, its slam, its escort); null for a floor not died on.
        private static string Cause(DescentSimulation.FoundryResult floor)
        {
            if (floor.Outcome != DescentSimulation.FoundryOutcome.Died)
                return null;
            string killer = floor.Killer ?? string.Empty;
            if (killer == DescentSimulation.BellHarm || killer == DescentSimulation.AshHarm)
                return "rule";
            if (killer.StartsWith("horde ", StringComparison.Ordinal))
                return "horde";
            if (killer.StartsWith("wave ", StringComparison.Ordinal))
            {
                int room = floor.DeathRoom - 1;
                return room >= 0 && room < floor.Kinds.Length && floor.Kinds[room] == RoomKind.Elite ? "elite" : "hall";
            }
            if (killer.StartsWith(DescentSimulation.SwarmHarm, StringComparison.Ordinal))
                return "swarm";
            return "boss";
        }

        private static readonly string[] Causes = { "rule", "horde", "hall", "elite", "boss", "swarm" };

        // A paired bootstrap of the difference of two rates over the same seeds (b - a, points), 2,000 resamples of the
        // seeds, a fixed draw: the point and the 90 % interval.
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

        private static string Report(List<Row> rows, List<Variant> variants, List<AutopilotCohort> cohorts,
            DescentSimulation.FoundryHero[] heroes, int[] seeds, PilotRealism realism, string roster, double minutes)
        {
            var md = new StringBuilder();
            md.AppendLine("# docs/71 B0: the six-stage climb (the placement lever)").AppendLine();
            md.AppendLine($"Seeds {seeds[0]}-{seeds[seeds.Length - 1]} a hero, {(realism != null ? realism.Name : "frame-perfect")} hands, roster `{roster}`, cohorts {string.Join(", ", cohorts.Select(c => c.Name))}; {minutes:0} min. Research only: nothing of the game changes.").AppendLine();
            foreach (Variant v in variants)
                md.AppendLine($"- `{v.Key}`: {v.What}");
            md.AppendLine();
            var heroIds = heroes.Select(h => h.Id).ToList();
            var groups = heroIds.Select(h => (Name: HeroName(h), Ids: new[] { h })).ToList();
            if (heroIds.Count > 1)
                groups.Add(("pooled", heroIds.ToArray()));
            Summary(md, rows, variants, cohorts, heroIds);

            foreach (Variant v in variants)
            {
                int floors = v.Floors;
                md.AppendLine($"## `{v.Key}`").AppendLine();
                md.AppendLine("Arrival level on each floor (docs/53: the level carried down the checkpoint; P50 (P25-P75, range; runs)), the gate fights (walk-out to fall, P50 (P10-P90; share in 45-65 s)) and the health share as the gate boss walks out (P50).").AppendLine();
                md.Append("| Hero | Cohort |");
                for (int n = 2; n <= floors; n++)
                    md.Append($" Arrives on {n} |");
                md.Append(" Floor 3's gate s |");
                if (floors >= 4 && v.Placed)
                    md.Append(" Floor 4's stand-in s |");
                if (floors >= 5 && v.Placed)
                    md.Append(" Floor 5's stand-in s |");
                md.Append(" Health at gates 3 / 4 / 5 |");
                md.AppendLine();
                md.Append("|---|---|");
                for (int n = 2; n <= floors; n++)
                    md.Append("---|");
                md.Append("---|");
                if (floors >= 4 && v.Placed)
                    md.Append("---|");
                if (floors >= 5 && v.Placed)
                    md.Append("---|");
                md.AppendLine("---|");
                foreach (var g in groups)
                foreach (AutopilotCohort c in cohorts)
                {
                    var rs = rows.Where(r => r.Variant == v.Key && g.Ids.Contains(r.Hero) && r.Cohort == c.Name).ToList();
                    md.Append($"| {g.Name} | {c.Name} |");
                    for (int n = 2; n <= floors; n++)
                        md.Append($" {Level(Arrivals(rs, n))} |");
                    md.Append($" {Fight(GateFights(rs, 3))} |");
                    if (floors >= 4 && v.Placed)
                        md.Append($" {Fight(GateFights(rs, 4))} |");
                    if (floors >= 5 && v.Placed)
                        md.Append($" {Fight(GateFights(rs, 5))} |");
                    md.Append($" {F(Percentile(GateHealth(rs, 3), .5f), "0.00")} / {(v.Placed ? F(Percentile(GateHealth(rs, 4), .5f), "0.00") : "-")} / {(v.Placed ? F(Percentile(GateHealth(rs, 5), .5f), "0.00") : "-")} |");
                    md.AppendLine();
                }
                md.AppendLine();

                md.AppendLine("The climb: each floor cleared (of the runs), the climb completed, its length (the sum of its floors' active seconds, completed climbs, P10 / P50 / P90) and each floor's P50 length (the runs that cleared it), the deaths by floor.").AppendLine();
                md.Append("| Hero | Cohort | Runs |");
                for (int n = 1; n <= floors; n++)
                    md.Append($" Cleared {n} |");
                md.Append(" Climb completed | Climb length |");
                for (int n = 1; n <= floors; n++)
                    md.Append($" Floor {n} P50 |");
                md.AppendLine(" Deaths by floor |");
                md.Append("|---|---|---|");
                for (int n = 1; n <= floors; n++)
                    md.Append("---|");
                md.Append("---|---|");
                for (int n = 1; n <= floors; n++)
                    md.Append("---|");
                md.AppendLine("---|");
                foreach (var g in groups)
                foreach (AutopilotCohort c in cohorts)
                {
                    var rs = rows.Where(r => r.Variant == v.Key && g.Ids.Contains(r.Hero) && r.Cohort == c.Name).ToList();
                    md.Append($"| {g.Name} | {c.Name} | {rs.Count} |");
                    for (int n = 1; n <= floors; n++)
                        md.Append($" {rs.Count(r => At(r, n) != null && Cleared(At(r, n)))} |");
                    var done = rs.Where(r => Climbed(r, floors)).ToList();
                    var lengths = done.Select(r => r.Floors.Sum(f => f.FloorSeconds)).ToList();
                    md.Append($" {done.Count} ({Percent(done.Count, rs.Count)}) |");
                    md.Append(lengths.Count == 0 ? " - |" : $" {Mmss(Percentile(lengths, .1f))} / {Mmss(Percentile(lengths, .5f))} / {Mmss(Percentile(lengths, .9f))} |");
                    for (int n = 1; n <= floors; n++)
                    {
                        var each = rs.Select(r => At(r, n)).Where(f => f != null && Cleared(f)).Select(f => f.FloorSeconds).ToList();
                        md.Append($" {Mmss(Percentile(each, .5f))} |");
                    }
                    var deaths = Enumerable.Range(1, floors).Select(n => rs.Count(r => At(r, n) != null && At(r, n).Outcome == DescentSimulation.FoundryOutcome.Died));
                    md.AppendLine($" {string.Join(" / ", deaths)} |");
                }
                md.AppendLine();

                int deepest = Math.Min(floors, v.Placed ? DescentSimulation.PlacedObservatoryFloor : 3);
                md.AppendLine($"Deaths on floors 3-{deepest} by the killing blow (rule / horde / hall / elite / boss), and of them in the gate's fight (the boss walked out).").AppendLine();
                md.Append("| Hero | Cohort |");
                for (int n = 3; n <= deepest; n++)
                    md.Append($" Floor {n} |");
                md.AppendLine();
                md.Append("|---|---|");
                for (int n = 3; n <= deepest; n++)
                    md.Append("---|");
                md.AppendLine();
                foreach (var g in groups)
                foreach (AutopilotCohort c in cohorts)
                {
                    var rs = rows.Where(r => r.Variant == v.Key && g.Ids.Contains(r.Hero) && r.Cohort == c.Name).ToList();
                    md.Append($"| {g.Name} | {c.Name} |");
                    for (int n = 3; n <= deepest; n++)
                    {
                        var died = rs.Select(r => At(r, n)).Where(f => f != null && f.Outcome == DescentSimulation.FoundryOutcome.Died).ToList();
                        string by = string.Join(" / ", Causes.Take(5).Select(k => died.Count(f => Cause(f) == k)));
                        md.Append($" {by}; gate {died.Count(f => f.DeathPhase == "boss")} |");
                    }
                    md.AppendLine();
                }
                md.AppendLine();

                if (floors >= (v.Placed ? DescentSimulation.PlacedFinaleFloor : DescentSimulation.FinaleFloor))
                {
                    int f = v.Placed ? DescentSimulation.PlacedFinaleFloor : DescentSimulation.FinaleFloor;
                    md.AppendLine("The finale: reached, walked out of (of those reaching it), the level and health share at its opening (P50), its swarm clock as it ended (P50), deaths in it.").AppendLine();
                    md.AppendLine("| Hero | Cohort | Reached | Walked out | Entry level | Entry health | Swarm s | Deaths |");
                    md.AppendLine("|---|---|---|---|---|---|---|---|");
                    foreach (var g in groups)
                    foreach (AutopilotCohort c in cohorts)
                    {
                        var rs = rows.Where(r => r.Variant == v.Key && g.Ids.Contains(r.Hero) && r.Cohort == c.Name).ToList();
                        var fin = rs.Select(r => At(r, f)).Where(x => x != null).ToList();
                        int walked = fin.Count(Cleared);
                        md.AppendLine($"| {g.Name} | {c.Name} | {fin.Count} | {walked} ({Percent(walked, fin.Count)}) | " +
                                      $"{F(Percentile(fin.Where(x => x.SwarmEntryLevel >= 0).Select(x => (float)x.SwarmEntryLevel).ToList(), .5f))} | " +
                                      $"{F(Percentile(fin.Where(x => x.SwarmEntryMaximum > 0f).Select(x => x.SwarmEntryHealth / x.SwarmEntryMaximum).ToList(), .5f), "0.00")} | " +
                                      $"{F(Percentile(fin.Where(x => x.SwarmSeconds >= 0f).Select(x => x.SwarmSeconds).ToList(), .5f), "0.0")} | " +
                                      $"{fin.Count(x => x.Outcome == DescentSimulation.FoundryOutcome.Died)} |");
                    }
                    md.AppendLine();
                }
            }

            // The finale both ways, paired by seed: kept against raised (the same climb to floor 5).
            if (variants.Any(v => v.Key == "kept") && variants.Any(v => v.Key == "raised"))
            {
                md.AppendLine("## The finale both ways (raised against kept, paired by seed)").AppendLine();
                md.AppendLine("Points of the runs (all runs of the cell): the climb completed; and of the runs that reached the finale, walked out of it. 90 % interval by a paired bootstrap over the seeds (2,000 resamples). Floors 1-5 play the same in both (checked below).").AppendLine();
                md.AppendLine("| Hero | Cohort | Reached the finale | Completed: kept / raised | Change, points (90 % CI) | Walked out of the finale: kept / raised | Change of those reaching it (90 % CI) |");
                md.AppendLine("|---|---|---|---|---|---|---|");
                foreach (var g in groups)
                foreach (AutopilotCohort c in cohorts)
                {
                    var kept = Paired(rows, "kept", g.Ids, c.Name);
                    var raised = Paired(rows, "raised", g.Ids, c.Name);
                    var a = kept.Select(r => Climbed(r, DescentSimulation.PlacedFinaleFloor)).ToList();
                    var b = raised.Select(r => Climbed(r, DescentSimulation.PlacedFinaleFloor)).ToList();
                    var all = Paired(a, b);
                    var reached = Enumerable.Range(0, kept.Count).Where(i => At(kept[i], DescentSimulation.PlacedFinaleFloor) != null).ToList();
                    var ra = reached.Select(i => a[i]).ToList();
                    var rb = reached.Select(i => b[i]).ToList();
                    var walked = Paired(ra, rb);
                    md.AppendLine($"| {g.Name} | {c.Name} | {reached.Count} | {a.Count(x => x)} / {b.Count(x => x)} | {Signed(all.Point)} ({Signed(all.Low)} to {Signed(all.High)}) | " +
                                  $"{ra.Count(x => x)} / {rb.Count(x => x)} | {Signed(walked.Point)} ({Signed(walked.Low)} to {Signed(walked.High)}) |");
                }
                md.AppendLine();
            }

            // The placement changes nothing above floor 4: floors 1-3 against shipped, seed by seed.
            if (variants.Any(v => v.Key == "shipped") && variants.Any(v => v.Placed))
            {
                int checkedRuns = 0, differ = 0;
                foreach (Variant v in variants.Where(x => x.Placed))
                foreach (string hero in heroIds)
                foreach (AutopilotCohort c in cohorts)
                {
                    var a = Paired(rows, "shipped", new[] { hero }, c.Name);
                    var b = Paired(rows, v.Key, new[] { hero }, c.Name);
                    for (int i = 0; i < a.Count && i < b.Count; i++)
                    {
                        checkedRuns++;
                        for (int n = 1; n <= 3; n++)
                        {
                            var x = At(a[i], n);
                            var y = At(b[i], n);
                            if ((x == null) != (y == null) || (x != null && (x.Outcome != y.Outcome || x.FloorSeconds != y.FloorSeconds ||
                                                                             x.Level != y.Level || x.HeroHealth != y.HeroHealth)))
                            {
                                differ++;
                                break;
                            }
                        }
                    }
                }
                md.AppendLine($"Floors 1-3 against `shipped`, seed by seed (outcome, length, level, health): {differ} of {checkedRuns} runs differ.").AppendLine();
            }
            return md.ToString();
        }

        // docs/71 section 10's summary (B0b): every variant and cohort, the heroes pooled - each floor from 3 cleared of the
        // runs that reached it, the climb completed (each hero, pooled), the health share as the gate boss walks out on floors
        // 3-5 (P50), the stand-in's fights on floors 4 and 5 (P50 and the share in 45-65 s), and floor 5's deaths by the
        // killing blow (rule / horde / hall / elite / boss; in the gate's fight).
        private static void Summary(StringBuilder md, List<Row> rows, List<Variant> variants, List<AutopilotCohort> cohorts,
            List<string> heroIds)
        {
            md.AppendLine("## Summary (the heroes pooled)").AppendLine();
            md.AppendLine($"Cleared of reaching (floors 3 / 4 / 5 / the finale); the climb completed ({string.Join(" / ", heroIds.Select(HeroName))} / pooled); health at gates 3 / 4 / 5 (P50); the stand-in's fight, floor 4 ; floor 5 (P50, share in 45-65 s); floor 5's deaths (rule / horde / hall / elite / boss; in the gate's fight); all deaths on floors 4 / 5.").AppendLine();
            md.AppendLine("| Variant | Cohort | Cleared of reaching 3 / 4 / 5 / 6 | Completed | Health at gates 3 / 4 / 5 | Stand-in s, 4 ; 5 | Floor 5's deaths | Deaths 4 / 5 |");
            md.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (Variant v in variants)
            foreach (AutopilotCohort c in cohorts)
            {
                var rs = rows.Where(r => r.Variant == v.Key && r.Cohort == c.Name).ToList();
                string Of(int n)
                {
                    var reached = rs.Select(r => At(r, n)).Where(f => f != null).ToList();
                    return reached.Count == 0 ? "-" : Percent(reached.Count(Cleared), reached.Count);
                }
                var completed = heroIds.Select(h =>
                {
                    var hs = rs.Where(r => r.Hero == h).ToList();
                    return Percent(hs.Count(r => Climbed(r, v.Floors)), hs.Count);
                }).ToList();
                completed.Add(Percent(rs.Count(r => Climbed(r, v.Floors)), rs.Count));
                string Short(List<float> values) => values.Count == 0 ? "-" : $"{F(Percentile(values, .5f), "0.0")} ({Percent(values.Count(x => x >= 45f && x <= 65f), values.Count)})";
                var died5 = rs.Select(r => At(r, 5)).Where(f => f != null && f.Outcome == DescentSimulation.FoundryOutcome.Died).ToList();
                int Deaths(int n) => rs.Count(r => At(r, n) != null && At(r, n).Outcome == DescentSimulation.FoundryOutcome.Died);
                md.AppendLine($"| {v.Key} | {c.Name} | {Of(3)} / {(v.Floors >= 4 ? Of(4) : "-")} / {(v.Floors >= 5 ? Of(5) : "-")} / {(v.Floors >= 6 ? Of(6) : "-")} | " +
                              $"{string.Join(" / ", completed)} | " +
                              $"{F(Percentile(GateHealth(rs, 3), .5f), "0.00")} / {(v.Placed ? F(Percentile(GateHealth(rs, 4), .5f), "0.00") : "-")} / {(v.Placed ? F(Percentile(GateHealth(rs, 5), .5f), "0.00") : "-")} | " +
                              $"{(v.Placed ? Short(GateFights(rs, 4)) + " ; " + Short(GateFights(rs, 5)) : "-")} | " +
                              $"{(v.Placed ? string.Join(" / ", Causes.Take(5).Select(k => died5.Count(f => Cause(f) == k))) + "; gate " + died5.Count(f => f.DeathPhase == "boss") : "-")} | " +
                              $"{(v.Floors >= 4 ? Deaths(4).ToString(CultureInfo.InvariantCulture) : "-")} / {(v.Floors >= 5 ? Deaths(5).ToString(CultureInfo.InvariantCulture) : "-")} |");
            }
            md.AppendLine();
        }

        // A cell's runs in seed order.
        private static List<Row> Paired(List<Row> rows, string variant, string[] heroes, string cohort) =>
            rows.Where(r => r.Variant == variant && heroes.Contains(r.Hero) && r.Cohort == cohort)
                .OrderBy(r => r.Hero, StringComparer.Ordinal).ThenBy(r => r.Floors[0].Seed).ToList();

        private static string Csv(List<Row> rows)
        {
            var text = new StringBuilder();
            text.AppendLine("variant,hero,cohort,seed,floors,climbed,floor,outcome,floor_s,level,level_at_gate,health_at_gate,gate_s,killer,swarm_s,death_phase,death_room");
            foreach (Row r in rows)
            {
                bool climbed = r.Floors.All(Cleared);
                foreach (var f in r.Floors)
                    text.AppendLine(string.Join(",", r.Variant, HeroName(r.Hero), r.Cohort, f.Seed.ToString(CultureInfo.InvariantCulture),
                        r.Floors.Length.ToString(CultureInfo.InvariantCulture), climbed ? "1" : "0", f.Floor.ToString(CultureInfo.InvariantCulture),
                        f.Outcome.ToString(), f.FloorSeconds.ToString("0.00", CultureInfo.InvariantCulture), f.Level.ToString(CultureInfo.InvariantCulture),
                        f.LevelAtGate.ToString(CultureInfo.InvariantCulture),
                        f.HeroMaximumAtGate > 0f ? (f.HeroHealthAtGate / f.HeroMaximumAtGate).ToString("0.000", CultureInfo.InvariantCulture) : "",
                        f.WardenSeconds.ToString("0.00", CultureInfo.InvariantCulture), (f.Killer ?? string.Empty).Replace(',', ';'),
                        f.SwarmSeconds.ToString("0.0", CultureInfo.InvariantCulture), f.DeathPhase ?? string.Empty,
                        f.DeathRoom.ToString(CultureInfo.InvariantCulture)));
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
