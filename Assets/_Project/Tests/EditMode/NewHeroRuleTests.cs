using System;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/69's three new heroes' pure rules (2026-12-06): the Bastion's Retort and Molten Guard (BastionRule, RetortState),
    // the Voltwright's Conductive arcs and Overclock (VoltwrightRule), the Beaconkeeper's Beacon and Signal Flare
    // (BeaconkeeperRule, KindleState) - the bodies the scene build will call and the simulation calls now.
    public sealed class NewHeroRuleTests
    {
        [Test]
        public void TheNumbersAreDocs69s()
        {
            Assert.That((BastionRule.MaximumHealth, BastionRule.WalkFactor, BastionRule.PlateArmor), Is.EqualTo((130f, .85f, 11f)),
                "the plate trimmed from docs/69's 25 to 11 for the scene build (2026-12-07)");
            Assert.That((BastionRule.RetortThreshold, BastionRule.RetortShare, BastionRule.HoldShare), Is.EqualTo((4f, 8f, .5f)));
            Assert.That((BastionRule.MoltenGuardArmor, BastionRule.MoltenGuardSeconds, BastionRule.MoltenGuardCooldown),
                Is.EqualTo((200f, 3f, 12f)));
            Assert.That((VoltwrightRule.MaximumHealth, VoltwrightRule.ArcJumps, VoltwrightRule.ArcReach, VoltwrightRule.ArcShare),
                Is.EqualTo((80f, 2, 3f, .5f)));
            Assert.That((VoltwrightRule.OverclockSpeed, VoltwrightRule.OverclockJumps, VoltwrightRule.OverclockSeconds,
                VoltwrightRule.OverclockCooldown), Is.EqualTo((.6f, 2, 4f, 16f)));
            Assert.That((BeaconkeeperRule.MaximumHealth, BeaconkeeperRule.KindleStacks, BeaconkeeperRule.KindleShare),
                Is.EqualTo((90f, 4, .15f)));
            Assert.That((BeaconkeeperRule.FlareDamage, BeaconkeeperRule.FlareReach, BeaconkeeperRule.FlareMarkSeconds,
                BeaconkeeperRule.FlareMarkShare, BeaconkeeperRule.FlareCooldown), Is.EqualTo((25f, 7f, 5f, .3f, 12f)));
        }

        // The Bastion's walk is the foundry's 3.5 a second times 0.85, through its one body.
        [Test]
        public void TheBastionWalksSlowest()
        {
            Assert.That(BastionRule.Walk(3.5f, BastionRule.WalkFactor), Is.EqualTo(3.5f * .85f));
            Assert.That(BastionRule.Walk(3.5f, BastionRule.WalkFactor), Is.LessThan(3.5f));
        }

        // What the armour keeps off is the hit times the reduction; nothing without armour.
        [Test]
        public void PreventedIsTheHitTimesTheReduction()
        {
            Assert.That(BastionRule.Prevented(10f, .2f), Is.EqualTo(2f).Within(1e-6f));
            Assert.That(BastionRule.Prevented(10f, 0f), Is.EqualTo(0f));
            float reduction = BastionRule.PlateArmor / (BastionRule.PlateArmor + 100f);
            Assert.That(reduction, Is.EqualTo(11f / 111f).Within(1e-6f), "the plate takes about a tenth off a bare Bastion");
        }

        // The halo banks until its threshold, then the next strike's flare releases the whole bank and empties it.
        [Test]
        public void TheHaloFlaresAtItsThresholdAndEmpties()
        {
            var retort = new RetortState(6f);
            retort.Add(2f);
            retort.Add(3.5f);
            Assert.That((retort.IsReady, retort.Release()), Is.EqualTo((false, 0f)), "5.5 banked: no flare yet");
            retort.Add(1f);
            Assert.That(retort.IsReady, Is.True);
            float bank = retort.Release();
            Assert.That((bank, retort.Bank, retort.Flares, retort.Banked), Is.EqualTo((6.5f, 0f, 1, 6.5f)));
            Assert.That(BastionRule.FlareDamage(bank, BastionRule.RetortShare), Is.EqualTo(52f).Within(1e-5f));
            retort.Add(2f);
            Assert.That((retort.Cash(), retort.Bank, retort.Flares), Is.EqualTo((2f, 0f, 1)), "cashed without a flare");
            Assert.Throws<ArgumentOutOfRangeException>(() => retort.Add(-1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RetortState(0f));
        }

        [Test]
        public void TheBastionHoldsItsGroundWhileItsHealthHolds()
        {
            Assert.That(BastionRule.HoldsGround(65f, 130f, .5f, false), Is.True);
            Assert.That(BastionRule.HoldsGround(64f, 130f, .5f, false), Is.False);
            Assert.That(BastionRule.HoldsGround(130f, 130f, .5f, true), Is.False, "the gate boss is kited");
            Assert.That(BastionRule.OnGateBoss(10f, true, BastionRule.RetortBossShare), Is.EqualTo(5f));
            Assert.That(BastionRule.OnGateBoss(10f, false, BastionRule.RetortBossShare), Is.EqualTo(10f));
            Assert.That(BastionRule.GuardsNow(3, false, 130f, 130f, false), Is.True, "a crowd");
            Assert.That(BastionRule.GuardsNow(2, false, 130f, 130f, false), Is.False);
            Assert.That(BastionRule.GuardsNow(0, true, 80f, 130f, false), Is.True, "a blow under 70 %");
            Assert.That(BastionRule.GuardsNow(0, true, 100f, 130f, false), Is.False);
            Assert.That(BastionRule.GuardsNow(0, false, 130f, 130f, true), Is.True, "the gate boss's blow due");
        }

        // An arc is its share of the shell's landing; Overclock's step is the frame times 1 + its speed.
        [Test]
        public void ArcsAndOverclockAreTheirBodies()
        {
            Assert.That(VoltwrightRule.ArcDamage(34f, .5f), Is.EqualTo(17f));
            Assert.That(VoltwrightRule.OverclockStep(1f / 60f, .6f), Is.EqualTo(1f / 60f * 1.6f));
            Assert.That(VoltwrightRule.WithinArc(9f, 3f), Is.True);
            Assert.That(VoltwrightRule.WithinArc(9.0001f, 3f), Is.False);
            Assert.That(VoltwrightRule.OverclocksNow(3, false), Is.True);
            Assert.That(VoltwrightRule.OverclocksNow(2, false), Is.False);
            Assert.That(VoltwrightRule.OverclocksNow(0, true), Is.True, "the gate boss within the Mortar's reach");
        }

        // The Bow's kindling: a stack a shot on the same target up to the cap, none on a new one.
        [Test]
        public void TheBowKindlesATargetItKeeps()
        {
            var kindle = new KindleState(4);
            object a = new object(), b = new object();
            Assert.That(new[] { kindle.Shot(a), kindle.Shot(a), kindle.Shot(a), kindle.Shot(a), kindle.Shot(a), kindle.Shot(a) },
                Is.EqualTo(new[] { 0, 1, 2, 3, 4, 4 }));
            Assert.That(kindle.Shot(b), Is.EqualTo(0), "a new target starts over");
            Assert.That(kindle.Shot(a), Is.EqualTo(0), "and the old one too");
            Assert.That(kindle.KindledShots, Is.EqualTo(5));
            Assert.That(BeaconkeeperRule.KindleExtra(25f, 4, .15f), Is.EqualTo(15f).Within(1e-5f));
            Assert.That(BeaconkeeperRule.KindleExtra(25f, 0, .15f), Is.EqualTo(0f));
            Assert.That(BeaconkeeperRule.MarkedDamage(10f, .3f), Is.EqualTo(13f).Within(1e-5f));
        }

        // The Beacon's aim: the most maximum health, the nearest of those on a tie.
        [Test]
        public void TheBeaconAimsAtTheHeaviest()
        {
            Assert.That(BeaconkeeperRule.Heavier(50f, 9f, false, 0f, 0f), Is.True, "the first candidate");
            Assert.That(BeaconkeeperRule.Heavier(140f, 16f, true, 50f, 1f), Is.True, "heavier, though farther");
            Assert.That(BeaconkeeperRule.Heavier(50f, 1f, true, 140f, 16f), Is.False, "lighter, though nearer");
            Assert.That(BeaconkeeperRule.Heavier(50f, 1f, true, 50f, 4f), Is.True, "as heavy and nearer");
            Assert.That(BeaconkeeperRule.FlaresNow(true, 0), Is.True);
            Assert.That(BeaconkeeperRule.FlaresNow(false, 3), Is.True);
            Assert.That(BeaconkeeperRule.FlaresNow(false, 2), Is.False);
        }

        // Skill 1 of each: Molten Guard a Guard, Overclock and Signal Flare the two kinds appended for them, each made by
        // AbilityRuntime.Skill with what its kind needs; none of them a dash.
        [Test]
        public void TheSkillOnesAreAbilityRuntimes()
        {
            Assert.That((int)AbilityKind.Overclock, Is.EqualTo(7));
            Assert.That((int)AbilityKind.Flare, Is.EqualTo(8));
            AbilityRuntime guard = AbilityRuntime.Skill(AbilityKind.Guard, 0f, BastionRule.MoltenGuardReach, BastionRule.MoltenGuardCooldown,
                BastionRule.MoltenGuardSeconds, BastionRule.MoltenGuardArmor);
            AbilityRuntime overclock = AbilityRuntime.Skill(AbilityKind.Overclock, 0f, VoltwrightRule.OverclockReach,
                VoltwrightRule.OverclockCooldown, VoltwrightRule.OverclockSeconds, VoltwrightRule.OverclockSpeed);
            AbilityRuntime flare = AbilityRuntime.Skill(AbilityKind.Flare, BeaconkeeperRule.FlareDamage, BeaconkeeperRule.FlareReach,
                BeaconkeeperRule.FlareCooldown, BeaconkeeperRule.FlareMarkSeconds, BeaconkeeperRule.FlareMarkShare);
            foreach (AbilityRuntime skill in new[] { guard, overclock, flare })
            {
                Assert.That(skill.TrySpend(), Is.True);
                Assert.That((skill.IsActive, skill.IsReady), Is.EqualTo((true, false)));
                Assert.That(SkillRule.IsDash(skill.Kind), Is.False);
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRuntime.Skill(AbilityKind.Flare, 0f, 7f, 12f, 5f, .3f),
                "a flare deals damage");
        }

        // Signal Flare's splash through its one body (the scene's AbilityController and the simulation's Flare): the splash's
        // damage times the first weapon's build scale.
        [Test]
        public void TheFlaresSplashIsItsBody()
        {
            Assert.That(BeaconkeeperRule.Splash(BeaconkeeperRule.FlareSplashDamage, 1f), Is.EqualTo(10f));
            float scale = SkillRule.Scaled(1f, 30f, 25f);
            Assert.That(BeaconkeeperRule.Splash(10f, scale), Is.EqualTo(10f * scale));
            Assert.That(BeaconkeeperRule.FlareSplash, Is.EqualTo(2f));
        }

        // docs/69's unlocks as built in the scene (2026-12-07): a feat in the run that clears the hero's floor, no weapon - a
        // Warden slam taken (The Foundry), five strikes that each felled three (the Vaults), that floor's elite leader felled
        // within 10 s of walking in (the Gardens); None, every hero before them, asks nothing more. Appended, never renumbered.
        [Test]
        public void TheNewHeroesUnlockByTheirFeats()
        {
            Assert.That(((int)HeroUnlockFeat.None, (int)HeroUnlockFeat.WardenSlamTaken, (int)HeroUnlockFeat.ThreeKillStrikes,
                (int)HeroUnlockFeat.SwiftElites), Is.EqualTo((0, 1, 2, 3)));
            Assert.That(HeroUnlock.FeatDone(HeroUnlockFeat.None, 0, 0, 0), Is.True);
            Assert.That(HeroUnlock.FeatDone(HeroUnlockFeat.WardenSlamTaken, 0, 9, 9), Is.False, "no slam landed");
            Assert.That(HeroUnlock.FeatDone(HeroUnlockFeat.WardenSlamTaken, 1, 0, 0), Is.True);
            Assert.That(HeroUnlock.FeatDone(HeroUnlockFeat.ThreeKillStrikes, 9, 4, 9), Is.False, "four strikes are not five");
            Assert.That(HeroUnlock.FeatDone(HeroUnlockFeat.ThreeKillStrikes, 0, 5, 0), Is.True);
            Assert.That(HeroUnlock.FeatDone(HeroUnlockFeat.SwiftElites, 9, 9, 0), Is.False);
            Assert.That(HeroUnlock.FeatDone(HeroUnlockFeat.SwiftElites, 0, 0, 1), Is.True);
            Assert.That((HeroUnlock.IsThreeKillStrike(2), HeroUnlock.IsThreeKillStrike(3), HeroUnlock.IsThreeKillStrike(7)),
                Is.EqualTo((false, true, true)));
            Assert.That((HeroUnlock.IsSwiftElite(0f), HeroUnlock.IsSwiftElite(10f), HeroUnlock.IsSwiftElite(10.01f),
                HeroUnlock.IsSwiftElite(-1f)), Is.EqualTo((true, true, false, false)));
        }
    }
}
