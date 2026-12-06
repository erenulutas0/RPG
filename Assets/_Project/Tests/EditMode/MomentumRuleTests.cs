using System;
using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // Quicksilver Stride, the Riftblade's passive (docs/46 step 2, built 2026-12-06): the stride tracker, and the primed crit
    // in WeaponRuntime.TryAttack - rhythm, primed, rolled - which the scene's Daggers and the simulation's take through one
    // body. Never primed, a runtime strikes as it always did.
    public sealed class MomentumRuleTests
    {
        private const float Frame = 1f / 60f;

        [Test]
        public void TheStridePrimesACritAfterItsWalkAndItsClock()
        {
            Assert.That((MomentumRule.StrideUnits, MomentumRule.CooldownSeconds), Is.EqualTo((2.5f, 1.2f)));
            Assert.That(MomentumRule.Stride(1f, 2f, 4f, 6f), Is.EqualTo(5f), "the floor's metric");
            var stride = new MomentumState();
            Assert.That(stride.IsPrimed, Is.False, "nothing walked");
            stride.Walk(2.4f);
            Assert.That(stride.IsPrimed, Is.False);
            stride.Walk(.1f);
            Assert.That(stride.IsPrimed, Is.True, "2.5 units walked, and the hero starts with the clock run out");
            Assert.That(stride.Spend(), Is.True);
            Assert.That(stride.IsPrimed, Is.False, "spending starts the walk and the clock again");
            stride.Walk(10f);
            Assert.That(stride.Walked, Is.EqualTo(MomentumRule.StrideUnits), "nothing banked");
            for (int i = 0; i < 71; i++)
                stride.Tick(Frame);
            Assert.That(stride.IsPrimed, Is.False, "1.2 s not passed yet: the clock binds");
            stride.Tick(Frame);
            Assert.That(stride.IsPrimed, Is.True, "seventy-two frames are 1.2 s");
            Assert.That(stride.Spent, Is.EqualTo(1));
            Assert.That(new MomentumState().Spend(), Is.False, "nothing primed, nothing spent");
            Assert.That(() => stride.Walk(-1f), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(() => stride.Tick(float.NaN), Throws.InstanceOf<ArgumentOutOfRangeException>());
            Assert.That(MomentumRule.MultiplierOf(DescentSimulation.Daggers().Pattern), Is.EqualTo(2f), "the Daggers' own x2");
            Assert.That(MomentumRule.MultiplierOf(DescentSimulation.Sword().Pattern), Is.EqualTo(MomentumRule.CritMultiplier),
                "a rolled crit's x2 on a weapon that authors none");
        }

        // The walk at the foundry's pace (3.5 units a second) primes in 0.7 s, so the 1.2 s clock binds after a spend; a
        // hero that stands never primes.
        [Test]
        public void AtTheFoundrysPaceTheClockBinds()
        {
            var stride = new MomentumState();
            int frames = 0;
            while (!stride.IsPrimed && frames < 1000)
            {
                stride.Tick(Frame);
                stride.Walk(MomentumRule.Stride(0f, 0f, 3.5f * Frame, 0f));
                frames++;
            }
            Assert.That(frames, Is.InRange(42, 43), "2.5 units at 3.5 a second: 0.7 s");
            stride.Spend();
            frames = 0;
            while (!stride.IsPrimed && frames < 1000)
            {
                stride.Tick(Frame);
                stride.Walk(MomentumRule.Stride(0f, 0f, 3.5f * Frame, 0f));
                frames++;
            }
            Assert.That(frames, Is.EqualTo(72).Within(1), "then 1.2 s, the clock binding");
            var standing = new MomentumState();
            for (int i = 0; i < 600; i++)
                standing.Tick(Frame);
            Assert.That(standing.IsPrimed, Is.False, "standing primes nothing");
        }

        // TryAttack's order: the rhythm first (a rhythm crit never spends the primed one), then the primed crit (it spends
        // it, at the pattern's multiplier), then the rolled chance (never drawn for a primed strike).
        [Test]
        public void ThePrimedCritComesAfterTheRhythmAndBeforeTheRoll()
        {
            WeaponRuntime daggers = DescentSimulation.Daggers().CreateRuntime();
            var stride = new MomentumState();
            daggers.Momentum = stride;
            var target = new HealthState(1000f);
            var hits = new List<string>();
            target.Damaged += context => hits.Add(context.IsCritical ? $"crit {context.Amount:0}" : $"{context.Amount:0}");

            stride.Walk(MomentumRule.StrideUnits);
            Strike(daggers, target);
            Assert.That((daggers.LastStrikeCritical, daggers.LastStrikePrimed), Is.EqualTo((true, true)), "strike 1: primed");
            Assert.That(stride.Spent, Is.EqualTo(1));
            Strike(daggers, target);
            Assert.That((daggers.LastStrikeCritical, daggers.LastStrikePrimed), Is.EqualTo((false, false)), "strike 2: spent");
            stride.Walk(MomentumRule.StrideUnits);
            stride.Tick(MomentumRule.CooldownSeconds);
            Strike(daggers, target);
            Assert.That((daggers.LastStrikeCritical, daggers.LastStrikePrimed), Is.EqualTo((true, false)),
                "strike 3 is the rhythm's: the primed crit kept");
            Assert.That(stride.IsPrimed, Is.True);
            Strike(daggers, target);
            Assert.That((daggers.LastStrikeCritical, daggers.LastStrikePrimed), Is.EqualTo((true, true)), "strike 4 takes it");
            Assert.That(hits, Is.EqualTo(new[] { "crit 12", "6", "crit 12", "crit 12" }), "the Daggers' own x2 each time");

            // A weapon whose every strike would roll a crit: the primed strike draws nothing and is the primed one.
            WeaponRuntime sword = DescentSimulation.Sword().CreateRuntime();
            sword.AddModifier(UpgradeStat.CritChance, new StatModifier(ModifierOperation.Flat, 1f));
            var swordStride = new MomentumState();
            swordStride.Walk(MomentumRule.StrideUnits);
            sword.Momentum = swordStride;
            var struck = new HealthState(1000f);
            float landed = 0f;
            struck.Damaged += context => landed = context.Amount;
            Strike(sword, struck);
            Assert.That((sword.LastStrikeCritical, sword.LastStrikePrimed), Is.EqualTo((true, true)));
            Assert.That(landed, Is.EqualTo(sword.Damage * MomentumRule.CritMultiplier), "x2 where the pattern authors none");
            Strike(sword, struck);
            Assert.That((sword.LastStrikeCritical, sword.LastStrikePrimed), Is.EqualTo((true, false)), "then the roll's");
        }

        // Never primed, a runtime is today's to the bit: the same crits on the same swings and the same landings, with a
        // stride that never primes as without one - every enemy's, the Vanguard's and Ilya's carry none at all.
        [Test]
        public void NeverPrimedARuntimeStrikesAsItAlwaysDid()
        {
            WeaponRuntime plain = DescentSimulation.Daggers().CreateRuntime();
            WeaponRuntime carrying = DescentSimulation.Daggers().CreateRuntime();
            foreach (WeaponRuntime weapon in new[] { plain, carrying })
            {
                weapon.AddModifier(UpgradeStat.CritChance, new StatModifier(ModifierOperation.Flat, .3f));
                weapon.Seed = 77;
            }
            carrying.Momentum = new MomentumState();
            var a = new HealthState(100000f);
            var b = new HealthState(100000f);
            var left = new List<float>();
            var right = new List<float>();
            a.Damaged += context => left.Add(context.IsCritical ? -context.Amount : context.Amount);
            b.Damaged += context => right.Add(context.IsCritical ? -context.Amount : context.Amount);
            for (int i = 0; i < 300; i++)
            {
                Strike(plain, a);
                Strike(carrying, b);
                Assert.That(carrying.LastStrikePrimed, Is.False);
                Assert.That(carrying.LastStrikeCritical, Is.EqualTo(plain.LastStrikeCritical));
            }
            Assert.That(right, Is.EqualTo(left), "the same strikes to the bit");
            Assert.That(plain.Momentum, Is.Null);
        }

        // The strike's facts for the bleed: its landing on its own target after the shares - the Daggers' x2 on an elite,
        // a primed crit's x2 on that (x4 on a Captain's strike) - and never another target's.
        [Test]
        public void TheLastLandingIsTheTargetsAfterItsShares()
        {
            WeaponRuntime daggers = DescentSimulation.Daggers().CreateRuntime();
            daggers.EliteShare = EliteRule.DaggersShare;
            var stride = new MomentumState();
            stride.Walk(MomentumRule.StrideUnits);
            daggers.Momentum = stride;
            var captain = new HealthState(1000f);
            var elites = new IDamageable[] { captain };
            daggers.Tick(10f);
            Assert.That(daggers.TryAttack(captain, null, null, null, null, null, null, elites), Is.True);
            Assert.That(daggers.LastLanding, Is.EqualTo(daggers.Damage * 2f * EliteRule.DaggersShare), "primed x2, elite x2");
            Assert.That(captain.Current, Is.EqualTo(1000f - daggers.LastLanding));
            var grunt = new HealthState(1000f);
            daggers.Tick(10f);
            daggers.TryAttack(grunt, null, null, null, null, null, null, elites);
            Assert.That(daggers.LastLanding, Is.EqualTo(daggers.Damage), "a plain strike on a plain enemy");
            Assert.That(BleedRule.WoundOf(daggers.Damage * 4f, BleedRule.WoundShare), Is.EqualTo(daggers.Damage * 2.4f).Within(1e-4f),
                "a primed crit's wound on a Captain: 60 % of x4");
        }

        private static void Strike(WeaponRuntime weapon, IDamageable target)
        {
            weapon.Tick(10f);
            Assert.That(weapon.TryAttack(target), Is.True);
        }
    }
}
