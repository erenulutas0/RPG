using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/57's skills 2 and 3 in the foundry simulation (phase 1): off by default and inert at Skills 1 - the run is the
    // shipped one field for field, its trace line for line - and on, played by each cohort through SkillFootwork: every
    // skill pressed, each doing what section 3 says, the same seed replaying bit for bit.
    public sealed class FoundrySkillsTests
    {
        private static IEnumerable<DescentSimulation.FoundryResult> Floors(DescentSimulation.FoundryResult run)
        {
            for (DescentSimulation.FoundryResult floor = run; floor != null; floor = floor.NextFloor)
                yield return floor;
        }

        private static DescentSimulation.FoundryLevers Levers(AutopilotCohort cohort, int skills)
        {
            DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, DescentSimulation.FinaleFloor, PilotRealism.Typical())
                .Copy($"{cohort.Name}, skills {skills}");
            levers.Skills = skills;
            return levers;
        }

        private static DescentSimulation.FoundryResult Run(DescentSimulation.FoundryHero hero, int seed,
            DescentSimulation.FoundryLevers levers, List<string> trace = null) =>
            DescentSimulation.RunFoundry(hero, seed, levers, DescentSimulation.GloamChain(levers), trace != null ? trace.Add : null);

        // Skills 1, whatever the tuning lever holds, is the run the batch plays: every field of every floor, every trace line.
        [Test]
        public void ARunOfSkillOneAloneIsTheShippedRunFieldForFieldAndLineForLine()
        {
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
            {
                DescentSimulation.FoundryLevers shipped = Levers(AutopilotCohort.Careful, 1);
                DescentSimulation.FoundryLevers inert = shipped.Copy("inert");
                inert.TuneSkill = skill => skill.Cooldown = 1f;
                inert.SkillTwoOff = true;
                var a = new List<string>();
                var b = new List<string>();
                DescentSimulation.FoundryResult expected = Run(hero, 3, shipped, a);
                DescentSimulation.FoundryResult actual = Run(hero, 3, inert, b);
                Assert.That(b, Is.EqualTo(a), hero.Name + ": the trace");
                Assert.That(b.Any(line => line.Contains("skill_used")), Is.False);
                DescentSimulation.FoundryResult[] x = Floors(expected).ToArray(), y = Floors(actual).ToArray();
                Assert.That(y.Length, Is.EqualTo(x.Length));
                for (int f = 0; f < x.Length; f++)
                    foreach (FieldInfo field in typeof(DescentSimulation.FoundryResult).GetFields(BindingFlags.Public | BindingFlags.Instance))
                        if (field.Name != nameof(DescentSimulation.FoundryResult.NextFloor) &&
                            field.Name != nameof(DescentSimulation.FoundryResult.Levers))
                            Assert.That(Describe(field.GetValue(y[f])), Is.EqualTo(Describe(field.GetValue(x[f]))),
                                $"{hero.Name} floor {f + 1}: {field.Name}");
                Assert.That(y.Sum(r => r.SkillUses.Sum()), Is.EqualTo(0));
            }
        }

        private static string Describe(object value)
        {
            if (value is System.Collections.IEnumerable list && !(value is string))
                return string.Join(",", list.Cast<object>().Select(Describe));
            if (value == null)
                return "null";
            if (value.GetType().IsValueType || value is string)
                return value.ToString();
            return string.Join(";", value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(f => f.Name + "=" + Describe(f.GetValue(value))));
        }

        // Skills on, the careful pilot down the whole Descent: both skills pressed, each doing its work - the guard taking
        // blows and the Rush striking and dazing for the Vanguard; the glyph ticking, slowing and lighting, the ward taking
        // blows for Ilya - and the same seed replaying bit for bit.
        [Test]
        public void SkillsOnEachSkillIsPressedAndDoesItsWorkAndASeedReplays()
        {
            // Seed 8 for 4 since the pit's warning starts over after a stop (2026-12-04): the careful Vanguard rushes in about
            // one run of four, and the restart moved seed 2, these seeds' only rush, off it.
            int[] seeds = { 1, 2, 3, 8 };
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
            {
                DescentSimulation.FoundryLevers levers = Levers(AutopilotCohort.Careful, 3);
                DescentSimulation.FoundryResult[] floors = seeds.SelectMany(s => Floors(Run(hero, s, levers))).ToArray();
                Assert.That(floors.Sum(f => f.SkillUses[0]), Is.GreaterThan(0), hero.Name + ": skill 2 pressed");
                Assert.That(floors.Sum(f => f.SkillUses[1]), Is.GreaterThan(0), hero.Name + ": skill 3 pressed");
                if (hero.Id == "hero_vanguard")
                {
                    Assert.That(floors.Sum(f => f.GuardedBlows), Is.GreaterThan(0));
                    Assert.That(floors.Sum(f => f.GuardPrevented), Is.GreaterThan(0f));
                    Assert.That(floors.Sum(f => f.RushStruck), Is.GreaterThan(0));
                    Assert.That(floors.Sum(f => f.SkillDealt[1]), Is.GreaterThan(0f));
                }
                else
                {
                    Assert.That(floors.Sum(f => f.SigilTicks), Is.GreaterThan(0));
                    Assert.That(floors.Sum(f => f.SigilSlowed), Is.GreaterThan(0));
                    Assert.That(floors.Sum(f => f.SigilBurnExtra), Is.GreaterThan(0f));
                    Assert.That(floors.Sum(f => f.WardedBlows), Is.GreaterThan(0));
                }
                var first = new List<string>();
                var again = new List<string>();
                Run(hero, 2, levers, first);
                Run(hero, 2, levers, again);
                Assert.That(again, Is.EqualTo(first), hero.Name + ": a seed replays line for line");
                Assert.That(first.Any(line => line.Contains("skill_used slot=2")), Is.True);
            }
        }

        // The clumsy pilot presses on cooldown and the careful one times its presses: on the same seeds the clumsy one
        // presses each skill at least as often. The auto-farmer presses nothing.
        [Test]
        public void TheClumsyPilotPressesOnCooldownAndTheAutoFarmerNever()
        {
            int[] seeds = { 1, 2, 3 };
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
            {
                double Rate(AutopilotCohort cohort, int slot)
                {
                    DescentSimulation.FoundryResult[] floors =
                        seeds.SelectMany(s => Floors(Run(hero, s, Levers(cohort, 3)))).ToArray();
                    return floors.Sum(f => f.SkillUses[slot]) * 60.0 / floors.Sum(f => f.FloorSeconds);
                }
                for (int slot = 0; slot < 2; slot++)
                    Assert.That(Rate(AutopilotCohort.Clumsy, slot), Is.GreaterThanOrEqualTo(Rate(AutopilotCohort.Careful, slot)),
                        $"{hero.Name} skill {slot + 2}");
                Assert.That(Rate(AutopilotCohort.AutoFarmer, 0) + Rate(AutopilotCohort.AutoFarmer, 1), Is.EqualTo(0));
            }
        }

        // A trace line's run second and its words after it.
        private static (float At, string Words) Line(string line)
        {
            int space = line.IndexOf(' ');
            return (float.Parse(line.Substring(0, space), CultureInfo.InvariantCulture), line.Substring(space + 1));
        }

        // A word's value in a trace line ("x=1.25" for "x").
        private static float Value(string rest, string key)
        {
            int at = rest.IndexOf(" " + key + "=", StringComparison.Ordinal) + key.Length + 2;
            int end = rest.IndexOf(' ', at);
            return float.Parse(end < 0 ? rest.Substring(at) : rest.Substring(at, end - at), CultureInfo.InvariantCulture);
        }

        // Whether a skills_* line has a skill cooling down: a cooldown (before the slash of "s2=" or "s3=") above 0.
        private static bool Cooling(string clocks)
        {
            foreach (string word in clocks.Split(' '))
                if ((word.StartsWith("s2=", StringComparison.Ordinal) || word.StartsWith("s3=", StringComparison.Ordinal)) &&
                    float.Parse(word.Substring(3, word.IndexOf('/') - 3), CultureInfo.InvariantCulture) > 0f)
                    return true;
            return false;
        }

        // The review of 2026-12-04, the simulation's side (the scene's: HeroSkillsFlowTests, GateBossFlowTests): the boss's
        // reveal holds every skill clock as it holds the weapons and the burns. Between the trace's skills_held, as the
        // reveal takes the fight, and skills_free, as it gives it back ~2.6 s later, each skill's cooldown and effect
        // seconds, the glyph's age and ticks and the touched enemies' slow, daze and heat seconds read the same to the bit.
        [Test]
        public void TheBossRevealHoldsEverySkillClock()
        {
            int reveals = 0, cooling = 0;
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
            foreach (AutopilotCohort cohort in new[] { AutopilotCohort.Careful, AutopilotCohort.Clumsy })
            foreach (int seed in new[] { 1, 2 })
            {
                var trace = new List<string>();
                Run(hero, seed, Levers(cohort, 3), trace);
                string held = null;
                float heldAt = 0f;
                foreach ((float at, string rest) in trace.Select(Line))
                {
                    if (rest.StartsWith("skills_held", StringComparison.Ordinal))
                    {
                        held = rest.Substring("skills_held".Length);
                        heldAt = at;
                    }
                    else if (rest.StartsWith("skills_free", StringComparison.Ordinal))
                    {
                        string where = $"{hero.Name}, {cohort.Name}, seed {seed}, the reveal at {heldAt}";
                        Assert.That(held, Is.Not.Null, where + ": the reveal took the fight first");
                        Assert.That(rest.Substring("skills_free".Length), Is.EqualTo(held), where + ": every skill clock held");
                        Assert.That(at - heldAt, Is.GreaterThan(2f), where + ": the reveal's seconds passed between");
                        reveals++;
                        if (Cooling(held))
                            cooling++;
                        held = null;
                    }
                }
            }
            Assert.That(reveals, Is.GreaterThan(0), "the runs met their gate bosses");
            Assert.That(cooling, Is.GreaterThan(0), "a skill was cooling down as a reveal began");
            TestContext.WriteLine($"{reveals} reveals, {cooling} of them with a skill cooling");
        }

        // Skill 1 waits with the fight too (2026-12-05, docs/57 section 14.12): the review of 2026-12-04 held skills 2 and 3
        // through the boss's reveal and left skill 1's cooldown - the Forge Burst's, the Crucible Vent's - running through
        // its ~2.6 s. In the shipped game, skill 1 alone as every report plays it, the trace's skills_held and skills_free
        // read skill 1's cooldown (s1) the same to the bit; the game before (FoundryLevers.SkillOneThroughReveal, research)
        // spent the reveal's seconds of it.
        [Test]
        public void TheBossRevealHoldsSkillOnesCooldown()
        {
            int reveals = 0, cooling = 0, ranBefore = 0;
            foreach (bool before in new[] { false, true })
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist() })
            foreach (AutopilotCohort cohort in new[] { AutopilotCohort.Careful, AutopilotCohort.Clumsy })
            foreach (int seed in new[] { 1, 2, 3, 4 })
            {
                DescentSimulation.FoundryLevers levers = Levers(cohort, 1);
                levers.SkillOneThroughReveal = before;
                var trace = new List<string>();
                Run(hero, seed, levers, trace);
                float held = float.NaN, heldAt = 0f;
                foreach ((float at, string rest) in trace.Select(Line))
                {
                    if (rest.StartsWith("skills_held", StringComparison.Ordinal))
                    {
                        Assert.That(rest, Does.Not.Contain(" s2="), "skill 1 alone");
                        held = Value(rest, "s1");
                        heldAt = at;
                    }
                    else if (rest.StartsWith("skills_free", StringComparison.Ordinal))
                    {
                        string where = $"{hero.Name}, {cohort.Name}, seed {seed}, the reveal at {heldAt}";
                        Assert.That(float.IsNaN(held), Is.False, where + ": the reveal took the fight first");
                        Assert.That(at - heldAt, Is.GreaterThan(2f), where + ": the reveal's seconds passed between");
                        float free = Value(rest, "s1");
                        if (!before)
                        {
                            Assert.That(free, Is.EqualTo(held), where + ": skill 1's cooldown held");
                            reveals++;
                            if (held > 0f)
                                cooling++;
                        }
                        else if (free < held)
                        {
                            ranBefore++;
                        }
                        held = float.NaN;
                    }
                }
            }
            Assert.That(reveals, Is.GreaterThan(0), "the runs met their gate bosses");
            Assert.That(cooling, Is.GreaterThan(0), "skill 1 was cooling down as a reveal began");
            Assert.That(ranBefore, Is.GreaterThan(0), "the game before spent it through the reveal");
            TestContext.WriteLine($"{reveals} reveals, {cooling} of them with skill 1 cooling; before, {ranBefore} ran through");
        }

        // A planted hero cannot Rush (SkillRule.RefusedWhilePlanted), and the roots stop a dash in flight. Myrr's snare here
        // is wider and creeps faster than the hero walks, and plants it for 4 s instead of 1 (her research levers), so it
        // catches the clumsy Vanguard at most beats and its Rush, pressed on cooldown, meets the roots often: no Rush is
        // pressed from a catch until they let go, and once they do the hero walks on at the walk's pace - no dash waited out
        // the plant to lunge along its old heading (the review of 2026-12-04: the Rush struck and spent its 12 s at the
        // press while its dash waited for the roots).
        [Test]
        public void APlantedHeroNeverRushesAndNoDashWaitsOutTheRoots()
        {
            const float plant = 4f;
            DescentSimulation.FoundryLevers levers = Levers(AutopilotCohort.Clumsy, 3);
            levers.MyrrPlantSeconds = plant;
            levers.MyrrSnareRadius = 3f;
            levers.MyrrCreepSpeed = 8f;
            int caught = 0, rushes = 0, freed = 0;
            foreach (int seed in new[] { 1, 2, 3, 4, 5, 6 })
            {
                var trace = new List<string>();
                Run(DescentSimulation.Vanguard(), seed, levers, trace);
                int floor = 1;
                float plantedUntil = float.NegativeInfinity, lastX = float.NaN, lastY = float.NaN;
                int afterRoots = 0;
                foreach ((float at, string rest) in trace.Select(Line))
                {
                    string where = $"seed {seed}, {at}";
                    if (rest.StartsWith("floor_descend ", StringComparison.Ordinal))
                        floor = (int)Value(rest, "floor");
                    else if (floor == 3 && rest.StartsWith("slam_blow hit=True", StringComparison.Ordinal))
                    {
                        caught++;
                        plantedUntil = at + plant;
                    }
                    else if (rest.StartsWith("skill_used slot=3 kind=Rush", StringComparison.Ordinal))
                    {
                        // The trace's seconds are rounded to the millisecond; the frames 1/60 s apart.
                        Assert.That(at, Is.GreaterThanOrEqualTo(plantedUntil - .01f), where + ": no Rush while planted");
                        if (floor == 3)
                            rushes++;
                        // A Rush pressed once the roots have let go dashes as it should: the watch for a lunge ends.
                        afterRoots = 0;
                    }
                    else if (rest.StartsWith("frame ", StringComparison.Ordinal))
                    {
                        float x = Value(rest, "x"), y = Value(rest, "y");
                        if (at < plantedUntil - .01f && at > plantedUntil - plant + .01f)
                        {
                            Assert.That((x, y), Is.EqualTo((lastX, lastY)), where + ": planted, the hero stands");
                            afterRoots = 20;
                        }
                        else if (afterRoots > 0)
                        {
                            // A dash covers 4 units in 0.3 s, 0.22 a frame; the walk under 0.1.
                            float step = (float)Math.Sqrt((x - lastX) * (x - lastX) + (y - lastY) * (y - lastY));
                            Assert.That(step, Is.LessThan(.15f), where + ": the roots let go, no dash lunges on");
                            if (--afterRoots == 0)
                                freed++;
                        }
                        lastX = x;
                        lastY = y;
                    }
                }
            }
            Assert.That(caught, Is.GreaterThan(0), "the roots caught the hero");
            Assert.That(freed, Is.GreaterThan(0), "and let it go");
            Assert.That(rushes, Is.GreaterThan(0), "the Rush was pressed in Myrr's fight, outside the plant");
            TestContext.WriteLine($"caught {caught}, freed {freed}, Rushes at Myrr {rushes}");
        }

        // The glyph goes out with the floor it was drawn on (CombatSetup's AbilityController.LeaveFloor, the simulation's
        // Descend). Its 5 s seldom outlast a floor's end, so here it burns for 1000 s and comes back after as long (the
        // tuning lever): the clumsy Ilya draws it early on floor 1, it is still burning as the run descends
        // (skills_descend), and no floor below counts one tick of it.
        [Test]
        public void AGlyphGoesOutWithItsFloor()
        {
            DescentSimulation.FoundryLevers levers = Levers(AutopilotCohort.Clumsy, 2);
            levers.TuneSkill = skill =>
            {
                if (skill.Kind != Cryptforge.Combat.AbilityKind.Sigil)
                    return;
                skill.Duration = 1000f;
                skill.Cooldown = 1000f;
            };
            int burning = 0, below = 0;
            foreach (int seed in new[] { 1, 2, 3 })
            {
                var trace = new List<string>();
                DescentSimulation.FoundryResult[] floors = Floors(Run(DescentSimulation.CinderArcanist(), seed, levers, trace)).ToArray();
                Assert.That((floors[0].SkillUses[0], floors[0].SigilTicks > 0), Is.EqualTo((1, true)), $"seed {seed}: drawn once, on floor 1");
                if (floors.Length < 2)
                    continue;
                string left = trace.Select(Line).First(l => l.Words.StartsWith("skills_descend", StringComparison.Ordinal)).Words;
                Assert.That(left, Does.Contain(" sigil="), $"seed {seed}: burning as the run left floor 1");
                burning++;
                for (int f = 1; f < floors.Length; f++, below++)
                    Assert.That((floors[f].SkillUses[0], floors[f].SigilTicks), Is.EqualTo((0, 0)),
                        $"seed {seed} floor {f + 1}: none of the glyph's ticks below its floor");
            }
            Assert.That(burning, Is.GreaterThan(0), "a run descended with the glyph burning");
            TestContext.WriteLine($"{burning} descents with the glyph burning, {below} floors below it");
        }

        // Skill 3 alone beside skill 1 (SkillTwoOff) presses only skill 3; Skills 2 only skill 2.
        [Test]
        public void TheSkillsLeverCarriesTheSkillsItNames()
        {
            DescentSimulation.FoundryHero hero = DescentSimulation.Vanguard();
            DescentSimulation.FoundryLevers two = Levers(AutopilotCohort.Clumsy, 2);
            DescentSimulation.FoundryLevers three = Levers(AutopilotCohort.Clumsy, 3);
            three.SkillTwoOff = true;
            DescentSimulation.FoundryResult[] a = Floors(Run(hero, 5, two)).ToArray();
            DescentSimulation.FoundryResult[] b = Floors(Run(hero, 5, three)).ToArray();
            Assert.That((a.Sum(f => f.SkillUses[0]) > 0, a.Sum(f => f.SkillUses[1])), Is.EqualTo((true, 0)));
            Assert.That((b.Sum(f => f.SkillUses[0]), b.Sum(f => f.SkillUses[1]) > 0), Is.EqualTo((0, true)));
        }
    }
}
