using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // development/hud-clear.txt in the scene (HudLayout.Clear, the audit of 2026-12-17): without it no part of it exists
    // and the screens are the shipped ones; with it the health bar and its line end beside the third skill's button and
    // take their width back without one, the experience bar is taller and gold on a lighter trough, the pips ahead are
    // lighter, the gold stands beside its coin, the clock has its band, and the Forge's and the Anvil's words keep to
    // their raised sizes with nothing cut, in both languages.
    public sealed class HudClearFlowTests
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
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Hud Clear Cleanup " + Guid.NewGuid().ToString("N")));
            if (scene.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private IEnumerator Load(string clear, PlayerProfile seed)
        {
            TestProfile.Begin(seed);
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            if (clear != null)
                File.WriteAllText(DevelopmentStart.HudClearPath, clear);
            yield return SceneManager.LoadSceneAsync(ScenePath);
            // Slot 1 makes the skills' buttons in its first Update, and they start a frame later.
            for (int i = 0; i < 4; i++)
                yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
        }

        private static RectTransform RectOf(string name) => GameObject.Find(name).GetComponent<RectTransform>();

        private static float Right(RectTransform rect) => rect.anchoredPosition.x + (1f - rect.pivot.x) * rect.sizeDelta.x;

        [UnityTest, Timeout(120000)]
        public IEnumerator WithoutTheFileTheScreensAreTheShippedOnes([Values(null, "off")] string file)
        {
            yield return Load(file, new PlayerProfile(20000, null, null, 3));
            Assert.That(Object.FindFirstObjectByType<HudClearView>(), Is.Null);
            Assert.That(Object.FindFirstObjectByType<RunHud>().FloorClock.Plate, Is.Null);
            Assert.That(RectOf("Hero Bar").sizeDelta, Is.EqualTo(new Vector2(698f, 22f)));
            Assert.That(RectOf("Hero Label").sizeDelta, Is.EqualTo(new Vector2(700f, 48f)));
            Assert.That(RectOf("Experience Bar").sizeDelta, Is.EqualTo(new Vector2(698f, 8f)));
            Assert.That(RectOf("Gold Count").anchoredPosition, Is.EqualTo(new Vector2(758f, -44f)));
            Assert.That(RectOf("Room Pip 2").sizeDelta, Is.EqualTo(new Vector2(82f, 8f)));
            Assert.That((Color32)GameObject.Find("Room Pip 2").GetComponent<Image>().color, Is.EqualTo(new Color32(60, 60, 79, 255)));
            _setup.Run.End(RunOutcome.Defeat);
            yield return null;
            var forge = Object.FindFirstObjectByType<RelicForgeView>();
            forge.Open();
            forge.Anvil.Open(AnvilView.Tab.Anvil);
            yield return null;
            Assert.That(Object.FindFirstObjectByType<LegibleText>(FindObjectsInactive.Include), Is.Null);
            Assert.That(((RectTransform)forge.Anvil.TabButton(AnvilView.Tab.Bag).transform).sizeDelta.y, Is.EqualTo(104f));
            Assert.That(forge.Anvil.TabButton(AnvilView.Tab.Forge).GetComponentInChildren<Text>().text, Is.EqualTo("Ocak"));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheHealthBarEndsBesideTheThirdSkill()
        {
            yield return Load("on", new PlayerProfile(0, null, null, 3));
            var view = Object.FindFirstObjectByType<HudClearView>();
            Assert.That(view, Is.Not.Null);
            var ability = GameObject.Find("Ability Button").GetComponent<AbilityButtonView>();
            AbilityButtonView third = ability.SkillButton(3);
            Assert.That(third != null && third.gameObject.activeInHierarchy, Is.True, "Floor 3 cleared: the third skill's button stands.");
            Assert.That(view.IsBesideSkill, Is.True);
            RectTransform bar = RectOf("Hero Bar"), label = RectOf("Hero Label");
            Assert.That(Right(bar), Is.EqualTo(HudLayout.Clear.BarRightBesideSkill).Within(.01f));
            Assert.That(Right(label), Is.EqualTo(HudLayout.Clear.BarRightBesideSkill).Within(.01f));
            Assert.That(bar.anchoredPosition.x, Is.EqualTo(64f), "Its left end stays.");
            var corners = new Vector3[4];
            Object.FindFirstObjectByType<HudArtView>().Hero.Frame.rectTransform.GetWorldCorners(corners);
            float frameRight = corners[2].x;
            ((RectTransform)third.transform).GetWorldCorners(corners);
            Assert.That(frameRight, Is.LessThanOrEqualTo(corners[0].x), "The frame clears the button.");
            Canvas.ForceUpdateCanvases();
            Assert.That(label.GetComponent<Text>().cachedTextGenerator.characterCountVisible,
                Is.GreaterThanOrEqualTo(label.GetComponent<Text>().text.Length), "The line is whole.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheHudsPartsTakeTheClearNumbers()
        {
            yield return Load("on", new PlayerProfile(0, null, null, 0));
            Assert.That(Object.FindFirstObjectByType<HudClearView>().IsBesideSkill, Is.False);
            Assert.That(Right(RectOf("Hero Bar")), Is.EqualTo(762f).Within(.01f), "A new player has no third skill: the whole bar.");
            HudArtView hud = Object.FindFirstObjectByType<HudArtView>();
            Assert.That((Color32)hud.Experience.Trough.color, Is.EqualTo(new Color32(40, 46, 64, 255)));
            Assert.That(hud.Experience.Fill.sprite, Is.Not.SameAs(hud.Art.Experience.Fill));
            Assert.That(RectOf("Experience Bar").sizeDelta.y, Is.EqualTo(HudLayout.Clear.ExperienceBarHeight));
            var level = GameObject.Find("Experience Label").GetComponent<Text>();
            Assert.That(level.fontSize, Is.EqualTo(HudLayout.Clear.ExperienceLabelSize));
            Canvas.ForceUpdateCanvases();
            Assert.That(level.cachedTextGenerator.characterCountVisible, Is.GreaterThanOrEqualTo(level.text.Length));

            var runHud = Object.FindFirstObjectByType<RunHud>();
            for (int i = 0; i < runHud.RoomPipCount; i++)
            {
                RectTransform pip = runHud.RoomPipAt(i).rectTransform;
                Assert.That(pip.sizeDelta, Is.EqualTo(new Vector2(82f, HudLayout.Clear.RoomPipHeight)), pip.name);
                Assert.That(pip.anchoredPosition.y - pip.sizeDelta.y / 2f, Is.EqualTo(-137f).Within(.01f), pip.name + " about its old middle");
            }
            Assert.That((Color32)runHud.RoomPipAt(1).color, Is.EqualTo(new Color32(110, 112, 138, 255)));

            var gold = GameObject.Find("Gold Count").GetComponent<Text>();
            Assert.That(gold.alignment, Is.EqualTo(TextAnchor.MiddleLeft));
            Assert.That(gold.rectTransform.anchoredPosition.x, Is.EqualTo(HudLayout.Clear.GoldCountLeft));

            WordsPlate plate = runHud.FloorClock.Plate;
            Assert.That(plate, Is.Not.Null);
            Assert.That(plate.Image.raycastTarget, Is.False);
            Assert.That(plate.Image.enabled, Is.EqualTo(runHud.FloorClock.IsShown), "The band shows with its words.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheForgeAndTheAnvilKeepTheirWordsWhole([Values(Language.English, Language.Turkish)] Language language)
        {
            Loc.Override = language;
            yield return Load("on", AnvilFixtures.Profile());
            _setup.Run.End(RunOutcome.Defeat);
            yield return null;
            var forge = Object.FindFirstObjectByType<RelicForgeView>();
            forge.Open();
            var safeArea = forge.transform.Find("Forge Panel/Safe Area").GetComponent<RectTransform>();
            safeArea.GetComponent<SafeAreaFitter>().enabled = false;
            safeArea.anchorMin = safeArea.anchorMax = new Vector2(.5f, .5f);
            safeArea.sizeDelta = new Vector2(1080f, 2164f);
            yield return null;
            yield return null;
            var problems = new List<string>();
            Whole(safeArea, "Forge", problems);
            string gold = language == Language.Turkish ? "20.000" : "20,000";
            Assert.That(safeArea.Find("Forge Status Label").GetComponent<Text>().text, Does.Contain(gold));

            AnvilView anvil = forge.Anvil;
            anvil.Open(AnvilView.Tab.Anvil);
            yield return null;
            yield return null;
            Assert.That(anvil.TabButton(AnvilView.Tab.Forge).GetComponentInChildren<Text>().text,
                Is.EqualTo("\u2039 " + (language == Language.Turkish ? "Ocak" : "Forge")), "The tab that closes reads as the way back.");
            foreach (AnvilView.Tab tab in new[] { AnvilView.Tab.Anvil, AnvilView.Tab.Efsun, AnvilView.Tab.Bag, AnvilView.Tab.Skills })
            {
                anvil.Show(tab);
                yield return null;
                yield return null;
                Whole(anvil.Panel.transform, tab.ToString(), problems);
                int size = 0;
                foreach (AnvilView.Tab other in new[] { AnvilView.Tab.Forge, AnvilView.Tab.Anvil, AnvilView.Tab.Efsun, AnvilView.Tab.Bag, AnvilView.Tab.Skills })
                {
                    Text word = anvil.TabButton(other).GetComponentInChildren<Text>();
                    int drawn = SizeOf(word);
                    if (size == 0)
                        size = drawn;
                    if (Mathf.Abs(drawn - size) > 1)
                        problems.Add($"{tab}: the tab {other} draws at {drawn}, the first at {size}");
                }
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        // A list's rows are copies of its first: a copy of a raised label brings the component without what it was given,
        // and stays as it was copied.
        [UnityTest]
        public IEnumerator ACopyOfARaisedLabelIsLeftAsCopied()
        {
            TestProfile.Begin();
            var canvas = new GameObject("Hud Clear Copy", typeof(Canvas));
            var part = new GameObject("Raised", typeof(RectTransform));
            part.transform.SetParent(canvas.transform, false);
            var label = part.AddComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = "Row";
            label.fontSize = label.resizeTextMaxSize = 30;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            LegibleText.On(label, 24);
            yield return null;
            yield return null;
            Assert.That(label.resizeTextMinSize, Is.EqualTo(24));
            var copy = Object.Instantiate(part, canvas.transform, false).GetComponent<Text>();
            copy.rectTransform.sizeDelta = new Vector2(40f, 10f);
            copy.text = "Another row";
            yield return null;
            yield return null;
            Assert.That(copy.resizeTextMinSize, Is.EqualTo(24));
            LogAssert.NoUnexpectedReceived();
            Object.Destroy(canvas);
        }

        // The size best fit gives a label in the canvas's own units: in a small test window one pixel of it is nearly two.
        private static int SizeOf(Text label)
        {
            TextGenerationSettings settings = label.GetGenerationSettings(label.rectTransform.rect.size);
            settings.scaleFactor = 1f;
            var drawn = new TextGenerator();
            drawn.Populate(label.text, settings);
            return drawn.fontSizeUsedForBestFit;
        }

        // Every shown label draws all its words. A raised one either holds its raised size or gave it up to fit.
        private static void Whole(Transform root, string page, List<string> problems)
        {
            Canvas.ForceUpdateCanvases();
            foreach (Text label in root.GetComponentsInChildren<Text>(false))
            {
                if (!label.isActiveAndEnabled || string.IsNullOrEmpty(label.text))
                    continue;
                TextGenerator drawn = label.cachedTextGenerator;
                string plain = System.Text.RegularExpressions.Regex.Replace(label.text, "<[^>]+>", string.Empty);
                if (drawn.characterCountVisible < (label.supportRichText ? plain.Length : label.text.Length))
                    problems.Add($"{page}: {label.name} \"{label.text}\" shows {drawn.characterCountVisible} characters");
            }
        }
    }
}
