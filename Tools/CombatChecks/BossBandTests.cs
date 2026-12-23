using System.Collections.Generic;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/82 (docs/73 task 47): the boss band by hero - the research levers its candidates are read with. A docs/69 hero's
    // share on a gate boss (the simulation kit's SignatureBossShare and SkillsBossShare) and the whole climb's words
    // (WholeClimbResearch.ApplyLever). Section 9's candidate C is the game's own since section 9.7: the Beaconkeeper's two
    // shares, the five gates and floor 1's pit; "gates-before" is the game it was read on. The shares reach the gate boss
    // alone and the docs/69 heroes alone.
    public sealed class BossBandTests
    {
        [Test]
        public void TheBeaconkeepersSharesAreTheGamesAndTheOthersAreOne()
        {
            foreach (DescentSimulation.FoundryHero hero in new[] { DescentSimulation.Bastion(), DescentSimulation.Voltwright() })
                Assert.That((hero.Kit.SignatureBossShare, hero.Kit.SkillsBossShare), Is.EqualTo((1f, 1f)), hero.Name);
            DescentSimulation.FoundryHero sable = DescentSimulation.Beaconkeeper();
            Assert.That((sable.Kit.SignatureBossShare, sable.Kit.SkillsBossShare),
                Is.EqualTo((BeaconkeeperRule.SignatureBossShare, BeaconkeeperRule.SkillsBossShare)).And.EqualTo((.75f, .75f)));
        }

        // docs/82 section 9.7: the shipped game is the confirmed lever's words, number for number and bit for bit - each gate as
        // its floor plays it, floor 1's pit and every hero's shares - and "gates-before" is the game before it.
        [Test]
        public void TheGamePlaysTheConfirmedLeversNumbers()
        {
            const string confirmed = "g3h+nine=4.4:0.56+astro=3.7:0.64+own=sable:0.75+pit1=harm:0.05";
            DescentSimulation.FoundryLevers Read(string words) => WholeClimbResearch.Levers(AutopilotCohort.Careful, PilotRealism.Typical(), words);
            DescentSimulation.FoundryLevers game = Read("none"), lever = Read(confirmed), before = Read("gates-before");
            Assert.That(game.PitFloorOne, Is.EqualTo(lever.PitFloorOne));
            Assert.That(before.PitFloorOne, Is.EqualTo(PitEruptionRule.AsBuilt));
            (float, float, float) One(DescentSimulation.FoundryLevers l) => (l.WardenHealthShare, l.WardenBlowScale, l.WardenWeaponScale);
            Assert.That(One(game), Is.EqualTo(One(lever)).And.EqualTo((15f, .4f, .4f)));
            Assert.That(One(before), Is.EqualTo((10f, .85f, .85f)));
            (float, float, float)[] Later(DescentSimulation.FoundryLevers l)
            {
                var gates = new List<(float, float, float)>();
                for (DescentSimulation.FoundryFloor floor = DescentSimulation.GloamChain(l).Next; floor != null; floor = floor.Next)
                    gates.Add(One(DescentSimulation.LaterFloorLevers(l, floor)));
                return gates.ToArray();
            }
            Assert.That(Later(game).Take(2), Is.EqualTo(Later(lever).Take(2)).And.EqualTo(new[] { (13.5f, .36f, .36f), (7.2f, .46f, .46f) }));
            Assert.That(Later(before).Take(2), Is.EqualTo(new[] { (11f, 7f / 11f, 7f / 11f), (4.7f, 1f, 1f) }));
            Assert.That((lever.NineHealthShare, lever.NineBlowScale, lever.NineWeaponScale),
                Is.EqualTo((DescentSimulation.NineGateShare, DescentSimulation.NineGateBlowScale, DescentSimulation.NineGateWeaponScale)));
            Assert.That((lever.AstronomerHealthShare, lever.AstronomerBlowScale, lever.AstronomerWeaponScale),
                Is.EqualTo((DescentSimulation.AstronomerGateShare, DescentSimulation.AstronomerGateBlowScale, DescentSimulation.AstronomerGateWeaponScale)));
            Assert.That((before.NineHealthShare, before.NineBlowScale, before.NineWeaponScale), Is.EqualTo((3.5f, 1f, 2.5f)));
            Assert.That((before.AstronomerHealthShare, before.AstronomerBlowScale, before.AstronomerWeaponScale), Is.EqualTo((3.4f, 1f, 1.5f)));
            foreach (DescentSimulation.FoundryHero hero in WholeClimbResearch.Heroes().Where(h => h.Kit != null))
            {
                (float, float) own = (hero.Kit.SignatureBossShare, hero.Kit.SkillsBossShare);
                WholeClimbResearch.HeroLever(hero, confirmed);
                Assert.That((hero.Kit.SignatureBossShare, hero.Kit.SkillsBossShare), Is.EqualTo(own), hero.Name);
                WholeClimbResearch.HeroLever(hero, "gates-before");
                Assert.That((hero.Kit.SignatureBossShare, hero.Kit.SkillsBossShare), Is.EqualTo((1f, 1f)), hero.Name + " before");
            }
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
            Assert.That(fullOnBoss, Is.GreaterThan(0f), "at her own share the gate boss takes them");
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
            Assert.That(levers.NineWeaponScale, Is.EqualTo(DescentSimulation.NineFittedWeaponScale * .45f));
            Assert.That((levers.AstronomerHealthShare, levers.AstronomerBlowScale, levers.AstronomerWeaponScale), Is.EqualTo((5.3f, .45f, .45f)));
            Assert.That(WholeClimbResearch.ClimbsGloamChain("g3h+sig=orr:0.8"), Is.True);
            Assert.That(WholeClimbResearch.ClimbsGloamChain("none"), Is.False);
            Assert.That(WholeClimbResearch.ClimbsGloamChain("gates-before"), Is.True);

            var heroes = WholeClimbResearch.Heroes();
            foreach (DescentSimulation.FoundryHero hero in heroes)
                WholeClimbResearch.HeroLever(hero, "g3h+own=tess:0.7,sable:0.6");
            var kits = heroes.Where(h => h.Kit != null).ToDictionary(h => h.Id, h => (h.Kit.SignatureBossShare, h.Kit.SkillsBossShare));
            Assert.That(kits[BastionRule.HeroId], Is.EqualTo((1f, 1f)), "Orr not named");
            Assert.That(kits[VoltwrightRule.HeroId], Is.EqualTo((.7f, .7f)));
            Assert.That(kits[BeaconkeeperRule.HeroId], Is.EqualTo((.6f, .6f)));
            Assert.That(heroes.Count(h => h.Kit == null), Is.EqualTo(3), "the Vanguard, Ilya and Nix carry no kit to move");
            var sable = DescentSimulation.Beaconkeeper();
            WholeClimbResearch.HeroLever(sable, "sig=sable:0.6");
            Assert.That((sable.Kit.SignatureBossShare, sable.Kit.SkillsBossShare), Is.EqualTo((.6f, BeaconkeeperRule.SkillsBossShare)), "the signature's alone");
            WholeClimbResearch.HeroLever(sable, "gates-before+sig=sable:0.75");
            Assert.That((sable.Kit.SignatureBossShare, sable.Kit.SkillsBossShare), Is.EqualTo((.75f, 1f)), "on the game before");
        }

        // The new floors' gates apart (docs/82 section 9's fit): a word after g3h replaces that boss's frame and leaves the
        // other's and floors 1-3's.
        [Test]
        public void ANewFloorsGateIsSetAlone()
        {
            DescentSimulation.FoundryLevers levers = WholeClimbResearch.Levers(AutopilotCohort.Careful, PilotRealism.Typical(), "g3h+nine=4.8:0.5");
            Assert.That((levers.NineHealthShare, levers.NineBlowScale), Is.EqualTo((4.8f, .5f)));
            Assert.That(levers.NineWeaponScale, Is.EqualTo(DescentSimulation.NineFittedWeaponScale * .5f));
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
