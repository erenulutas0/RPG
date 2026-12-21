using Cryptforge.Art;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The battle HUD's visible readability fixes (ArtDirection/2026-12-17/hud-audit), behind development/hud-clear.txt:
    // RunHud adds it only with the switch on, so without it nothing here runs and the HUD is the scene's. Every number is
    // HudLayout.Clear's. It moves and resizes the scene's own parts and never touches what RunHud and AbilityButtonView
    // drive (texts, fill amounts); the painted parts wait for HudArtView's Start, so they are done in the first LateUpdate,
    // before the first frame is drawn.
    public sealed class HudClearView : MonoBehaviour
    {
        private Text _heroLabel;
        private RectTransform _heroTrack;
        private RectTransform _stamina;
        private Image _experienceBar;
        private float _barRight;
        private float _labelRight;
        private AbilityButtonView _ability;
        private Sprite _experienceFill;
        private bool _painted;
        private bool _besideSkill;

        // Whether the hero's bar stands short of the third skill's button. For tests.
        public bool IsBesideSkill => _besideSkill;

        internal void Initialize(Text heroLabel, Image heroBar, Text experienceLabel, Image experienceBar, Text gold, Text bossName)
        {
            _heroLabel = heroLabel;
            _experienceBar = experienceBar;
            _heroTrack = heroBar.rectTransform.parent as RectTransform;
            _barRight = Right(_heroTrack);
            _labelRight = Right(heroLabel.rectTransform);
            BestFit(heroLabel, HudLayout.Clear.HeroLabelMinSize);

            experienceLabel.fontSize = HudLayout.Clear.ExperienceLabelSize;
            BestFit(experienceLabel, HudLayout.Clear.MinSize(HudLayout.Clear.ExperienceLabelSize));
            Band(experienceLabel.rectTransform, HudLayout.Clear.ExperienceLabelFoot, HudLayout.Clear.ExperienceLabelHeight);
            Band(experienceBar.rectTransform.parent as RectTransform, HudLayout.Clear.ExperienceBarFoot,
                HudLayout.Clear.ExperienceBarHeight);

            if (gold != null)
            {
                gold.alignment = TextAnchor.MiddleLeft;
                Across(gold.rectTransform, HudLayout.Clear.GoldCountLeft, HudLayout.Clear.GoldCountRight);
            }
            if (bossName != null)
            {
                bossName.fontSize = HudLayout.Clear.BossNameSize;
                BestFit(bossName, HudLayout.Clear.MinSize(HudLayout.Clear.BossNameSize));
            }
        }

        // A room pip as tall as the audit asks, about its middle; RunHud's later pips are copies of these.
        internal static void Raise(Image pip)
        {
            if (pip == null)
                return;
            RectTransform rect = pip.rectTransform;
            float grown = HudLayout.Clear.RoomPipHeight - rect.sizeDelta.y;
            rect.sizeDelta += new Vector2(0f, grown);
            rect.anchoredPosition += new Vector2(0f, (rect.pivot.y - .5f) * grown);
        }

        private void LateUpdate()
        {
            if (!_painted)
            {
                _painted = true;
                PaintExperience();
                FindParts();
            }
            bool beside = _ability != null && _ability.SkillButton(3) is AbilityButtonView skill && skill.gameObject.activeSelf;
            if (beside == _besideSkill)
                return;
            _besideSkill = beside;
            float right = HudLayout.Clear.BarRightBesideSkill;
            SetRight(_heroTrack, beside ? right : _barRight);
            SetRight(_heroLabel.rectTransform, beside ? right : _labelRight);
            if (_stamina != null)
                SetRight(_stamina, beside ? right : _barRight);
        }

        // The experience bar's trough a lighter tone than the panel and its fill the gold of the coins and the frame.
        private void PaintExperience()
        {
            HudArtView hud = FindFirstObjectByType<HudArtView>();
            Image trough = hud != null && hud.Experience != null ? hud.Experience.Trough
                : _experienceBar.rectTransform.parent.GetComponent<Image>();
            if (trough != null)
            {
                trough.sprite = null;
                trough.color = Colour(HudLayout.Clear.ExperienceTrough);
            }
            byte[][] rows = HudLayout.Clear.ExperienceFill;
            var canvas = new PixelCanvas(4, rows.Length);
            for (int i = 0; i < rows.Length; i++)
                canvas.FillRect(0, rows.Length - 1 - i, canvas.Width, 1, new Rgba(rows[i][0], rows[i][1], rows[i][2]));
            _experienceFill = PixelSpriteFactory.CreateSprite(canvas, "Experience Fill Clear", PixelSpriteFactory.Centre);
            _experienceBar.sprite = _experienceFill;
            _experienceBar.color = Color.white;
        }

        private void FindParts()
        {
            foreach (AbilityButtonView button in FindObjectsByType<AbilityButtonView>(FindObjectsSortMode.None))
                if (button.Slot == 1)
                    _ability = button;
            HeroStaminaView stamina = FindFirstObjectByType<HeroStaminaView>(FindObjectsInactive.Include);
            if (stamina == null || stamina.Track == null)
                return;
            _stamina = stamina.Track.rectTransform;
            Across(_stamina, HudLayout.Clear.StaminaLeft, _barRight);
            Text word = stamina.Word;
            if (word == null)
                return;
            word.fontSize = HudLayout.Clear.MovementLabelSize;
            RectTransform box = word.rectTransform;
            float middle = box.anchoredPosition.y + (.5f - box.pivot.y) * box.sizeDelta.y;
            box.sizeDelta = new Vector2(HudLayout.Clear.MovementLabelWidth, HudLayout.Clear.MovementLabelHeight);
            box.anchoredPosition = new Vector2(box.anchoredPosition.x, middle - (.5f - box.pivot.y) * box.sizeDelta.y);
            HeroStaminaView.FitWord(word);
        }

        // These labels are the scene's, at one fixed size: best fit from it down to the minimum, on one line.
        private static void BestFit(Text label, int minimum)
        {
            label.resizeTextMaxSize = label.fontSize;
            label.resizeTextMinSize = Mathf.Min(minimum, label.fontSize);
            label.resizeTextForBestFit = true;
        }

        // The HUD's bars and lines are anchored at the safe area's left edge, so x is their distance from it.
        private static float Right(RectTransform rect) =>
            rect.anchoredPosition.x + (1f - rect.pivot.x) * rect.sizeDelta.x;

        private static float Left(RectTransform rect) => rect.anchoredPosition.x - rect.pivot.x * rect.sizeDelta.x;

        private static void SetRight(RectTransform rect, float right) => Across(rect, Left(rect), right);

        private static void Across(RectTransform rect, float left, float right)
        {
            rect.sizeDelta = new Vector2(right - left, rect.sizeDelta.y);
            rect.anchoredPosition = new Vector2(left + rect.pivot.x * (right - left), rect.anchoredPosition.y);
        }

        // Between foot and foot + height over the safe area's foot, for a rect anchored to it.
        private static void Band(RectTransform rect, float foot, float height)
        {
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, foot + rect.pivot.y * height);
        }

        internal static Color32 Colour(byte[] tone) => new Color32(tone[0], tone[1], tone[2], 255);

        private void OnDestroy() => PixelSpriteFactory.Destroy(_experienceFill);
    }
}
