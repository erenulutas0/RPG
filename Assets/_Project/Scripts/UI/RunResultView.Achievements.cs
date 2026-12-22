using System.Collections.Generic;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression.Achievements;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The result screen's card of what the run earned (ArtDirection 2026-12-17 achievements-ui, section 2), under the gold
    // and the offer's row: up to three badges with their names and a "+1 more", a tap opening the achievements page. None
    // when the run earned none. It makes its room as the offer's row does (RunResultView.Offer.cs) and on top of it: the
    // parts above the gold's foot rise by half, those below sink by half, the surface grows. Where the screen is too short
    // for the badges it is one line of names instead. Behind development/achievements.txt.
    public sealed partial class RunResultView
    {
        public const string AchievementsCardName = "Achievements Card";
        // The card with badges, the one line, and the space each keeps to what stands above and below it.
        internal const float AchievementsCardHeight = 292f;
        internal const float AchievementsLineHeight = 92f;
        internal const float AchievementsGap = 14f;
        internal const float AchievementsWidth = 880f;
        // What the surface keeps to the safe area's ends.
        internal const float AchievementsMargin = 24f;
        internal const int AchievementsBadges = 3;

        private RectTransform _achievementsCard;

        // For tests and captures: the card shown, and whether it is the one line.
        public Button AchievementsCard { get; private set; }
        public bool AchievementsCardIsLine { get; private set; }
        public string AchievementsCardText { get; private set; } = string.Empty;

        private void ShowAchievements()
        {
            AchievementService service = _setup.Achievements;
            if (service == null || service.Earned.Count == 0 || _achievementsCard != null || _offerButton == null)
                return;
            if (_laidOut == null)
                CaptureLayout();
            var area = (RectTransform)_goldLabel.rectTransform.parent;
            float used = (_surface != null ? _surface.sizeDelta.y : 0f) + 2f * AchievementsMargin;
            AchievementsCardIsLine = area.rect.height - used < AchievementsCardHeight + AchievementsGap;
            float height = AchievementsCardIsLine ? AchievementsLineHeight : AchievementsCardHeight;
            float half = (height + AchievementsGap) / 2f;
            for (int i = 0; i < _laidOut.Count; i++)
            {
                if (_laidOut[i] != null)
                    _laidOut[i].anchoredPosition += new Vector2(0f, _laidOutAbove[i] ? half : -half);
            }
            if (_surface != null)
                _surface.sizeDelta += new Vector2(0f, 2f * half);
            if (_offerRow)
            {
                // The offer's own parts hang from the gold's foot, which has risen.
                Place((RectTransform)_offerButton.transform, ButtonCentre(), OfferButtonWidth, OfferButtonHeight);
                Place((RectTransform)_skipLink.transform, LinkCentre(), LinkWidth, LinkHeight);
                RedrawOffer();
            }
            BuildAchievementsCard(area, service.Earned, height);
            Place(_achievementsCard, GoldFoot() - (_offerRow ? OfferBand : 0f) - AchievementsGap / 2f - height / 2f, AchievementsWidth, height);
        }

        private void BuildAchievementsCard(RectTransform area, IReadOnlyList<string> earned, float height)
        {
            var art = new AchievementBadgeArt(_setup);
            var card = new GameObject(AchievementsCardName, typeof(RectTransform), typeof(Image), typeof(Button));
            card.layer = area.gameObject.layer;
            _achievementsCard = (RectTransform)card.transform;
            _achievementsCard.SetParent(area, false);
            AchievementsCard = card.GetComponent<Button>();
            var frame = card.GetComponent<Image>();
            AchievementsCard.targetGraphic = frame;
            AchievementUi.Dress(frame, art.Screens != null ? art.Screens.CardFor(Progression.UnlockStatus.Owned) : null, AchievementUi.Smoke);
            AchievementsCard.onClick.AddListener(OnAchievementsCard);

            Font font = _goldLabel.font;
            var names = new List<string>();
            for (int i = 0; i < earned.Count && i < AchievementsBadges; i++)
                names.Add(AchievementWords.Name(earned[i]));
            int more = earned.Count - names.Count;
            string all = string.Join(", ", names);
            string line = more > 0
                ? Loc.Format("result.achievements_line_more", "Achievements: {names} +{n}", ("names", all), ("n", more))
                : Loc.Format("result.achievements", "Achievements: {names}", ("names", all));
            AchievementsCardText = line;
            if (AchievementsCardIsLine)
            {
                Text words = AchievementUi.Label(_achievementsCard, AchievementsCardName + " Line", font, 30, 20, TextAnchor.MiddleCenter,
                    AchievementUi.Gold);
                AchievementUi.Stretch(words.rectTransform, 30f, 10f, 30f, 10f);
                words.text = line;
                return;
            }

            Text title = AchievementUi.Label(_achievementsCard, AchievementsCardName + " Title", font, 32, 22, TextAnchor.MiddleLeft,
                AchievementUi.Gold, FontStyle.Bold);
            AchievementUi.Band(title.rectTransform, 34f, 18f, 260f, 42f);
            title.text = Loc.Text("result.achievements_title", "This run's achievements");
            Text open = AchievementUi.Label(_achievementsCard, AchievementsCardName + " New", font, 30, 22, TextAnchor.MiddleRight,
                AchievementUi.Ember, FontStyle.Bold);
            AchievementUi.Place(open.rectTransform, AchievementsWidth - 34f - 220f, 18f, 220f, 42f);
            open.text = Loc.Format("result.achievements_new", "{0} new ›", earned.Count);

            // The badges share the card's width in equal places, the "+N" taking one of its own.
            int places = names.Count + (more > 0 ? 1 : 0);
            float width = (AchievementsWidth - 2f * 30f) / Mathf.Max(places, AchievementsBadges);
            float left = (AchievementsWidth - places * width) / 2f;
            for (int i = 0; i < names.Count; i++)
            {
                string id = earned[i];
                var badge = new AchievementBadge(_achievementsCard, AchievementsCardName + " Badge " + (i + 1));
                badge.Show(art, id, AchievementCatalogue.TierOf(id), true);
                AchievementUi.Place(badge.Root, left + i * width + (width - 136f) / 2f, 66f, 136f, 136f);
                Name(names[i], AchievementsCardName + " Name " + (i + 1), left + i * width, AchievementUi.Bright, FontStyle.Bold);
            }
            if (more <= 0)
                return;
            Image medal = AchievementUi.Part(_achievementsCard, AchievementsCardName + " More");
            medal.sprite = art.Dot;
            medal.color = AchievementUi.Gold;
            AchievementUi.Place(medal.rectTransform, left + names.Count * width + (width - 92f) / 2f, 88f, 92f, 92f);
            Image well = AchievementUi.Part(medal.rectTransform, AchievementsCardName + " More Well");
            well.sprite = art.Dot;
            well.color = new Color32(42, 30, 24, 255);
            AchievementUi.Stretch(well.rectTransform, 4f, 4f, 4f, 4f);
            Text count = AchievementUi.Label(medal.rectTransform, AchievementsCardName + " More Count", font, 36, 24, TextAnchor.MiddleCenter,
                AchievementUi.Ember, FontStyle.Bold);
            AchievementUi.Stretch(count.rectTransform, 8f, 8f, 8f, 8f);
            count.text = "+" + more.ToString(Loc.Numbers);
            Name(Loc.Text("result.achievements_more", "more"), AchievementsCardName + " More Word", left + names.Count * width, AchievementUi.Muted,
                FontStyle.Normal);

            void Name(string words, string name, float x, Color colour, FontStyle style)
            {
                Text label = AchievementUi.Label(_achievementsCard, name, font, 27, 20, TextAnchor.UpperCenter, colour, style);
                AchievementUi.Place(label.rectTransform, x + 6f, 206f, width - 12f, 66f);
                label.text = words;
            }
        }

        // The page over the result, on the run's own.
        private void OnAchievementsCard()
        {
            if (_awaitingInputDelay || OfferState == Monetisation.RewardOfferState.Showing || _forge.Achievements == null)
                return;
            _forge.Achievements.Open(_setup.Hero != null ? _setup.Hero.Id : null);
        }
    }
}
