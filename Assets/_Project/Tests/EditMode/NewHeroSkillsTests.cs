using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/69's skills 2 and 3 of the Bastion (Groundbreak, Halo Cast) and the Beaconkeeper (Piercing Volley, Scatter Shot),
    // built 2026-12-08 (docs/69 section 12): the pure bodies the scene's AbilityController and DevelopmentAutopilot and the
    // foundry simulation share (BastionRule, BeaconkeeperRule, SkillRule, SkillFootwork, AbilityRuntime), and the simulation's
    // run - off at FoundryLevers.Skills 1 (every shipped run, field for field), on at 2 and 3 as docs/57's skills are: each
    // pressed, each doing its work, a seed replaying line for line. The scene's side is NewHeroSkillsFlowTests (PlayMode).
    public sealed class NewHeroSkillsTests
    {
        // ---------------------------------------------------------------------------------------------------------------
        // The pure bodies
        // ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheNumbersAreDocs69s()
        {
            Assert.That((BastionRule.GroundbreakDamage, BastionRule.GroundbreakReach, BastionRule.GroundbreakDaze, BastionRule.GroundbreakCooldown),
                Is.EqualTo((15f, 2.5f, 1f, 16f)), "docs/69 2.2");
            Assert.That((BastionRule.HaloCastDamage, BastionRule.HaloCastWidth, BastionRule.HaloCastLength, BastionRule.HaloCastCooldown),
                Is.EqualTo((32f, .9f, 5f, 14f)), "docs/69 2.3");
            Assert.That((BeaconkeeperRule.VolleyDamage, BeaconkeeperRule.VolleyWidth, BeaconkeeperRule.VolleyLength, BeaconkeeperRule.VolleyCooldown),
                Is.EqualTo((62.5f, .6f, 7f, 14f)), "docs/69 4.2");
            Assert.That((BeaconkeeperRule.ScatterDamage, BeaconkeeperRule.ScatterReach, BeaconkeeperRule.ScatterSlow,
                BeaconkeeperRule.ScatterSeconds, BeaconkeeperRule.ScatterCooldown), Is.EqualTo((25f, 3f, .5f, 2f, 16f)), "docs/69 4.3");

            // The simulation's copies of the assets (FoundrySimulationSceneValueTests holds them to the assets in Unity).
            DescentSimulation.HeroAbility[] orr = DescentSimulation.SkillsOf(DescentSimulation.Bastion());
            DescentSimulation.HeroAbility[] sable = DescentSimulation.SkillsOf(DescentSimulation.Beaconkeeper());
            Assert.That(orr.Select(s => s.Kind), Is.EqualTo(new[] { AbilityKind.Groundbreak, AbilityKind.HaloCast }));
            Assert.That(sable.Select(s => s.Kind), Is.EqualTo(new[] { AbilityKind.PiercingVolley, AbilityKind.ScatterShot }));
            Assert.That((orr[0].Damage, orr[0].Radius, orr[0].Cooldown, orr[0].Duration, orr[0].Amount), Is.EqualTo((15f, 2.5f, 16f, 1f, 8f)));
            Assert.That((orr[1].Damage, orr[1].Radius, orr[1].Cooldown, orr[1].Duration, orr[1].Amount), Is.EqualTo((32f, .9f, 14f, 0f, 5f)));
            Assert.That((sable[0].Damage, sable[0].Radius, sable[0].Cooldown, sable[0].Duration, sable[0].Amount), Is.EqualTo((62.5f, .6f, 14f, 0f, 7f)));
            Assert.That((sable[1].Damage, sable[1].Radius, sable[1].Cooldown, sable[1].Duration, sable[1].Amount), Is.EqualTo((25f, 3f, 16f, 2f, .5f)));
            Assert.That(orr[0].Amount, Is.EqualTo(BastionRule.RetortShare), "Groundbreak cashes the bank at the flare's share");
            Assert.That(DescentSimulation.SkillsOf(DescentSimulation.Voltwright()).Select(s => s.Kind),
                Is.EqualTo(new[] { AbilityKind.Barrage, AbilityKind.CoilAnchor }), "the Voltwright's built since docs/69 section 14");
            foreach (DescentSimulation.HeroAbility skill in orr.Concat(sable))
                Assert.That(skill.CreateRuntime().Kind, Is.EqualTo(skill.Kind));
        }

        [Test]
        public void TheKindsAreAppendedAndEachIsASkill()
        {
            Assert.That(((int)AbilityKind.Groundbreak, (int)AbilityKind.HaloCast, (int)AbilityKind.PiercingVolley, (int)AbilityKind.ScatterShot),
                Is.EqualTo((9, 10, 11, 12)), "appended, never renumbered: the assets store the number");
            foreach (AbilityKind kind in new[] { AbilityKind.Groundbreak, AbilityKind.HaloCast, AbilityKind.PiercingVolley, AbilityKind.ScatterShot })
                Assert.That(AbilityRuntime.Strikes(kind), Is.True, kind + " strikes at the press");
            Assert.That(AbilityRuntime.Strikes(AbilityKind.Guard), Is.False);

            // Each strikes, so it deals damage; the throws act at once (no seconds), the slam's daze and the ring's slow hold.
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.Groundbreak, 0f, 2.5f, 16f, 1f, 8f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.HaloCast, 0f, .9f, 14f, 0f, 5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.Groundbreak, 15f, 2.5f, 16f, 0f, 8f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.ScatterShot, 25f, 3f, 16f, 0f, .5f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.ScatterShot, 25f, 3f, 16f, 2f, 1f),
                "a slow never roots");
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.PiercingVolley, 62.5f, .6f, 14f, -1f, 7f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.Ward, 0f, 2f, 20f, 0f, .2f),
                "every other skill still holds a while");
            AbilityRuntime volley = AbilityRuntime.Skill(AbilityKind.PiercingVolley, 62.5f, .6f, 14f, 0f, 7f);
            Assert.That(volley.TrySpend(), Is.True);
            Assert.That((volley.IsActive, volley.Remaining), Is.EqualTo((false, 14f)), "it holds no effect, only its cooldown");

            Assert.That(SkillRule.IsAimed(AbilityKind.HaloCast) && SkillRule.IsAimed(AbilityKind.PiercingVolley) && SkillRule.IsAimed(AbilityKind.Rush),
                Is.True);
            Assert.That(SkillRule.IsAimed(AbilityKind.Groundbreak) || SkillRule.IsAimed(AbilityKind.ScatterShot), Is.False);
            Assert.That(SkillRule.IsDash(AbilityKind.HaloCast) || SkillRule.IsDash(AbilityKind.PiercingVolley), Is.False,
                "a throw moves no one: the roots and the jump refuse it nothing");
        }

        [Test]
        public void GroundbreakStrikesItsDamageAndTheBankAtItsShare()
        {
            Assert.That(BastionRule.GroundbreakStrike(15f, 4f, 8f), Is.EqualTo(47f));
            Assert.That(BastionRule.GroundbreakStrike(22.5f, 0f, 8f), Is.EqualTo(22.5f), "an empty bank adds nothing");
            // The bank cashed: emptied, no flare counted; what it held returned.
            var retort = new RetortState();
            retort.Add(3f);
            Assert.That((retort.Cash(), retort.Bank, retort.Flares, retort.Banked), Is.EqualTo((3f, 0f, 0, 3f)));
            Assert.That(retort.Cash(), Is.EqualTo(0f));
        }

        [Test]
        public void TheThrowsHeadingLineAndBand()
        {
            SkillRule.Heading(3f, 4f, out float x, out float y);
            Assert.That((x, y), Is.EqualTo((.6f, .8f)));
            SkillRule.Heading(0f, 0f, out x, out y);
            Assert.That((x, y), Is.EqualTo((0f, -1f)), "none: straight down the floor, as the research's");
            SkillRule.Heading(1e-6f, 0f, out x, out y);
            Assert.That((x, y), Is.EqualTo((0f, -1f)));
            Assert.That(SkillRule.LineEnd(1f, .6f, 5f), Is.EqualTo(4f));

            // The band keeps both edges; each squared radius cast to float.
            Assert.That(SkillRule.WithinBand(4f, 2f, 3f), Is.True, "on the inner edge");
            Assert.That(SkillRule.WithinBand(9f, 2f, 3f), Is.True, "on the outer edge");
            Assert.That(SkillRule.WithinBand(3.99f, 2f, 3f), Is.False, "inside the halo's own circle");
            Assert.That(SkillRule.WithinBand(9.01f, 2f, 3f), Is.False, "beyond the throw");
            Assert.That(SkillRule.WithinBand(0f, 0f, 7f), Is.True, "the volley's band starts at the hero");

            // The line's capsule: Piercing Volley's 7 along +x, 0.6 either side.
            Assert.That(SkillRule.OnPath(5f, .5f, 0f, 0f, 7f, 0f, BeaconkeeperRule.VolleyWidth), Is.True);
            Assert.That(SkillRule.OnPath(5f, .8f, 0f, 0f, 7f, 0f, BeaconkeeperRule.VolleyWidth), Is.False);
        }

        [Test]
        public void ThePilotsMomentsAreDocs69s()
        {
            Assert.That(SkillFootwork.Groundbreaks(SkillFootwork.GuardCrowd, false), Is.True, "a crowd in reach");
            Assert.That(SkillFootwork.Groundbreaks(SkillFootwork.GuardCrowd - 1, false), Is.False);
            Assert.That(SkillFootwork.Groundbreaks(1, true), Is.True, "an elite in reach");
            Assert.That(SkillFootwork.Scatters(SkillFootwork.SigilCrowd, 0, 90f, 90f), Is.True, "a crowd in reach");
            Assert.That(SkillFootwork.Scatters(SkillFootwork.SigilCrowd - 1, SkillFootwork.EscapeCrowd, 50f, 90f), Is.True, "out of a surround");
            Assert.That(SkillFootwork.Scatters(SkillFootwork.SigilCrowd - 1, SkillFootwork.EscapeCrowd, 60f, 90f), Is.False,
                "surrounded at two thirds of its health: not yet");
            Assert.That(SkillFootwork.ThrowInner(AbilityKind.HaloCast, 2f), Is.EqualTo(2f), "beyond the halo's own circle");
            Assert.That(SkillFootwork.ThrowInner(AbilityKind.PiercingVolley, 2f), Is.EqualTo(0f));

            DescentSimulation.HeroAbility[] orr = DescentSimulation.SkillsOf(DescentSimulation.Bastion());
            DescentSimulation.HeroAbility[] sable = DescentSimulation.SkillsOf(DescentSimulation.Beaconkeeper());
            Assert.That(SkillFootwork.ReachOf(orr[0].CreateRuntime()), Is.EqualTo(2.5f), "the slam's circle");
            Assert.That(SkillFootwork.ReachOf(orr[1].CreateRuntime()), Is.EqualTo(5f), "the throw's length");
            Assert.That(SkillFootwork.ReachOf(sable[0].CreateRuntime()), Is.EqualTo(7f));
            Assert.That(SkillFootwork.ReachOf(sable[1].CreateRuntime()), Is.EqualTo(3f), "the ring's circle");
        }

        // ---------------------------------------------------------------------------------------------------------------
        // The simulation
        // ---------------------------------------------------------------------------------------------------------------

        private static IEnumerable<DescentSimulation.FoundryResult> Floors(DescentSimulation.FoundryResult run)
        {
            for (DescentSimulation.FoundryResult floor = run; floor != null; floor = floor.NextFloor)
                yield return floor;
        }

        private static DescentSimulation.FoundryLevers Levers(AutopilotCohort cohort, int skills, bool skillTwoOff = false)
        {
            DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, DescentSimulation.FinaleFloor, PilotRealism.Typical())
                .Copy($"{cohort.Name}, skills {skills}");
            levers.Skills = skills;
            levers.SkillTwoOff = skillTwoOff;
            return levers;
        }

        private static DescentSimulation.FoundryResult Run(DescentSimulation.FoundryHero hero, int seed,
            DescentSimulation.FoundryLevers levers, List<string> trace = null) =>
            DescentSimulation.RunFoundry(hero, seed, levers, DescentSimulation.GloamChain(levers), trace != null ? trace.Add : null);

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

        // Skills 1 is every shipped run: the new heroes' skills 2 and 3 are neither made nor pressed, whatever the lever beside
        // it holds - the run field for field and its trace line for line.
        [Test]
        public void AtSkillsOneTheNewHeroesCarrySkillOneAlone()
        {
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Bastion(), DescentSimulation.Beaconkeeper() })
            {
                DescentSimulation.FoundryLevers shipped = Levers(AutopilotCohort.Careful, 1);
                DescentSimulation.FoundryLevers inert = shipped.Copy("inert");
                inert.SkillTwoOff = true;
                inert.TuneSkill = skill => skill.Cooldown = 1f;
                var a = new List<string>();
                var b = new List<string>();
                DescentSimulation.FoundryResult[] x = Floors(Run(hero, 5, shipped, a)).ToArray();
                DescentSimulation.FoundryResult[] y = Floors(Run(hero, 5, inert, b)).ToArray();
                Assert.That(b, Is.EqualTo(a), hero.Name + ": the trace");
                Assert.That(a.Any(line => line.Contains("skill_used")), Is.False);
                Assert.That(y.Length, Is.EqualTo(x.Length));
                for (int f = 0; f < x.Length; f++)
                    foreach (FieldInfo field in typeof(DescentSimulation.FoundryResult).GetFields(BindingFlags.Public | BindingFlags.Instance))
                        if (field.Name != nameof(DescentSimulation.FoundryResult.NextFloor) &&
                            field.Name != nameof(DescentSimulation.FoundryResult.Levers))
                            Assert.That(Describe(field.GetValue(y[f])), Is.EqualTo(Describe(field.GetValue(x[f]))),
                                $"{hero.Name} floor {f + 1}: {field.Name}");
                Assert.That(x.Sum(r => r.SkillUses.Sum() + r.KitDazed + r.KitSlowed), Is.EqualTo(0));
            }
        }

        // Skills 3, the careful and the clumsy pilot: each skill pressed and striking as the skills' work - Groundbreak dazing
        // and cashing the halo, the throws striking along their lines, Scatter Shot slowing - and a seed replaying line for
        // line.
        [Test]
        public void AtSkillsThreeEachSkillIsPressedAndStrikesAndASeedReplays()
        {
            int[] seeds = { 1, 2, 3 };
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Bastion(), DescentSimulation.Beaconkeeper() })
            foreach (AutopilotCohort cohort in new[] { AutopilotCohort.Careful, AutopilotCohort.Clumsy })
            {
                string where = $"{hero.Name}, {cohort.Name}";
                DescentSimulation.FoundryLevers levers = Levers(cohort, 3);
                DescentSimulation.FoundryResult[] floors = seeds.SelectMany(s => Floors(Run(hero, s, levers))).ToArray();
                Assert.That(floors.Sum(f => f.SkillUses[0]), Is.GreaterThan(0), where + ": skill 2 pressed");
                Assert.That(floors.Sum(f => f.SkillUses[1]), Is.GreaterThan(0), where + ": skill 3 pressed");
                Assert.That(floors.Sum(f => f.SkillDealt[0]), Is.GreaterThan(0f), where + ": skill 2 dealt");
                Assert.That(floors.Sum(f => f.SkillDealt[1]), Is.GreaterThan(0f), where + ": skill 3 dealt");
                if (hero.Id == BastionRule.HeroId)
                    Assert.That(floors.Sum(f => f.KitDazed), Is.GreaterThan(0), where + ": Groundbreak dazes");
                else
                    Assert.That(floors.Sum(f => f.KitSlowed), Is.GreaterThan(0), where + ": Scatter Shot slows");
            }
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Bastion(), DescentSimulation.Beaconkeeper() })
            {
                var first = new List<string>();
                var again = new List<string>();
                Run(hero, 2, Levers(AutopilotCohort.Clumsy, 3), first);
                Run(hero, 2, Levers(AutopilotCohort.Clumsy, 3), again);
                Assert.That(again, Is.EqualTo(first), hero.Name + ": a seed replays line for line");
                Assert.That(first.Any(line => line.Contains("skill_used slot=2")), Is.True);
                Assert.That(first.Any(line => line.Contains("skill_used slot=3")), Is.True);
            }
        }

        // Skills 2 carries skill 2 alone; SkillTwoOff at 3 carries skill 3 alone (the research's s2 and s3 words).
        [Test]
        public void SkillsTwoAndSkillTwoOffCarryOneEach()
        {
            DescentSimulation.FoundryHero sable = DescentSimulation.Beaconkeeper();
            DescentSimulation.FoundryResult[] two = new[] { 1, 2 }.SelectMany(s => Floors(Run(sable, s, Levers(AutopilotCohort.Clumsy, 2)))).ToArray();
            Assert.That((two.Sum(f => f.SkillUses[0]) > 0, two.Sum(f => f.SkillUses[1])), Is.EqualTo((true, 0)), "Piercing Volley alone");
            DescentSimulation.FoundryResult[] three = new[] { 1, 2 }
                .SelectMany(s => Floors(Run(sable, s, Levers(AutopilotCohort.Clumsy, 3, skillTwoOff: true)))).ToArray();
            Assert.That((three.Sum(f => f.SkillUses[0]), three.Sum(f => f.SkillUses[1]) > 0), Is.EqualTo((0, true)), "Scatter Shot alone");
        }

        // Groundbreak cashes the halo: what the plate banked goes out with the slam (RetortCashed), no more than was banked;
        // without the skill nothing is cashed, and with the research's passive off nothing is banked or cashed.
        [Test]
        public void GroundbreakCashesTheHalo()
        {
            DescentSimulation.FoundryHero orr = DescentSimulation.Bastion();
            DescentSimulation.FoundryHero bare = DescentSimulation.Bastion();
            bare.Kit = bare.Kit.Copy();
            bare.Kit.PassiveOff = true;
            float cashed = 0f, banked = 0f;
            foreach (int seed in new[] { 1, 2 })
            {
                DescentSimulation.FoundryResult[] a = Floors(Run(orr, seed, Levers(AutopilotCohort.Clumsy, 2))).ToArray();
                DescentSimulation.FoundryResult[] one = Floors(Run(orr, seed, Levers(AutopilotCohort.Clumsy, 1))).ToArray();
                DescentSimulation.FoundryResult[] b = Floors(Run(bare, seed, Levers(AutopilotCohort.Clumsy, 2))).ToArray();
                cashed += a.Sum(f => f.RetortCashed);
                banked += a.Sum(f => f.RetortBanked);
                Assert.That(one.Sum(f => f.RetortCashed), Is.EqualTo(0f), "no Groundbreak, nothing cashed");
                Assert.That((b.Sum(f => f.RetortBanked), b.Sum(f => f.RetortCashed)), Is.EqualTo((0f, 0f)));
                Assert.That(b.Sum(f => f.SkillUses[0]), Is.GreaterThan(0), "the slam still pressed");
            }
            Assert.That(cashed, Is.GreaterThan(0f), "the slams cashed the bank");
            Assert.That(cashed, Is.LessThanOrEqualTo(banked + 1e-3f));
        }
    }
}
