using System;
using System.Collections.Generic;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression.Achievements;
using Cryptforge.Progression.Trials;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The stamps' page (docs/89), over the map choice: how many there are, the next gift and the way to it, the six gifts, and
    // every stamp with its date, the newest first. It only ever grows: no empty place stands for a missed day, and only today
    // waits at its head. A stamp wears the metal of the gifts reached when it was earned - iron, brass from the third,
    // quicksilver from the fifteenth, ember gold from the thirtieth - so the page shows how it was filled.
    // It only shows. Built the first time it opens; the list builds the rows it can show and moves them as it scrolls.
    [AddComponentMenu("")]
    public sealed class TrialStampsView : MonoBehaviour
    {
        public const string CanvasName = "Trial Stamps Canvas";
        private const float InputDelay = .25f;

        private sealed class Cell
        {
            public GameObject Root;
            public AchievementBadge Badge;
            public Text Word;
        }

        private readonly List<Cell> _cells = new List<Cell>();
        private readonly List<AchievementBadge> _gifts = new List<AchievementBadge>();
        private readonly List<Text> _giftCounts = new List<Text>();
        private readonly List<Text> _giftWords = new List<Text>();
        private CombatSetup _setup;
        private Font _font;
        private Action _closed;
        private AchievementBadgeArt _art;
        private PageShell _shell;
        private Text _count;
        private Text _next;
        private Text _foot;
        private RectTransform _fill;
        private ScrollRect _scroll;
        private int _firstRow = -1;
        private float _inputEnabledAt;

        public bool IsOpen => _shell != null && _shell.Canvas.activeSelf;
        // For tests and captures.
        public Button BackButton => _shell?.Back;
        public string CountText => _count != null ? _count.text : string.Empty;
        public string NextText => _next != null ? _next.text : string.Empty;
        public string FirstWord => _cells.Count > 0 && _cells[0].Root.activeSelf ? _cells[0].Word.text : string.Empty;

        internal void Initialize(CombatSetup setup, Font font, Action closed)
        {
            _setup = setup;
            _font = font;
            _closed = closed;
            Loc.Changed += OnLanguageChanged;
        }

        public void Open()
        {
            if (IsOpen)
                return;
            if (_shell == null)
                Build();
            _shell.Canvas.SetActive(true);
            _inputEnabledAt = Time.unscaledTime + InputDelay;
            Refresh();
            _scroll.verticalNormalizedPosition = 1f;
        }

        public void Close()
        {
            if (!IsOpen)
                return;
            _shell.Canvas.SetActive(false);
            _closed?.Invoke();
        }

        private void OnLanguageChanged()
        {
            if (IsOpen)
                Refresh();
        }

        private void Update()
        {
            if (!IsOpen)
                return;
            if (Input.GetKeyDown(KeyCode.Escape))
                Close();
            else
                FillList(false);
        }

        // ---- What it shows. ----

        private TrialStamps Stamps => _setup.Trials.Stamps;
        // Today's place, while it has no stamp.
        private bool TodayWaits => !Stamps.Has(_setup.Trials.Today.Day);

        private void Refresh()
        {
            int stamps = Stamps.Count;
            int reached = TrialReward.Reached(stamps);
            _count.text = TrialWords.Count(stamps);
            _foot.text = TrialWords.PageFoot;
            IReadOnlyList<TrialReward.Milestone> gifts = TrialReward.Milestones;
            if (reached < gifts.Count)
            {
                int from = reached > 0 ? gifts[reached - 1].Stamps : 0;
                _next.text = TrialWords.NextGift(gifts[reached].Stamps, gifts[reached].Gold);
                _fill.anchorMax = new Vector2((stamps - from) / (float)(gifts[reached].Stamps - from), 1f);
            }
            else
            {
                _next.text = TrialWords.AllGifts;
                _fill.anchorMax = Vector2.one;
            }
            for (int i = 0; i < gifts.Count; i++)
            {
                bool taken = i < reached;
                _gifts[i].ShowEmpty(_art, Metal(gifts[i].Stamps), taken);
                _giftCounts[i].text = gifts[i].Stamps.ToString(Loc.Numbers);
                _giftCounts[i].color = taken ? AchievementUi.Bright : AchievementUi.Muted;
                _giftWords[i].text = "+" + gifts[i].Gold.ToString(Loc.Numbers);
                _giftWords[i].color = taken ? AchievementUi.Gold : AchievementUi.Muted;
            }
            FillList(true);
        }

        // The metal the stamps wear from this count on.
        internal static AchievementTier Metal(int count)
        {
            int reached = TrialReward.Reached(count);
            return reached == 0 ? AchievementTier.Easy : reached < 3 ? AchievementTier.Medium
                : reached == 3 ? AchievementTier.Secret : AchievementTier.Hard;
        }

        private void FillList(bool anew)
        {
            int places = Stamps.Count + (TodayWaits ? 1 : 0);
            int rows = TrialLayout.Rows(places);
            RectTransform content = _scroll.content;
            if (anew)
                content.sizeDelta = new Vector2(0f, rows * TrialLayout.CellHeight);
            int built = TrialLayout.RowsBuilt(_scroll.viewport.rect.height);
            while (_cells.Count < built * TrialLayout.Columns)
                _cells.Add(MakeCell(_cells.Count));
            int first = TrialLayout.FirstRow(content.anchoredPosition.y, rows, built);
            if (!anew && first == _firstRow)
                return;
            _firstRow = first;
            for (int i = 0; i < _cells.Count; i++)
            {
                int place = first * TrialLayout.Columns + i;
                Cell cell = _cells[i];
                bool used = place < places;
                if (cell.Root.activeSelf != used)
                    cell.Root.SetActive(used);
                if (!used)
                    continue;
                AchievementUi.Place((RectTransform)cell.Root.transform, place % TrialLayout.Columns * TrialLayout.CellWidth,
                    place / TrialLayout.Columns * TrialLayout.CellHeight, TrialLayout.CellWidth, TrialLayout.CellHeight);
                Show(cell, place);
            }
        }

        private void Show(Cell cell, int place)
        {
            if (TodayWaits && place-- == 0)
            {
                cell.Badge.ShowIcon(_art, TrialWords.Icon(_setup.Trials.Today.Kind.Id), AchievementTier.Easy, false);
                cell.Word.text = TrialWords.Today;
                cell.Word.color = AchievementUi.Ember;
                return;
            }
            int index = Stamps.Count - 1 - place;
            TrialStamp stamp = Stamps.All[index];
            cell.Badge.ShowIcon(_art, TrialWords.Icon(stamp.KindId), Metal(index + 1));
            cell.Word.text = TrialWords.Date(stamp.Day);
            cell.Word.color = AchievementUi.Muted;
        }

        // ---- Building. ----

        private void Build()
        {
            _art = new AchievementBadgeArt(_setup);
            _shell = new PageShell(this, CanvasName, "Stamps", MapChoiceView.SortingOrder + 10, _art.Screens, _font);
            LocalisedLabel.Bind(_shell.Title, () => TrialWords.StampsTitle);
            _shell.Back.onClick.AddListener(() => { if (Time.unscaledTime >= _inputEnabledAt) Close(); });
            Transform surface = _shell.Surface;
            _count = AchievementUi.Label(surface, "Stamps Count", _font, 38, 26, TextAnchor.MiddleCenter, AchievementUi.Bright, FontStyle.Bold);
            Put(_count.rectTransform, TrialLayout.Count);
            _next = AchievementUi.Label(surface, "Stamps Next", _font, 30, 22, TextAnchor.MiddleCenter, AchievementUi.Gold);
            Put(_next.rectTransform, TrialLayout.Next);

            Image rim = AchievementUi.Part(surface, "Stamps Bar");
            rim.color = new Color32(92, 70, 38, 255);
            Put(rim.rectTransform, TrialLayout.Bar);
            Image track = AchievementUi.Part(rim.transform, "Stamps Bar Track");
            track.color = new Color32(24, 24, 34, 255);
            AchievementUi.Stretch(track.rectTransform, 2f, 2f, 2f, 2f);
            Image fill = AchievementUi.Part(track.transform, "Stamps Bar Fill");
            fill.color = AchievementUi.Ember;
            _fill = fill.rectTransform;
            AchievementUi.Stretch(_fill, 0f, 0f, 0f, 0f);

            int gifts = TrialReward.Milestones.Count;
            for (int i = 0; i < gifts; i++)
            {
                ResumeOfferLayout.Box box = TrialLayout.Gift(i, gifts);
                var badge = new AchievementBadge(surface, "Stamps Gift " + (i + 1));
                Put(badge.Root, box);
                Text count = AchievementUi.Label(badge.Root, "Stamps Gift Count " + (i + 1), _font, 34, 22, TextAnchor.MiddleCenter, AchievementUi.Bright, FontStyle.Bold);
                AchievementUi.Stretch(count.rectTransform, 24f, 24f, 24f, 24f);
                Text word = AchievementUi.Label(surface, "Stamps Gift Gold " + (i + 1), _font, 28, 20, TextAnchor.MiddleCenter, AchievementUi.Gold, FontStyle.Bold);
                AchievementUi.Place(word.rectTransform, box.X - 20f, box.Bottom + 4f, box.Width + 40f, TrialLayout.GiftWordHeight);
                _gifts.Add(badge);
                _giftCounts.Add(count);
                _giftWords.Add(word);
            }

            _scroll = _shell.AddList("List", "Places");
            AchievementUi.Stretch(_scroll.viewport, PageLayout.Inset, TrialLayout.ListBottom, PageLayout.Inset, TrialLayout.ListTop);
            _foot = AchievementUi.Label(surface, "Stamps Foot", _font, 27, 20, TextAnchor.MiddleCenter, AchievementUi.Muted);
            RectTransform foot = _foot.rectTransform;
            foot.anchorMin = Vector2.zero;
            foot.anchorMax = new Vector2(1f, 0f);
            foot.pivot = new Vector2(.5f, 0f);
            foot.offsetMin = new Vector2(PageLayout.Inset, TrialLayout.FootBottom);
            foot.offsetMax = new Vector2(-PageLayout.Inset, TrialLayout.FootBottom + TrialLayout.FootHeight);
            // The viewport's height is known from here on.
            Canvas.ForceUpdateCanvases();
        }

        private Cell MakeCell(int index)
        {
            string name = "Stamp " + (index + 1);
            var root = new GameObject(name, typeof(RectTransform));
            root.layer = _shell.Canvas.layer;
            root.transform.SetParent(_scroll.content, false);
            var cell = new Cell { Root = root, Badge = new AchievementBadge(root.transform, name + " Badge") };
            AchievementUi.Place(cell.Badge.Root, (TrialLayout.CellWidth - TrialLayout.StampSize) / 2f, 4f, TrialLayout.StampSize, TrialLayout.StampSize);
            cell.Word = AchievementUi.Label(root.transform, name + " Word", _font, 27, 20, TextAnchor.MiddleCenter, AchievementUi.Muted);
            AchievementUi.Place(cell.Word.rectTransform, 0f, TrialLayout.StampSize + 6f, TrialLayout.CellWidth, TrialLayout.StampWordHeight);
            return cell;
        }

        private static void Put(RectTransform rect, ResumeOfferLayout.Box box) => AchievementUi.Place(rect, box.X, box.Y, box.Width, box.Height);

        private void OnDestroy()
        {
            Loc.Changed -= OnLanguageChanged;
            _art?.Dispose();
            if (_shell != null && _shell.Canvas != null)
                Destroy(_shell.Canvas);
        }
    }
}
