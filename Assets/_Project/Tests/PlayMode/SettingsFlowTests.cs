using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Analytics;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Monetisation;
using Cryptforge.Progression;
using Cryptforge.Save;
using Cryptforge.Sound;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // docs/59 section 9 in the scene (development/settings.txt): the button in the toggle's place on both screens, the page and
    // what stands on it, and "Delete my data" from the map choice to a first launch, with nothing of the old game written back.
    // SettingsPageTests and SavedDataTests hold the rules without a scene.
    public sealed class SettingsFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";

        private CombatSetup _setup;
        private Language? _language;
        private readonly Dictionary<string, object> _preferences = new Dictionary<string, object>();

        // The developer's own choices are put back: the deletion takes the real PlayerPrefs' keys.
        [SetUp]
        public void Begin()
        {
            _language = Loc.Override;
            Loc.Override = Language.Turkish;
            _preferences.Clear();
            foreach (string key in SavedData.PreferenceKeys)
            {
                if (!PlayerPrefs.HasKey(key))
                    continue;
                if (key == LocalisationRuntime.LanguageKey)
                    _preferences[key] = PlayerPrefs.GetString(key);
                else
                    _preferences[key] = PlayerPrefs.GetInt(key);
            }
            Time.timeScale = 1f;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            foreach (string key in SavedData.PreferenceKeys)
            {
                PlayerPrefs.DeleteKey(key);
                if (!_preferences.TryGetValue(key, out object value))
                    continue;
                if (value is string text)
                    PlayerPrefs.SetString(key, text);
                else
                    PlayerPrefs.SetInt(key, (int)value);
            }
            Loc.Override = _language;
            PrivacyPolicy.UrlOverride = null;
            SoundStage.OutputOverride = null;
            Time.timeScale = 1f;
            RunStartRequest.Clear();
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Settings cleanup " + Guid.NewGuid().ToString("N")));
            if (scene.path == ScenePath)
                yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        private IEnumerator Load(bool settings, bool mapChoice, PlayerProfile profile = null)
        {
            TestProfile.Begin(profile ?? new PlayerProfile(20000, null, null, 3));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            if (settings)
                File.WriteAllText(DevelopmentStart.SettingsPath, "on");
            if (mapChoice)
                File.Delete(DevelopmentStart.MapChoicePath);
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
        }

        private static IEnumerator AfterTheDelay()
        {
            float ready = Time.realtimeSinceStartup + PressDelay.Seconds + .25f;
            while (Time.realtimeSinceStartup < ready)
                yield return null;
        }

        private IEnumerator OpenFromTheMapChoice()
        {
            yield return AfterTheDelay();
            var maps = Object.FindFirstObjectByType<MapChoiceView>();
            Assert.That(maps.SettingsButton.interactable, Is.True);
            maps.SettingsButton.onClick.Invoke();
        }

        // The page at a phone's size: the batch run's own window is a landscape one, far shorter than any phone.
        private static RectTransform OnAPhone(SettingsView page)
        {
            var safe = (RectTransform)page.Panel.transform.Find("Settings Safe Area");
            Assert.That(safe, Is.Not.Null);
            if (safe.TryGetComponent(out SafeAreaFitter fitter))
                Object.DestroyImmediate(fitter);
            safe.anchorMin = safe.anchorMax = new Vector2(.5f, .5f);
            safe.sizeDelta = new Vector2(1080f, 1920f);
            Canvas.ForceUpdateCanvases();
            return safe;
        }

        // Whether a finger down on the button's middle finds it. The canvas is the screen's own (overlay), so its corners are
        // pixels. The raycaster answers only on the screen, so the page is moved until the button stands in its middle.
        private static bool IsUnderAFinger(RectTransform safe, Button button)
        {
            Vector3 stood = safe.position;
            safe.position += new Vector3(Screen.width / 2f, Screen.height / 2f) - (Vector3)Box(button).center;
            Canvas.ForceUpdateCanvases();
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Box(button).center }, hits);
            safe.position = stood;
            Canvas.ForceUpdateCanvases();
            return hits.Any(hit => hit.gameObject.transform.IsChildOf(button.transform));
        }

        private static Rect Box(Component part)
        {
            var corners = new Vector3[4];
            ((RectTransform)part.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator WithoutTheFileEveryScreenStaysAsItIs()
        {
            yield return Load(false, true);
            var maps = Object.FindFirstObjectByType<MapChoiceView>();
            Assert.That((maps.SettingsButton == null, maps.LanguageToggle != null), Is.EqualTo((true, true)));
            var pause = Object.FindFirstObjectByType<PauseView>(FindObjectsInactive.Include);
            Assert.That((pause.SettingsButton == null, pause.LanguageToggle != null, pause.SkipVideos != null), Is.EqualTo((true, true, true)));
            Assert.That(_setup.GetComponent<SettingsView>(), Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ThePauseOverlayHasOneButtonAndTheRowsStandOnThePage()
        {
            PrivacyPolicy.UrlOverride = "https://example.com/privacy";
            yield return Load(true, false);
            var pause = Object.FindFirstObjectByType<PauseView>();
            Assert.That(_setup.Pause.TryPause(), Is.True);
            yield return null;
            Assert.That((pause.LanguageToggle == null, pause.SkipVideos == null, pause.PrivacyLink == null, pause.SoundSettings == null),
                Is.EqualTo((true, true, true, true)));
            Assert.That(pause.SettingsButton.GetComponentInChildren<Text>().text, Is.EqualTo("Ayarlar"));
            Assert.That(pause.SettingsButton.interactable, Is.False, "Held as Resume is while the overlay opens.");
            yield return AfterTheDelay();
            pause.SettingsButton.onClick.Invoke();

            var page = _setup.GetComponent<SettingsView>();
            OnAPhone(page);
            Assert.That((page.Screen, page.TitleText), Is.EqualTo((SettingsScreen.Page, "Ayarlar")));
            Assert.That(page.BackButton.interactable, Is.False, "The page's own delay.");
            yield return AfterTheDelay();
            Assert.That(page.SoundSettings, Is.Null, "No sound in this build, and no row.");
            Assert.That((page.SkipVideos != null, page.PrivacyLink != null), Is.EqualTo((true, true)));
            Assert.That(page.VersionText, Is.EqualTo("Sürüm " + Application.version));
            Assert.That((page.DeleteButton.interactable, page.NoteText.Length > 0), Is.EqualTo((false, true)));
            page.DeleteButton.onClick.Invoke();
            Assert.That(page.Screen, Is.EqualTo(SettingsScreen.Page), "Closed during a run.");

            // Nothing over anything, all of it on the page, every word whole, in both languages.
            var problems = new List<string>();
            foreach (Language language in new[] { Language.Turkish, Language.English })
            {
                Loc.Override = language;
                yield return null;
                Canvas.ForceUpdateCanvases();
                TurkishScreensTests.Check(page.Panel.transform, "Settings " + language, problems);
                TurkishScreensTests.AssertNoKeyShows();
            }
            Button[] buttons = page.Panel.GetComponentsInChildren<Button>();
            foreach (Button a in buttons)
                foreach (Button b in buttons)
                    if (a != b && Box(a).Overlaps(Box(b)))
                        problems.Add(a.name + " over " + b.name);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));

            // Back: the overlay again, its own delay begun.
            page.BackButton.onClick.Invoke();
            Assert.That((page.IsOpen, page.Panel.activeSelf, _setup.Pause.IsPlayerPaused), Is.EqualTo((false, false, true)));
            Assert.That(pause.SettingsButton.interactable, Is.False);
            yield return AfterTheDelay();
            Assert.That(pause.SettingsButton.interactable, Is.True);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheLanguageAndTheCreditsWorkOnThePage()
        {
            Loc.Override = null;
            Language chosen = Loc.Chosen;
            Loc.SetLanguage(Language.English);
            try
            {
                yield return Load(true, true);
                yield return OpenFromTheMapChoice();
                var page = _setup.GetComponent<SettingsView>();
                OnAPhone(page);
                yield return AfterTheDelay();
                Assert.That(page.NoteText, Is.Empty);
                Assert.That(page.DeleteButton.interactable, Is.True);
                page.LanguageToggle.Button.onClick.Invoke();
                Assert.That((page.TitleText, PlayerPrefs.GetString(LocalisationRuntime.LanguageKey)), Is.EqualTo(("Ayarlar", "tr")));

                page.CreditsButton.onClick.Invoke();
                Assert.That(page.Screen, Is.EqualTo(SettingsScreen.Credits));
                yield return null;
                ScrollRect scroll = page.CreditsScroll;
                Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height * 2f), "It scrolls.");
                float above = 0f;
                foreach (Text line in scroll.content.GetComponentsInChildren<Text>())
                {
                    Assert.That(line.text, Is.Not.Empty);
                    Assert.That(line.preferredHeight, Is.LessThanOrEqualTo(line.rectTransform.rect.height), line.text);
                    float top = -line.rectTransform.anchoredPosition.y;
                    Assert.That(top, Is.GreaterThanOrEqualTo(above));
                    above = top + line.rectTransform.rect.height;
                }
                Assert.That(above, Is.LessThanOrEqualTo(scroll.content.rect.height));
                page.PressBack();
                Assert.That(page.Screen, Is.EqualTo(SettingsScreen.Page));
                page.PressBack();
                Assert.That(page.IsOpen, Is.False);
                Assert.That(Object.FindFirstObjectByType<MapChoiceView>().SettingsButton.interactable, Is.False, "The choice's delay again.");
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Loc.SetLanguage(chosen);
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator DeletingStartsAFirstLaunchAndTheOldSceneWritesNothingBack()
        {
            yield return Load(true, true);
            CombatSetup old = _setup;
            PlayerProfile profile = old.Profile;
            // What a launch can hold: a profile a full disk refused, an arena, a ledger, telemetry's open file with lines waiting.
            new ArenaSaveStore(TestProfile.Folder).Save(new ArenaSaveStore(TestProfile.Folder).Load(7));
            MonetisationRuntime.LedgerStore.Save(MonetisationRuntime.LedgerStore.Load());
            UnsavedProfile.Hold(TestProfile.Folder, File.ReadAllText(Path.Combine(TestProfile.Folder, ProfileStore.FileName)), 40);
            TelemetrySession session = TelemetryRuntime.SessionFor(TelemetryLocation.Resolve());
            PlayerPrefs.SetInt(SoundRuntime.VolumeKey, 25);
            Assert.That(Directory.GetFiles(TelemetryLocation.Resolve()), Is.Not.Empty);

            yield return OpenFromTheMapChoice();
            var page = old.GetComponent<SettingsView>();
            RectTransform safe = OnAPhone(page);
            yield return AfterTheDelay();
            Rect delete = Box(page.DeleteButton);
            page.DeleteButton.onClick.Invoke();
            Assert.That((page.Screen, page.QuestionText), Is.EqualTo((SettingsScreen.Question, "Bütün verilerin silinsin mi?")));
            yield return null;
            Assert.That(Box(page.KeepButton).center.y, Is.EqualTo(delete.center.y).Within(1f), "The no stands where Delete was.");
            Assert.That(Box(page.ConfirmButton).Overlaps(delete), Is.False);
            // A click counts as the finger lifts: one that came down here inside the delay must not find the yes (docs/80 j7).
            Assert.That(IsUnderAFinger(safe, page.ConfirmButton), Is.False);
            page.ConfirmButton.onClick.Invoke();
            Assert.That(page.Screen, Is.EqualTo(SettingsScreen.Question), "Not inside the delay.");
            var problems = new List<string>();
            TurkishScreensTests.Check(page.Panel.transform, "The question", problems);
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
            yield return AfterTheDelay();
            Assert.That(IsUnderAFinger(safe, page.ConfirmButton), Is.True);
            page.ConfirmButton.onClick.Invoke();

            // The files are gone at once, and every hand the old scene still has writes nothing.
            Assert.That(SavedData.Files.Where(file => File.Exists(Path.Combine(TestProfile.Folder, file))), Is.Empty);
            Assert.That(PlayerPrefs.HasKey(SoundRuntime.VolumeKey), Is.False);
            Assert.That(UnsavedProfile.IsHeld, Is.False);
            profile.Deposit(5);
            old.SendMessage("OnApplicationPause", true);
            old.SendMessage("OnApplicationPause", false);
            session.Flush();
            Assert.That((TestProfile.HasSavedFile, UnsavedProfile.IsHeld), Is.EqualTo((false, false)));

            float deadline = Time.realtimeSinceStartup + 60f;
            while (old != null && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;
            _setup = Object.FindFirstObjectByType<CombatSetup>();
            Assert.That((_setup.Profile.Gold, _setup.Profile.DeepestFloorCleared), Is.EqualTo((0, 0)), "A first launch's profile.");
            Assert.That(File.Exists(DevelopmentStart.SettingsPath), Is.True, "The development switches stay.");
            Assert.That(File.Exists(Path.Combine(TestProfile.Folder, ArenaSaveStore.FileName)), Is.False);
            // The new launch's telemetry is its own: none of the old session's lines.
            MonetisationRuntime.Flush();
            string events = Path.Combine(TelemetryLocation.Resolve(), FileTelemetryStore.FileName);
            if (File.Exists(events))
                using (var reader = new StreamReader(new FileStream(events, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                    Assert.That(reader.ReadToEnd(), Does.Not.Contain(session.SessionId));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
