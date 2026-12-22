using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression.Achievements;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Cryptforge.Tests
{
    // docs/76's achievements in the game, behind development/achievements.txt: nothing of them without the switch; the
    // notice under the clock, held by a pause and catching no tap; the run's end told by the result screen's card, which
    // opens the page; the forge's plate with its count; the page's filters, order and seen marks; and what was earned kept
    // over a restart in its own file, the profile's untouched. English and Turkish words fit their places.
    public sealed class AchievementFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const string FirstStep = "ach_first_footstep";
        private const string Furnace = "ach_the_furnace_remembers";

        private CombatSetup _setup;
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
            TestProfile.End();
            Loc.Override = _language;
        }

        private static IEnumerator Leave()
        {
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Achievement cleanup " + System.Guid.NewGuid().ToString("N")));
            if (scene.IsValid() && scene.isLoaded && scene.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(scene);
        }

        private static void Begin(bool on = true)
        {
            TestProfile.Begin();
            if (on)
                File.WriteAllText(DevelopmentStart.AchievementsPath, "on");
        }

        private IEnumerator Load()
        {
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
        }

        // The shortest and the tallest portrait safe areas, and one too short for the result's badges (its card is one line).
        private const float Shortest = 1760f;
        private const float Tallest = 2232f;
        private const float TooShortForBadges = 1700f;

        // A panel's safe area at a phone's height, whatever window the tests run in: a batch run's is landscape, where the
        // shares of the height are half a phone's and the result's card never shows its badges. The fitter goes: a panel not
        // opened yet runs its Awake as it opens, enabled or not, and that would fit the window again.
        internal static void OnAPhone(string panel, float height)
        {
            RectTransform safe = null;
            foreach (RectTransform rect in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (rect.name == "Safe Area" && rect.parent != null && rect.parent.name == panel)
                    safe = rect;
            }
            Assert.That(safe, Is.Not.Null, panel);
            if (safe.TryGetComponent(out SafeAreaFitter fitter))
                Object.DestroyImmediate(fitter);
            safe.anchorMin = safe.anchorMax = new Vector2(.5f, .5f);
            safe.sizeDelta = new Vector2(1080f, height);
            Canvas.ForceUpdateCanvases();
        }

        private static IEnumerator EndRun()
        {
            GameObject.Find("Vanguard").GetComponent<Health>().ApplyDamage(new DamageContext(100000f));
            yield return null;
            yield return new WaitForSecondsRealtime(.7f);
        }

        private static IEnumerator Until(System.Func<bool> condition, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
                yield return null;
        }

        private static void Tap(Button button) =>
            ExecuteEvents.Execute(button.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);

        private static string SavedPath => Path.Combine(TestProfile.Folder, AchievementStore.FileName);

        [UnityTest, Timeout(120000)]
        public IEnumerator WithoutTheSwitchThereIsNothingOfThem()
        {
            Begin(false);
            yield return Load();
            Assert.That(_setup.Achievements, Is.Null);
            Assert.That(Object.FindFirstObjectByType<AchievementToastView>(), Is.Null);
            yield return EndRun();
            var result = Object.FindFirstObjectByType<RunResultView>();
            Assert.That(result.AchievementsCard, Is.Null);
            var forge = Object.FindFirstObjectByType<RelicForgeView>();
            forge.Open();
            Assert.That(forge.AchievementsEntry, Is.Null);
            Assert.That(forge.Achievements, Is.Null);
            Assert.That(File.Exists(SavedPath), Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheNoticeNamesItUnderTheClock()
        {
            Begin();
            yield return Load();
            // No kill brings a level-up, whose cards would hold the notice as the pause does.
            GameObject.Find("Vanguard").GetComponent<AttackController>().enabled = false;
            var toast = Object.FindFirstObjectByType<AchievementToastView>();
            yield return Until(() => toast.IsShowing, 10f);
            Assert.That(toast.IsShowing, Is.True, "Entering the Foundry is the first of them.");
            Assert.That(toast.ShownLine, Does.StartWith("Achievement: ").And.Contain("First Footstep"));
            Assert.That(_setup.Achievements.Engine.IsGranted(FirstStep), Is.True);
            Assert.That(toast.Plate.anchoredPosition.y, Is.EqualTo(-AchievementToastView.Top));
            Assert.That(AchievementToastView.Top - (AchievementToastView.BadgeSize - AchievementToastView.Height) / 2f,
                Is.GreaterThanOrEqualTo(FloorClockView.Top + 64f), "The badge clears the clock.");
            Assert.That(AchievementToastView.TopUnderBoss - (AchievementToastView.BadgeSize - AchievementToastView.Height) / 2f,
                Is.GreaterThanOrEqualTo(FloorClockView.TopUnderBoss + 64f));
            foreach (Graphic graphic in toast.Plate.GetComponentsInChildren<Graphic>(true))
                Assert.That(graphic.raycastTarget, Is.False, graphic.name);

            // The player's pause holds it with the fight.
            Assert.That(_setup.Pause.TryPause(), Is.True);
            yield return new WaitForSecondsRealtime(4f);
            Assert.That(toast.IsShowing, Is.True, "Held by the pause, past its three seconds.");
            _setup.Pause.TryResume();
            yield return Until(() => !toast.IsShowing, 10f);
            Assert.That(toast.IsShowing, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheResultsCardOpensThePage([Values(Shortest, TooShortForBadges)] float height)
        {
            Begin();
            yield return Load();
            OnAPhone("Result Panel", height);
            yield return EndRun();
            var result = Object.FindFirstObjectByType<RunResultView>();
            Assert.That(result.AchievementsCard, Is.Not.Null);
            Assert.That(result.AchievementsCardIsLine, Is.EqualTo(height < Shortest));
            Assert.That(result.AchievementsCardText, Does.StartWith("Achievements: First Footstep"));
            AssertCardStandsClear(result);
            Assert.That(File.Exists(SavedPath), Is.True, "Written as the run ended.");

            Tap(result.AchievementsCard);
            AchievementsView page = Object.FindFirstObjectByType<RelicForgeView>().Achievements;
            Assert.That(page.IsOpen, Is.True);
            int general = page.Page.Chips.Count - 1;
            Assert.That(page.Chip, Is.EqualTo(general), "The Vanguard has nothing new; the general ones have.");
            Assert.That(page.ChipText(general), Is.EqualTo("General  1/16"));
            Assert.That(page.SummaryText, Is.EqualTo($"Earned 1 / {page.Page.Total}  |  This run +1"));
            Assert.That(page.RowCount, Is.EqualTo(16));
            Assert.That(page.RowIsNew(0), Is.True);
            Assert.That(page.RowText(0), Is.EqualTo("First Footstep | Enter The Foundry. | EASY | Earned this run | "));

            // A locked one's icon is a grey twin of its own shape; the earned one keeps its colours.
            Assert.That(page.RowIcon(0).sprite.name, Does.Not.EndWith(" Grey"));
            Sprite locked = page.RowIcon(15).sprite;
            Assert.That(locked.name, Does.EndWith(" Grey"));
            Assert.That(Mathf.Max(locked.texture.width, locked.texture.height), Is.EqualTo(AchievementGreyIcons.Side));
            var pixels = new[] { new Color32(255, 0, 0, 200), new Color32(255, 255, 255, 0) };
            AchievementGreyIcons.Drain(pixels);
            Assert.That(pixels, Is.EqualTo(new[] { new Color32(76, 76, 76, 200), new Color32(255, 255, 255, 0) }));

            yield return new WaitForSecondsRealtime(.3f);
            Tap(page.ChipButton(0));
            Assert.That(page.Chip, Is.Zero);
            Assert.That(page.RowCount, Is.EqualTo(9));
            yield return new WaitForSecondsRealtime(.3f);
            Tap(page.BackButton);
            Assert.That(page.IsOpen, Is.False);
            Assert.That(_setup.Achievements.Unseen, Is.Zero, "Looked at.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheForgesPlateCountsAndTheAnvilIsOneOfThem()
        {
            Begin();
            yield return Load();
            yield return EndRun();
            var forge = Object.FindFirstObjectByType<RelicForgeView>();
            forge.Open();
            int total = _setup.Achievements.OpenPage().Total;
            Assert.That(forge.AchievementsEntryText, Is.EqualTo($"Achievements 1/{total}"));
            Assert.That(forge.AchievementsUnseenText, Is.EqualTo("1"));
            foreach (float height in new[] { Shortest, Tallest })
            {
                OnAPhone("Forge Panel", height);
                Rect plate = Box((RectTransform)forge.AchievementsEntry.transform);
                foreach (string name in new[] { "Forge Status Label", "Weapon Card 1" })
                    Assert.That(plate.Overlaps(Box(GameObject.Find(name).GetComponent<RectTransform>())), Is.False, name + " at " + height);
            }

            forge.Anvil.Open(AnvilView.Tab.Anvil);
            Assert.That(_setup.Achievements.Engine.IsGranted(Furnace), Is.True, "The Anvil opened after a defeat.");
            forge.Anvil.Close();
            Assert.That(forge.AchievementsEntryText, Is.EqualTo($"Achievements 2/{total}"), "Told while the forge stands open.");
            Assert.That(forge.AchievementsUnseenText, Is.EqualTo("2"));

            yield return new WaitForSecondsRealtime(.5f);
            Tap(forge.AchievementsEntry);
            Assert.That(forge.Achievements.IsOpen, Is.True);
            Assert.That(forge.AchievementsUnseenText, Is.Empty, "The general ones are shown, and nothing else is new.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WhatWasEarnedIsKept()
        {
            Begin();
            yield return Load();
            yield return EndRun();
            string profile = File.ReadAllText(Path.Combine(TestProfile.Folder, ProfileStore.FileName));
            Assert.That(profile, Does.Not.Contain("achievement"), "The profile knows nothing of them.");
            yield return Leave();

            yield return Load();
            Assert.That(_setup.Achievements.Engine.IsGranted(FirstStep), Is.True);
            Assert.That(_setup.Achievements.Earned, Is.Empty, "Not earned again.");
            yield return new WaitForSecondsRealtime(1f);
            Assert.That(Object.FindFirstObjectByType<AchievementToastView>().IsShowing, Is.False);
            yield return EndRun();
            Assert.That(Object.FindFirstObjectByType<RunResultView>().AchievementsCard, Is.Null, "This run earned none.");
            LogAssert.NoUnexpectedReceived();
        }

        // Every told name at the notice's one size, the result's card in both its forms, and every filter's rows at their
        // smallest.
        [UnityTest, Timeout(120000)]
        public IEnumerator TheWordsFitInBothLanguages()
        {
            var problems = new List<string>();
            foreach (Language language in new[] { Language.English, Language.Turkish })
            {
                Loc.Override = language;
                Begin();
                yield return Load();
                var toast = Object.FindFirstObjectByType<AchievementToastView>();
                foreach (AchievementDefinition d in AchievementLive.All())
                {
                    string line = Loc.Format("achievement.toast_more", "Achievement: {name} +{n}", ("name", AchievementWords.Name(d.Id)), ("n", 9));
                    float width = AchievementUi.WidthOf(toast.Label, line) + AchievementToastView.TextLeft + AchievementToastView.TextRight;
                    if (width > AchievementToastView.MaxWidth)
                        problems.Add($"{language}: the notice \"{line}\" is {width:0} wide");
                }
                OnAPhone("Result Panel", Shortest);
                yield return EndRun();
                var result = Object.FindFirstObjectByType<RunResultView>();
                Assert.That(result.AchievementsCardIsLine, Is.False);
                TurkishScreensTests.Check(result.AchievementsCard.transform, language + " card", problems);
                var forge = Object.FindFirstObjectByType<RelicForgeView>();
                forge.Open();
                TurkishScreensTests.Check(forge.AchievementsEntry.transform, language + " plate", problems);
                forge.Achievements.Open(null);
                for (int chip = 0; chip < forge.Achievements.Page.Chips.Count; chip++)
                {
                    yield return new WaitForSecondsRealtime(.3f);
                    Tap(forge.Achievements.ChipButton(chip));
                    TurkishScreensTests.Check(GameObject.Find(AchievementsView.CanvasName).transform, language + " page " + chip, problems);
                }
                TurkishScreensTests.AssertNoKeyShows();
                yield return Leave();

                Begin();
                yield return Load();
                OnAPhone("Result Panel", TooShortForBadges);
                yield return EndRun();
                result = Object.FindFirstObjectByType<RunResultView>();
                Assert.That(result.AchievementsCardIsLine, Is.True);
                TurkishScreensTests.Check(result.AchievementsCard.transform, language + " line", problems);
                yield return Leave();
            }
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            LogAssert.NoUnexpectedReceived();
        }

        // The card inside the ledger, clear of what stands above and below it.
        internal static void AssertCardStandsClear(RunResultView result)
        {
            Canvas.ForceUpdateCanvases();
            var card = (RectTransform)result.AchievementsCard.transform;
            Rect box = Box(card);
            Transform safe = card.parent;
            Rect surface = Box((RectTransform)safe.Find("Result Surface"));
            Assert.That(box.yMin >= surface.yMin && box.yMax <= surface.yMax && box.xMin >= surface.xMin && box.xMax <= surface.xMax, Is.True);
            foreach (string name in new[] { "Result Title", "Cause Label", "Progress Label", "Result Gold Label", "Result Divider", "Build Label",
                         "Forge Hint Label", "Restart Button", "Forge Button", RunResultView.OfferButtonName, RunResultView.PortraitName })
            {
                Transform part = safe.Find(name);
                if (part != null && part.gameObject.activeSelf)
                    Assert.That(box.Overlaps(Box((RectTransform)part)), Is.False, name);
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
