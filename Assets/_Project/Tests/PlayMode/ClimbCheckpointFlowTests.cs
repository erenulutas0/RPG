using System.Collections;
using System.IO;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/75 section 9, the lead's first step: behind development/resume.txt the scene writes the climb's checkpoint at a
    // Descend, after the gate's deposits, naming the floor below with the run's seed, hero and state; the run's end drops it.
    // Without the file nothing is written.
    public sealed class ClimbCheckpointFlowTests
    {
        private CombatSetup _setup;
        private EncounterController _encounters;

        [UnitySetUp]
        public IEnumerator Begin()
        {
            TestProfile.Begin();
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            Time.timeScale = 1f;
            Scene gameplay = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Climb Checkpoint Cleanup"));
            yield return SceneManager.UnloadSceneAsync(gameplay);
            TestProfile.End();
        }

        private IEnumerator Load(bool resume)
        {
            if (resume)
                File.WriteAllText(DevelopmentStart.ResumePath, "on");
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");
            _setup = GameObject.Find("Combat Setup").GetComponent<CombatSetup>();
            _encounters = Object.FindFirstObjectByType<EncounterController>();
        }

        private static string CheckpointPath => Path.Combine(TestProfile.Folder, RunCheckpointStore.FileName);

        [UnityTest, Timeout(90000)]
        public IEnumerator ADescendWritesTheFloorBelowAndTheRunsEndDropsIt()
        {
            // A checkpoint left by an earlier run is dropped as this one starts.
            File.WriteAllText(CheckpointPath, "an older climb's");
            yield return Load(true);
            Assert.That(_setup.Climb, Is.Not.Null, "resume.txt turns the checkpoint on.");
            Assert.That(File.Exists(CheckpointPath), Is.False, "A fresh run starts without a checkpoint.");

            yield return ClearTheFloor();
            ChoicePrompt gate = _setup.Choices.Current;
            Assert.That(gate.Kind, Is.EqualTo(ChoiceKind.Checkpoint));
            Assert.That(File.Exists(CheckpointPath), Is.False, "Nothing is written before the Descend.");
            Assert.That(_setup.Choices.TrySelect(gate, 1), Is.True, "Descend.");
            yield return null;

            Assert.That(_encounters.FloorNumber, Is.EqualTo(2));
            Assert.That(_setup.Climb.Load(out RunCheckpoint checkpoint), Is.EqualTo(CheckpointRead.Resumed));
            Assert.That(checkpoint.Floor, Is.EqualTo(2), "The floor below the gate.");
            Assert.That(checkpoint.Seed, Is.EqualTo(_setup.Run.Seed));
            Assert.That(checkpoint.HeroId, Is.EqualTo(_setup.Hero.Id));
            ClimbStateData state = ClimbCheckpoints.StateOf(checkpoint.State);
            Assert.That(state, Is.Not.Null);
            Assert.That(state.version, Is.EqualTo(ClimbStateData.CurrentVersion));
            Assert.That(state.level, Is.EqualTo(_setup.Run.Level));
            Assert.That(state.securedGold, Is.EqualTo(_setup.Run.SecuredGold));
            Assert.That(state.gold, Is.EqualTo(state.securedGold), "The gate secured everything.");
            Assert.That(state.bankDeposited, Is.EqualTo(_setup.Bank.Deposited), "The bank's ledger after the gate's deposit.");
            Assert.That(state.roomsOnEarlierFloors, Is.EqualTo(_encounters.RoomsClearedOnEarlierFloors));
            Assert.That(state.roomsOnEarlierFloors, Is.GreaterThan(0), "Floor 1's rooms are behind the climb.");
            Health hero = GameObject.Find("Vanguard").GetComponent<Health>();
            Assert.That(state.health, Is.EqualTo(hero.Current).Within(1e-4f), "No heal at the gate: the health as it stood.");
            Assert.That(state.maximumHealth, Is.EqualTo(hero.Maximum).Within(1e-4f));
            Assert.That(state.runId, Is.EqualTo(_setup.RunId));

            // The run's end drops it: a death here leaves nothing to resume.
            hero.ApplyDamage(new DamageContext(PackTestUtility.Lethal));
            yield return null;
            Assert.That(_setup.Run.HasEnded, Is.True);
            Assert.That(File.Exists(CheckpointPath), Is.False, "The run's end drops the checkpoint.");
            Assert.That(File.Exists(CheckpointPath + ".bak"), Is.False);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutTheFileNothingIsWritten()
        {
            yield return Load(false);
            Assert.That(_setup.Climb, Is.Null);
            yield return ClearTheFloor();
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, 1), Is.True, "Descend.");
            yield return null;
            Assert.That(_encounters.FloorNumber, Is.EqualTo(2));
            Assert.That(File.Exists(CheckpointPath), Is.False);
        }

        // Floor 1 played to its gate: every wave killed, every forge and level-up taken with its first card.
        private IEnumerator ClearTheFloor()
        {
            float deadline = Time.realtimeSinceStartup + 60f;
            while (Time.realtimeSinceStartup < deadline)
            {
                ChoicePrompt prompt = _setup.Choices.Current;
                if (prompt != null && prompt.Kind == ChoiceKind.Checkpoint)
                    yield break;
                if (prompt != null)
                    _setup.Choices.TrySelect(prompt, 0);
                else if (!_encounters.IsInNonCombatRoom && PackTestUtility.AnyAlive(_encounters))
                    PackTestUtility.KillWave(_encounters);
                yield return null;
            }
            Assert.Fail($"Floor 1's gate was not reached; stopped in room {_encounters.RoomNumber}.");
        }
    }
}
