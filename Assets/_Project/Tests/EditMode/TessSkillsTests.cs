using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/69's skills 2 and 3 of the Voltwright, built 2026-12-09 (docs/69 section 14): the Barrage (BarrageTests holds its
    // rule and its shells) and the Coil Anchor, as AbilityKinds in the scene and the simulation - the pure bodies the scene's
    // AbilityController and DevelopmentAutopilot and the foundry simulation share (AbilityRuntime, BarrageRule,
    // VoltwrightRule, SkillFootwork, SigilZone, SkillRule), and the simulation's run: off at FoundryLevers.Skills 1 (every
    // shipped run, field for field), on at 2 and 3 as docs/57's skills are - each pressed, each doing its work, a seed
    // replaying line for line. The scene's side is TessSkillsFlowTests (PlayMode).
    public sealed class TessSkillsTests
    {
        // ---------------------------------------------------------------------------------------------------------------
        // The pure bodies
        // ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void TheNumbersAreDocs69s()
        {
            Assert.That((VoltwrightRule.CoilAnchorDamage, VoltwrightRule.CoilAnchorReach, VoltwrightRule.CoilAnchorSeconds,
                VoltwrightRule.CoilAnchorSlow, VoltwrightRule.CoilAnchorCooldown), Is.EqualTo((4f, 2.5f, 5f, .35f, 20f)), "docs/69 3.2");
            DescentSimulation.HeroAbility[] tess = DescentSimulation.SkillsOf(DescentSimulation.Voltwright());
            Assert.That(tess.Select(s => s.Kind), Is.EqualTo(new[] { AbilityKind.Barrage, AbilityKind.CoilAnchor }),
                "the Barrage in skill 2's slot, Coil Anchor in skill 3's (docs/69 13.4)");
            Assert.That((tess[1].Damage, tess[1].Radius, tess[1].Cooldown, tess[1].Duration, tess[1].Amount),
                Is.EqualTo((4f, 2.5f, 20f, 5f, .35f)));
            foreach (DescentSimulation.HeroAbility skill in tess)
                Assert.That(skill.CreateRuntime().Kind, Is.EqualTo(skill.Kind));
        }

        [Test]
        public void TheKindsAreAppendedAndEachIsASkill()
        {
            Assert.That(((int)AbilityKind.Barrage, (int)AbilityKind.CoilAnchor), Is.EqualTo((15, 16)),
                "appended after the Riftblade's 13 and 14, never renumbered: the assets store the number");
            Assert.That(AbilityRuntime.Strikes(AbilityKind.Barrage), Is.True, "the Barrage strikes at the press");
            Assert.That(AbilityRuntime.Strikes(AbilityKind.CoilAnchor), Is.False, "the coil strikes on its ticks");
            Assert.That(SkillRule.IsAimed(AbilityKind.Barrage) || SkillRule.IsAimed(AbilityKind.CoilAnchor), Is.False, "no aim asked");
            Assert.That(SkillRule.IsDash(AbilityKind.Barrage) || SkillRule.IsDash(AbilityKind.CoilAnchor), Is.False,
                "neither moves the hero: the roots and the jump refuse them nothing");

            // Each deals damage; the Barrage acts at once, the coil holds its seconds and slows under 1.
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.Barrage, 0f, 4f, 12f, 0f, 3f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.Barrage, 34f, 4f, 12f, 0f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.CoilAnchor, 0f, 2.5f, 20f, 5f, .35f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.CoilAnchor, 4f, 2.5f, 20f, 0f, .35f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.CoilAnchor, 4f, 2.5f, 20f, 5f, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill((AbilityKind)17, 4f, 2.5f, 20f, 5f, .35f),
                "nothing past the last kind");
            AbilityRuntime barrage = AbilityRuntime.Skill(AbilityKind.Barrage, 34f, 4f, 12f, 0f, 3f);
            Assert.That(barrage.TrySpend(), Is.True);
            Assert.That((barrage.IsActive, barrage.Remaining), Is.EqualTo((false, 12f)), "at once: nothing holds after it");
            AbilityRuntime coil = AbilityRuntime.Skill(AbilityKind.CoilAnchor, 4f, 2.5f, 20f, 5f, .35f);
            Assert.That(coil.TrySpend(), Is.True);
            Assert.That((coil.IsActive, coil.ActiveLeft), Is.EqualTo((true, 5f)));
        }

        [Test]
        public void ThePilotsMomentsAndReachesAreDocs69s()
        {
            Assert.That(SkillFootwork.Anchors(SkillFootwork.GuardCrowd, false), Is.True, "a crowd in the coil's reach");
            Assert.That(SkillFootwork.Anchors(SkillFootwork.GuardCrowd - 1, false), Is.False);
            Assert.That(SkillFootwork.Anchors(0, true), Is.True, "the gate boss in its reach");
            DescentSimulation.HeroAbility[] tess = DescentSimulation.SkillsOf(DescentSimulation.Voltwright());
            AbilityRuntime barrage = tess[0].CreateRuntime(), coil = tess[1].CreateRuntime();
            Assert.That(SkillFootwork.ReachOf(barrage, 5.5f), Is.EqualTo(5.5f), "the Mortar's reach as the run has it");
            Assert.That(SkillFootwork.ReachOf(coil, 5.5f), Is.EqualTo(2.5f), "the coil's own");
            Assert.That(SkillFootwork.ReachOf(coil), Is.EqualTo(2.5f));
        }

        // The coil's ticks are the glyph's clock (SigilZone): one as it is laid, then every BurnRule.TickSeconds, the last
        // before its seconds end; held through the reveal; put out at once.
        [Test]
        public void TheCoilTicksOnTheGlyphsClock()
        {
            var coil = new SigilZone();
            coil.Begin(0f, 0f, VoltwrightRule.CoilAnchorReach, VoltwrightRule.CoilAnchorSeconds, VoltwrightRule.CoilAnchorSlow);
            Assert.That(coil.Contains(2.5f, 0f), Is.True, "the edge");
            Assert.That(coil.Contains(2.6f, 0f), Is.False);
            int ticks = 0;
            for (int i = 0; i < 400 && coil.IsLive; i++)
                ticks += coil.Tick(1f / 60f, i < 60);
            Assert.That(ticks, Is.EqualTo((int)(VoltwrightRule.CoilAnchorSeconds / BurnRule.TickSeconds + .5f)), "a tick every half second");
            coil.Begin(0f, 0f, 2.5f, 5f, .35f);
            coil.End();
            Assert.That(coil.IsLive, Is.False);
            Assert.That(SkillRule.SlowOn(VoltwrightRule.CoilAnchorSlow, true), Is.EqualTo(VoltwrightRule.CoilAnchorSlow * .5f).Within(1e-6f),
                "the gate boss half");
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

        private static DescentSimulation.FoundryResult Run(int seed, DescentSimulation.FoundryLevers levers, List<string> trace = null) =>
            DescentSimulation.RunFoundry(DescentSimulation.Voltwright(), seed, levers, DescentSimulation.GloamChain(levers),
                trace != null ? trace.Add : null);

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

        // Skills 1 is every shipped run: Tess's skills 2 and 3 are neither made nor pressed, whatever the levers beside it
        // hold - the run field for field and its trace line for line.
        [Test]
        public void AtSkillsOneTessCarriesSkillOneAlone()
        {
            DescentSimulation.FoundryLevers shipped = Levers(AutopilotCohort.Clumsy, 1);
            DescentSimulation.FoundryLevers inert = shipped.Copy("inert");
            inert.SkillTwoOff = true;
            inert.TuneSkill = skill => skill.Cooldown = 1f;
            inert.BarrageSpread = inert.BarrageArcs = true;
            inert.BarrageCrowd = 1;
            inert.BarrageBossShare = 0f;
            foreach (int seed in new[] { 4, 5 })
            {
                var a = new List<string>();
                var b = new List<string>();
                DescentSimulation.FoundryResult[] x = Floors(Run(seed, shipped, a)).ToArray();
                DescentSimulation.FoundryResult[] y = Floors(Run(seed, inert, b)).ToArray();
                Assert.That(b, Is.EqualTo(a), "the trace");
                Assert.That(a.Any(line => line.Contains("skill_used")), Is.False);
                Assert.That(y.Length, Is.EqualTo(x.Length));
                for (int f = 0; f < x.Length; f++)
                    foreach (FieldInfo field in typeof(DescentSimulation.FoundryResult).GetFields(BindingFlags.Public | BindingFlags.Instance))
                        if (field.Name != nameof(DescentSimulation.FoundryResult.NextFloor) &&
                            field.Name != nameof(DescentSimulation.FoundryResult.Levers))
                            Assert.That(Describe(field.GetValue(y[f])), Is.EqualTo(Describe(field.GetValue(x[f]))),
                                $"seed {seed} floor {f + 1}: {field.Name}");
                Assert.That(x.Sum(r => r.SkillUses.Sum() + r.BarrageShells + r.KitSlowed), Is.EqualTo(0));
            }
        }

        // Skills 3, the careful and the clumsy pilot: each skill pressed and dealing the skills' work - the Barrage's shells,
        // the coil's shocks and slows - and a seed replaying line for line.
        [Test]
        public void AtSkillsThreeEachSkillIsPressedAndStrikesAndASeedReplays()
        {
            int[] seeds = { 1, 2, 3 };
            foreach (AutopilotCohort cohort in new[] { AutopilotCohort.Careful, AutopilotCohort.Clumsy })
            {
                string where = "Tess, " + cohort.Name;
                DescentSimulation.FoundryResult[] floors = seeds.SelectMany(s => Floors(Run(s, Levers(cohort, 3)))).ToArray();
                Assert.That(floors.Sum(f => f.SkillUses[0]), Is.GreaterThan(0), where + ": the Barrage pressed");
                Assert.That(floors.Sum(f => f.SkillUses[1]), Is.GreaterThan(0), where + ": the coil laid");
                Assert.That(floors.Sum(f => f.SkillDealt[0]), Is.GreaterThan(0f), where + ": the shells dealt");
                Assert.That(floors.Sum(f => f.SkillDealt[1]), Is.GreaterThan(0f), where + ": the coil shocked");
                Assert.That(floors.Sum(f => f.KitSlowed), Is.GreaterThan(0), where + ": the coil slowed");
                Assert.That(floors.Sum(f => f.BarrageShells), Is.EqualTo(BarrageRule.Shells * floors.Sum(f => f.SkillUses[0])),
                    where + ": three shells a press");
                Assert.That(floors.Sum(f => f.BarrageDealt), Is.EqualTo(floors.Sum(f => f.SkillDealt[0])).Within(1e-2f),
                    where + ": the shells are skill 2's work");
            }
            var first = new List<string>();
            var again = new List<string>();
            Run(2, Levers(AutopilotCohort.Clumsy, 3), first);
            Run(2, Levers(AutopilotCohort.Clumsy, 3), again);
            Assert.That(again, Is.EqualTo(first), "a seed replays line for line");
            Assert.That(first.Any(line => line.Contains("skill_used slot=2 kind=Barrage")), Is.True);
            Assert.That(first.Any(line => line.Contains("skill_used slot=3 kind=CoilAnchor")), Is.True);
        }

        // Skills 2 carries the Barrage alone; SkillTwoOff at 3 carries the coil alone (the research's s2 / barrage and s3 /
        // anchor3 words).
        [Test]
        public void SkillsTwoAndSkillTwoOffCarryOneEach()
        {
            DescentSimulation.FoundryResult[] two = new[] { 1, 2 }.SelectMany(s => Floors(Run(s, Levers(AutopilotCohort.Clumsy, 2)))).ToArray();
            Assert.That((two.Sum(f => f.SkillUses[0]) > 0, two.Sum(f => f.SkillUses[1])), Is.EqualTo((true, 0)), "the Barrage alone");
            DescentSimulation.FoundryResult[] three = new[] { 1, 2 }
                .SelectMany(s => Floors(Run(s, Levers(AutopilotCohort.Clumsy, 3, skillTwoOff: true)))).ToArray();
            Assert.That((three.Sum(f => f.SkillUses[0]), three.Sum(f => f.SkillUses[1]) > 0, three.Sum(f => f.BarrageShells)),
                Is.EqualTo((0, true, 0)), "Coil Anchor alone");
        }

        // The research's shell retune reaches the Barrage through TuneSkill (NewHeroesResearch's shells word): two shells a
        // press, and the cooldown the pilot waits on.
        [Test]
        public void TheShellsAreRetunedThroughTuneSkill()
        {
            DescentSimulation.FoundryLevers levers = Levers(AutopilotCohort.Clumsy, 2);
            levers.TuneSkill = skill =>
            {
                if (skill.Kind != AbilityKind.Barrage)
                    return;
                skill.Amount = 2f;
                skill.Damage = 20f;
            };
            DescentSimulation.FoundryResult[] floors = new[] { 1, 2 }.SelectMany(s => Floors(Run(s, levers))).ToArray();
            int presses = floors.Sum(f => f.SkillUses[0]);
            Assert.That(presses, Is.GreaterThan(0));
            Assert.That(floors.Sum(f => f.BarrageShells), Is.EqualTo(2 * presses));
        }
    }
}
