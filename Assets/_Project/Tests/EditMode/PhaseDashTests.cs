using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // Phase Dash, the Riftblade's skill 1 (docs/46 step 3, built 2026-12-06): the Shield Rush's dash body (HeroDash) with a
    // guard of its own, read into the hero's health (HealthState.SetGuarded), an AbilityRuntime of its own kind
    // (AbilityKind.Dash) on skill 1's cooldown, and the walk it is (Quicksilver Stride's). Pure: the scene's
    // AbilityController and HeroMovementInput and the simulation's RiftWalk step these bodies alike.
    public sealed class PhaseDashTests
    {
        private const float Frame = 1f / 60f;

        private static HeroDash NewDash() =>
            new HeroDash(PhaseDashRule.Length, PhaseDashRule.TravelSeconds, PhaseDashRule.GuardSeconds);

        [Test]
        public void TheNumbersAreDocs46s()
        {
            Assert.That((PhaseDashRule.Length, PhaseDashRule.TravelSeconds, PhaseDashRule.GuardSeconds, PhaseDashRule.CooldownSeconds),
                Is.EqualTo((3f, .2f, .3f, 9f)));
            Assert.That((int)AbilityKind.Dash, Is.EqualTo(6), "appended after docs/57's Ward");
            Assert.That(() => new HeroDash(3f, .2f, -1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(new HeroDash(4f, .3f).GuardSeconds, Is.Zero, "the Shield Rush has no guard");
        }

        // 3 units in 12 frames; the guard read for 18 frames from its first step; no heading at all is straight down.
        [Test]
        public void TheDashTravelsItsLengthInItsTimeAndGuardsFromItsFirstStep()
        {
            HeroDash dash = NewDash();
            dash.StepGuard(Frame);
            Assert.That((dash.Step(Frame), dash.Guarded), Is.EqualTo((0f, false)), "no dash, no guard");
            dash.Begin(3f, 4f);
            Assert.That(dash.HeadingX, Is.EqualTo(.6f).Within(1e-6f));
            Assert.That(dash.HeadingY, Is.EqualTo(.8f).Within(1e-6f));
            float travelled = 0f;
            int moving = 0, guarded = 0;
            for (int i = 0; i < 60; i++)
            {
                dash.StepGuard(Frame);
                float units = dash.Step(Frame);
                if (units > 0f)
                    moving++;
                if (dash.Guarded)
                    guarded++;
                travelled += units;
            }
            Assert.That(travelled, Is.EqualTo(PhaseDashRule.Length).Within(1e-4f), "3 floor units");
            Assert.That(moving, Is.EqualTo(12), "in 0.2 s");
            Assert.That(guarded, Is.EqualTo(18), "guarded 0.3 s from its first step");
            Assert.That(dash.Dashes, Is.EqualTo(1));
            dash.Begin(0f, 0f);
            Assert.That((dash.HeadingX, dash.HeadingY), Is.EqualTo((0f, -1f)), "no heading at all: down the floor");
            Assert.That(() => dash.StepGuard(-1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
        }

        // Walls slide or stop it as they do the walk, and what a wall takes is lost: the guard runs its 0.3 s regardless.
        [Test]
        public void TheRimStopsItAndWhatIsLeftIsLost()
        {
            var arena = new ArenaGeometry(-9f, 9f, 9f);
            var motion = new HeroMotion(2.5f);
            motion.Place(0f, 0f, arena);
            HeroDash dash = NewDash();
            dash.Begin(1f, 0f);
            while (dash.IsDashing)
                dash.Move(motion, arena, Frame);
            Assert.That(motion.X, Is.EqualTo(3f).Within(1e-3f), "its whole length on open floor");
            motion.Place(7f, 0f, arena);
            dash.Begin(1f, 0f);
            int guarded = 0;
            for (int i = 0; i < 30; i++)
            {
                dash.StepGuard(Frame);
                if (dash.Guarded)
                    guarded++;
                if (dash.IsDashing)
                    dash.Move(motion, arena, Frame);
            }
            Assert.That(motion.X, Is.LessThanOrEqualTo(9f - HeroMotion.EdgeMargin + 1e-4f), "the rim stops it");
            Assert.That(dash.IsDashing, Is.False, "what is left is lost, never kept for later");
            Assert.That(guarded, Is.EqualTo(18), "the guard is the dash's clock, not its travel");
        }

        // The guard read in HealthState turns every hit away - a strike, the gate boss's blow, the pit's spill - before
        // armour, the ward or anything that observes a landing, and reports it; unguarded the hit lands as ever.
        [Test]
        public void TheGuardTurnsEveryKindOfHitAwayAndReportsIt()
        {
            var hero = new HealthState(85f);
            hero.SetDamageReduction(.2f);
            hero.RaiseWard(10f);
            var turned = new List<float>();
            int damaged = 0, warded = 0;
            hero.Turned += hit => turned.Add(hit.Amount);
            hero.Damaged += hit => damaged++;
            hero.WardAbsorbed += (hit, absorbed) => warded++;
            hero.SetGuarded(true);
            hero.ApplyDamage(new DamageContext(9f, new HealthState(10f)));          // an enemy's strike
            hero.ApplyDamage(new DamageContext(85f * WardenRule.HeroShare));       // the Warden's slam
            hero.ApplyDamage(new DamageContext(12f, null, false, true));          // a tick, the pit's spill
            Assert.That(turned, Is.EqualTo(new[] { 9f, 17f, 12f }).Within(1e-4f));
            Assert.That((hero.Current, hero.Ward, damaged, warded), Is.EqualTo((85f, 10f, 0, 0)), "nothing landed, the ward untouched");
            hero.ApplyDamage(new DamageContext(0f));
            Assert.That(turned.Count, Is.EqualTo(3), "nothing at all is not a hit turned");
            hero.SetGuarded(false);
            hero.ApplyDamage(new DamageContext(20f));
            Assert.That((turned.Count, damaged, warded), Is.EqualTo((3, 1, 1)), "unguarded, the hit lands");
            Assert.That(hero.Current, Is.EqualTo(85f - (20f * .8f - 10f)).Within(1e-4f), "through armour and the ward as ever");
        }

        // Skill 1's runtime of its own kind: no damage, its radius the dash's length, on its cooldown alone, held through the
        // boss's reveal, shortened by the gear's line; refused while planted or in the air, as the Shield Rush is.
        [Test]
        public void ItRunsOnItsCooldownAloneAsSkillOne()
        {
            AbilityRuntime dash = AbilityRuntime.Skill(AbilityKind.Dash, 0f, PhaseDashRule.Length, PhaseDashRule.CooldownSeconds,
                PhaseDashRule.TravelSeconds, PhaseDashRule.Length);
            Assert.That((dash.Damage, dash.Radius, dash.Cooldown), Is.EqualTo((0f, 3f, 9f)));
            Assert.That(dash.TrySpend(), Is.True);
            Assert.That(dash.TrySpend(), Is.False, "cooling down");
            dash.Tick(5f, true);
            Assert.That(dash.Remaining, Is.EqualTo(9f), "the reveal holds it");
            dash.Tick(9f);
            Assert.That((dash.IsReady, dash.UsesMade), Is.EqualTo((true, 1)));
            dash.ShortenCooldown(.9f);
            Assert.That(dash.Cooldown, Is.EqualTo(8.1f).Within(1e-5f));
            Assert.That(() => AbilityRuntime.Skill(AbilityKind.Dash, 0f, 3f, 9f, 0f, 3f), Throws.InstanceOf<ArgumentOutOfRangeException>(),
                "a dash travels for a time");
            Assert.That(() => AbilityRuntime.Skill(AbilityKind.Dash, 0f, 3f, 9f, .2f, 0f), Throws.InstanceOf<ArgumentOutOfRangeException>(),
                "and a length");
            Assert.That((SkillRule.RefusedWhilePlanted(AbilityKind.Dash, true), SkillRule.RefusedWhileAirborne(AbilityKind.Dash, true)),
                Is.EqualTo((true, true)));
            Assert.That(SkillRule.IsDash(AbilityKind.Dash) && SkillRule.IsDash(AbilityKind.Rush) && !SkillRule.IsDash(AbilityKind.Burst),
                Is.True);
        }

        // Its travel is walking: a full dash fed to the stride from the hero's position before and after each step primes the
        // Daggers' next crit once the stride's clock allows.
        [Test]
        public void ADashPrimesTheNextCrit()
        {
            var arena = new ArenaGeometry(-9f, 9f, 9f);
            var motion = new HeroMotion(2.5f);
            motion.Place(0f, 0f, arena);
            var stride = new MomentumState();
            HeroDash dash = NewDash();
            dash.Begin(0f, 1f);
            while (dash.IsDashing)
            {
                float x = motion.X, y = motion.Y;
                stride.Tick(Frame);
                dash.Move(motion, arena, Frame);
                stride.Walk(MomentumRule.Stride(x, y, motion.X, motion.Y));
            }
            Assert.That(stride.IsPrimed, Is.True, "3 units walked in a dash; the stride needs 2.5");
        }

        // The autopilot's two dash rules: the late escape presses as the gate boss's blow comes due within the guard less a
        // frame; out of a surround of four within their reach under half health. And run_end's hold at the boss's feet.
        [Test]
        public void ThePilotsDashComesAsTheBlowIsDueAndOutOfASurround()
        {
            float due = 1f - (PhaseDashRule.GuardSeconds - Frame) / WardenRule.Telegraph;
            Assert.That(SkillFootwork.BlowDueWithin(0f, WardenRule.Telegraph, PhaseDashRule.GuardSeconds, Frame), Is.False,
                "the mark's first frame is too early");
            Assert.That(SkillFootwork.BlowDueWithin(due - .01f, WardenRule.Telegraph, PhaseDashRule.GuardSeconds, Frame), Is.False);
            Assert.That(SkillFootwork.BlowDueWithin(due + .01f, WardenRule.Telegraph, PhaseDashRule.GuardSeconds, Frame), Is.True);
            Assert.That(PhaseDashRule.Surrounded(4, 40f, 85f), Is.True);
            Assert.That(PhaseDashRule.Surrounded(3, 40f, 85f), Is.False, "three is no surround");
            Assert.That(PhaseDashRule.Surrounded(6, 43f, 85f), Is.False, "at half health or more it kites");
            Assert.That(PhaseDashRule.HoldsAtTheFeet(1f, 1.5f * 1.5f, 1.8f), Is.True, "inside the mark, the boss at the Daggers' reach");
            Assert.That(PhaseDashRule.HoldsAtTheFeet(PhaseDashRule.MarkReach * PhaseDashRule.MarkReach, 1f, 1.8f), Is.False,
                "out of the mark: no hold");
            Assert.That(PhaseDashRule.HoldsAtTheFeet(1f, 2f * 2f, 1.8f), Is.False, "beyond the Daggers' reach: a kite, no hold");
        }
    }
}
