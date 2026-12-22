using System.Collections.Generic;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/82 (docs/73 task 47): the boss band by hero - the research levers its candidates are read with. A docs/69 hero's
    // share on a gate boss (the simulation kit's SignatureBossShare and SkillsBossShare, 1 as built) and the whole climb's
    // g3h words (WholeClimbResearch.ApplyLever). Research only: the defaults are as built, so nothing a default run reads
    // moves; the shares reach the gate boss alone and the docs/69 heroes alone.
    public sealed class BossBandTests
    {
        [Test]
        public void TheSharesAreOneAsBuilt()
        {
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Bastion(), DescentSimulation.Voltwright(), DescentSimulation.Beaconkeeper() })
                Assert.That((hero.Kit.SignatureBossShare, hero.Kit.SkillsBossShare), Is.EqualTo((1f, 1f)), hero.Name);
        }

        // The signature's share is the gate boss's alone: at half, the Bastion's Saw deals less a second of each gate fight,
        // the fights run longer, and the first floor up to its gate boss is the same run.
        [Test]
        public void TheSignaturesShareTakesTheGateBossAlone()
        {
            float fullRate = 0f, halfRate = 0f, fullFight = 0f, halfFight = 0f;
            foreach (int seed in new[] { 1, 2, 3 })
            {
                DescentSimulation.FoundryResult full = Run(DescentSimulation.Bastion(), seed, AutopilotCohort.Careful);
                DescentSimulation.FoundryHero halved = DescentSimulation.Bastion();
                halved.Kit.SignatureBossShare = .5f;
                DescentSimulation.FoundryResult half = Run(halved, seed, AutopilotCohort.Careful);
                Assert.That(half.GateReadyClock, Is.EqualTo(full.GateReadyClock), $"seed {seed}: the floor up to its gate");
                Assert.That(half.GateReadyKills, Is.EqualTo(full.GateReadyKills), $"seed {seed}: the floor up to its gate");
                Assert.That(full.BossSeconds, Is.GreaterThan(0f), $"seed {seed}: the gate boss felled");
                fullRate += Signature(full) / full.BossSeconds;
                halfRate += Signature(half) / half.BossSeconds;
                fullFight += full.BossSeconds;
                halfFight += half.BossSeconds;
            }
            Assert.That(halfRate, Is.LessThan(fullRate * .75f), "the Saw a second of the gate fight");
            Assert.That(halfFight, Is.GreaterThan(fullFight), "the gate fights");
        }

        // The skills' share: at 0 a gate boss takes nothing from the Beaconkeeper's skills 2 and 3, which still strike the
        // rest.
        [Test]
        public void TheSkillsShareSparesTheGateBossAlone()
        {
            float onBoss = 0f, dealt = 0f, fullOnBoss = 0f;
            foreach (int seed in new[] { 1, 2, 3 })
            {
                DescentSimulation.FoundryHero spared = DescentSimulation.Beaconkeeper();
                spared.Kit.SkillsBossShare = 0f;
                DescentSimulation.FoundryResult zero = Run(spared, seed, AutopilotCohort.Careful, 3);
                onBoss += zero.WardenFromSkills;
                dealt += zero.SkillDealt.Sum();
                fullOnBoss += Run(DescentSimulation.Beaconkeeper(), seed, AutopilotCohort.Careful, 3).WardenFromSkills;
            }
            Assert.That(onBoss, Is.EqualTo(0f), "nothing of skills 2 and 3 on a gate boss");
            Assert.That(dealt, Is.GreaterThan(0f), "the skills still strike the rest");
            Assert.That(fullOnBoss, Is.GreaterThan(0f), "as built the gate boss takes them");
        }

        // The research words: g3h sets docs/70's shares and scales on floors 1-3 and docs/71's g3h frame on Nine and the
        // Astronomer; "sig=" and "own=" reach the named docs/69 hero's kit alone.
        [Test]
        public void TheWholeClimbsWordsSetWhatTheySay()
        {
            DescentSimulation.FoundryLevers levers = WholeClimbResearch.Levers(AutopilotCohort.Careful, PilotRealism.Typical(), "g3h");
            Assert.That((levers.WardenHealthShare, levers.WardenBlowScale, levers.WardenWeaponScale), Is.EqualTo((15f, .4f, .4f)));
            Assert.That((levers.RegentHealthShare, levers.RegentBlowScale, levers.RegentWeaponScale), Is.EqualTo((13.5f, .36f, .36f)));
            Assert.That((levers.MyrrHealthShare, levers.MyrrBlowScale, levers.MyrrWeaponScale), Is.EqualTo((7.2f, .46f, .46f)));
            Assert.That((levers.NineHealthShare, levers.NineBlowScale), Is.EqualTo((5.3f, .45f)));
            Assert.That(levers.NineWeaponScale, Is.EqualTo(DescentSimulation.NineGateWeaponScale * .45f));
            Assert.That((levers.AstronomerHealthShare, levers.AstronomerBlowScale, levers.AstronomerWeaponScale), Is.EqualTo((5.3f, .45f, .45f)));
            Assert.That(WholeClimbResearch.ClimbsGloamChain("g3h+sig=orr:0.8"), Is.True);
            Assert.That(WholeClimbResearch.ClimbsGloamChain("none"), Is.False);

            var heroes = WholeClimbResearch.Heroes();
            foreach (DescentSimulation.FoundryHero hero in heroes)
                WholeClimbResearch.HeroLever(hero, "g3h+own=tess:0.7,sable:0.6");
            var kits = heroes.Where(h => h.Kit != null).ToDictionary(h => h.Id, h => (h.Kit.SignatureBossShare, h.Kit.SkillsBossShare));
            Assert.That(kits[BastionRule.HeroId], Is.EqualTo((1f, 1f)), "Orr not named");
            Assert.That(kits[VoltwrightRule.HeroId], Is.EqualTo((.7f, .7f)));
            Assert.That(kits[BeaconkeeperRule.HeroId], Is.EqualTo((.6f, .6f)));
            Assert.That(heroes.Count(h => h.Kit == null), Is.EqualTo(3), "the Vanguard, Ilya and Nix carry no kit to move");
            var sable = DescentSimulation.Beaconkeeper();
            WholeClimbResearch.HeroLever(sable, "sig=sable:0.75");
            Assert.That((sable.Kit.SignatureBossShare, sable.Kit.SkillsBossShare), Is.EqualTo((.75f, 1f)), "the signature's alone");
        }

        // The new floors' gates apart (docs/82 section 9's fit): a word after g3h replaces that boss's frame and leaves the
        // other's and floors 1-3's.
        [Test]
        public void ANewFloorsGateIsSetAlone()
        {
            DescentSimulation.FoundryLevers levers = WholeClimbResearch.Levers(AutopilotCohort.Careful, PilotRealism.Typical(), "g3h+nine=4.8:0.5");
            Assert.That((levers.NineHealthShare, levers.NineBlowScale), Is.EqualTo((4.8f, .5f)));
            Assert.That(levers.NineWeaponScale, Is.EqualTo(DescentSimulation.NineGateWeaponScale * .5f));
            Assert.That((levers.AstronomerHealthShare, levers.AstronomerBlowScale, levers.AstronomerWeaponScale), Is.EqualTo((5.3f, .45f, .45f)));
            Assert.That(levers.WardenHealthShare, Is.EqualTo(15f));
            levers = WholeClimbResearch.Levers(AutopilotCohort.Careful, PilotRealism.Typical(), "g3h+astro=4:0.6");
            Assert.That((levers.AstronomerHealthShare, levers.AstronomerBlowScale, levers.AstronomerWeaponScale), Is.EqualTo((4f, .6f, .6f)));
            Assert.That(levers.NineHealthShare, Is.EqualTo(5.3f));
            Assert.That(() => WholeClimbResearch.Levers(AutopilotCohort.Careful, PilotRealism.Typical(), "g3h+nine=4.8"), Throws.ArgumentException);
        }

        private static float Signature(DescentSimulation.FoundryResult floor) =>
            floor.WeaponWork.Where(w => w.Id == WeaponRoster.CinderSawId).Sum(w => w.DealtWarden);

        private static DescentSimulation.FoundryResult Run(DescentSimulation.FoundryHero hero, int seed, AutopilotCohort cohort, int skills = 1)
        {
            DescentSimulation.FoundryLevers levers = FoundryCohorts.Levers(cohort, 1, PilotRealism.Typical()).Copy("docs/82");
            levers.Skills = skills;
            return DescentSimulation.RunFoundry(hero, seed, levers);
        }
    }
}
