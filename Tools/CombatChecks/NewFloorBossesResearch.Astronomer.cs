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
    // docs/71 A1 measured: the Starved Astronomer at the Observatory's gate (FoundryLevers.NewFloorAstronomer,
    // DescentSimulation.Astronomer.cs) against the Warden stand-in at the same gate on the same seeds, every cohort asked, on
    // docs/56's exploration seeds 1-2000 only (no confirmation block). Placements (BOSSES_PLACEMENT):
    //
    // - "tiered" (default): B0b's six-stage climb (FoundryLevers.NewFloorsTiered), the Observatory at floor 5 - the stand-in
    //   at TieredObservatoryWardenShare, the Astronomer at his share - played to BOSSES_FLOORS (5; 6 for the whole climb);
    //   BOSSES_NINE=1 puts Choirmaster Nine at floor 4 in every variant (the stand-in's row included);
    // - "f1": M2's floor 1 on the Observatory (new-floor.txt's greybox placement), floor 1's Warden or the Astronomer
    //   (AstronomerFloorOneShare), floor 1's blow and weapon scales, to BOSSES_FLOORS (1).
    //
    // Variants (BOSSES_VARIANTS, comma separated): "stand-in", "astro" (his constants), and words off "astro":
    // "astro:share=3.1:blow=0.45:weapon=0.45:reach=6:width=1.4:turn=14:turn2=11:wedge=25:wedge2=35:beam=0.12:flare=1:
    // reverse=1:pass=1800:spot=0.1:r=1.6:tele=1.2:every=6:every2=4:call=1:warn=3:rise=2.5:line=35:ebb=4:drainrise=0:feet=1.5:
    // from=0:occlude=1:spacing=1" (from: the beam lit only past that far from him, research; occlude: solid cells shade the beam,
    // spacing: his beam and sextant never land within that many seconds - docs/71 A1b).
    // Every variant is read against "stand-in" on the same seeds.
    //
    // Explicit:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~NewFloorBossesResearch.TheObservatorysGate"
    //
    // Environment as TheGateBosses' (FOUNDRY_SEEDS, FOUNDRY_FIRST_SEED, FOUNDRY_PARALLEL, FOUNDRY_OUT, FOUNDRY_REALISM,
    // BOSSES_HEROES, BOSSES_GATES, BOSSES_COHORTS, BOSSES_PLACEMENT, BOSSES_FLOORS, BOSSES_VARIANTS, BOSSES_TAG) and
    // BOSSES_NINE. Writes <tag>astronomer.md and a row a run in <tag>astronomer.csv.
    public sealed partial class NewFloorBossesResearch
    {
        private sealed class AstroVariant
        {
            public string Key;
            public string What;
            public bool Astro;
            public float Share;
            public float Blow;
            public float Weapon;
            public AstronomerLevers Levers;
        }

        private static AstroVariant ParseAstro(string key)
        {
            if (key == "stand-in")
                return new AstroVariant { Key = key, What = "the Forge Warden stands in at the Observatory's gate (B0, M2)" };
            if (key == "astro")
                return new AstroVariant { Key = key, Astro = true, What = "the Starved Astronomer at his constants (DescentSimulation.AstronomerGateShare, AstronomerFloorOneShare; AstronomerRule)" };
            if (!key.StartsWith("astro:", StringComparison.Ordinal))
                throw new ArgumentException("A variant is stand-in, astro or astro:word=value:...: " + key);
            var v = new AstroVariant { Key = key, Astro = true, Levers = new AstronomerLevers() };
            foreach (string part in key.Substring(6).Split(new[] { ':' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] pair = part.Split('=');
                float value = float.Parse(pair[1], CultureInfo.InvariantCulture);
                switch (pair[0])
                {
                    case "share": v.Share = value; break;
                    case "blow": v.Blow = value; break;
                    case "weapon": v.Weapon = value; break;
                    case "reach": v.Levers.BeamReach = value; break;
                    case "width": v.Levers.BeamWidth = value; break;
                    case "turn": v.Levers.TurnSeconds = value; break;
                    case "turn2": v.Levers.TurnSecondsPhaseTwo = value; break;
                    case "wedge": v.Levers.WedgeDegrees = value; break;
                    case "wedge2": v.Levers.WedgeDegreesPhaseTwo = value; break;
                    case "beam": v.Levers.BeamShare = value; break;
                    case "flare": v.Levers.FlareSeconds = value; break;
                    case "reverse": v.Levers.Reverses = value > 0f; break;
                    case "pass": v.Levers.PassTenths = (int)value; break;
                    case "spot": v.Levers.SpotShare = value; break;
                    case "r": v.Levers.SpotRadius = value; break;
                    case "tele": v.Levers.SpotTelegraph = value; break;
                    case "every": v.Levers.SpotEvery = value; break;
                    case "every2": v.Levers.SpotEveryPhaseTwo = value; break;
                    case "call": v.Levers.Calls = value > 0f; break;
                    case "warn": v.Levers.CallWarningSeconds = value; break;
                    case "rise": v.Levers.CallRiseUnitsPerSecond = value; break;
                    case "line": v.Levers.CallLineY = value; break;
                    case "ebb": v.Levers.CallEbbUnitsPerSecond = value; break;
                    case "drainrise": v.Levers.DrainsWhileRising = value > 0f; break;
                    case "feet": v.Levers.FeetReach = value; break;
                    case "from": v.Levers.BeamFrom = value; break;
                    case "occlude": v.Levers.Occluded = value > 0f; break;
                    case "spacing": v.Levers.SpacingSeconds = value; break;
                    case "dwell": v.Levers.DwellSeconds = value; break;
                    default: throw new ArgumentException("Unknown word: " + part);
                }
            }
            v.Levers.Check();
            v.What = "the Starved Astronomer, " + key.Substring(6).Replace(":", ", ");
            return v;
        }

        // The run's levers for a variant (the probe's and the trace's).
        private static DescentSimulation.FoundryLevers AstroLevers(AutopilotCohort cohort, int floors, PilotRealism realism,
            AstroVariant v, bool f1, bool nine)
        {
            DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, floors, realism).Copy(v.Key);
            if (f1)
            {
                levers = DescentSimulation.NewFloorLevers(levers, DescentSimulation.NewFloor.Observatory, v.Key);
                if (v.Astro)
                {
                    levers.WardenHealthShare = v.Share > 0f ? v.Share : DescentSimulation.AstronomerFloorOneShare;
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
                levers.AstronomerHealthShare = v.Share;
                // A share named alone: the rule's own blow and sextant, as docs/71 read it.
                levers.AstronomerBlowScale = v.Blow > 0f || v.Share <= 0f ? v.Blow : 1f;
                levers.AstronomerWeaponScale = v.Weapon > 0f || v.Share <= 0f ? v.Weapon : 1f;
                if (nine)
                    levers.NewFloorBoss = DescentSimulation.NewFloorBoss.Own;
            }
            levers.NewFloorAstronomer = v.Astro;
            levers.AstronomerLevers = v.Levers;
            return levers;
        }

        [Test]
        public void TheObservatorysGate()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int seeds = Setting("FOUNDRY_SEEDS", 200);
            int first = Setting("FOUNDRY_FIRST_SEED", 1);
            Assert.That(first >= 1 && first + seeds - 1 <= 2000, Is.True,
                "A1's probe is an exploration: the seeds 1-2000 only (docs/56 rule 1), no confirmation block.");
            int parallel = Setting("FOUNDRY_PARALLEL", 8);
            string placement = Environment.GetEnvironmentVariable("BOSSES_PLACEMENT") ?? "tiered";
            if (placement != "tiered" && placement != "f1")
                throw new ArgumentException("BOSSES_PLACEMENT is tiered or f1: " + placement);
            bool f1 = placement == "f1";
            int gateFloor = f1 ? 1 : DescentSimulation.PlacedObservatoryFloor;
            int floors = Setting("BOSSES_FLOORS", gateFloor);
            bool nine = Setting("BOSSES_NINE", 0) > 0;
            if (nine && f1)
                throw new ArgumentException("BOSSES_NINE is read on the tiered climb only.");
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
            var variants = (Environment.GetEnvironmentVariable("BOSSES_VARIANTS") ?? "stand-in,astro")
                .Split(',').Select(w => w.Trim()).Where(w => w.Length > 0).Select(ParseAstro).ToList();
            if (!variants.Any(v => v.Key == "stand-in"))
                variants.Insert(0, ParseAstro("stand-in"));
            string gates = Environment.GetEnvironmentVariable("BOSSES_GATES") ?? string.Empty;
            Action<DescentSimulation.FoundryLevers> gateShares = NewHeroesResearch.GateShares(gates);
            if (gateShares != null && f1)
                throw new ArgumentException("BOSSES_GATES is read on the tiered climb only.");
            int[] seedList = FoundryBatch.Seeds(first, seeds);

            var rows = new List<Row>();
            var options = new ParallelOptions { MaxDegreeOfParallelism = parallel };
            var watch = System.Diagnostics.Stopwatch.StartNew();
            foreach (var hero in heroes)
            foreach (AutopilotCohort cohort in cohorts)
            {
                foreach (AstroVariant v in variants)
                {
                    DescentSimulation.FoundryLevers levers = AstroLevers(cohort, floors, realism, v, f1, nine);
                    if (roster == "six")
                    {
                        levers.RiftbladeOnRoster = true;
                        levers.NewHeroesOnRoster = NewHeroIds;
                    }
                    gateShares?.Invoke(levers);
                    rows.AddRange(Play(hero, cohort.Name, v.Key, levers, seedList, options, gateShares != null));
                }
                TestContext.Progress.WriteLine($"{hero.Name} {cohort.Name}: {watch.Elapsed.TotalMinutes:0.0} min");
            }
            File.WriteAllText(Path.Combine(output, tag + "astronomer.md"),
                AstroReport(rows, variants, cohorts, heroes, seedList, realism, roster, gates, placement, gateFloor, floors, nine,
                    watch.Elapsed.TotalMinutes));
            File.WriteAllText(Path.Combine(output, tag + "astronomer.csv"), AstroCsv(rows, gateFloor, floors));
            Assert.That(rows.Count, Is.GreaterThan(0));
        }

        // The validator's rows for his fight (AshenObservatoryValidator.ValidateAstronomer: T2-called, T5) at his levers and
        // at the line's sweep, to <tag>astronomer-rows.md.
        [Test]
        public void TheObservatorysRowsForTheAstronomer()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var text = new StringBuilder("# docs/71 A1: the Observatory's rows for the Starved Astronomer\n\n");
            foreach (var (name, levers) in new[]
                     {
                         ("his levers (line y 35, rise 2.5 u/s, drain on the hold)", new AstronomerLevers()),
                         ("the line at y 33", new AstronomerLevers { CallLineY = 33f }),
                         ("the line at y 31", new AstronomerLevers { CallLineY = 31f }),
                         ("the rise at 2 u/s", new AstronomerLevers { CallRiseUnitsPerSecond = 2f }),
                         ("a draining rise (docs/71 3.3's 85 %)", new AstronomerLevers { DrainsWhileRising = true }),
                         ("the beam 1.0 wide (T5's ring follows the beam's width, docs/71 A1b)", new AstronomerLevers { BeamWidth = 1f }),
                         ("the beam 1.6 wide", new AstronomerLevers { BeamWidth = 1.6f })
                     })
            {
                AstronomerValidation v = AshenObservatoryValidator.ValidateAstronomer(levers);
                text.Append("## ").Append(name).Append("\n\n").Append(v.Report()).Append('\n');
            }
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, (Environment.GetEnvironmentVariable("BOSSES_TAG") ?? string.Empty) + "astronomer-rows.md"), text.ToString());
        }

        // One run traced (the first astro variant of BOSSES_VARIANTS, else the stand-in): the Vanguard (BOSSES_HERO "ilya" for
        // Ilya), the first cohort, FOUNDRY_FIRST_SEED, on the tiered climb to floor 5 (from floor 5's descent on) or with
        // BOSSES_PLACEMENT f1 on M2's floor 1 (the whole floor), to <tag>astronomer-trace.txt.
        [Test]
        public void OneAstronomerFightTraced()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int seed = Setting("FOUNDRY_FIRST_SEED", 1);
            Assert.That(seed >= 1 && seed <= 2000, Is.True);
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            string cohortWord = (Environment.GetEnvironmentVariable("BOSSES_COHORTS") ?? "careful").Split(',')[0].Trim();
            AutopilotCohort cohort = AutopilotCohort.Cohorts.First(c => c.Name == cohortWord);
            var variants = (Environment.GetEnvironmentVariable("BOSSES_VARIANTS") ?? "astro").Split(',').Select(w => w.Trim())
                .Where(w => w.Length > 0).Select(ParseAstro).ToList();
            AstroVariant v = variants.FirstOrDefault(x => x.Astro) ?? variants[0];
            bool f1 = Environment.GetEnvironmentVariable("BOSSES_PLACEMENT") == "f1";
            DescentSimulation.FoundryLevers levers = AstroLevers(cohort, f1 ? 1 : DescentSimulation.PlacedObservatoryFloor, realism, v,
                f1, Setting("BOSSES_NINE", 0) > 0);
            var lines = new List<string>();
            // BOSSES_TRACE_SEEDS (1): that many seeds from FOUNDRY_FIRST_SEED, one after the other, each under a "# seed" line.
            int count = Setting("BOSSES_TRACE_SEEDS", 1);
            Assert.That(count >= 1 && seed + count - 1 <= 2000, Is.True);
            for (int s = seed; s < seed + count; s++)
            {
                bool five = false;
                DescentSimulation.FoundryHero hero = (Environment.GetEnvironmentVariable("BOSSES_HERO") ?? "vanguard") == "ilya"
                    ? DescentSimulation.CinderArcanist() : DescentSimulation.Vanguard();
                if (count > 1)
                    lines.Add("# seed " + s.ToString(CultureInfo.InvariantCulture));
                DescentSimulation.RunFoundry(hero, s, levers, trace: line =>
                {
                    if (f1 || line.Contains(" floor_descend floor=5 "))
                        five = true;
                    if (five)
                        lines.Add(line);
                });
            }
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            File.WriteAllLines(Path.Combine(output, (Environment.GetEnvironmentVariable("BOSSES_TAG") ?? string.Empty) + "astronomer-trace.txt"), lines);
        }

        // ---- The readings --------------------------------------------------------------------------------------------

        // The killing blow of a death in the gate's fight: his spot, his beam, his sextant, his called ash (or the stand-in's
        // hammer and slam: "boss"), the floor's ash, the horde, his escort, else "other".
        private static string AstroKiller(DescentSimulation.FoundryResult f)
        {
            string k = f.Killer ?? string.Empty;
            if (k == DescentSimulation.AstronomerSpotHarm)
                return "spot";
            if (k == DescentSimulation.AstronomerBeamHarm)
                return "beam";
            if (k == DescentSimulation.StarvedAstronomer.Name)
                return "sextant";
            if (k == DescentSimulation.CalledAshHarm)
                return "called ash";
            if (k == "Warden slam" || k == DescentSimulation.Warden.Name)
                return "boss";
            if (k == DescentSimulation.AshHarm)
                return "ash";
            if (k.StartsWith("horde ", StringComparison.Ordinal))
                return "horde";
            if (k.StartsWith("escort ", StringComparison.Ordinal))
                return "escort";
            return "other";
        }

        private static readonly string[] AstroKillers = { "spot", "beam", "sextant", "called ash", "boss", "ash", "horde", "escort", "other" };

        private static bool HisMove(string killer) => killer == "spot" || killer == "beam" || killer == "sextant" || killer == "called ash";

        private static List<Row> AstroCell(List<Row> rows, string variant, string[] heroes, string cohort) => Cell(rows, variant, heroes, cohort);

        private static string AstroReport(List<Row> rows, List<AstroVariant> variants, List<AutopilotCohort> cohorts,
            DescentSimulation.FoundryHero[] heroes, int[] seeds, PilotRealism realism, string roster, string gates, string placement,
            int gate, int floors, bool nine, double minutes)
        {
            var md = new StringBuilder();
            md.AppendLine("# docs/71 A1: the Starved Astronomer against the Warden stand-in").AppendLine();
            md.AppendLine($"Seeds {seeds[0]}-{seeds[seeds.Length - 1]} a hero, {(realism != null ? realism.Name : "frame-perfect")} hands, roster `{roster}`{(gates.Length > 0 ? ", gates `" + gates + "`" : string.Empty)}, placement `{placement}` (the Observatory's gate on floor {gate}){(nine ? ", Choirmaster Nine at floor 4 in every variant" : string.Empty)}, played to floor {floors}; cohorts {string.Join(", ", cohorts.Select(c => c.Name))}; {minutes:0} min. Research only.").AppendLine();
            foreach (AstroVariant v in variants)
                md.AppendLine($"- `{v.Key}`: {v.What}");
            md.AppendLine();
            var heroIds = heroes.Select(h => h.Id).ToList();
            var groups = heroIds.Select(h => (Name: HeroName(h), Ids: new[] { h })).ToList();
            if (heroIds.Count > 1)
                groups.Add(("pooled", heroIds.ToArray()));

            md.AppendLine("## The rows (docs/71 3.6), each variant against `stand-in`").AppendLine();
            md.AppendLine($"The gate fight on floor {gate} (walk-out to fall, P50 (P10-P90; share in 45-65 s)); floor {gate} cleared of the runs that reached it; the climb to floor {floors} completed, and its change against the stand-in in points of all runs (paired by seed, 90 % interval); per fight met: the beam's passes of the hero's bearing in its reach, its strikes (in the ash; at his feet, within his spot's radius), the spots landed of marked, his sextant's landings (at his feet), two of his landings within 1 s; the seconds in the called ash (P50 of the fights he called it in; the mean); his moves' deaths (spot / beam / sextant / called ash) and the ash's (the floor's and the called) of the fights met.").AppendLine();
            md.AppendLine("| Variant | Hero | Cohort | Fight s | Cleared floor | Completed | Change (90 % CI) | Passes | Beam (ash; feet) | Spots | Sextant (feet) | Doubles | Called ash s P50 (mean) | His deaths | Ash deaths |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (AstroVariant v in variants)
            foreach (var g in groups)
            foreach (AutopilotCohort c in cohorts)
            {
                var rs = AstroCell(rows, v.Key, g.Ids, c.Name);
                var bs = AstroCell(rows, "stand-in", g.Ids, c.Name);
                var reached = rs.Select(r => At(r, gate)).Where(f => f != null).ToList();
                var a = bs.Select(r => Climbed(r, floors)).ToList();
                var b = rs.Select(r => Climbed(r, floors)).ToList();
                var change = v.Key == "stand-in" ? (double.NaN, double.NaN, double.NaN) : Paired(a, b);
                var met = Met(rs, gate);
                var died = met.Where(f => f.DiedAtWarden).Select(AstroKiller).ToList();
                string his = v.Astro && met.Count > 0
                    ? $"{F(Mean(met, f => f.AstroPasses), "0.00")} | {F(Mean(met, f => f.AstroBeamHits), "0.00")} ({F(Mean(met, f => f.AstroBeamHitsInAsh), "0.00")}; {F(Mean(met, f => f.AstroBeamFeetHits), "0.00")}) | " +
                      $"{F(Mean(met, f => f.AstroSpotHits), "0.00")} of {F(Mean(met, f => f.AstroSpots), "0.0")} | " +
                      $"{F(Mean(met, f => f.AstroSextantHits), "0.0")} ({F(Mean(met, f => f.AstroSextantFeetHits), "0.0")}) | {F(Mean(met, f => f.AstroDoubles), "0.000")} | " +
                      $"{CalledSeconds(met)}"
                    : "- | - | - | - | - | -";
                md.AppendLine($"| {v.Key} | {g.Name} | {c.Name} | {Fight(Fights(rs, gate))} | {Percent(reached.Count(Cleared), reached.Count)} | " +
                              $"{Percent(b.Count(x => x), b.Count)} | {(v.Key == "stand-in" ? "-" : $"{Signed(change.Item1)} ({Signed(change.Item2)} to {Signed(change.Item3)})")} | {his} | " +
                              $"{died.Count(HisMove)} ({Percent(died.Count(HisMove), met.Count)}) | {died.Count(k => k == "ash" || k == "called ash")} ({Percent(died.Count(k => k == "ash" || k == "called ash"), met.Count)}) |");
            }
            md.AppendLine();

            md.AppendLine("## The fight in detail (per fight met, the heroes pooled)").AppendLine();
            md.AppendLine("Fights met; the health share as he walks out (P50); his phase two's second (P50 of the fights that reached it); per fight: the passes the pilot decided on, answered, let pass, the dark crossings, the reversals; the health his beam, his spot and his called ash took (share of the hero's maximum); the call's walk north of the line (P50 s, of the fights he called it in), the called ash's held seconds and ticks; the floor's own tides in his fight; the deaths in his fight by the killing blow (spot / beam / sextant / called ash / stand-in / floor's ash / horde / escort / other).").AppendLine();
            md.AppendLine("| Variant | Cohort | Fights met | Health at gate | Phase two at | Decided | Answered | Let pass | Crossed dark | Reversals | Beam took | Spot took | Called took | Call walk s | Held s (ticks) | Floor tides | Deaths in the fight |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (AstroVariant v in variants)
            foreach (AutopilotCohort c in cohorts)
            {
                var rs = AstroCell(rows, v.Key, heroIds.ToArray(), c.Name);
                var met = Met(rs, gate);
                var died = met.Where(f => f.DiedAtWarden).ToList();
                var health = met.Where(f => f.HeroMaximumAtGate > 0f).Select(f => f.HeroHealthAtGate / f.HeroMaximumAtGate).ToList();
                var phase = met.Where(f => f.AstroPhaseTwoAt >= 0f).Select(f => f.AstroPhaseTwoAt).ToList();
                var walk = met.Where(f => f.AstroCallWalk >= 0f).Select(f => f.AstroCallWalk).ToList();
                double Share(Func<DescentSimulation.FoundryResult, float> taken) =>
                    Mean(met, f => f.HeroMaximumAtGate > 0f ? taken(f) / f.HeroMaximumAtGate : 0f) * 100.0;
                md.AppendLine($"| {v.Key} | {c.Name} | {met.Count} | {F(Percentile(health, .5f), "0.00")} | {F(Percentile(phase, .5f))} | " +
                              $"{F(Mean(met, f => f.AstroDecided), "0.00")} | {F(Mean(met, f => f.AstroAnswered), "0.00")} | {F(Mean(met, f => f.AstroIgnored), "0.00")} | " +
                              $"{F(Mean(met, f => f.AstroCrossed), "0.00")} | {F(Mean(met, f => f.AstroReversals), "0.00")} | " +
                              $"{F(Share(f => f.AstroBeamTaken))} % | {F(Share(f => f.AstroSpotTaken))} % | {F(Share(f => f.AstroCalledTaken))} % | " +
                              $"{F(Percentile(walk, .5f))} | {F(Mean(met, f => f.AstroCalledHoldSeconds), "0.00")} ({F(Mean(met, f => f.AstroCalledTicks), "0.00")}) | " +
                              $"{F(Mean(met, f => f.AstroFloorTides), "0.00")} | " +
                              $"{died.Count}: {string.Join(" / ", AstroKillers.Select(k => died.Count(f => AstroKiller(f) == k)))} |");
            }
            md.AppendLine();

            md.AppendLine("## The floor and the climb").AppendLine();
            md.AppendLine($"Each floor cleared of reaching, floor {gate}'s length (P50 of those that cleared it).").AppendLine();
            md.Append("| Variant | Cohort |");
            for (int n = 1; n <= floors; n++)
                md.Append($" Cleared {n} |");
            md.AppendLine($" Floor {gate} s |");
            md.Append("|---|---|");
            for (int n = 1; n <= floors; n++)
                md.Append("---|");
            md.AppendLine("---|");
            foreach (AstroVariant v in variants)
            foreach (AutopilotCohort c in cohorts)
            {
                var rs = AstroCell(rows, v.Key, heroIds.ToArray(), c.Name);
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

        private static string CalledSeconds(List<DescentSimulation.FoundryResult> met)
        {
            var called = met.Where(f => f.AstroCalledAt >= 0f).Select(f => f.AstroCalledSeconds).ToList();
            return called.Count == 0 ? "-" : $"{F(Percentile(called, .5f), "0.00")} ({F(called.Average(), "0.00")})";
        }

        private static string AstroCsv(List<Row> rows, int gate, int floors)
        {
            var text = new StringBuilder();
            text.AppendLine("option,hero,cohort,seed,completed,gate_reached,gate_cleared,fight_s,health_at_gate,spots,spot_hits,feet_spots,passes,beam_hits,beam_hits_ash,beam_hits_feet,decided,answered,ignored,crossed,reversals,sextant_hits,sextant_feet,doubles,called_at,call_walk,called_s,called_hold_s,called_ticks,beam_taken_share,spot_taken_share,called_taken_share,floor_tides,killer,died_in_fight");
            foreach (Row r in rows)
            {
                var f = At(r, gate);
                string Num(double x, string format = "0.###") => x.ToString(format, CultureInfo.InvariantCulture);
                string Share(float taken) => f != null && f.HeroMaximumAtGate > 0f ? Num(taken / f.HeroMaximumAtGate) : "";
                text.AppendLine(string.Join(",", r.Variant.Replace(',', ';'), HeroName(r.Hero), r.Cohort, r.Floors[0].Seed.ToString(CultureInfo.InvariantCulture),
                    Climbed(r, floors) ? "1" : "0",
                    f != null && f.LevelAtGate >= 0 ? "1" : "0", f != null && Cleared(f) ? "1" : "0",
                    f != null ? Num(f.WardenSeconds, "0.00") : "",
                    f != null && f.HeroMaximumAtGate > 0f ? Num(f.HeroHealthAtGate / f.HeroMaximumAtGate) : "",
                    f?.AstroSpots ?? 0, f?.AstroSpotHits ?? 0, f?.AstroFeetSpots ?? 0, f?.AstroPasses ?? 0, f?.AstroBeamHits ?? 0,
                    f?.AstroBeamHitsInAsh ?? 0, f?.AstroBeamFeetHits ?? 0, f?.AstroDecided ?? 0, f?.AstroAnswered ?? 0, f?.AstroIgnored ?? 0, f?.AstroCrossed ?? 0,
                    f?.AstroReversals ?? 0, f?.AstroSextantHits ?? 0, f?.AstroSextantFeetHits ?? 0, f?.AstroDoubles ?? 0,
                    f != null ? Num(f.AstroCalledAt, "0.00") : "", f != null ? Num(f.AstroCallWalk, "0.00") : "",
                    f != null ? Num(f.AstroCalledSeconds, "0.00") : "", f != null ? Num(f.AstroCalledHoldSeconds, "0.00") : "",
                    f?.AstroCalledTicks ?? 0,
                    f != null ? Share(f.AstroBeamTaken) : "", f != null ? Share(f.AstroSpotTaken) : "", f != null ? Share(f.AstroCalledTaken) : "",
                    f?.AstroFloorTides ?? 0,
                    ((f?.Killer) ?? string.Empty).Replace(',', ';'), f != null && f.DiedAtWarden ? "1" : "0"));
            }
            return text.ToString();
        }
    }
}
