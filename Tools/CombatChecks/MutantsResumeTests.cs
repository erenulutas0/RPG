using System;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 70, the resume's pure files (docs/75 section 10) and the loot ledger: what a checkpoint may hold and what
    // it may not. ClimbRestoreTests holds that a good one comes back exactly; these hold that a damaged one is refused, and
    // that the last value allowed is not.
    public sealed class MutantsResumeTests
    {
        private static int Bits(float value) => ClimbBits.Of(value);

        private static void Refused(TestDelegate restore, string why) => Assert.That(restore, Throws.InstanceOf<ArgumentException>(), why);

        [Test]
        public void AResumedHeroIsAliveWithinItsMaximum()
        {
            HealthState Restored(float maximum, float current)
            {
                var hero = new HealthState(50f);
                ClimbStateData.HealthData data = hero.CaptureClimb();
                data.maximumBits = Bits(maximum);
                data.currentBits = Bits(current);
                hero.RestoreClimb(data);
                return hero;
            }

            Assert.That(Restored(80f, 80f).Current, Is.EqualTo(80f), "full health");
            Assert.That(Restored(80f, .5f).Maximum, Is.EqualTo(80f));
            foreach ((float maximum, float current) in new[]
                     {
                         (80f, 0f), (80f, -1f), (80f, 80.5f), (0f, 0f), (-1f, -1f), (float.PositiveInfinity, 5f), (float.NaN, 5f), (80f, float.NaN)
                     })
                Refused(() => Restored(maximum, current), $"{current} of {maximum}");
        }

        [Test]
        public void ASkillsClocksAreNeverNegative()
        {
            AbilityRuntime Restored(Func<ClimbStateData.AbilityData, ClimbStateData.AbilityData> change)
            {
                var skill = new AbilityRuntime(10f, 2f, 8f);
                skill.RestoreClimb(change(skill.CaptureClimb()));
                return skill;
            }

            AbilityRuntime edge = Restored(d =>
            {
                d.remainingBits = d.activeLeftBits = Bits(0f);
                d.usesMade = 0;
                return d;
            });
            Assert.That((edge.Remaining, edge.ActiveLeft, edge.UsesMade), Is.EqualTo((0f, 0f, 0)), "ready, spent and never used");
            foreach (float bad in new[] { -.1f, float.NaN })
            {
                Refused(() => Restored(d => { d.remainingBits = Bits(bad); return d; }), "remaining " + bad);
                Refused(() => Restored(d => { d.activeLeftBits = Bits(bad); return d; }), "active " + bad);
            }
            foreach (float bad in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
                Refused(() => Restored(d => { d.cooldownBits = Bits(bad); return d; }), "cooldown " + bad);
            Refused(() => Restored(d => { d.usesMade = -1; return d; }), "uses");
            Assert.That(() => Restored(d => { d.kind++; return d; }), Throws.InvalidOperationException, "another skill in the slot");
            Assert.That(() => Restored(d => { d.held = false; return d; }), Throws.InvalidOperationException, "no skill in the checkpoint");
        }

        [Test]
        public void TheMinesCountsAreNeverNegative()
        {
            EmberMineField Restored(bool held, int laid, int expired, int replaced)
            {
                var field = new EmberMineField();
                field.RestoreClimb(new ClimbStateData.MinesData { held = held, laid = laid, expired = expired, replaced = replaced });
                return field;
            }

            EmberMineField none = Restored(true, 0, 0, 0);
            Assert.That((none.Count, none.Laid, none.Expired, none.Replaced), Is.EqualTo((0, 0, 0, 0)));
            EmberMineField some = Restored(true, 9, 4, 2);
            Assert.That((some.Count, some.Laid, some.Expired, some.Replaced), Is.EqualTo((0, 9, 4, 2)), "none lies, and the counts go on");
            Refused(() => Restored(false, 1, 0, 0), "no field");
            Refused(() => Restored(true, -1, 0, 0), "laid");
            Refused(() => Restored(true, 0, -1, 0), "expired");
            Refused(() => Restored(true, 0, 0, -1), "replaced");
        }

        [Test]
        public void TheBarHoldsNoMoreThanItsLengthAndTheHeroStandsSomewhere()
        {
            float Restored(float bar, float current)
            {
                var stamina = new HeroStamina(2f, 1.5f, .4f);
                stamina.RestoreClimb(new ClimbStateData.StaminaData { barBits = Bits(bar), currentBits = Bits(current) });
                return stamina.Current;
            }

            Assert.That(Restored(3f, 3f), Is.EqualTo(3f));
            Assert.That(Restored(3f, 0f), Is.EqualTo(0f));
            foreach ((float bar, float current) in new[] { (3f, 3.1f), (3f, -.1f), (3f, float.NaN), (0f, 0f), (float.PositiveInfinity, 1f), (float.NaN, 1f) })
                Refused(() => Restored(bar, current), $"{current} of {bar}");

            void Stand(float x, float y) =>
                new HeroMotion(3f).RestoreClimb(new ClimbStateData.MotionData { xBits = Bits(x), yBits = Bits(y), speedBits = Bits(3f) });
            Assert.That(() => Stand(-4f, 0f), Throws.Nothing);
            foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Refused(() => Stand(bad, 0f), "x " + bad);
                Refused(() => Stand(0f, bad), "y " + bad);
            }
        }

        // The pit's clock runs from 0 to its period, which is 0 again.
        [Test]
        public void ThePitsClockIsWithinItsPeriod()
        {
            float Restored(float seconds)
            {
                var clock = new PitEruptionClock();
                clock.RestoreClimb(Bits(seconds));
                return clock.Seconds;
            }

            Assert.That(Restored(0f), Is.EqualTo(0f));
            Assert.That(Restored(PitEruptionRule.Period - .01f), Is.EqualTo(PitEruptionRule.Period - .01f));
            foreach (float bad in new[] { -.01f, PitEruptionRule.Period, float.NaN })
                Refused(() => Restored(bad), bad.ToString());
        }

        [Test]
        public void TheDropsSerialsGoOnFromTheGates()
        {
            GroundDrops Restored(int added, int magnetFrom, float magnet = 0f)
            {
                var drops = new GroundDrops(new RunState(10));
                ClimbStateData.DropsData data = drops.CaptureClimb();
                data.added = added;
                data.magnetFrom = magnetFrom;
                data.magnetRadiusBits = Bits(magnet);
                drops.RestoreClimb(data);
                return drops;
            }

            Assert.That(() => Restored(0, 0), Throws.Nothing, "nothing dropped yet, no magnet");
            Assert.That(() => Restored(5, 5, 2f), Throws.Nothing, "a magnet taken after the last drop");
            Refused(() => Restored(-1, 0), "added");
            Refused(() => Restored(5, -1), "the magnet's first");
            Refused(() => Restored(5, 6), "a magnet from a drop not made");
            foreach (float bad in new[] { -1f, float.NaN, float.PositiveInfinity })
                Refused(() => Restored(5, 0, bad), "magnet " + bad);
            GroundDrops lying = new GroundDrops(new RunState(10));
            ClimbStateData.DropsData empty = lying.CaptureClimb();
            lying.Add(0f, 0f, 1, 1);
            Assert.That(() => lying.RestoreClimb(empty), Throws.InvalidOperationException, "a drop on the ground");
        }

        [Test]
        public void ALoadoutTakesTheCheckpointsWeaponsAndNoOthers()
        {
            WeaponLoadout Held()
            {
                var loadout = new WeaponLoadout(7);
                loadout.TryAdd("weapon_a", new WeaponRuntime(10f, 1f, 2f));
                loadout.TryAdd("weapon_b", new WeaponRuntime(10f, 1f, 2f));
                return loadout;
            }

            WeaponLoadout Restored(Action<ClimbStateData.LoadoutData> change)
            {
                WeaponLoadout loadout = Held();
                ClimbStateData.LoadoutData data = loadout.CaptureClimb();
                change(data);
                loadout.RestoreClimb(data);
                return loadout;
            }

            Assert.That(Restored(d => d.slots[1].level = WeaponLoadout.MaxOverlevel).At(1).Level, Is.EqualTo(WeaponLoadout.MaxOverlevel));
            Assert.That(Restored(d => d.slots[1].level = 1).At(1).Level, Is.EqualTo(1));
            Refused(() => Restored(d => d.slots[1].level = 0), "level 0");
            Refused(() => Restored(d => d.slots[1].level = WeaponLoadout.MaxOverlevel + 1), "past the last level");
            Assert.That(() => Restored(d => d.slots[1].weaponId = "weapon_c"), Throws.InvalidOperationException, "another weapon");
            Assert.That(() => Restored(d => d.slots = d.slots.Take(1).ToArray()), Throws.InvalidOperationException, "a weapon less");
            Refused(() => Restored(d => d.globalOperations = new int[1]), "an operation without its stat");
            Refused(() => Restored(d => d.globalAmountBits = new int[1]), "an amount without its stat");
            foreach (float bad in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
                Refused(() => Restored(d => d.targetShareFactorBits = Bits(bad)), "share factor " + bad);
        }

        [Test]
        public void ARunsNumbersAreNeverNegativeAndItsSecuredGoldIsPartOfItsGold()
        {
            RunState Restored(Action<ClimbStateData> change)
            {
                var run = new RunState(10);
                var state = new ClimbStateData();
                run.CaptureClimb(state);
                change(state);
                run.RestoreClimb(state);
                return run;
            }

            RunState all = Restored(s => { s.gold = s.securedGold = 40; });
            Assert.That((all.Gold, all.SecuredGold), Is.EqualTo((40, 40)), "all of it secured, as at a gate");
            Refused(() => Restored(s => { s.gold = 40; s.securedGold = 41; }), "more secured than held");
            Refused(() => Restored(s => s.experience = -1), "experience");
            Refused(() => Restored(s => s.level = -1), "level");
            Refused(() => Restored(s => s.bonusUpgrades = -1), "bonus upgrades");
            Refused(() => Restored(s => s.upgradesApplied = -1), "upgrades applied");
            Refused(() => Restored(s => s.gold = -1), "gold");
            Refused(() => Restored(s => s.securedGold = -1), "secured gold");
            var ended = new RunState(10);
            var good = new ClimbStateData();
            ended.CaptureClimb(good);
            ended.End(RunOutcome.Defeat);
            Assert.That(() => ended.RestoreClimb(good), Throws.InvalidOperationException);
        }

        // The profile's ledger (docs/75 sections 8 and 14): a loot moment and a gate bank once in a climb, in order, and an
        // ended climb banks nothing more.
        [Test]
        public void TheLedgerBanksEachMomentAndEachGateOnce()
        {
            var gear = new PlayerProfile().Gear;
            gear.BeginClimb(5);
            Assert.That(new[] { 0, 0, 1, 3, 2, 3, 4 }.Select(m => gear.TryBankLootMoment(5, m)), Is.EqualTo(new[] { true, false, true, true, false, false, true }));
            Assert.That(new[] { 1, 1, 2, 1, 3 }.Select(f => gear.TryBankGate(5, f)), Is.EqualTo(new[] { true, false, true, false, true }));
            Assert.That((gear.GateBankedPast(5, 2), gear.GateBankedPast(5, 3), gear.GateBankedPast(6, 2)), Is.EqualTo((true, false, false)));
            Refused(() => gear.TryBankLootMoment(5, -1), "a moment before the first");
            Refused(() => gear.TryBankGate(5, 0), "no floor 0");
            Assert.That(gear.TryBankGate(6, 1), Is.True, "another climb's first gate");
            Assert.That(gear.TryBankLootMoment(6, 0), Is.True, "and its first moment");
            Assert.That((gear.ClimbSeed, gear.ClimbGateFloor, gear.ClimbLootMoments), Is.EqualTo((6, 1, 1)));
            gear.EndClimb(6);
            Assert.That((gear.TryBankGate(6, 99), gear.TryBankLootMoment(6, 99), gear.GateBankedPast(6, 99)), Is.EqualTo((false, false, true)));
            Assert.That(gear.TryBankLootMoment(7, int.MaxValue), Is.True, "the last number a moment can have");
            Assert.That(gear.TryBankLootMoment(7, int.MaxValue - 1), Is.False);
        }

        [Test]
        public void ABanksRestoredLedgerHoldsACountOfEachKind()
        {
            RunBank Bank() => new RunBank(new RunState(10), new PlayerProfile(), null, true);
            ClimbStateData State(int gold, int[] m, int[] b) => new ClimbStateData
            {
                gates = new[] { new ClimbStateData.GateData { floor = 0, banked = true, gold = gold, materials = m, boosters = b } }
            };
            int[] materials = new int[GearCurrency.MaterialCount], boosters = new int[GearCurrency.BoosterCount];
            materials[1] = 3;
            RunBank bank = Bank();
            bank.RestoreClimb(State(0, materials, boosters));
            Assert.That((bank.Deposited, bank.MaterialDeposited((MaterialKind)1), bank.MaterialDeposited(0)), Is.EqualTo((0, 3, 0)));
            Refused(() => Bank().RestoreClimb(State(-1, materials, boosters)), "gold");
            Refused(() => Bank().RestoreClimb(State(0, null, boosters)), "no materials");
            Refused(() => Bank().RestoreClimb(State(0, materials, new int[GearCurrency.BoosterCount + 1])), "a booster too many");
            boosters[0] = -1;
            Refused(() => Bank().RestoreClimb(State(0, materials, boosters)), "a negative count");
        }

        // A bank with no loot of its own (the hall's runs): the gate secures the gold alone, once, and the end banks the rest.
        [Test]
        public void AGateWithoutLootBanksItsGoldOnce()
        {
            var profile = new PlayerProfile();
            var run = new RunState(10, .5f);
            var bank = new RunBank(run, profile);
            run.AddGold(30);
            bank.SecureGate();
            bank.SecureGate();
            Assert.That((profile.Gold, bank.Deposited), Is.EqualTo((30, 30)));
            run.AddGold(10);
            run.End(RunOutcome.Defeat);
            Assert.That((profile.Gold, bank.Deposited), Is.EqualTo((run.GoldBanked, run.GoldBanked)));
            bank.SecureGate();
            Assert.That(profile.Gold, Is.EqualTo(run.GoldBanked), "an ended run secures nothing");
        }
    }
}
