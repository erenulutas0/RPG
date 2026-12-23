using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // The screens round a run as players get them - every shipped feature on, all six heroes - in both languages: each label fits its
    // words at its smallest size, on the shortest and the tallest phone. The older screens' tests hold the features off
    // (TestProfile.Begin), and so a level-up card shipped without its damage (ChoiceCardsFlowTests, 2026-12-23).
    public sealed class ShippedScreensTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private readonly List<string> _problems = new List<string>();
        private Language? _before;
        private CombatSetup _setup;

        [UnitySetUp]
        public IEnumerator Begin()
        {
            _before = Loc.Override;
            _problems.Clear();
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            Loc.Override = _before;
            Time.timeScale = 1f;
            RunStartRequest.Clear();
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Shipped screens cleanup " + Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private IEnumerator Load(Language language, bool startPage)
        {
            Loc.Override = language;
            TestProfile.Begin(TurkishTierScreensTests.TwoTiersDone());
            TestProfile.AsShipped();
            if (!startPage)
                File.WriteAllText(DevelopmentStart.MapChoicePath, "off");
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
        }

        private void Fits(Transform root, string safeArea, string where, MapChoiceView fit = null)
        {
            Assert.That(root.GetComponentsInChildren<Text>().Length, Is.GreaterThan(3), where + " shows its words.");
            TurkishTierScreensTests.CheckAtEachHeight((RectTransform)root.Find(safeArea), root, where, _problems, fit);
        }

        private void AssertNoProblems() => Assert.That(_problems, Is.Empty, string.Join("\n", _problems));

        [UnityTest, Timeout(240000)]
        public IEnumerator TheStartPageOfEveryHeroAndTheSettings([Values(Language.English, Language.Turkish)] Language language)
        {
            yield return Load(language, true);
            var view = Object.FindFirstObjectByType<MapChoiceView>();
            Assert.That(view, Is.Not.Null, "A player's start is the choice of a hero and a map.");
            Assert.That(view.HeroCardCount, Is.EqualTo(6));
            yield return new WaitForSecondsRealtime(MapChoiceView.InputDelay + .3f);
            for (int hero = 0; hero < view.HeroCardCount; hero++)
            {
                view.HeroCardButton(hero).onClick.Invoke();
                yield return null;
                Fits(view.Panel.transform, "Map Choice Safe Area", "Start page, " + view.HeroAt(hero).Id, view);
            }
            view.SettingsButton.onClick.Invoke();
            var page = _setup.GetComponent<SettingsView>();
            foreach ((Button press, SettingsScreen screen) in new[]
            {
                (null, SettingsScreen.Page), (page.CreditsButton, SettingsScreen.Credits), (page.DeleteButton, SettingsScreen.Question)
            })
            {
                // Each screen takes a press only after its delay; back from the credits is the page again.
                yield return new WaitForSecondsRealtime(PressDelay.Seconds + .25f);
                if (page.Screen == SettingsScreen.Credits)
                    page.PressBack();
                yield return new WaitForSecondsRealtime(PressDelay.Seconds + .25f);
                if (press != null)
                    press.onClick.Invoke();
                yield return null;
                Assert.That(page.Screen, Is.EqualTo(screen));
                Fits(page.Panel.transform, "Settings Safe Area", "Settings, " + screen);
            }
            AssertNoProblems();
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator ThePauseTheResultTheForgeAndTheAnvil([Values(Language.English, Language.Turkish)] Language language)
        {
            yield return Load(language, false);
            Assert.That(_setup.Pause.TryPause(), Is.True);
            yield return null;
            Fits(Object.FindFirstObjectByType<PauseView>().transform.Find("Pause Panel"), "Safe Area", "Pause");
            _setup.Pause.TryResume();
            yield return null;
            _setup.Run.End(RunOutcome.Defeat);
            yield return null;
            Fits(GameObject.Find("Result Panel").transform, "Safe Area", "Result");
            var forge = Object.FindFirstObjectByType<RelicForgeView>();
            forge.Open();
            yield return null;
            var heroes = new HashSet<string>();
            for (int turn = 0; turn < 6; turn++)
            {
                heroes.Add(forge.HeroChoice.Current.Id);
                Fits(GameObject.Find("Forge Panel").transform, "Safe Area", "Forge, " + forge.HeroChoice.Current.Id);
                forge.HeroChoice.Cycle();
                yield return null;
            }
            Assert.That(heroes.Count, Is.EqualTo(6), string.Join(", ", heroes));
            foreach (AnvilView.Tab tab in new[] { AnvilView.Tab.Anvil, AnvilView.Tab.Efsun, AnvilView.Tab.Bag, AnvilView.Tab.Skills })
            {
                forge.Anvil.Open(tab);
                yield return new WaitForSecondsRealtime(AnvilView.InputDelay + .1f);
                TurkishScreensTests.Check(forge.Anvil.Panel.transform, "Anvil, " + tab, _problems);
            }
            AssertNoProblems();
        }
    }
}
