using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Cryptforge.Art;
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
    // Without the file nothing is written. docs/75 section 11 (step 2b): a start that finds a checkpoint it can resume goes on
    // at its floor with the run as the gate left it; a damaged one starts a fresh run with one warning; without the file a
    // checkpoint on disk is neither resumed nor touched. docs/75 section 14 (the review's fixes): a gate banks in one save, an
    // ended climb's checkpoint and one with the Outworks' channel open are refused.
    public sealed class ClimbCheckpointFlowTests
    {
        private const string GameplayScene = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const int WrittenSeed = 424242;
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
            FoundryMap.OutworksChannelOpen = false;
            TestProfile.End();
        }

        private IEnumerator Load(bool resume)
        {
            if (resume)
                File.WriteAllText(DevelopmentStart.ResumePath, "on");
            yield return LoadScene();
        }

        private IEnumerator LoadScene()
        {
            yield return SceneManager.LoadSceneAsync(GameplayScene);
            _setup = GameObject.Find("Combat Setup").GetComponent<CombatSetup>();
            _encounters = Object.FindFirstObjectByType<EncounterController>();
        }

        // A killed app: the scene goes without the run ending, and what only the process held is lost - the map choice's
        // request, a profile a save could not write, the arena's unsaved state and the Outworks' channel. The profile's
        // folder, its development files and the checkpoint stay on disk.
        private IEnumerator KillTheApp()
        {
            Scene gameplay = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Climb Killed"));
            yield return SceneManager.UnloadSceneAsync(gameplay);
            RunStartRequest.Clear();
            RunCheckpointStore.ForgetRefused();
            UnsavedProfile.Clear();
            ArenaSaveStore.ForgetUnsaved();
            FoundryMap.OutworksChannelOpen = false;
            _setup = null;
            _encounters = null;
        }

        private static string CheckpointPath => Path.Combine(TestProfile.Folder, RunCheckpointStore.FileName);

        private static readonly string[] CheckpointCopies =
        {
            RunCheckpointStore.FileName, RunCheckpointStore.FileName + ".tmp", RunCheckpointStore.FileName + ".bak"
        };

        private static bool AnyCheckpointCopy()
        {
            foreach (string copy in CheckpointCopies)
                if (File.Exists(Path.Combine(TestProfile.Folder, copy)))
                    return true;
            return false;
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator ADescendWritesTheFloorBelowAndTheRunsEndDropsIt()
        {
            // A checkpoint left by an earlier run is dropped as this one starts (unreadable: one warning says so).
            File.WriteAllText(CheckpointPath, "an older climb's");
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Climb\] the checkpoint was not resumed \(Damaged\)"));
            yield return Load(true);
            Assert.That(_setup.Climb, Is.Not.Null, "resume.txt turns the checkpoint on.");
            Assert.That(_setup.IsResumedClimb, Is.False);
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
            Assert.That(state.gates.Select(gate => (gate.floor, gate.banked, gate.gold)), Is.EqualTo(new[] { (1, true, _setup.Bank.Deposited) }),
                "The gate's deposit.");
            Assert.That(state.roomsOnEarlierFloors, Is.EqualTo(_encounters.RoomsClearedOnEarlierFloors));
            Assert.That(state.roomsOnEarlierFloors, Is.GreaterThan(0), "Floor 1's rooms are behind the climb.");
            Health hero = GameObject.Find("Vanguard").GetComponent<Health>();
            // Each section is its owner's CaptureClimb (docs/75 section 11): the health by its bits, the weapons, the skills
            // and the scene's chests.
            Assert.That(ClimbBits.Float(state.healthState.currentBits), Is.EqualTo(hero.Current).Within(1e-4f),
                "No heal at the gate: the health as it stood.");
            Assert.That(ClimbBits.Float(state.healthState.maximumBits), Is.EqualTo(hero.Maximum).Within(1e-4f));
            Assert.That(state.loadout.slots.Length, Is.GreaterThan(0), "The weapons are written.");
            Assert.That(state.abilities.Length, Is.EqualTo(AbilityController.SlotCount));
            Assert.That(state.abilities[0].held, Is.True, "Skill 1 is always carried.");
            Assert.That(state.chest.held, Is.True, "The scene's chests are written.");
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

        // docs/75 section 11: floor 1 played to its gate, the Descend taken, the app killed. The next start goes on at floor 2
        // with the run exactly as the gate left it, deposits nothing again and keeps the checkpoint until the next gate.
        [UnityTest, Timeout(90000)]
        public IEnumerator AKilledClimbGoesOnAtItsCheckpointsFloor()
        {
            yield return Load(true);
            yield return ClearTheFloor();
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, 1), Is.True, "Descend.");
            // Read in the Descend's own frame: the checkpoint was written in it, and nothing has stepped since.
            Held atGate = Held.Of(_setup, _encounters);
            Assert.That(atGate.Floor, Is.EqualTo(2));
            Assert.That(atGate.Level, Is.GreaterThan(1), "Floor 1's level-ups are part of what is kept.");
            Assert.That(File.Exists(CheckpointPath), Is.True);
            yield return null;
            int profileGold = TestProfile.ReadSaved().Gold;
            Assert.That(profileGold, Is.EqualTo(_setup.Profile.Gold), "The gate's deposit is on disk before the kill.");

            yield return KillTheApp();
            yield return LoadScene();

            Assert.That(_setup.IsResumedClimb, Is.True, "The climb resumes.");
            Assert.That(_setup.IsChoosingMap, Is.False);
            atGate.AssertSame(Held.Of(_setup, _encounters));
            Assert.That(_encounters.FloorNumber, Is.EqualTo(2), "On the floor below the gate.");
            Assert.That(_setup.StartFloor, Is.EqualTo(1), "The climb began on floor 1.");
            Assert.That(_setup.RunId, Is.EqualTo(atGate.RunId), "The run keeps its id.");
            Assert.That(_setup.Profile.Gold, Is.EqualTo(profileGold), "Nothing was deposited again on the resume.");
            yield return null;
            Assert.That(_encounters.IsFirstEncounterPending, Is.False, "The resumed floor's first encounter has begun.");
            Assert.That(_setup.Profile.Gold, Is.EqualTo(profileGold));
            Assert.That(TestProfile.ReadSaved().Gold, Is.EqualTo(profileGold));
            Assert.That(_setup.Climb.Load(out RunCheckpoint kept), Is.EqualTo(CheckpointRead.Resumed),
                "The checkpoint stays until the next gate or the run's end.");
            Assert.That(kept.Floor, Is.EqualTo(2));
        }

        // A checkpoint whose bytes were changed is not resumed: one warning, and a fresh run on floor 1 without it.
        [UnityTest, Timeout(90000)]
        public IEnumerator ADamagedCheckpointStartsAFreshRunWithOneWarning()
        {
            WriteCheckpoint();
            foreach (string copy in CheckpointCopies)
            {
                string path = Path.Combine(TestProfile.Folder, copy);
                if (!File.Exists(path))
                    continue;
                byte[] bytes = File.ReadAllBytes(path);
                bytes[bytes.Length / 2] ^= 0x01;
                File.WriteAllBytes(path, bytes);
            }
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Climb\] the checkpoint was not resumed \(Damaged\): a fresh run starts\."));
            yield return Load(true);

            Assert.That(_setup.IsResumedClimb, Is.False);
            Assert.That(_encounters.FloorNumber, Is.EqualTo(1), "A fresh run on floor 1.");
            Assert.That(_encounters.StartFloorNumber, Is.EqualTo(1));
            Assert.That(_setup.Run.Level, Is.Zero, "A fresh run has no level yet.");
            Assert.That(_setup.Run.Seed, Is.Not.EqualTo(WrittenSeed), "Not the checkpoint's seed.");
            Assert.That(AnyCheckpointCopy(), Is.False, "The damaged checkpoint is dropped.");
            yield return null;
            Assert.That(_encounters.IsFirstEncounterPending, Is.False, "The fresh run's first encounter has begun.");
        }

        // Without the switch the scene neither reads nor drops a checkpoint on disk: a release build never touches the file,
        // and the run starts fresh on floor 1 exactly as without one. Its own fresh climb moves the profile's climb ledger, so
        // such a checkpoint is refused if the switch comes back (CombatSetup.ResumeProblem).
        [UnityTest, Timeout(90000)]
        public IEnumerator WithoutTheFileACheckpointIsNeitherResumedNorTouched()
        {
            WriteCheckpoint();
            byte[] before = File.ReadAllBytes(CheckpointPath);
            yield return Load(false);

            Assert.That(_setup.Climb, Is.Null);
            Assert.That(_setup.IsResumedClimb, Is.False);
            Assert.That(_encounters.FloorNumber, Is.EqualTo(1));
            Assert.That(_setup.Run.Level, Is.Zero, "A fresh run has no level yet.");
            Assert.That(_setup.Run.Seed, Is.Not.EqualTo(WrittenSeed));
            yield return null;
            Assert.That(File.Exists(CheckpointPath), Is.True, "Left alone.");
            Assert.That(File.ReadAllBytes(CheckpointPath), Is.EqualTo(before));
        }

        // docs/75 section 14, finding 1: the gate's gold and its loot reach the profile as one change with the climb ledger's
        // gate (RunBank.SecureGate), so one save carries them: a kill can no longer leave the gold banked and the loot not.
        [UnityTest, Timeout(90000)]
        public IEnumerator ADescendBanksTheGatesGoldAndLootInOneSave()
        {
            yield return Load(true);
            yield return ClearTheFloor();
            _setup.Run.AddGold(25);
            int unsecured = Enumerable.Range(0, GearCurrency.MaterialCount).Sum(i => _setup.Loot.UnsecuredMaterial((MaterialKind)i));
            Assert.That(unsecured, Is.GreaterThan(0), "Floor 1's clear dropped materials.");
            int gold = _setup.Profile.Gold, materials = MaterialSum(_setup.Profile);
            var changes = new List<(int Gold, int Materials, int Gate)>();
            void Record() => changes.Add((_setup.Profile.Gold, MaterialSum(_setup.Profile), _setup.Profile.Gear.ClimbGateFloor));
            _setup.Profile.Changed += Record;
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, 1), Is.True, "Descend.");
            _setup.Profile.Changed -= Record;

            var expected = (_setup.Profile.Gold, materials + unsecured, 1);
            Assert.That(expected.Item1, Is.GreaterThanOrEqualTo(gold + 25), "The gate banked the run's unsecured gold.");
            Assert.That(changes.Where(change => change.Gold != gold || change.Materials != materials), Is.EqualTo(new[] { expected }),
                "One change: the gate's gold, its materials and the ledger's gate together.");
            yield return null;
            PlayerProfile saved = TestProfile.ReadSaved();
            Assert.That((saved.Gold, MaterialSum(saved), saved.Gear.ClimbGateFloor), Is.EqualTo(expected), "On disk.");
        }

        // docs/75 section 14, finding 2: the run's end marks the climb ended in the ledger, saved with its deposit. A checkpoint
        // whose deletion failed (RunCheckpointStore.Clear swallows the failure) is then refused with one warning and dropped.
        [UnityTest, Timeout(90000)]
        public IEnumerator AnEndedClimbsCheckpointLeftOnDiskIsNotResumed()
        {
            yield return Load(true);
            yield return ClearTheFloor();
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, 1), Is.True, "Descend.");
            yield return null;
            var copies = new Dictionary<string, byte[]>();
            foreach (string copy in CheckpointCopies)
            {
                string path = Path.Combine(TestProfile.Folder, copy);
                if (File.Exists(path))
                    copies[path] = File.ReadAllBytes(path);
            }
            Assert.That(copies, Is.Not.Empty, "The Descend wrote the checkpoint.");
            int seed = _setup.Run.Seed;

            GameObject.Find("Vanguard").GetComponent<Health>().ApplyDamage(new DamageContext(PackTestUtility.Lethal));
            yield return null;
            Assert.That(_setup.Run.HasEnded, Is.True);
            Assert.That(AnyCheckpointCopy(), Is.False, "The run's end drops the checkpoint.");
            PlayerProfile saved = TestProfile.ReadSaved();
            Assert.That((saved.Gear.ClimbSeed, saved.Gear.ClimbEnded), Is.EqualTo((seed, true)), "The end's save marks the climb ended.");

            // The deletion that failed: the checkpoint is back on disk, its seed still the ledger's.
            foreach (KeyValuePair<string, byte[]> copy in copies)
                File.WriteAllBytes(copy.Key, copy.Value);
            yield return KillTheApp();
            LogAssert.Expect(LogType.Warning,
                new Regex(@"^\[Climb\] the checkpoint was not resumed \(the profile's climb ledger says the climb ended\): a fresh run starts\."));
            yield return LoadScene();

            Assert.That(_setup.IsResumedClimb, Is.False);
            Assert.That(_encounters.FloorNumber, Is.EqualTo(1), "A fresh run on floor 1.");
            Assert.That(_setup.Run.Level, Is.Zero, "A fresh run has no level yet.");
            Assert.That(AnyCheckpointCopy(), Is.False, "The ended climb's checkpoint is dropped.");
        }

        // docs/75 section 14, finding 3: the Outworks' channel is shut at every gate, and a resume never sets the static (it
        // would have no owner to shut it). A checkpoint saying it was open is refused with one warning and dropped.
        [UnityTest, Timeout(90000)]
        public IEnumerator ACheckpointWithTheChannelOpenIsNotResumed()
        {
            yield return Load(true);
            yield return ClearTheFloor();
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, 1), Is.True, "Descend.");
            yield return null;
            yield return KillTheApp();

            var checkpoints = new ClimbCheckpoints(TestProfile.Folder);
            Assert.That(checkpoints.Load(out RunCheckpoint checkpoint), Is.EqualTo(CheckpointRead.Resumed));
            ClimbStateData state = ClimbCheckpoints.StateOf(checkpoint.State);
            Assert.That(state.outworksChannelOpen, Is.False, "Shut at the gate.");
            state.outworksChannelOpen = true;
            checkpoint.State = ClimbCheckpoints.StateBytes(state);
            Assert.That(checkpoints.Write(checkpoint), Is.True);
            LogAssert.Expect(LogType.Warning,
                new Regex(@"^\[Climb\] the checkpoint was not resumed \(the Outworks' channel was open at its gate\): a fresh run starts\."));
            yield return LoadScene();

            Assert.That(_setup.IsResumedClimb, Is.False);
            Assert.That(_encounters.FloorNumber, Is.EqualTo(1), "A fresh run on floor 1.");
            Assert.That(FoundryMap.OutworksChannelOpen, Is.False, "Not set from the checkpoint.");
            Assert.That(AnyCheckpointCopy(), Is.False, "The refused checkpoint is dropped.");
        }

        // docs/75 section 16: a checkpoint that reads well and cannot be restored (it holds a card this build does not know),
        // its file held so that it cannot be deleted. The scene warns, loads again and starts a fresh run - once: the next load
        // finds the file, does not try it again, and stays.
        [UnityTest, Timeout(90000)]
        public IEnumerator ACheckpointThatCanBeNeitherRestoredNorDeletedIsTriedOnce()
        {
            yield return Load(true);
            yield return ClearTheFloor();
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, 1), Is.True, "Descend.");
            yield return null;
            yield return KillTheApp();
            var checkpoints = new ClimbCheckpoints(TestProfile.Folder);
            Assert.That(checkpoints.Load(out RunCheckpoint checkpoint), Is.EqualTo(CheckpointRead.Resumed));
            ClimbStateData state = ClimbCheckpoints.StateOf(checkpoint.State);
            state.upgrades.stackIds = new[] { "upgrade_of_no_build" };
            state.upgrades.stacks = new[] { 1 };
            checkpoint.State = ClimbCheckpoints.StateBytes(state);
            checkpoints.Clear();
            Assert.That(checkpoints.Write(checkpoint), Is.True);

            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Climb\] the checkpoint for floor 2 could not be restored \(.*\): a fresh run starts\."));
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Climb\] the checkpoint was not resumed \(Refused\): a fresh run starts\."));
            int loads = 0;
            void Count(Scene scene, LoadSceneMode mode) => loads++;
            SceneManager.sceneLoaded += Count;
            try
            {
                using (new FileStream(CheckpointPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    yield return LoadScene();
                    for (int frame = 0; frame < 30; frame++)
                        yield return null;
                    Assert.That(loads, Is.EqualTo(2), "The load that failed and the fresh run's.");
                }
            }
            finally
            {
                SceneManager.sceneLoaded -= Count;
                RunCheckpointStore.ForgetRefused();
            }
            _setup = GameObject.Find("Combat Setup").GetComponent<CombatSetup>();
            _encounters = Object.FindFirstObjectByType<EncounterController>();
            Assert.That(_setup.IsResumedClimb, Is.False);
            Assert.That(_encounters.FloorNumber, Is.EqualTo(1), "A fresh run on floor 1.");
            Assert.That(_encounters.IsFirstEncounterPending, Is.False, "It plays.");
        }

        // docs/75 section 16: the end's deposit could not be written (a full phone). The checkpoint stays, so a kill then loses
        // the end and not the climb.
        [UnityTest, Timeout(90000)]
        public IEnumerator AnEndThatCouldNotBeSavedKeepsTheCheckpoint()
        {
            yield return Load(true);
            yield return ClearTheFloor();
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, 1), Is.True, "Descend.");
            yield return null;
            string blocked = Path.Combine(TestProfile.Folder, ProfileStore.TempFileName);
            Directory.CreateDirectory(blocked);
            // The failed saves' errors are this test's subject (ProfileSafetyFlowTests checks what they say).
            LogAssert.ignoreFailingMessages = true;
            GameObject.Find("Vanguard").GetComponent<Health>().ApplyDamage(new DamageContext(PackTestUtility.Lethal));
            yield return null;
            LogAssert.ignoreFailingMessages = false;
            Assert.That(_setup.Run.HasEnded, Is.True);
            Assert.That(_setup.ResultSaved, Is.False);
            Assert.That(AnyCheckpointCopy(), Is.True, "The climb is still there.");

            // Another run begins while no save lands: the checkpoint is still all the disk has of the climb's gate.
            LogAssert.ignoreFailingMessages = true;
            yield return LoadScene();
            LogAssert.ignoreFailingMessages = false;
            Assert.That(_setup.IsResumedClimb, Is.False, "Over for this session.");
            Assert.That(AnyCheckpointCopy(), Is.True, "Kept until a save lands.");

            Directory.Delete(blocked);
            yield return KillTheApp();
            yield return LoadScene();
            Assert.That(_setup.IsResumedClimb, Is.True, "It goes on from its last gate.");
            Assert.That(_encounters.FloorNumber, Is.EqualTo(2));
        }

        // docs/75 section 16: the profile on disk is older than the checkpoint - the saves of the gate did not land, or its file
        // was damaged and the backup is older. The climb goes on, and the gate's deposit comes from the checkpoint, once.
        [UnityTest, Timeout(90000)]
        public IEnumerator AGateTheProfilesFileLostIsBankedAsTheClimbGoesOn()
        {
            yield return Load(true);
            yield return ClearTheFloor();
            _setup.Run.AddGold(25);
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, 1), Is.True, "Descend.");
            yield return null;
            PlayerProfile atGate = TestProfile.ReadSaved();
            Assert.That(atGate.Gold, Is.GreaterThanOrEqualTo(25));
            yield return KillTheApp();
            // The profile before the climb: none of its saves is left.
            foreach (string copy in new[] { ProfileStore.FileName, ProfileStore.TempFileName, ProfileStore.BackupFileName })
                File.Delete(Path.Combine(TestProfile.Folder, copy));

            for (int launch = 0; launch < 2; launch++)
            {
                yield return LoadScene();
                Assert.That(_setup.IsResumedClimb, Is.True, $"launch {launch}");
                PlayerProfile saved = TestProfile.ReadSaved();
                Assert.That((saved.Gold, MaterialSum(saved), saved.Gear.ClimbGateFloor, saved.DeepestFloorCleared),
                    Is.EqualTo((atGate.Gold, MaterialSum(atGate), 1, atGate.DeepestFloorCleared)), $"launch {launch}");
                yield return KillTheApp();
            }
        }

        // docs/80 i3: the profile on disk lacks even what the climb began with - its hero and its tier, unlocked in saves that
        // never landed. The checkpoint gives both back before they are asked for.
        [UnityTest, Timeout(90000)]
        public IEnumerator AClimbOfAHeroAndATierTheProfileLostGoesOn()
        {
            const string arcanist = "hero_cinder_arcanist";
            var played = new PlayerProfile();
            played.RecordDescentCompleted(DifficultyTier.Forged);
            played.UnlockHero(arcanist);
            TestProfile.Begin(played);
            RunStartRequest.Set(1, arcanist, DifficultyTier.Tempered);
            yield return Load(true);
            Assert.That((_setup.Hero.Id, _setup.Tier), Is.EqualTo((arcanist, DifficultyTier.Tempered)));
            yield return ClearTheFloor();
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, 1), Is.True, "Descend.");
            yield return null;
            yield return KillTheApp();
            foreach (string copy in new[] { ProfileStore.FileName, ProfileStore.TempFileName, ProfileStore.BackupFileName })
                File.Delete(Path.Combine(TestProfile.Folder, copy));

            yield return LoadScene();
            Assert.That(_setup.IsResumedClimb, Is.True);
            Assert.That((_setup.Hero.Id, _setup.Tier, _encounters.FloorNumber), Is.EqualTo((arcanist, DifficultyTier.Tempered, 2)));
            Assert.That((_setup.Profile.HasUnlockedHero(arcanist), _setup.Profile.Tiers.HasCompleted(DifficultyTier.Forged)), Is.EqualTo((true, true)));
        }

        private static int MaterialSum(PlayerProfile profile) =>
            Enumerable.Range(0, GearCurrency.MaterialCount).Sum(i => profile.Gear.Material((MaterialKind)i));

        // A checkpoint of floor 2 in this build's envelope and state version, written without playing.
        private static void WriteCheckpoint()
        {
            var checkpoint = new RunCheckpoint
            {
                GameVersion = Application.version,
                Seed = WrittenSeed,
                HeroId = "vanguard",
                TierId = DifficultyTiers.Id(DifficultyTier.Forged),
                Floor = 2,
                State = ClimbCheckpoints.StateBytes(new ClimbStateData { startFloor = 1, level = 3 })
            };
            Assert.That(new ClimbCheckpoints(TestProfile.Folder).Write(checkpoint), Is.True);
            Assert.That(File.Exists(CheckpointPath), Is.True);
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

        // What the run holds, read the same way in the Descend's frame and right after the resumed scene's load.
        private sealed class Held
        {
            public int Level, Experience, Gold, SecuredGold, BankDeposited, UpgradesApplied, BonusUpgrades, Seed;
            public int Floor, RoomsOnEarlierFloors, HallsOnEarlierFloors, StartFloorNumber, EncounterNumber, ChestIndex;
            public float MaximumHealth, Health;
            public string HeroId, RunId;
            public string[] WeaponIds;
            public int[] WeaponLevels;
            public float[] WeaponStats;
            public float[] HeroStats;

            public static Held Of(CombatSetup setup, EncounterController encounters)
            {
                Health hero = GameObject.Find("Vanguard").GetComponent<Health>();
                ChestSpawner chests = Object.FindFirstObjectByType<ChestSpawner>();
                WeaponLoadout loadout = setup.Upgrades.Loadout;
                int slots = loadout != null ? loadout.Count : 1;
                var held = new Held
                {
                    Level = setup.Run.Level,
                    Experience = setup.Run.Experience,
                    Gold = setup.Run.Gold,
                    SecuredGold = setup.Run.SecuredGold,
                    BankDeposited = setup.Bank.Deposited,
                    UpgradesApplied = setup.Run.UpgradesApplied,
                    BonusUpgrades = setup.Run.BonusUpgrades,
                    Seed = setup.Run.Seed,
                    Floor = encounters.FloorNumber,
                    RoomsOnEarlierFloors = encounters.RoomsClearedOnEarlierFloors,
                    HallsOnEarlierFloors = encounters.HallsOnEarlierFloors,
                    StartFloorNumber = encounters.StartFloorNumber,
                    EncounterNumber = encounters.EncounterNumber,
                    ChestIndex = chests != null ? chests.ChestIndex : -2,
                    MaximumHealth = hero.Maximum,
                    Health = hero.Current,
                    HeroId = setup.Hero.Id,
                    RunId = setup.RunId,
                    WeaponIds = new string[slots],
                    WeaponLevels = new int[slots],
                    WeaponStats = new float[slots * 4],
                    HeroStats = new[]
                    {
                        setup.HeroStats.MaxHealth, setup.HeroStats.Armor, setup.HeroStats.MoveSpeed, setup.HeroStats.StaminaBar,
                        setup.HeroStats.Luck, setup.HeroStats.Difficulty, setup.HeroStats.GuardArmor
                    }
                };
                for (int i = 0; i < slots; i++)
                {
                    WeaponRuntime runtime = loadout != null ? loadout.At(i).Runtime : setup.Weapon;
                    held.WeaponIds[i] = loadout != null ? loadout.At(i).WeaponId : setup.HeroWeapon.Id;
                    held.WeaponLevels[i] = loadout != null ? loadout.At(i).Level : 1;
                    held.WeaponStats[i * 4] = runtime.Damage;
                    held.WeaponStats[i * 4 + 1] = runtime.Interval;
                    held.WeaponStats[i * 4 + 2] = runtime.Range;
                    held.WeaponStats[i * 4 + 3] = runtime.CritChance;
                }
                return held;
            }

            // Exactly: the restore sets the sums back by their bits and recomputes them through the same body. The
            // resumed floor's first encounter may already have begun as the load returns (its count and its room's chest
            // one further on); a fresh run's would stand at the start.
            public void AssertSame(Held resumed)
            {
                Assert.That(resumed.HeroId, Is.EqualTo(HeroId), "hero");
                Assert.That(resumed.Seed, Is.EqualTo(Seed), "seed");
                Assert.That(resumed.Level, Is.EqualTo(Level), "level");
                Assert.That(resumed.Experience, Is.EqualTo(Experience), "experience");
                Assert.That(resumed.Gold, Is.EqualTo(Gold), "gold");
                Assert.That(resumed.SecuredGold, Is.EqualTo(SecuredGold), "secured gold");
                Assert.That(resumed.BankDeposited, Is.EqualTo(BankDeposited), "bank deposited");
                Assert.That(resumed.UpgradesApplied, Is.EqualTo(UpgradesApplied), "upgrades applied");
                Assert.That(resumed.BonusUpgrades, Is.EqualTo(BonusUpgrades), "bonus upgrades");
                Assert.That(resumed.Floor, Is.EqualTo(Floor), "floor");
                Assert.That(resumed.RoomsOnEarlierFloors, Is.EqualTo(RoomsOnEarlierFloors), "rooms on earlier floors");
                Assert.That(resumed.HallsOnEarlierFloors, Is.EqualTo(HallsOnEarlierFloors), "halls on earlier floors");
                Assert.That(resumed.StartFloorNumber, Is.EqualTo(StartFloorNumber), "start floor");
                Assert.That(resumed.EncounterNumber, Is.InRange(EncounterNumber, EncounterNumber + 1), "encounters begun");
                Assert.That(ChestIndex, Is.GreaterThanOrEqualTo(0), "floor 1 placed chests");
                Assert.That(resumed.ChestIndex, Is.InRange(ChestIndex, ChestIndex + 1), "chests placed");
                Assert.That(resumed.MaximumHealth, Is.EqualTo(MaximumHealth), "maximum health");
                Assert.That(resumed.Health, Is.EqualTo(Health), "health");
                Assert.That(resumed.WeaponIds, Is.EqualTo(WeaponIds), "weapon ids");
                Assert.That(resumed.WeaponLevels, Is.EqualTo(WeaponLevels), "weapon levels");
                Assert.That(resumed.WeaponStats, Is.EqualTo(WeaponStats), "weapon stats");
                Assert.That(resumed.HeroStats, Is.EqualTo(HeroStats), "hero stats");
            }
        }
    }
}
