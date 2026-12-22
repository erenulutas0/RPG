using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // The result's portrait (docs/90; the owner, 2026-12-22): at the left of the lines that say how the run ended, in the
    // forge's niche - the boss that felled the hero, in the phase it was in, or else the hero itself, glad of a way out and
    // broken by a defeat. The cause, the progress and the gold stand beside it, set from the left. The scene's own rows keep
    // their heights, so nothing under them moves; the offer, the achievements' card and what else is placed under the gold
    // stay in the middle of the ledger. Without a bust the lines stand as the scene placed them.
    public sealed partial class RunResultView
    {
        public const string PortraitName = "Result Portrait";
        private static readonly Color PlainNiche = new Color(.07f, .07f, .12f, 1f);

        // The rows' middle before the gold label moved aside for the portrait; null while it stands in the middle.
        private float? _middleX;

        // The portrait on show, for tests and captures; null without one.
        public Image Portrait { get; private set; }

        // Show, before the offer reads the layout, so the portrait rises with the lines beside it.
        private void SeatPortrait(EnemyDefinition killer)
        {
            RectTransform cause = _causeLabel.rectTransform, gold = _goldLabel.rectTransform;
            if (Portrait != null || !(gold.parent is RectTransform area))
                return;
            HeroDefinition hero = _setup.Hero != null ? _setup.Hero : _heroDefinition;
            bool lost = _setup.Run.Outcome == RunOutcome.Defeat;
            string boss = lost && !_setup.LastHurtByPit
                ? _setup.LastHurtByHazard != null ? BustArt.BossOfHazard(_setup.LastHurtByHazard) : killer != null ? killer.Id : null
                : null;
            Sprite bust = BustArt.Boss(boss, _setup.Warden != null && _setup.Warden.IsEnraged);
            Color light = BustArt.Light(bust != null ? boss : hero.Id);
            if (bust == null)
                bust = BustArt.OnResult(hero, !lost);
            if (bust == null)
                return;

            _middleX = gold.anchoredPosition.x + gold.rect.center.x;
            float left = cause.anchoredPosition.x + cause.rect.xMin, right = cause.anchoredPosition.x + cause.rect.xMax;
            float top = cause.anchoredPosition.y + cause.rect.yMax;
            BustLayout.OnResult(left, right, out float portraitX, out float wordsX, out float wordsWidth);

            RectTransform root = PortraitPart(area, PortraitName, null).rectTransform;
            root.SetSiblingIndex(cause.GetSiblingIndex());
            root.anchorMin = cause.anchorMin;
            root.anchorMax = cause.anchorMax;
            root.sizeDelta = new Vector2(BustLayout.ResultSide, BustLayout.ResultSide);
            root.anchoredPosition = new Vector2(portraitX, (top + GoldFoot()) / 2f);
            var niche = root.GetComponent<Image>();
            niche.color = PlainNiche;
            FrameNiche(root, niche);
            Image glow = PortraitPart(root, "Glow", BustArt.Glow);
            glow.enabled = glow.sprite != null;
            light.a = .55f;
            glow.color = light;
            Stretch(glow.rectTransform, Vector2.zero, Vector2.zero);
            Portrait = PortraitPart(root, "Bust", bust);
            Stretch(Portrait.rectTransform, Vector2.zero, Vector2.zero);

            foreach (Text line in new[] { _causeLabel, _progressLabel, _goldLabel })
            {
                RectTransform rect = line.rectTransform;
                rect.sizeDelta = new Vector2(wordsWidth, rect.sizeDelta.y);
                rect.anchoredPosition = new Vector2(wordsX, rect.anchoredPosition.y);
                line.alignment = TextAnchor.MiddleLeft;
            }
        }

        // The forge's painted niche round the portrait, where the scene has its set.
        private static void FrameNiche(RectTransform root, Image niche)
        {
            ScreenArtSet art = LanguageToggleView.Screens();
            if (art == null || art.PortraitFrame == null)
                return;
            niche.enabled = false;
            Image frame = PortraitPart(root, "Frame", art.PortraitFrame);
            frame.type = Image.Type.Sliced;
            Vector4 outset = art.PortraitFrameOutset;
            Stretch(frame.rectTransform, new Vector2(-outset.x, -outset.y), new Vector2(outset.z, outset.w));
        }

        private static Image PortraitPart(RectTransform parent, string name, Sprite sprite)
        {
            var part = new GameObject(name, typeof(RectTransform), typeof(Image));
            part.layer = parent.gameObject.layer;
            part.transform.SetParent(parent, false);
            var image = part.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }
    }
}
