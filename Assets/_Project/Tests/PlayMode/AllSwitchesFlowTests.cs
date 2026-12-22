using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // The development switches of 2026-12-22 on together, as nobody built them (docs/80 section g): resume.txt, first-run.txt,
    // achievements.txt, hud-clear.txt, arena-six.txt, settings.txt, sound.txt and goals.txt over one new player's climb. Floor 1 is played through its gate, the
    // hero dies on floor 2, and the result, the Forge and the achievements page stand with every part of theirs clear of the
    // others and nothing logged. Each switch's own tests hold what it does alone.
    public sealed class AllSwitchesFlowTests
    {
        // Just past the wait of floor 1's gate, as FoundryClimbResumeFlowTests starts it.
        private const float PastFloorOnesGate = 215f;

        private Language? _language;
        private CombatSetup _setup;
        private readonly List<string> _overlaps = new List<string>();
        private static readonly Vector3[] Corners = new Vector3[4];

        [UnitySetUp]
        public IEnumerator Begin()
        {
            _language = Loc.Override;
            Loc.Override = Language.Turkish;
            _overlaps.Clear();
            TestProfile.Begin();
            foreach (string path in new[] { DevelopmentStart.ResumePath, DevelopmentStart.FirstRunPath, DevelopmentStart.AchievementsPath,
                         DevelopmentStart.HudClearPath, DevelopmentStart.ArenaSixHeroesPath, DevelopmentStart.SettingsPath,
                         DevelopmentStart.SoundPath, DevelopmentStart.GoalsPath })
                File.WriteAllText(path, "on");
            File.Delete(DevelopmentStart.MapChoicePath);
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            Loc.Override = _language;
            Time.timeScale = 1f;
            yield return KillTheApp();
            TestProfile.End();
        }

        // The scene goes without the run ending, and what only the process held with it (ResumeOfferFlowTests.KillTheApp).
        private static IEnumerator KillTheApp()
        {
            Scene gameplay = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("All Switches Killed " + Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(gameplay);
            RunStartRequest.Clear();
            UnsavedProfile.Clear();
            ArenaSaveStore.ForgetUnsaved();
            AchievementStore.ForgetUnsaved();
            RunCheckpointStore.ForgetRefused();
            FoundryMap.OutworksChannelOpen = false;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ANewPlayersFirstClimbReachesItsResult([Values(false, true)] bool killedAtTheGate)
        {
            // One way in each language.
            Loc.Override = killedAtTheGate ? Language.English : Language.Turkish;
            ExpectTheSilence();
            yield return FoundryRunDriver.Load(null, PastFloorOnesGate);
            _setup = FoundryRunDriver.Setup;
            Assert.That(_setup.IsChoosingMap, Is.False, "A first launch starts at once.");
            Assert.That((_setup.Climb != null, _setup.FirstRun != null, _setup.Achievements != null), Is.EqualTo((true, true, true)));
            Assert.That(Object.FindFirstObjectByType<HudClearView>(), Is.Not.Null);
            Assert.That(DevelopmentStart.ArenaSixHeroes(), Is.True);
            Assert.That(_setup.FirstRun.Record.RunsBegun, Is.EqualTo(1));

            yield return PlayFloorOne();
            string runId = _setup.RunId;
            long run = _setup.Achievements.Engine.RunNumber;

            if (killedAtTheGate)
            {
                yield return KillTheApp();
                yield return ResumeFromTheOffer();
                Assert.That(_setup.RunId, Is.EqualTo(runId), "The run goes on under its id.");
                Assert.That(_setup.Achievements.Engine.RunNumber, Is.EqualTo(run), "And is the same run to the achievements.");
                Assert.That(_setup.FirstRun.Record.RunsBegun, Is.EqualTo(1), "And to the guidance.");
            }

            Health hero = FoundryRunDriver.Hero;
            yield return FoundryRunDriver.Until(_setup, hero, () => _setup.Encounters.RoomNumber >= 1 && !_setup.Choices.IsOpen, 20f);
            yield return Watch(6f);
            yield return FoundryRunDriver.Until(_setup, hero, () => _setup.Pause.CanPause, 5f);
            yield return AssertThePause();
            // On a phone's shortest screen, where the near goals leave the achievements their one line.
            AchievementFlowTests.OnAPhone("Result Panel", HudLayout.PanelHeight);
            hero.ApplyDamage(new DamageContext(1000000f));
            yield return null;
            Assert.That(_setup.Run.Outcome, Is.EqualTo(RunOutcome.Defeat));
            yield return new WaitForSecondsRealtime(.8f);

            AssertTheResult();
            yield return AssertTheForgeAndItsPage();
            Assert.That(_overlaps, Is.Empty, string.Join("\n", _overlaps));
            LogAssert.NoUnexpectedReceived();
        }

        // sound.txt in a project without the Audio module: every load says once that the run is silent (SoundStage.Create).
        private static void ExpectTheSilence()
        {
#if !CRYPTFORGE_AUDIO
            LogAssert.Expect(LogType.Warning, new Regex("^Sound is switched on .* the run is silent\\.$"));
#endif
        }

        // Floor 1 to its gate, the gate's wave felled, the opened gate walked out of and the Descend taken, the HUD's plates
        // looked at in every frame of the way.
        private IEnumerator PlayFloorOne()
        {
            Health hero = FoundryRunDriver.Hero;
            yield return FoundryRunDriver.Drive(_setup, hero, () =>
            {
                Look();
                return _setup.Encounters.GateBoss != null;
            }, 90f);
            yield return Watch(1f);
            PackTestUtility.KillWave(_setup.Encounters);
            yield return FoundryRunDriver.WalkOutOfTheGate(_setup, hero);
            yield return FoundryRunDriver.UntilCheckpoint(_setup, hero);
            Assert.That(_setup.Achievements.Engine.IsGranted("ach_first_footstep"), Is.True);
            Assert.That(_setup.Achievements.Engine.IsGranted("ach_no_more_waiting"), Is.True, "The Warden fell.");
            Assert.That(_setup.Choices.TrySelect(_setup.Choices.Current, FoundryRunDriver.CheckpointDescend), Is.True, "Descend.");
            Assert.That(File.Exists(Path.Combine(TestProfile.Folder, RunCheckpointStore.FileName)), Is.True, "The checkpoint is written.");
            Assert.That(File.Exists(Path.Combine(TestProfile.Folder, AchievementStore.FileName)), Is.True, "And the gate's counters.");
            yield return null;
        }

        // The next start as a player's: nothing but the switches decides it, so the offer opens where the map choice would.
        private IEnumerator ResumeFromTheOffer()
        {
            File.Delete(DevelopmentStart.RunSeedPath);
            File.Delete(DevelopmentStart.FloorClockPath);
            ExpectTheSilence();
            yield return SceneManager.LoadSceneAsync(FoundryRunDriver.ScenePath);
            _setup = FoundryRunDriver.Setup;
            Assert.That(_setup.IsOfferingResume, Is.True);
            ResumeOfferView offer = _setup.ResumeOfferView;
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!offer.PrimaryButton.interactable && Time.realtimeSinceStartup < deadline)
            {
                Assert.That(Object.FindFirstObjectByType<AchievementToastView>().IsShowing, Is.False, "Nothing is told under the offer.");
                yield return null;
            }
            LogAssert.Expect(LogType.Log, new Regex(@"^\[Climb\] the climb goes on at floor 2 "));
            offer.PrimaryButton.onClick.Invoke();
            Assert.That((_setup.IsOfferingResume, _setup.Encounters.FloorNumber), Is.EqualTo((false, 2)));
            FoundryRunDriver.HoldHero();
            yield return null;
        }

        private IEnumerator Watch(float seconds)
        {
            Health hero = FoundryRunDriver.Hero;
            float end = Time.time + seconds, deadline = Time.realtimeSinceStartup + seconds + 20f;
            while (Time.time < end && Time.realtimeSinceStartup < deadline)
            {
                FoundryRunDriver.Keep(_setup, hero);
                Look();
                yield return null;
            }
        }

        // No two of the HUD's passing plates in one place: the notice, the guidance's hint, a forged skill's toast, the clock.
        // On the shortest portrait safe area, whatever window the tests run in: each stands off its own edge of it.
        private void Look()
        {
            var guide = Object.FindFirstObjectByType<FirstRunGuideView>();
            var skill = Object.FindFirstObjectByType<SkillToastView>();
            var notice = Object.FindFirstObjectByType<AchievementToastView>();
            var clock = Object.FindFirstObjectByType<RunHud>().FloorClock;
            var plates = new List<(string Name, RectTransform Rect)>();
            if (guide.IsShowing)
                plates.Add(("hint", guide.Plate));
            if (skill.IsShowing)
                plates.Add(("skill toast", skill.Plate));
            if (notice.IsShowing)
                plates.Add(("notice", notice.Plate));
            if (clock != null && clock.IsShown && clock.Plate != null)
            {
                // The plate follows its words in LateUpdate, after this: where it is drawn, not where the last frame left it (a
                // floor's clock comes back with the plate still under the last floor's boss).
                clock.Plate.SendMessage("LateUpdate");
                plates.Add(("clock", clock.Plate.Image.rectTransform));
            }
            for (int a = 0; a < plates.Count; a++)
                for (int b = a + 1; b < plates.Count; b++)
                    if (OnAShortScreen(plates[a].Rect).Overlaps(OnAShortScreen(plates[b].Rect)) && _overlaps.Count < 10)
                        _overlaps.Add($"{plates[a].Name} over {plates[b].Name} on floor {_setup.Encounters.FloorNumber}, room {_setup.Encounters.RoomNumber}, " +
                                      $"the boss {(_setup.Encounters.GateBoss != null ? "up" : "away")}, at {Time.time:0.0} s");
        }

        private IEnumerator AssertThePause()
        {
            Assert.That(_setup.Pause.TryPause(), Is.True);
            yield return null;
            var problems = new List<string>();
            TurkishScreensTests.Check(Object.FindFirstObjectByType<PauseView>().transform, "The pause", problems);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            TurkishScreensTests.AssertNoKeyShows();
            // The settings page over it, and back.
            yield return new WaitForSecondsRealtime(.6f);
            Object.FindFirstObjectByType<PauseView>().SettingsButton.onClick.Invoke();
            yield return new WaitForSecondsRealtime(.6f);
            var settings = Object.FindFirstObjectByType<SettingsView>();
            Assert.That(settings.Screen, Is.EqualTo(SettingsScreen.Page));
            TurkishScreensTests.Check(settings.Panel.transform, "The settings", problems);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            TurkishScreensTests.AssertNoKeyShows();
            Assert.That(settings.DeleteButton.interactable, Is.False, "A run is in play.");
            settings.BackButton.onClick.Invoke();
            Assert.That((settings.IsOpen, _setup.Pause.IsPlayerPaused), Is.EqualTo((false, true)));
            _setup.Pause.TryResume();
            yield return null;
        }

        private void AssertTheResult()
        {
            var result = Object.FindFirstObjectByType<RunResultView>();
            Assert.That(result.IsOpen, Is.True);
            var problems = new List<string>();
            TurkishScreensTests.Check(GameObject.Find("Result Panel").transform, "The result", problems);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            Assert.That(result.AchievementsCard, Is.Not.Null, "The run earned some.");
            Assert.That(result.AchievementsCardIsLine, Is.True, "In a line: the near goals took the badges' room.");
            Assert.That((result.GoalsShape, result.GoalsShown), Is.EqualTo((GoalCardShape.Full, 3)));
            Assert.That(Box(result.GoalsCard).Overlaps(Box((RectTransform)result.AchievementsCard.transform)), Is.False);
            Assert.That(result.ShowsPointer, Is.True, "The first result points on.");
            AchievementFlowTests.AssertCardStandsClear(result);
            Assert.That(Box((RectTransform)result.AchievementsCard.transform).Overlaps(Box(result.PointerReason.rectTransform)), Is.False);
            Assert.That(File.Exists(Path.Combine(TestProfile.Folder, RunCheckpointStore.FileName)), Is.False, "The ended climb is not offered again.");
            Assert.That(Object.FindFirstObjectByType<AchievementToastView>().IsShowing, Is.False);
            TurkishScreensTests.AssertNoKeyShows();
        }

        private IEnumerator AssertTheForgeAndItsPage()
        {
            var forge = Object.FindFirstObjectByType<RelicForgeView>();
            forge.Open();
            var problems = new List<string>();
            TurkishScreensTests.Check(forge.AchievementsEntry.transform, "The forge's plate", problems);
            // The header's words, larger under hud-clear, end before the plate that stands on the same row.
            UnityEngine.UI.Text header = GameObject.Find("Weapons Header").GetComponent<UnityEngine.UI.Text>();
            Canvas.ForceUpdateCanvases();
            Rect row = Box(header.rectTransform);
            float words = row.xMin + AchievementUi.WidthOf(header, header.text) * header.rectTransform.lossyScale.x;
            Assert.That(words, Is.LessThan(Box((RectTransform)forge.AchievementsEntry.transform).xMin), header.text);
            yield return new WaitForSecondsRealtime(.5f);
            forge.AchievementsEntry.onClick.Invoke();
            Assert.That(forge.Achievements.IsOpen, Is.True);
            TurkishScreensTests.Check(GameObject.Find(AchievementsView.CanvasName).transform, "The page", problems);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            TurkishScreensTests.AssertNoKeyShows();
        }

        private static Rect OnAShortScreen(RectTransform rect)
        {
            Assert.That(rect.anchorMin, Is.EqualTo(rect.anchorMax), rect.name + " hangs from one point.");
            var area = new Vector2(1080f, HudLayout.PanelHeight);
            return new Rect(Vector2.Scale(rect.anchorMin, area) + rect.anchoredPosition - Vector2.Scale(rect.pivot, rect.sizeDelta), rect.sizeDelta);
        }

        private static Rect Box(RectTransform rect)
        {
            rect.GetWorldCorners(Corners);
            return Rect.MinMaxRect(Corners[0].x, Corners[0].y, Corners[2].x, Corners[2].y);
        }
    }
}
