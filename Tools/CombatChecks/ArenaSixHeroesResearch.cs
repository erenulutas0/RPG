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

        // docs/74 section 11 (tasks 37 and 41): the shared weapons' table (version 4) against 23c's goals - the six heroes'
        // eight identities and every hero with each shared weapon. A reading of the table as it is, no calibration.
        // ARENA_TABLE=6 reads the first release's table instead (section 15) and 3 the six heroes', over the identities each carries.
        //   ARENA_SIX_REPORT (2000), ARENA_SIX_FIRST (1, the first seed), ARENA_PARALLEL (9), ARENA_OUT.
        [Test]
        public void TheSharedWeapons()
        {
            var watch = Stopwatch.StartNew();
            ArenaBalanceResearch.Identity[] six = SixIdentities();
            Identities = SharedIdentities();
            try
            {
                int report = Env("ARENA_SIX_REPORT", 2000), first = Env("ARENA_SIX_FIRST", 1);
                int table = Env("ARENA_TABLE", 4);
                ArenaRules rules = table == ArenaRules.FirstReleaseVersion ? ArenaRules.FirstRelease : table == ArenaRules.SixHeroesVersion ? ArenaRules.SixHeroes : ArenaRules.SharedWeapons;
                Identities = Identities.Where(x => rules.Hero(x.Hero).Carries(x.Weapon)).ToArray();
                string md = Report(rules, Play(rules, Seeds(first, report)), $"Table {rules.Version}, seeds {first}-{first + report - 1}");
                md += $"{watch.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture)} s on {Threads} threads.\n";
                string output = Environment.GetEnvironmentVariable("ARENA_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "arena-six");
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, $"arena-table-{rules.Version}-{first}.md"), md);
                TestContext.Progress.WriteLine(md);
            }
            finally
            {
                Identities = six;
            }
        }

        // The 26 identities of the shared weapons' table: the six heroes' eight, then every hero with each shared weapon.
        private static ArenaBalanceResearch.Identity[] SharedIdentities()
        {
            var shared = new List<ArenaBalanceResearch.Identity>(SixIdentities());
            foreach ((string id, string name) in HeroNames)
            {
                shared.Add(new ArenaBalanceResearch.Identity(id, ArenaRules.GravityAnvil, name + " + Anvil"));
                shared.Add(new ArenaBalanceResearch.Identity(id, ArenaRules.EmberMines, name + " + Mines"));
                shared.Add(new ArenaBalanceResearch.Identity(id, ArenaRules.SearingLance, name + " + Lance"));
            }
            return shared.ToArray();
        }

        // A knob of the shared weapons' calibration (docs/73 task 41 e): a hero's damage coefficient, Orr's health
        // coefficient, or a shared weapon's damage coefficient - its value in a table, how to set it, and the identities whose
        // mean against the field it steers (the hero's four, or the weapon's six).
        private sealed class Knob
        {
            public string Name;
            public Func<ArenaRules, int> Get;
            public Func<ArenaRules, int, ArenaRules> Set;
            public Func<ArenaBalanceResearch.Identity, bool> Steers;
        }

        private static bool SteersAll => Environment.GetEnvironmentVariable("ARENA_KNOB_STEER") == "all";

        // A hero's identities a hero's knob steers: its own weapon's (23c's), or all four.
        private static bool HeroSteers(string id, ArenaBalanceResearch.Identity x) =>
            x.Hero == id && (SteersAll || ArenaRules.SharedWeapons.Hero(id).StartingWeaponId == x.Weapon);

        private static Knob HeroDamage(string id, string name) => new Knob
        {
            Name = name + " damage",
            Get = r => r.Hero(id).DamagePermille,
            Set = (r, v) => r.WithHero(r.Hero(id).WithCoefficients(v, r.Hero(id).HealthPermille)),
            Steers = x => HeroSteers(id, x)
        };

        private static Knob HeroHealth(string id, string name) => new Knob
        {
            Name = name + " health",
            Get = r => r.Hero(id).HealthPermille,
            Set = (r, v) => r.WithHero(r.Hero(id).WithCoefficients(r.Hero(id).DamagePermille, v)),
            Steers = x => HeroSteers(id, x)
        };

        private static Knob WeaponDamage(string id, string name) => new Knob
        {
            Name = name,
            Get = r => r.Weapon(id).DamagePermille,
            Set = (r, v) => r.WithWeapon(r.Weapon(id).WithCoefficient(v)),
            Steers = x => x.Weapon == id
        };

        // docs/73 task 41 (e): 23c's calibration over the shared weapons' 26 identities. The knobs: Nix's, Tess's and Sable's
        // damage, Orr's health (his damage set near 0.5 and held, his health from near 0.75: section 10's proposal), and the
        // three shared weapons' damage; the shipped identities keep theirs. A hero's knob steers the hero's own identity, as
        // 23c's did (ARENA_KNOB_STEER=all: the mean of its four identities instead); a weapon's steers its six. The loop on
        // seeds 1-400 (ARENA_SIX_SEARCH, ARENA_SIX_PASSES), the report on 1-2000 (ARENA_SIX_REPORT) and, once, the
        // confirmation on 2001-4000 (ARENA_SIX_CONFIRM=1). ARENA_ORR_DAMAGE and ARENA_ORR_HEALTH move Orr's start (500, 750).
        [Test]
        public void CalibrateTheSharedWeapons()
        {
            var watch = Stopwatch.StartNew();
            ArenaBalanceResearch.Identity[] six = SixIdentities();
            Identities = SharedIdentities();
            try
            {
                // The loop starts where task 37 left the table: 23c's coefficients for Nix, Tess and Sable, the shared weapons
                // at 1.000, and Orr at ARENA_ORR_DAMAGE and ARENA_ORR_HEALTH.
                ArenaRules start = ArenaRules.SharedWeapons;
                foreach (string id in new[] { ArenaRules.Riftblade, ArenaRules.Voltwright, ArenaRules.Beaconkeeper })
                    start = start.WithHero(start.Hero(id).WithCoefficients(ArenaRules.SixHeroes.Hero(id).DamagePermille, ArenaRules.SixHeroes.Hero(id).HealthPermille));
                foreach (string id in new[] { ArenaRules.GravityAnvil, ArenaRules.EmberMines, ArenaRules.SearingLance })
                    start = start.WithWeapon(start.Weapon(id).WithCoefficient(1000));
                start = start.WithHero(start.Hero(ArenaRules.Bastion).WithCoefficients(Env("ARENA_ORR_DAMAGE", 500), Env("ARENA_ORR_HEALTH", 750)));
                Knob[] knobs =
                {
                    HeroDamage(ArenaRules.Riftblade, "Nix"), HeroHealth(ArenaRules.Bastion, "Orr"), HeroDamage(ArenaRules.Voltwright, "Tess"),
                    HeroDamage(ArenaRules.Beaconkeeper, "Sable"), WeaponDamage(ArenaRules.GravityAnvil, "Anvil"),
                    WeaponDamage(ArenaRules.EmberMines, "Mines"), WeaponDamage(ArenaRules.SearingLance, "Lance")
                };
                int search = Env("ARENA_SIX_SEARCH", 400);
                var md = new StringBuilder();
                md.AppendLine($"## The shared weapons' calibration loop (seeds 1-{search})").AppendLine();
                md.AppendLine($"Orr's damage held at {start.Hero(ArenaRules.Bastion).DamagePermille}; a hero's knob steers " +
                              (SteersAll ? "the mean of its four identities." : "its own weapon's identity.")).AppendLine();
                ArenaRules tuned = Calibrate(start, knobs, Seeds(1, search), Env("ARENA_SIX_PASSES", 40), md);
                md.AppendLine();
                md.AppendLine("Calibrated: " + string.Join(", ", knobs.Select(k => $"{k.Name} {k.Get(tuned)}")) + ".").AppendLine();
                int report = Env("ARENA_SIX_REPORT", 2000);
                md.Append(Report(tuned, Play(tuned, Seeds(1, report)), $"Calibrated, seeds 1-{report}"));
                if (Env("ARENA_SIX_CONFIRM", 0) == 1)
                    md.Append(Report(tuned, Play(tuned, Seeds(2001, 2000)), "Confirmation, seeds 2001-4000 (once, at the end)"));
                md.AppendLine($"{watch.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture)} s on {Threads} threads.");
                string output = Environment.GetEnvironmentVariable("ARENA_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "arena-six");
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "arena-shared-calibration.md"), md.ToString());
                TestContext.Progress.WriteLine(md.ToString());
            }
            finally
            {
                Identities = six;
            }
        }

        // docs/80 h4: with the bleed's clock kept as the game keeps it, Nix's damage alone turned until her own weapon's mean
        // is even; every other coefficient stands. ARENA_TABLE 3 (the six heroes' eight identities) or 4 (the 26).
        [Test]
        public void CalibrateTheRiftblade()
        {
            int version = Env("ARENA_TABLE", 3);
            ArenaBalanceResearch.Identity[] six = SixIdentities();
            Identities = version == 3 ? six : SharedIdentities();
            try
            {
                ArenaRules r = version == 3 ? ArenaRules.SixHeroes : ArenaRules.SharedWeapons;
                var md = new StringBuilder($"# Nix under table {version}\n\n");
                if (Env("ARENA_PROPOSAL_ONLY", 0) == 0)
                    r = Calibrate(r, new[] { HeroDamage(ArenaRules.Riftblade, "Nix") }, Seeds(1, Env("ARENA_SIX_SEARCH", 400)), Env("ARENA_SIX_PASSES", 40), md);
                md.AppendLine().AppendLine($"Nix {r.Hero(ArenaRules.Riftblade).DamagePermille}.").AppendLine();
                int report = Env("ARENA_SIX_REPORT", 2000);
                md.Append(Report(r, Play(r, Seeds(1, report)), $"Table {version}, seeds 1-{report}"));
                if (Env("ARENA_SIX_CONFIRM", 0) == 1)
                    md.Append(Report(r, Play(r, Seeds(2001, 2000)), $"Table {version}, confirmation, seeds 2001-4000 (once, at the end)"));
                string output = Environment.GetEnvironmentVariable("ARENA_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "arena-six");
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, $"arena-nix-{version}.md"), md.ToString());
                TestContext.Progress.WriteLine(md.ToString());
            }
            finally
            {
                Identities = six;
            }
        }

        private static readonly string[] SharedIds = { ArenaRules.GravityAnvil, ArenaRules.EmberMines, ArenaRules.SearingLance };

        // docs/74 section 13: a hero's second coefficient, steering the mean of its three shared weapons.
        private static Knob SharedDamage(string id, string name) => new Knob
        {
            Name = name + " shared",
            Get = r => r.Hero(id).DamageWith(false),
            Set = (r, v) => r.WithHero(r.Hero(id).WithSharedCoefficients(v, r.Hero(id).SharedHealthPermille)),
            Steers = x => x.Hero == id && SharedIds.Contains(x.Weapon)
        };

        // docs/73 task 59: the arena's open proposals (docs/74 section 11, "where a goal misses"), each from the shared weapons'
        // table as it stands through the same loop: search 1-400, report 1-2000, and with ARENA_SIX_CONFIRM=1 2001-4000 once.
        // ARENA_PROPOSAL joins the options with '+':
        //   v4      the table as it stands, no loop
        //   base    the table through the loop with no option: what the proposals are read against
        //   six     a second damage coefficient for each hero on the shared weapons (six knobs more)
        //   none    the shared weapons take no hero damage coefficient (1.000 for everyone, skills and burn with it)
        //   whole   the shared weapons take no hero coefficient at all: Orr's health is 1.000 with them too
        //   step    a mine bursts only on a foe that walks onto it armed (off it, then on it)
        //   walk    a mine bursts only under a foe that is walking
        //   nearN   a mine bursts with the foe within N milli-units, not 800
        //   orrN    Orr's damage held at N per mille (his health is a knob in every loop)
        //   nomines the Mines stay out of the arena: 20 identities, the Mines' knob gone
        //   ownbank Retort's bank fills on Orr's own weapon alone (docs/74 section 15): Groundbreak with a shared one cashes none
        // ARENA_PROPOSAL_ONLY=1 skips the loop: the options on v4's own coefficients. ARENA_START ("Nix damage=1037,Lance=1006")
        // starts the loop from these values instead, by the knobs' names, so a long loop can be run in pieces; ARENA_STEP and
        // ARENA_STEP_FLOOR are its first and its smallest step, per mille (150 and 10).
        [Test]
        public void TheOpenProposals()
        {
            var watch = Stopwatch.StartNew();
            string proposal = Environment.GetEnvironmentVariable("ARENA_PROPOSAL") ?? "v4";
            ArenaBalanceResearch.Identity[] six = SixIdentities();
            Identities = SharedIdentities();
            try
            {
                ArenaRules r = ArenaRules.SharedWeapons;
                var knobs = new List<Knob>
                {
                    HeroDamage(ArenaRules.Riftblade, "Nix"), HeroHealth(ArenaRules.Bastion, "Orr"), HeroDamage(ArenaRules.Voltwright, "Tess"),
                    HeroDamage(ArenaRules.Beaconkeeper, "Sable"), WeaponDamage(ArenaRules.GravityAnvil, "Anvil"),
                    WeaponDamage(ArenaRules.EmberMines, "Mines"), WeaponDamage(ArenaRules.SearingLance, "Lance")
                };
                MineBurst burst = MineBurst.Near;
                int near = DuelRules.MineTriggerMilli;
                foreach (string option in proposal.Split('+'))
                {
                    if (option == "six")
                    {
                        foreach ((string id, string name) in HeroNames)
                        {
                            r = r.WithHero(r.Hero(id).WithSharedCoefficients(1000, 0));
                            knobs.Add(SharedDamage(id, name));
                        }
                    }
                    else if (option == "none" || option == "whole")
                    {
                        foreach ((string id, string _) in HeroNames)
                            r = r.WithHero(r.Hero(id).WithSharedCoefficients(1000, option == "whole" ? 1000 : 0));
                    }
                    else if (option == "nomines")
                    {
                        Identities = Identities.Where(x => x.Weapon != ArenaRules.EmberMines).ToArray();
                        knobs.RemoveAll(k => k.Name == "Mines");
                    }
                    else if (option == "ownbank")
                        r = r.WithBankOnOwnWeaponAlone();
                    else if (option == "step")
                        burst = MineBurst.SteppedOnto;
                    else if (option == "walk")
                        burst = MineBurst.Walking;
                    else if (option.StartsWith("near", StringComparison.Ordinal))
                        near = int.Parse(option.Substring(4), CultureInfo.InvariantCulture);
                    else if (option.StartsWith("orr", StringComparison.Ordinal))
                        r = r.WithHero(r.Hero(ArenaRules.Bastion).WithCoefficients(int.Parse(option.Substring(3), CultureInfo.InvariantCulture), r.Hero(ArenaRules.Bastion).HealthPermille));
                    else if (option != "v4" && option != "base")
                        throw new ArgumentException("No such proposal option: " + option);
                }
                if (burst != MineBurst.Near || near != DuelRules.MineTriggerMilli)
                    r = r.WithMines(burst, near);
                foreach (string given in (Environment.GetEnvironmentVariable("ARENA_START") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] pair = given.Split('=');
                    r = knobs.Single(k => k.Name == pair[0].Trim()).Set(r, int.Parse(pair[1], CultureInfo.InvariantCulture));
                }

                var md = new StringBuilder();
                md.AppendLine($"# {proposal}").AppendLine();
                if (proposal != "v4" && Env("ARENA_PROPOSAL_ONLY", 0) == 0)
                    r = Calibrate(r, knobs.ToArray(), Seeds(1, Env("ARENA_SIX_SEARCH", 400)), Env("ARENA_SIX_PASSES", 40), md);
                md.AppendLine().AppendLine("Coefficients: " + string.Join(", ", knobs.Select(k => $"{k.Name} {k.Get(r)}")) + ".").AppendLine();
                int report = Env("ARENA_SIX_REPORT", 2000);
                md.Append(Report(r, Play(r, Seeds(1, report)), $"{proposal}, seeds 1-{report}"));
                if (Env("ARENA_SIX_CONFIRM", 0) == 1)
                    md.Append(Report(r, Play(r, Seeds(2001, 2000)), $"{proposal}, confirmation, seeds 2001-4000 (once, at the end)"));
                md.AppendLine($"{watch.Elapsed.TotalSeconds.ToString("0", CultureInfo.InvariantCulture)} s on {Threads} threads.");
                string output = Environment.GetEnvironmentVariable("ARENA_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "arena-six");
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, $"arena-proposal-{proposal}.md"), md.ToString());
                TestContext.Progress.WriteLine(md.ToString());
            }
            finally
            {
                Identities = six;
            }
        }

        // docs/74 section 13: how many mines each rule sets off, over every build with the Mines against opponents drawn from
        // the whole field, on v4's coefficients. ARENA_MINE_SEEDS (40).
        [Test]
        public void HowOftenAMineBursts()
        {
            var md = new StringBuilder("| Rule | Matches | Laid a match | Burst a match | Burst of the laid |\n|---|---|---|---|---|\n");
            foreach ((string name, MineBurst burst, int near) in new[]
                     {
                         ("near, 800 (v4)", MineBurst.Near, 800), ("near, 400", MineBurst.Near, 400), ("near, 200", MineBurst.Near, 200),
                         ("walking, 800", MineBurst.Walking, 800), ("stepped onto, 800", MineBurst.SteppedOnto, 800), ("stepped onto, 400", MineBurst.SteppedOnto, 400)
                     })
            {
                ArenaRules rules = ArenaRules.SharedWeapons.WithMines(burst, near);
                ArenaFighter[][] field = SharedIdentities().Select(x => ArenaBalanceResearch.Builds(rules, x).Select(b => ArenaResolver.Resolve(b, rules)).ToArray()).ToArray();
                ArenaFighter[] miners = field.SelectMany(f => f).Where(f => f.Weapon.Id == ArenaRules.EmberMines).ToArray();
                int seeds = Env("ARENA_MINE_SEEDS", 40);
                long laid = 0, bursts = 0;
                Parallel.For(0, miners.Length * seeds, new ParallelOptions { MaxDegreeOfParallelism = Threads }, i =>
                {
                    ArenaRandom dice = ArenaRandom.Stream(i, Purpose, 3);
                    ArenaFighter[] foes = field[dice.NextBelow(field.Length)];
                    var log = new DuelLog();
                    DuelCore.BestOfThree(miners[i / seeds], foes[dice.NextBelow(foes.Length)], dice.NextSeed(), log);
                    System.Threading.Interlocked.Add(ref laid, log.Events.Count(e => e.Side == 0 && e.Kind == DuelEventKind.MineLaid));
                    System.Threading.Interlocked.Add(ref bursts, log.Events.Count(e => e.Side == 0 && e.Kind == DuelEventKind.Hit && e.Effect == ArenaEffect.Mines));
                });
                double matches = miners.Length * seeds;
                md.AppendLine(string.Format(CultureInfo.InvariantCulture, "| {0} | {1} | {2:0.0} | {3:0.00} | {4:0.0} % |", name, matches, laid / matches, bursts / matches, 100.0 * bursts / laid));
            }
            TestContext.Progress.WriteLine(md.ToString());
            string output = Environment.GetEnvironmentVariable("ARENA_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "arena-six");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "arena-mine-bursts.md"), md.ToString());
        }

        // The loop over any knobs: each moved toward an even mean of the identities it steers, with Calibrate's damped
        // multiplicative step (at most 15 % a pass, halved each time its identities cross even). Settled when every knob's
        // identities are within a point of even. The pass whose furthest knob lies nearest even is the answer, not the step
        // after it: 1 % of a coefficient moves an identity by five points (docs/74 section 14).
        private static ArenaRules Calibrate(ArenaRules r, Knob[] knobs, int[] seeds, int passes, StringBuilder md)
        {
            var limit = knobs.Select(_ => Env("ARENA_STEP", 150) / 1000.0).ToArray();
            double floor = Env("ARENA_STEP_FLOOR", 10) / 1000.0;
            var side = new int[knobs.Length];
            ArenaRules best = r;
            double nearest = double.MaxValue;
            md.AppendLine("| Pass | " + string.Join(" | ", knobs.Select(k => k.Name)) + " | Knobs' means | Best / worst build |");
            md.AppendLine("|---|" + string.Join("|", knobs.Select(_ => "---")) + "|---|---|");
            for (int pass = 0; pass < passes; pass++)
            {
                Field f = Play(r, seeds);
                double[] means = knobs.Select(k => Enumerable.Range(0, Identities.Length).Where(x => k.Steers(Identities[x])).Average(x => IdentityMean(f, x))).ToArray();
                md.AppendLine($"| {pass} | {string.Join(" | ", knobs.Select(k => k.Get(r)))} | {string.Join(", ", means.Select(P))} | " +
                              $"{P(f.Share.Max())} / {P(f.Share.Min())} |");
                bool settled = true;
                double furthest = means.Max(m => Math.Abs(m - 0.5));
                if (furthest < nearest)
                {
                    nearest = furthest;
                    best = r;
                }
                for (int i = 0; i < knobs.Length; i++)
                {
                    double mean = Math.Min(0.995, Math.Max(0.005, means[i]));
                    if (Math.Abs(mean - 0.5) > 0.01)
                        settled = false;
                    int now = Math.Sign(0.5 - mean);
                    if (side[i] != 0 && now != 0 && now != side[i])
                        limit[i] = Math.Max(floor, limit[i] / 2);
                    side[i] = now;
                    double factor = Math.Min(1 + limit[i], Math.Max(1 - limit[i], Math.Pow((1 - mean) / mean, 0.25)));
                    r = knobs[i].Set(r, Math.Max(100, (int)Math.Round(knobs[i].Get(r) * factor)));
                }
                if (settled)
                    break;
            }
            return best;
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
            double[] means = Enumerable.Range(0, n).Select(x => IdentityMean(f, x)).ToArray();
            double[] middles = f.Lengths.Select(l => l.OrderBy(v => v).ElementAt(l.Count / 2)).ToArray();
            md.AppendLine($"Pairs inside {n * (n - 1) / 2 - outside.Count}; identities inside 45-55 % {means.Count(v => v >= 0.45 && v <= 0.55)} of {n}; " +
                          $"builds over 60 % {f.Share.Count(v => v > 0.6)}, under 40 % {f.Share.Count(v => v < 0.4)} of {f.Share.Length}; " +
                          $"round P50 inside 20-40 s {middles.Count(v => v >= 20 && v <= 40)} of {n}.").AppendLine();
            // The pairs nobody can play out of: one side wins 95 % or more.
            var hard = new List<string>();
            for (int x = 0; x < n; x++)
                for (int y = x + 1; y < n; y++)
                {
                    double share = (f.Pair[x, y] + (1 - f.Pair[y, x])) / 2;
                    if (share <= 0.05 || share >= 0.95)
                        hard.Add($"{Identities[share < 0.5 ? x : y].Name} loses to {Identities[share < 0.5 ? y : x].Name} ({P(Math.Max(share, 1 - share))})");
                }
            md.AppendLine($"Hard counters, 95 % or more: {hard.Count} of {n * (n - 1) / 2}" + (hard.Count > 0 ? ": " + string.Join("; ", hard) : "") + ".").AppendLine();
            // How far apart the heroes stand with one weapon in hand (the weapons more than one identity carries).
            foreach (IGrouping<string, int> g in Enumerable.Range(0, n).GroupBy(x => Identities[x].Weapon).Where(g => g.Count() > 1))
            {
                int[] byMean = g.OrderBy(x => means[x]).ToArray();
                md.AppendLine($"- {rules.Weapon(g.Key).Name}: {P(means[byMean[0]])} ({Identities[byMean[0]].Name}) to {P(means[byMean[^1]])} ({Identities[byMean[^1]].Name}), " +
                              $"{((means[byMean[^1]] - means[byMean[0]]) * 100).ToString("0.0", CultureInfo.InvariantCulture)} points apart");
            }
            md.AppendLine();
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
