using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Monetisation;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The HUD pause button and the pause overlay. The button shows only while the player can pause (a live run with no
    // choice open); the overlay follows RunPause, so leaving the app also shows it on return. The overlay is the game's
    // settings for now: the language toggle stands between Resume and the hint (docs/60), and "Skip reward videos" (docs/58
    // 7.4, the store's one product) above it, as low key. With development/settings.txt all of them stand on the settings page
    // (SettingsView) instead, and one Settings button takes the toggle's place.
    public sealed class PauseView : MonoBehaviour
    {
        public const string PrivacyLinkName = "Privacy Policy Link";
        // The toggle under Resume: this far above its top edge, this tall, this much narrower on each side.
        private const float LanguageGap = 64f;
        private const float LanguageHeight = 140f;
        private const float LanguageInset = 160f;
        private const int LanguageFontSize = 48;
        // The skip's entry above the toggle: this far above its top edge, this tall, as narrow.
        private const float SkipGap = 24f;
        private const float SkipHeight = 120f;
        private const int SkipFontSize = 44;
        // The privacy policy's entry under Resume, or under the sound row when there is one: this far below its foot, this
        // tall, as narrow as the others.
        private const float PrivacyGap = 24f;
        private const float PrivacyHeight = 100f;
        private const int PrivacyFontSize = 36;
        // The sound row (docs/85), only with development/sound.txt: under Resume, where the overlay is empty.
        private const float SoundGap = 32f;
        private const float SoundHeight = 120f;
        private const int SoundFontSize = 44;
        [SerializeField] private CombatSetup _setup;
        [SerializeField] private PrototypeTextDefinition _text;
        [SerializeField] private Button _pauseButton;
        [SerializeField] private Text _pauseButtonLabel;
        [SerializeField] private GameObject _panel;
        [SerializeField] private Text _titleLabel;
        [SerializeField] private Text _hintLabel;
        [SerializeField] private Button _resumeButton;
        [SerializeField] private Text _resumeLabel;
        [SerializeField, Min(0f)] private float _inputDelay = 0.3f;
        private float _inputEnabledAt;
        private bool _awaitingInputDelay;
        // The delay is stamped again on the next Update (HoldInputOnReturn).
        private bool _restampDelay;
        private bool _subscribed;
        private LanguageToggleView _language;
        private SkipVideosButton _skip;
        private Button _privacy;
        private SoundSettingsView _sound;
        private Button _settings;

        public bool IsOpen => _panel != null && _panel.activeSelf;
        // The language toggle on the overlay, for tests and captures.
        public LanguageToggleView LanguageToggle => _language;
        // "Skip reward videos" on the overlay, for tests and captures; null in a build whose store sells nothing.
        public SkipVideosButton SkipVideos => _skip;
        // "Privacy policy" on the overlay, for tests and captures; null until the policy is published (PrivacyPolicy).
        public Button PrivacyLink => _privacy;
        // The sound row, null without a SoundStage; for tests and captures.
        public SoundSettingsView SoundSettings => _sound;
        // The Settings button, null without development/settings.txt; for tests and captures.
        public Button SettingsButton => _settings;

        private void Start()
        {
            if (_setup == null || _setup.Pause == null || _setup.Run == null || _text == null || _pauseButton == null ||
                _pauseButtonLabel == null || _panel == null || _titleLabel == null || _hintLabel == null ||
                _resumeButton == null || _resumeLabel == null)
            {
                Debug.LogError("PauseView is missing a scene or content reference.", this);
                enabled = false;
                return;
            }

            LocalisedLabel.Bind(_pauseButtonLabel, () => _text.PauseButtonLabel);
            LocalisedLabel.Bind(_titleLabel, () => _text.PauseTitle);
            LocalisedLabel.Bind(_hintLabel, () => _text.PauseHint);
            LocalisedLabel.Bind(_resumeLabel, () => _text.ResumeLabel);
            BuildLanguageToggle();
            TouchArea.Grow(_pauseButton.GetComponent<Graphic>(), HudLayout.PauseRoom);
            ShortScreenFit.On(this, HudLayout.PauseHeight);
            _panel.SetActive(false);
            _pauseButton.onClick.AddListener(OnPause);
            _resumeButton.onClick.AddListener(OnResume);
            _setup.Pause.Changed += Refresh;
            _setup.Run.Ended += Refresh;
            _subscribed = true;
            Refresh();
        }

        // Under Resume, in the resume button's parent and frame (bottom-anchored on the overlay's safe area), narrower and
        // lower-key, so Resume stays the overlay's first answer.
        private void BuildLanguageToggle()
        {
            var resume = (RectTransform)_resumeButton.transform;
            if (resume.parent is not RectTransform parent)
                return;
            var place = new Vector2(resume.anchoredPosition.x, resume.anchoredPosition.y + resume.sizeDelta.y + LanguageGap);
            var size = new Vector2(resume.sizeDelta.x - 2f * LanguageInset, LanguageHeight);
            if (DevelopmentStart.Settings())
            {
                // Back from the page the overlay's delay runs again: Back's second tap must not reach what is under it.
                _settings = SettingsView.AddEntry(_setup, parent, _resumeLabel, LanguageFontSize, resume.anchorMin, resume.anchorMax,
                    resume.pivot, place, size, () => HoldInput(true));
                return;
            }
            _language = LanguageToggleView.Create(parent, _resumeLabel, LanguageFontSize, resume.anchorMin, resume.anchorMax,
                resume.pivot, place, size);
            // Before the store's early return below: a release build has the sound row too, once sound ships.
            if (_setup.Sound != null)
                _sound = SoundSettingsView.Create(parent, _resumeLabel, SoundFontSize, resume.anchorMin, resume.anchorMax,
                    resume.pivot, new Vector2(resume.anchoredPosition.x, resume.anchoredPosition.y - SoundGap - SoundHeight),
                    new Vector2(resume.sizeDelta.x, SoundHeight));
            BuildPrivacyLink(parent, resume);
            // A store that sells nothing (a release build until the SDK comes) has no entry.
            if (!MonetisationRuntime.SkipOnSale)
                return;
            // The settings' other entry, on the same plate and as wide, above the toggle and under the hint.
            float skipY = resume.anchoredPosition.y + resume.sizeDelta.y + LanguageGap + LanguageHeight + SkipGap;
            _skip = SkipVideosButton.Create(parent, SkipVideosButton.ObjectName, _resumeLabel, SkipFontSize, true,
                resume.anchorMin, resume.anchorMax, resume.pivot, new Vector2(resume.anchoredPosition.x, skipY),
                new Vector2(resume.sizeDelta.x - 2f * LanguageInset, SkipHeight));
        }

        // Google Play wants the policy reachable inside the app as well as on the store page (docs/59 section 7). The page
        // opens in the phone's browser, so the game needs no network permission for it.
        private void BuildPrivacyLink(RectTransform parent, RectTransform resume)
        {
            if (!PrivacyPolicy.IsPublished)
                return;
            float above = resume.anchoredPosition.y - (_sound != null ? SoundGap + SoundHeight : 0f);
            _privacy = LanguageToggleView.PlateButton(parent, PrivacyLinkName, _resumeLabel, PrivacyFontSize, resume.anchorMin,
                resume.anchorMax, resume.pivot, new Vector2(resume.anchoredPosition.x, above - PrivacyGap - PrivacyHeight),
                new Vector2(resume.sizeDelta.x - 2f * LanguageInset, PrivacyHeight), out Text label);
            LocalisedLabel.Bind(label, () => PrivacyCaption);
            _privacy.onClick.AddListener(OpenPrivacyPolicy);
        }

        internal static string PrivacyCaption => Loc.Text("settings.privacy_policy", "Privacy policy");

        // The one place that leaves the game for a page (ReleaseSurfaceTests); the settings page opens it here too.
        internal static void OpenPrivacyPolicy() => Application.OpenURL(PrivacyPolicy.Url);

        private void Refresh()
        {
            bool paused = _setup.Pause.IsPlayerPaused;
            if (paused != _panel.activeSelf)
            {
                _panel.SetActive(paused);
                // A tap that lands as the overlay appears, for example on returning to the app, cannot resume at once.
                HoldInput(paused);
            }
            _pauseButton.gameObject.SetActive(_setup.Pause.CanPause);
        }

        // The overlay's buttons take no tap until the input delay has run, counted from now when awaiting.
        private void HoldInput(bool awaiting)
        {
            _resumeButton.interactable = false;
            if (_language != null)
                _language.Button.interactable = false;
            if (_skip != null)
                _skip.SetInputEnabled(false);
            if (_privacy != null)
                _privacy.interactable = false;
            if (_sound != null)
                _sound.SetInputEnabled(false);
            if (_settings != null)
                _settings.interactable = false;
            _inputEnabledAt = Time.unscaledTime + _inputDelay;
            _awaitingInputDelay = awaiting;
            _restampDelay = false;
        }

        // Back in the app with the overlay open, its delay runs again. The one started as the app left (OnApplicationPause
        // (true) opens the overlay) ran out in the background, where unscaled time jumps, so the stray tap that brings the
        // player back (a call's end button) resumed at once.
        private void OnApplicationPause(bool paused)
        {
            if (!paused)
                HoldInputOnReturn();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused)
                HoldInputOnReturn();
        }

        private void HoldInputOnReturn()
        {
            if (!_subscribed || !IsOpen)
                return;
            HoldInput(true);
            // The frame's clock may not have caught up with the time away yet: the delay counts from the first frame back.
            _restampDelay = true;
        }

        private void Update()
        {
            if (!_awaitingInputDelay)
                return;
            if (_restampDelay)
            {
                _restampDelay = false;
                _inputEnabledAt = Time.unscaledTime + _inputDelay;
                return;
            }
            if (Time.unscaledTime < _inputEnabledAt)
                return;

            _awaitingInputDelay = false;
            _resumeButton.interactable = true;
            if (_language != null)
                _language.Button.interactable = true;
            if (_skip != null)
                _skip.SetInputEnabled(true);
            if (_privacy != null)
                _privacy.interactable = true;
            if (_sound != null)
                _sound.SetInputEnabled(true);
            if (_settings != null)
                _settings.interactable = true;
        }

        private void OnPause() => _setup.Pause.TryPause();

        private void OnResume()
        {
            if (_awaitingInputDelay || !_resumeButton.interactable)
                return;

            _setup.Pause.TryResume();
        }

        private void OnDestroy()
        {
            if (!_subscribed)
                return;

            _setup.Pause.Changed -= Refresh;
            _setup.Run.Ended -= Refresh;
            if (_pauseButton != null)
                _pauseButton.onClick.RemoveListener(OnPause);
            if (_resumeButton != null)
                _resumeButton.onClick.RemoveListener(OnResume);
        }
    }
}
