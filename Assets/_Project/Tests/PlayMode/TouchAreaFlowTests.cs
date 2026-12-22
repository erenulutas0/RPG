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
    // Every tappable of the game's screens is at least 44 dp for a finger (HudLayout.TouchFloor) and no two on one screen
    // share a touch (the audit of 2026-12-17): the battle HUD with its three skills, the pause overlay, a level-up, the
    // result with its offer, the Forge at the safe heights it is laid out for, every tab of the Anvil, the map choice and
    // the arena's pages. What is drawn is not touched: the small ones reach past their picture (TouchArea).
    public sealed class TouchAreaFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";

        private CombatSetup _setup;
        private Language? _language;

        [UnitySetUp]
        public IEnumerator Begin()
        {
            _language = Loc.Override;
            Loc.Override = Language.Turkish;
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            Loc.Override = _language;
            if (ArenaScreen.Current != null)
                ArenaScreen.Current.Close();
            Time.timeScale = 1f;
            RunStartRequest.Clear();
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Touch Area Cleanup " + Guid.NewGuid().ToString("N")));
            if (scene.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private IEnumerator Load(PlayerProfile seed, bool mapChoice = false, bool clear = false)
        {
            TestProfile.Begin(seed);
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            if (mapChoice)
                File.Delete(DevelopmentStart.MapChoicePath);
            if (clear)
                File.WriteAllText(DevelopmentStart.HudClearPath, "on");
            var ledger = new RewardLedger();
            ledger.RecordCompletedRun("earlier");
            new RewardLedgerStore(TestProfile.Folder).Save(ledger);
            yield return SceneManager.LoadSceneAsync(ScenePath);
            // Slot 1 makes the skills' buttons in its first Update, and they start a frame later.
            yield return null;
            yield return null;
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
        }

        private static Transform CanvasOf(Component part) => part.GetComponentInParent<Canvas>(true).rootCanvas.transform;

        private static void AssertClean(List<string> problems) => Assert.That(problems, Is.Empty, string.Join("\n", problems));

        [UnityTest, Timeout(180000)]
        public IEnumerator TheRunsScreensTakeAFinger()
        {
            yield return Load(new PlayerProfile(500, null, null, 3));
            var problems = new List<string>();
            var pauseButton = GameObject.Find("Pause Button").GetComponent<Button>();
            Transform hud = CanvasOf(pauseButton);
            Assert.That(TouchAreas.Check(hud, "HUD", problems), Is.GreaterThanOrEqualTo(4), "Pause and the three skills.");
            var picture = (RectTransform)pauseButton.transform;
            Assert.That(picture.sizeDelta, Is.EqualTo(new Vector2(104f, 104f)), "Drawn as it was.");
            TouchAreas.AssertAnswersAtItsEdges(pauseButton.GetComponent<Image>());

            Assert.That(_setup.Pause.TryPause(), Is.True);
            yield return null;
            var pause = Object.FindFirstObjectByType<PauseView>();
            Assert.That(TouchAreas.Check(CanvasOf(pause), "Pause", problems), Is.GreaterThanOrEqualTo(3), "Resume, the language and the skip.");
            Assert.That(_setup.Pause.TryResume(), Is.True);

            _setup.Run.AddExperience(_setup.Run.ExperienceForNextLevel - _setup.Run.Experience);
            yield return null;
            Assert.That(_setup.Choices.IsOpen, Is.True);
            var choices = Object.FindFirstObjectByType<RunChoiceView>();
            Assert.That(TouchAreas.Check(CanvasOf(choices), "Level-up", problems), Is.GreaterThanOrEqualTo(2));
            AssertClean(problems);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheResultAndTheForgeTakeAFinger()
        {
            yield return Load(AnvilFixtures.Profile());
            var problems = new List<string>();
            _setup.Run.AddGold(40 - _setup.Run.Gold);
            _setup.Run.End(RunOutcome.Extracted);
            yield return null;
            var result = Object.FindFirstObjectByType<RunResultView>();
            Assert.That(result.OfferButtonShown && result.SkipLinkShown, Is.True, "The offer's row, its two targets 6 units apart.");
            Assert.That(TouchAreas.Check(CanvasOf(result), "Result", problems), Is.GreaterThanOrEqualTo(4));
            AssertClean(problems);

            var forge = Object.FindFirstObjectByType<RelicForgeView>();
            forge.Open();
            var safeArea = forge.transform.Find("Forge Panel/Safe Area").GetComponent<RectTransform>();
            safeArea.GetComponent<SafeAreaFitter>().enabled = false;
            safeArea.anchorMin = safeArea.anchorMax = new Vector2(.5f, .5f);
            foreach (float height in new[] { 1760f, 1920f, 2232f })
            {
                safeArea.sizeDelta = new Vector2(1080f, height);
                Canvas.ForceUpdateCanvases();
                Assert.That(TouchAreas.Check(safeArea, "Forge " + height, problems), Is.GreaterThanOrEqualTo(8));
            }
            AssertClean(problems);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator EveryTabOfTheAnvilTakesAFinger([Values(false, true)] bool clear)
        {
            // At +4 the strike to +5 may fail and the Hammer still holds it, so both boosters are offered.
            yield return Load(AnvilFixtures.Profile(swordLevel: 4), clear: clear);
            _setup.Run.End(RunOutcome.Defeat);
            yield return null;
            var forge = Object.FindFirstObjectByType<RelicForgeView>();
            forge.Open();
            AnvilView anvil = forge.Anvil;
            var problems = new List<string>();
            foreach (AnvilView.Tab tab in new[] { AnvilView.Tab.Anvil, AnvilView.Tab.Efsun, AnvilView.Tab.Bag, AnvilView.Tab.Skills })
            {
                anvil.Open(tab);
                yield return null;
                Assert.That(TouchAreas.Check(anvil.Panel.transform, "Anvil " + tab, problems), Is.GreaterThanOrEqualTo(7), tab.ToString());
            }
            anvil.Show(AnvilView.Tab.Anvil);
            yield return null;
            Assert.That(anvil.SealToggle.gameObject.activeInHierarchy && anvil.HammerToggle.gameObject.activeInHierarchy, Is.True,
                "Both boosters' buttons stand on the page.");
            TouchAreas.AssertAnswersAtItsEdges(anvil.SealToggle.GetComponent<Image>());
            TouchAreas.AssertAnswersAtItsEdges(anvil.TabButton(AnvilView.Tab.Anvil).GetComponent<Image>());
            AssertClean(problems);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheMapChoiceAndTheArenaTakeAFinger()
        {
            yield return Load(new PlayerProfile(500, null, null, 3), mapChoice: true);
            var problems = new List<string>();
            var map = Object.FindFirstObjectByType<MapChoiceView>();
            Assert.That(TouchAreas.Check(map.Panel.transform, "Map choice", problems), Is.GreaterThanOrEqualTo(5));
            TouchAreas.AssertAnswersAtItsEdges(map.ArenaButton.GetComponent<Image>());

            ArenaScreen arena = ArenaScreen.Open(_setup);
            // As large as the shortest screen needs, where the whole surface is drawn smaller.
            float least = HudLayout.TouchFloor / HudLayout.ArenaScale(HudLayout.PanelHeight);
            yield return null;
            Assert.That(arena.Shown, Is.EqualTo(ArenaScreen.Page.Build));
            TouchAreas.Check(arena.Panel.transform, "Arena build", problems, least);
            arena.ConfirmBuild();
            yield return null;
            Assert.That(arena.Shown, Is.EqualTo(ArenaScreen.Page.Ladder));
            TouchAreas.Check(arena.Panel.transform, "Arena ladder", problems, least);
            arena.FightSelected();
            yield return null;
            TouchAreas.Check(arena.Panel.transform, "Arena playback", problems, least);
            arena.SkipPlayback();
            yield return null;
            Assert.That(arena.Shown, Is.EqualTo(ArenaScreen.Page.Result));
            TouchAreas.Check(arena.Panel.transform, "Arena result", problems, least);
            AssertClean(problems);
        }
    }
}
