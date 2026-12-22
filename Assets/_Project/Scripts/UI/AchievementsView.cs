using System.Collections.Generic;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.Progression.Achievements;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The achievements page (ArtDirection 2026-12-17 achievements-ui, section 3): a full panel over the Relic Forge or the
    // result, as the Anvil's. The count and its bar, a filter plate a hero and one for the general ones, and a scrolled list
    // in AchievementPage's order: new, in progress with the best run's bar, locked, hidden, earned. It only shows; a list
    // shown is marked seen and saved (AchievementService.PageShown). Built the first time it opens, its rows reused between
    // filters; nothing runs a frame while it stands.
    [AddComponentMenu("")]
    public sealed class AchievementsView : MonoBehaviour
    {
        public const string CanvasName = "Achievements Canvas";
        // Seconds after a list is shown before it takes a tap, as the forge's screens.
        private const float InputDelay = .25f;
        // Canvas units: the page's own parts from the surface's top; the frame and the title band are PageLayout's.
        internal const float SummaryTop = 134f;
        internal const float SummaryHeight = 44f;
        internal const float BarTop = 188f;
        internal const float BarHeight = 18f;
        internal const float BarWidth = 700f;
        internal const float ChipsTop = 232f;
        internal const float ChipHeight = 84f;
        internal const float ChipGap = 18f;
        internal const int ChipsInRow = 3;
        internal const float ListGap = 26f;
        internal const float ListFoot = 40f;
        internal const float RowHeight = 176f;
        internal const float RowPitch = 192f;
        internal const float BadgeSize = 148f;
        internal const float WordsLeft = 178f;
        internal const float WordsRight = 30f;

        private sealed class Row
        {
            public GameObject Root;
            public Image Frame;
            public AchievementBadge Badge;
            public Text Name;
            public Text Description;
            public Text Tier;
            public Text Status;
            public Text Count;
            public GameObject New;
            public GameObject Bar;
            public RectTransform Fill;
        }

        private readonly List<Row> _rows = new List<Row>();
        private readonly List<Button> _chips = new List<Button>();
        private readonly List<Text> _chipLabels = new List<Text>();
        private CombatSetup _setup;
        private AchievementService _service;
        private AchievementBadgeArt _art;
        private Font _font;
        private PageShell _shell;
        private GameObject _canvas;
        private Text _summary;
        private RectTransform _summaryFill;
        private ScrollRect _scroll;
        private RectTransform _content;
        private AchievementPage _page;
        private float _inputEnabledAt;

        public bool IsOpen => _canvas != null && _canvas.activeSelf;
        public int Chip { get; private set; }
        // For tests and captures.
        public AchievementPage Page => _page;
        public Button BackButton => _shell?.Back;
        public Button ChipButton(int chip) => _chips[chip];
        public string ChipText(int chip) => _chipLabels[chip].text;
        public string SummaryText => _summary != null ? _summary.text : string.Empty;
        public int RowCount { get; private set; }
        // A row's words as shown: "name | description | tier | status | count".
        public string RowText(int row) => _rows[row].Name.text + " | " + _rows[row].Description.text + " | " + _rows[row].Tier.text + " | " +
                                          _rows[row].Status.text + " | " + _rows[row].Count.text;
        public bool RowIsNew(int row) => _rows[row].New.activeSelf;
        internal Image RowIcon(int row) => _rows[row].Badge.Icon;
        internal RectTransform RowRect(int row) => (RectTransform)_rows[row].Root.transform;
        internal ScrollRect Scroll => _scroll;

        internal void Initialize(CombatSetup setup, AchievementService service, Font font)
        {
            _setup = setup;
            _service = service;
            _font = font;
            Loc.Changed += OnLanguageChanged;
        }

        // heroId: whose filter it opens on, unless only another has something new (AchievementPage.StartChip).
        public void Open(string heroId)
        {
            if (_service == null || IsOpen)
                return;
            if (_canvas == null)
                Build();
            _page = _service.OpenPage();
            _canvas.SetActive(true);
            Chip = _page.StartChip(heroId);
            LayChips();
            Refresh();
            _scroll.verticalNormalizedPosition = 1f;
        }

        public void Close()
        {
            if (_canvas != null)
                _canvas.SetActive(false);
        }

        private bool Ready() => IsOpen && Time.unscaledTime >= _inputEnabledAt;

        private void OnChip(int chip)
        {
            if (!Ready() || chip == Chip || chip >= _page.Chips.Count)
                return;
            Chip = chip;
            Refresh();
            _scroll.StopMovement();
            _scroll.verticalNormalizedPosition = 1f;
        }

        private void OnLanguageChanged()
        {
            if (IsOpen)
                Refresh();
        }

        private void Refresh()
        {
            _inputEnabledAt = Time.unscaledTime + InputDelay;
            string heroId = _page.Chips[Chip].HeroId;
            bool news = _page.HasNew(heroId);
            _summary.text = _page.ThisRun > 0
                ? Loc.Format("achievements.summary_run", "Earned {0} / {1}  |  This run +{2}", _page.Earned, _page.Total, _page.ThisRun)
                : Loc.Format("achievements.summary", "Earned {0} / {1}", _page.Earned, _page.Total);
            _summaryFill.anchorMax = new Vector2(_page.Total > 0 ? _page.Earned / (float)_page.Total : 0f, 1f);
            for (int i = 0; i < _page.Chips.Count; i++)
            {
                AchievementChip chip = _page.Chips[i];
                _chipLabels[i].text = Loc.Format("achievements.chip", "{0}  {1}/{2}", NameOf(chip.HeroId), chip.Earned, chip.Total);
                AchievementUi.Paint(_chips[i], _art.Screens, i == Chip);
            }

            IReadOnlyList<AchievementRow> rows = _page.Rows(heroId);
            RowCount = rows.Count;
            while (_rows.Count < rows.Count)
                _rows.Add(MakeRow(_rows.Count));
            for (int i = 0; i < _rows.Count; i++)
            {
                bool used = i < rows.Count;
                if (_rows[i].Root.activeSelf != used)
                    _rows[i].Root.SetActive(used);
                if (used)
                    Show(_rows[i], rows[i]);
            }
            _content.sizeDelta = new Vector2(0f, rows.Count * RowPitch - (RowPitch - RowHeight));
            if (news)
                _service.PageShown();
        }

        private string NameOf(string heroId)
        {
            if (heroId == null)
                return Loc.Text("achievements.general", "General");
            foreach (HeroDefinition hero in _setup.Heroes)
            {
                if (hero != null && hero.Id == heroId)
                    return HeroText.Name(hero);
            }
            return heroId;
        }

        private void Show(Row row, AchievementRow shown)
        {
            bool hidden = shown.State == AchievementRowState.Hidden;
            bool isNew = shown.State == AchievementRowState.New;
            bool earned = shown.IsEarned;
            row.Badge.Show(_art, shown.Id, shown.Tier, earned, hidden);
            row.Name.text = hidden ? "???" : AchievementWords.Name(shown.Id);
            row.Name.color = earned ? AchievementUi.Bright : hidden ? AchievementUi.Muted : new Color32(205, 203, 200, 255);
            // A hidden one says only that it is there; its own hint comes with the first hidden achievement (none today).
            row.Description.text = hidden ? Loc.Text("achievements.hidden", "Secret achievement") : AchievementWords.Description(shown.Id);
            row.Tier.text = TierWord(shown.Tier);
            row.Tier.color = AchievementUi.TierColour(shown.Tier);
            row.New.SetActive(isNew);
            row.Bar.SetActive(shown.HasBar);
            row.Count.text = shown.HasBar ? Loc.Format("achievements.progress", "{0} / {1}", shown.Value, shown.Threshold) : string.Empty;
            row.Fill.anchorMax = new Vector2(shown.Fill, 1f);
            if (shown.HasBar)
                Status(Loc.Text("achievements.best_run", "Best run"), AchievementUi.Muted);
            else if (!earned)
                Status(string.Empty, AchievementUi.Muted);
            else if (shown.ThisRun)
                Status(Loc.Text("achievements.earned_this_run", "Earned this run"), AchievementUi.Ember);
            else if (shown.Run > 0)
                Status(Loc.Format("achievements.earned_run", "Earned · run {0}", shown.Run), AchievementUi.Teal);
            else
                Status(Loc.Text("achievements.earned", "Earned"), AchievementUi.Teal);
            // The forge's cards: a new one's in the call's ember, an earned one's in gold, the rest dark iron.
            AchievementUi.Dress(row.Frame, _art.Screens == null ? null : _art.Screens.CardFor(isNew ? UnlockStatus.Equipped
                : earned ? UnlockStatus.Owned : UnlockStatus.TooExpensive), AchievementUi.Smoke);

            void Status(string words, Color colour)
            {
                row.Status.text = words;
                row.Status.color = colour;
            }
        }

        private static string TierWord(AchievementTier tier) => tier switch
        {
            AchievementTier.Medium => Loc.Text("achievements.tier_m", "MEDIUM"),
            AchievementTier.Hard => Loc.Text("achievements.tier_h", "HARD"),
            AchievementTier.Secret => Loc.Text("achievements.tier_s", "SECRET"),
            _ => Loc.Text("achievements.tier_e", "EASY")
        };

        // ---- Building. ----

        private void Build()
        {
            _art = new AchievementBadgeArt(_setup);
            _shell = new PageShell(this, CanvasName, "Achievements", AnvilView.SortingOrder, _art.Screens, _font);
            _canvas = _shell.Canvas;
            Transform surface = _shell.Surface;
            LocalisedLabel.Bind(_shell.Title, () => Loc.Text("achievements.title", "Achievements"));
            _shell.Back.onClick.AddListener(() => { if (Ready()) Close(); });

            _summary = AchievementUi.Label(surface, "Achievements Summary", _font, 32, 24, TextAnchor.MiddleCenter, AchievementUi.Bright);
            AchievementUi.Band(_summary.rectTransform, PageLayout.Inset, SummaryTop, PageLayout.Inset, SummaryHeight);
            RectTransform bar = MakeBar(surface, "Achievements Bar", AchievementUi.Ember, out _summaryFill);
            PageShell.Centre(bar, BarTop, BarWidth, BarHeight);

            _scroll = _shell.AddList("List", "Rows");
            _content = _scroll.content;
        }

        // The filters in rows of three, and the list under them.
        private void LayChips()
        {
            int count = _page.Chips.Count;
            int across = Mathf.Min(ChipsInRow, count);
            float width = (1080f - 2f * PageLayout.Side - 2f * PageLayout.Inset - (across - 1) * ChipGap) / across;
            for (int i = _chips.Count; i < count; i++)
            {
                int chip = i;
                _chips.Add(_shell.MakeButton(_shell.Surface, "Achievements Filter " + (i + 1), 32, out Text label));
                _chipLabels.Add(label);
                _chips[i].onClick.AddListener(() => OnChip(chip));
            }
            for (int i = 0; i < _chips.Count; i++)
            {
                _chips[i].gameObject.SetActive(i < count);
                AchievementUi.Place((RectTransform)_chips[i].transform, PageLayout.Inset + i % across * (width + ChipGap),
                    ChipsTop + i / across * (ChipHeight + ChipGap), width, ChipHeight);
            }
            int lines = (count + across - 1) / across;
            float listTop = ChipsTop + lines * (ChipHeight + ChipGap) - ChipGap + ListGap;
            AchievementUi.Stretch(_scroll.viewport, PageLayout.Inset, ListFoot, PageLayout.Inset, listTop);
        }

        private Row MakeRow(int index)
        {
            string name = "Achievements Row " + (index + 1);
            Image frame = AchievementUi.Part(_content, name);
            var row = new Row { Root = frame.gameObject, Frame = frame };
            Transform root = frame.transform;
            AchievementUi.Band(frame.rectTransform, 0f, index * RowPitch, 0f, RowHeight);
            row.Badge = new AchievementBadge(root, name + " Badge");
            AchievementUi.Place(row.Badge.Root, 20f, (RowHeight - BadgeSize) / 2f, BadgeSize, BadgeSize);
            row.Name = AchievementUi.Label(root, name + " Name", _font, 35, 24, TextAnchor.MiddleLeft, AchievementUi.Bright, FontStyle.Bold);
            AchievementUi.Band(row.Name.rectTransform, WordsLeft, 14f, WordsRight + 226f, 44f);
            row.Description = AchievementUi.Label(root, name + " Description", _font, 28, 22, TextAnchor.UpperLeft, AchievementUi.Bright);
            row.Description.color = new Color32(196, 198, 208, 255);
            AchievementUi.Band(row.Description.rectTransform, WordsLeft, 60f, WordsRight, 66f);
            row.Tier = AchievementUi.Label(root, name + " Tier", _font, 24, 18, TextAnchor.MiddleRight, AchievementUi.Muted, FontStyle.Bold);
            Corner(row.Tier.rectTransform, WordsRight, 18f, 112f, 34f);

            Image tag = AchievementUi.Part(root, name + " New");
            tag.color = AchievementUi.Dot;
            Corner(tag.rectTransform, WordsRight + 122f, 18f, 92f, 34f);
            Text word = AchievementUi.Label(tag.transform, name + " New Word", _font, 22, 16, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            AchievementUi.Stretch(word.rectTransform, 6f, 2f, 6f, 2f);
            LocalisedLabel.Bind(word, () => Loc.Text("achievements.new", "NEW"));
            row.New = tag.gameObject;

            row.Status = AchievementUi.Label(root, name + " Status", _font, 25, 20, TextAnchor.MiddleLeft, AchievementUi.Muted);
            AchievementUi.Place(row.Status.rectTransform, WordsLeft, 128f, 330f, 34f);
            RectTransform bar = MakeBar(root, name + " Bar", new Color32(214, 156, 62, 255), out row.Fill);
            AchievementUi.Band(bar, WordsLeft + 160f, 137f, WordsRight + 150f, 16f);
            row.Bar = bar.gameObject;
            row.Count = AchievementUi.Label(root, name + " Count", _font, 27, 20, TextAnchor.MiddleRight, AchievementUi.Gold, FontStyle.Bold);
            RectTransform count = row.Count.rectTransform;
            Corner(count, WordsRight, 128f, 140f, 34f);
            return row;
        }

        // A thin brass rim, a dark track in it and the fill, its right end moved by its anchor.
        private RectTransform MakeBar(Transform parent, string name, Color colour, out RectTransform fill)
        {
            Image rim = AchievementUi.Part(parent, name);
            rim.color = new Color32(92, 70, 38, 255);
            Image track = AchievementUi.Part(rim.transform, name + " Track");
            track.color = new Color32(24, 24, 34, 255);
            AchievementUi.Stretch(track.rectTransform, 2f, 2f, 2f, 2f);
            Image filled = AchievementUi.Part(track.transform, name + " Fill");
            filled.color = colour;
            fill = filled.rectTransform;
            AchievementUi.Stretch(fill, 0f, 0f, 0f, 0f);
            return rim.rectTransform;
        }

        private static void Corner(RectTransform rect, float right, float top, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-right, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        private void OnDestroy()
        {
            Loc.Changed -= OnLanguageChanged;
            _art?.Dispose();
            if (_canvas != null)
                Destroy(_canvas);
        }
    }
}
