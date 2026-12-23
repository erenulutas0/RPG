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
    // docs/73 task 29, docs/77: the whole game read once. Until now each part was measured alone; here the six-stage climb
    // runs with everything built and switched on together - the six heroes (the Riftblade and docs/69's three on the roster,
    // so the shared weapons join the pool, docs/70), skills 1-3, docs/71's placed floors with their own bosses and the
    // Astronomer, docs/72's crowds on floors 4 and 5, tiered - for four cohorts with a human's hands.
    //   WHOLE_SEEDS (2000), WHOLE_FIRST (1), WHOLE_CONFIRM (a fresh block past 2000, "<first>-<last>"), FOUNDRY_PARALLEL (9),
    //   FOUNDRY_REALISM (typical), FOUNDRY_OUT; WHOLE_COHORTS;
    //   WHOLE_LEVER (none, or words of ApplyLever's list below joined by '+': the worst five's trials, docs/82's g3h and
    //   its per-hero candidates, docs/77 section 4's pit1=, orr= and decline=, and gates-before, the game those were read on);
    //   WHOLE_HEROES (the six; or hero ids, comma-separated: a lever that touches only some heroes
    //   is read on those alone, the others' runs being today's line for line); WHOLE_TAG (the files' prefix; the lever's
    //   words by default).
    // `dotnet test` prints none of the test's own lines at its usual verbosity, and the tables are written at the end, so a
    // read says how far it is in <tag>progress.txt in FOUNDRY_OUT, a line each tenth of a cell (docs/82 section 4: a silent
    // read was taken for a hung one).
    [Explicit("docs/77 task 29: the whole climb; run it by name.")]
    public sealed class WholeClimbResearch
    {
        private static int Setting(string name, int fallback) =>
            int.TryParse(Environment.GetEnvironmentVariable(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

        internal static DescentSimulation.FoundryHero[] Heroes() => new[]
        {
            DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist(), DescentSimulation.Riftblade(),
            DescentSimulation.Bastion(), DescentSimulation.Voltwright(), DescentSimulation.Beaconkeeper()
        };

        // Everything on: NewFloorEnemiesResearch's "all" (docs/72) on docs/71's placed, tiered climb with its bosses, the
        // six heroes' roster (the shared weapons with them) and skills 1-3. `lever` tries one change (docs/77 section 6).
        internal static DescentSimulation.FoundryLevers Levers(AutopilotCohort cohort, PilotRealism realism, string lever)
        {
            DescentSimulation.FoundryLevers levers = NewFloorEnemiesResearch.Levers(cohort, DescentSimulation.PlacedFinaleFloor, realism, "all");
            levers = levers.Copy("whole" + (lever == "none" ? "" : "-" + lever));
            levers.RiftbladeOnRoster = true;
            levers.NewHeroesOnRoster = new[] { BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId };
            levers.Skills = 3;
            levers.LogsPicks = false;
            ApplyLever(levers, lever);
            return levers;
        }

        // docs/82 (docs/73 task 47): docs/70 section 7's g3h on the shipped gates - each boss's share up by about half, its
        // blow and own weapon at about 0.7 of the share ratio, so the longer fight costs what the shorter one did.
        internal const string G3hGates = "f1=15:blow=0.4:weapon=0.4;f2=13.5:blow=0.36:weapon=0.36;f3=7.2:blow=0.46:weapon=0.46";

        // ...and docs/71's g3h frame on the new floors' bosses as built at B0b's tier: section 0's ratio of the g3h share to
        // the starting one (Nine 4.7 / 3.1, the Astronomer 3.1 / 2.0, both about x1.5, as g3h raised the shipped gates) on the
        // fitted shares (NineFittedShare 3.5, AstronomerFittedShare 3.4), and section 0's 0.45 on each one's blow and own
        // weapon against its fitted one (Nine's baton 2.5, NineFittedWeaponScale, the Astronomer's sextant 1). Not fitted: docs/71
        // 11.10 left g3h's frame unread.
        internal const float G3hNineShare = 5.3f;
        internal const float G3hAstronomerShare = 5.3f;
        internal const float G3hNewFloorScale = .45f;

        // Whether the lever's words climb GloamChain (the shipped gates' shares are read through it, as NewHeroesResearch
        // and NewFloorsPlacedResearch read GATE_SHARES); today's climb is the run's own chain, as docs/77 read it.
        internal static bool ClimbsGloamChain(string lever) => Words(lever).Any(w => w == "g3h" || w == GatesBefore);

        // The game before docs/82's softer gate bosses and floor 1's softer pit (docs/82 section 9.7), whole: the five gates, the
        // pit and Sable's Bow and skills on a gate boss. Every read of docs/77 and docs/82 up to 9.6 stood on it, so each of their
        // words is read again after this one: "gates-before" is their "none", "gates-before+g3h" their "g3h". It comes first:
        // a later word replaces its part.
        internal const string GatesBefore = "gates-before";

        private static string[] Words(string lever) =>
            (lever ?? "none").Split('+').Select(w => w.Trim()).Where(w => w.Length > 0).ToArray();

        // The pool every hero draws from (docs/70).
        internal static readonly string[] SharedWeapons = { GravityAnvilRule.WeaponId, SearingLanceRule.WeaponId, EmberMineRule.WeaponId };

        private static IEnumerable<(string knob, float value)> Knobs(string text)
        {
            foreach (string part in text.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] pair = part.Split(':');
                if (pair.Length != 2)
                    throw new ArgumentException("A knob is name:value: " + part);
                yield return (pair[0].Trim(), float.Parse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture));
            }
        }

        // The trial levers, each a word, joined by '+' ("none" is the shipped game): docs/77's worst five, docs/82's g3h and its
        // per-hero gate-boss shares (HeroLever), and the game before docs/82's softer bosses (GatesBefore).
        internal static void ApplyLever(DescentSimulation.FoundryLevers levers, string lever)
        {
            foreach (string word in Words(lever))
                ApplyWord(levers, word);
        }

        private static void ApplyWord(DescentSimulation.FoundryLevers levers, string lever)
        {
            if (lever.StartsWith("sig=", StringComparison.Ordinal) || lever.StartsWith("own=", StringComparison.Ordinal) ||
                lever.StartsWith("orr=", StringComparison.Ordinal))
                return; // the hero's own: HeroLever
            // docs/77 section 4: floor 1's spill, "pit1=warning:S" (seconds of glow) and "pit1=harm:H" (the share of the hero's
            // maximum), a part not named the other floors' (0.1, as docs/77 read the word), not floor 1's own.
            if (lever.StartsWith("pit1=", StringComparison.Ordinal))
            {
                float warning = PitEruptionRule.AsBuilt.Warning, harm = PitEruptionRule.AsBuilt.HeroShare;
                foreach ((string knob, float value) in Knobs(lever.Substring(5)))
                {
                    if (knob == "warning")
                        warning = value;
                    else if (knob == "harm")
                        harm = value;
                    else
                        throw new ArgumentException("The pit's knobs are warning:S and harm:H: " + lever);
                }
                levers.PitFloorOne = new PitEruptionTuning(warning, harm);
                return;
            }
            // docs/77 section 4: the weapon the pilot never takes from a card, "decline=gravity_anvil".
            if (lever.StartsWith("decline=", StringComparison.Ordinal))
            {
                levers.DeclinesWeapon = "weapon_" + lever.Substring(8);
                if (Array.IndexOf(SharedWeapons, levers.DeclinesWeapon) < 0)
                    throw new ArgumentException("Declined weapons are the shared ones: " + lever);
                return;
            }
            if (NewFloorGate(levers, lever))
                return;
            switch (lever)
            {
                case "none":
                    return;
                case GatesBefore:
                    DescentSimulation.GatesBeforeSoftBosses(levers);
                    return;
                // docs/82: the new floors' rule clock as docs/77 read the climb (ahead of the horde's, docs/71 section 18), so
                // a read pairs with docs/77's own runs.
                case "clock-ahead":
                    levers.RuleClockFollowsHorde = false;
                    return;
                // docs/56's A/A for a change from floor 1: the game itself, one unread draw of the pilot's dice on entering
                // floor 1 (HeroSkillsDescentResearch's aa-f1).
                case "aa-f1":
                    levers.NudgeFloor = 1;
                    return;
                // docs/82: g3h on the whole climb - floors 1-3 at docs/70's shares and scales (GloamChain reads floors 2 and
                // 3's), Nine and the Astronomer at docs/71's g3h frame.
                case "g3h":
                    NewHeroesResearch.GateShares(G3hGates)(levers);
                    levers.NineHealthShare = G3hNineShare;
                    levers.NineBlowScale = G3hNewFloorScale;
                    levers.NineWeaponScale = DescentSimulation.NineFittedWeaponScale * G3hNewFloorScale;
                    levers.AstronomerHealthShare = G3hAstronomerShare;
                    levers.AstronomerBlowScale = G3hNewFloorScale;
                    levers.AstronomerWeaponScale = G3hNewFloorScale;
                    return;
                // The floor-1 Warden's fight was short of its 45-65 s band (P50 38 s): its health share, 10 then, x1.3.
                case "warden-health":
                    levers.WardenHealthShare = 10f * 1.3f;
                    return;
                // The Bastion forgives the clumsy far more than the Vanguard does (92 % against 36 %): Retort's share x0.7.
                case "retort":
                    return; // the hero's kit: HeroLever
                // The Gravity Anvil is a must-pick (+27.6 points held against not): its daze halved.
                case "anvil-daze":
                    levers.AnvilDazeSeconds = GravityAnvilRule.DazeSeconds * 0.5f;
                    return;
                default:
                    throw new ArgumentException("No such lever: " + lever);
            }
        }

        // docs/82 section 9, the fit of the new floors' g3h frame: "nine=S:H" and "astro=S:H" set a boss's health share S and
        // hold its harm at H of the rule's (its blow, and its own weapon: Nine's baton from NineFittedWeaponScale, the
        // Astronomer's sextant from 1). They follow the word whose frame they replace ("g3h+nine=4.8:0.51").
        private static bool NewFloorGate(DescentSimulation.FoundryLevers levers, string word)
        {
            bool nine = word.StartsWith("nine=", StringComparison.Ordinal);
            if (!nine && !word.StartsWith("astro=", StringComparison.Ordinal))
                return false;
            string[] pair = word.Substring(word.IndexOf('=') + 1).Split(':');
            if (pair.Length != 2)
                throw new ArgumentException("A new floor's gate is nine=SHARE:HARM or astro=SHARE:HARM: " + word);
            float share = float.Parse(pair[0], NumberStyles.Float, CultureInfo.InvariantCulture);
            float harm = float.Parse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture);
            if (nine)
            {
                levers.NineHealthShare = share;
                levers.NineBlowScale = harm;
                levers.NineWeaponScale = DescentSimulation.NineFittedWeaponScale * harm;
            }
            else
            {
                levers.AstronomerHealthShare = share;
                levers.AstronomerBlowScale = harm;
                levers.AstronomerWeaponScale = harm;
            }
            return true;
        }

        // A trial lever that lives on the hero rather than the run: Retort's share is the Bastion's kit's, and docs/82's
        // per-hero gate-boss shares are each new hero's kit's - "sig=orr:S,tess:S,sable:S" the signature's alone (the kit's
        // SignatureBossShare), "own=..." the signature's and the skills' together (SkillsBossShare too); a hero not named
        // keeps its own (Sable's 0.75 since docs/82 section 9.7, 1 for the others and, after "gates-before", for her too).
        internal static void HeroLever(DescentSimulation.FoundryHero hero, string lever)
        {
            foreach (string word in Words(lever))
            {
                if (word == GatesBefore)
                    DescentSimulation.SharesBeforeSoftBosses(hero);
                if (word == "retort" && hero.Kit != null && hero.Id == BastionRule.HeroId)
                    hero.Kit.RetortShare = BastionRule.RetortShare * 0.7f;
                // docs/77 section 4: the Bastion's body, "orr=health:H" and "orr=plate:P", each the number itself.
                if (word.StartsWith("orr=", StringComparison.Ordinal))
                {
                    foreach ((string knob, float value) in Knobs(word.Substring(4)))
                    {
                        if (knob != "health" && knob != "plate")
                            throw new ArgumentException("The Bastion's knobs are health:H and plate:P: " + word);
                        if (hero.Id != BastionRule.HeroId)
                            continue;
                        if (knob == "health")
                            hero.MaximumHealth = value;
                        else
                            hero.Kit.Armor = value;
                    }
                    continue;
                }
                bool own = word.StartsWith("own=", StringComparison.Ordinal);
                if (hero.Kit == null || !(own || word.StartsWith("sig=", StringComparison.Ordinal)))
                    continue;
                foreach (string part in word.Substring(4).Split(',', StringSplitOptions.RemoveEmptyEntries))
                {
                    string[] pair = part.Split(':');
                    if (pair.Length != 2 || !ShortNames.TryGetValue(pair[0].Trim(), out string id))
                        throw new ArgumentException("docs/82's shares are orr:S, tess:S or sable:S: " + part);
                    if (id != hero.Id)
                        continue;
                    float share = float.Parse(pair[1], NumberStyles.Float, CultureInfo.InvariantCulture);
                    hero.Kit.SignatureBossShare = share;
                    if (own)
                        hero.Kit.SkillsBossShare = share;
                }
            }
        }

        private static readonly Dictionary<string, string> ShortNames = new Dictionary<string, string>
        {
            ["orr"] = BastionRule.HeroId, ["tess"] = VoltwrightRule.HeroId, ["sable"] = BeaconkeeperRule.HeroId
        };

        internal sealed class Climb
        {
            public string Hero, Cohort, Weapons, Tomes, Killer, DeathPhase;
            public int Seed, Reached, DiedOn, Level;
            public bool Done;
            public float[] FloorSeconds = new float[DescentSimulation.PlacedFinaleFloor];
            public float[] BossSeconds = new float[DescentSimulation.PlacedFinaleFloor];
            public float Total;
            // docs/82, a floor a cell: the gate boss's health and what took it - the hero's signature (its first weapon), every
            // weapon (the signature's and the kits' passives with it), skill 1, skills 2 and 3, burns, the pit; 0 where the
            // floor has no gate boss or was never reached.
            public float[] BossHealth = new float[DescentSimulation.PlacedFinaleFloor];
            public float[] BossBySignature = new float[DescentSimulation.PlacedFinaleFloor];
            public float[] BossByWeapons = new float[DescentSimulation.PlacedFinaleFloor];
            public float[] BossByAbility = new float[DescentSimulation.PlacedFinaleFloor];
            public float[] BossBySkills = new float[DescentSimulation.PlacedFinaleFloor];
            public float[] BossByBurn = new float[DescentSimulation.PlacedFinaleFloor];
            public float[] BossByPit = new float[DescentSimulation.PlacedFinaleFloor];
            // docs/77 section 4: the first floor each weapon was offered on by a card, and the one it was taken on ("id 1", a
            // floor's gate hall and after it "id 2g"), in the order met; and what the pit did on the court's floors.
            public string Offered = "", Taken = "";
            public int[] PitSpills = new int[PitFloors];
            public int[] PitHits = new int[PitFloors];
            public float[] PitTaken = new float[PitFloors];
        }

        // Floors 1-3 play on the court, round the pit.
        private const int PitFloors = 3;

        // The new-weapon cards of a floor's offers, kept once each at the first meeting. By floor 2's gate means before its
        // gate hall: a pick there is made with the boss due or down.
        private static void NoteWeapons(DescentSimulation.FoundryResult floor, List<string> offered, List<string> taken)
        {
            if (floor.PickLog == null)
                return;
            void Note(List<string> list, string id, string at)
            {
                if (!list.Any(e => e.StartsWith(id + " ", StringComparison.Ordinal)))
                    list.Add(id + " " + at);
            }
            foreach (DescentSimulation.FoundryPick pick in floor.PickLog)
            {
                string at = floor.Floor.ToString(CultureInfo.InvariantCulture) + (pick.Room >= floor.Kinds.Length ? "g" : "");
                foreach (UpgradeOption card in pick.Offer.Choices)
                    if (card.Category == OfferCategory.NewWeapon)
                        Note(offered, card.Id, at);
                if (pick.Card != null && pick.Card.Category == OfferCategory.NewWeapon)
                    Note(taken, pick.Card.Id, at);
            }
        }

        internal static Climb Read(DescentSimulation.FoundryResult first, string hero, string cohort, int seed, string signature = null)
        {
            var climb = new Climb { Hero = hero, Cohort = cohort, Seed = seed };
            for (int i = 0; i < climb.BossSeconds.Length; i++)
            {
                climb.FloorSeconds[i] = -1f;
                climb.BossSeconds[i] = -1f;
            }
            DescentSimulation.FoundryResult last = first;
            var offered = new List<string>();
            var taken = new List<string>();
            for (DescentSimulation.FoundryResult floor = first; floor != null; floor = floor.NextFloor)
            {
                int i = floor.Floor - 1;
                if (i >= 0 && i < climb.FloorSeconds.Length)
                {
                    climb.FloorSeconds[i] = floor.FloorSeconds;
                    climb.BossSeconds[i] = floor.BossSeconds;
                    climb.BossHealth[i] = floor.WardenHealth;
                    climb.BossByWeapons[i] = floor.WardenFromWeapons;
                    climb.BossByAbility[i] = floor.WardenFromAbility;
                    climb.BossBySkills[i] = floor.WardenFromSkills;
                    climb.BossByBurn[i] = floor.WardenFromBurn;
                    climb.BossByPit[i] = floor.WardenFromPit;
                    foreach (DescentSimulation.FoundryWeaponWork work in floor.WeaponWork)
                        if (work.Id == signature)
                            climb.BossBySignature[i] += work.DealtWarden;
                }
                if (i >= 0 && i < PitFloors)
                {
                    climb.PitSpills[i] = floor.Eruptions;
                    climb.PitHits[i] = floor.EruptionsOnHero;
                    climb.PitTaken[i] = floor.TakenFromPit;
                }
                NoteWeapons(floor, offered, taken);
                climb.Total += floor.FloorSeconds;
                climb.Reached = floor.Floor;
                last = floor;
            }
            climb.Done = last.Floor == DescentSimulation.PlacedFinaleFloor && last.Cleared;
            if (last.Outcome == DescentSimulation.FoundryOutcome.Died)
            {
                climb.DiedOn = last.Floor;
                climb.Killer = last.Killer ?? "(unknown)";
                climb.DeathPhase = last.DeathPhase ?? "";
            }
            climb.Level = last.Level;
            climb.Weapons = last.Weapons ?? "";
            climb.Tomes = last.Tomes ?? "";
            climb.Offered = string.Join(", ", offered);
            climb.Taken = string.Join(", ", taken);
            return climb;
        }

        [Test]
        public void TheWholeClimb()
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            int seeds = Setting("WHOLE_SEEDS", 2000);
            int first = Setting("WHOLE_FIRST", 1);
            // docs/56 rule 1: explore on seeds 1-2000; a confirmation reads one fresh block once, named in WHOLE_CONFIRM as
            // "<first>-<last>" (the block docs/56 section 10 records) - today, the A/A (aa-f1) and at most two candidates,
            // each its own run on the same block (docs/82 section 4).
            string confirm = Environment.GetEnvironmentVariable("WHOLE_CONFIRM");
            if (string.IsNullOrEmpty(confirm))
                Assert.That(first >= 1 && first + seeds - 1 <= 2000, Is.True, "an exploration: seeds 1-2000 only (docs/56 rule 1); a confirmation names its block in WHOLE_CONFIRM");
            else
            {
                Assert.That(confirm, Is.EqualTo($"{first}-{first + seeds - 1}"), "The confirmation reads exactly the block it names.");
                Assert.That(first, Is.GreaterThan(2000), "A confirmation block is fresh: past the exploration seeds.");
            }
            string realismWord = Environment.GetEnvironmentVariable("FOUNDRY_REALISM") ?? "typical";
            PilotRealism realism = realismWord == "none" ? null : PilotRealism.Named(realismWord);
            string cohortWord = Environment.GetEnvironmentVariable("WHOLE_COHORTS") ?? "careful,standing,first-card,clumsy";
            List<AutopilotCohort> cohorts = AutopilotCohort.Cohorts.Where(c => cohortWord.Split(',').Select(w => w.Trim()).Contains(c.Name)).ToList();
            string lever = Environment.GetEnvironmentVariable("WHOLE_LEVER") ?? "none";
            string heroWord = Environment.GetEnvironmentVariable("WHOLE_HEROES");
            var options = new ParallelOptions { MaxDegreeOfParallelism = Setting("FOUNDRY_PARALLEL", 9) };
            int[] seedList = FoundryBatch.Seeds(first, seeds);
            string output = Environment.GetEnvironmentVariable("FOUNDRY_OUT") ?? Path.Combine(TestContext.CurrentContext.TestDirectory, "whole-climb");
            Directory.CreateDirectory(output);
            string tag = Environment.GetEnvironmentVariable("WHOLE_TAG") ?? (lever == "none" ? "" : lever + "-");
            string progress = Path.Combine(output, tag + "progress.txt");
            File.WriteAllText(progress, $"seeds {first}-{first + seeds - 1}, {options.MaxDegreeOfParallelism} threads\n");
            var climbs = new List<Climb>();
            var thrown = new List<string>();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            bool gloam = ClimbsGloamChain(lever);
            foreach (DescentSimulation.FoundryHero hero in Heroes().Where(h => string.IsNullOrWhiteSpace(heroWord) ||
                                                                               heroWord.Split(',').Select(w => w.Trim()).Contains(h.Id)))
            foreach (AutopilotCohort cohort in cohorts)
            {
                HeroLever(hero, lever);
                DescentSimulation.FoundryLevers levers = Levers(cohort, realism, lever);
                levers.LogsPicks = true; // accounting only; read into the climb's row and let go
                var played = new Climb[seedList.Length];
                int ended = 0;
                // docs/82: a climb that throws is listed in the report and left out of every table, never lost silently - one
                // of docs/82's reads met OpenMap.PlacePack's "too little separated floor" (the Vanguard's first-card seed 1706,
                // a real spot on the Observatory, since fixed: section 2). A reader pairing two files drops that seed's climbs
                // from both.
                Parallel.For(0, seedList.Length, options, i =>
                {
                    try
                    {
                        played[i] = Read(
                            DescentSimulation.RunFoundry(hero, seedList[i], levers, gloam ? DescentSimulation.GloamChain(levers) : null),
                            hero.Id, cohort.Name, seedList[i], hero.Weapon.Id);
                    }
                    catch (Exception e) when (!(e is OutOfMemoryException))
                    {
                        lock (thrown)
                            thrown.Add($"{hero.Id} {cohort.Name} seed {seedList[i]}: {e.GetType().Name}: {e.Message}");
                    }
                    lock (played)
                        if (++ended % Math.Max(1, seedList.Length / 10) == 0 || ended == seedList.Length)
                            Say(progress, $"{hero.Name} {cohort.Name}: {ended} of {seedList.Length} climbs, {watch.Elapsed.TotalMinutes:0.0} min\n");
                });
                climbs.AddRange(played.Where(c => c != null));
                TestContext.Progress.WriteLine($"{hero.Name} {cohort.Name}: {watch.Elapsed.TotalMinutes:0.0} min");
            }
            File.WriteAllText(Path.Combine(output, tag + "whole-climb.csv"), Csv(climbs));
            File.WriteAllText(Path.Combine(output, tag + "whole-climb.md"), Report(climbs, cohorts, first, seeds, realismWord, lever, watch.Elapsed.TotalMinutes) +
                (thrown.Count == 0 ? "" : "#### Climbs that threw (left out of every table)\n\n" + string.Join("\n", thrown.OrderBy(t => t, StringComparer.Ordinal).Select(t => "- " + t)) + "\n"));
            foreach (string t in thrown)
                TestContext.Progress.WriteLine("THREW " + t);
            Assert.That(climbs.Count, Is.GreaterThan(0));
        }

        // Someone may be looking at the file as it is written: a line lost costs less than the read.
        internal static void Say(string progress, string line)
        {
            try
            {
                File.AppendAllText(progress, line);
            }
            catch (IOException)
            {
            }
        }

        private static string Csv(List<Climb> climbs)
        {
            // docs/82's columns after docs/77's, so a reader of the old ones reads them where they were: a floor with a gate
            // boss (1-5) its health and what took it.
            int gates = DescentSimulation.PlacedFinaleFloor - 1;
            var csv = new StringBuilder("hero,cohort,seed,done,reached,died_on,killer,phase,level,total_s," +
                                        string.Join(",", Enumerable.Range(1, DescentSimulation.PlacedFinaleFloor).Select(f => $"floor{f}_s,boss{f}_s")) +
                                        ",weapons,tomes," +
                                        string.Join(",", Enumerable.Range(1, gates).Select(f => $"boss{f}_hp,boss{f}_sig,boss{f}_weapons,boss{f}_skill1,boss{f}_skills,boss{f}_burn,boss{f}_pit")) +
                                        "," + string.Join(",", Enumerable.Range(1, PitFloors).Select(f => $"pit{f}_spills,pit{f}_hits,pit{f}_taken")) + ",weapons_offered,weapons_taken" +
                                        "\n");
            foreach (Climb c in climbs)
            {
                csv.Append($"{c.Hero},{c.Cohort},{c.Seed},{(c.Done ? 1 : 0)},{c.Reached},{c.DiedOn},{c.Killer},{c.DeathPhase},{c.Level},{c.Total:0.0},");
                csv.Append(string.Join(",", Enumerable.Range(0, DescentSimulation.PlacedFinaleFloor).Select(i => $"{c.FloorSeconds[i]:0.0},{c.BossSeconds[i]:0.0}")));
                csv.Append($",\"{c.Weapons}\",\"{c.Tomes}\",");
                csv.Append(string.Join(",", Enumerable.Range(0, gates).Select(i =>
                    $"{c.BossHealth[i]:0},{c.BossBySignature[i]:0},{c.BossByWeapons[i]:0},{c.BossByAbility[i]:0},{c.BossBySkills[i]:0},{c.BossByBurn[i]:0},{c.BossByPit[i]:0}")));
                // docs/77 section 4's, after docs/82's.
                csv.Append("," + string.Join(",", Enumerable.Range(0, PitFloors).Select(i => $"{c.PitSpills[i]},{c.PitHits[i]},{c.PitTaken[i]:0.0}")));
                csv.Append($",\"{c.Offered}\",\"{c.Taken}\"");
                csv.Append('\n');
            }
            return csv.ToString();
        }

        private static string P(double share) => (share * 100).ToString("0.0", CultureInfo.InvariantCulture) + " %";

        private static string T(double seconds) => seconds < 0 ? "-" : $"{(int)(seconds / 60)}:{(int)(seconds % 60):00}";

        private static double Quantile(List<float> values, double q)
        {
            if (values.Count == 0)
                return -1;
            values.Sort();
            return values[Math.Min(values.Count - 1, (int)(q * values.Count))];
        }

        private static string Report(List<Climb> climbs, List<AutopilotCohort> cohorts, int first, int seeds, string realism, string lever, double minutes)
        {
            var md = new StringBuilder();
            string[] heroes = climbs.Select(c => c.Hero).Distinct().ToArray();
            md.AppendLine($"Seeds {first}-{first + seeds - 1}, {heroes.Length} heroes x {cohorts.Count} cohorts, {realism} hands, lever `{lever}`: " +
                          $"{climbs.Count:N0} climbs in {minutes:0} minutes.").AppendLine();

            md.AppendLine("#### Completion (the finale cleared)").AppendLine();
            md.AppendLine("| Hero | " + string.Join(" | ", cohorts.Select(c => c.Name)) + " | all |");
            md.AppendLine("|---|" + string.Join("|", cohorts.Select(_ => "---")) + "|---|");
            foreach (string hero in heroes)
            {
                var mine = climbs.Where(c => c.Hero == hero).ToList();
                md.AppendLine($"| {hero} | " + string.Join(" | ", cohorts.Select(co => P(mine.Where(c => c.Cohort == co.Name).Average(c => c.Done ? 1.0 : 0.0)))) +
                              $" | {P(mine.Average(c => c.Done ? 1.0 : 0.0))} |");
            }
            md.AppendLine();

            md.AppendLine("#### Where the climbs end: deaths by floor, of all climbs").AppendLine();
            md.AppendLine("| Cohort | " + string.Join(" | ", Enumerable.Range(1, DescentSimulation.PlacedFinaleFloor).Select(f => $"floor {f}")) + " | timed out or stopped | done |");
            md.AppendLine("|---|" + string.Join("|", Enumerable.Range(1, DescentSimulation.PlacedFinaleFloor).Select(_ => "---")) + "|---|---|");
            foreach (AutopilotCohort co in cohorts)
            {
                var mine = climbs.Where(c => c.Cohort == co.Name).ToList();
                md.AppendLine($"| {co.Name} | " + string.Join(" | ", Enumerable.Range(1, DescentSimulation.PlacedFinaleFloor).Select(f => P(mine.Count(c => c.DiedOn == f) / (double)mine.Count))) +
                              $" | {P(mine.Count(c => !c.Done && c.DiedOn == 0) / (double)mine.Count)} | {P(mine.Count(c => c.Done) / (double)mine.Count)} |");
            }
            md.AppendLine();

            md.AppendLine("#### The ten deadliest killers (all deaths)").AppendLine();
            var deaths = climbs.Where(c => c.DiedOn > 0).ToList();
            md.AppendLine("| Killer | Deaths | Share | Floors |");
            md.AppendLine("|---|---|---|---|");
            foreach (var k in deaths.GroupBy(c => c.Killer).OrderByDescending(g => g.Count()).Take(10))
                md.AppendLine($"| {k.Key} | {k.Count():N0} | {P(k.Count() / (double)Math.Max(1, deaths.Count))} | " +
                              string.Join(", ", k.GroupBy(c => c.DiedOn).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count()}")) + " |");
            md.AppendLine();

            md.AppendLine("#### Lengths: floors (cleared) and boss fights, P50 / P90").AppendLine();
            md.AppendLine("| Floor | Floor P50 / P90 | Boss P50 / P90 | Cleared |");
            md.AppendLine("|---|---|---|---|");
            for (int f = 0; f < DescentSimulation.PlacedFinaleFloor; f++)
            {
                var floors = climbs.Where(c => c.Reached > f + 1 || (c.Reached == f + 1 && c.Done)).Select(c => c.FloorSeconds[f]).Where(s => s >= 0).ToList();
                var bosses = climbs.Where(c => c.Reached > f + 1 || (c.Reached == f + 1 && c.Done)).Select(c => c.BossSeconds[f]).Where(s => s >= 0).ToList();
                md.AppendLine($"| {f + 1} | {T(Quantile(floors, 0.5))} / {T(Quantile(floors, 0.9))} | {T(Quantile(bosses, 0.5))} / {T(Quantile(bosses, 0.9))} | {floors.Count:N0} |");
            }
            var whole = climbs.Where(c => c.Done).Select(c => c.Total).ToList();
            md.AppendLine().AppendLine($"The whole climb, done ones: P50 {T(Quantile(whole, 0.5))}, P90 {T(Quantile(whole, 0.9))}.").AppendLine();

            // docs/82: the gate fights by hero and cohort - the band (45-65 s) is read per hero, the careful row first.
            md.AppendLine("#### Gate fights by hero and cohort, P50 s (share of the felled fights in 45-65 s)").AppendLine();
            md.AppendLine("| Hero | Cohort | " + string.Join(" | ", Enumerable.Range(1, DescentSimulation.PlacedFinaleFloor - 1).Select(f => $"floor {f}")) + " |");
            md.AppendLine("|---|---|" + string.Join("|", Enumerable.Range(1, DescentSimulation.PlacedFinaleFloor - 1).Select(_ => "---")) + "|");
            foreach (string hero in heroes)
            foreach (AutopilotCohort co in cohorts)
            {
                var mine = climbs.Where(c => c.Hero == hero && c.Cohort == co.Name).ToList();
                md.AppendLine($"| {hero} | {co.Name} | " + string.Join(" | ", Enumerable.Range(0, DescentSimulation.PlacedFinaleFloor - 1).Select(f =>
                {
                    var fights = mine.Where(c => c.Reached > f + 1 || (c.Reached == f + 1 && c.Done)).Select(c => c.BossSeconds[f]).Where(x => x >= 0).ToList();
                    return fights.Count == 0 ? "-" : $"{Quantile(fights, 0.5):0.0} ({P(fights.Count(x => x >= 45f && x <= 65f) / (double)fights.Count)})";
                })) + " |");
            }
            md.AppendLine();

            md.AppendLine("#### Weapons and tomes held at the end, and winning").AppendLine();
            md.AppendLine("| Held | Climbs holding it | Their completion | Climbs without | Their completion | Gap |");
            md.AppendLine("|---|---|---|---|---|---|");
            foreach ((string name, Func<Climb, string> field) in new (string, Func<Climb, string>)[] { ("weapon", c => c.Weapons), ("tome", c => c.Tomes) })
            {
                var items = climbs.SelectMany(c => Items(field(c))).Distinct().OrderBy(x => x, StringComparer.Ordinal);
                foreach (string item in items)
                {
                    var with = climbs.Where(c => Items(field(c)).Contains(item)).ToList();
                    var without = climbs.Where(c => !Items(field(c)).Contains(item)).ToList();
                    if (with.Count < 50 || without.Count == 0)
                        continue;
                    double a = with.Average(c => c.Done ? 1.0 : 0.0), b = without.Average(c => c.Done ? 1.0 : 0.0);
                    md.AppendLine($"| {name} {item} | {with.Count:N0} | {P(a)} | {without.Count:N0} | {P(b)} | {((a - b) * 100).ToString("+0.0;-0.0", CultureInfo.InvariantCulture)} |");
                }
            }
            md.AppendLine();
            return md.ToString();
        }

        // The ids in a result's "id level, id level" text.
        private static HashSet<string> Items(string text) =>
            new HashSet<string>((text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim().Split(' ')[0]).Where(p => p.Length > 0));
    }
}
