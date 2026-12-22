using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Localisation;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The new player's hints on the HUD (development/first-run.txt): how to walk, what the stamina bar is, what skill 1 is
    // for. FirstRunGuide says which and when; this view tells it what the run is doing and draws its one line on a plate that
    // looks and stands as the forged skills' toast does (SkillToastView, whose measures it takes), so the game speaks to the
    // player from one place. The two never stand together: a toast on screen holds the guide, a hint holds the toast; and so
    // with an achievement's notice (AchievementToastView).
    // Nothing of it catches a tap. The plate is built with the first hint; a returning player's run builds nothing and
    // switches the view off.
    public sealed class FirstRunGuideView : MonoBehaviour
    {
        public const string PlateName = "First Run Hint";
        private const float FadeSeconds = .25f;
        // A frame's step longer than this is a pad, a dash or the hero put down somewhere, not the player's walk.
        private const float LongestStep = 1f;
        private static readonly Color Ivory = new Color(.933f, .910f, .851f, 1f);
        private static readonly Color Smoke = new Color(.07f, .06f, .09f, .82f);
        private static readonly Color Gold = new Color32(238, 191, 108, 255);

        private CombatSetup _setup;
        private AbilityController _controller;
        private HeroMovementInput _movement;
        private SkillToastView _toast;
        private FirstRunRecord _record;
        private string _skillKey;
        private float _walked;
        private Vector2 _stood;
        private string _drawn;
        private RectTransform _plate;
        private Image _plateImage;
        private Text _label;
        private CanvasGroup _group;

        // For tests and captures.
        internal FirstRunGuide Guide { get; private set; }
        public bool IsShowing => _plate != null && _plate.gameObject.activeSelf;
        public string ShownLine { get; private set; } = string.Empty;
        internal RectTransform Plate => _plate;
        internal Text Label => _label;

        internal void Initialize(CombatSetup setup, AbilityController controller, HeroMovementInput movement)
        {
            _setup = setup;
            _controller = controller;
            _movement = movement;
            _record = setup.FirstRun.Record;
            enabled = _record.NewPlayer;
            if (!enabled)
                return;
            string ability = setup.Hero != null && setup.Hero.Ability != null ? setup.Hero.Ability.Id : null;
            _skillKey = FirstRunRecord.SkillKey(ability);
            Guide = new FirstRunGuide(_record, ability);
            _toast = GetComponent<SkillToastView>();
            if (_toast != null)
                _toast.Held = () => Guide.Current != null;
        }

        private void Start()
        {
            if (_movement != null && _movement.Motion != null)
                _stood = new Vector2(_movement.Motion.X, _movement.Motion.Y);
        }

        private void Update()
        {
            if (_setup == null || _setup.Run == null)
                return;
            CountWalk();
            AbilityRuntime skill = _controller != null ? _controller.Ability : null;
            HeroStamina stamina = _movement != null ? _movement.Stamina : null;
            bool ready = skill != null && skill.IsReady;
            Guide.Step(new FirstRunMoment
            {
                Delta = Time.deltaTime,
                Blocked = _setup.IsChoosingMap || _setup.Pause == null || _setup.Pause.IsFrozen ||
                          (_controller != null && _controller.IsHeld) || (_toast != null && _toast.IsShowing) ||
                          (_setup.Achievements != null && _setup.Achievements.Toasts.Id != null),
                Ended = _setup.Run.HasEnded,
                Walked = _walked,
                StaminaOn = stamina != null && stamina.Enabled,
                StaminaFraction = stamina != null ? stamina.Fraction : 1f,
                SkillReady = ready,
                // The enemies are only looked for while the hint is still owed.
                EnemyInReach = ready && _record.IsOwed(_skillKey) && _controller.HasTargetInReach(1),
                SkillUses = skill != null ? skill.UsesMade : 0
            });
            Draw();
        }

        // The hero's own steps under the stick: not a pad's flight, a dash or a new floor's first place.
        private void CountWalk()
        {
            if (_movement == null || _movement.Motion == null)
                return;
            var now = new Vector2(_movement.Motion.X, _movement.Motion.Y);
            float step = Vector2.Distance(now, _stood);
            _stood = now;
            if (_movement.IsMoving && _movement.Steer != Vector2.zero && step < LongestStep)
                _walked += step;
        }

        private void Draw()
        {
            if (!Guide.IsVisible)
            {
                if (IsShowing)
                    _plate.gameObject.SetActive(false);
                if (Guide.Current == null)
                    _drawn = null;
                return;
            }
            if (!Build())
                return;
            if (_drawn != Guide.Current)
                Write(Guide.Current);
            if (!_plate.gameObject.activeSelf)
            {
                _plate.SetAsLastSibling();
                _plate.gameObject.SetActive(true);
            }
            _group.alpha = Mathf.Clamp01(Mathf.Min(Guide.Elapsed, Guide.Lasts - Guide.Elapsed) / FadeSeconds);
        }

        private void Write(string key)
        {
            _drawn = key;
            ShownLine = LineFor(key);
            TakePlate();
            _label.text = ShownLine;
            // As wide as the line at its full size, within the widest, as the toast's plate is.
            TextGenerationSettings settings = _label.GetGenerationSettings(Vector2.zero);
            settings.resizeTextForBestFit = false;
            settings.fontSize = SkillToastView.LineSize;
            float scale = _label.pixelsPerUnit > 0f ? _label.pixelsPerUnit : 1f;
            float line = _label.cachedTextGeneratorForLayout.GetPreferredWidth(ShownLine, settings) / scale;
            _plate.sizeDelta = new Vector2(Mathf.Min(SkillToastView.MaxWidth, line + 2f * SkillToastView.PadX),
                SkillToastView.Height);
        }

        private string LineFor(string key)
        {
            if (key == FirstRunRecord.Move)
                return Loc.Format("first_run.move", "{0} to walk: attacks are automatic", InGold(Loc.Text("first_run.move_verb", "Drag")));
            if (key == FirstRunRecord.Stamina)
                return Loc.Format("first_run.stamina", "{0} is running out: stand still to refill it",
                    InGold(Loc.Text("hud.stamina_label", "MOVE")));
            AbilityDefinition skill = _setup.Hero.Ability;
            return Loc.Format("skills.toast", "{0}: {1}", InGold(AbilityText.Name(skill)), AbilityText.TapHint(skill));
        }

        private static string InGold(string word) => "<color=#" + ColorUtility.ToHtmlStringRGB(Gold) + ">" + word + "</color>";

        // The plate in the HUD's safe area (the ability button's parent), built once; false without a HUD to put it in.
        private bool Build()
        {
            if (_plate != null)
                return true;
            RectTransform area = null;
            foreach (AbilityButtonView button in FindObjectsByType<AbilityButtonView>(FindObjectsSortMode.None))
                if (button.Slot == 1)
                    area = button.transform.parent as RectTransform;
            if (area == null)
                return false;

            var plate = new GameObject(PlateName, typeof(RectTransform));
            plate.layer = area.gameObject.layer;
            _plate = (RectTransform)plate.transform;
            _plate.SetParent(area, false);
            _plate.anchorMin = _plate.anchorMax = _plate.pivot = new Vector2(.5f, 0f);
            _plate.anchoredPosition = new Vector2(0f, SkillToastView.Bottom);
            _plateImage = plate.AddComponent<Image>();
            _plateImage.raycastTarget = false;
            _plateImage.color = Smoke;
            _group = plate.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;

            var line = new GameObject(PlateName + " Line", typeof(RectTransform));
            line.layer = plate.layer;
            var rect = (RectTransform)line.transform;
            rect.SetParent(_plate, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(SkillToastView.PadX, SkillToastView.PadY);
            rect.offsetMax = new Vector2(-SkillToastView.PadX, -SkillToastView.PadY);
            _label = line.AddComponent<Text>();
            _label.raycastTarget = false;
            Text source = area.GetComponentInChildren<Text>(true);
            _label.font = source != null && source.font != null ? source.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.fontSize = SkillToastView.LineSize;
            _label.color = Ivory;
            _label.alignment = TextAnchor.MiddleCenter;
            _label.horizontalOverflow = HorizontalWrapMode.Wrap;
            _label.verticalOverflow = VerticalWrapMode.Truncate;
            _label.resizeTextForBestFit = true;
            _label.resizeTextMinSize = SkillToastView.LineMinSize;
            _label.resizeTextMaxSize = SkillToastView.LineSize;
            _label.supportRichText = true;
            plate.SetActive(false);
            return true;
        }

        // The painted HUD's smoked band, or the flat smoke without it, as the toast wears it.
        private void TakePlate()
        {
            HudArtView hud = FindFirstObjectByType<HudArtView>();
            if (hud == null || !hud.UsesPaintedArt || hud.Art == null || hud.Art.BossNamePlate == null)
                return;
            _plateImage.sprite = hud.Art.BossNamePlate;
            _plateImage.type = Image.Type.Simple;
            _plateImage.color = Color.white;
        }
    }
}
