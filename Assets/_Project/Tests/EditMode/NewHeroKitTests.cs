using System.Collections.Generic;
using System.Reflection;
using Cryptforge.Combat;
using Cryptforge.Core;
using NUnit.Framework;
using UnityEngine;

namespace Cryptforge.Tests
{
    // docs/69's three new heroes' scene bodies (HeroKits, built 2026-12-07 behind development/bastion.txt, voltwright.txt and
    // beaconkeeper.txt), read without a scene: the kit each hero's attacker, health and weapons call, on bare health states
    // standing in for the enemies (their landings are pure; the scene's flows are NewHeroesFlowTests'). Every number is the
    // pure rule's (BastionRule, VoltwrightRule, BeaconkeeperRule) that the foundry simulation plays too.
    public sealed class NewHeroKitTests
    {
        private readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void DestroyWhatWasMade()
        {
            foreach (GameObject made in _made)
                if (made != null)
                    Object.DestroyImmediate(made);
            _made.Clear();
        }

        private (Health hero, Targeting targeting) Hero(float health)
        {
            var body = new GameObject("Kit hero");
            _made.Add(body);
            var hero = body.AddComponent<Health>();
            hero.Initialize(health);
            return (hero, body.AddComponent<Targeting>());
        }

        private Health Enemy(float health)
        {
            var body = new GameObject("Kit enemy");
            _made.Add(body);
            var enemy = body.AddComponent<Health>();
            enemy.Initialize(health);
            return enemy;
        }

        // The Bastion's halo: what the armour kept off is banked (Kept); under RetortThreshold nothing flares; at it the Saw's
        // next strike - the Saw's alone - flares the bank x RetortShare onto its target and every enemy of its circle, a gate
        // boss RetortBossShare of it, and the bank empties.
        [Test]
        public void TheBastionsHaloBanksAndFlaresOnTheSawAlone()
        {
            (Health hero, Targeting targeting) = Hero(BastionRule.MaximumHealth);
            var kit = new BastionKit(hero, targeting);
            var saw = new WeaponRuntime(8f, .2f, 2f);
            var bow = new WeaponRuntime(25f, 1.2f, 5f);
            kit.Signature = saw;
            var target = new HealthState(1000f);
            var near = new HealthState(1000f);
            var boss = new HealthState(1000f);
            kit.IsGateBoss = enemy => ReferenceEquals(enemy, boss);
            var circle = new List<IDamageable> { target, near, boss };
            float flared = -1f;
            kit.Flared += (damage, radius) => flared = damage;

            kit.Kept(3f);
            kit.Kept(0f);
            Assert.That((kit.ArmourPrevented, kit.Retort.Bank, kit.Retort.IsReady), Is.EqualTo((3f, 3f, false)));
            kit.Struck(saw, target, 0f, 0f, circle);
            Assert.That((kit.Flares, target.Current), Is.EqualTo((0, 1000f)), "under the threshold, no flare");
            kit.Kept(1.5f);
            Assert.That(kit.Retort.IsReady, Is.True);
            kit.Struck(bow, target, 0f, 0f, circle);
            Assert.That((kit.Flares, target.Current), Is.EqualTo((0, 1000f)), "the Bow carries no retort");

            kit.Struck(saw, target, 0f, 0f, circle);
            float flare = BastionRule.FlareDamage(4.5f, BastionRule.RetortShare);
            Assert.That(flare, Is.EqualTo(36f));
            Assert.That((kit.Flares, kit.Retort.Bank, flared), Is.EqualTo((1, 0f, flare)));
            Assert.That(1000f - target.Current, Is.EqualTo(flare), "the strike's target, once");
            Assert.That(1000f - near.Current, Is.EqualTo(flare), "every enemy of the circle");
            Assert.That(1000f - boss.Current, Is.EqualTo(BastionRule.OnGateBoss(flare, true, BastionRule.RetortBossShare)), "a gate boss half");
            Assert.That(kit.RetortDealt, Is.EqualTo(flare * 2f + flare * .5f));
            kit.Struck(saw, target, 0f, 0f, circle);
            Assert.That(kit.Flares, Is.EqualTo(1), "the bank emptied: no second flare");
            float plate = BastionRule.PlateArmor / (BastionRule.PlateArmor + 100f);
            Assert.That(BastionRule.Prevented(100f, plate), Is.EqualTo(100f * plate), "the plate keeps its share off a bare hit");
        }

        // docs/75 section 16: every count of run_end's kit, skill and shared weapon keys goes through a checkpoint's text into a
        // resumed run's owners and out again, each its own (a field no owner carried would come back 0); a count or a sum that
        // is no run's is refused. Mirror Riposte's is CombatSetup's own.
        [Test]
        public void EveryCountOfTheKitsSkillsAndSharedWeaponsGoesThroughACheckpoint()
        {
            (Health hero, Targeting targeting) = Hero(100f);
            var kits = new HeroKit[] { new BastionKit(hero, targeting), new VoltwrightKit(hero, targeting), new BeaconkeeperKit(hero, targeting) };
            var ability = hero.gameObject.AddComponent<AbilityController>();
            var shared = new SharedWeaponsKit();
            FieldInfo[] fields = typeof(ClimbStateData.CountersData).GetFields();
            var written = new ClimbStateData.CountersData();
            for (int i = 0; i < fields.Length; i++)
                fields[i].SetValue(written, fields[i].Name.EndsWith("Bits") ? ClimbBits.Of(i + 1.3f) : i + 1);
            var read = JsonUtility.FromJson<ClimbStateData.CountersData>(JsonUtility.ToJson(written));
            var again = new ClimbStateData.CountersData { riposteTurned = written.riposteTurned };
            foreach (HeroKit kit in kits)
            {
                kit.RestoreClimb(read);
                kit.CaptureClimb(again);
            }
            ability.RestoreClimb(read);
            ability.CaptureClimb(again);
            shared.RestoreClimb(read);
            shared.CaptureClimb(again);
            Assert.That(JsonUtility.ToJson(again), Is.EqualTo(JsonUtility.ToJson(written)));
            Assert.That(((BastionKit)kits[0]).ArmourPrevented, Is.EqualTo(ClimbBits.Float(written.armourPreventedBits)));
            Assert.That((ability.BarrageShells, shared.MineCaught), Is.EqualTo((written.barrageShells, written.mineCaught)));

            Assert.That(() => kits[0].RestoreClimb(new ClimbStateData.CountersData { passiveKills = -1 }), Throws.InstanceOf<System.ArgumentException>());
            Assert.That(() => ability.RestoreClimb(new ClimbStateData.CountersData { flareDealtBits = ClimbBits.Of(float.NaN) }),
                Throws.InstanceOf<System.ArgumentException>());
        }

        // The Voltwright's Overclock: every weapon's cooldown runs down OverclockSpeed faster while it holds - through its one
        // body - and its seconds are counted on the frames the attacker fires; nothing without it.
        [Test]
        public void TheVoltwrightsOverclockStepsEveryWeaponFaster()
        {
            (Health hero, Targeting targeting) = Hero(VoltwrightRule.MaximumHealth);
            AbilityRuntime overclock = AbilityRuntime.Skill(AbilityKind.Overclock, 0f, VoltwrightRule.OverclockReach,
                VoltwrightRule.OverclockCooldown, VoltwrightRule.OverclockSeconds, VoltwrightRule.OverclockSpeed);
            var kit = new VoltwrightKit(hero, targeting) { Overclock = overclock };
            const float frame = 1f / 60f;
            Assert.That(kit.WeaponStep(frame), Is.EqualTo(frame), "cooling, or never pressed: the frame's own step");
            kit.Frame(frame);
            Assert.That(kit.OverclockSeconds, Is.Zero);
            Assert.That(overclock.TrySpend(), Is.True);
            Assert.That(kit.IsOverclocked, Is.True);
            Assert.That(kit.WeaponStep(frame), Is.EqualTo(VoltwrightRule.OverclockStep(frame, VoltwrightRule.OverclockSpeed)));
            kit.Frame(frame);
            Assert.That(kit.OverclockSeconds, Is.EqualTo(frame));
            overclock.Tick(VoltwrightRule.OverclockSeconds);
            Assert.That((kit.IsOverclocked, kit.WeaponStep(frame)), Is.EqualTo((false, frame)), "its seconds over");
            Assert.That(VoltwrightKit.MostJumps, Is.EqualTo(VoltwrightRule.ArcJumps + VoltwrightRule.OverclockJumps));
            var mortar = new WeaponRuntime(34f, 1.8f, 4f);
            kit.Signature = mortar;
            var lone = new HealthState(100f);
            kit.Struck(mortar, lone, 0f, 0f, null);
            Assert.That((kit.ArcJumps, lone.Current), Is.EqualTo((0, 100f)), "no landing yet, no arc: nothing to share");
        }

        // The Beaconkeeper's Bow: each shot on the target of its last kindles it - a stack a shot up to KindleStacks, each
        // KindleShare of the shot's landing more (a gate boss BossShare of the extra) - a new target starts over, and only the
        // Bow kindles.
        [Test]
        public void TheBeaconkeepersBowKindlesATargetItKeeps()
        {
            (Health hero, Targeting targeting) = Hero(BeaconkeeperRule.MaximumHealth);
            var kit = new BeaconkeeperKit(hero, targeting);
            var bow = new WeaponRuntime(25f, 1.2f, 5f);
            var saw = new WeaponRuntime(8f, .2f, 2f);
            kit.Signature = bow;
            var target = new HealthState(10000f);
            var other = new HealthState(10000f);
            var boss = new HealthState(10000f);
            kit.IsGateBoss = enemy => ReferenceEquals(enemy, boss);

            float Shoot(WeaponRuntime weapon, HealthState at)
            {
                weapon.Tick(10f);
                float before = at.Current;
                Assert.That(weapon.TryAttack(at, hero), Is.True);
                kit.Struck(weapon, at, 0f, 0f, null);
                return before - at.Current;
            }

            Assert.That(Shoot(bow, target), Is.EqualTo(bow.LastLanding), "the first shot on a target: no stack");
            Assert.That(kit.KindleStacks, Is.Zero);
            for (int stacks = 1; stacks <= BeaconkeeperRule.KindleStacks + 1; stacks++)
            {
                float dealt = Shoot(bow, target);
                int held = Mathf.Min(stacks, BeaconkeeperRule.KindleStacks);
                Assert.That(kit.KindleStacks, Is.EqualTo(held));
                float extra = BeaconkeeperRule.KindleExtra(bow.LastLanding, held, BeaconkeeperRule.KindleShare);
                Assert.That(dealt, Is.EqualTo(bow.LastLanding + extra).Within(1e-3f), "shot " + stacks);
            }
            Assert.That(kit.KindledShots, Is.EqualTo(BeaconkeeperRule.KindleStacks + 1));
            Assert.That(Shoot(bow, other), Is.EqualTo(bow.LastLanding), "a new target starts over");
            Assert.That(kit.KindleTarget, Is.SameAs(other));
            Shoot(bow, boss);
            float onBoss = Shoot(bow, boss);
            float half = BeaconkeeperRule.OnGateBoss(BeaconkeeperRule.KindleExtra(bow.LastLanding, 1, BeaconkeeperRule.KindleShare), true,
                BeaconkeeperRule.BossShare);
            Assert.That(onBoss, Is.EqualTo(bow.LastLanding + half).Within(1e-3f), "a gate boss half of the extra");
            int before = kit.KindledShots;
            Shoot(saw, boss);
            Shoot(saw, boss);
            Assert.That(kit.KindledShots, Is.EqualTo(before), "the Saw kindles nothing");
        }

        // The Bow the run hands the Beaconkeeper's kit takes her share of a gate boss (BeaconkeeperRule.SignatureBossShare, docs/82
        // section 9) over the share the gear gave it, through the loadout's one body: its landings on the gate boss carry it, those
        // on anyone else are whole. Another kit's signature is left as the loadout has it.
        [Test]
        public void TheBeaconkeepersBowTakesItsShareOnAGateBossAlone()
        {
            (Health hero, Targeting targeting) = Hero(BeaconkeeperRule.MaximumHealth);
            foreach (float gear in new[] { 1f, 1.06f })
            {
                var kit = new BeaconkeeperKit(hero, targeting);
                var bow = new WeaponRuntime(25f, 1.2f, 5f) { GateBossShare = gear };
                kit.TakeUp(bow);
                Assert.That(kit.Signature, Is.SameAs(bow));
                Assert.That(bow.GateBossShare, Is.EqualTo(WeaponLoadout.ShareOf(gear, BeaconkeeperRule.SignatureBossShare)));
                var boss = new HealthState(1000f);
                var other = new HealthState(1000f);
                Assert.That(bow.TryAttack(boss, hero, gateBoss: boss), Is.True);
                Assert.That(1000f - boss.Current, Is.EqualTo(25f * gear * BeaconkeeperRule.SignatureBossShare).Within(1e-3f), "the gate boss");
                bow.Tick(10f);
                Assert.That(bow.TryAttack(other, hero, gateBoss: boss), Is.True);
                Assert.That(1000f - other.Current, Is.EqualTo(25f), "anyone else all of it");
            }
            var saw = new WeaponRuntime(8f, .2f, 2f);
            new BastionKit(hero, targeting).TakeUp(saw);
            Assert.That(saw.GateBossShare, Is.EqualTo(1f));
        }

        // Signal Flare's mark (BeaconkeeperKit.Mark, IStrikeMark.On): one enemy at a time, every landing of the hero's weapons on
        // it FlareMarkShare more for its seconds (a gate boss BossShare of the share), nothing on any other; a weapon that
        // carries it reads it on every landing, after LastLanding is taken.
        [Test]
        public void SignalFlaresMarkAddsItsShareOnTheMarkedAlone()
        {
            (Health hero, Targeting targeting) = Hero(BeaconkeeperRule.MaximumHealth);
            var kit = new BeaconkeeperKit(hero, targeting);
            Health marked = Enemy(500f);
            Health other = Enemy(500f);
            Assert.That(kit.On(marked, 10f, false), Is.EqualTo(10f), "no mark yet");
            kit.Mark(marked, BeaconkeeperRule.FlareMarkSeconds);
            Assert.That((kit.Marked, kit.Marks), Is.EqualTo((marked, 1)));
            Assert.That(kit.MarkEnds, Is.EqualTo(Time.time + BeaconkeeperRule.FlareMarkSeconds).Within(1e-3f));
            Assert.That(kit.On(marked, 10f, false), Is.EqualTo(BeaconkeeperRule.MarkedDamage(10f, BeaconkeeperRule.FlareMarkShare)));
            Assert.That(kit.On(marked, 10f, true), Is.EqualTo(BeaconkeeperRule.MarkedDamage(10f,
                BeaconkeeperRule.OnGateBoss(BeaconkeeperRule.FlareMarkShare, true, BeaconkeeperRule.BossShare))), "a gate boss half");
            Assert.That(kit.On(other, 10f, false), Is.EqualTo(10f), "the unmarked take the landing as it is");
            Assert.That(kit.MarkDealt, Is.EqualTo(3f + 1.5f).Within(1e-4f));
            kit.Mark(other, BeaconkeeperRule.FlareMarkSeconds);
            Assert.That((kit.Marked, kit.Marks), Is.EqualTo((other, 2)), "the last flare's mark alone");
            Assert.That(kit.On(marked, 10f, false), Is.EqualTo(10f));

            var bow = new WeaponRuntime(25f, 1.2f, 5f) { Mark = kit };
            var bare = new HealthState(500f);
            Assert.That(bow.TryAttack(bare, hero), Is.True);
            Assert.That((bow.LastLanding, 500f - bare.Current), Is.EqualTo((25f, 25f)), "a body the mark is not on");
        }

        // The Bow's aim: with no elite or gate boss in reach (IsHeavy says none), the kit leaves the nearest to the attacker;
        // only the Bow aims.
        [Test]
        public void TheBeaconAimsAtNothingWithoutAnEliteOrTheGateBoss()
        {
            (Health hero, Targeting targeting) = Hero(BeaconkeeperRule.MaximumHealth);
            var kit = new BeaconkeeperKit(hero, targeting);
            var bow = new WeaponRuntime(25f, 1.2f, 5f);
            kit.Signature = bow;
            Assert.That(kit.Aim(bow, 5f), Is.Null, "no IsHeavy handed over");
            kit.IsHeavy = enemy => false;
            Assert.That(kit.Aim(bow, 5f), Is.Null, "nothing heavy: the nearest, the attacker's own Acquire");
            Assert.That(kit.Aim(new WeaponRuntime(8f, .2f, 2f), 2f), Is.Null, "only the Bow aims");
        }
    }
}
