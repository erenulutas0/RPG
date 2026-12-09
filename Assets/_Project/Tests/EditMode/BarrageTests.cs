using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/69 section 13 (2026-12-08): the Voltwright's skill 2, the Barrage - its pure rule (BarrageRule, the bodies the
    // scene's AbilityController and DevelopmentAutopilot and the simulation call) and, since it was built on 2026-12-09
    // (docs/69 section 14), the foundry simulation's skill 2 of Tess (AbilityKind.Barrage, carried by FoundryLevers.Skills;
    // DescentSimulation.Barrage.cs): pressed by the timing pilot at a crowd and by the clumsy one on cooldown, its shells the
    // skills' work, scaled by the Mortar's build; the research's spread and arcs behind their levers; off, nothing of it is
    // read. TessSkillsTests holds the rest of the build (the kinds, the Coil Anchor, Skills 1 field for field).
    public sealed class BarrageTests
    {
        [Test]
        public void TheNumbersAreDocs69Section13s()
        {
            Assert.That((BarrageRule.Shells, BarrageRule.ShellDamage, BarrageRule.Cooldown, BarrageRule.Crowd, BarrageRule.GateBossShare,
                BarrageRule.MortarReach), Is.EqualTo((3, 34f, 12f, 4, .5f, 4f)));
            DescentSimulation.HeroAbility barrage = DescentSimulation.Barrage();
            Assert.That((barrage.Kind, barrage.Damage, barrage.Radius, barrage.Cooldown, barrage.Duration, barrage.Amount),
                Is.EqualTo((AbilityKind.Barrage, BarrageRule.ShellDamage, BarrageRule.MortarReach, BarrageRule.Cooldown, 0f,
                    (float)BarrageRule.Shells)), "the asset's numbers as the simulation restates them");
            Assert.That(BarrageRule.ShellsOf(barrage.Amount), Is.EqualTo(BarrageRule.Shells));
            DescentSimulation.FoundryLevers shipped = FoundryBatch.Shipped();
            Assert.That((shipped.BarrageSpread, shipped.BarrageArcs, shipped.BarrageCrowd, shipped.BarrageBossShare),
                Is.EqualTo((false, false, BarrageRule.Crowd, BarrageRule.GateBossShare)), "the salvo as designed");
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

        // BarrageRule.Densest, the one body the scene and the simulation find the centre with: a lone enemy near the hero, a
        // pack of three farther off - the pack's member nearest the hero wins; beyond the reach no centre counts, though its
        // blast reaches the pack; the research's skip marks leave the struck out of the count; none in reach, none.
        [Test]
        public void TheDensestBodyFindsThePackWithinReach()
        {
            float[] xs = { 1f, 3f, 3.5f, 3f, 9f };
            float[] ys = { 0f, 0f, 0f, .8f, 0f };
            int best = BarrageRule.Densest(xs, ys, null, xs.Length, 0f, 0f, 4f, 1f, out int densest);
            Assert.That((best, densest), Is.EqualTo((1, 3)), "the pack's nearest member, three in its blast");
            best = BarrageRule.Densest(xs, ys, null, xs.Length, 0f, 0f, 2f, 1f, out densest);
            Assert.That((best, densest), Is.EqualTo((0, 1)), "the pack beyond reach: the lone one");
            best = BarrageRule.Densest(xs, ys, new[] { false, true, true, false, false }, xs.Length, 0f, 0f, 4f, 1f, out densest);
            Assert.That(densest, Is.EqualTo(1), "the struck count for nothing");
            best = BarrageRule.Densest(xs, ys, null, xs.Length, 20f, 0f, 4f, 1f, out densest);
            Assert.That((best, densest), Is.EqualTo((-1, 0)), "nothing within reach");
            best = BarrageRule.Densest(xs, ys, null, 0, 0f, 0f, 4f, 1f, out densest);
            Assert.That(best, Is.EqualTo(-1));
        }

        private static DescentSimulation.FoundryLevers Skills3(DescentSimulation.FoundryLevers levers, string name)
        {
            DescentSimulation.FoundryLevers copy = levers.Copy(name);
            copy.Skills = 3;
            return copy;
        }

        // Tess with the Barrage in skill 2's slot and Coil Anchor in skill 3's (Skills 3): both pressed by the careful pilot and
        // the clumsy one, every press firing its shells, which deal the skills' damage - the first on the press's centre, the
        // timing pilot's on a crowd - with the salvo and with the research's spread; the shells' arcs land with the lever alone.
        [Test]
        public void TheBarrageFiresItsShellsAsTheSkillsWork()
        {
            foreach (bool spread in new[] { false, true })
            {
                DescentSimulation.FoundryLevers careful = Skills3(FoundryBatch.Shipped(), "careful");
                DescentSimulation.FoundryLevers clumsy = Skills3(FoundryBatch.Shipped(), "clumsy");
                clumsy.Cohort = AutopilotCohort.Clumsy;
                foreach (DescentSimulation.FoundryLevers levers in new[] { careful, clumsy })
                {
                    levers.BarrageSpread = levers.BarrageArcs = spread;
                    int presses = 0, anchors = 0, shells = 0, hits = 0, arcs = 0;
                    float dealt = 0f, skills = 0f;
                    foreach (int seed in new[] { 11, 22 })
                        for (DescentSimulation.FoundryResult floor = DescentSimulation.RunFoundry(DescentSimulation.Voltwright(), seed, levers);
                             floor != null; floor = floor.NextFloor)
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

        // At Skills 1 no hero reads any of it; with a gate boss's share 0 the shells leave the boss to the weapons.
        [Test]
        public void OffTheBarrageReadsNothing()
        {
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Voltwright(), DescentSimulation.Vanguard(),
                         DescentSimulation.CinderArcanist(), DescentSimulation.Riftblade() })
                for (DescentSimulation.FoundryResult floor = DescentSimulation.RunFoundry(hero, 11); floor != null; floor = floor.NextFloor)
                    Assert.That((floor.BarrageShells, floor.BarrageHits, floor.SkillUses[0], floor.SkillUses[1]), Is.EqualTo((0, 0, 0, 0)),
                        hero.Name);
            DescentSimulation.FoundryLevers levers = FoundryBatch.Shipped().Copy("barrage, boss share 0");
            levers.Skills = 2;
            levers.BarrageCrowd = 1;
            levers.BarrageBossShare = 0f;
            float onBoss = 0f;
            int shells = 0;
            foreach (int seed in new[] { 11, 22 })
                for (DescentSimulation.FoundryResult floor = DescentSimulation.RunFoundry(DescentSimulation.Voltwright(), seed, levers);
                     floor != null; floor = floor.NextFloor)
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
