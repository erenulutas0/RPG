using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/70 section 17 (2026-12-10): the Beaconkeeper's careful gate fights with skills 2 and 3 fall under the 45-65 s band,
    // and the levers measured to bring them back - what a gate boss takes of Piercing Volley and of Scatter Shot (the
    // simulation's FoundryLevers.VolleyBossShare, ScatterBossShare) and of the Beacon's kindling and Signal Flare's mark apart
    // (the simulation kit's BossShare, MarkBossShare). What shipped is docs/82 section 9's: one share of her Bow and one of
    // her skills 1-3 (BeaconkeeperRule.SignatureBossShare, SkillsBossShare); a lever left alone plays them, a lever named is
    // absolute. The levers reach the Beaconkeeper's skills alone, never another hero's run.
    public sealed class SableGateFightTests
    {
        [Test]
        public void TheDefaultsAreTheGames()
        {
            Assert.That((BeaconkeeperRule.SignatureBossShare, BeaconkeeperRule.SkillsBossShare), Is.EqualTo((.75f, .75f)),
                "a gate boss takes three quarters of her Bow and of her skills (docs/82 section 9)");
            Assert.That((BeaconkeeperRule.KindleBossShare, BeaconkeeperRule.MarkBossShare),
                Is.EqualTo((BeaconkeeperRule.BossShare, BeaconkeeperRule.BossShare)), "the kindling and the mark at half, as built (docs/69 4.1)");
            Assert.That(BeaconkeeperRule.BossShare, Is.EqualTo(.5f));
            var levers = new DescentSimulation.FoundryLevers();
            Assert.That(levers.VolleyBossShare, Is.Null, "the kit's share");
            Assert.That(levers.ScatterBossShare, Is.Null);
            DescentSimulation.NewHeroKit kit = DescentSimulation.Beaconkeeper().Kit;
            Assert.That((kit.SignatureBossShare, kit.SkillsBossShare),
                Is.EqualTo((BeaconkeeperRule.SignatureBossShare, BeaconkeeperRule.SkillsBossShare)), "the scene's own numbers");
            Assert.That((kit.BossShare, kit.MarkBossShare), Is.EqualTo((BeaconkeeperRule.KindleBossShare, BeaconkeeperRule.MarkBossShare)),
                "the kindling and the mark at the rule's one share, as the scene's BeaconkeeperKit reads it");
        }

        // The skills' share goes through OnGateBoss's one body: all of it bit for bit at 1, its share on a gate boss only.
        [Test]
        public void TheShareIsOnGateBossesOneBody()
        {
            foreach (float amount in new[] { 0f, 1f, 62.5f, 25f * 1.37f, 81.0625f, 1e-3f, 12345.678f })
            {
                Assert.That(BeaconkeeperRule.OnGateBoss(amount, true, 1f), Is.EqualTo(amount), "x1 is exact on a gate boss");
                Assert.That(BeaconkeeperRule.OnGateBoss(amount, false, .5f), Is.EqualTo(amount), "anyone else takes all of it");
                Assert.That(BeaconkeeperRule.OnGateBoss(amount, true, .5f), Is.EqualTo(amount * .5f));
                Assert.That(BeaconkeeperRule.OnGateBoss(amount, true, 0f), Is.EqualTo(0f));
            }
        }

        // The levers written out at their defaults replay the run before them line for line, field for field (the careful
        // and the clumsy pilot, skills 2 and 3 carried).
        [Test]
        public void AtTheDefaultsSableReplaysLineForLine()
        {
            foreach (AutopilotCohort cohort in new[] { AutopilotCohort.Careful, AutopilotCohort.Clumsy })
            foreach (int seed in new[] { 1, 2 })
            {
                DescentSimulation.FoundryLevers plain = Levers(cohort, 3);
                DescentSimulation.FoundryLevers written = plain.Copy("written");
                written.VolleyBossShare = BeaconkeeperRule.SkillsBossShare;
                written.ScatterBossShare = BeaconkeeperRule.SkillsBossShare;
                DescentSimulation.FoundryHero sable = DescentSimulation.Beaconkeeper();
                DescentSimulation.FoundryHero split = DescentSimulation.Beaconkeeper();
                split.Kit = split.Kit.Copy();
                split.Kit.MarkBossShare = BeaconkeeperRule.BossShare;
                var a = new List<string>();
                var b = new List<string>();
                DescentSimulation.FoundryResult[] x = Floors(Run(sable, seed, plain, a)).ToArray();
                DescentSimulation.FoundryResult[] y = Floors(Run(split, seed, written, b)).ToArray();
                string where = $"{cohort.Name}, seed {seed}";
                Assert.That(b, Is.EqualTo(a), where + ": the trace");
                Assert.That(a.Any(line => line.Contains("skill_used slot=2")), Is.True, where + ": the volley pressed");
                SameFields(x, y, where);
            }
        }

        // At share 0 the gate boss takes nothing from either skill, which still strike the rest; at 0.5 it takes some, and at
        // the game's own.
        [Test]
        public void AtShareZeroTheGateBossTakesNothingFromTheSkills()
        {
            DescentSimulation.FoundryHero sable = DescentSimulation.Beaconkeeper();
            float zeroOnBoss = 0f, zeroDealt = 0f, halfOnBoss = 0f, fullOnBoss = 0f;
            foreach (int seed in new[] { 1, 2, 3 })
            {
                DescentSimulation.FoundryLevers zero = Levers(AutopilotCohort.Careful, 3);
                zero.VolleyBossShare = 0f;
                zero.ScatterBossShare = 0f;
                DescentSimulation.FoundryLevers half = Levers(AutopilotCohort.Careful, 3);
                half.VolleyBossShare = .5f;
                half.ScatterBossShare = .5f;
                DescentSimulation.FoundryResult[] z = Floors(Run(sable, seed, zero)).ToArray();
                zeroOnBoss += z.Sum(f => f.WardenFromSkills);
                zeroDealt += z.Sum(f => f.SkillDealt.Sum());
                halfOnBoss += Floors(Run(sable, seed, half)).Sum(f => f.WardenFromSkills);
                fullOnBoss += Floors(Run(sable, seed, Levers(AutopilotCohort.Careful, 3))).Sum(f => f.WardenFromSkills);
            }
            Assert.That(zeroOnBoss, Is.EqualTo(0f), "nothing of either skill on a gate boss");
            Assert.That(zeroDealt, Is.GreaterThan(0f), "the skills still strike the rest");
            Assert.That(halfOnBoss, Is.GreaterThan(0f));
            Assert.That(fullOnBoss, Is.GreaterThan(0f));
        }

        // The levers reach the Beaconkeeper's skills alone: every other hero carrying its skills 2 and 3 plays the same run,
        // line for line and field for field, with both shares at 0.
        [Test]
        public void TheOtherHeroesAreUntouched()
        {
            var heroes = new[]
            {
                DescentSimulation.Vanguard(), DescentSimulation.CinderArcanist(), DescentSimulation.Riftblade(),
                DescentSimulation.Bastion(), DescentSimulation.Voltwright()
            };
            foreach (DescentSimulation.FoundryHero hero in heroes)
            {
                DescentSimulation.FoundryLevers plain = Levers(AutopilotCohort.Clumsy, 3);
                DescentSimulation.FoundryLevers moved = plain.Copy("moved");
                moved.VolleyBossShare = 0f;
                moved.ScatterBossShare = 0f;
                DescentSimulation.FoundryHero split = hero.Kit != null ? CopyKit(hero, 0f) : hero;
                var a = new List<string>();
                var b = new List<string>();
                DescentSimulation.FoundryResult[] x = Floors(Run(hero, 3, plain, a)).ToArray();
                DescentSimulation.FoundryResult[] y = Floors(Run(split, 3, moved, b)).ToArray();
                Assert.That(b, Is.EqualTo(a), hero.Name + ": the trace");
                SameFields(x, y, hero.Name);
            }
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Helpers (NewHeroSkillsTests' own)
        // ---------------------------------------------------------------------------------------------------------------

        private static DescentSimulation.FoundryHero CopyKit(DescentSimulation.FoundryHero hero, float markShare)
        {
            hero.Kit = hero.Kit.Copy();
            hero.Kit.MarkBossShare = markShare;
            return hero;
        }

        private static void SameFields(DescentSimulation.FoundryResult[] x, DescentSimulation.FoundryResult[] y, string where)
        {
            Assert.That(y.Length, Is.EqualTo(x.Length), where + ": floors");
            for (int f = 0; f < x.Length; f++)
                foreach (FieldInfo field in typeof(DescentSimulation.FoundryResult).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    if (field.Name != nameof(DescentSimulation.FoundryResult.NextFloor) &&
                        field.Name != nameof(DescentSimulation.FoundryResult.Levers))
                        Assert.That(Describe(field.GetValue(y[f])), Is.EqualTo(Describe(field.GetValue(x[f]))),
                            $"{where} floor {f + 1}: {field.Name}");
        }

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
    }
}
