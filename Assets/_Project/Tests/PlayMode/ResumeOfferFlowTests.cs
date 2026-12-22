using System.Collections;
using System.IO;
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
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // docs/75 section 15, the resume offer in the scene (development/resume.txt, where the map choice would open): a kept
    // climb waits restored and frozen under the offer until Resume; New run ends it only through the question, and the next
    // start is a fresh one; a checkpoint that cannot be resumed is told once over the map choice; without one nothing shows.
    // ResumeOfferTests hold the rules themselves. A start with map-choice.txt "off" resumes at once, as before the offer:
    // ClimbCheckpointFlowTests and FoundryClimbResumeFlowTests.
    public sealed class ResumeOfferFlowTests
    {
        // Just past the wait of floor 1's gate, as FoundryClimbResumeFlowTests starts it.
        private const float PastFloorOnesGate = 215f;
        private CombatSetup _setup;

        private ResumeOfferView View => _setup.ResumeOfferView;
        private static string CheckpointPath => Path.Combine(TestProfile.Folder, RunCheckpointStore.FileName);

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
            yield return KillTheApp();
            TestProfile.End();
        }

        private static IEnumerator KillTheApp()
        {
            Scene gameplay = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Resume Offer Killed " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(gameplay);
            RunStartRequest.Clear();
            UnsavedProfile.Clear();
            ArenaSaveStore.ForgetUnsaved();
            RunCheckpointStore.ForgetRefused();
            FoundryMap.OutworksChannelOpen = false;
        }

        // The foundry as a player's build starts it, but for the switch: no file decides the start, so the map choice - or
        // the offer before it - opens.
        private IEnumerator Launch()
        {
            File.WriteAllText(DevelopmentStart.ResumePath, "on");
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            File.Delete(DevelopmentStart.MapChoicePath);
            File.Delete(DevelopmentStart.RunSeedPath);
            File.Delete(DevelopmentStart.FloorClockPath);
            yield return SceneManager.LoadSceneAsync(FoundryRunDriver.ScenePath);
            _setup = FoundryRunDriver.Setup;
        }

        // Floor 1 of the shipped climb played through its gate, the Descend taken (it writes the checkpoint), the app killed.
        private IEnumerator PlayToTheFirstDescendAndKillTheApp()
        {
            File.WriteAllText(DevelopmentStart.ResumePath, "on");
            yield return FoundryRunDriver.Load(null, PastFloorOnesGate);
            CombatSetup setup = FoundryRunDriver.Setup;
            Health hero = FoundryRunDriver.Hero;
            yield return FoundryRunDriver.Drive(setup, hero, () => setup.Encounters.GateBoss != null, 90f);
            PackTestUtility.KillWave(setup.Encounters);
            yield return FoundryRunDriver.WalkOutOfTheGate(setup, hero);
            yield return FoundryRunDriver.UntilCheckpoint(setup, hero);
            Assert.That(setup.Choices.TrySelect(setup.Choices.Current, FoundryRunDriver.CheckpointDescend), Is.True, "Descend.");
            Assert.That(File.Exists(CheckpointPath), Is.True, "The Descend wrote the checkpoint.");
            yield return null;
            yield return KillTheApp();
        }

        // Until the offer's buttons take a press again, as a player would wait for them.
        private IEnumerator UntilItTakesPresses()
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!View.PrimaryButton.interactable && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(View.PrimaryButton.interactable, Is.True, "The buttons take presses once their delay is over.");
        }

        private IEnumerator UntilTheNextScene(CombatSetup previous)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (previous != null && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(previous == null, Is.True, "The scene loads again.");
            yield return null;
            _setup = FoundryRunDriver.Setup;
        }

        private void AssertAFreshStartOnTheMapChoice()
        {
            Assert.That((_setup.IsResumedClimb, _setup.IsOfferingResume, _setup.IsChoosingMap), Is.EqualTo((false, false, true)));
            Assert.That(_setup.Pause.IsFrozen, Is.False);
            Assert.That(Object.FindFirstObjectByType<MapChoiceView>().IsOpen, Is.True, "The map choice is open.");
            Assert.That((_setup.Encounters.FloorNumber, _setup.Run.Level), Is.EqualTo((1, 0)));
            Assert.That(File.Exists(CheckpointPath), Is.False, "No checkpoint is left.");
            Assert.That(File.Exists(CheckpointPath + ".bak"), Is.False);
        }

        // Every frame the offer is drawn in, the first too, its parts stand fitted to the safe area as the canvas then
        // measures it. Another build's checkpoint opens the view at once, with no floor to play first.
        [UnityTest, Timeout(60000)]
        public IEnumerator TheFirstFrameIsDrawnFitted()
        {
            int drawn = 0;
            string wrong = null;
            Canvas.WillRenderCanvases check = () =>
            {
                var view = Object.FindFirstObjectByType<ResumeOfferView>();
                if (view == null || !view.IsOpen)
                    return;
                drawn++;
                var stage = (RectTransform)view.PrimaryButton.transform.parent;
                Vector2 safe = ((RectTransform)stage.parent).rect.size;
                float scale = ResumeOfferLayout.Scale(safe.x, safe.y);
                if (wrong == null && (Mathf.Abs(stage.localScale.x - scale) > 1e-4f ||
                    Mathf.Abs(stage.sizeDelta.y - safe.y / scale) > .5f))
                    wrong = $"drawing {drawn}: {stage.sizeDelta} at {stage.localScale.x} in a safe area of {safe}";
            };
            WriteCheckpoint("another build");
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Climb\] the checkpoint was not resumed \(AnotherBuild\)"));
            Canvas.willRenderCanvases += check;
            try
            {
                yield return Launch();
                yield return null;
                yield return null;
            }
            finally
            {
                Canvas.willRenderCanvases -= check;
            }
            Assert.That(View.Offer.Screen, Is.EqualTo(ResumeScreen.Notice));
            Assert.That(drawn, Is.GreaterThan(0), "The offer was drawn.");
            Assert.That(wrong, Is.Null);
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TheKeptClimbWaitsFrozenUntilResume()
        {
            yield return PlayToTheFirstDescendAndKillTheApp();
            yield return Launch();

            Assert.That((_setup.IsResumedClimb, _setup.IsOfferingResume, _setup.IsChoosingMap), Is.EqualTo((true, true, false)));
            Assert.That(View.IsOpen, Is.True);
            Assert.That(View.Offer.Screen, Is.EqualTo(ResumeScreen.Offer));
            Assert.That(View.Panel.GetComponent<Canvas>().sortingOrder, Is.EqualTo(ResumeOfferView.SortingOrder));
            Assert.That(View.TitleText, Is.EqualTo(ResumeOfferText.Title(2)));
            Assert.That(View.PrimaryText, Is.EqualTo(_setup.Text.ResumeLabel));
            Assert.That(Object.FindFirstObjectByType<MapChoiceView>(), Is.Null, "No map choice under it.");
            Assert.That(View.PrimaryButton.interactable, Is.False, "The buttons wait out their delay.");
            View.PrimaryButton.onClick.Invoke();
            Assert.That(View.IsOpen, Is.True, "A press inside the delay does nothing.");
            foreach (Button button in new[] { View.PrimaryButton, View.NewRunButton, View.EndClimbButton })
            {
                Rect rect = ((RectTransform)button.transform).rect;
                Assert.That(Mathf.Min(rect.width, rect.height), Is.GreaterThanOrEqualTo(ResumeOfferLayout.MinTouch), button.name);
            }

            int level = _setup.Run.Level;
            float clock = Time.time, still = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < still)
                yield return null;
            Assert.That(Time.timeScale, Is.Zero, "The restored climb stands frozen.");
            Assert.That(Time.time, Is.EqualTo(clock).Within(Time.maximumDeltaTime));
            Assert.That(_setup.Encounters.IsFirstEncounterPending, Is.True, "Nothing walks in under the offer.");
            Assert.That(_setup.Pause.CanPause, Is.False);
            Assert.That(CombatSetup.KeepsScreenOn, Is.False, "The offer keeps the phone's own screen timeout.");
            Assert.That(File.Exists(CheckpointPath), Is.True, "A kill here keeps the climb.");

            // The letters of a failed restore's notice are in the font before a tap can open it.
            string[] words = { ResumeOfferText.NotKeptTitle, ResumeOfferText.Reason(ResumeReason.Changed), ResumeOfferText.NewRunStarts,
                ResumeOfferText.BankedKept };
            string[] labels = { "Resume Offer Notice Title", "Resume Offer Reason", "Resume Offer Next", "Resume Offer Notice Banked" };
            float scale = View.Panel.GetComponent<Canvas>().scaleFactor;
            foreach (Text label in View.Panel.GetComponentsInChildren<Text>(true))
            {
                int at = System.Array.IndexOf(labels, label.name);
                if (at < 0)
                    continue;
                labels[at] = null;
                foreach (char c in words[at])
                    Assert.That(label.font.GetCharacterInfo(c, out _, Mathf.Max(1, (int)(label.resizeTextMaxSize * scale)), label.fontStyle),
                        Is.True, $"{label.name}: '{c}'");
            }
            Assert.That(labels, Is.All.Null, "All four were looked at.");

            // The question, and the back button out of it.
            yield return UntilItTakesPresses();
            View.PressBack();
            Assert.That(View.Offer.Screen, Is.EqualTo(ResumeScreen.Offer), "Back does nothing on the offer.");
            View.NewRunButton.onClick.Invoke();
            Assert.That(View.Offer.Screen, Is.EqualTo(ResumeScreen.Confirm));
            Assert.That((View.NewRunButton.gameObject.activeInHierarchy, View.EndClimbButton.gameObject.activeInHierarchy),
                Is.EqualTo((false, true)));
            View.EndClimbButton.onClick.Invoke();
            Assert.That(File.Exists(CheckpointPath), Is.True, "A double tap ends nothing.");
            View.PressBack();
            Assert.That(View.Offer.Screen, Is.EqualTo(ResumeScreen.Offer));

            yield return UntilItTakesPresses();
            ResumeOfferView view = View;
            view.PrimaryButton.onClick.Invoke();
            Assert.That(view.IsOpen, Is.False, "Resume closes the offer.");
            Assert.That((_setup.IsOfferingResume, _setup.IsResumedClimb), Is.EqualTo((false, true)));
            Assert.That((_setup.Encounters.FloorNumber, _setup.Run.Level), Is.EqualTo((2, level)), "The climb as the gate left it.");
            Assert.That(CombatSetup.KeepsScreenOn, Is.True, "The run is live.");
            FoundryRunDriver.HoldHero();
            yield return FoundryRunDriver.Until(_setup, FoundryRunDriver.Hero, () => _setup.Encounters.RoomNumber >= 1, 10f);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_setup.Encounters.IsFirstEncounterPending, Is.False, "The floor's first wave comes in.");
            Assert.That(File.Exists(CheckpointPath), Is.True, "The checkpoint stays until the next gate or the run's end.");
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ANewRunEndsTheKeptClimbOnlyThroughTheQuestion()
        {
            yield return PlayToTheFirstDescendAndKillTheApp();
            int gold = TestProfile.ReadSaved().Gold;
            yield return Launch();
            int endedSeed = _setup.Run.Seed;
            Assert.That(_setup.IsOfferingResume, Is.True);

            yield return UntilItTakesPresses();
            View.NewRunButton.onClick.Invoke();
            Assert.That(File.Exists(CheckpointPath), Is.True, "New run only asks.");
            yield return UntilItTakesPresses();
            CombatSetup previous = _setup;
            View.EndClimbButton.onClick.Invoke();
            Assert.That(File.Exists(CheckpointPath), Is.False, "The checkpoint goes with the climb.");
            ProfileGear saved = TestProfile.ReadSaved().Gear;
            Assert.That((saved.ClimbSeed, saved.ClimbEnded), Is.EqualTo((endedSeed, true)), "The ledger says it ended.");

            yield return UntilTheNextScene(previous);
            Assert.That(View == null, Is.True, "Nothing is offered or told on the next start.");
            AssertAFreshStartOnTheMapChoice();
            Assert.That(_setup.Run.Seed, Is.Not.EqualTo(endedSeed));
            Assert.That((_setup.Profile.Gear.ClimbSeed, _setup.Profile.Gear.ClimbEnded), Is.EqualTo((_setup.Run.Seed, false)),
                "The fresh run's own climb in the ledger, as every fresh run begins it.");
            Assert.That(_setup.Profile.Gold, Is.EqualTo(gold), "What the gate banked stays.");
        }

        // A restore that throws (here a relic this run does not hold) is told as the game having changed; the half-restored
        // scene is never played: its button loads a fresh one. Its file may be one that cannot be deleted: the fresh start
        // finds it, and neither tries it nor tells it again (docs/75 section 16).
        [UnityTest, Timeout(240000)]
        public IEnumerator ARestoreThatFailsIsToldAndAFreshRunStarts([Values(false, true)] bool undeletable)
        {
            yield return PlayToTheFirstDescendAndKillTheApp();
            var checkpoints = new ClimbCheckpoints(TestProfile.Folder);
            Assert.That(checkpoints.Load(out RunCheckpoint checkpoint), Is.EqualTo(CheckpointRead.Resumed));
            ClimbStateData state = ClimbCheckpoints.StateOf(checkpoint.State);
            state.relic.held = !state.relic.held;
            checkpoint.State = ClimbCheckpoints.StateBytes(state);
            Assert.That(checkpoints.Write(checkpoint), Is.True);
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Climb\] the checkpoint for floor 2 could not be restored"));
            if (undeletable)
                LogAssert.Expect(LogType.Warning, new Regex(@"^\[Climb\] the checkpoint was not resumed \(Refused\)"));
            using (undeletable ? new FileStream(CheckpointPath, FileMode.Open, FileAccess.Read, FileShare.Read) : null)
            {
                yield return Launch();

                Assert.That((View.Offer.Screen, View.Offer.Reason), Is.EqualTo((ResumeScreen.Notice, ResumeReason.Changed)));
                Assert.That(_setup.Pause.IsFrozen, Is.True);
                yield return UntilItTakesPresses();
                CombatSetup previous = _setup;
                View.PrimaryButton.onClick.Invoke();
                yield return UntilTheNextScene(previous);
                Assert.That(View == null, Is.True);
                Assert.That(File.Exists(CheckpointPath), Is.EqualTo(undeletable));
            }
            if (undeletable)
                checkpoints.Clear();
            AssertAFreshStartOnTheMapChoice();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ADamagedCheckpointIsToldAndTheMapChoiceGoesOn()
        {
            WriteCheckpoint(Application.version);
            foreach (string path in new[] { CheckpointPath, CheckpointPath + ".tmp", CheckpointPath + ".bak" })
            {
                if (!File.Exists(path))
                    continue;
                byte[] bytes = File.ReadAllBytes(path);
                bytes[bytes.Length / 2] ^= 0x01;
                File.WriteAllBytes(path, bytes);
            }
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Climb\] the checkpoint was not resumed \(Damaged\)"));
            yield return Launch();

            Assert.That((View.Offer.Screen, View.Offer.Reason), Is.EqualTo((ResumeScreen.Notice, ResumeReason.Damaged)));
            Assert.That(View.ReasonText, Is.EqualTo(ResumeOfferText.Reason(ResumeReason.Damaged)));
            Assert.That(View.PrimaryText, Is.EqualTo(ResumeOfferText.NewRun));
            Assert.That((View.NewRunButton == null, View.EndClimbButton == null), Is.EqualTo((true, true)), "One button.");
            AssertAFreshStartOnTheMapChoice();

            yield return UntilItTakesPresses();
            View.PressBack();
            Assert.That(View.IsOpen, Is.True, "Back does nothing on the notice.");
            ResumeOfferView view = View;
            CombatSetup setup = _setup;
            view.PrimaryButton.onClick.Invoke();
            Assert.That(view.IsOpen, Is.False);
            var maps = Object.FindFirstObjectByType<MapChoiceView>();
            maps.CardButton(0).onClick.Invoke();
            Assert.That(maps.IsOpen, Is.True, "The second tap of a double tap chooses no map.");

            float deadline = Time.realtimeSinceStartup + 5f;
            yield return null;
            while ((!maps.CardButton(0).interactable || Time.unscaledTime < maps.InputEnabledAt) && Time.realtimeSinceStartup < deadline)
                yield return null;
            maps.CardButton(0).onClick.Invoke();
            Assert.That(maps.IsOpen, Is.False, "The Foundry begins the run.");
            Assert.That(_setup, Is.SameAs(setup));
            Assert.That((_setup.IsChoosingMap, _setup.Encounters.IsFirstEncounterPending), Is.EqualTo((false, false)));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AnotherBuildsCheckpointIsToldAsOne()
        {
            WriteCheckpoint("another build");
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Climb\] the checkpoint was not resumed \(AnotherBuild\)"));
            yield return Launch();
            Assert.That((View.Offer.Screen, View.Offer.Reason), Is.EqualTo((ResumeScreen.Notice, ResumeReason.AnotherBuild)));
            AssertAFreshStartOnTheMapChoice();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WithoutACheckpointNothingIsOfferedOrTold()
        {
            yield return Launch();
            Assert.That(View == null, Is.True);
            Assert.That(GameObject.Find(ResumeOfferView.CanvasName), Is.Null);
            AssertAFreshStartOnTheMapChoice();
        }

        // Written without playing: enough for the read, never for a resume.
        private static void WriteCheckpoint(string version)
        {
            var checkpoint = new RunCheckpoint
            {
                GameVersion = version,
                Seed = 424242,
                HeroId = "vanguard",
                TierId = DifficultyTiers.Id(DifficultyTier.Forged),
                Floor = 2,
                State = ClimbCheckpoints.StateBytes(new ClimbStateData { startFloor = 1, level = 3 })
            };
            Assert.That(new ClimbCheckpoints(TestProfile.Folder).Write(checkpoint), Is.True);
        }
    }
}
