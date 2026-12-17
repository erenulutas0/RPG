using System.Collections.Generic;
using System.Linq;
using Cryptforge.Analytics;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 55, Analytics/: the rules a mutant survived in the files Tools/CombatChecks compiles, each stated as a
    // test.
    public sealed class MutantsAnalyticsTests
    {
        // LifetimeCountersStore.cs:196: a count the file does not hold reads as none - an Anvil never struck has no success,
        // whichever field the file leaves out.
        [Test]
        public void ACountTheFileLeavesOutReadsAsNone()
        {
            LifetimeCounters counters = LifetimeCountersStore.Read("{\"saveVersion\": 1, \"revision\": 2, \"launches\": 4}");
            Assert.That((counters.Launches, counters.RunsStarted, counters.Deaths, counters.AnvilAttempts, counters.AnvilSuccesses),
                Is.EqualTo((4, 0, 0, 0, 0)));
        }

        // RunTelemetry.cs:1219: a wave the room before left open is closed by the next room's start - a clear there with no
        // wave started in it is not logged.
        [Test]
        public void ANewRoomClosesTheWaveTheRoomBeforeLeftOpen()
        {
            var recorder = new Recorder();
            recorder.Telemetry.Begin();
            recorder.Telemetry.ObserveProgress(1, "floor_ember_halls", 1, RoomKind.Combat, null);
            recorder.Telemetry.RecordWaveStart(1, 2, 3);
            recorder.Telemetry.ObserveProgress(1, "floor_ember_halls", 2, RoomKind.Combat, null);
            recorder.Telemetry.RecordWaveClear(1, 2, 9);
            Assert.That(recorder.Events(), Is.EqualTo(new[] { "session_start", "run_start", "room_start", "wave_start", "room_complete", "room_start" }));
        }

        // RunTelemetry.cs:970: a refused skill's cooldown is written as it stands, under a second too - only none or less
        // is 0.
        [Test]
        public void ARefusalWritesACooldownUnderASecond()
        {
            var recorder = new Recorder();
            recorder.Telemetry.Begin();
            recorder.Telemetry.ObserveProgress(1, "floor_ember_halls", 1, RoomKind.Combat, null);
            recorder.Telemetry.RecordAbilityRefused(1, RunTelemetry.RefusedCooling, 0.5);
            recorder.Telemetry.RecordAbilityRefused(1, RunTelemetry.RefusedCooling, -1.0);
            List<string> refusals = recorder.Lines().Where(l => l.Contains("\"event\":\"ability_refused\"")).ToList();
            Assert.That(refusals.Count, Is.EqualTo(2));
            Assert.That(refusals[0], Does.Contain("\"cooldown_sec\":0.500"));
            Assert.That(refusals[1], Does.Contain("\"cooldown_sec\":0.000"));
        }

        // RunTelemetry.cs:1551: a line of the weapon the run started with names that weapon, as a line of any weapon taken
        // later does - the first weapon card is read too.
        [Test]
        public void ALineOfTheStartingWeaponNamesIt()
        {
            var recorder = new Recorder(categories: true);
            recorder.Telemetry.Begin();
            recorder.Telemetry.ObserveProgress(1, "floor_ember_halls", 1, RoomKind.Swarm, null);
            recorder.Run.GrantBonusUpgrade();
            UpgradeOffer offer = recorder.Upgrades.CurrentOffer;
            int sword = -1;
            for (int i = 0; i < offer.Choices.Count && sword < 0; i++)
            {
                if (offer.Choices[i].Category == OfferCategory.WeaponUpgrade && offer.Choices[i].Id.StartsWith("line_sword", System.StringComparison.Ordinal))
                    sword = i;
            }
            Assert.That(sword, Is.GreaterThanOrEqualTo(0), "the offer shows a Sword line");
            Assert.That(recorder.Upgrades.TrySelect(offer, sword), Is.True);
            string pick = recorder.Lines().Single(l => l.Contains("\"event\":\"upgrade_selected\""));
            Assert.That(pick, Does.Contain("\"weapon_id\":\"weapon_sword\"").And.Contain("\"weapon_level\":2"));
        }

        // RunTelemetry.cs:1677: every booster kind the run banked writes its currency_earned line, the first kind included -
        // as every material kind does.
        [Test]
        public void EveryKindTheRunBankedIsLogged()
        {
            var recorder = new Recorder();
            recorder.Loot.RestoreClimb(new ClimbStateData
            {
                securedMaterials = Enumerable.Repeat(1, GearCurrency.MaterialCount).ToArray(),
                securedBoosters = Enumerable.Repeat(1, GearCurrency.BoosterCount).ToArray()
            });
            recorder.Telemetry.Begin();
            recorder.Telemetry.ObserveProgress(1, "floor_ember_halls", 1, RoomKind.Combat, null);
            recorder.Run.End(RunOutcome.Defeat);
            var earned = recorder.Lines().Where(l => l.Contains("\"event\":\"currency_earned\"") && l.Contains("\"source\":\"run_bank\"")).ToList();
            var expected = Enumerable.Range(0, GearCurrency.MaterialCount).Select(i => GearCurrency.Id((MaterialKind)i))
                .Concat(Enumerable.Range(0, GearCurrency.BoosterCount).Select(i => GearCurrency.Id((BoosterKind)i)));
            foreach (string currency in expected)
                Assert.That(earned.Count(l => l.Contains("\"currency\":\"" + currency + "\"")), Is.EqualTo(1), currency);
        }

        // RunTelemetry.cs:1769 (task 55's :1714): a strike that spends no material (+0 to +1) writes no material and a count of 0.
        [Test]
        public void AStrikeWithoutMaterialWritesACountOfNone()
        {
            Assert.That(AnvilTable.TryMaterialCost(1, out _, out _), Is.False, "the first strike is gold only");
            var recorder = new Recorder();
            ItemInstance piece = recorder.Profile.AddItem(new ItemDrop("item_test_plate", "Test Plate", GearSlot.Armour,
                UpgradeRarity.Common, new EfsunLine[0], 1, LootSource.Boss));
            recorder.Telemetry.Begin();
            Assert.That(recorder.Anvil.TryStrike(piece, false, false, out _), Is.True);
            string attempt = recorder.Lines().Single(l => l.Contains("\"event\":\"anvil_attempt\""));
            Assert.That(attempt, Does.Contain("\"material\":\"\"").And.Contain("\"material_count\":0,"));
        }

        // RunTelemetry.cs:1817 (task 55's :1762): a piece melted at the Anvil writes its item_melted line with what it gave back.
        [Test]
        public void AMeltedPieceIsLogged()
        {
            var recorder = new Recorder();
            ItemInstance piece = recorder.Profile.AddItem(new ItemDrop("item_test_plate", "Test Plate", GearSlot.Armour,
                UpgradeRarity.Common, new EfsunLine[0], 1, LootSource.Boss));
            recorder.Telemetry.Begin();
            Assert.That(recorder.Anvil.TryMelt(piece), Is.True);
            Assert.That(recorder.Lines().Count(l => l.Contains("\"event\":\"item_melted\"") && l.Contains("\"item_id\":\"item_test_plate\"")),
                Is.EqualTo(1));
        }

        // SessionClock.cs:154: a return without a trip changes nothing and reports nothing - no new session, no trip, and an
        // ended length of none.
        [Test]
        public void AReturnWithoutATripReportsNothing()
        {
            var clock = new SessionClock();
            clock.Start(3);
            SessionResume resume = clock.Foregrounded(40);
            Assert.That((resume.NewSession, resume.ExternalTrip, resume.VideoTrip, resume.TripSeconds, resume.Ordinal, resume.EndedLength),
                Is.EqualTo((false, false, false, 0d, 1, 0d)));
            Assert.That(clock.Length(40), Is.EqualTo(37d), "the session goes on");
        }

        // TelemetryLog.cs:41: a buffer of one event is a buffer - it holds the newest line, drops the one before, and
        // writes it; only a buffer of none is refused.
        [Test]
        public void ABufferOfOneEventHoldsTheNewest()
        {
            var store = new TelemetryLogTests.MemoryStore();
            var log = new TelemetryLog(store, new TelemetryLogTests.FakeClock(), 1, 1);
            log.Enqueue("a");
            log.Enqueue("b");
            Assert.That((log.Buffered, log.Dropped), Is.EqualTo((1, 1L)));
            Assert.That(log.Flush(), Is.True);
            Assert.That(store.Lines(), Is.EqualTo(new[] { "b" }));
        }

        // A run's recorder over the pure services, as RunTelemetryTests' scene wires them, writing to memory; categories: the
        // foundry's engine, the Sword in slot 0 and the Sword and the Daggers as weapon cards.
        private sealed class Recorder
        {
            private readonly TelemetryLogTests.MemoryStore _store = new TelemetryLogTests.MemoryStore();
            private readonly TelemetrySession _session;
            public readonly RunTelemetry Telemetry;
            public readonly RunState Run = new RunState(10);
            public readonly UpgradeService Upgrades;
            // The run's loot and its bank, and the Anvil over a profile with gold, wired as CombatSetup wires them.
            public readonly PlayerProfile Profile = new PlayerProfile(100_000, null, null, 0);
            public readonly RunLoot Loot;
            public readonly Anvil Anvil;

            public Recorder(bool categories = false)
            {
                var clock = new TelemetryLogTests.FakeClock();
                _session = new TelemetrySession(new TelemetryLog(_store, clock), clock, "s1");
                _session.Start(new TelemetryFields().Add("app_version", "test"));
                RunState run = Run;
                if (categories)
                {
                    WeaponCard swordCard = DescentSimulation.Sword().CreateCard();
                    WeaponCard daggersCard = DescentSimulation.Daggers().CreateCard();
                    var loadout = new WeaponLoadout(run.Seed);
                    WeaponRuntime primary = swordCard.CreateRuntime();
                    loadout.TryAdd(swordCard.Id, primary);
                    var health = new UpgradeOption("upgrade_health", "Vital Surge", "+{0:0} maximum health", UpgradeStat.MaxHealth,
                        new StatModifier(ModifierOperation.Flat, 20f), 5);
                    Upgrades = new UpgradeService(run, primary, new[] { health }, 6, null, false, loadout,
                        new[] { swordCard, daggersCard }, new[] { DescentSimulation.Force(), DescentSimulation.Precision() });
                }
                else
                {
                    Upgrades = new UpgradeService(run, new WeaponRuntime(10f, 1f, 1f), new UpgradeOption[0], 2);
                }
                UpgradeService upgrades = Upgrades;
                Loot = new RunLoot(run, new ItemTemplate[0], false);
                new RunBank(run, Profile, Loot);
                Anvil = new Anvil(Profile, () => 5);
                var forge = new ForgeService(run, new Hero());
                var checkpoint = new CheckpointService(run);
                Telemetry = new RunTelemetry(new RunTelemetryContext
                {
                    Session = _session, Run = run, Pause = new RunPause(run), Choices = new RunChoices(upgrades, forge, checkpoint),
                    Upgrades = upgrades, Forge = forge, Checkpoint = checkpoint, KillerId = () => null, HeroHealth = () => 100f,
                    HeroMaximumHealth = () => 100f, HeroId = "hero_vanguard", WeaponId = "weapon_sword",
                    AbilityId = "ability_forge_burst", Loot = Loot, Anvil = Anvil
                });
            }

            public List<string> Lines()
            {
                _session.Flush();
                return _store.Lines();
            }

            public List<string> Events() =>
                Lines().Select(l => l.Substring(l.IndexOf("\"event\":\"") + 9)).Select(e => e.Substring(0, e.IndexOf('"'))).ToList();

            private sealed class Hero : IHealable
            {
                public float Current => 100f;
                public float Maximum => 100f;
                public bool IsAlive => true;

                public void Heal(float amount)
                {
                }
            }
        }
    }
}
