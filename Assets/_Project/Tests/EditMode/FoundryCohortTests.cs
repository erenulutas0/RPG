using System;
using System.Collections.Generic;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;
using NUnit.Framework.Constraints;

namespace Cryptforge.Tests
{
    // The autopilot's cohorts on the foundry floor (AutopilotCohort, as DescentSimulation.FoundryLevers.Cohort): with no
    // lever the careful pilot plays, and each cohort changes what it says it changes - on the same seeds, as docs/40
    // section 9.4 pairs its bots - and the batch report's cohort section (FoundryCohorts) has a row for each. Balance is
    // not pinned here: how often a cohort clears is the batch report's (Tools/CombatChecks/FoundryBatchReport.cs,
    // FOUNDRY_COHORTS=1).
    public sealed class FoundryCohortTests
    {
        // Two of the Editor measurement's seeds, as FoundrySimulationTests reads them; the cohorts' batches play the first,
        // down to floor 2 after a floor-1 clear.
        private static readonly int[] Seeds = { 11, 33 };
        private List<(AutopilotCohort Cohort, FoundryBatch.Batch[] Batches)> _cohorts;

        [OneTimeSetUp]
        public void RunTheCohorts() => _cohorts = FoundryCohorts.Run(Heroes(), new[] { Seeds[0] }, 2, floors: 2);

        private static DescentSimulation.FoundryHero[] Heroes() =>
            new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() };

        // The cohort's run of the first seed for the hero at index h of Heroes().
        private DescentSimulation.FoundryResult Played(AutopilotCohort cohort, int h) =>
            _cohorts.First(c => c.Cohort == cohort).Batches[h].Runs[0];

        private static DescentSimulation.FoundryResult Run(DescentSimulation.FoundryHero hero, int seed,
            AutopilotCohort cohort, Action<string> trace = null) =>
            DescentSimulation.RunFoundry(hero, seed, FoundryCohorts.Levers(cohort), trace: trace);

        // The cohort's run with its picks logged (FoundryLevers.LogsPicks: accounting only, the run is the same).
        private static DescentSimulation.FoundryResult Logged(DescentSimulation.FoundryHero hero, int seed, AutopilotCohort cohort)
        {
            DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort).Copy("logged " + cohort.Name);
            levers.LogsPicks = true;
            return DescentSimulation.RunFoundry(hero, seed, levers);
        }

        private static AutopilotCohort CarefulLess(AutopilotCohort.Habit habit) =>
            new AutopilotCohort("careful less " + habit, AutopilotCohort.Habit.All & ~habit);

        // With no lever the careful pilot plays; a careful cohort built anew - the pilot reads the habits, not the name -
        // plays the very same floor, and so does the cohorts' batch, which went on down to floor 2 after it. When the
        // cohorts came in, the default played seeds 1-200 of both heroes exactly as the careful pilot of 7946396 had, every
        // column of the batch's CSV alike.
        [Test]
        public void WithNoLeverTheCarefulPilotPlays()
        {
            Assert.That(new DescentSimulation.FoundryLevers().Cohort, Is.SameAs(AutopilotCohort.Careful));
            Assert.That(FoundryBatch.Shipped().Cohort, Is.SameAs(AutopilotCohort.Careful));
            var anew = new AutopilotCohort("careful, anew", AutopilotCohort.Habit.All);
            DescentSimulation.FoundryHero[] heroes = Heroes();
            for (int h = 0; h < heroes.Length; h++)
            {
                DescentSimulation.FoundryResult plain = DescentSimulation.RunFoundry(heroes[h], Seeds[0]);
                foreach (DescentSimulation.FoundryResult careful in new[] { Played(AutopilotCohort.Careful, h), Run(heroes[h], Seeds[0], anew) })
                {
                    string where = $"{heroes[h].Name}, {careful.Levers}";
                    Assert.That(careful.Outcome, Is.EqualTo(plain.Outcome), where);
                    Assert.That(careful.FloorSeconds, Is.EqualTo(plain.FloorSeconds), where);
                    Assert.That(careful.RoomSeconds, Is.EqualTo(plain.RoomSeconds), where);
                    Assert.That(careful.Picks, Is.EqualTo(plain.Picks), where);
                    Assert.That(careful.HordeKills, Is.EqualTo(plain.HordeKills), where);
                    Assert.That(careful.WaveKills, Is.EqualTo(plain.WaveKills), where);
                    Assert.That(careful.HeroHealth, Is.EqualTo(plain.HeroHealth), where);
                    Assert.That(careful.BossSeconds, Is.EqualTo(plain.BossSeconds), where);
                    Assert.That(careful.DropsCollected, Is.EqualTo(plain.DropsCollected), where);
                    Assert.That((careful.KiteSeconds, careful.EscapeSeconds, careful.ShelterSeconds, careful.LureSeconds),
                        Is.EqualTo((plain.KiteSeconds, plain.EscapeSeconds, plain.ShelterSeconds, plain.LureSeconds)), where);
                    Assert.That((careful.AbilityUses, careful.SlamHits, careful.EruptionsOnHero),
                        Is.EqualTo((plain.AbilityUses, plain.SlamHits, plain.EruptionsOnHero)), where);
                }
            }
        }

        // docs/41 step 5's standing policy: not a step of kiting, and every other habit kept - on this seed it leaves each
        // of the Warden's marks (no slam lands), shelters from the spills and is burnt by none, draws the node fights to
        // the rim, fires its ability and fills its weapon slots.
        [Test]
        public void TheStandingCohortNeverKitesAndKeepsEveryOtherHabit()
        {
            DescentSimulation.FoundryHero[] heroes = Heroes();
            for (int h = 0; h < heroes.Length; h++)
            {
                DescentSimulation.FoundryResult careful = Played(AutopilotCohort.Careful, h);
                DescentSimulation.FoundryResult standing = Played(AutopilotCohort.Standing, h);
                string where = heroes[h].Name;
                Assert.That(careful.KiteSeconds, Is.GreaterThan(0f), where + ": the careful pilot kites");
                Assert.That(standing.KiteSeconds, Is.Zero, where);
                Assert.That(standing.LevelAtGate, Is.GreaterThan(0), where + ": it met the Warden");
                Assert.That(standing.EscapeSeconds, Is.GreaterThan(0f), where + ": it leaves the marks");
                Assert.That(standing.SlamHits, Is.Zero, where);
                Assert.That(standing.ShelterSeconds, Is.GreaterThan(0f), where + ": it shelters from the spills");
                Assert.That(standing.EruptionsOnHero, Is.LessThanOrEqualTo(1), where);
                Assert.That(standing.LureSeconds, Is.GreaterThan(0f), where);
                Assert.That(standing.AbilityUses, Is.GreaterThan(0), where);
                Assert.That(standing.WeaponsAtGate, Is.EqualTo(WeaponLoadout.MaxSlots), where);
            }
        }

        // docs/41 step 5's first-card picker: every offer's first card; and until an offer whose best scored card was not
        // its first, the careful pilot's very floor - the two traces part at a pick, alike frame for frame before it.
        [Test]
        public void TheFirstCardCohortTakesEachFirstCardAndPartsFromTheCarefulPilotOnlyAtAPick()
        {
            foreach (DescentSimulation.FoundryHero hero in Heroes())
            {
                var careful = new List<string>();
                DescentSimulation.RunFoundry(hero, Seeds[0], trace: careful.Add);
                var first = new List<string>();
                Run(hero, Seeds[0], AutopilotCohort.FirstCard, first.Add);
                AssertEveryPickIsTheFirstCard(first, hero.Name);
                int part = 0;
                while (part < careful.Count && part < first.Count && careful[part] == first[part])
                    part++;
                Assert.That(part, Is.LessThan(Math.Min(careful.Count, first.Count)), hero.Name + ": the two floors part");
                Assert.That(Event(first[part]), Is.EqualTo("upgrade_selected"), $"{hero.Name}: they part at '{first[part]}'");
                Assert.That(Event(careful[part]), Is.EqualTo("upgrade_selected"), $"{hero.Name}: they part at '{careful[part]}'");
            }
        }

        // The pilot before 2026-11-04's fixes: the spills burn it again and again - the careful pilot at most once a floor
        // (FoundrySimulationTests.TheAutopilotWaitsOutThePitsGlowingBand) - and it never chooses a third weapon over another
        // card, the careful pilot fills three. Each of those two fixes undone alone does the same; the three footwork fixes'
        // two ways are AutopilotCohortTests'. With the open catalogue it never held three: after its second weapon one new
        // weapon was left to show. Under the weapon roster (docs/63 section 15) three or four are, so an offer can show nothing
        // but new weapons, and from such an offer it takes one (AssertNoThirdWeaponChosen). When the cohorts came in, the clumsy cohort played seeds 1-200 of both heroes exactly as
        // main d6664d2's pilot had, every column of the batch's CSV alike; since 2026-11-10 it scores its cards as the
        // careful pilot does now (AutopilotCohort.CardScore). With those cards a clumsy Vanguard can die in the second
        // hall, burnt once or twice by then, and Unity's runtime plays a seed apart from .NET's, so the burns are read over
        // the Editor measurement's six seeds a hero rather than seed by seed (2026-11-11: on .NET the clumsy pilot was
        // burnt 29 / 41 times over them, Vanguard / Ilya, the pilot that walks into the glow 46 / 34, the careful one 1 / 0).
        private static readonly int[] SpillSeeds = { 11, 22, 33, 44, 55, 66 };

        [Test]
        public void TheClumsyCohortIsBurntByTheSpillsAndNeverChoosesAThirdWeapon()
        {
            AutopilotCohort glow = CarefulLess(AutopilotCohort.Habit.KeepsOutOfTheGlow);
            AutopilotCohort weapons = CarefulLess(AutopilotCohort.Habit.FillsWeaponSlots);
            DescentSimulation.FoundryHero[] heroes = Heroes();
            for (int h = 0; h < heroes.Length; h++)
            {
                int clumsyBurns = 0, glowBurns = 0, carefulBurns = 0, clumsyAgain = 0, glowAgain = 0;
                var each = new List<string>();
                foreach (int seed in SpillSeeds)
                {
                    string where = $"{heroes[h].Name} seed {seed}";
                    DescentSimulation.FoundryResult clumsy = seed == Seeds[0]
                        ? Played(AutopilotCohort.Clumsy, h)
                        : Run(heroes[h], seed, AutopilotCohort.Clumsy);
                    AssertNoThirdWeaponChosen(Logged(heroes[h], seed, AutopilotCohort.Clumsy), where);
                    DescentSimulation.FoundryResult glowing = Run(heroes[h], seed, glow);
                    AssertNoThirdWeaponChosen(Logged(heroes[h], seed, weapons), where + ", " + weapons.Name);
                    DescentSimulation.FoundryResult careful = DescentSimulation.RunFoundry(heroes[h], seed);
                    clumsyBurns += clumsy.EruptionsOnHero;
                    glowBurns += glowing.EruptionsOnHero;
                    carefulBurns += careful.EruptionsOnHero;
                    if (clumsy.EruptionsOnHero > 1)
                        clumsyAgain++;
                    if (glowing.EruptionsOnHero > 1)
                        glowAgain++;
                    each.Add($"{seed}: {clumsy.EruptionsOnHero} ({clumsy.Outcome}) / {glowing.EruptionsOnHero} / {careful.EruptionsOnHero}");
                }
                string all = heroes[h].Name + " - clumsy / " + glow.Name + " / careful: " + string.Join(", ", each);
                Assert.That(clumsyAgain, Is.GreaterThanOrEqualTo(SpillSeeds.Length - 2), all);
                Assert.That(glowAgain, Is.GreaterThanOrEqualTo(SpillSeeds.Length - 2), all);
                Assert.That(clumsyBurns, Is.GreaterThanOrEqualTo(2 * SpillSeeds.Length), all);
                Assert.That(glowBurns, Is.GreaterThanOrEqualTo(2 * SpillSeeds.Length), all);
                Assert.That(carefulBurns, Is.LessThanOrEqualTo(SpillSeeds.Length), all);
            }
        }

        // A pilot that wants two weapons (AutopilotCohort.WeaponsWanted) takes a third only from an offer that shows nothing
        // but new weapons: never over a tome, a line or a hero card.
        private static void AssertNoThirdWeaponChosen(DescentSimulation.FoundryResult run, string where)
        {
            Assert.That(run.WeaponWork.Count, Is.LessThanOrEqualTo(WeaponLoadout.MaxSlots), where);
            foreach (DescentSimulation.FoundryPick pick in run.PickLog)
                if (pick.WeaponsHeld >= 2 && pick.Card != null && pick.Card.Category == OfferCategory.NewWeapon)
                    Assert.That(pick.Offer.Choices.All(c => c.Category == OfferCategory.NewWeapon), Is.True,
                        $"{where}: a third weapon chosen over another card ({run.Weapons})");
        }

        // The step-in (AutopilotCohort.Habit.StepsIn, FootworkRule.StepIn; docs/41, status 2026-11-11): started with the
        // Daggers, the careful and first-card Vanguards hold an elite room's Captain at the Daggers' reach over the Editor
        // measurement's six seeds; the standing, clumsy and auto-farmer Vanguards never do. Read over the seeds, not seed by
        // seed (Unity's runtime plays a seed apart from .NET's).
        [Test]
        public void TheCarefulPilotsStepInOnACaptainWithTheDaggersAndNoOtherCohortDoes()
        {
            DescentSimulation.FoundryHero hero = DescentSimulation.Vanguard();
            hero.Weapon = DescentSimulation.Daggers();
            foreach (AutopilotCohort cohort in AutopilotCohort.Cohorts)
            {
                float stepped = 0f;
                foreach (int seed in SpillSeeds)
                    stepped += Run(hero, seed, cohort).StepInSeconds;
                if (cohort == AutopilotCohort.Careful || cohort == AutopilotCohort.FirstCard)
                    Assert.That(stepped, Is.GreaterThan(0f), cohort.Name + " steps in");
                else
                    Assert.That(stepped, Is.Zero, cohort.Name + " plays as before the step-in");
            }
        }

        // docs/40 9.4's Auto Farmer walks the floor - to the halls, the altars and the drops beside its way - and does
        // nothing else: not a step of kiting, leaving a mark, sheltering or luring, never its ability, every offer's first
        // card. So each of the Warden's slams it meets lands. The slams are read over the six spill seeds: under the weapon
        // roster (docs/63 section 15) the Vanguard's farmer no longer reaches the gate on seed 11.
        [Test]
        public void TheAutoFarmerWalksTheFloorAndDoesNothingElse()
        {
            DescentSimulation.FoundryHero[] heroes = Heroes();
            for (int h = 0; h < heroes.Length; h++)
            {
                var trace = new List<string>();
                DescentSimulation.FoundryResult farmer = Run(heroes[h], Seeds[0], AutopilotCohort.AutoFarmer, trace.Add);
                string where = heroes[h].Name;
                Assert.That(farmer.FloorSeconds, Is.EqualTo(Played(AutopilotCohort.AutoFarmer, h).FloorSeconds), where + ": traced or not");
                Assert.That((farmer.KiteSeconds, farmer.EscapeSeconds, farmer.ShelterSeconds, farmer.LureSeconds),
                    Is.EqualTo((0f, 0f, 0f, 0f)), where);
                Assert.That(farmer.AbilityUses, Is.Zero, where);
                AssertEveryPickIsTheFirstCard(trace, where);
                Assert.That(farmer.WalkSeconds[1], Is.GreaterThan(0f), where + ": it walks to the halls");
                Assert.That(farmer.AltarsTaken, Is.GreaterThan(0), where);
                Assert.That(farmer.DropsCollected, Is.GreaterThan(0), where);
                int slams = 0;
                foreach (int seed in SpillSeeds)
                {
                    DescentSimulation.FoundryResult run = seed == Seeds[0] ? farmer : Run(heroes[h], seed, AutopilotCohort.AutoFarmer);
                    Assert.That(run.SlamHits, Is.EqualTo(run.Slams), $"{where} seed {seed}: every slam it met landed");
                    slams += run.Slams;
                }
                Assert.That(slams, Is.GreaterThan(0), where + ": it met the Warden");
            }
        }

        // The batch report's section: every cohort in AutopilotCohort's order, each with a batch a hero on the same seeds,
        // and a row a cohort and hero in its table, paired with the careful pilot's seed for seed.
        [Test]
        public void TheReportsSectionHasARowForEachCohortAndHero()
        {
            Assert.That(_cohorts.Select(c => c.Cohort), Is.EqualTo(AutopilotCohort.Cohorts));
            foreach ((AutopilotCohort cohort, FoundryBatch.Batch[] batches) in _cohorts)
            {
                Assert.That(batches.Select(b => b.Hero.Id), Is.EqualTo(Heroes().Select(hero => hero.Id)), cohort.Name);
                Assert.That(batches.All(b => b.Levers.Cohort == cohort && b.Runs.Select(r => r.Seed).SequenceEqual(new[] { Seeds[0] })),
                    Is.True, cohort.Name);
            }

            string section = FoundryCohorts.Section(_cohorts);
            Assert.That(section, Does.StartWith("## The autopilot's cohorts"));
            string[] rows = section.Split('\n').Where(line => line.StartsWith("| ", StringComparison.Ordinal)).ToArray();
            foreach (AutopilotCohort cohort in AutopilotCohort.Cohorts)
            foreach (DescentSimulation.FoundryHero hero in Heroes())
            {
                string[] cells = rows.Select(line => line.Split('|').Select(c => c.Trim()).ToArray())
                    .Where(c => c.Length > 3 && c[1] == cohort.Name && c[2] == hero.Name).ToArray()[0];
                Assert.That(cells.Length, Is.EqualTo(13), $"{cohort.Name} {hero.Name}: eleven columns");
                Assert.That(cells[3], Does.Match(@"^[01] \(\d+%\)$"), $"{cohort.Name} {hero.Name}: cleared");
                IResolveConstraint paired = cohort == AutopilotCohort.Careful
                    ? (IResolveConstraint)Is.EqualTo("-")
                    : Does.Match(@"^\d+ / \d+ / \d+$");
                Assert.That(cells[11], paired, $"{cohort.Name} {hero.Name}: paired with careful");
            }
        }

        // With floor 2 on (FoundryLevers.Floors), every cohort goes down after a floor-1 clear, and only then, and plays
        // floor 2 in the same hands - the careful pilot kites there, a cohort that does not kite no more than on floor 1,
        // one without its ability never fires it - and the section reads floor 2 a row a cohort and hero.
        [Test]
        public void EachCohortGoesDownToFloorTwoInItsOwnHands()
        {
            DescentSimulation.FoundryHero[] heroes = Heroes();
            var wentDown = new HashSet<AutopilotCohort>();
            foreach ((AutopilotCohort cohort, FoundryBatch.Batch[] batches) in _cohorts)
            foreach (FoundryBatch.Batch b in batches)
            foreach (DescentSimulation.FoundryResult run in b.Runs)
            {
                string where = $"{cohort.Name} {b.Hero.Name} seed {run.Seed}";
                Assert.That(run.NextFloor != null, Is.EqualTo(run.Cleared), where + ": down after a clear, and only then");
                DescentSimulation.FoundryResult two = run.NextFloor;
                if (two == null)
                    continue;
                wentDown.Add(cohort);
                Assert.That(two.Floor, Is.EqualTo(2), where);
                if (cohort == AutopilotCohort.Careful)
                    Assert.That(two.KiteSeconds, Is.GreaterThan(0f), where + ": the careful pilot kites on floor 2");
                if (!cohort.Kites)
                    Assert.That(two.KiteSeconds, Is.Zero, where);
                if (!cohort.UsesTheAbility)
                    Assert.That(two.AbilityUses, Is.Zero, where);
            }
            Assert.That(wentDown.Contains(AutopilotCohort.Careful), Is.True, "the careful pilot went down on this seed");
            Assert.That(wentDown.Contains(AutopilotCohort.Standing), Is.True, "the standing cohort went down on this seed");

            string section = FoundryCohorts.Section(_cohorts);
            int floorTwo = section.IndexOf("### Floor 2", StringComparison.Ordinal);
            Assert.That(floorTwo, Is.GreaterThan(0), "a floor-2 table");
            string[] rows = section.Substring(floorTwo).Split('\n')
                .Where(line => line.StartsWith("| ", StringComparison.Ordinal) && !line.StartsWith("| Cohort ", StringComparison.Ordinal))
                .ToArray();
            Assert.That(rows.Length, Is.EqualTo(AutopilotCohort.Cohorts.Count * heroes.Length), "a row a cohort and hero");
        }

        // The trace's event name: "12.345 upgrade_selected ..." is upgrade_selected.
        private static string Event(string line)
        {
            string[] words = line.Split(' ');
            return words.Length > 1 ? words[1] : string.Empty;
        }

        // Every upgrade_selected names the first card of the upgrade_offered before it.
        private static void AssertEveryPickIsTheFirstCard(List<string> trace, string where)
        {
            string firstOffered = null;
            int picks = 0;
            foreach (string line in trace)
            {
                string[] words = line.Split(' ');
                if (words.Length < 3)
                    continue;
                if (words[1] == "upgrade_offered")
                    firstOffered = words[2].Split(',')[0];
                else if (words[1] == "upgrade_selected")
                {
                    Assert.That(words[2], Is.EqualTo(firstOffered), where + ": " + line);
                    picks++;
                }
            }
            Assert.That(picks, Is.GreaterThan(0), where);
        }
    }
}
