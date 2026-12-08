using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/69 section 13 (2026-12-08): the Voltwright's skill 2, the Barrage - its pure rule (BarrageRule, the bodies the scene
    // build will call) and the foundry simulation's research skill (KitSkillKind.Barrage on NewHeroKit.Skill2,
    // DescentSimulation.Barrage.cs): pressed by the timing pilot at a crowd and by the clumsy one on cooldown, its shells the
    // skills' work, scaled by the Mortar's build; off, nothing of it is read.
    public sealed class BarrageTests
    {
        [Test]
        public void TheNumbersAreDocs69Section13s()
        {
            Assert.That((BarrageRule.Shells, BarrageRule.ShellDamage, BarrageRule.Cooldown, BarrageRule.Crowd, BarrageRule.GateBossShare),
                Is.EqualTo((3, 34f, 12f, 4, .5f)));
            DescentSimulation.KitSkill barrage = DescentSimulation.Barrage();
            Assert.That((barrage.Kind, barrage.Shells, barrage.Damage, barrage.Cooldown, barrage.Crowd, barrage.BossShare),
                Is.EqualTo((DescentSimulation.KitSkillKind.Barrage, BarrageRule.Shells, BarrageRule.ShellDamage, BarrageRule.Cooldown,
                    BarrageRule.Crowd, BarrageRule.GateBossShare)));
            Assert.That((barrage.Radius, barrage.Reach, barrage.Spread, barrage.Conducts), Is.EqualTo((0f, 0f, false, false)),
                "the salvo, with the Mortar's own blast and reach");
        }

        // A shell deals all of its damage, a gate boss its share; the blast's edge is inside.
        [Test]
        public void AShellLandsWholeAndAGateBossTakesItsShare()
        {
            Assert.That(BarrageRule.OnGateBoss(30f, false, BarrageRule.GateBossShare), Is.EqualTo(30f));
            Assert.That(BarrageRule.OnGateBoss(30f, true, BarrageRule.GateBossShare), Is.EqualTo(15f));
            Assert.That(BarrageRule.OnGateBoss(30f, true, 0f), Is.EqualTo(0f));
            Assert.That(BarrageRule.InBlast(2.5f, 0f, 0f, 0f, 2.5f), Is.True, "the edge");
            Assert.That(BarrageRule.InBlast(2.51f, 0f, 0f, 0f, 2.5f), Is.False);
            Assert.That(BarrageRule.InBlast(1f, 1f, 0f, 0f, 1.5f), Is.True);
        }

        // The densest point: the most enemies in its blast; as many, the nearer the hero; a tie on both keeps the earlier.
        [Test]
        public void TheDensestPointHoldsTheMostThenTheNearest()
        {
            Assert.That(BarrageRule.Denser(1, 9f, false, 0, 0f), Is.True, "the first candidate");
            Assert.That(BarrageRule.Denser(4, 9f, true, 3, 1f), Is.True, "more enemies, farther");
            Assert.That(BarrageRule.Denser(3, 9f, true, 4, 1f), Is.False, "fewer");
            Assert.That(BarrageRule.Denser(4, 1f, true, 4, 9f), Is.True, "as many, nearer");
            Assert.That(BarrageRule.Denser(4, 9f, true, 4, 9f), Is.False, "a tie on both keeps the earlier");
            Assert.That(BarrageRule.FiresNow(BarrageRule.Crowd, BarrageRule.Crowd), Is.True);
            Assert.That(BarrageRule.FiresNow(BarrageRule.Crowd - 1, BarrageRule.Crowd), Is.False);
        }

        // Tess with the Barrage in skill 2's slot (and docs/69 5.8's Coil Anchor in skill 3's): both pressed by the careful pilot
        // and the clumsy one, every press firing its shells, which deal the skills' damage - the first on the press's centre, the
        // timing pilot's on a crowd - with the salvo and with the spread; the shells' arcs land with the lever alone.
        [Test]
        public void TheBarrageFiresItsShellsAsTheSkillsWork()
        {
            DescentSimulation.FoundryLevers clumsy = FoundryBatch.Shipped().Copy("clumsy");
            clumsy.Cohort = AutopilotCohort.Clumsy;
            foreach (bool spread in new[] { false, true })
            {
                DescentSimulation.FoundryHero tess = DescentSimulation.Voltwright();
                tess.Kit = tess.Kit.Copy();
                tess.Kit.Skill2 = DescentSimulation.Barrage();
                tess.Kit.Skill2.Spread = spread;
                tess.Kit.Skill2.Conducts = spread;
                tess.Kit.Skill3 = DescentSimulation.CoilAnchor();
                foreach (DescentSimulation.FoundryLevers levers in new[] { FoundryBatch.Shipped(), clumsy })
                {
                    int presses = 0, anchors = 0, shells = 0, hits = 0, arcs = 0;
                    float dealt = 0f, skills = 0f;
                    foreach (int seed in new[] { 11, 22 })
                        for (DescentSimulation.FoundryResult floor = DescentSimulation.RunFoundry(tess, seed, levers); floor != null; floor = floor.NextFloor)
                        {
                            presses += floor.SkillUses[0];
                            anchors += floor.SkillUses[1];
                            shells += floor.BarrageShells;
                            hits += floor.BarrageHits;
                            arcs += floor.BarrageArcJumps;
                            dealt += floor.BarrageDealt + floor.BarrageArcDealt;
                            skills += floor.SkillDealt[0];
                        }
                    string cell = (spread ? "spread" : "salvo") + ", " + levers.Cohort.Name;
                    Assert.That(presses, Is.GreaterThan(0), cell);
                    Assert.That(anchors, Is.GreaterThan(0), cell + ": Coil Anchor in skill 3's slot");
                    Assert.That(shells, Is.EqualTo(presses * BarrageRule.Shells), cell + ": every press fires its shells");
                    // Every press's first shell lands on its centre, a living enemy; the timing pilot's on a crowd.
                    Assert.That(hits, Is.GreaterThanOrEqualTo(presses), cell + ": the first shell of a press strikes its centre");
                    if (levers.Cohort.TimesTheSkills)
                        Assert.That(hits, Is.GreaterThan(shells), cell + ": the timing pilot's shells strike a crowd");
                    Assert.That(dealt, Is.GreaterThan(0f).And.EqualTo(skills).Within(1e-2f), cell + ": the shells are skill 2's work");
                    Assert.That(arcs > 0, Is.EqualTo(spread), cell + ": the shells arc only with the lever");
                }
            }
        }

        // With a gate boss's share 0 the shells leave the boss to the weapons; and no hero without the skill reads any of it.
        [Test]
        public void OffTheBarrageReadsNothing()
        {
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Voltwright(), DescentSimulation.Vanguard(),
                         DescentSimulation.CinderArcanist(), DescentSimulation.Riftblade() })
                for (DescentSimulation.FoundryResult floor = DescentSimulation.RunFoundry(hero, 11); floor != null; floor = floor.NextFloor)
                    Assert.That((floor.BarrageShells, floor.BarrageHits, floor.SkillUses[0], floor.SkillUses[1]), Is.EqualTo((0, 0, 0, 0)),
                        hero.Name);
            DescentSimulation.FoundryHero tess = DescentSimulation.Voltwright();
            tess.Kit = tess.Kit.Copy();
            tess.Kit.Skill2 = DescentSimulation.Barrage();
            tess.Kit.Skill2.Crowd = 1;
            tess.Kit.Skill2.BossShare = 0f;
            float onBoss = 0f;
            int shells = 0;
            foreach (int seed in new[] { 11, 22 })
                for (DescentSimulation.FoundryResult floor = DescentSimulation.RunFoundry(tess, seed); floor != null; floor = floor.NextFloor)
                {
                    onBoss += floor.WardenFromSkills;
                    shells += floor.BarrageShells;
                }
            Assert.That(shells, Is.GreaterThan(0));
            Assert.That(onBoss, Is.EqualTo(0f), "a gate boss's share 0: no shell lands on it");
        }

        // The shells scale with the Mortar's build (docs/57 3.0, SkillRule.Scaled): a shell is the Mortar's own damage, +6 on its 34 a
        // shell of 40.
        [Test]
        public void AShellScalesWithTheMortarsBuild()
        {
            Assert.That(SkillRule.Scaled(BarrageRule.ShellDamage, 40f, 34f), Is.EqualTo(BarrageRule.ShellDamage * (40f / 34f)).Within(1e-5f));
            Assert.That(SkillRule.Scaled(BarrageRule.ShellDamage, 34f, 34f), Is.EqualTo(BarrageRule.ShellDamage));
        }
    }
}
