using System.Collections;
using System.Collections.Generic;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Cryptforge.Tests
{
    // Drives the Descent through Floor_EmberHalls into Floor_QuicksilverVaults, and on through Floor_GloamGardens (floor 3,
    // docs/48) into the Final Swarm, by applying lethal damage to each pack and resolving choices through RunChoices: Mend
    // at every forge, and the scripted decision at the checkpoint.
    public sealed class DescentFlowTests
    {
        private const int CheckpointExtract = 0;
        private const int CheckpointDescend = 1;
        private CombatSetup _setup;
        private Health _hero;
        private EncounterController _encounters;
        private RunResultView _result;

        [UnitySetUp]
        public IEnumerator LoadGameplay()
        {
            TestProfile.Begin();
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");
            _setup = GameObject.Find("Combat Setup").GetComponent<CombatSetup>();
            _hero = GameObject.Find("Vanguard").GetComponent<Health>();
            _encounters = Object.FindFirstObjectByType<EncounterController>();
            _result = Object.FindFirstObjectByType<RunResultView>();
        }

        [UnityTearDown]
        public IEnumerator UnloadGameplay()
        {
            Time.timeScale = 1f;
            Scene gameplay = SceneManager.GetActiveScene();
            Scene empty = SceneManager.CreateScene("Descent Test Cleanup");
            SceneManager.SetActiveScene(empty);
            yield return SceneManager.UnloadSceneAsync(gameplay);
            TestProfile.End();
        }

        [UnityTest]
        public IEnumerator DescendingSecuresTheGoldAndScalesTheNextFloor()
        {
            // The test deals every blow, so exact health and gold are not disturbed by the hero's cleaves.
            _hero.GetComponent<AttackController>().enabled = false;
            yield return AdvanceToCheckpoint();
            _hero.ApplyDamage(new DamageContext(30f));
            float wounded = _hero.Current;

            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, CheckpointDescend), Is.True);
            Assert.That(_setup.Run.HasEnded, Is.False);
            Assert.That(_setup.Run.SecuredGold, Is.EqualTo(116));
            Assert.That(_setup.Run.UnsecuredGold, Is.Zero);
            Assert.That(_setup.Choices.IsOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_encounters.FloorNumber, Is.EqualTo(2));
            Assert.That(_encounters.IsDescending, Is.True);
            Assert.That(PauseReadout.Line("Gold Label"), Is.EqualTo("Gold 116  (0 at risk)"));
            Assert.That(Label("Floor Label"), Does.StartWith("Floor 2"));
            PlayerProfile saved = TestProfile.ReadSaved();
            Assert.That(saved.Gold, Is.EqualTo(116), "Secured gold is banked in the saved profile as soon as the hero descends.");
            Assert.That(saved.DeepestFloorCleared, Is.EqualTo(1));
            yield return null;
            Assert.That(_hero.Current, Is.EqualTo(wounded), "Descending does not heal.");

            yield return AdvanceToFloorRoom(2, 1);
            Health grunt = _encounters.WaveEnemyAt(0);
            Health mite = _encounters.WaveEnemyAt(1);
            AttackController strike = grunt.GetComponent<AttackController>();
            Assert.That(_encounters.CurrentRoom.DisplayName, Is.EqualTo("Mercury Stair"));
            Assert.That(_encounters.WaveEnemyCount, Is.EqualTo(4));
            Assert.That(_encounters.DefinitionOf(grunt).DisplayName, Is.EqualTo("Grunt"));
            Assert.That(grunt.Maximum, Is.EqualTo(70f).Within(1e-3f), "Floor 2 health tier: 50 x 1.4.");
            Assert.That(mite.Maximum, Is.EqualTo(21f).Within(1e-3f));
            Assert.That(strike.Weapon.Damage, Is.EqualTo(3.6f * 1.288f * 1.2f).Within(1e-4f), "3.6 x 1.288 (the 1.4 tier at floor 1's 0.92 rate) x 1.2 Cursed Gold.");
            Assert.That(_encounters.GoldRewardOf(grunt), Is.EqualTo(8), "5 gold +50%, rounded away from zero.");
            Assert.That(_encounters.GoldRewardOf(mite), Is.Zero, "Cinder Mites pay no gold.");
            Assert.That(Label("Floor Label"), Does.Contain("Floor 2").And.Contain("Room 1/6").And.Contain("Mercury Stair"));
            // The HUD refreshes when the wave spawns, when the front-left Grunt ties the mite beside it for nearest.
            Assert.That(PauseReadout.Line("Enemy Label"), Is.EqualTo("Grunt  |  70 / 70 HP  (+3 more)"));

            // The Grunt's gold falls where it did, and is the run's only once the hero reaches it (docs/37).
            grunt.ApplyDamage(new DamageContext(PackTestUtility.Lethal));
            Assert.That(_setup.Run.Gold, Is.EqualTo(116));
            Assert.That(_setup.Drops.Count, Is.EqualTo(1));
            Assert.That(_setup.Drops.At(0).Gold, Is.EqualTo(8));
            Assert.That(_setup.Drops.CollectNear(_setup.Drops.At(0).X, _setup.Drops.At(0).Y), Is.EqualTo(1));
            Assert.That(_setup.Run.Gold, Is.EqualTo(124));
            Assert.That(_setup.Run.UnsecuredGold, Is.EqualTo(8));
            yield return null;
            Assert.That(PauseReadout.Line("Gold Label"), Is.EqualTo("Gold 124  (8 at risk)"));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator DyingOnTheNextFloorLosesHalfTheUnsecuredGoldAndNamesTheLastAttacker()
        {
            _hero.GetComponent<AttackController>().enabled = false;
            yield return AdvanceToCheckpoint();
            _setup.Choices.TrySelect(_setup.Choices.Current, CheckpointDescend);
            yield return AdvanceToFloorRoom(2, 1);
            _encounters.WaveEnemyAt(0).ApplyDamage(new DamageContext(PackTestUtility.Lethal));
            // Its gold lies where it fell; picked up, it is the run's and at risk (docs/37).
            Assert.That(_setup.Drops.CollectNear(_setup.Drops.At(0).X, _setup.Drops.At(0).Y), Is.EqualTo(1));

            // The Grunt fell before it could walk in; the Cinder Mites beside it walk on and bite.
            float deadline = Time.realtimeSinceStartup + 6f;
            while ((_setup.LastAttacker == null || _setup.LastAttacker.DisplayName != "Cinder Mite") && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(_setup.LastAttacker.DisplayName, Is.EqualTo("Cinder Mite"));

            _hero.ApplyDamage(new DamageContext(1000f));
            yield return null;

            Assert.That(_setup.Run.Outcome, Is.EqualTo(RunOutcome.Defeat));
            Assert.That(_setup.Run.GoldLost, Is.EqualTo(4), "Half of the 8 unsecured gold, rounded down.");
            Assert.That(_setup.Run.GoldBanked, Is.EqualTo(120));
            Assert.That(_result.IsOpen, Is.True);
            Assert.That(Label("Result Title"), Is.EqualTo("Defeated"));
            Assert.That(Label("Cause Label"), Does.Contain("Cinder Mite").And.Contain("Mercury Stair"));
            Assert.That(Label("Progress Label"), Does.Contain("Floor 2").And.Contain("6 rooms"));
            Assert.That(Label("Result Gold Label"), Is.EqualTo("Gold banked: 120  |  lost: 4"));
            Assert.That(TestProfile.ReadSaved().Gold, Is.EqualTo(120), "The 116 banked at the checkpoint plus the 4 kept.");
            Assert.That(Label("Forge Hint Label"), Is.EqualTo("Forge gold 120: Second Wind is ready to forge"));
        }

        [UnityTest]
        public IEnumerator ClearingBothFloorsOpensFloorThreesDoorAndExtractingThereBanksTheRun()
        {
            var floorTwo = new List<string>();
            _encounters.EncounterStarted += () =>
            {
                if (_encounters.FloorNumber == 2)
                    floorTwo.Add(PackTestUtility.Describe(_encounters));
            };
            ChoicePrompt finaleDoor = null;
            float deadline = Time.realtimeSinceStartup + 120f;
            while (!_setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                ChoosePendingUpgrades();
                ChoicePrompt prompt = _setup.Choices.Current;
                if (prompt != null && prompt.Kind == ChoiceKind.Checkpoint)
                {
                    // Floor 2's boss no longer ends the run: its checkpoint is floor 3's door (docs/48; the finale's
                    // before it, docs/27 decision 5).
                    if (_encounters.FloorNumber == 2)
                        finaleDoor = prompt;
                    _setup.Choices.TrySelect(prompt, _encounters.FloorNumber == 2 ? CheckpointExtract : CheckpointDescend);
                }
                else if (_encounters.IsInNonCombatRoom && prompt != null && prompt.Kind == ChoiceKind.Forge)
                {
                    if (_encounters.FloorNumber == 2)
                        floorTwo.Add($"{_encounters.RoomNumber}:{_encounters.CurrentRoom.DisplayName}:forge");
                    _setup.Choices.TrySelect(prompt, 0);
                }
                else if (!_encounters.IsInNonCombatRoom)
                {
                    PackTestUtility.KillWave(_encounters);
                }
                yield return null;
            }

            Assert.That(floorTwo, Is.EqualTo(new[]
            {
                "1.1:Mercury Stair:Grunt+Cinder Mite+Cinder Mite+Cinder Mite", "1.2:Mercury Stair:Runner+Cinder Mite+Cinder Mite+Cinder Mite",
                "2.1:Cold Crucible:Tank+Cinder Mite+Cinder Mite+Cinder Mite",
                "2.2:Cold Crucible:Cinder Mite+Cinder Mite+Cinder Mite+Cinder Mite+Cinder Mite",
                "3.1:Vault Gate:Grunt+Grunt+Cinder Mite+Cinder Mite+Cinder Mite", "4:The Deep Forge:forge",
                "5.1:Sentry Hall:Mirror Sentry+Grunt+Cinder Mite+Cinder Mite", "6.1:Warden's Vault:Glass Regent+Cinder Mite+Cinder Mite"
            }));
            yield return null;

            Assert.That(finaleDoor, Is.Not.Null, "The Regent's fall opened a checkpoint.");
            Assert.That(finaleDoor.Cards[CheckpointDescend].Description, Does.Contain("Gloam Gardens"),
                "And its way down is floor 3 (docs/48).");
            Assert.That(_setup.Run.Outcome, Is.EqualTo(RunOutcome.Extracted));
            Assert.That(_encounters.TotalRoomsCleared, Is.EqualTo(12));
            Assert.That(_setup.Run.Gold, Is.EqualTo(273), "Floor 1 pays 116 gold and floor 2 pays 157 with Cursed Gold; Cinder Mites pay none.");
            Assert.That(_setup.Run.GoldBanked, Is.EqualTo(273), "Extracting at the door banks everything, as the old victory did.");
            Assert.That(_setup.Run.GoldLost, Is.Zero);
            Assert.That(_setup.Choices.IsOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_result.IsOpen, Is.True);
            Assert.That(Label("Result Title"), Is.EqualTo("Extracted"));
            Assert.That(Label("Cause Label"), Does.Contain("Quicksilver Vaults"));
            Assert.That(Label("Progress Label"), Does.Contain("Floor 2").And.Contain("12 rooms"));
            Assert.That(Label("Result Gold Label"), Is.EqualTo("Gold banked: 273"));
            PlayerProfile saved = TestProfile.ReadSaved();
            Assert.That(saved.Gold, Is.EqualTo(273));
            Assert.That(saved.DeepestFloorCleared, Is.EqualTo(2));
            LogAssert.NoUnexpectedReceived();
        }

        // Descending from the last floor - floor 3, Gloam Gardens, since docs/48 - walks into the finale: the gold so far is
        // secured at the door, the floor is the authored finale, and its ladder and multipliers are the ones the simulation
        // measured the finale with.
        [UnityTest]
        public IEnumerator DescendingFromTheLastFloorSecuresTheGoldAndEntersTheFinale()
        {
            float deadline = Time.realtimeSinceStartup + 180f;
            while (!_encounters.IsInSwarmRoom && !_setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                ChoosePendingUpgrades();
                ChoicePrompt prompt = _setup.Choices.Current;
                if (prompt != null && prompt.Kind == ChoiceKind.Checkpoint)
                    _setup.Choices.TrySelect(prompt, CheckpointDescend);
                else if (_encounters.IsInNonCombatRoom && prompt != null && prompt.Kind == ChoiceKind.Forge)
                    _setup.Choices.TrySelect(prompt, 0);
                else if (!_encounters.IsInNonCombatRoom)
                    PackTestUtility.KillWave(_encounters);
                yield return null;
            }

            Assert.That(_setup.Run.HasEnded, Is.False);
            Assert.That(_encounters.IsInSwarmRoom, Is.True, "Descending from floor 3 walks into the swarm.");
            Assert.That(_encounters.FloorNumber, Is.EqualTo(4));
            Assert.That(_encounters.HasNextFloor, Is.False, "The finale is the last floor: leaving it ends the run.");
            Assert.That(_setup.Run.SecuredGold, Is.EqualTo(376),
                "Everything the Descent paid is safe before the finale: floor 1's 116, floor 2's 157 and floor 3's 103 (no modifier).");
            Assert.That(_setup.Run.UnsecuredGold, Is.Zero, "Only what the finale pays is at risk in it.");

            FloorDefinition finale = _encounters.Floor;
            DescentSimulation.Floor measured = DescentSimulation.FinalSwarm;
            Assert.That(finale.Id, Is.EqualTo("floor_final_swarm"));
            Assert.That(finale.DisplayName, Is.EqualTo("The Final Swarm"));
            Assert.That(finale.RoomCount, Is.EqualTo(measured.Rooms.Length));
            Assert.That(finale.RoomAt(0).Kind, Is.EqualTo(RoomKind.Swarm));
            Assert.That(finale.EnemyHealthMultiplier, Is.EqualTo(measured.HealthMultiplier));
            Assert.That(finale.EnemyDamageMultiplier, Is.EqualTo(measured.DamageMultiplier));
            Assert.That(finale.Modifier, Is.Null);
            RoomDefinition room = finale.RoomAt(0);
            Assert.That(room.WaveCount, Is.EqualTo(measured.Rooms[0].Length));
            for (int w = 0; w < room.WaveCount; w++)
            {
                WaveDefinition wave = room.WaveAt(w);
                Assert.That(wave.EnemyCount, Is.EqualTo(measured.Rooms[0][w].Length), $"Wave {w + 1}'s size.");
                for (int e = 0; e < wave.EnemyCount; e++)
                    Assert.That(wave.EnemyAt(e).DisplayName, Is.EqualTo(measured.Rooms[0][w][e].Name), $"Wave {w + 1}, enemy {e + 1}.");
            }
            LogAssert.NoUnexpectedReceived();
        }

        // Clears floor 1 with Mend at the forge and resolves the boss level-up, leaving the checkpoint open.
        private IEnumerator AdvanceToCheckpoint()
        {
            float deadline = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < deadline)
            {
                ChoosePendingUpgrades();
                ChoicePrompt prompt = _setup.Choices.Current;
                if (prompt != null && prompt.Kind == ChoiceKind.Checkpoint)
                    yield break;

                if (_encounters.IsInNonCombatRoom && prompt != null && prompt.Kind == ChoiceKind.Forge)
                    _setup.Choices.TrySelect(prompt, 0);
                else if (!_encounters.IsInNonCombatRoom)
                    PackTestUtility.KillWave(_encounters);
                yield return null;
            }

            Assert.Fail($"The floor 1 checkpoint was not reached; stopped in room {_encounters.RoomNumber}.");
        }
        private IEnumerator AdvanceToFloorRoom(int floorNumber, int roomNumber)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline)
            {
                ChoosePendingUpgrades();
                bool atLiveEnemy = !_encounters.IsInNonCombatRoom && _encounters.CurrentEnemy != null && _encounters.CurrentEnemy.IsAlive;
                if (_encounters.FloorNumber == floorNumber && _encounters.RoomNumber == roomNumber && atLiveEnemy)
                    yield break;
                yield return null;
            }

            Assert.Fail($"Floor {floorNumber} room {roomNumber} was not reached; stopped on floor {_encounters.FloorNumber} room {_encounters.RoomNumber}.");
        }

        private void ChoosePendingUpgrades()
        {
            while (_setup.Choices.Current != null && _setup.Choices.Current.Kind == ChoiceKind.Upgrade)
                _setup.Choices.TrySelect(_setup.Choices.Current, 0);
        }

        private static string Label(string name) => GameObject.Find(name).GetComponent<Text>().text;
    }
}
