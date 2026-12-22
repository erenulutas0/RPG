using Cryptforge.Core;
using Cryptforge.Progression.Achievements;
using Cryptforge.Progression.Trials;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The trial of the day on the map choice (docs/89, development/daily.txt): one card under the title - the day's kind, what
    // it does to the run and its goal, a line each, the stamp over its badge once the day has it - and at its end the button
    // to the stamps (TrialStampsView). A tap on the card starts the trial, stamped or not, whatever hero, tier and map the
    // rest of the panel has chosen: it lends its own. Without the switch none of it is built and the panel is as it was.
    public sealed partial class MapChoiceView
    {
        public const string TrialCardName = "Trial Card";

        private Button _trialCard;
        private Button _trialStamps;
        private Text _trialTitle;
        private Text _trialTwist;
        private Text _trialGoal;
        private Text _trialCount;
        private Text _trialWord;
        private GameObject _trialRibbon;
        private AchievementBadge _trialBadge;
        private AchievementBadgeArt _trialArt;
        private DailyTrial _trialShown;

        // For tests and captures.
        public Button TrialCard => _trialCard;
        public Button TrialStampsButton => _trialStamps;
        public DailyTrial TrialShown => _trialShown;
        public string TrialCardText => _trialCard == null ? string.Empty : _trialTitle.text + " | " + _trialTwist.text + " | " + _trialGoal.text;
        public bool TrialIsStamped => _trialRibbon != null && _trialRibbon.activeSelf;
        public TrialStampsView TrialStamps { get; private set; }

        // How far the panel's parts under the title stand down for the card.
        private float TrialShift => _setup.Trials != null ? TrialLayout.CardShift : 0f;

        private void AddTrialCard(Transform surface, Font font)
        {
            if (_setup.Trials == null)
                return;
            _trialArt = new AchievementBadgeArt(_setup);
            var card = new GameObject(TrialCardName, typeof(RectTransform), typeof(Image), typeof(Button));
            card.layer = surface.gameObject.layer;
            card.transform.SetParent(surface, false);
            AchievementUi.Place((RectTransform)card.transform, CardInset, TrialLayout.CardTop, TrialLayout.CardWidth, TrialLayout.CardHeight);
            _trialCard = card.GetComponent<Button>();
            _trialCard.targetGraphic = card.GetComponent<Image>();
            _trialCard.onClick.AddListener(ChooseTrial);

            _trialBadge = new AchievementBadge(card.transform, TrialCardName + " Badge");
            Put(_trialBadge.Root, TrialLayout.Badge);
            _trialTitle = TrialLine(card.transform, "Title", font, TrialLayout.TitleSize, TrialLayout.Title, AchievementUi.Gold, FontStyle.Bold);
            _trialTwist = TrialLine(card.transform, "Twist", font, TrialLayout.LineSize, TrialLayout.Twist, AchievementUi.Bright, FontStyle.Normal);
            _trialGoal = TrialLine(card.transform, "Goal", font, TrialLayout.LineSize, TrialLayout.Goal, AchievementUi.Bright, FontStyle.Normal);

            Image ribbon = AchievementUi.Part(card.transform, TrialCardName + " Stamp");
            ribbon.color = AchievementUi.Dot;
            Put(ribbon.rectTransform, TrialLayout.Ribbon);
            _trialRibbon = ribbon.gameObject;
            _trialWord = AchievementUi.Label(ribbon.transform, TrialCardName + " Stamp Word", font, 25, 18, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            AchievementUi.Stretch(_trialWord.rectTransform, 8f, 2f, 8f, 2f);

            var stamps = new GameObject(TrialCardName + " Stamps", typeof(RectTransform), typeof(Image), typeof(Button));
            stamps.layer = card.layer;
            stamps.transform.SetParent(card.transform, false);
            Put((RectTransform)stamps.transform, TrialLayout.StampsButton);
            _trialStamps = stamps.GetComponent<Button>();
            _trialStamps.targetGraphic = stamps.GetComponent<Image>();
            AchievementUi.Paint(_trialStamps, _trialArt.Screens, false);
            _trialStamps.onClick.AddListener(OpenTrialStamps);
            _trialCount = AchievementUi.Label(stamps.transform, TrialCardName + " Stamps Word", font, 27, 20, TextAnchor.MiddleCenter, AchievementUi.Bright, FontStyle.Bold);
            AchievementUi.Stretch(_trialCount.rectTransform, 12f, 12f, 12f, 12f);
            RefreshTrialCard();
        }

        private static Text TrialLine(Transform card, string name, Font font, int size, ResumeOfferLayout.Box box, Color colour, FontStyle style)
        {
            Text line = AchievementUi.Label(card, TrialCardName + " " + name, font, size, TrialLayout.LineLeast, TextAnchor.MiddleLeft, colour, style);
            Put(line.rectTransform, box);
            return line;
        }

        private static void Put(RectTransform rect, ResumeOfferLayout.Box box) => AchievementUi.Place(rect, box.X, box.Y, box.Width, box.Height);

        // Today's trial, in the language the game speaks.
        private void RefreshTrialCard()
        {
            if (_trialCard == null)
                return;
            TrialService trials = _setup.Trials;
            _trialShown = trials.Today;
            bool stamped = trials.Stamps.Has(_trialShown.Day);
            _trialTitle.text = TrialWords.CardTitle(_trialShown.Kind);
            _trialTwist.text = TrialWords.Twist(_trialShown.Kind);
            _trialGoal.text = TrialWords.GoalLine(_trialShown, stamped);
            _trialWord.text = TrialWords.Stamped;
            _trialCount.text = TrialWords.StampsButton(trials.Stamps.Count);
            _trialRibbon.SetActive(stamped);
            _trialBadge.ShowIcon(_trialArt, TrialWords.Icon(_trialShown.Kind.Id), stamped ? AchievementTier.Hard : AchievementTier.Medium);
            // The forge's lit card while the day waits for its stamp.
            AchievementUi.Dress((Image)_trialCard.targetGraphic, _trialArt.Screens == null ? null
                : _trialArt.Screens.CardFor(stamped ? Progression.UnlockStatus.Owned : Progression.UnlockStatus.Equipped), AchievementUi.Smoke);
        }

        // The app came back: midnight may have passed, or the clock been set.
        private void OnApplicationFocus(bool focused)
        {
            if (focused && _trialCard != null && !_chosen && IsOpen && _setup.Trials.Today.Day != _trialShown.Day)
                RefreshTrialCard();
        }

        // The card tapped, after the input delay: the scene loads again as the trial, the panel standing until it goes.
        public void ChooseTrial()
        {
            if (_chosen || !IsOpen || _trialCard == null || Time.unscaledTime < _inputEnabledAt || !_setup.StartTrial(_trialShown))
                return;
            _chosen = true;
            SetInteractable(false);
        }

        public void OpenTrialStamps()
        {
            if (_chosen || !IsOpen || Time.unscaledTime < _inputEnabledAt)
                return;
            if (TrialStamps == null)
            {
                TrialStamps = gameObject.AddComponent<TrialStampsView>();
                TrialStamps.Initialize(_setup, _trialTitle.font, HoldInput);
            }
            TrialStamps.Open();
        }

        private void SetTrialInteractable(bool interactable)
        {
            if (_trialCard == null)
                return;
            _trialCard.interactable = interactable;
            _trialStamps.interactable = interactable;
        }
    }
}
