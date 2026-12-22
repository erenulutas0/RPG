using System;
using System.Collections.Generic;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Monetisation;
using UnityEngine;
using UnityEngine.UI;
using Box = Cryptforge.UI.ResumeOfferLayout.Box;

namespace Cryptforge.UI
{
    // The settings page (docs/59 section 9, development/settings.txt), over the pause overlay or the map choice: the sound row,
    // the language, the skip of reward videos, the privacy policy, the credits, "Delete my data" and the version. An entry this
    // build does not have is left out and the rest close up. The rows are the views the pause overlay shows without the switch.
    // SettingsFlow decides what a press does, SettingsLayout where everything stands, SettingsText the words, DataEraser deletes.
    // One a scene, built the first time it opens.
    [AddComponentMenu("")]
    public sealed class SettingsView : MonoBehaviour
    {
        public const string CanvasName = "Settings Canvas";
        public const string EntryName = "Settings Button";
        // Over the map choice (100) and the resume offer (105), under the arena (110) and the save's notices (120).
        public const int SortingOrder = 106;

        private static readonly Color Warning = new Color32(236, 140, 120, 255);

        private readonly SettingsFlow _flow = new SettingsFlow();
        private CombatSetup _setup;
        private Font _font;
        private Action _closed;
        private PageShell _shell;
        private GameObject _page;
        private GameObject _question;
        private ScrollRect _credits;
        private SettingsLayout.Entries _entries;
        private Text _note;
        private Text _deleteLabel;
        private RectTransform _rule;
        private RectTransform _version;
        private RectTransform _plate;
        private Text _questionTitle;
        private Text _questionDetail;
        private Text _bought;
        private Text _confirmLabel;
        private Text _keepLabel;
        private readonly List<Text> _creditLines = new List<Text>();
        private float _fitted;
        private bool _taking;

        public bool IsOpen => _flow.Screen != SettingsScreen.Closed;
        public SettingsScreen Screen => _flow.Screen;
        // For tests and captures. Null: this build has no such entry.
        public GameObject Panel => _shell?.Canvas;
        public Button BackButton => _shell?.Back;
        public SoundSettingsView SoundSettings { get; private set; }
        public LanguageToggleView LanguageToggle { get; private set; }
        public SkipVideosButton SkipVideos { get; private set; }
        public Button PrivacyLink { get; private set; }
        public Button CreditsButton { get; private set; }
        public Button DeleteButton { get; private set; }
        public Button ConfirmButton { get; private set; }
        public Button KeepButton { get; private set; }
        public string TitleText => _shell != null ? _shell.Title.text : string.Empty;
        public string VersionText => _version != null ? _version.GetComponent<Text>().text : string.Empty;
        // Why the deletion is closed; empty while it is open.
        public string NoteText => _note != null && _note.gameObject.activeSelf ? _note.text : string.Empty;
        public string QuestionText => _questionTitle != null ? _questionTitle.text : string.Empty;
        internal ScrollRect CreditsScroll => _credits;

        // The Settings button on a host's screen, placed by the rect given; the host gates it like its other buttons. closed runs
        // when the page has closed, for the host's own input delay.
        internal static Button AddEntry(CombatSetup setup, RectTransform parent, Text labelStyle, int fontSize, Vector2 anchorMin,
            Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta, Action closed)
        {
            Button button = LanguageToggleView.PlateButton(parent, EntryName, labelStyle, fontSize, anchorMin, anchorMax, pivot,
                anchoredPosition, sizeDelta, out Text label);
            LocalisedLabel.Bind(label, () => SettingsText.Title);
            button.onClick.AddListener(() =>
            {
                if (button.interactable)
                    On(setup).Open(label.font, closed);
            });
            return button;
        }

        private static SettingsView On(CombatSetup setup)
        {
            if (!setup.TryGetComponent(out SettingsView view))
            {
                view = setup.gameObject.AddComponent<SettingsView>();
                view._setup = setup;
            }
            return view;
        }

        private void Open(Font font, Action closed)
        {
            if (IsOpen)
                return;
            _font = font;
            _closed = closed;
            if (_shell == null)
                Build();
            _shell.Canvas.SetActive(true);
            _flow.Open(_setup.IsChoosingMap, Time.frameCount);
            StopListening();
            Loc.Changed += Refresh;
            // Behind the scaler's own, which it adds each time its canvas is switched on.
            Canvas.preWillRenderCanvases += FitBeforeDrawing;
            Refresh();
        }

        private void Press(SettingsButton button) =>
            Carry(_flow.Press(button, Time.unscaledTime, Time.frameCount));

        // The phone's back button (Escape): one screen back.
        public void PressBack()
        {
            if (IsOpen)
                Carry(_flow.Back(Time.frameCount));
        }

        private void Carry(SettingsStep step)
        {
            if (step == SettingsStep.Erase)
                step = _flow.Erased(DataEraser.Erase().Count == 0, Time.frameCount);
            Refresh();
            if (step == SettingsStep.Reload)
            {
                _setup.RestartRun();
            }
            else if (step == SettingsStep.Close)
            {
                StopListening();
                _shell.Canvas.SetActive(false);
                _closed?.Invoke();
            }
        }

        // The screen that stands now, its words and which of its buttons take a press.
        private void Refresh()
        {
            SettingsScreen screen = _flow.Screen;
            bool question = screen == SettingsScreen.Question || screen == SettingsScreen.Failed;
            _shell.Title.text = screen == SettingsScreen.Credits ? SettingsText.Credits : SettingsText.Title;
            _page.SetActive(screen == SettingsScreen.Page);
            _question.SetActive(question);
            if (question)
            {
                _questionTitle.text = SettingsText.QuestionTitle(screen);
                _questionDetail.text = SettingsText.QuestionDetail(screen);
                _bought.gameObject.SetActive(screen == SettingsScreen.Question && _entries.Skip);
                _confirmLabel.text = SettingsText.Confirm(screen);
                _keepLabel.text = SettingsText.Keep(screen);
            }
            _note.gameObject.SetActive(!_flow.CanDelete);
            _deleteLabel.color = _flow.CanDelete ? Warning : AchievementUi.Muted;
            Fit(true);
            ShowCredits(screen == SettingsScreen.Credits);
            SetTaking(_flow.TakesPresses(Time.unscaledTime));
        }

        private void SetTaking(bool taking)
        {
            _taking = taking;
            _shell.Back.interactable = taking;
            if (SoundSettings != null)
                SoundSettings.SetInputEnabled(taking);
            LanguageToggle.Button.interactable = taking;
            if (SkipVideos != null)
                SkipVideos.SetInputEnabled(taking);
            if (PrivacyLink != null)
                PrivacyLink.interactable = taking;
            CreditsButton.interactable = taking;
            DeleteButton.interactable = taking && _flow.CanDelete;
            ConfirmButton.interactable = taking;
            // A click counts when the finger lifts: one that came down inside the delay must not have found the yes under it.
            ConfirmButton.targetGraphic.raycastTarget = taking;
            KeepButton.interactable = taking;
        }

        private void Update()
        {
            if (!IsOpen)
                return;
            float now = Time.unscaledTime;
            _flow.Tick(now, Time.frameCount);
            if (_flow.TakesPresses(now) != _taking)
                SetTaking(!_taking);
            if (Input.GetKeyDown(KeyCode.Escape))
                PressBack();
        }

        // Just before the canvases are drawn, after CanvasScaler's own handler of the same event, as the resume offer: a canvas
        // built in code stands at a scale of 1 until then, and a page fitted in LateUpdate would be drawn once for that scale.
        private void FitBeforeDrawing()
        {
            if (IsOpen)
                Fit(false);
        }

        private void StopListening()
        {
            Loc.Changed -= Refresh;
            Canvas.preWillRenderCanvases -= FitBeforeDrawing;
        }

        // Back in the app, the stray tap that brought the player back presses nothing: PauseView's rule.
        private void OnApplicationPause(bool paused)
        {
            if (!paused)
                HoldOnReturn();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused)
                HoldOnReturn();
        }

        private void HoldOnReturn()
        {
            if (!IsOpen)
                return;
            _flow.Hold(Time.frameCount);
            SetTaking(false);
        }

        // The foot's parts and the question hung from the surface's height as it measures now.
        private void Fit(bool always)
        {
            float height = _shell.Surface.rect.height;
            if (height <= 0f || !always && Mathf.Approximately(height, _fitted))
                return;
            _fitted = height;
            Place(_version, SettingsLayout.Version(height));
            Place((RectTransform)DeleteButton.transform, SettingsLayout.Delete(height));
            Place(_note.rectTransform, SettingsLayout.Note(height));
            Place(_rule, SettingsLayout.Rule(height, !_flow.CanDelete));
            Place(_plate, SettingsLayout.Plate(height));
            Place((RectTransform)KeepButton.transform, SettingsLayout.Keep(height));
        }

        // ---- Building. ----

        private void Build()
        {
            _shell = new PageShell(this, CanvasName, "Settings", SortingOrder, LanguageToggleView.Screens(), _font);
            ShortScreenFit.On(_shell.Title, SettingsLayout.MinHeight + 2f * PageLayout.End);
            _shell.Back.onClick.AddListener(() => Press(SettingsButton.Back));
            TouchArea.Grow(_shell.Back.targetGraphic, SettingsLayout.BackRoom);
            _entries = new SettingsLayout.Entries(_setup.Sound != null, MonetisationRuntime.SkipOnSale, PrivacyPolicy.IsPublished);
            BuildPage();
            BuildQuestion();
        }

        private void BuildPage()
        {
            RectTransform page = Group("Settings Page");
            _page = page.gameObject;
            Vector2 corner = new Vector2(0f, 1f);
            Text style = _shell.Title;
            if (_entries.Sound)
                SoundSettings = SoundSettingsView.Create(page, style, 44, corner, corner, corner, At(SettingsLayout.Sound), SizeOf(SettingsLayout.Sound));
            Box language = SettingsLayout.Language(_entries);
            LanguageToggle = LanguageToggleView.Create(page, style, 48, corner, corner, corner, At(language), SizeOf(language));
            if (_entries.Skip)
            {
                Box skip = SettingsLayout.Skip(_entries);
                SkipVideos = SkipVideosButton.Create(page, SkipVideosButton.ObjectName, style, 40, true, corner, corner, corner, At(skip), SizeOf(skip));
            }
            if (_entries.Privacy)
            {
                PrivacyLink = Link(page, PauseView.PrivacyLinkName, SettingsLayout.Privacy(_entries), () => PauseView.PrivacyCaption);
                PrivacyLink.onClick.AddListener(PauseView.OpenPrivacyPolicy);
            }
            CreditsButton = Link(page, "Settings Credits", SettingsLayout.Credits(_entries), () => SettingsText.Credits);
            CreditsButton.onClick.AddListener(() => Press(SettingsButton.Credits));

            _rule = Rule(page);
            _note = AchievementUi.Label(page, "Settings Delete Note", _font, 30, 24, TextAnchor.LowerCenter, AchievementUi.Muted);
            LocalisedLabel.Bind(_note, () => SettingsText.DeleteClosed);
            DeleteButton = _shell.MakeButton(page, "Settings Delete", 40, out _deleteLabel);
            LocalisedLabel.Bind(_deleteLabel, () => SettingsText.Delete);
            DeleteButton.onClick.AddListener(() => Press(SettingsButton.Delete));
            Text version = AchievementUi.Label(page, "Settings Version", _font, 28, 22, TextAnchor.MiddleCenter, AchievementUi.Muted);
            LocalisedLabel.Bind(version, () => SettingsText.Version(Application.version));
            _version = version.rectTransform;
        }

        private void BuildQuestion()
        {
            RectTransform question = Group("Settings Question");
            _question = question.gameObject;
            var screens = LanguageToggleView.Screens();
            Image plate = AchievementUi.Part(question, "Settings Question Plate");
            AchievementUi.Dress(plate, screens != null ? screens.PausePlate : null, AchievementUi.Smoke);
            _plate = plate.rectTransform;
            _questionTitle = AchievementUi.Label(_plate, "Settings Question Title", _font, 46, 32, TextAnchor.MiddleCenter,
                AchievementUi.Bright, FontStyle.Bold);
            Place(_questionTitle.rectTransform, SettingsLayout.QuestionTitle);
            _questionDetail = AchievementUi.Label(_plate, "Settings Question Detail", _font, 36, 28, TextAnchor.MiddleCenter, AchievementUi.Bright);
            Place(_questionDetail.rectTransform, SettingsLayout.QuestionDetail);
            _bought = AchievementUi.Label(_plate, "Settings Question Bought", _font, 30, 24, TextAnchor.MiddleCenter, AchievementUi.Muted);
            LocalisedLabel.Bind(_bought, () => SettingsText.Bought);
            Place(_bought.rectTransform, SettingsLayout.QuestionBought);
            Place(Rule(_plate), SettingsLayout.QuestionRule);
            ConfirmButton = _shell.MakeButton(_plate, "Settings Delete Confirm", 40, out _confirmLabel);
            _confirmLabel.color = Warning;
            Place((RectTransform)ConfirmButton.transform, SettingsLayout.Confirm);
            ConfirmButton.onClick.AddListener(() => Press(SettingsButton.Confirm));
            KeepButton = _shell.MakeButton(question, "Settings Keep", 42, out _keepLabel, true);
            KeepButton.onClick.AddListener(() => Press(SettingsButton.Keep));
        }

        // The credits: a line of the game's own and the licences under it, built on the first look and measured again on each -
        // the language or the canvas may have changed.
        private void ShowCredits(bool shown)
        {
            if (_credits == null)
            {
                if (!shown)
                    return;
                _credits = _shell.AddList("Credits List", "Credits");
                AchievementUi.Stretch(_credits.viewport, PageLayout.Inset, PageLayout.Inset, PageLayout.Inset,
                    PageLayout.TitleTop + PageLayout.TitleHeight + 40f);
                Text intro = Line("Intro", 32, AchievementUi.Bright, FontStyle.Normal, string.Empty);
                LocalisedLabel.Bind(intro, () => SettingsText.CreditsIntro);
                var file = Resources.Load<TextAsset>(CreditsText.Resource);
                foreach (KeyValuePair<string, string> block in CreditsText.Blocks(file != null ? file.text : null))
                {
                    Line("Name", 32, AchievementUi.Gold, FontStyle.Bold, block.Key);
                    Line("Text", 26, AchievementUi.Muted, FontStyle.Normal, block.Value);
                }
                if (file != null)
                    Resources.UnloadAsset(file);
            }
            bool opened = shown && !_credits.gameObject.activeSelf || _credits.content.sizeDelta.y <= 0f;
            _credits.gameObject.SetActive(shown);
            if (!shown)
                return;
            // Placed now, so the labels measure their real width.
            Canvas.ForceUpdateCanvases();
            float top = 0f;
            for (int i = 0; i < _creditLines.Count; i++)
            {
                Text line = _creditLines[i];
                if (line.fontStyle == FontStyle.Bold)
                    top += 34f;
                AchievementUi.Band(line.rectTransform, 0f, top, 0f, 40f);
                float height = Mathf.Ceil(line.preferredHeight) + 2f;
                AchievementUi.Band(line.rectTransform, 0f, top, 0f, height);
                top += height + 8f;
            }
            _credits.content.sizeDelta = new Vector2(0f, top + 40f);
            if (opened)
                _credits.verticalNormalizedPosition = 1f;
        }

        private Text Line(string name, int size, Color colour, FontStyle style, string words)
        {
            Text line = AchievementUi.Label(_credits.content, "Settings Credits " + name, _font, size, size, TextAnchor.UpperLeft, colour, style);
            line.verticalOverflow = VerticalWrapMode.Overflow;
            line.supportRichText = false;
            line.text = words;
            _creditLines.Add(line);
            return line;
        }

        private RectTransform Group(string name)
        {
            var group = new GameObject(name, typeof(RectTransform));
            group.layer = _shell.Canvas.layer;
            var rect = (RectTransform)group.transform;
            rect.SetParent(_shell.Surface, false);
            AchievementUi.Stretch(rect, 0f, 0f, 0f, 0f);
            return rect;
        }

        private Button Link(RectTransform parent, string name, Box box, Func<string> words)
        {
            var corner = new Vector2(0f, 1f);
            Button button = LanguageToggleView.PlateButton(parent, name, _shell.Title, 34, corner, corner, corner, At(box), SizeOf(box),
                out Text label);
            LocalisedLabel.Bind(label, words);
            return button;
        }

        private RectTransform Rule(Transform parent)
        {
            var screens = LanguageToggleView.Screens();
            Image rule = AchievementUi.Part(parent, parent.name + " Rule");
            AchievementUi.Dress(rule, screens != null ? screens.Rule : null, new Color32(92, 70, 38, 255));
            return rule.rectTransform;
        }

        private static Vector2 At(Box box) => new Vector2(box.X, -box.Y);
        private static Vector2 SizeOf(Box box) => new Vector2(box.Width, box.Height);
        private static void Place(RectTransform rect, Box box) => AchievementUi.Place(rect, box.X, box.Y, box.Width, box.Height);

        private void OnDestroy()
        {
            StopListening();
            if (_shell != null && _shell.Canvas != null)
                Destroy(_shell.Canvas);
        }
    }
}
