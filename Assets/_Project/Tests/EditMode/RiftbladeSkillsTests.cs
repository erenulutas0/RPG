using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/46's skills 2 and 3 of the Riftblade, Quicksilver Flurry and Mirror Riposte, built 2026-12-09 (docs/46 section 9):
    // the pure bodies the scene's AttackController, HeroMovementInput, CombatSetup and DevelopmentAutopilot and the foundry
    // simulation share (RiftbladeSkillRule, MomentumState.PrimeForFlurry inside WeaponRuntime.TryAttack, SkillFootwork,
    // AbilityRuntime), and the simulation's run - off at FoundryLevers.Skills 1 (every shipped run, field for field), on at 2
    // and 3 as docs/57's skills are: each pressed, each doing its work, a seed replaying line for line. Read over several
    // seeds together, never one seed's outcome (the Editor's Mono and .NET can part on a seed). The scene's side is
    // RiftbladeSkillsFlowTests (PlayMode).
    public sealed class RiftbladeSkillsTests
    {
        // ---------------------------------------------------------------------------------------------------------------
        // The pure bodies
        // ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheNumbersAreDocs46s()
        {
            Assert.That((RiftbladeSkillRule.FlurrySeconds, RiftbladeSkillRule.FlurryCooldown), Is.EqualTo((3f, 20f)), "Flurry 3 s every 20 s");
            Assert.That((RiftbladeSkillRule.RiposteSeconds, RiftbladeSkillRule.RiposteCooldown, RiftbladeSkillRule.RiposteWoundShare),
                Is.EqualTo((1.2f, 18f, .6f)), "Riposte 1.2 s every 18 s, a wound of 60 % of the blow");
            Assert.That(RiftbladeSkillRule.HeroId, Is.EqualTo(DescentSimulation.Riftblade().Id));
            Assert.That(RiftbladeSkillRule.FlurryReach, Is.EqualTo(1.8f + RiftbladeReachRule.DaggersReachBonus).Within(1e-6f),
                "the ring the Daggers' reach in Nix's hands");
            Assert.That(RiftbladeSkillRule.RiposteReach, Is.EqualTo(SkillFootwork.CrowdReach));

            // The simulation's copies of the assets (FoundrySimulationSceneValueTests holds them to the assets in Unity).
            DescentSimulation.HeroAbility[] nix = DescentSimulation.SkillsOf(DescentSimulation.Riftblade());
            Assert.That(nix.Select(s => s.Kind), Is.EqualTo(new[] { AbilityKind.QuicksilverFlurry, AbilityKind.MirrorRiposte }));
            Assert.That((nix[0].Damage, nix[0].Radius, nix[0].Cooldown, nix[0].Duration, nix[0].Amount), Is.EqualTo((0f, 2.2f, 20f, 3f, 0f)));
            Assert.That((nix[1].Damage, nix[1].Radius, nix[1].Cooldown, nix[1].Duration, nix[1].Amount), Is.EqualTo((0f, 2f, 18f, 1.2f, .6f)));
            foreach (DescentSimulation.HeroAbility skill in nix)
                Assert.That(skill.CreateRuntime().Kind, Is.EqualTo(skill.Kind));
        }

        [Test]
        public void TheKindsAreAppendedAndNeitherStrikes()
        {
            Assert.That(((int)AbilityKind.QuicksilverFlurry, (int)AbilityKind.MirrorRiposte), Is.EqualTo((13, 14)),
                "appended, never renumbered: the assets store the number");
            Assert.That(AbilityRuntime.Strikes(AbilityKind.QuicksilverFlurry) || AbilityRuntime.Strikes(AbilityKind.MirrorRiposte), Is.False,
                "their seconds are the work");
            Assert.That(SkillRule.IsDash(AbilityKind.QuicksilverFlurry) || SkillRule.IsDash(AbilityKind.MirrorRiposte), Is.False,
                "neither moves the hero: the roots and the jump refuse them nothing");
            Assert.That(SkillRule.IsAimed(AbilityKind.QuicksilverFlurry) || SkillRule.IsAimed(AbilityKind.MirrorRiposte), Is.False);

            // Each holds a while; the riposte's wound is a share of the blow, up to all of it; the flurry reads no amount.
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.QuicksilverFlurry, 0f, 2.2f, 20f, 0f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.MirrorRiposte, 0f, 2f, 18f, 0f, .6f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.MirrorRiposte, 0f, 2f, 18f, 1.2f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.MirrorRiposte, 0f, 2f, 18f, 1.2f, 1.01f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.QuicksilverFlurry, 0f, 2.2f, 20f, 3f, -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill((AbilityKind)15, 0f, 2f, 18f, 1.2f, .6f),
                "nothing past the last kind");
            AbilityRuntime riposte = AbilityRuntime.Skill(AbilityKind.MirrorRiposte, 0f, 2f, 18f, 1.2f, .6f);
            Assert.That(riposte.TrySpend(), Is.True);
            Assert.That((riposte.IsActive, riposte.ActiveLeft, riposte.Remaining), Is.EqualTo((true, 1.2f, 18f)));
            riposte.Tick(1.2f, true);
            Assert.That(riposte.ActiveLeft, Is.EqualTo(1.2f), "the reveal holds its seconds, as every skill's");
            riposte.Tick(1.1f);
            Assert.That(riposte.IsActive, Is.True);
            riposte.Tick(.2f);
            Assert.That(riposte.IsActive, Is.False, "1.2 s, no longer");
        }

        // Inside Quicksilver Flurry's seconds every strike of the stride's weapon takes the primed crit - walked or not, with
        // the clock just spent - unless the rhythm crits first, which keeps it primed; outside them the stride is as it was.
        [Test]
        public void TheFlurryPrimesEveryStrikeOfTheStridesWeaponInsideItsSeconds()
        {
            WeaponRuntime daggers = DescentSimulation.Daggers().CreateRuntime();
            var stride = new MomentumState();
            daggers.Momentum = stride;
            AbilityRuntime flurry = DescentSimulation.QuicksilverFlurry().CreateRuntime();
            stride.Flurry = flurry;
            var target = new HealthState(100000f);

            Strike(daggers, target);
            Assert.That((daggers.LastStrikeCritical, daggers.LastStrikePrimed, stride.Flurrying), Is.EqualTo((false, false, false)),
                "before the press: nothing walked, nothing primed");
            Assert.That(flurry.TrySpend(), Is.True);
            Assert.That(stride.Flurrying, Is.True);
            var primed = new List<bool>();
            for (int i = 0; i < 8; i++)
            {
                Strike(daggers, target);
                primed.Add(daggers.LastStrikePrimed);
                Assert.That(daggers.LastStrikeCritical, Is.True, $"strike {i + 2} crits");
            }
            // AttacksMade 2..9: the rhythm's (every third: 3, 6, 9) crit and keep the stride primed; the rest take it.
            Assert.That(primed, Is.EqualTo(new[] { true, false, true, true, false, true, true, false }));
            Assert.That(stride.Spent, Is.EqualTo(5));
            Assert.That(stride.IsPrimed, Is.True, "the rhythm's crit kept it");

            flurry.Tick(RiftbladeSkillRule.FlurrySeconds);
            Assert.That(stride.Flurrying, Is.False, "3 s");
            Strike(daggers, target);
            Assert.That(daggers.LastStrikePrimed, Is.True, "the primed crit the rhythm kept is spent after the window");
            Strike(daggers, target);
            Assert.That((daggers.LastStrikeCritical, daggers.LastStrikePrimed), Is.EqualTo((false, false)),
                "the stride back to its walk and its clock");

            // A weapon without the stride, or a stride without the skill: PrimeForFlurry changes nothing.
            var bare = new MomentumState();
            bare.PrimeForFlurry();
            Assert.That((bare.IsPrimed, bare.Walked), Is.EqualTo((false, 0f)));
        }

        // Mirror Riposte's guard and its turn: guarded while its seconds hold or the dash's guard does; a hit both hold is the
        // dash's.
        [Test]
        public void TheRiposteGuardsAndOwnsTheHitsItTurns()
        {
            AbilityRuntime riposte = DescentSimulation.MirrorRiposte().CreateRuntime();
            Assert.That(RiftbladeSkillRule.Guarded(false, null), Is.False);
            Assert.That(RiftbladeSkillRule.Guarded(true, null), Is.True, "the dash's guard alone");
            Assert.That(RiftbladeSkillRule.Guarded(false, riposte), Is.False, "ready, not pressed");
            Assert.That(RiftbladeSkillRule.TurnedByRiposte(riposte, false), Is.False);
            riposte.TrySpend();
            Assert.That(RiftbladeSkillRule.Guarded(false, riposte), Is.True);
            Assert.That(RiftbladeSkillRule.TurnedByRiposte(riposte, false), Is.True);
            Assert.That(RiftbladeSkillRule.TurnedByRiposte(riposte, true), Is.False, "both guards: the dash's");
            Assert.That(RiftbladeSkillRule.TurnedByRiposte(null, false), Is.False);

            // On the hero's health: a guarded hit is turned before armour and lands nothing; the wound is 60 % of it as it came.
            var hero = new HealthState(85f);
            var turned = new List<float>();
            hero.Turned += hit => turned.Add(BleedRule.WoundOf(hit.Amount, riposte.Amount));
            hero.SetGuarded(RiftbladeSkillRule.Guarded(false, riposte));
            hero.ApplyDamage(new DamageContext(20f));
            Assert.That((hero.Current, turned.Count), Is.EqualTo((85f, 1)));
            Assert.That(turned[0], Is.EqualTo(12f).Within(1e-5f));
            riposte.Tick(RiftbladeSkillRule.RiposteSeconds);
            hero.SetGuarded(RiftbladeSkillRule.Guarded(false, riposte));
            hero.ApplyDamage(new DamageContext(20f));
            Assert.That(hero.Current, Is.EqualTo(65f), "the window over, the blow lands");
        }

        private static void Strike(WeaponRuntime weapon, IDamageable target)
        {
            weapon.Tick(10f);
            Assert.That(weapon.TryAttack(target), Is.True);
        }

        [Test]
        public void ThePilotsMomentsAreDocs46s()
        {
            Assert.That(SkillFootwork.Flurries(2.2f, true), Is.True, "an elite or the gate boss within the Daggers' reach");
            Assert.That(SkillFootwork.Flurries(2.2f, false), Is.False);
            Assert.That(SkillFootwork.Flurries(0f, true), Is.False, "never without the Daggers");
            Assert.That(SkillFootwork.Ripostes(true, false, 85f, 85f), Is.True, "the boss's blow coming");
            Assert.That(SkillFootwork.Ripostes(false, true, 50f, 85f), Is.True, "a blow that left it under 70 %");
            Assert.That(SkillFootwork.Ripostes(false, true, 60f, 85f), Is.False, "a blow, but above 70 %");
            Assert.That(SkillFootwork.Ripostes(false, false, 10f, 85f), Is.False, "no blow taken");

            AbilityRuntime flurry = DescentSimulation.QuicksilverFlurry().CreateRuntime();
            AbilityRuntime riposte = DescentSimulation.MirrorRiposte().CreateRuntime();
            Assert.That(SkillFootwork.ReachOf(flurry, 2.6f), Is.EqualTo(2.6f), "the Daggers' reach as the run has them");
            Assert.That(SkillFootwork.ReachOf(riposte, 2.6f), Is.EqualTo(SkillFootwork.CrowdReach), "the crowd's");
            Assert.That(SkillFootwork.ReachOf(riposte), Is.EqualTo(SkillFootwork.CrowdReach));
            AbilityRuntime ward = DescentSimulation.CinderWard().CreateRuntime();
            Assert.That(SkillFootwork.ReachOf(ward, 2.6f), Is.EqualTo(SkillFootwork.ReachOf(ward)), "every other skill's own");
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The simulation
        // ---------------------------------------------------------------------------------------------------------------

        private static IEnumerable<DescentSimulation.FoundryResult> Floors(DescentSimulation.FoundryResult run)
        {
            for (DescentSimulation.FoundryResult floor = run; floor != null; floor = floor.NextFloor)
                yield return floor;
        }

        private static DescentSimulation.FoundryLevers Levers(AutopilotCohort cohort, int skills, bool skillTwoOff = false, int floors = 2)
        {
            DescentSimulation.FoundryLevers levers = FoundryBatch.Shipped().Copy($"{cohort.Name}, skills {skills}");
            levers.Cohort = cohort;
            levers.Realism = PilotRealism.Typical();
            levers.Floors = floors;
            levers.RiftbladeOnRoster = true;
            levers.Skills = skills;
            levers.SkillTwoOff = skillTwoOff;
            return levers;
        }

        private static DescentSimulation.FoundryResult Run(int seed, DescentSimulation.FoundryLevers levers, List<string> trace = null) =>
            DescentSimulation.RunFoundry(DescentSimulation.Riftblade(), seed, levers, trace: trace != null ? trace.Add : null);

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

        // Skills 1 is every shipped run: Nix's skills 2 and 3 are neither made nor pressed, whatever the lever beside it holds -
        // the run field for field and its trace line for line.
        [Test]
        public void AtSkillsOneNixCarriesSkillOneAlone()
        {
            foreach (AutopilotCohort cohort in new[] { AutopilotCohort.Careful, AutopilotCohort.Clumsy })
            {
                DescentSimulation.FoundryLevers shipped = Levers(cohort, 1);
                DescentSimulation.FoundryLevers inert = shipped.Copy("inert");
                inert.SkillTwoOff = true;
                inert.TuneSkill = skill => skill.Cooldown = 1f;
                var a = new List<string>();
                var b = new List<string>();
                DescentSimulation.FoundryResult[] x = Floors(Run(5, shipped, a)).ToArray();
                DescentSimulation.FoundryResult[] y = Floors(Run(5, inert, b)).ToArray();
                Assert.That(b, Is.EqualTo(a), cohort.Name + ": the trace");
                Assert.That(a.Any(line => line.Contains("skill_used")), Is.False);
                Assert.That(y.Length, Is.EqualTo(x.Length));
                for (int f = 0; f < x.Length; f++)
                    foreach (FieldInfo field in typeof(DescentSimulation.FoundryResult).GetFields(BindingFlags.Public | BindingFlags.Instance))
                        if (field.Name != nameof(DescentSimulation.FoundryResult.NextFloor) &&
                            field.Name != nameof(DescentSimulation.FoundryResult.Levers))
                            Assert.That(Describe(field.GetValue(y[f])), Is.EqualTo(Describe(field.GetValue(x[f]))),
                                $"{cohort.Name} floor {f + 1}: {field.Name}");
                Assert.That(x.Sum(r => r.FlurryUses + r.FlurryCrits + r.RiposteUses + r.RiposteTurned + r.SkillUses.Sum()), Is.EqualTo(0));
            }
        }

        // Skills 3, the careful and the clumsy pilot over seeds 1-4 together: each skill pressed and doing its work - the
        // flurry's primed crits (counted among the stride's), the riposte's turned hits - and a seed replaying line for line.
        [Test]
        public void AtSkillsThreeEachSkillIsPressedAndWorksAndASeedReplays()
        {
            int[] seeds = { 1, 2, 3, 4 };
            int turned = 0;
            foreach (AutopilotCohort cohort in new[] { AutopilotCohort.Careful, AutopilotCohort.Clumsy })
            {
                DescentSimulation.FoundryLevers levers = Levers(cohort, 3);
                DescentSimulation.FoundryResult[] floors = seeds.SelectMany(s => Floors(Run(s, levers))).ToArray();
                Assert.That(floors.Sum(f => f.SkillUses[0]), Is.GreaterThan(0), cohort.Name + ": Flurry pressed");
                Assert.That(floors.Sum(f => f.SkillUses[1]), Is.GreaterThan(0), cohort.Name + ": Riposte pressed");
                Assert.That((floors.Sum(f => f.FlurryUses), floors.Sum(f => f.RiposteUses)),
                    Is.EqualTo((floors.Sum(f => f.SkillUses[0]), floors.Sum(f => f.SkillUses[1]))), "the research's counters are the presses");
                Assert.That(floors.Sum(f => f.FlurryCrits), Is.GreaterThan(0), cohort.Name + ": the flurry's primed crits");
                Assert.That(floors.Sum(f => f.FlurryCrits), Is.LessThanOrEqualTo(floors.Sum(f => f.MomentumCrits)));
                Assert.That(floors.Sum(f => f.DealtBySkills), Is.EqualTo(0f), "neither strikes: the Daggers and the bleed deal");
                turned += floors.Sum(f => f.RiposteTurned);
            }
            Assert.That(turned, Is.GreaterThan(0), "the riposte turned hits away");

            var first = new List<string>();
            var again = new List<string>();
            Run(2, Levers(AutopilotCohort.Clumsy, 3), first);
            Run(2, Levers(AutopilotCohort.Clumsy, 3), again);
            Assert.That(again, Is.EqualTo(first), "a seed replays line for line");
            Assert.That(first.Any(line => line.Contains("skill_used slot=2 kind=QuicksilverFlurry")), Is.True);
            Assert.That(first.Any(line => line.Contains("skill_used slot=3 kind=MirrorRiposte")), Is.True);
        }

        // Skills 2 carries the flurry alone; SkillTwoOff at 3 the riposte alone (RiftbladeResearch's "flurry" and "riposte"
        // words). TuneSkill sets their seconds and cooldowns on the assets' copies (the words' numbers).
        [Test]
        public void SkillsTwoAndSkillTwoOffCarryOneEachAndTheWordsTuneThem()
        {
            int[] seeds = { 1, 2 };
            DescentSimulation.FoundryResult[] two = seeds.SelectMany(s => Floors(Run(s, Levers(AutopilotCohort.Clumsy, 2)))).ToArray();
            Assert.That((two.Sum(f => f.FlurryUses) > 0, two.Sum(f => f.RiposteUses)), Is.EqualTo((true, 0)), "Flurry alone");
            DescentSimulation.FoundryResult[] three = seeds
                .SelectMany(s => Floors(Run(s, Levers(AutopilotCohort.Clumsy, 3, skillTwoOff: true)))).ToArray();
            Assert.That((three.Sum(f => f.FlurryUses), three.Sum(f => f.RiposteUses) > 0), Is.EqualTo((0, true)), "Riposte alone");

            // "flurry 3 10": a 10 s cooldown is pressed more often than the asset's 20 s on the same seeds.
            DescentSimulation.FoundryLevers tuned = Levers(AutopilotCohort.Clumsy, 2);
            tuned.TuneSkill = skill =>
            {
                if (skill.Kind == AbilityKind.QuicksilverFlurry)
                    skill.Cooldown = 10f;
            };
            int quick = seeds.SelectMany(s => Floors(Run(s, tuned))).Sum(f => f.FlurryUses);
            Assert.That(quick, Is.GreaterThan(two.Sum(f => f.FlurryUses)));
        }
    }
}
