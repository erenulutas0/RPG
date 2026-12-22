using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The resume offer (docs/75 section 15, development/resume.txt; option A of ArtDirection/2026-12-17/resume-offer): a
    // full screen before the map choice. Three plates in one place, one shown at a time:
    //   - the offer: "Your climb was kept: floor N", the floor's picture and the hero's, the tier, the climb's floors as pips;
    //     under it New run (small) and Resume (large, the pause's word);
    //   - the question New run opens: what ending the climb loses and what stays, with End climb inside the plate. Resume has
    //     not moved;
    //   - the notice: why a kept climb could not go on, with one button.
    // ResumeOffer decides what shows and what a press does, ResumeOfferLayout where everything stands, ResumeOfferText the
    // words, CombatSetup.AnswerResumeOffer carries the answer out. Painted from the screens' set (ScreenArtSet) and the choice
    // cards' wells; plain colours without them. Everything is built once, as the scene loads, with the question's letters put
    // in the font then too (TextPrewarm), and a frame after that allocates nothing.
    public sealed class ResumeOfferView : MonoBehaviour
    {
        public const string CanvasName = "Resume Offer";
        // Over the map choice (MapChoiceView.SortingOrder, 100), under the arena (110) and the save's notices (120).
        public const int SortingOrder = 105;

        private static readonly Color Dim = new Color(.02f, .02f, .04f, .94f);
        private static readonly Color PlateColour = new Color(.09f, .08f, .11f, .97f);
        private static readonly Color PrimaryColour = new Color(.42f, .2f, .12f, 1f);
        private static readonly Color SecondaryColour = new Color(.22f, .2f, .26f, 1f);
        private static readonly Color Ivory = new Color32(237, 240, 245, 255);
        private static readonly Color Cream = new Color32(238, 232, 217, 255);
        private static readonly Color Ember = new Color32(247, 150, 78, 255);
        private static readonly Color Muted = new Color32(163, 167, 183, 255);
        private static readonly Color Ash = new Color32(196, 186, 176, 255);
        private static readonly Color Warning = new Color32(236, 140, 120, 255);
        private static readonly Color PipDark = new Color32(60, 60, 79, 255);

        private CombatSetup _setup;
        private ResumeOffer _offer;
        private ScreenArtSet _art;
        private ChoiceCardArtSet _cards;
        private Font _font;
        private GameObject _canvas;
        private RectTransform _safe;
        private RectTransform _stage;
        private RectTransform _offerPlate;
        private RectTransform _endPlate;
        private RectTransform _noticePlate;
        private RectTransform _note;
        private Button _primary;
        private Button _newRun;
        private Button _endClimb;
        private Text _primaryLabel;
        private Text _reasonLabel;
        private Text _titleLabel;
        private Text _detailLabel;
        private Sprite _madePicture;
        private Vector2 _fitted;
        private bool _taking;
        private bool _listening;

        public bool IsOpen => _canvas != null && _canvas.activeSelf;
        public ResumeOffer Offer => _offer;
        // For tests and captures.
        public GameObject Panel => _canvas;
        public Button PrimaryButton => _primary;
        public Button NewRunButton => _newRun;
        public Button EndClimbButton => _endClimb;
        public string PrimaryText => _primaryLabel != null ? _primaryLabel.text : string.Empty;
        public string TitleText => _titleLabel != null ? _titleLabel.text : string.Empty;
        public string DetailText => _detailLabel != null ? _detailLabel.text : string.Empty;
        public string ReasonText => _reasonLabel != null ? _reasonLabel.text : string.Empty;

        // As the scene loads (CombatSetup.Awake), over a restored climb or over the map choice.
        public void Initialize(CombatSetup setup, ResumeOffer offer)
        {
            _setup = setup != null ? setup : throw new ArgumentNullException(nameof(setup));
            _offer = offer ?? throw new ArgumentNullException(nameof(offer));
            Build();
            // The loading frame's clock is its start: the delay counts from the first frame after it (ResumeOffer.Hold).
            _offer.Hold(Time.frameCount);
            Loc.Changed += Refresh;
            Canvas.preWillRenderCanvases += FitBeforeDrawing;
            _listening = true;
            Refresh();
        }

        // The screen the offer stands on now, its words and which of its buttons show.
        public void Refresh()
        {
            if (_canvas == null)
                return;
            ResumeScreen screen = _offer.Screen;
            if (_offerPlate != null)
                _offerPlate.gameObject.SetActive(screen == ResumeScreen.Offer);
            if (_endPlate != null)
                _endPlate.gameObject.SetActive(screen == ResumeScreen.Confirm);
            _noticePlate.gameObject.SetActive(screen == ResumeScreen.Notice);
            if (_note != null)
                _note.gameObject.SetActive(screen == ResumeScreen.Offer);
            if (_newRun != null)
                _newRun.gameObject.SetActive(screen == ResumeScreen.Offer);
            _primaryLabel.text = screen == ResumeScreen.Notice || _setup.Text == null ? ResumeOfferText.NewRun : _setup.Text.ResumeLabel;
            _reasonLabel.text = ResumeOfferText.Reason(_offer.Reason);
            SetTaking(_offer.TakesPresses(Time.unscaledTime));
        }

        public void Close()
        {
            if (_canvas != null)
                _canvas.SetActive(false);
            enabled = false;
        }

        private void Press(ResumeButton button)
        {
            if (!IsOpen)
                return;
            ResumeStep step = _offer.Press(button, Time.unscaledTime, Time.frameCount);
            Refresh();
            if (step != ResumeStep.None)
                _setup.AnswerResumeOffer(step);
        }

        // The phone's back button (Escape): closes the question, and nothing else.
        public void PressBack()
        {
            if (IsOpen && _offer.Back(Time.frameCount))
                Refresh();
        }

        private void Update()
        {
            if (!IsOpen)
                return;
            float now = Time.unscaledTime;
            _offer.Tick(now, Time.frameCount);
            SetTaking(_offer.TakesPresses(now));
            if (Input.GetKeyDown(KeyCode.Escape))
                PressBack();
        }

        // Just before the canvases are drawn, after CanvasScaler's own handler of the same event (subscribed as the canvas is
        // built, before this one): the scaler has no Update, so a canvas built in code stands at a scale of 1 until then.
        // Fitted in LateUpdate, the offer's first frame was drawn with its parts placed for that canvas on every screen that
        // is not 1080 across.
        private void FitBeforeDrawing()
        {
            if (IsOpen)
                FitNow();
        }

        // Back in the app, the stray tap that brought the player back (a call's end button) presses nothing: PauseView's rule.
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
            _offer.Hold(Time.frameCount);
            SetTaking(false);
        }

        private void SetTaking(bool taking)
        {
            if (_primary.interactable == taking && _taking == taking)
                return;
            _taking = taking;
            _primary.interactable = taking;
            if (_newRun != null)
                _newRun.interactable = taking;
            if (_endClimb != null)
                _endClimb.interactable = taking;
        }

        // The stage fitted to the safe area the canvas measures now; a capture tool calls it after it changes the size.
        public void FitNow()
        {
            if (_safe == null || _stage == null)
                return;
            Vector2 area = _safe.rect.size;
            if (area == _fitted || area.x <= 0f || area.y <= 0f)
                return;
            _fitted = area;
            float scale = ResumeOfferLayout.Scale(area.x, area.y);
            float height = area.y / scale;
            _stage.sizeDelta = new Vector2(ResumeOfferLayout.Width, height);
            _stage.localScale = new Vector3(scale, scale, 1f);
            Place((RectTransform)_primary.transform, ResumeOfferLayout.Primary(height));
            Place(_noticePlate, ResumeOfferLayout.NoticePlate(height));
            if (_offerPlate == null)
                return;
            Place(_offerPlate, ResumeOfferLayout.Plate(height));
            Place(_endPlate, ResumeOfferLayout.Plate(height));
            Place(_note, ResumeOfferLayout.Note(height));
            Place((RectTransform)_newRun.transform, ResumeOfferLayout.NewRun(height));
        }

        private void Build()
        {
            var screens = FindFirstObjectByType<ScreenArtView>(FindObjectsInactive.Include);
            _art = screens != null && screens.Art != null && screens.Art.IsValid ? screens.Art : null;
            var choices = FindFirstObjectByType<RunChoiceView>(FindObjectsInactive.Include);
            _cards = choices != null && choices.CardArt != null && choices.CardArt.IsValid ? choices.CardArt : null;
            _font = choices != null && choices.TitleLabel != null && choices.TitleLabel.font != null
                ? choices.TitleLabel.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _canvas = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas.layer = LayerMask.NameToLayer("UI") >= 0 ? LayerMask.NameToLayer("UI") : 0;
            _canvas.transform.SetParent(transform, false);
            var canvas = _canvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = _canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0f;

            // It also stops a tap from reaching the HUD or the map choice under it.
            Image dim = Part(_canvas.transform, "Resume Offer Dim", null);
            Stretch(dim.rectTransform);
            dim.color = Dim;
            dim.raycastTarget = true;

            _safe = Group(_canvas.transform, "Resume Offer Safe Area");
            Stretch(_safe);
            _safe.gameObject.AddComponent<SafeAreaFitter>();
            _stage = Group(_safe, "Resume Offer Stage");
            _stage.anchorMin = _stage.anchorMax = _stage.pivot = new Vector2(.5f, 1f);

            // The offer and its question only for a climb that stands restored under them.
            if (_offer.Screen == ResumeScreen.Offer)
            {
                BuildOffer();
                BuildQuestion();
            }
            BuildNotice();
            _primary = AddButton(_stage, "Resume Offer Primary", ResumeButton.Primary, true, ResumeOfferLayout.PrimarySize, Ivory,
                out _primaryLabel);
            if (_offerPlate != null)
                PrewarmNotice();
            FitNow();
        }

        private void BuildOffer()
        {
            FloorDefinition floor = _setup.Encounters.Floor;
            HeroDefinition hero = _setup.Hero;
            _offerPlate = Plate("Resume Offer Plate", false);
            Image header = Part(_offerPlate, "Resume Offer Header", _art != null ? _art.HeaderPlate : null, Image.Type.Sliced);
            header.enabled = _art != null;
            Place(header.rectTransform, ResumeOfferLayout.HeaderPlate);
            _titleLabel = Label(_offerPlate, "Resume Offer Title", ResumeOfferLayout.Title, ResumeOfferLayout.TitleSize, FontStyle.Bold,
                Ember, () => ResumeOfferText.Title(_setup.Encounters.FloorNumber));

            var arena = FindFirstObjectByType<ArenaView>();
            ResumeOfferLayout.Box box = ResumeOfferLayout.MapPicture;
            _madePicture = MapChoiceView.MiddleOf(MapChoiceView.PlateOf(floor, arena), box.Width / box.Height);
            Picture("Resume Offer Map", box, _madePicture, _cards != null ? _cards.Neutral : null, MapChoiceView.Swatch(floor.Theme), false);
            Label(_offerPlate, "Resume Offer Map Name", ResumeOfferLayout.MapName, ResumeOfferLayout.NameSize, FontStyle.Bold, Cream,
                () => floor.DisplayName);
            // The hero on the gilt ground its card has on the map choice while it is the chosen one.
            Picture("Resume Offer Hero", ResumeOfferLayout.HeroPicture, hero.Portrait,
                _cards != null ? _cards.Tier(UpgradeRarity.Gold) : null, new Color(.42f, .32f, .15f, 1f), true);
            Label(_offerPlate, "Resume Offer Hero Name", ResumeOfferLayout.HeroName, ResumeOfferLayout.NameSize, FontStyle.Bold, Cream,
                () => HeroText.Name(hero));
            _detailLabel = Label(_offerPlate, "Resume Offer Detail", ResumeOfferLayout.Detail, ResumeOfferLayout.DetailSize,
                FontStyle.Normal, Ivory, () => ResumeOfferText.Detail(HeroText.Name(hero), TierText.Name(_setup.Tier)));
            AddPips();
            AddRule(_offerPlate, ResumeOfferLayout.Rule);

            _note = Label(_stage, "Resume Offer Note", ResumeOfferLayout.Note(ResumeOfferLayout.MinHeight), ResumeOfferLayout.NoteSize,
                FontStyle.Normal, Muted, () => ResumeOfferText.NewRunNote).rectTransform;
            _newRun = AddButton(_stage, "Resume Offer New Run", ResumeButton.NewRun, false, ResumeOfferLayout.NewRunSize, Ivory, out Text label);
            LocalisedLabel.Bind(label, () => ResumeOfferText.NewRun);
        }

        private void BuildQuestion()
        {
            _endPlate = Plate("Resume Offer End Plate", true);
            Text title = Label(_endPlate, "Resume Offer End Title", ResumeOfferLayout.EndTitle, ResumeOfferLayout.EndTitleSize,
                FontStyle.Bold, Ivory, () => ResumeOfferText.EndTitle);
            Text detail = Label(_endPlate, "Resume Offer End Detail", ResumeOfferLayout.EndDetail, ResumeOfferLayout.EndDetailSize,
                FontStyle.Normal, Cream, () => ResumeOfferText.EndDetail);
            Text banked = Label(_endPlate, "Resume Offer End Banked", ResumeOfferLayout.EndBanked, ResumeOfferLayout.BankedSize,
                FontStyle.Normal, Muted, () => ResumeOfferText.BankedKept);
            AddRule(_endPlate, ResumeOfferLayout.EndRule);
            _endClimb = AddButton(_endPlate, "Resume Offer End Climb", ResumeButton.EndClimb, false, ResumeOfferLayout.EndClimbSize,
                Warning, out Text label);
            Place((RectTransform)_endClimb.transform, ResumeOfferLayout.EndClimb);
            LocalisedLabel.Bind(label, () => ResumeOfferText.EndClimb);

            // It first shows on a tap: its letters go into the font now, not in that frame.
            TextPrewarm prewarm = TextPrewarm.On(gameObject);
            prewarm.Add(title, title.text);
            prewarm.Add(detail, detail.text);
            prewarm.Add(banked, banked.text);
            prewarm.Add(label, label.text);
        }

        private void BuildNotice()
        {
            _noticePlate = Plate("Resume Offer Notice Plate", true);
            Image plate = Part(_noticePlate, "Resume Offer Notice Header", _art != null ? _art.DefeatPlate : null, Image.Type.Sliced);
            plate.enabled = _art != null;
            Place(plate.rectTransform, ResumeOfferLayout.NoticeTitlePlate);
            Label(_noticePlate, "Resume Offer Notice Title", ResumeOfferLayout.NoticeTitle, ResumeOfferLayout.NoticeTitleSize,
                FontStyle.Bold, Ash, () => ResumeOfferText.NotKeptTitle);
            _reasonLabel = Label(_noticePlate, "Resume Offer Reason", ResumeOfferLayout.NoticeReason, ResumeOfferLayout.DetailSize,
                FontStyle.Normal, Ivory, null);
            Label(_noticePlate, "Resume Offer Next", ResumeOfferLayout.NoticeNext, ResumeOfferLayout.NoticeNextSize, FontStyle.Normal,
                Cream, () => ResumeOfferText.NewRunStarts);
            AddRule(_noticePlate, ResumeOfferLayout.NoticeRule);
            Label(_noticePlate, "Resume Offer Notice Banked", ResumeOfferLayout.NoticeBanked, ResumeOfferLayout.BankedSize,
                FontStyle.Normal, Muted, () => ResumeOfferText.BankedKept);
        }

        // The notice a tap on Resume can open, its restore having thrown (ResumeOffer.Fail): its letters are in the font
        // before, as the question's.
        private void PrewarmNotice()
        {
            TextPrewarm prewarm = TextPrewarm.On(gameObject);
            foreach (Text label in _noticePlate.GetComponentsInChildren<Text>(true))
                prewarm.Add(label, label == _reasonLabel ? ResumeOfferText.Reason(ResumeReason.Changed) : label.text);
            prewarm.Add(_primaryLabel, ResumeOfferText.NewRun);
        }

        // A plate with the flame standing on its top edge: alight for a kept climb, gone out for one that ends or cannot go on.
        private RectTransform Plate(string name, bool cold)
        {
            Image plate = Part(_stage, name, _art != null ? cold ? _art.Surface : _art.PausePlate : null, Image.Type.Sliced);
            if (_art == null)
            {
                plate.color = PlateColour;
                return plate.rectTransform;
            }
            Sprite flame = cold ? _art.DefeatCrest : _art.VictoryCrest;
            Image crest = Part(plate.transform, name + " Crest", flame);
            Vector2 size = flame.rect.size * ResumeOfferLayout.CrestScale;
            Place(crest.rectTransform, new ResumeOfferLayout.Box((ResumeOfferLayout.PlateWidth - size.x) / 2f, -ResumeOfferLayout.CrestRise,
                size.x, size.y));
            return plate.rectTransform;
        }

        // A picture in the choice cards' well, as the map choice's cards show theirs: the well past it, its ground, the picture,
        // the well's lip over its edge. A colour stands in for a missing picture.
        private void Picture(string name, ResumeOfferLayout.Box box, Sprite sprite, ChoiceCardArtSet.Treatment look, Color plain,
            bool whole)
        {
            if (look != null)
            {
                float margin = _cards.WellMargin;
                Place(Part(_offerPlate, name + " Well", look.Well, Image.Type.Sliced).rectTransform, new ResumeOfferLayout.Box(
                    box.X - margin, box.Y - margin, box.Width + 2f * margin, box.Height + 2f * margin));
            }
            if (whole || sprite == null)
            {
                Image ground = Part(_offerPlate, name + " Ground", look != null ? look.Ground : null);
                if (ground.sprite == null)
                    ground.color = plain;
                Place(ground.rectTransform, box);
            }
            if (sprite != null)
            {
                Image picture = Part(_offerPlate, name, sprite);
                picture.preserveAspect = whole;
                Place(picture.rectTransform, box);
            }
            if (look != null)
                Place(Part(_offerPlate, name + " Lip", _cards.WellLip, Image.Type.Sliced).rectTransform, box);
        }

        // One pip a floor from the one the climb began on to the finale: those cleared lit, the one it goes on from lit and
        // larger.
        private void AddPips()
        {
            int first = _setup.StartFloor, current = _setup.Encounters.FloorNumber;
            int last = Mathf.Max(current, DescentStart.FinaleFloorOf(_setup.PlacesNewFloors));
            ResumeOfferLayout.Box row = ResumeOfferLayout.Pips;
            for (int floor = first; floor <= last; floor++)
            {
                bool lit = floor <= current;
                Image pip = Part(_offerPlate, "Resume Offer Pip " + (floor - first + 1), _art == null ? null : lit ? _art.PipLit : _art.PipDark);
                if (_art == null)
                    pip.color = lit ? Ember : PipDark;
                float size = floor == current ? ResumeOfferLayout.CurrentPipSize : ResumeOfferLayout.PipSize;
                float x = row.X + row.Width / 2f + (floor - (first + last) / 2f) * ResumeOfferLayout.PipSpacing;
                Place(pip.rectTransform, new ResumeOfferLayout.Box(x - size / 2f, row.Y + (row.Height - size) / 2f, size, size));
            }
        }

        private void AddRule(RectTransform plate, ResumeOfferLayout.Box box)
        {
            if (_art == null)
                return;
            Place(Part(plate, plate.name + " Rule", _art.Rule, Image.Type.Sliced).rectTransform, box);
            Vector2 size = _art.Stud.rect.size;
            Place(Part(plate, plate.name + " Stud", _art.Stud).rectTransform,
                new ResumeOfferLayout.Box(box.X + (box.Width - size.x) / 2f, box.Y + (box.Height - size.y) / 2f, size.x, size.y));
        }

        private Button AddButton(RectTransform parent, string name, ResumeButton button, bool primary, int fontSize, Color colour,
            out Text label)
        {
            Image plate = Part(parent, name, _art == null ? null : primary ? _art.Primary : _art.Secondary, Image.Type.Sliced);
            plate.raycastTarget = true;
            var made = plate.gameObject.AddComponent<Button>();
            made.targetGraphic = plate;
            if (_art == null)
                plate.color = primary ? PrimaryColour : SecondaryColour;
            else
            {
                made.transition = Selectable.Transition.SpriteSwap;
                made.spriteState = new SpriteState
                {
                    pressedSprite = primary ? _art.PrimaryPressed : _art.SecondaryPressed,
                    disabledSprite = primary ? _art.PrimaryDisabled : _art.SecondaryDisabled
                };
            }
            made.onClick.AddListener(() => Press(button));
            label = Label(plate.rectTransform, name + " Label", default, fontSize, FontStyle.Bold, colour, null);
            RectTransform words = label.rectTransform;
            Stretch(words);
            words.offsetMin = new Vector2(30f, 12f);
            words.offsetMax = new Vector2(-30f, -12f);
            return made;
        }

        private Text Label(RectTransform parent, string name, ResumeOfferLayout.Box box, int size, FontStyle style, Color colour,
            Func<string> words)
        {
            RectTransform rect = Group(parent, name);
            Place(rect, box);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = _font;
            label.fontStyle = style;
            label.color = colour;
            label.fontSize = size;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = Mathf.Max(14, size / 2);
            label.resizeTextMaxSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.supportRichText = false;
            label.raycastTarget = false;
            if (words != null)
                LocalisedLabel.Bind(label, words);
            return label;
        }

        private static Image Part(Transform parent, string name, Sprite sprite, Image.Type type = Image.Type.Simple)
        {
            var image = Group(parent, name).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null ? type : Image.Type.Simple;
            image.raycastTarget = false;
            return image;
        }

        private static RectTransform Group(Transform parent, string name)
        {
            var part = new GameObject(name, typeof(RectTransform));
            part.layer = parent.gameObject.layer;
            part.transform.SetParent(parent, false);
            return (RectTransform)part.transform;
        }

        private static void Place(RectTransform rect, ResumeOfferLayout.Box box)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(box.X, -box.Y);
            rect.sizeDelta = new Vector2(box.Width, box.Height);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            if (_listening)
            {
                Loc.Changed -= Refresh;
                Canvas.preWillRenderCanvases -= FitBeforeDrawing;
            }
            _listening = false;
            if (_madePicture != null)
                Destroy(_madePicture);
        }
    }
}
