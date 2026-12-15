using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Cryptforge.Arena;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/74 task 23c: the six heroes' balance, with docs/55 10.4's calibration loop. The four new heroes' damage
    // coefficients are the knobs; the shipped identities keep theirs (the Staff 1.023, the Daggers 0.784, Ilya 0.859), so
    // the shipped table's balance is the reference the new heroes are tuned against.
    //   Calibrate   the loop on seeds 1-400 (ARENA_SIX_SEARCH), then the report on 1-2000 (ARENA_SIX_REPORT) and, once,
    //               the confirmation on 2001-4000 (ARENA_SIX_CONFIRM=1): the 8 x 8 identity matrix, every build against the
    //               field, the line types, the rounds' length, and the Conductive stand-in at 0 against its 250.
    // The goals (docs/55 10.4): every pair of identities within 45-55 %, no build above 60 %, no line type a must-pick, rounds
    // of 20-40 s. Where one is not met, the report says by how much; the loop does not turn further.
    [Explicit("docs/74 task 23c: the six heroes' balance; run it by name.")]
    public sealed class ArenaSixHeroesResearch
    {
        // The identities read: the six heroes' eight, or with task 37 the shared weapons' eighteen beside them (TheSharedWeapons
        // sets it for its run; the research runs alone, never in parallel with itself).
        private static ArenaBalanceResearch.Identity[] Identities = SixIdentities();

        private static ArenaBalanceResearch.Identity[] SixIdentities() => new[]
        {
            new ArenaBalanceResearch.Identity(ArenaRules.Vanguard, ArenaRules.Sword, "Vanguard + Sword"),
            new ArenaBalanceResearch.Identity(ArenaRules.Vanguard, ArenaRules.Staff, "Vanguard + Staff"),
            new ArenaBalanceResearch.Identity(ArenaRules.Vanguard, ArenaRules.Daggers, "Vanguard + Daggers"),
            new ArenaBalanceResearch.Identity(ArenaRules.Ilya, ArenaRules.Staff, "Ilya + Staff"),
            new ArenaBalanceResearch.Identity(ArenaRules.Riftblade, ArenaRules.Daggers, "Nix + Daggers"),
            new ArenaBalanceResearch.Identity(ArenaRules.Bastion, ArenaRules.CinderSaw, "Orr + Cinder Saw"),
            new ArenaBalanceResearch.Identity(ArenaRules.Voltwright, ArenaRules.MagmaMortar, "Tess + Magma Mortar"),
            new ArenaBalanceResearch.Identity(ArenaRules.Beaconkeeper, ArenaRules.ForgeBow, "Sable + Forge Bow")
        };

        private static readonly (string Id, string Name)[] HeroNames =
        {
            (ArenaRules.Vanguard, "Vanguard"), (ArenaRules.Ilya, "Ilya"), (ArenaRules.Riftblade, "Nix"), (ArenaRules.Bastion, "Orr"),
            (ArenaRules.Voltwright, "Tess"), (ArenaRules.Beaconkeeper, "Sable")
        };

        // docs/74 section 11 (task 37): the shared weapons' table (version 4) against 23c's goals - the six heroes' eight
        // identities and every hero with each shared weapon. A reading at today's coefficients, no calibration.
        //   ARENA_SIX_REPORT (2000), ARENA_PARALLEL (9), ARENA_OUT.
        [Test]
        public void TheSharedWeapons()
        {
            var watch = Stopwatch.StartNew();
            ArenaBalanceResearch.Identity[] six = SixIdentities();
            var shared = new List<ArenaBalanceResearch.Identity>(six);
            foreach ((string id, string name) in HeroNames)
            {
                shared.Add(new ArenaBalanceResearch.Identity(id, ArenaRules.GravityAnvil, name + " + Anvil"));
                shared.Add(new ArenaBalanceResearch.Identity(id, ArenaRules.EmberMines, name + " + Mines"));
                shared.Add(new ArenaBalanceResearch.Identity(id, ArenaRules.SearingLance, name + " + Lance"));
            }
            Identities = shared.ToArray();
            try
            {
                int report = Env("ARENA_SIX_REPORT", 2000);
                ArenaRules rules = ArenaRules.SharedWeapons;
                string md = Report(rules, Play(rules, Seeds(1, report)), $"The shared weapons' table (version {rules.Version}), seeds 1-{report}");
                md += $"{watch.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture)} s on {Threads} threads.\n";
                string output = Environment.GetEnvironmentVariable("ARENA_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "arena-six");
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "arena-shared-weapons.md"), md);
                TestContext.Progress.WriteLine(md);
            }
            finally
            {
                Identities = six;
            }
        }

        private static readonly string[] Knobs = { ArenaRules.Riftblade, ArenaRules.Bastion, ArenaRules.Voltwright, ArenaRules.Beaconkeeper };

        private const int Purpose = 7401;

        private static int Env(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

        private static int Threads => Env("ARENA_PARALLEL", 9);

        private static string P(double share) => (share * 100).ToString("0.0", CultureInfo.InvariantCulture) + " %";

        private static double Score(int winner) => winner == 0 ? 1 : winner == -1 ? 0.5 : 0;

        private static int[] Seeds(int first, int count) => Enumerable.Range(first, count).ToArray();

        private sealed class Field
        {
            public ArenaBuild[] Builds;
            public double[] Share;
            public double[,] Pair;
            public int[,] PairCount;
            public List<double>[] Lengths;
        }

        // Every ranked build of every identity against opponents drawn per seed (an identity evenly, then one of its builds):
        // each build's share, the identity-by-identity shares and the rounds' lengths by identity.
        private static Field Play(ArenaRules rules, int[] seeds)
        {
            List<ArenaBuild>[] byIdentity = Identities.Select(x => ArenaBalanceResearch.Builds(rules, x)).ToArray();
            ArenaFighter[][] fighters = byIdentity.Select(list => list.Select(b => ArenaResolver.Resolve(b, rules)).ToArray()).ToArray();
            var all = new List<(int identity, ArenaBuild build, ArenaFighter fighter)>();
            for (int i = 0; i < byIdentity.Length; i++)
                for (int j = 0; j < byIdentity[i].Count; j++)
                    all.Add((i, byIdentity[i][j], fighters[i][j]));
            int n = Identities.Length;
            var shares = new double[all.Count];
            var pairWins = new double[all.Count, n];
            var pairCounts = new int[all.Count, n];
            var lengths = new List<double>[all.Count];
            Parallel.For(0, all.Count, new ParallelOptions { MaxDegreeOfParallelism = Threads }, k =>
            {
                double score = 0;
                var mine = new List<double>(seeds.Length * 2);
                foreach (int s in seeds)
                {
                    int seed = ArenaRandom.Stream(s, Purpose + 1, k).NextSeed();
                    ArenaRandom dice = ArenaRandom.Stream(seed, Purpose, 2);
                    int foeIdentity = dice.NextBelow(n);
                    ArenaFighter foe = fighters[foeIdentity][dice.NextBelow(fighters[foeIdentity].Length)];
                    DuelMatch m = DuelCore.BestOfThree(all[k].fighter, foe, seed);
                    double sc = Score(m.Winner);
                    score += sc;
                    pairWins[k, foeIdentity] += sc;
                    pairCounts[k, foeIdentity]++;
                    foreach (DuelRoundResult r in m.Rounds)
                        mine.Add(r.Ticks / (double)DuelRules.TicksPerSecond);
                }
                shares[k] = score / seeds.Length;
                lengths[k] = mine;
            });
            var pair = new double[n, n];
            var pairCount = new int[n, n];
            var byLength = Enumerable.Range(0, n).Select(_ => new List<double>()).ToArray();
            for (int k = 0; k < all.Count; k++)
            {
                for (int y = 0; y < n; y++)
                {
                    pair[all[k].identity, y] += pairWins[k, y];
                    pairCount[all[k].identity, y] += pairCounts[k, y];
                }
                byLength[all[k].identity].AddRange(lengths[k]);
            }
            for (int x = 0; x < n; x++)
                for (int y = 0; y < n; y++)
                    pair[x, y] = pairCount[x, y] > 0 ? pair[x, y] / pairCount[x, y] : 0.5;
            return new Field
            {
                Builds = all.Select(a => a.build).ToArray(),
                Share = shares,
                Pair = pair,
                PairCount = pairCount,
                Lengths = byLength
            };
        }

        private static double IdentityMean(Field f, int x) =>
            Enumerable.Range(0, f.Builds.Length).Where(k => Is(f.Builds[k], Identities[x])).Average(k => f.Share[k]);

        private static bool Is(ArenaBuild b, ArenaBalanceResearch.Identity x) => b.HeroId == x.Hero && b.WeaponId == x.Weapon;

        // The loop: each knob's hero moved toward an even mean against the field, as ArenaBalanceResearch.Calibrate steps
        // (0.6 of the measured gap at about 0.4 point a per mille), the shipped identities left as they are.
        private static ArenaRules Calibrate(ArenaRules r, int[] seeds, int passes, StringBuilder md)
        {
            // Each knob's largest step this pass, halved whenever its identity crosses even (the new heroes counter each
            // other, so moving one moves the others).
            var limit = Knobs.ToDictionary(k => k, _ => 0.15);
            var side = Knobs.ToDictionary(k => k, _ => 0);
            md.AppendLine("| Pass | " + string.Join(" | ", Knobs.Select(k => r.Hero(k).Name)) + " | Identities' means | Best / worst build |");
            md.AppendLine("|---|" + string.Join("|", Knobs.Select(_ => "---")) + "|---|---|");
            for (int pass = 0; pass < passes; pass++)
            {
                Field f = Play(r, seeds);
                double[] means = Enumerable.Range(0, Identities.Length).Select(x => IdentityMean(f, x)).ToArray();
                md.AppendLine($"| {pass} | {string.Join(" | ", Knobs.Select(k => r.Hero(k).DamagePermille))} | " +
                              $"{string.Join(", ", means.Select(P))} | {P(f.Share.Max())} / {P(f.Share.Min())} |");
                // Far from even (the new heroes start at 8-95 %), ArenaBalanceResearch's additive step (0.4 point a per mille)
                // crawls: a damped multiplicative step instead, the odds' ratio to even to the quarter power, at most 15 % a
                // pass. Settled when every knob's identity is within a point of even.
                bool settled = true;
                foreach (string knob in Knobs)
                {
                    int x = Array.FindIndex(Identities, i => i.Hero == knob);
                    double mean = Math.Min(0.995, Math.Max(0.005, means[x]));
                    if (Math.Abs(mean - 0.5) > 0.01)
                        settled = false;
                    int now = Math.Sign(0.5 - mean);
                    if (side[knob] != 0 && now != 0 && now != side[knob])
                        limit[knob] = Math.Max(0.01, limit[knob] / 2);
                    side[knob] = now;
                    double factor = Math.Min(1 + limit[knob], Math.Max(1 - limit[knob], Math.Pow((1 - mean) / mean, 0.25)));
                    ArenaHero hero = r.Hero(knob);
                    r = r.WithHero(hero.WithCoefficients(Math.Max(100, (int)Math.Round(hero.DamagePermille * factor)), hero.HealthPermille));
                }
                if (settled)
                    break;
            }
            return r;
        }

        private static string Report(ArenaRules rules, Field f, string title)
        {
            var md = new StringBuilder();
            int n = Identities.Length;
            md.AppendLine("### " + title).AppendLine();
            md.AppendLine("| A \\ B | " + string.Join(" | ", Identities.Select(i => i.Name)) + " | A against the field | Round P50 / P90 s |");
            md.AppendLine("|---|" + string.Join("|", Identities.Select(_ => "---")) + "|---|---|");
            for (int x = 0; x < n; x++)
            {
                List<double> lengths = f.Lengths[x].OrderBy(v => v).ToList();
                double p50 = lengths[lengths.Count / 2], p90 = lengths[(int)(lengths.Count * 0.9)];
                md.AppendLine($"| {Identities[x].Name} | {string.Join(" | ", Enumerable.Range(0, n).Select(y => P(f.Pair[x, y])))} | " +
                              $"{P(IdentityMean(f, x))} | {p50.ToString("0.0", CultureInfo.InvariantCulture)} / {p90.ToString("0.0", CultureInfo.InvariantCulture)} |");
            }
            md.AppendLine();
            // Every pair outside 45-55 % (the mirror is 50 % by symmetry).
            var outside = new List<string>();
            for (int x = 0; x < n; x++)
                for (int y = x + 1; y < n; y++)
                {
                    double share = (f.Pair[x, y] + (1 - f.Pair[y, x])) / 2;
                    if (share < 0.45 || share > 0.55)
                        outside.Add($"{Identities[x].Name} v {Identities[y].Name} {P(share)}");
                }
            md.AppendLine($"Pairs outside 45-55 % (A's share, both directions averaged): **{outside.Count} of {n * (n - 1) / 2}**" +
                          (outside.Count > 0 ? ": " + string.Join("; ", outside) : "") + ".").AppendLine();
            int best = Array.IndexOf(f.Share, f.Share.Max());
            md.AppendLine($"Best build {P(f.Share[best])} ({Describe(f.Builds[best], rules)}); worst {P(f.Share.Min())}; the bar is 60 %.").AppendLine();
            md.AppendLine("| Line type | Builds carrying it | Their mean | Without it (where it could be) | Their mean | Gap |");
            md.AppendLine("|---|---|---|---|---|---|");
            for (int i = 0; i < ArenaGearTable.StatCount; i++)
            {
                var stat = (ArenaStat)i;
                if (rules.RankedLineValue(stat) == 0)
                    continue;
                int[] with = Enumerable.Range(0, f.Builds.Length).Where(k => f.Builds[k].LineTypes.Contains(stat)).ToArray();
                int[] without = Enumerable.Range(0, f.Builds.Length)
                    .Where(k => !f.Builds[k].LineTypes.Contains(stat) && rules.InRankedPool(stat, rules.Hero(f.Builds[k].HeroId))).ToArray();
                if (with.Length == 0 || without.Length == 0)
                    continue;
                double a = with.Average(k => f.Share[k]), b = without.Average(k => f.Share[k]);
                md.AppendLine($"| {ArenaGearTable.Id(stat)} | {with.Length} | {P(a)} | {without.Length} | {P(b)} | {((a - b) * 100).ToString("+0.0;-0.0", CultureInfo.InvariantCulture)} |");
            }
            md.AppendLine();
            return md.ToString();
        }

        private static string Describe(ArenaBuild build, ArenaRules rules) =>
            $"{rules.Hero(build.HeroId).Name} + {rules.Weapon(build.WeaponId).Name}, {string.Join("/", build.LineTypes.Select(ArenaGearTable.Id))}, " +
            ArenaSnapshots.PolicyId(build.Policy);

        [Test]
        public void Calibrate()
        {
            var watch = Stopwatch.StartNew();
            ArenaRules start = ArenaRules.SixHeroes;
            var md = new StringBuilder();
            md.AppendLine("## The calibration loop (seeds 1-" + Env("ARENA_SIX_SEARCH", 400) + ")").AppendLine();
            ArenaRules tuned = Calibrate(start, Seeds(1, Env("ARENA_SIX_SEARCH", 400)), Env("ARENA_SIX_PASSES", 40), md);
            md.AppendLine();
            md.AppendLine("Calibrated coefficients: " + string.Join(", ", Knobs.Select(k => $"{tuned.Hero(k).Name} {tuned.Hero(k).DamagePermille}")) + ".").AppendLine();
            int report = Env("ARENA_SIX_REPORT", 2000);
            md.Append(Report(tuned, Play(tuned, Seeds(1, report)), $"Calibrated, seeds 1-{report}"));
            md.Append(Report(start, Play(start, Seeds(1, report)), $"Before calibration (every new hero at 1.000), seeds 1-{report}"));
            ArenaRules noArc = tuned.WithArcPermille(0);
            Field arcless = Play(noArc, Seeds(1, report));
            int tess = Array.FindIndex(Identities, i => i.Hero == ArenaRules.Voltwright);
            md.AppendLine($"The Conductive stand-in at 0 (no arc): Tess + Magma Mortar against the field {P(IdentityMean(arcless, tess))}, " +
                          $"against {P(IdentityMean(Play(tuned, Seeds(1, report)), tess))} with the arc at {tuned.ArcPermille} per mille.").AppendLine();
            if (Env("ARENA_SIX_CONFIRM", 0) == 1)
                md.Append(Report(tuned, Play(tuned, Seeds(2001, 2000)), "Confirmation, seeds 2001-4000 (once, at the end)"));
            md.AppendLine($"{watch.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture)} s on {Threads} threads.");
            string output = Environment.GetEnvironmentVariable("ARENA_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "arena-six");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "arena-six-heroes.md"), md.ToString());
            TestContext.Progress.WriteLine(md.ToString());
        }
    }
}
