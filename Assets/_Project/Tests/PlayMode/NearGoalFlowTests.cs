using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Monetisation;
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
    // docs/88's near goals on the result screen, behind development/goals.txt: nothing of them without the switch; three rows
    // of different kinds after a first death, their bars filling, a won one celebrated; the card in the forge hint's place,
    // clear of the rest with the offer and the achievements' card at a phone's shortest and tallest; the words in both
    // languages; and what the offer's gold moves.
    public sealed class NearGoalFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const float Shortest = 1760f, Tallest = 2232f;

        private CombatSetup _setup;
        private RunResultView _result;
        private Language? _language;

        [SetUp]
        public void RememberTheLanguage()
        {
            _language = Loc.Override;
            Loc.Override = Language.English;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            yield return Leave();
            Loc.Override = _language;
        }

        private static IEnumerator Leave()
        {
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Near Goal Cleanup " + Guid.NewGuid().ToString("N")));
            if (scene.IsValid() && scene.isLoaded && scene.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private IEnumerator Load(PlayerProfile seed = null, bool on = true, bool achievements = false, int completedRuns = 0,
            bool foundry = false)
        {
            TestProfile.Begin(seed);
            if (foundry)
                File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            if (on)
                File.WriteAllText(DevelopmentStart.GoalsPath, "on");
            if (achievements)
                File.WriteAllText(DevelopmentStart.AchievementsPath, "on");
            if (completedRuns > 0)
            {
                var ledger = new RewardLedger();
                for (int i = 0; i < completedRuns; i++)
                    ledger.RecordCompletedRun("near-goals-before-" + i);
                new RewardLedgerStore(TestProfile.Folder).Save(ledger);
            }
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
            _result = Object.FindFirstObjectByType<RunResultView>();
        }

        private IEnumerator End(float height, int gold, RunOutcome outcome = RunOutcome.Defeat)
        {
            AchievementFlowTests.OnAPhone("Result Panel", height);
            _setup.Run.AddGold(gold - _setup.Run.Gold);
            _setup.Run.End(outcome);
            yield return null;
            Assert.That(_result.IsOpen, Is.True);
        }

        // Every bar's way and the last celebration.
        private static IEnumerator WaitOutTheBars()
        {
            yield return new WaitForSecondsRealtime(RunResultView.GoalsWait + NearGoals.Most * RunResultView.GoalStagger + RunResultView.GoalFill +
                                                    RunResultView.GoalCheer + .3f);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WithoutTheSwitchTheHintStandsAlone()
        {
            yield return Load(on: false);
            yield return End(Shortest, 40);
            Assert.That(_result.GoalsCard, Is.Null);
            Text hint = GameObject.Find("Forge Hint Label").GetComponent<Text>();
            Assert.That((hint.enabled, hint.text.Length > 0), Is.EqualTo((true, true)));
            Assert.That(((RectTransform)hint.transform.parent.Find("Result Surface")).sizeDelta.y, Is.EqualTo(1370f).Within(.1f));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AFirstDeathShowsThreeThingsToWin([Values(Shortest, Tallest)] float height)
        {
            yield return Load();
            yield return End(height, 60);
            Assert.That((_result.GoalsShape, _result.GoalsShown), Is.EqualTo((GoalCardShape.Full, 3)));
            var kinds = new HashSet<GoalKind>();
            for (int i = 0; i < _result.GoalsShown; i++)
            {
                NearGoal goal = _result.GoalAt(i);
                Assert.That(kinds.Add(goal.Kind), Is.True, goal.Kind.ToString());
                Assert.That(_result.GoalPictureAt(i), Is.True, _result.GoalTitleAt(i) + " has its picture.");
                Assert.That(_result.GoalBarAt(i), Is.EqualTo(goal.Before / (float)NearGoal.Whole).Within(.001f), "From where it stood.");
            }
            AssertStandsClear();
            foreach (Graphic graphic in _result.GoalsCard.GetComponentsInChildren<Graphic>(true))
                Assert.That(graphic.raycastTarget, Is.False, graphic.name);

            // The buttons wait their own half second, whatever the bars do.
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(GameObject.Find("Restart Button").GetComponent<Button>().interactable, Is.True);
            yield return WaitOutTheBars();
            for (int i = 0; i < _result.GoalsShown; i++)
            {
                NearGoal goal = _result.GoalAt(i);
                Assert.That(_result.GoalBarAt(i), Is.EqualTo(goal.After / (float)NearGoal.Whole).Within(.001f));
                Assert.That(_result.GoalCheeredAt(i), Is.EqualTo(goal.Completed), _result.GoalTitleAt(i));
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AnUnlockTheRunWonLeadsAndIsCelebrated()
        {
            // The map players play: the clear alone opens Ilya there, the legacy hall asks for her Staff too.
            yield return Load(foundry: true);
            _setup.Profile.RecordFloorCleared(1);
            _setup.UnlockHeroesForTheFoundry();
            yield return End(Shortest, 25);
            Assert.That((_result.GoalAt(0).Kind, _result.GoalAt(0).Completed), Is.EqualTo((GoalKind.Hero, true)));
            Assert.That(_result.GoalLeftAt(0), Is.EqualTo("Opened!"));
            yield return WaitOutTheBars();
            Assert.That(_result.GoalCheeredAt(0), Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ItFitsWithTheOfferAndTheAchievementsInBothLanguages()
        {
            var problems = new List<string>();
            foreach (Language language in new[] { Language.English, Language.Turkish })
            {
                foreach (float height in new[] { Shortest, Tallest })
                {
                    Loc.Override = language;
                    yield return Load(achievements: true, completedRuns: 1);
                    yield return End(height, 45);
                    Assert.That((_result.OfferRowShown, _result.AchievementsCard != null, _result.GoalsShown), Is.EqualTo((true, true, 3)));
                    Assert.That(_result.GoalsShape, Is.EqualTo(height > Shortest ? GoalCardShape.Full : GoalCardShape.Bare));
                    AssertStandsClear();
                    AchievementFlowTests.AssertCardStandsClear(_result);
                    TurkishScreensTests.Check(_result.GoalsCard, language + " goals at " + height, problems);
                    TurkishScreensTests.AssertNoKeyShows();
                    yield return Leave();
                }
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator GoldThatComesLaterMovesTheBarOn()
        {
            yield return Load(completedRuns: 1);
            yield return End(Shortest, 40);
            int row = Row(GoalKind.Relic);
            int left = _result.GoalAt(row).GoldLeft;
            Assert.That(left, Is.GreaterThan(5));
            yield return WaitOutTheBars();
            float shown = _result.GoalBarAt(row);
            _setup.Profile.Deposit(5);
            // What the credited offer and a language change both do.
            Loc.Override = Language.Turkish;
            yield return null;
            row = Row(GoalKind.Relic);
            Assert.That(_result.GoalAt(row).GoldLeft, Is.EqualTo(left - 5));
            Assert.That(_result.GoalLeftAt(row), Does.Contain("altın kaldı"));
            yield return WaitOutTheBars();
            Assert.That(_result.GoalBarAt(row), Is.GreaterThan(shown));
            LogAssert.NoUnexpectedReceived();
        }

        private int Row(GoalKind kind)
        {
            for (int i = 0; i < _result.GoalsShown; i++)
                if (_result.GoalAt(i).Kind == kind)
                    return i;
            Assert.Fail("No row of " + kind);
            return -1;
        }

        // The card inside the ledger, the ledger inside the safe area, and the card clear of every other part.
        private void AssertStandsClear()
        {
            Canvas.ForceUpdateCanvases();
            Transform safe = GameObject.Find("Forge Hint Label").transform.parent;
            Rect card = Box(_result.GoalsCard), surface = Box((RectTransform)safe.Find("Result Surface")), area = Box((RectTransform)safe);
            Assert.That(card.yMin >= surface.yMin && card.yMax <= surface.yMax && card.xMin >= surface.xMin && card.xMax <= surface.xMax, Is.True);
            Assert.That(surface.yMin >= area.yMin && surface.yMax <= area.yMax, Is.True, "The ledger stays on the screen.");
            foreach (string name in new[] { "Result Title", "Cause Label", "Progress Label", "Result Gold Label", "Result Divider", "Build Label",
                         "Restart Button", "Forge Button", RunResultView.OfferButtonName, RunResultView.SkipLinkName,
                         RunResultView.AchievementsCardName })
            {
                Transform part = safe.Find(name);
                if (part != null && part.gameObject.activeSelf)
                    Assert.That(card.Overlaps(Box((RectTransform)part)), Is.False, name);
            }
        }

        private static Rect Box(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
