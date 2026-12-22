using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression.Achievements;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The notice of an achievement earned during a run (ArtDirection 2026-12-17 achievements-ui, section 1): a smoked plate
    // under the floor clock with the badge pinned over its left end, "Achievement: Hammer Time", in and out by
    // AchievementToastQueue's times on the run's own clock, so a level-up or a pause holds it with the fight. It takes no
    // tap and stops nothing. A new one waits while the boss's reveal holds the fight, and gives way to a new player's hint and
    // to a boss's words, whose plate can stand over its place. Built with the HUD at load, its
    // glyphs with it (TextPrewarm), so nothing is made in the frame of a kill; AchievementService adds it, behind
    // development/achievements.txt.
    [AddComponentMenu("")]
    public sealed class AchievementToastView : MonoBehaviour
    {
        public const string PlateName = "Achievement Toast";
        // On the HUD's 1080-wide safe area, from its top: under the floor clock (262 to 326), or under the boss's name, bar
        // and the clock that steps below them (to 402). The badge stands (BadgeSize - Height) / 2 past the plate both ways.
        internal const float Top = 350f;
        internal const float TopUnderBoss = 426f;
        internal const float Height = 84f;
        internal const float MaxWidth = 960f;
        internal const float BadgeSize = 112f;
        // The badge's centre from the plate's left end; the words begin past the badge.
        internal const float BadgeCentre = 34f;
        internal const float TextLeft = 104f;
        internal const float TextRight = 34f;
        // One size: every line fits the widest plate at it (AchievementFlowTests), so its glyphs are warmed at one size.
        internal const int LineSize = 36;

        private CombatSetup _setup;
        private AchievementToastQueue _queue;
        private AbilityController _ability;
        private FirstRunGuideView _guide;
        private BossBarkView _bark;
        private AchievementBadgeArt _art;
        private AchievementBadge _badge;
        private RectTransform _plate;
        private Image _plateImage;
        private Text _label;
        private CanvasGroup _group;
        private bool _built;
        private float _alpha = -1f;
        private bool _underBoss;

        // For tests and captures.
        public bool IsShowing => _plate != null && _plate.gameObject.activeSelf;
        public string ShownLine => _label != null ? _label.text : string.Empty;
        internal RectTransform Plate => _plate;
        internal Text Label => _label;

        internal void Initialize(CombatSetup setup, AchievementService service, AbilityController ability)
        {
            _setup = setup;
            _queue = service.Toasts;
            _ability = ability;
        }

        // After every Awake: the HUD's parts stand.
        private void Start()
        {
            _guide = GetComponent<FirstRunGuideView>();
            _bark = GetComponent<BossBarkView>();
            Build();
        }

        private void Update()
        {
            if (!_built || _queue == null)
                return;
            bool blocked = _setup.IsChoosingMap || (_ability != null && _ability.IsHeld) || _setup.Run.HasEnded;
            bool anotherSpeaks = (_guide != null && _guide.Guide != null && _guide.Guide.Speaks) || (_bark != null && _bark.IsBarking);
            if (_queue.Step(Time.deltaTime, blocked, anotherSpeaks))
                Show();
            // In the frame the clock steps below the boss's bar, and in its Update as the clock's own; not shown yet too, or a
            // notice begun just before the boss stood would come up for a frame in the clock's new place.
            if (_underBoss != (_setup.Encounters.GateBoss != null))
            {
                _underBoss = !_underBoss;
                Stand();
            }
            float alpha = _queue.Shown;
            if (alpha == _alpha)
                return;
            _alpha = alpha;
            _group.alpha = alpha;
            if (_plate.gameObject.activeSelf != alpha > 0f)
                _plate.gameObject.SetActive(alpha > 0f);
        }

        private void Show()
        {
            string id = _queue.Id;
            AchievementTier tier = AchievementCatalogue.TierOf(id);
            string name = AchievementUi.Coloured(AchievementWords.Name(id), AchievementUi.Bright);
            string line = _queue.More > 0
                ? Loc.Format("achievement.toast_more", "Achievement: {name} +{n}", ("name", name), ("n", _queue.More))
                : Loc.Format("achievement.toast", "Achievement: {name}", ("name", name));
            _label.text = line;
            float width = Mathf.Min(MaxWidth, AchievementUi.WidthOf(_label, line) + 4f + TextLeft + TextRight);
            _plate.sizeDelta = new Vector2(width, Height);
            _badge.Show(_art, id, tier, true);
            // A hard one's plate is the forge's lit one; every badge already wears its tier.
            if (_art.Screens != null)
                _plateImage.sprite = tier == AchievementTier.Hard ? _art.Screens.Primary : _art.Screens.Secondary;
            _underBoss = _setup.Encounters.GateBoss != null;
            Stand();
            _plate.SetAsLastSibling();
        }

        private void Stand() => _plate.anchoredPosition = new Vector2(0f, -(_underBoss ? TopUnderBoss : Top));

        // In the HUD's safe area (the skill button's parent, as SkillToastView); nothing without a HUD.
        private void Build()
        {
            RectTransform area = null;
            foreach (AbilityButtonView button in FindObjectsByType<AbilityButtonView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (button.gameObject.scene == gameObject.scene && button.Slot == 1)
                    area = button.transform.parent as RectTransform;
            }
            if (area == null)
                return;
            _art = new AchievementBadgeArt(_setup);
            _plateImage = AchievementUi.Part(area, PlateName);
            _plate = _plateImage.rectTransform;
            _plate.anchorMin = _plate.anchorMax = _plate.pivot = new Vector2(.5f, 1f);
            _plate.sizeDelta = new Vector2(MaxWidth, Height);
            _group = _plate.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            // The forge's secondary plate: a brass rim, as the design's, that reads over lava and stone.
            AchievementUi.Dress(_plateImage, _art.Screens != null ? _art.Screens.Secondary : null, AchievementUi.Smoke);

            Text source = area.GetComponentInChildren<Text>(true);
            _label = AchievementUi.Label(_plate, PlateName + " Line", source != null ? source.font : null, LineSize, LineSize,
                TextAnchor.MiddleLeft, AchievementUi.Gold);
            AchievementUi.Stretch(_label.rectTransform, TextLeft, 10f, TextRight, 10f);

            _badge = new AchievementBadge(_plate, PlateName + " Badge");
            _badge.Root.anchorMin = _badge.Root.anchorMax = new Vector2(0f, .5f);
            _badge.Root.pivot = new Vector2(.5f, .5f);
            _badge.Root.anchoredPosition = new Vector2(BadgeCentre, 0f);
            _badge.Root.sizeDelta = new Vector2(BadgeSize, BadgeSize);
            Stand();
            Prewarm();
            _plate.gameObject.SetActive(false);
            _built = true;
        }

        // What this run's hero can be told of.
        private void Prewarm()
        {
            var names = new System.Text.StringBuilder();
            string hero = _setup.Hero != null ? _setup.Hero.Id : null;
            foreach (AchievementDefinition d in AchievementLive.For(new[] { hero }))
                names.Append(AchievementWords.Name(d.Id));
            string characters = TextPrewarm.Characters(names.ToString(),
                Loc.Text("achievement.toast_more", "Achievement: {name} +{n}"), TextPrewarm.Digits);
            TextPrewarm.On(gameObject).Add(_label, characters);
        }

        private void OnDisable()
        {
            if (_plate != null)
                _plate.gameObject.SetActive(false);
        }
    }
}
