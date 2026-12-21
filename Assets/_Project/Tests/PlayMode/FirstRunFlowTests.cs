using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Cryptforge.Tests
{
    // The new player's guidance in the scene (development/first-run.txt; the rule itself is FirstRunGuideTests'): the first
    // launch starts without the map choice and the second run opens it again; how to walk, then skill 1, each on the toast's
    // plate and catching no tap; nothing during a choice; the stop's risk line on both cards, and the level-up's cards laid
    // out as ever after it; the first result's pointer; and none of it for a returning player or without the file.
    public sealed class FirstRunFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private CombatSetup _setup;
        private FirstRunGuideView _view;
        private HeroMovementInput _movement;
        private Language? _before;

        [UnitySetUp]
        public IEnumerator PinTheLanguage()
        {
            _before = Loc.Override;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Loc.Override = _before;
            Time.timeScale = 1f;
            RunStartRequest.Clear();
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("First run cleanup " + System.Guid.NewGuid().ToString("N")));
            if (scene.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        // A fresh install under the switch (seed null), or a profile that was there before it.
        private IEnumerator Load(PlayerProfile seed = null, string file = "on", bool mapChoice = false, bool achievements = false)
        {
            TestProfile.Begin(seed);
            if (achievements)
                File.WriteAllText(DevelopmentStart.AchievementsPath, "on");
            if (file != null)
                File.WriteAllText(DevelopmentStart.FirstRunPath, file);
            if (mapChoice)
            {
                File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
                File.Delete(DevelopmentStart.MapChoicePath);
            }
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            Find();
        }

        private void Find()
        {
            _setup = Object.FindFirstObjectByType<CombatSetup>();
            _view = Object.FindFirstObjectByType<FirstRunGuideView>();
            _movement = Object.FindFirstObjectByType<HeroMovementInput>();
        }

        // The hero cannot fall, and holds its swings so no kill brings a level-up over the hint under test.
        private void Sturdy()
        {
            _setup.HeroStats.AddModifier(UpgradeStat.MaxHealth, new StatModifier(ModifierOperation.Flat, 1000000f));
            GameObject hero = GameObject.Find("Vanguard");
            hero.GetComponent<Health>().Heal(1000000f);
            hero.GetComponent<AttackController>().enabled = false;
        }

        private IEnumerator Until(System.Func<bool> condition, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
                yield return null;
        }

        private bool Shows(string key) => _view.IsShowing && _view.Guide.Current == key;

        [UnityTest, Timeout(120000)]
        public IEnumerator TheFirstLaunchStartsAtOnceAndTheSecondRunOpensTheMapChoice()
        {
            yield return Load(mapChoice: true);
            Assert.That(_setup.IsChoosingMap, Is.False, "One map, one hero: nothing to choose.");
            Assert.That(Object.FindFirstObjectByType<MapChoiceView>(), Is.Null);
            Assert.That(_setup.Encounters.IsFirstEncounterPending, Is.False, "The first wave is in.");
            Assert.That(_setup.FirstRun.Record.RunsBegun, Is.EqualTo(1));

            int loads = 0;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> count = (scene, mode) => loads++;
            SceneManager.sceneLoaded += count;
            try
            {
                _setup.RestartRun();
                yield return Until(() => loads > 0, 20f);
                yield return null;
            }
            finally
            {
                SceneManager.sceneLoaded -= count;
            }
            Find();
            Assert.That(_setup.IsChoosingMap, Is.True, "From the second run on the choice is the game's again.");
            Assert.That(_setup.FirstRun.Record.RunsBegun, Is.EqualTo(1), "A run is counted as it begins, not while it is chosen.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WalkingIsTaughtUntilTheHeroWalksThenTheSkillUntilItIsUsed()
        {
            yield return Load();
            Sturdy();
            yield return Until(() => _view.IsShowing, 5f);
            Assert.That(Shows(FirstRunRecord.Move), Is.True);
            Assert.That(_view.ShownLine, Does.EndWith(">Drag</color> to walk: attacks are automatic"));

            var button = GameObject.Find("Ability Button").GetComponent<AbilityButtonView>();
            Assert.That(_view.Plate.parent, Is.SameAs(button.transform.parent));
            Assert.That(_view.Plate.anchoredPosition.y, Is.EqualTo(SkillToastView.Bottom));
            Assert.That(_view.Plate.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(_view.Plate.GetComponent<Image>().raycastTarget || _view.Label.raycastTarget, Is.False);

            // A level-up hides it with its clock held, and it comes back for the rest of its time.
            _setup.Run.GrantBonusUpgrade();
            yield return null;
            yield return null;
            Assert.That(_setup.Choices.IsOpen, Is.True);
            Assert.That(_view.IsShowing, Is.False, "Never over a choice.");
            _setup.Upgrades.TrySelect(_setup.Upgrades.CurrentOffer, 0);
            yield return Until(() => _view.IsShowing, 2f);
            Assert.That(Shows(FirstRunRecord.Move), Is.True);

            _movement.Hold(Vector2.right);
            yield return Until(() => !_view.IsShowing, 5f);
            _movement.Release();
            Assert.That(_setup.FirstRun.Record.IsLearned(FirstRunRecord.Move), Is.True);

            string skill = FirstRunRecord.SkillKey("ability_forge_burst");
            yield return Until(() => _view.IsShowing, 20f);
            Assert.That(Shows(skill), Is.True, "The pack has walked into the burst's reach.");
            Assert.That(_view.ShownLine, Does.EndWith(">Forge Burst</color>: tap when enemies surround you"));
            button.Button.onClick.Invoke();
            Object.FindFirstObjectByType<AbilityController>().TryUse();
            yield return Until(() => !_view.IsShowing, 3f);
            Assert.That(_setup.FirstRun.Record.IsLearned(skill), Is.True);

            var saved = new FirstRunStore(TestProfile.Folder, false);
            Assert.That(saved.Record.Shown, Is.EquivalentTo(new[] { FirstRunRecord.Move, skill }), "Saved as each was shown.");
            LogAssert.NoUnexpectedReceived();
        }

        // The run's first achievement is earned in its first frame: its notice waits until the walking hint has gone.
        [UnityTest, Timeout(120000)]
        public IEnumerator AnAchievementsNoticeWaitsForTheHint()
        {
            yield return Load(achievements: true);
            Sturdy();
            var notice = Object.FindFirstObjectByType<AchievementToastView>();
            Assert.That(_setup.Achievements.Toasts.Waiting, Is.GreaterThan(0));
            bool together = false;
            yield return Until(() => { together |= notice.IsShowing; return _view.IsShowing; }, 5f);
            Assert.That(Shows(FirstRunRecord.Move), Is.True);
            _movement.Hold(Vector2.right);
            yield return Until(() => { together |= notice.IsShowing; return !_view.IsShowing; }, 5f);
            _movement.Release();
            Assert.That(together, Is.False);
            yield return Until(() => { together |= notice.IsShowing && _view.IsShowing; return notice.IsShowing; }, 5f);
            Assert.That(notice.ShownLine, Does.Contain("First Footstep"));
            yield return Until(() => { together |= notice.IsShowing && _view.IsShowing; return !notice.IsShowing; }, 10f);
            Assert.That(together, Is.False, "One line at a time.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator AReturningPlayerAndAGameWithoutTheFileSeeNothingNew()
        {
            foreach (string file in new[] { "on", null })
            {
                yield return Load(new PlayerProfile(500, null, null, 1), file);
                Sturdy();
                Assert.That(_setup.FirstRun == null, Is.EqualTo(file == null));
                Assert.That(_view == null || !_view.enabled, Is.True);
                yield return new WaitForSecondsRealtime(2f);
                Assert.That(GameObject.Find(FirstRunGuideView.PlateName), Is.Null);
                _setup.Run.End(RunOutcome.Defeat);
                yield return null;
                var result = Object.FindFirstObjectByType<RunResultView>();
                Assert.That((result.IsOpen, result.ShowsPointer), Is.EqualTo((true, false)));
                Assert.That(File.Exists(Path.Combine(TestProfile.Folder, FirstRunStore.FileName)), Is.False);
            }
            LogAssert.NoUnexpectedReceived();
        }

        // Both cards of the stop in both languages, the longest words a stop can hold; then the level-up after it, its cards
        // exactly where they stood before.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheStopSaysWhatIsAtRiskAndLeavesTheNextCardsAsTheyWere()
        {
            foreach (Language language in new[] { Language.English, Language.Turkish })
            {
                Loc.Override = language;
                yield return Load(new PlayerProfile(500, null, null, 3));
                Sturdy();
                var view = Object.FindFirstObjectByType<RunChoiceView>();
                _setup.Run.GrantBonusUpgrade();
                yield return null;
                Rect[] before = Rects(view);
                _setup.Upgrades.TrySelect(_setup.Upgrades.CurrentOffer, 0);
                yield return null;

                Assert.That(_setup.Checkpoint.Open(CombatSetup.CheckpointOptions(_setup.Text.ExtractName,
                    _setup.Text.ExtractDescriptionFormat, _setup.Text.DescendName, _setup.Text.DescendDescriptionFormat, 123456,
                    Loc.Text("floor_ashen_observatory.name", "Ashen Observatory"),
                    Loc.Text("modifier_cursed_gold.description", "+20% enemy damage, +50% gold"))), Is.True);
                yield return null;
                Assert.That(view.IsOpen, Is.True);
                Assert.That(Words(view, 0), Does.EndWith(CheckpointRiskText.Line(CheckpointKind.Extract) + "</color></size>"));
                Assert.That(Words(view, 1), Does.EndWith(CheckpointRiskText.Line(CheckpointKind.Descend) + "</color></size>"));
                var problems = new List<string>();
                TurkishScreensTests.Check(view.Panel.transform, "Stop in " + language, problems);
                Assert.That(problems, Is.Empty, string.Join("\n", problems));
                TurkishScreensTests.AssertNoKeyShows();

                Rect[] stop = Rects(view);

                // A level-up outranks the stop (RunChoices): its cards take the panel, then the stop comes back.
                _setup.Run.GrantBonusUpgrade();
                yield return null;
                Assert.That(_setup.Choices.Current.Kind, Is.EqualTo(ChoiceKind.Upgrade));
                Assert.That(Rects(view), Is.EqualTo(before), "The level-up's cards stand as they did.");
                Assert.That(Words(view, 0), Is.Empty, "And say nothing of the stop's.");
                _setup.Upgrades.TrySelect(_setup.Upgrades.CurrentOffer, 0);
                yield return null;
                Assert.That(Rects(view), Is.EqualTo(stop).And.Not.EqualTo(before));
                _setup.Checkpoint.TrySelect(_setup.Checkpoint.CurrentOffer, 0);
                Assert.That(_setup.Run.Outcome, Is.EqualTo(RunOutcome.Extracted), "Extract is Extract still.");
            }
            LogAssert.NoUnexpectedReceived();
        }

        private static string Words(RunChoiceView view, int slot)
        {
            string words = string.Empty;
            foreach (Text label in view.CardButton(slot).GetComponentsInChildren<Text>())
                if (label.text.Contains("<size="))
                    words = label.text;
            return words;
        }

        private static Rect[] Rects(RunChoiceView view)
        {
            var rects = new List<Rect>();
            foreach (Text label in view.CardButton(0).GetComponentsInChildren<Text>())
            {
                RectTransform rect = label.rectTransform;
                rects.Add(new Rect(rect.anchoredPosition, rect.sizeDelta));
            }
            return rects.ToArray();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheFirstResultPointsAtTheButtonThatMakesSense()
        {
            foreach (Language language in new[] { Language.English, Language.Turkish })
            {
                Loc.Override = language;
                // Nothing in hand: another run. Then gold for a relic: the Forge.
                foreach (int gold in new[] { 0, 5000 })
                {
                    yield return Load();
                    if (gold > 0)
                        _setup.Run.AddGold(gold);
                    _setup.Run.End(RunOutcome.Extracted);
                    yield return new WaitForSecondsRealtime(.6f);
                    var result = Object.FindFirstObjectByType<RunResultView>();
                    Assert.That(result.ShowsPointer, Is.True);
                    Assert.That(result.Advice.PointsAtForge, Is.EqualTo(gold > 0), result.Advice.Step.ToString());
                    Assert.That(result.PointedButton.name, Is.EqualTo(gold > 0 ? "Forge Button" : "Restart Button"));
                    Assert.That(result.PointerReason.transform.parent, Is.SameAs(result.PointedButton.transform));
                    AssertFits();
                    TurkishScreensTests.AssertNoKeyShows();

                    FirstRunRecord record = _setup.FirstRun.Record;
                    Assert.That((record.IsShown(FirstRunRecord.AfterRun), record.IsLearned(FirstRunRecord.AfterRun)), Is.EqualTo((true, false)));
                    if (gold == 0)
                        continue;
                    result.PointedButton.onClick.Invoke();
                    Assert.That(Object.FindFirstObjectByType<RelicForgeView>().IsOpen, Is.True, "The button does what it did.");
                    Assert.That(record.IsLearned(FirstRunRecord.AfterRun), Is.True);
                }
            }
            LogAssert.NoUnexpectedReceived();
        }

        // The result's labels at their smallest size, on the shortest and the tallest portrait safe areas.
        private static void AssertFits()
        {
            var problems = new List<string>();
            var safe = GameObject.Find("Result Panel").transform.Find("Safe Area").GetComponent<RectTransform>();
            safe.GetComponent<SafeAreaFitter>().enabled = false;
            safe.anchorMin = safe.anchorMax = new Vector2(.5f, .5f);
            foreach (float height in new[] { 1760f, 2232f })
            {
                safe.sizeDelta = new Vector2(1080f, height);
                Canvas.ForceUpdateCanvases();
                TurkishScreensTests.Check(safe, "Result at " + height, problems);
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }
    }
}
