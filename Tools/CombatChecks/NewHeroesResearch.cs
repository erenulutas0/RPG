using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/69's three new heroes in the foundry simulation (2026-12-06): the Bastion Orr Bramm (the Cinder Saw), the
    // Voltwright Tess Coil (the Magma Mortar) and the Beaconkeeper Sable Quill (the Forge Bow), each as designed and with
    // its research levers (DescentSimulation.NewHeroKit), beside the Vanguard, Ilya and the Riftblade on the same seeds,
    // every cohort, frame-perfect and with a human's hands, down the whole climb (four floors: the Forge Warden, the Glass
    // Regent, Rootmother Myrr, the finale). Every hero is also played by the careful pilot less its skill 1
    // (careful-no-ability), its R_skill's denominator. Research: no batch, gate or cohort report plays the new heroes.
    // docs/56: exploration seeds only (1-2000); no confirmation block is read. Explicit, so a plain `dotnet test` skips it:
    //
    //   dotnet test Tools/CombatChecks -c Release --filter "FullyQualifiedName~NewHeroesResearch"
    //
    // Environment, all optional: FOUNDRY_SEEDS (200), FOUNDRY_FIRST_SEED (1), FOUNDRY_PARALLEL (the processors), FOUNDRY_OUT
    // (the repository's TestResults), FOUNDRY_FLOORS (4), HEROES_REALISM (frame-perfect,typical), HEROES_COHORTS (every
    // cohort), HEROES_LIST (semicolon separated heroes in the words below; Heroes by default), HEROES_ROSTER:
    // - "today" (the default): the roster development/nix.txt puts on the phone - the Vanguard, Ilya and the Riftblade, so
    //   the Sword, the Staff and the Daggers are signatures - and a new hero joins it alone, so its own weapon is a
    //   signature too and its cards draw from the other two new weapons (the Vanguard's, Ilya's and Nix's rows draw from
    //   the Mortar, the Bow and the Saw, as RiftbladeResearch's do);
    // - "six": all six heroes on the roster - every weapon a hero's signature, the shared pool empty: each hero carries its
    //   own weapon alone for the whole run (docs/69 section 6, flagged).
    // Writes newheroes.md, a row a cell in newheroes.csv and a row a run in newheroes-runs.csv (HEROES_TAG prefixes the three
    // names).
    //
    // A hero's words: "vanguard", "ilya", "nix", "bastion", "tess" or "sable", then any of: "+bare" adds careful-no-ability;
    // "only careful" plays the careful cohort alone; "daggersboss S" (the Daggers' landings on a gate boss scaled,
    // FoundryLevers.DaggersWardenDamage), "daggersreach R" (FoundryLevers.DaggersReach) and for Nix "closein"
    // (RiftbladeKit.HoldsWhileReady) - docs/70 section 15; "noactive" (no skill 1: the hero itself less its active, for every
    // cohort); "health N"; and for the new heroes "walk F", "armor A", "every" (the passive on every weapon), "nopassive",
    // "retort T S" (threshold, share), "hold H" (the Bastion's hold share; "kite": no hold; "holdboss": it holds at the
    // gate boss too), "boss S" (what a gate boss takes of the passive's extra and the flare's mark; "kindleboss S" and
    // "markboss S" each alone, and "volleyboss S", "scatterboss S", "skillboss S" of Sable's skills 2, 3 or both - docs/70
    // section 17), "guard A SECONDS COOLDOWN", "arcs JUMPS REACH SHARE", "overclock SPEED SECONDS COOLDOWN", "kindle STACKS SHARE", "nearest" (the Bow aims at the
    // nearest; "heaviest": at the heaviest of any kind), "flare SHARE COOLDOWN", and "s2", "s3" (skill 2, 3 played from the
    // run's start as if forged: the Bastion's and the Beaconkeeper's as built, through FoundryLevers.Skills and SkillTwoOff -
    // docs/69 section 12 - the Riftblade's, Quicksilver Flurry and Mirror Riposte, the same way since docs/46 section 9, and
    // the Voltwright's, the Barrage and Coil Anchor, since docs/69 section 14). For Tess (docs/69 sections 13 and 14):
    // "anchor3" (Coil Anchor in skill 3's slot, as "s3"), "barrage" (the Barrage in skill 2's, as "s2"), then for it "shells N
    // DAMAGE COOLDOWN" (through FoundryLevers.TuneSkill), "spread" (each next shell on the densest point of the enemies none
    // has struck), "shellarcs" (its shells arc as the Mortar's), "crowd N" (the timing pilot's crowd at the densest point),
    // "shellboss S" (a gate boss's share of a shell) - FoundryLevers' Barrage levers; and "groundout" (docs/69 5.8's failed
    // Ground Out in skill 3's slot, the research skill left on the kit).
    [Explicit("docs/69's new heroes' research: run it by name.")]
    public sealed class NewHeroesResearch
    {
        public const string Heroes = "vanguard +bare;ilya +bare;nix +bare;bastion +bare;tess +bare;sable +bare";

        public static readonly AutopilotCohort Bare =
            new AutopilotCohort("careful-no-ability", AutopilotCohort.Careful.Habits & ~AutopilotCohort.Habit.UsesTheAbility);

        private const float Frame = 1f / 60f;
        private static readonly string[] GateBosses = { "the Forge Warden", "the Glass Regent", "Rootmother Myrr" };
        private static readonly string[] Elites = { "Grunt Captain", "Mirror Sentry", "Cinder Bloom" };
        private static readonly string[] NewHeroIds = { BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };

        [Test]
        public void TheNewHeroesOverASeedBatch()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int count = Setting("FOUNDRY_SEEDS", 200);
            int first = Setting("FOUNDRY_FIRST_SEED", 1);
            int parallel = Setting("FOUNDRY_PARALLEL", Environment.ProcessorCount);
            int floors = Setting("FOUNDRY_FLOORS", 4);
            int[] seeds = FoundryBatch.Seeds(first, count);
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(RepositoryRoot(), "TestResults");
            Directory.CreateDirectory(output);
            string tag = Environment.GetEnvironmentVariable("HEROES_TAG") ?? string.Empty;
            string[] pilots = List("HEROES_REALISM", "frame-perfect,typical", ',');
            string[] cohortNames = List("HEROES_COHORTS", string.Join(",", AutopilotCohort.Cohorts.Select(c => c.Name)), ',');
            AutopilotCohort[] cohorts = AutopilotCohort.Cohorts.Where(c => cohortNames.Contains(c.Name)).ToArray();
            HeroSpec[] heroes = List("HEROES_LIST", Heroes, ';').Select(HeroSpec.Parse).ToArray();
            string roster = Environment.GetEnvironmentVariable("HEROES_ROSTER") ?? "today";
            if (roster != "today" && roster != "six" && roster != "shipped")
                throw new ArgumentException("HEROES_ROSTER is today, six or shipped: " + roster);
            // docs/70's new shared weapons in the pool (HEROES_POOL): "default" (FoundryLevers.SharedWeapons' own - in with all
            // three new heroes on the roster), "new" (in on any roster) or "none" (out: docs/69's empty six-hero pool, run for
            // run); POOL_TUNE retunes them (PoolTune).
            string pool = Environment.GetEnvironmentVariable("HEROES_POOL") ?? "default";
            SharedWeaponsJoin shared = pool == "new" ? SharedWeaponsJoin.Always
                : pool == "none" ? SharedWeaponsJoin.Never
                : pool == "default" ? SharedWeaponsJoin.WithTheNewHeroes
                : throw new ArgumentException("HEROES_POOL is default, new or none: " + pool);
            PoolTune tune = PoolTune.Parse(Environment.GetEnvironmentVariable("POOL_TUNE"));
            // HEROES_EVO=1: the shared weapons' research evolutions (FoundryLevers.RosterEvolutions: docs/63 section 16's for
            // the Mortar, the Bow and the Saw, docs/70 section 2's for the new three).
            bool evolutions = Environment.GetEnvironmentVariable("HEROES_EVO") == "1";
            // GATE_SHARES (docs/70 section 7's proposal): the gate bosses' shares, docs/63 section 17's cost-neutral way -
            // "f1=S[:blow][:weapon];f2=...;f3=..." as WeaponRosterResearch reads them (the blow and the boss's own weapon scaled by
            // the measured share over the new one); the runs then climb through GloamChain, which reads them.
            string gates = Environment.GetEnvironmentVariable("GATE_SHARES") ?? string.Empty;
            Action<DescentSimulation.FoundryLevers> gateShares = GateShares(gates);

            var cells = new List<Cell>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            string head = $"Seeds {seeds[0]}-{seeds[seeds.Length - 1]} a hero, {floors} floor(s), pilots {string.Join(", ", pilots)}, " +
                          $"cohorts {string.Join(", ", cohorts.Select(c => c.Name))}, roster `{roster}`, pool `{pool}`" +
                          (tune.Words.Length > 0 ? $", tuned `{tune.Words}`" : string.Empty) +
                          (evolutions ? ", the shared weapons' research evolutions" : string.Empty) +
                          (gates.Length > 0 ? $", gate shares `{gates}`" : string.Empty);
            foreach (string pilot in pilots)
            {
                PilotRealism realism = pilot == "frame-perfect" ? null : PilotRealism.Named(pilot);
                foreach (HeroSpec spec in heroes)
                    foreach (AutopilotCohort cohort in spec.CohortsOf(cohorts))
                    {
                        DescentSimulation.FoundryLevers levers = FoundryBatch.Shipped().Copy("newheroes: " + spec.Name);
                        OnRoster(levers, roster, spec.HeroId);
                        levers.SharedWeapons = shared;
                        tune.Apply(levers);
                        levers.RosterEvolutions = evolutions;
                        spec.Levers?.Invoke(levers);
                        levers.Cohort = cohort;
                        levers.Realism = realism;
                        levers.Floors = floors;
                        DescentSimulation.FoundryResult[] runs;
                        if (gateShares == null)
                            runs = FoundryBatch.Run(spec.Build(), levers, seeds, parallel).Runs;
                        else
                        {
                            gateShares(levers);
                            DescentSimulation.FoundryHero hero = spec.Build();
                            runs = new DescentSimulation.FoundryResult[seeds.Length];
                            System.Threading.Tasks.Parallel.For(0, seeds.Length,
                                new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, parallel) },
                                i => runs[i] = DescentSimulation.RunFoundry(hero, seeds[i], levers, DescentSimulation.GloamChain(levers)));
                        }
                        cells.Add(new Cell { Pilot = pilot, Spec = spec, Cohort = cohort, Runs = runs });
                    }
                TestContext.Progress.WriteLine($"{pilot}: {heroes.Length} heroes in {watch.Elapsed.TotalMinutes:0.0} min");
                Write(output, tag, head, watch, pilots, cohorts, heroes, cells, floors);
            }
            Write(output, tag, head, watch, pilots, cohorts, heroes, cells, floors);
            Assert.That(cells.All(c => c.Runs.Length == seeds.Length), "every seed ran");
        }

        // The roster a run plays (HEROES_ROSTER): today's with the Riftblade and a new hero joining it alone, all six, or the one
        // a release build plays (the Vanguard and Ilya, the Daggers shared; docs/70 section 6) with a new hero joining it alone.
        internal static void OnRoster(DescentSimulation.FoundryLevers levers, string roster, string heroId)
        {
            levers.RiftbladeOnRoster = roster != "shipped";
            if (roster == "six")
                levers.NewHeroesOnRoster = NewHeroIds;
            else if (NewHeroIds.Contains(heroId))
                levers.NewHeroesOnRoster = new[] { heroId };
        }

        private static void Write(string output, string tag, string head, System.Diagnostics.Stopwatch watch, string[] pilots,
            AutopilotCohort[] cohorts, HeroSpec[] heroes, List<Cell> cells, int floors)
        {
            var md = new StringBuilder();
            md.AppendLine("# docs/69's new heroes in the foundry simulation").AppendLine();
            md.AppendLine($"{head} ({DateTime.Now:yyyy-MM-dd HH:mm}, {watch.Elapsed.TotalMinutes:0} min). Research only: nothing of the game changes.").AppendLine();
            md.AppendLine("| Hero | Words | Cohorts |");
            md.AppendLine("|---|---|---|");
            foreach (HeroSpec spec in heroes)
                md.AppendLine($"| {spec.Name} | {spec.Words} | {string.Join(", ", spec.CohortsOf(cohorts).Select(c => c.Name))} |");
            md.AppendLine();
            foreach (string pilot in pilots)
            {
                List<Cell> mine = cells.Where(c => c.Pilot == pilot).ToList();
                if (mine.Count == 0)
                    continue;
                md.AppendLine($"## {pilot}").AppendLine();
                md.Append(Clears(mine, heroes, cohorts, floors));
                md.Append(Bosses(mine, heroes, cohorts));
                md.Append(Skill(mine, heroes));
                md.Append(EliteKills(mine, heroes, cohorts));
                md.Append(Deaths(mine, heroes, cohorts, floors));
                md.Append(Jobs(mine, heroes));
                md.Append(Kits(mine, heroes, cohorts));
                md.Append(Barrages(mine, heroes, cohorts));
                md.Append(Loadouts(mine, heroes));
                md.Append(Held(mine, heroes, cohorts));
                md.Append(SharedAtWork(mine, heroes, cohorts));
                md.Append(Times(mine, heroes, cohorts));
            }
            File.WriteAllText(Path.Combine(output, tag + "newheroes.md"), md.ToString());
            File.WriteAllText(Path.Combine(output, tag + "newheroes.csv"), CellCsv(cells));
            File.WriteAllText(Path.Combine(output, tag + "newheroes-runs.csv"), RunCsv(cells));
        }

        // ---------------------------------------------------------------------------------------------------------
        // Heroes and cells
        // ---------------------------------------------------------------------------------------------------------

        private sealed class HeroSpec
        {
            public string Words;
            public string Name;
            public string HeroId;
            public Func<DescentSimulation.FoundryHero> Build;
            public bool Bare;
            public bool OnlyCareful;
            public Action<DescentSimulation.FoundryLevers> Levers;

            public IEnumerable<AutopilotCohort> CohortsOf(AutopilotCohort[] cohorts)
            {
                foreach (AutopilotCohort cohort in cohorts)
                    if (!OnlyCareful || cohort == AutopilotCohort.Careful)
                        yield return cohort;
                if (Bare && cohorts.Contains(AutopilotCohort.Careful))
                    yield return NewHeroesResearch.Bare;
            }

            public static HeroSpec Parse(string words)
            {
                string[] w = words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var spec = new HeroSpec { Words = string.Join(" ", w) };
                var sets = new List<Action<DescentSimulation.FoundryHero>>();
                var names = new List<string>();
                string hero = w.Length > 0 ? w[0] : string.Empty;
                bool skillTwo = false, skillThree = false;
                for (int i = 1; i < w.Length; i++)
                {
                    switch (w[i])
                    {
                        case "+bare":
                            spec.Bare = true;
                            break;
                        case "only":
                            if (i + 1 < w.Length && w[i + 1] == "careful")
                                i++;
                            spec.OnlyCareful = true;
                            break;
                        case "daggersboss":
                        {
                            // FoundryLevers.DaggersWardenDamage: the Daggers' landings on a gate boss scaled - with all six on
                            // the roster the Daggers are Nix's alone (docs/70 section 15).
                            float scale = Float(w[++i]);
                            spec.Levers += l => l.DaggersWardenDamage = scale;
                            names.Add("Daggers on a gate boss x" + N(scale, "0.0#"));
                            break;
                        }
                        case "daggersreach":
                        {
                            // FoundryLevers.DaggersReach: the Daggers' reach (1.8 as built).
                            float reach = Float(w[++i]);
                            spec.Levers += l => l.DaggersReach = reach;
                            names.Add("Daggers' reach " + N(reach, "0.0#"));
                            break;
                        }
                        case "closein":
                            // RiftbladeKit.HoldsWhileReady: Nix holds at a gate boss's feet whenever its dash is ready.
                            sets.Add(h => h.Rift.HoldsWhileReady = true);
                            names.Add("closes in while the dash is ready");
                            break;
                        case "noactive":
                            sets.Add(h =>
                            {
                                h.Ability = null;
                                if (h.Rift != null)
                                    h.Rift.Active = DescentSimulation.RiftActive.None;
                            });
                            names.Add("no skill 1");
                            break;
                        case "health":
                        {
                            float health = Float(w[++i]);
                            sets.Add(h => h.MaximumHealth = health);
                            names.Add("health " + N(health, "0"));
                            break;
                        }
                        case "walk":
                        {
                            float walk = Float(w[++i]);
                            sets.Add(h => h.Kit.WalkFactor = walk);
                            names.Add("walk " + N(walk, "0.0#"));
                            break;
                        }
                        case "armor":
                        {
                            float armour = Float(w[++i]);
                            sets.Add(h => h.Kit.Armor = armour);
                            names.Add("armour " + N(armour, "0"));
                            break;
                        }
                        case "every":
                            sets.Add(h => h.Kit.PassiveOnEveryWeapon = true);
                            names.Add("passive on every weapon");
                            break;
                        case "nopassive":
                            sets.Add(h => h.Kit.PassiveOff = true);
                            names.Add("no passive");
                            break;
                        case "retort":
                        {
                            float threshold = Float(w[++i]), share = Float(w[++i]);
                            sets.Add(h =>
                            {
                                h.Kit.RetortThreshold = threshold;
                                h.Kit.RetortShare = share;
                            });
                            names.Add($"retort {N(threshold, "0.#")} x{N(share, "0.#")}");
                            break;
                        }
                        case "hold":
                        {
                            float share = Float(w[++i]);
                            sets.Add(h =>
                            {
                                h.Kit.HoldsGround = true;
                                h.Kit.HoldShare = share;
                            });
                            names.Add("holds above " + N(share, "0.0#"));
                            break;
                        }
                        case "kite":
                            sets.Add(h => h.Kit.HoldsGround = false);
                            names.Add("kites");
                            break;
                        case "holdboss":
                            sets.Add(h => h.Kit.HoldsAtTheGateBoss = true);
                            names.Add("holds at the gate boss too");
                            break;
                        case "boss":
                        {
                            float share = Float(w[++i]);
                            sets.Add(h =>
                            {
                                h.Kit.BossShare = share;
                                h.Kit.MarkBossShare = share;
                            });
                            names.Add("boss share " + N(share, "0.0#"));
                            break;
                        }
                        // docs/70 section 17: the Beaconkeeper's gate fights with skills 2 and 3 - what a gate boss takes of
                        // the Beacon's kindling alone, of Signal Flare's mark alone, of Piercing Volley, of Scatter Shot, or
                        // of both skills (FoundryLevers.VolleyBossShare, ScatterBossShare).
                        case "kindleboss":
                        {
                            float share = Float(w[++i]);
                            sets.Add(h => h.Kit.BossShare = share);
                            names.Add("kindle boss share " + N(share, "0.0#"));
                            break;
                        }
                        case "markboss":
                        {
                            float share = Float(w[++i]);
                            sets.Add(h => h.Kit.MarkBossShare = share);
                            names.Add("mark boss share " + N(share, "0.0#"));
                            break;
                        }
                        case "volleyboss":
                        {
                            float share = Float(w[++i]);
                            spec.Levers += l => l.VolleyBossShare = share;
                            names.Add("volley boss share " + N(share, "0.0#"));
                            break;
                        }
                        case "scatterboss":
                        {
                            float share = Float(w[++i]);
                            spec.Levers += l => l.ScatterBossShare = share;
                            names.Add("scatter boss share " + N(share, "0.0#"));
                            break;
                        }
                        case "skillboss":
                        {
                            float share = Float(w[++i]);
                            spec.Levers += l =>
                            {
                                l.VolleyBossShare = share;
                                l.ScatterBossShare = share;
                            };
                            names.Add("skills boss share " + N(share, "0.0#"));
                            break;
                        }
                        case "guard":
                        {
                            float armour = Float(w[++i]), seconds = Float(w[++i]), cooldown = Float(w[++i]);
                            sets.Add(h =>
                            {
                                h.Ability.Amount = armour;
                                h.Ability.Duration = seconds;
                                h.Ability.Cooldown = cooldown;
                            });
                            names.Add($"guard +{N(armour, "0")} {N(seconds, "0.#")} s / {N(cooldown, "0")} s");
                            break;
                        }
                        case "arcs":
                        {
                            int jumps = (int)Float(w[++i]);
                            float reach = Float(w[++i]), share = Float(w[++i]);
                            sets.Add(h =>
                            {
                                h.Kit.ArcJumps = jumps;
                                h.Kit.ArcReach = reach;
                                h.Kit.ArcShare = share;
                            });
                            names.Add($"arcs {jumps} within {N(reach, "0.#")} x{N(share, "0.0#")}");
                            break;
                        }
                        case "overclock":
                        {
                            float speed = Float(w[++i]), seconds = Float(w[++i]), cooldown = Float(w[++i]);
                            sets.Add(h =>
                            {
                                h.Ability.Amount = speed;
                                h.Ability.Duration = seconds;
                                h.Ability.Cooldown = cooldown;
                            });
                            names.Add($"overclock +{N(speed, "0.0#")} {N(seconds, "0.#")} s / {N(cooldown, "0")} s");
                            break;
                        }
                        case "kindle":
                        {
                            int stacks = (int)Float(w[++i]);
                            float share = Float(w[++i]);
                            sets.Add(h =>
                            {
                                h.Kit.KindleStacks = stacks;
                                h.Kit.KindleShare = share;
                            });
                            names.Add($"kindle {stacks} x{N(share, "0.0#")}");
                            break;
                        }
                        case "nearest":
                            sets.Add(h => h.Kit.Aim = DescentSimulation.BeaconAim.Nearest);
                            names.Add("aims at the nearest");
                            break;
                        case "heaviest":
                            sets.Add(h => h.Kit.Aim = DescentSimulation.BeaconAim.Heaviest);
                            names.Add("aims at the heaviest of any kind");
                            break;
                        case "flare":
                        {
                            float share = Float(w[++i]), cooldown = Float(w[++i]);
                            sets.Add(h =>
                            {
                                h.Ability.Amount = share;
                                h.Ability.Cooldown = cooldown;
                            });
                            names.Add($"flare mark {N(share, "0.0#")} / {N(cooldown, "0")} s");
                            break;
                        }
                        // Every hero's skills 2 and 3 are built and carried by FoundryLevers.Skills, the simulation's
                        // skills.txt - below: the Bastion's and the Beaconkeeper's (docs/69 section 12), the Riftblade's
                        // (docs/46 section 9) and the Voltwright's, the Barrage and Coil Anchor (docs/69 section 14).
                        case "s2":
                            skillTwo = true;
                            names.Add("skill 2");
                            break;
                        case "s3":
                            skillThree = true;
                            names.Add("skill 3");
                            break;
                        case "anchor3":
                            // docs/69 5.8's and section 13's word for Tess's Coil Anchor in skill 3's slot: s3 since it was
                            // built (docs/69 section 14).
                            skillThree = true;
                            names.Add("Coil Anchor as skill 3");
                            break;
                        case "barrage":
                            // docs/69 section 13's word for the Barrage in skill 2's slot, as designed: s2 since it was built
                            // (docs/69 section 14); the words after it retune it.
                            skillTwo = true;
                            names.Add("Barrage");
                            break;
                        case "groundout":
                            // docs/69 5.8's failed proposal, Ground Out, in skill 3's slot - the research skill left on the kit.
                            sets.Add(h => h.Kit.Skill3 = DescentSimulation.GroundOut());
                            names.Add("Ground Out as skill 3");
                            break;
                        case "shells":
                        {
                            // The Barrage's shells a press, base damage a shell (scaled by the Mortar's build) and cooldown: its
                            // asset's numbers retuned (FoundryLevers.TuneSkill).
                            int shells = (int)Float(w[++i]);
                            float damage = Float(w[++i]), cooldown = Float(w[++i]);
                            spec.Levers += l => l.TuneSkill += a =>
                            {
                                if (a.Kind != AbilityKind.Barrage)
                                    return;
                                a.Amount = shells;
                                a.Damage = damage;
                                a.Cooldown = cooldown;
                            };
                            names.Add($"{shells} x {N(damage, "0.#")} / {N(cooldown, "0")} s");
                            break;
                        }
                        case "spread":
                            // The Barrage's next shell on the densest point of the enemies none has struck.
                            spec.Levers += l => l.BarrageSpread = true;
                            names.Add("spread");
                            break;
                        case "shellarcs":
                            // The Barrage's shells arcing as the Mortar's own (Conductive).
                            spec.Levers += l => l.BarrageArcs = true;
                            names.Add("shells arc");
                            break;
                        case "crowd":
                        {
                            // The timing pilot's crowd at the densest point.
                            int crowd = (int)Float(w[++i]);
                            spec.Levers += l => l.BarrageCrowd = crowd;
                            names.Add("crowd " + crowd);
                            break;
                        }
                        case "shellboss":
                        {
                            // What a gate boss takes of a shell.
                            float share = Float(w[++i]);
                            spec.Levers += l => l.BarrageBossShare = share;
                            names.Add("shell boss share " + N(share, "0.0#"));
                            break;
                        }
                        default:
                            throw new ArgumentException($"No such word in a hero: {w[i]} ({words})");
                    }
                }
                Func<DescentSimulation.FoundryHero> make;
                string name;
                switch (hero)
                {
                    case "vanguard":
                        make = DescentSimulation.Vanguard;
                        name = "Vanguard";
                        break;
                    case "ilya":
                        make = DescentSimulation.CinderArcanist;
                        name = "Ilya";
                        break;
                    case "nix":
                        make = DescentSimulation.Riftblade;
                        name = "Nix";
                        break;
                    case "bastion":
                        make = DescentSimulation.Bastion;
                        name = "Orr";
                        break;
                    case "tess":
                        make = DescentSimulation.Voltwright;
                        name = "Tess";
                        break;
                    case "sable":
                        make = DescentSimulation.Beaconkeeper;
                        name = "Sable";
                        break;
                    default:
                        throw new ArgumentException("No such hero: " + words);
                }
                if (skillTwo || skillThree)
                {
                    // Every hero: the Vanguard's and Ilya's through docs/57's own skills, the others' as built (2026-12-09).
                    // skills.txt's 2 or 3: skill 2 alone, skill 3 alone (skill 2 left out) or both, as docs/57's s2 / s3 / s23.
                    spec.Levers += l =>
                    {
                        l.Skills = skillThree ? 3 : 2;
                        l.SkillTwoOff = !skillTwo;
                    };
                }
                spec.Name = names.Count == 0 ? name : name + ", " + string.Join(", ", names);
                spec.HeroId = make().Id;
                spec.Build = () =>
                {
                    DescentSimulation.FoundryHero built = make();
                    if (built.Rift != null)
                        built.Rift = built.Rift.Copy();
                    if (built.Kit != null)
                        built.Kit = built.Kit.Copy();
                    if (built.Ability != null)
                        built.Ability = built.Ability.Copy();
                    foreach (Action<DescentSimulation.FoundryHero> set in sets)
                        set(built);
                    built.Name = spec.Name;
                    return built;
                };
                return spec;
            }
        }

        private sealed class Cell
        {
            public string Pilot;
            public HeroSpec Spec;
            public AutopilotCohort Cohort;
            public DescentSimulation.FoundryResult[] Runs;

            // The floor-n results of the runs that reached it (1-based).
            public DescentSimulation.FoundryResult[] FloorOf(int n) =>
                Runs.Select(r => Nth(r, n)).Where(r => r != null).ToArray();

            public int ClearedThrough(int n) => Runs.Count(r => Nth(r, n) != null && Nth(r, n).Cleared);

            public IEnumerable<DescentSimulation.FoundryResult> Floors =>
                Runs.SelectMany(r => Chain(r));
        }

        private static DescentSimulation.FoundryResult Nth(DescentSimulation.FoundryResult r, int n)
        {
            for (int i = 1; i < n && r != null; i++)
                r = r.NextFloor;
            return r;
        }

        private static IEnumerable<DescentSimulation.FoundryResult> Chain(DescentSimulation.FoundryResult r)
        {
            for (; r != null; r = r.NextFloor)
                yield return r;
        }

        private static Cell Find(List<Cell> cells, HeroSpec spec, AutopilotCohort cohort) =>
            cells.FirstOrDefault(c => c.Spec == spec && c.Cohort == cohort);

        // The hero's own damage a second on the floor's gate boss - every weapon, its burn, its bleed, its ability and its
        // skills, the pit apart (docs/46 section 4's R_skill) - over the fight after the reveal; NaN where it never fought it.
        private static float OwnOnBoss(DescentSimulation.FoundryResult r) =>
            r.WardenFought > 0f
                ? (r.WardenFromWeapons + r.WardenFromBurn + r.WardenFromBleed + r.WardenFromAbility + r.WardenFromSkills) / r.WardenFought
                : float.NaN;

        private static float Own(DescentSimulation.FoundryResult r) =>
            r.DealtByWeapons + r.DealtByBurn + r.DealtByBleed + r.DealtByAbility + r.DealtBySkills;

        // ---------------------------------------------------------------------------------------------------------
        // The tables
        // ---------------------------------------------------------------------------------------------------------

        private static string Clears(List<Cell> cells, HeroSpec[] heroes, AutopilotCohort[] cohorts, int floors)
        {
            var md = new StringBuilder();
            md.AppendLine("### Clears").AppendLine();
            md.AppendLine("Of the seeds: floor 1 / through floor 2 / through floor 3 / the whole climb (the finale walked out of).").AppendLine();
            md.AppendLine("| Hero | " + string.Join(" | ", cohorts.Select(c => c.Name)) + " | careful-no-ability |");
            md.AppendLine("|---|" + string.Concat(cohorts.Select(_ => "---|")) + "---|");
            foreach (HeroSpec spec in heroes)
            {
                string Of(AutopilotCohort cohort)
                {
                    Cell c = Find(cells, spec, cohort);
                    return c == null ? "-" : string.Join(" / ", Enumerable.Range(1, floors).Select(c.ClearedThrough));
                }
                md.AppendLine($"| {spec.Name} | {string.Join(" | ", cohorts.Select(Of))} | {Of(Bare)} |");
            }
            md.AppendLine();
            return md.ToString();
        }

        private static string Bosses(List<Cell> cells, HeroSpec[] heroes, AutopilotCohort[] cohorts)
        {
            var md = new StringBuilder();
            md.AppendLine("### The gate bosses' fights").AppendLine();
            md.AppendLine("P50 (P90) of the felled fights, the boss's own (walking out of the gate to falling, the escort apart), the shortest, " +
                          "and the share in the gate's band 45-65 s; died at the boss, of the runs that reached it.").AppendLine();
            md.AppendLine("| Hero | Cohort | " + string.Join(" | ", GateBosses) + " | Died at the boss, floor 1 ; 2 ; 3 |");
            md.AppendLine("|---|---|---|---|---|---|");
            foreach (HeroSpec spec in heroes)
                foreach (AutopilotCohort cohort in spec.CohortsOf(cohorts))
                {
                    Cell c = Find(cells, spec, cohort);
                    if (c == null)
                        continue;
                    var fights = new List<string>();
                    var died = new List<string>();
                    for (int n = 1; n <= 3; n++)
                    {
                        DescentSimulation.FoundryResult[] floor = c.FloorOf(n);
                        float[] felled = floor.Where(r => r.WardenSeconds >= 0f).Select(r => r.WardenSeconds).ToArray();
                        DescentSimulation.FoundryResult[] reached = floor.Where(r => r.LevelAtGate >= 0).ToArray();
                        fights.Add(felled.Length == 0
                            ? "-"
                            : $"{P(felled, 50)} ({P(felled, 90)}), {Min(felled)}, {Pct(felled.Count(s => s >= 45f && s <= 65f), felled.Length)}");
                        died.Add($"{reached.Count(r => r.DiedAtWarden)} of {reached.Length}");
                    }
                    md.AppendLine($"| {spec.Name} | {cohort.Name} | {string.Join(" | ", fights)} | {string.Join(" ; ", died)} |");
                }
            md.AppendLine();
            return md.ToString();
        }

        // R_skill (docs/40 section 4.2, docs/46 section 4): the careful cohort with its skill 1 over the same cohort without
        // it, the hero's own damage a second on each gate boss; P50 of each and the median of the paired seeds' ratios.
        private static string Skill(List<Cell> cells, HeroSpec[] heroes)
        {
            var md = new StringBuilder();
            md.AppendLine("### R_skill").AppendLine();
            md.AppendLine("The careful cohort with its skill 1 over careful-no-ability: the hero's own damage a second on the gate boss (every " +
                          "weapon, burn, bleed, ability and skill, the pit apart, over the fight after the reveal), P50 with / without = R " +
                          "(the paired seeds' median ratio, their count); and the whole climb's own damage a second.").AppendLine();
            md.AppendLine("| Hero | " + string.Join(" | ", GateBosses) + " | The climb's damage a second |");
            md.AppendLine("|---|---|---|---|---|");
            foreach (HeroSpec spec in heroes)
            {
                Cell with = Find(cells, spec, AutopilotCohort.Careful);
                Cell without = Find(cells, spec, Bare);
                if (with == null || without == null)
                    continue;
                var row = new List<string>();
                for (int n = 1; n <= 3; n++)
                    row.Add(Ratio(with.FloorOf(n), without.FloorOf(n), OwnOnBoss));
                row.Add(Ratio(with.Floors.ToArray(), without.Floors.ToArray(),
                    r => r.FloorSeconds > 0f ? Own(r) / r.FloorSeconds : float.NaN));
                md.AppendLine($"| {spec.Name} | {string.Join(" | ", row)} |");
            }
            md.AppendLine();
            return md.ToString();
        }

        private static string Ratio(DescentSimulation.FoundryResult[] with, DescentSimulation.FoundryResult[] without,
            Func<DescentSimulation.FoundryResult, float> read)
        {
            double a = FoundryBatch.Median(with.Select(read).Where(v => !float.IsNaN(v)));
            double b = FoundryBatch.Median(without.Select(read).Where(v => !float.IsNaN(v)));
            var paired = new List<float>();
            var bySeed = new Dictionary<(int, int), DescentSimulation.FoundryResult>();
            foreach (DescentSimulation.FoundryResult r in without)
                bySeed[(r.Seed, r.Floor)] = r;
            foreach (DescentSimulation.FoundryResult r in with)
                if (bySeed.TryGetValue((r.Seed, r.Floor), out DescentSimulation.FoundryResult o))
                {
                    float x = read(r), y = read(o);
                    if (!float.IsNaN(x) && !float.IsNaN(y) && y > 0f)
                        paired.Add(x / y);
                }
            string ratio = b > 0 && !double.IsNaN(a) ? (a / b).ToString("0.00", CultureInfo.InvariantCulture) + "x" : "-";
            return $"{N(a, "0.0")} / {N(b, "0.0")} = {ratio} ({P(paired, 50, "0.00")}x, {paired.Count})";
        }

        // docs/40 section 13.1's elite quest (an elite felled within 30 s of walking in) and the elites' kill time: each
        // floor's elite room leader - the Grunt Captain, the Mirror Sentry, the Cinder Bloom - from walking in to falling and
        // under fire, and how many fell within a frame of their first damage (a one-shot).
        private static string EliteKills(List<Cell> cells, HeroSpec[] heroes, AutopilotCohort[] cohorts)
        {
            var md = new StringBuilder();
            md.AppendLine("### The elites").AppendLine();
            md.AppendLine("Each floor's elite leader felled: walking in to falling P50 / P90, the share within 30 s, under fire P50, one-shots " +
                          "(within a frame of the first damage).").AppendLine();
            md.AppendLine("| Hero | Cohort | " + string.Join(" | ", Elites) + " |");
            md.AppendLine("|---|---|---|---|---|");
            foreach (HeroSpec spec in heroes)
                foreach (AutopilotCohort cohort in spec.CohortsOf(cohorts))
                {
                    Cell c = Find(cells, spec, cohort);
                    if (c == null)
                        continue;
                    var row = new List<string>();
                    foreach (string kind in Elites)
                    {
                        DescentSimulation.FoundryKill[] felled = c.Floors.SelectMany(r => r.Kills).Where(k => !k.Horde && k.Kind == kind).ToArray();
                        float[] life = felled.Select(k => k.Lifetime).ToArray();
                        float[] fire = felled.Select(k => k.UnderFire).ToArray();
                        row.Add(felled.Length == 0
                            ? "-"
                            : $"{P(life, 50, "0.0")} / {P(life, 90, "0.0")}, {Pct(life.Count(l => l <= 30f), life.Length)}, {P(fire, 50, "0.0")}, {fire.Count(f => f <= Frame + 1e-4f)}");
                    }
                    md.AppendLine($"| {spec.Name} | {cohort.Name} | {string.Join(" | ", row)} |");
                }
            md.AppendLine();
            return md.ToString();
        }

        private static string Deaths(List<Cell> cells, HeroSpec[] heroes, AutopilotCohort[] cohorts, int floors)
        {
            var md = new StringBuilder();
            md.AppendLine("### Deaths by floor and place").AppendLine();
            md.AppendLine("Of the seeds, each floor: halls / elite room / the gate's wait / the boss / elsewhere (the finale: its swarm).").AppendLine();
            md.AppendLine("| Hero | Cohort | " + string.Join(" | ", Enumerable.Range(1, floors).Select(n => n == 4 ? "Finale" : "Floor " + n)) + " |");
            md.AppendLine("|---|---|" + string.Concat(Enumerable.Range(1, floors).Select(_ => "---|")));
            foreach (HeroSpec spec in heroes)
                foreach (AutopilotCohort cohort in spec.CohortsOf(cohorts))
                {
                    Cell c = Find(cells, spec, cohort);
                    if (c == null)
                        continue;
                    var row = new List<string>();
                    for (int n = 1; n <= floors; n++)
                    {
                        string[] died = c.FloorOf(n).Where(r => r.Outcome == DescentSimulation.FoundryOutcome.Died).Select(Place).ToArray();
                        row.Add(n == 4
                            ? died.Length.ToString(CultureInfo.InvariantCulture)
                            : string.Join(" / ", new[] { "halls", "elite", "wait", "boss", "other" }.Select(p => died.Count(d => d == p))));
                    }
                    md.AppendLine($"| {spec.Name} | {cohort.Name} | {string.Join(" | ", row)} |");
                }
            md.AppendLine();
            return md.ToString();
        }

        private static string Place(DescentSimulation.FoundryResult r)
        {
            if (r.DeathPhase == DescentSimulation.GateWaitPhase)
                return "wait";
            if (r.DiedAtWarden)
                return "boss";
            if (r.DeathRoom < 1 || r.DeathRoom > r.Kinds.Length)
                return "other";
            switch (r.Kinds[r.DeathRoom - 1])
            {
                case RoomKind.Combat:
                    return "halls";
                case RoomKind.Elite:
                    return "elite";
                case RoomKind.Boss:
                    return "boss";
                default:
                    return "other";
            }
        }

        // The careful cohort's damage by job and by weapon, every floor of the climb: each weapon's own damage a second on the
        // horde (a second it was held), on the elite rooms' leaders (a second of their fights) and on the gate boss (a second
        // of its fight), P50 of the floors that held it; then the gate bosses' health by source over the felled fights.
        private static string Jobs(List<Cell> cells, HeroSpec[] heroes)
        {
            var md = new StringBuilder();
            md.AppendLine("### Damage by job and by weapon (careful, every floor)").AppendLine();
            md.AppendLine("A weapon's own damage a second, P50 of the floors that held it: the horde (a second it was held), the elite leaders (a " +
                          "second of the elite rooms' fights), the gate boss (a second of its fight after the reveal); and the gate bosses' health " +
                          "by what took it (mean share over the felled fights, floors 1-3). A passive's extra landings are its weapon's work.").AppendLine();
            md.AppendLine("| Hero | Weapon (floors held) | Horde | Elite leaders | Gate boss |");
            md.AppendLine("|---|---|---|---|---|");
            string[] ids = DescentSimulation.AllHeroWeapons().Select(w => w.Id).ToArray();
            foreach (HeroSpec spec in heroes)
            {
                Cell c = Find(cells, spec, AutopilotCohort.Careful);
                if (c == null)
                    continue;
                DescentSimulation.FoundryResult[] floors = c.Floors.Where(r => r.FloorSeconds > 0f && r.Floor <= 3).ToArray();
                foreach (string id in ids)
                {
                    var held = floors.Select(r => (Run: r, Work: r.WeaponWork.FirstOrDefault(w => w.Id == id))).Where(x => x.Work != null).ToArray();
                    if (held.Length == 0)
                        continue;
                    float[] horde = held.Where(x => x.Run.FloorSeconds - x.Work.HeldFrom > 0f)
                        .Select(x => x.Work.DealtHorde / (x.Run.FloorSeconds - x.Work.HeldFrom)).ToArray();
                    float[] elites = held.Where(x => x.Run.EliteFought > 0f).Select(x => x.Work.DealtEliteLeader / x.Run.EliteFought).ToArray();
                    float[] boss = held.Where(x => x.Run.WardenFought > 0f).Select(x => x.Work.DealtWarden / x.Run.WardenFought).ToArray();
                    md.AppendLine($"| {spec.Name} | {Name(id)} ({held.Length}) | {P(horde, 50, "0.0")} | {P(elites, 50, "0.0")} | {P(boss, 50, "0.0")} |");
                }
                DescentSimulation.FoundryResult[] felled = floors.Where(r => r.WardenSeconds >= 0f && r.WardenHealth > 0f).ToArray();
                if (felled.Length == 0)
                    continue;
                var shares = new List<string>();
                foreach (string id in ids)
                {
                    double share = felled.Average(r => r.WeaponWork.Where(w => w.Id == id).Sum(w => w.DealtWarden - w.BleedWarden) / r.WardenHealth);
                    if (share > 0.0005)
                        shares.Add($"{Name(id)} {N(100 * share, "0")} %");
                }
                shares.Add($"bleed {N(100 * felled.Average(r => r.WardenFromBleed / r.WardenHealth), "0")} %");
                shares.Add($"burn {N(100 * felled.Average(r => r.WardenFromBurn / r.WardenHealth), "0")} %");
                shares.Add($"ability {N(100 * felled.Average(r => r.WardenFromAbility / r.WardenHealth), "0")} %");
                shares.Add($"skills {N(100 * felled.Average(r => r.WardenFromSkills / r.WardenHealth), "0")} %");
                shares.Add($"pit {N(100 * felled.Average(r => r.WardenFromPit / r.WardenHealth), "0")} %");
                md.AppendLine($"| {spec.Name} | the gate bosses' health ({felled.Length} felled) | {string.Join(", ", shares)} | | |");
            }
            md.AppendLine();
            return md.ToString();
        }

        private static string Name(string id) =>
            DescentSimulation.AllHeroWeapons().FirstOrDefault(w => w.Id == id)?.DisplayName ?? id;

        // Whether a weapon holds a crowd (AttackPattern.HoldsACrowd: an Area, an Aura or docs/70's Mines), by its id.
        private static bool HoldsACrowd(string id) =>
            DescentSimulation.AllHeroWeapons().FirstOrDefault(w => w.Id == id)?.CreateRuntime().Pattern.HoldsACrowd ?? false;

        // docs/70: each weapon's pick rate - the runs that held it on any floor - and the runs that held a crowd weapon (an
        // Area, an Aura or the Mines) other than the hero's own on floor 1 and by the run's last floor, each cohort; then, for
        // the heroes whose own weapon holds no crowd, the climb of the runs with and without one by floor 1's end.
        private static string Held(List<Cell> cells, HeroSpec[] heroes, AutopilotCohort[] cohorts)
        {
            var md = new StringBuilder();
            md.AppendLine("### Weapons picked, and the crowd answer").AppendLine();
            md.AppendLine("The share of runs that held each weapon on any floor (the hero's own always); a crowd answer is any crowd weapon held (an " +
                          "Area, an Aura or the Mines, the hero's own included): held on floor 1 / by the run's last floor; and the climb's " +
                          "completion of the runs that held one on floor 1 against those that did not.").AppendLine();
            string[] ids = DescentSimulation.AllHeroWeapons().Select(w => w.Id).ToArray();
            md.AppendLine("| Hero | Cohort | " + string.Join(" | ", ids.Select(Name)) + " | Crowd answer, floor 1 / last | Climb with / without |");
            md.AppendLine("|---|---|" + string.Concat(ids.Select(_ => "---|")) + "---|---|");
            foreach (HeroSpec spec in heroes)
                foreach (AutopilotCohort cohort in spec.CohortsOf(cohorts))
                {
                    Cell c = Find(cells, spec, cohort);
                    if (c == null || c.Runs.Length == 0)
                        continue;
                    var row = new List<string>();
                    foreach (string id in ids)
                        row.Add(Pct(c.Runs.Count(r => Chain(r).Any(f => f.WeaponWork.Any(w => w.Id == id))), c.Runs.Length));
                    bool[] first = c.Runs.Select(r => r.WeaponWork.Any(w => HoldsACrowd(w.Id))).ToArray();
                    int last = c.Runs.Count(r => Chain(r).Last().WeaponWork.Any(w => HoldsACrowd(w.Id)));
                    bool[] climbed = c.Runs.Select(r => Chain(r).Count() >= 4 && Chain(r).Last().Cleared).ToArray();
                    int with = first.Count(f => f), without = first.Length - with;
                    string climbWith = Pct(Enumerable.Range(0, first.Length).Count(i => first[i] && climbed[i]), with);
                    string climbWithout = Pct(Enumerable.Range(0, first.Length).Count(i => !first[i] && climbed[i]), without);
                    md.AppendLine($"| {spec.Name} | {cohort.Name} | {string.Join(" | ", row)} | {Pct(with, first.Length)} / " +
                                  $"{Pct(last, c.Runs.Length)} | {climbWith} ({with}) / {climbWithout} ({without}) |");
                }
            md.AppendLine();
            return md.ToString();
        }

        // docs/70's new weapons at work, every floor played: the Anvil's pins a minute and their seconds; the mines laid, burst
        // (and the share of the laid that burst), the enemies a burst reached; the Lance's line past its target a minute.
        private static string SharedAtWork(List<Cell> cells, HeroSpec[] heroes, AutopilotCohort[] cohorts)
        {
            var md = new StringBuilder();
            md.AppendLine("### The new weapons at work").AppendLine();
            md.AppendLine("Every floor played, the floors that held the weapon: Anvil pins a minute (seconds pinned a minute); mines laid / burst a " +
                          "minute, the share of the laid that burst, enemies a burst reached; the Lance's extra enemies on its line a minute.").AppendLine();
            md.AppendLine("| Hero | Cohort | Anvil | Mines | Lance |");
            md.AppendLine("|---|---|---|---|---|");
            foreach (HeroSpec spec in heroes)
                foreach (AutopilotCohort cohort in spec.CohortsOf(cohorts))
                {
                    Cell c = Find(cells, spec, cohort);
                    if (c == null)
                        continue;
                    DescentSimulation.FoundryResult[] floors = c.Floors.Where(r => r.FloorSeconds > 0f).ToArray();
                    DescentSimulation.FoundryResult[] anvil = floors.Where(r => r.WeaponWork.Any(w => w.Id == GravityAnvilRule.WeaponId)).ToArray();
                    DescentSimulation.FoundryResult[] mines = floors.Where(r => r.WeaponWork.Any(w => w.Id == EmberMineRule.WeaponId)).ToArray();
                    DescentSimulation.FoundryResult[] lance = floors.Where(r => r.WeaponWork.Any(w => w.Id == SearingLanceRule.WeaponId)).ToArray();
                    double Minutes(DescentSimulation.FoundryResult[] f) => f.Sum(r => (double)r.FloorSeconds) / 60.0;
                    string Rate(DescentSimulation.FoundryResult[] f, Func<DescentSimulation.FoundryResult, double> read) =>
                        Minutes(f) > 0 ? N(f.Sum(read) / Minutes(f), "0.0") : "-";
                    double laid = mines.Sum(r => (double)r.MinesLaid), burst = mines.Sum(r => (double)r.MinesBurst);
                    string mineCell = mines.Length == 0
                        ? "-"
                        : $"{Rate(mines, r => r.MinesLaid)} / {Rate(mines, r => r.MinesBurst)}, {(laid > 0 ? N(100 * burst / laid, "0") + " %" : "-")}, " +
                          $"{(burst > 0 ? N(mines.Sum(r => (double)r.MineCaught) / burst, "0.0") : "-")}";
                    md.AppendLine($"| {spec.Name} | {cohort.Name} | " +
                                  $"{(anvil.Length == 0 ? "-" : $"{Rate(anvil, r => r.AnvilDazed)} ({Rate(anvil, r => r.AnvilDazeSeconds)})")} | " +
                                  $"{mineCell} | {(lance.Length == 0 ? "-" : Rate(lance, r => r.LancePierced))} |");
                }
            md.AppendLine();
            return md.ToString();
        }

        // GATE_SHARES: "f1=S[:blow[=B]][:weapon[=W]]", "f2=..." and "f3=..." separated by semicolons - a gate boss's health
        // share, and with ":blow" and ":weapon" its blow and its own weapon scaled by the share the open catalogue measured over
        // the new one (WardenRule.GateHealthShare 8.5, FloorTwoRegentShare 7, FloorThreeGateShare 4.7), as WeaponRosterResearch's
        // options read them (docs/63 section 17's cost-neutral fight), or by a scale named. Null for none: the runs climb the
        // default chain.
        internal static Action<DescentSimulation.FoundryLevers> GateShares(string words)
        {
            if (string.IsNullOrWhiteSpace(words))
                return null;
            Action<DescentSimulation.FoundryLevers> all = null;
            foreach (string part in words.Split(';').Select(p => p.Trim()).Where(p => p.Length > 0))
            {
                string[] segments = part.Split(':');
                string[] head = segments[0].Split('=');
                if (head.Length != 2 || (head[0] != "f1" && head[0] != "f2" && head[0] != "f3"))
                    throw new ArgumentException("GATE_SHARES' parts are f1=S, f2=S or f3=S with :blow and :weapon: " + part);
                string floor = head[0];
                float share = Float(head[1]);
                float measured = floor == "f1" ? WardenRule.GateHealthShare
                    : floor == "f2" ? DescentSimulation.FloorTwoRegentShare
                    : DescentSimulation.FloorThreeGateShare;
                // ":blow" and ":weapon" scale by the measured share over the new one; ":blow=<scale>" and ":weapon=<scale>"
                // name a scale (docs/63 section 18's C5c: the boss's harm held over the whole fight).
                float ratio = measured / share, blowScale = 0f, weaponScale = 0f;
                foreach (string segment in segments.Skip(1))
                {
                    string[] pair = segment.Split('=');
                    float scale = pair.Length == 2 ? Float(pair[1]) : ratio;
                    if (pair[0] == "blow")
                        blowScale = scale;
                    else if (pair[0] == "weapon")
                        weaponScale = scale;
                    else
                        throw new ArgumentException("GATE_SHARES' scales are :blow[=S] and :weapon[=S]: " + part);
                }
                bool blow = blowScale > 0f, weapon = weaponScale > 0f;
                all += l =>
                {
                    if (floor == "f1")
                    {
                        l.WardenHealthShare = share;
                        l.WardenBlowScale = blow ? blowScale : 1f;
                        l.WardenWeaponScale = weapon ? weaponScale : 1f;
                    }
                    else if (floor == "f2")
                    {
                        l.RegentHealthShare = share;
                        l.RegentBlowScale = blow ? blowScale : 1f;
                        l.RegentWeaponScale = weapon ? weaponScale : 1f;
                    }
                    else
                    {
                        l.MyrrHealthShare = share;
                        if (blow)
                            l.MyrrBlowScale = blowScale;
                        if (weapon)
                            l.MyrrWeaponScale = weaponScale;
                    }
                };
            }
            return all;
        }

        // POOL_TUNE (docs/70 section 5's sweeps): semicolon-separated groups, each a weapon's word and its numbers -
        // "anvil DAMAGE INTERVAL REACH RADIUS DAZE", "mines DAMAGE INTERVAL REACH BLAST TRIGGER ARM LIFE CAP RING",
        // "lance DAMAGE INTERVAL REACH HALFWIDTH FRACTION" - each in place of its rule's. Applied only where the new weapons
        // are in the run's pool, as a research pool (FoundryLevers.RosterPool) with the shipped six before them.
        private sealed class PoolTune
        {
            public string Words = string.Empty;
            private DescentSimulation.HeroWeapon _anvil;
            private DescentSimulation.HeroWeapon _mines;
            private DescentSimulation.HeroWeapon _lance;
            private float _daze = float.NaN;
            private DescentSimulation.MineSpec _field;

            public static PoolTune Parse(string words)
            {
                var tune = new PoolTune();
                if (string.IsNullOrWhiteSpace(words))
                    return tune;
                tune.Words = words.Trim();
                foreach (string group in words.Split(';').Select(g => g.Trim()).Where(g => g.Length > 0))
                {
                    string[] w = group.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    float At(int i) => Float(w[i]);
                    switch (w[0])
                    {
                        case "anvil":
                            tune._anvil = DescentSimulation.GravityAnvil();
                            tune._anvil.Damage = At(1);
                            tune._anvil.Interval = At(2);
                            tune._anvil.Range = At(3);
                            tune._anvil.Pattern = new AttackPattern(WeaponBehavior.Area, At(4), GravityAnvilRule.Fraction);
                            tune._daze = At(5);
                            break;
                        case "mines":
                            tune._mines = DescentSimulation.EmberMines();
                            tune._mines.Damage = At(1);
                            tune._mines.Interval = At(2);
                            tune._mines.Range = At(3);
                            tune._mines.Pattern = new AttackPattern(WeaponBehavior.Mines, At(4), EmberMineRule.Fraction);
                            tune._field = new DescentSimulation.MineSpec
                            {
                                TriggerRadius = At(5), ArmSeconds = At(6), LifeSeconds = At(7), Cap = (int)At(8), RingRadius = At(9)
                            };
                            break;
                        case "lance":
                            tune._lance = DescentSimulation.SearingLance();
                            tune._lance.Damage = At(1);
                            tune._lance.Interval = At(2);
                            tune._lance.Range = At(3);
                            tune._lance.Pattern = new AttackPattern(WeaponBehavior.Pierce, At(4), At(5));
                            break;
                        default:
                            throw new ArgumentException("POOL_TUNE's groups are anvil, mines or lance: " + group);
                    }
                }
                return tune;
            }

            public void Apply(DescentSimulation.FoundryLevers levers)
            {
                if (Words.Length == 0 || !DescentSimulation.SharedWeaponsIn(levers))
                    return;
                var pool = new List<DescentSimulation.HeroWeapon>(DescentSimulation.RosterWeapons())
                {
                    _anvil ?? DescentSimulation.GravityAnvil(), _mines ?? DescentSimulation.EmberMines(),
                    _lance ?? DescentSimulation.SearingLance()
                };
                levers.RosterPool = pool.ToArray();
                levers.AnvilDazeSeconds = _daze;
                levers.Mines = _field?.Copy();
            }
        }

        // The kits' own readings, every floor played: what armour kept off a minute (and Molten Guard's part), the retort's
        // flares a minute and its share of the hero's damage; the arcs a minute and their share; the kindled shots' share of the
        // Bow's shots and the kindling's share; Signal Flare's own damage and its mark's extra as shares, and the enemies felled
        // while marked; the passives' kills; skill 1's presses a floor and its seconds held; the research skills' presses.
        private static string Kits(List<Cell> cells, HeroSpec[] heroes, AutopilotCohort[] cohorts)
        {
            var md = new StringBuilder();
            md.AppendLine("### The kits at work").AppendLine();
            md.AppendLine("Every floor played. Prevented: health armour kept off a minute (Molten Guard's part); retort: flares a minute, its share " +
                          "of the hero's damage; arcs: jumps a minute, their share; kindling: kindled shots a minute, their share; flare: its own " +
                          "damage's and its mark's shares, enemies felled marked a floor; passive kills a floor; skill 1 presses a floor (seconds " +
                          "its effect held a floor); skills 2 ; 3 presses a floor and their share.").AppendLine();
            md.AppendLine("| Hero | Cohort | Prevented | Retort | Arcs | Kindling | Flare | Passive kills | Skill 1 | Skills 2 ; 3 |");
            md.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (HeroSpec spec in heroes)
                foreach (AutopilotCohort cohort in spec.CohortsOf(cohorts))
                {
                    Cell c = Find(cells, spec, cohort);
                    if (c == null)
                        continue;
                    DescentSimulation.FoundryResult[] floors = c.Floors.Where(r => r.FloorSeconds > 0f).ToArray();
                    double minutes = floors.Sum(r => (double)r.FloorSeconds) / 60.0;
                    double own = floors.Sum(r => (double)Own(r));
                    string Rate(Func<DescentSimulation.FoundryResult, double> read) => minutes > 0 ? N(floors.Sum(read) / minutes, "0.0") : "-";
                    string Share(Func<DescentSimulation.FoundryResult, double> read) => own > 0 ? N(100 * floors.Sum(read) / own, "0.0") + " %" : "-";
                    string Mean(Func<DescentSimulation.FoundryResult, double> read) => floors.Length > 0 ? N(floors.Average(read), "0.0") : "-";
                    md.AppendLine($"| {spec.Name} | {cohort.Name} | {Rate(r => r.ArmorPrevented)} ({Rate(r => r.GuardKitPrevented)}) | " +
                                  $"{Rate(r => r.RetortFlares)}, {Share(r => r.RetortDealt)} | {Rate(r => r.ArcJumps)}, {Share(r => r.ArcDealt)} | " +
                                  $"{Rate(r => r.KindledShots)}, {Share(r => r.KindleDealt)} | {Share(r => r.FlareDealt)} + {Share(r => r.MarkDealt)}, " +
                                  $"{Mean(r => r.MarkedKills)} | {Mean(r => r.PassiveKills)} | {Mean(r => r.AbilityUses)} " +
                                  $"({Mean(r => r.OverclockSeconds + r.GuardKitSeconds)}) | {Mean(r => r.SkillUses[0])} ; {Mean(r => r.SkillUses[1])}, " +
                                  $"{Share(r => r.DealtBySkills)} |");
                }
            md.AppendLine();
            return md.ToString();
        }

        // docs/69 section 13's Barrage at work, for the specs that carry it (nothing otherwise): its presses a floor, its
        // shells, the enemies a shell struck, its share and its arcs' share of the hero's damage, skill 3's presses.
        private static string Barrages(List<Cell> cells, HeroSpec[] heroes, AutopilotCohort[] cohorts)
        {
            var md = new StringBuilder();
            foreach (HeroSpec spec in heroes)
                foreach (AutopilotCohort cohort in spec.CohortsOf(cohorts))
                {
                    Cell c = Find(cells, spec, cohort);
                    if (c == null)
                        continue;
                    DescentSimulation.FoundryResult[] floors = c.Floors.Where(r => r.FloorSeconds > 0f).ToArray();
                    int shells = floors.Sum(r => r.BarrageShells);
                    if (shells == 0)
                        continue;
                    if (md.Length == 0)
                    {
                        md.AppendLine("### The Barrage (docs/69 section 13)").AppendLine();
                        md.AppendLine("Every floor played: presses of skill 2 a floor; shells a floor; enemies a shell struck; the Barrage's share of " +
                                      "the hero's damage (its arcs' part); skill 3's presses a floor.").AppendLine();
                        md.AppendLine("| Hero | Cohort | Skill 2 / floor | Shells / floor | Struck / shell | Share (arcs) | Skill 3 / floor |");
                        md.AppendLine("|---|---|---|---|---|---|---|");
                    }
                    double own = floors.Sum(r => (double)Own(r));
                    string Share(Func<DescentSimulation.FoundryResult, double> read) => own > 0 ? N(100 * floors.Sum(read) / own, "0.0") + " %" : "-";
                    md.AppendLine($"| {spec.Name} | {cohort.Name} | {N(floors.Average(r => r.SkillUses[0]), "0.0")} | " +
                                  $"{N(floors.Average(r => r.BarrageShells), "0.0")} | {N((double)floors.Sum(r => r.BarrageHits) / shells, "0.0")} | " +
                                  $"{Share(r => r.BarrageDealt + r.BarrageArcDealt)} ({Share(r => r.BarrageArcDealt)}) | " +
                                  $"{N(floors.Average(r => r.SkillUses[1]), "0.0")} |");
                }
            if (md.Length > 0)
                md.AppendLine();
            return md.ToString();
        }

        // What each hero's loadout looks like at its run's last floor: the weapons held, the most common sets, careful.
        private static string Loadouts(List<Cell> cells, HeroSpec[] heroes)
        {
            var md = new StringBuilder();
            md.AppendLine("### Loadouts (careful, at the run's end)").AppendLine();
            md.AppendLine("| Hero | Weapons held: P50 | The three most common loadouts |");
            md.AppendLine("|---|---|---|");
            foreach (HeroSpec spec in heroes)
            {
                Cell c = Find(cells, spec, AutopilotCohort.Careful);
                if (c == null)
                    continue;
                DescentSimulation.FoundryResult[] last = c.Runs.Select(r => Chain(r).Last()).ToArray();
                float[] held = last.Select(r => (float)r.WeaponWork.Count).ToArray();
                string common = string.Join("; ", last.GroupBy(r => string.Join(" + ", r.WeaponWork.Select(w => Name(w.Id))))
                    .OrderByDescending(g => g.Count()).Take(3).Select(g => $"{g.Key} ({g.Count()})"));
                md.AppendLine($"| {spec.Name} | {P(held, 50)} | {common} |");
            }
            md.AppendLine();
            return md.ToString();
        }

        private static string Times(List<Cell> cells, HeroSpec[] heroes, AutopilotCohort[] cohorts)
        {
            var md = new StringBuilder();
            md.AppendLine("### Floor time").AppendLine();
            md.AppendLine("Active seconds, P50 of the clears, floor 1 ; 2 ; 3 ; finale; the climb's minutes P50 (P90) of the runs that walked out.").AppendLine();
            md.AppendLine("| Hero | Cohort | Floors | The climb |");
            md.AppendLine("|---|---|---|---|");
            foreach (HeroSpec spec in heroes)
                foreach (AutopilotCohort cohort in spec.CohortsOf(cohorts))
                {
                    Cell c = Find(cells, spec, cohort);
                    if (c == null)
                        continue;
                    string floors = string.Join(" ; ", Enumerable.Range(1, 4).Select(n => P(c.FloorOf(n).Where(r => r.Cleared).Select(r => r.FloorSeconds), 50)));
                    float[] climb = c.Runs.Where(r => Chain(r).Count() >= 4 && Chain(r).Last().Cleared)
                        .Select(r => Chain(r).Sum(f => f.FloorSeconds) / 60f).ToArray();
                    md.AppendLine($"| {spec.Name} | {cohort.Name} | {floors} | {P(climb, 50, "0.0")} ({P(climb, 90, "0.0")}) |");
                }
            md.AppendLine();
            return md.ToString();
        }

        // ---------------------------------------------------------------------------------------------------------
        // The CSVs
        // ---------------------------------------------------------------------------------------------------------

        private static string CellCsv(List<Cell> cells)
        {
            var csv = new StringBuilder();
            csv.AppendLine("pilot,hero,cohort,runs,f1,f12,f123,climb,warden_p50,warden_p90,regent_p50,regent_p90,myrr_p50,myrr_p90," +
                           "own_warden_p50,own_regent_p50,own_myrr_p50,died_warden,died_regent,died_myrr,captain_life_p50,captain_one_shots," +
                           "retort_share,arc_share,kindle_share,flare_share,mark_share,skills_share");
            foreach (Cell c in cells)
            {
                DescentSimulation.FoundryResult[] floors = c.Floors.Where(r => r.FloorSeconds > 0f).ToArray();
                double own = floors.Sum(r => (double)Own(r));
                string Share(Func<DescentSimulation.FoundryResult, double> read) => own > 0 ? N(floors.Sum(read) / own, "0.0000") : "-";
                var cols = new List<string> { c.Pilot, Quote(c.Spec.Name), c.Cohort.Name, c.Runs.Length.ToString(CultureInfo.InvariantCulture) };
                for (int n = 1; n <= 4; n++)
                    cols.Add(c.ClearedThrough(n).ToString(CultureInfo.InvariantCulture));
                for (int n = 1; n <= 3; n++)
                {
                    float[] felled = c.FloorOf(n).Where(r => r.WardenSeconds >= 0f).Select(r => r.WardenSeconds).ToArray();
                    cols.Add(P(felled, 50, "0.0"));
                    cols.Add(P(felled, 90, "0.0"));
                }
                for (int n = 1; n <= 3; n++)
                    cols.Add(P(c.FloorOf(n).Select(OwnOnBoss).Where(v => !float.IsNaN(v)), 50, "0.0"));
                for (int n = 1; n <= 3; n++)
                    cols.Add(c.FloorOf(n).Count(r => r.DiedAtWarden).ToString(CultureInfo.InvariantCulture));
                DescentSimulation.FoundryKill[] captains = c.Floors.SelectMany(r => r.Kills).Where(k => !k.Horde && k.Kind == Elites[0]).ToArray();
                cols.Add(P(captains.Select(k => k.Lifetime), 50, "0.0"));
                cols.Add(captains.Count(k => k.UnderFire <= Frame + 1e-4f).ToString(CultureInfo.InvariantCulture));
                cols.Add(Share(r => r.RetortDealt));
                cols.Add(Share(r => r.ArcDealt));
                cols.Add(Share(r => r.KindleDealt));
                cols.Add(Share(r => r.FlareDealt));
                cols.Add(Share(r => r.MarkDealt));
                cols.Add(Share(r => r.DealtBySkills));
                csv.AppendLine(string.Join(",", cols));
            }
            return csv.ToString();
        }

        private static string RunCsv(List<Cell> cells)
        {
            var csv = new StringBuilder();
            csv.Append("pilot,hero,cohort,seed");
            foreach (string f in new[] { "f1", "f2", "f3", "f4" })
                csv.Append($",{f}_outcome,{f}_floor_s,{f}_death,{f}_killer,{f}_boss_s,{f}_boss_fought_s,{f}_own_boss,{f}_dealt,{f}_weapons," +
                           $"{f}_prevented,{f}_retort,{f}_arcs,{f}_kindle,{f}_flare,{f}_mark,{f}_ability_uses");
            csv.AppendLine();
            foreach (Cell c in cells)
                foreach (DescentSimulation.FoundryResult r in c.Runs)
                {
                    csv.Append(string.Join(",", c.Pilot, Quote(c.Spec.Name), c.Cohort.Name, r.Seed));
                    for (int n = 1; n <= 4; n++)
                    {
                        DescentSimulation.FoundryResult f = Nth(r, n);
                        if (f == null)
                        {
                            csv.Append(string.Concat(Enumerable.Repeat(",", 16)));
                            continue;
                        }
                        csv.Append("," + string.Join(",", f.Outcome, N(f.FloorSeconds, "0.00"),
                            f.Outcome == DescentSimulation.FoundryOutcome.Died ? Place(f) : string.Empty, Quote(f.Killer),
                            N(f.WardenSeconds, "0.00"), N(f.WardenFought, "0.00"), N(OwnOnBoss(f), "0.0"), N(Own(f), "0"), Quote(f.Weapons),
                            N(f.ArmorPrevented, "0.0"), N(f.RetortDealt, "0"), N(f.ArcDealt, "0"), N(f.KindleDealt, "0"), N(f.FlareDealt, "0"),
                            N(f.MarkDealt, "0"), f.AbilityUses));
                    }
                    csv.AppendLine();
                }
            return csv.ToString();
        }

        // ---------------------------------------------------------------------------------------------------------
        // Plumbing
        // ---------------------------------------------------------------------------------------------------------

        private static string P(IEnumerable<float> values, double p, string format = "0")
        {
            double value = FoundryBatch.Percentile(values, p);
            return double.IsNaN(value) ? "-" : value.ToString(format, CultureInfo.InvariantCulture);
        }

        private static string Min(float[] values) => values.Length == 0 ? "-" : values.Min().ToString("0", CultureInfo.InvariantCulture);

        private static string Pct(int part, int whole) =>
            whole == 0 ? "-" : (100.0 * part / whole).ToString("0", CultureInfo.InvariantCulture) + " %";

        private static string N(double value, string format) =>
            double.IsNaN(value) ? "-" : value.ToString(format, CultureInfo.InvariantCulture);

        private static string Quote(string value) => value == null ? string.Empty : "\"" + value.Replace("\"", "'") + "\"";

        private static float Float(string word) => float.Parse(word, NumberStyles.Float, CultureInfo.InvariantCulture);

        private static string[] List(string name, string fallback, char separator) =>
            (Environment.GetEnvironmentVariable(name) ?? fallback).Split(separator).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();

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
