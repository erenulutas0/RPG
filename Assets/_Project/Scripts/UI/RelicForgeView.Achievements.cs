using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression.Achievements;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The Relic Forge's way to the achievements (ArtDirection 2026-12-17 achievements-ui, sections 3 and 05): a plate at the
    // right end of the weapon's header, under the gold line, with how many are earned and a dot counting those not looked at
    // yet. It opens AchievementsView. Behind development/achievements.txt: without the switch there is no service, no plate
    // and no page.
    public sealed partial class RelicForgeView
    {
        public const string AchievementsEntryName = "Achievements Entry";
        // From the header's right end; the header's own words end at 555 of the 1080 and the plate begins at 590.
        internal const float AchievementsEntryWidth = 420f;
        internal const float AchievementsEntryHeight = 76f;
        private const float AchievementsEntryLift = 12f;

        private AchievementsView _achievements;
        private Button _achievementsEntry;
        private Text _achievementsLabel;
        private Image _achievementsDot;
        private Text _achievementsCount;

        // For tests and captures; null without the switch.
        public AchievementsView Achievements => _achievements;
        public Button AchievementsEntry => _achievementsEntry;
        public string AchievementsEntryText => _achievementsLabel != null ? _achievementsLabel.text : string.Empty;
        // The dot's number; empty with nothing new.
        public string AchievementsUnseenText =>
            _achievementsDot != null && _achievementsDot.gameObject.activeSelf ? _achievementsCount.text : string.Empty;

        // A relic's painted icon, as its card shows it.
        internal Sprite RelicIcon(string relicId) => relicId switch
        {
            "relic_second_wind" => _secondWindIcon,
            "relic_counterweight" => _counterweightIcon,
            _ => null
        };

        private void StartAchievements()
        {
            AchievementService service = _setup.Achievements;
            if (service == null)
                return;
            _achievements = gameObject.AddComponent<AchievementsView>();
            _achievements.Initialize(_setup, service, _titleLabel.font);

            RectTransform header = _weaponsHeaderLabel.rectTransform;
            var entry = new GameObject(AchievementsEntryName, typeof(RectTransform), typeof(Image), typeof(Button));
            entry.layer = gameObject.layer;
            var rect = (RectTransform)entry.transform;
            rect.SetParent(header.parent, false);
            rect.SetSiblingIndex(header.GetSiblingIndex() + 1);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, (header.anchorMin.y + header.anchorMax.y) / 2f);
            rect.pivot = new Vector2(1f, .5f);
            rect.anchoredPosition = new Vector2(header.offsetMax.x, AchievementsEntryLift);
            rect.sizeDelta = new Vector2(AchievementsEntryWidth, AchievementsEntryHeight);
            _achievementsEntry = entry.GetComponent<Button>();
            _achievementsEntry.targetGraphic = entry.GetComponent<Image>();
            _achievementsEntry.onClick.AddListener(OnAchievements);
            var art = new AchievementBadgeArt(_setup);
            AchievementUi.Paint(_achievementsEntry, art.Screens, false);

            var badge = new AchievementBadge(rect, AchievementsEntryName + " Badge");
            badge.Show(art, null, AchievementTier.Medium, true);
            AchievementUi.Place(badge.Root, 14f, 8f, 60f, 60f);
            _achievementsLabel = AchievementUi.Label(rect, AchievementsEntryName + " Label", _titleLabel.font, 30, 20,
                TextAnchor.MiddleLeft, AchievementUi.Bright, FontStyle.Bold);
            AchievementUi.Stretch(_achievementsLabel.rectTransform, 86f, 8f, 48f, 8f);
            Text arrow = AchievementUi.Label(rect, AchievementsEntryName + " Arrow", _titleLabel.font, 38, 38, TextAnchor.MiddleCenter,
                AchievementUi.Gold, FontStyle.Bold);
            arrow.text = "›";
            AchievementUi.Stretch(arrow.rectTransform, AchievementsEntryWidth - 48f, 8f, 16f, 14f);

            _achievementsDot = AchievementUi.Part(rect, AchievementsEntryName + " Dot");
            _achievementsDot.sprite = art.Dot;
            _achievementsDot.color = AchievementUi.Dot;
            RectTransform dot = _achievementsDot.rectTransform;
            dot.anchorMin = dot.anchorMax = Vector2.one;
            dot.pivot = new Vector2(.5f, .5f);
            dot.anchoredPosition = new Vector2(-10f, -6f);
            dot.sizeDelta = new Vector2(42f, 42f);
            _achievementsCount = AchievementUi.Label(dot, AchievementsEntryName + " Count", _titleLabel.font, 26, 18, TextAnchor.MiddleCenter,
                Color.white, FontStyle.Bold);
            AchievementUi.Stretch(_achievementsCount.rectTransform, 2f, 2f, 2f, 2f);
            service.Changed += RefreshAchievements;
        }

        private void RefreshAchievements()
        {
            // Told of every grant of a run too, when nothing of the forge shows.
            if (_achievementsEntry == null || !IsOpen)
                return;
            AchievementService service = _setup.Achievements;
            AchievementPage page = service.OpenPage();
            _achievementsLabel.text = Loc.Format("achievements.entry", "Achievements {0}/{1}", page.Earned, page.Total);
            int unseen = service.Unseen;
            _achievementsDot.gameObject.SetActive(unseen > 0);
            if (unseen > 0)
                _achievementsCount.text = unseen.ToString(Loc.Numbers);
        }

        private void OnAchievements()
        {
            if (IsOpen && !_awaitingInputDelay)
                _achievements.Open(_setup.NextRunHero != null ? _setup.NextRunHero.Id : null);
        }
    }
}
