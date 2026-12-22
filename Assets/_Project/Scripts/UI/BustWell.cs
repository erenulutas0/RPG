using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.UI
{
    // A bust in a picture's well (docs/90): the well's own image keeps the sprite, as every screen and test reads it, but
    // draws nothing; the bust stands in it larger than the well, over a glow in the hero's colour, both cut by the well's edge.
    internal static class BustWell
    {
        public const string BustName = "Bust";
        public const string GlowName = "Bust Glow";
        private const float GlowStrength = .42f;

        // Shows sprite in the well, or nothing without one. tint shades a locked hero.
        internal static void Show(Image well, Sprite sprite, Color light, Color tint)
        {
            well.sprite = sprite;
            well.enabled = sprite != null;
            well.color = Color.clear;
            well.canvasRenderer.cullTransparentMesh = true;
            RectTransform rect = well.rectTransform;
            if (well.GetComponent<RectMask2D>() == null)
                well.gameObject.AddComponent<RectMask2D>();
            Image glow = Part(rect, GlowName, BustArt.Glow);
            Image bust = Part(rect, BustName, sprite);
            glow.enabled = sprite != null && glow.sprite != null;
            bust.enabled = sprite != null;
            light.a = GlowStrength * tint.grayscale;
            glow.color = light;
            bust.color = tint;
            Fill(glow.rectTransform);
            // By the well's height alone, so it holds however wide the well is laid later.
            RectTransform b = bust.rectTransform;
            b.anchorMin = new Vector2(.5f, BustLayout.WellFoot);
            b.anchorMax = new Vector2(.5f, BustLayout.WellHead);
            b.pivot = new Vector2(.5f, .5f);
            b.anchoredPosition = Vector2.zero;
            b.sizeDelta = Vector2.zero;
            if (!bust.TryGetComponent(out AspectRatioFitter fitter))
                fitter = bust.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
            fitter.aspectRatio = 1f;
        }

        private static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Image Part(RectTransform well, string name, Sprite sprite)
        {
            Transform found = well.Find(name);
            if (found == null)
            {
                var part = new GameObject(name, typeof(RectTransform), typeof(Image));
                part.layer = well.gameObject.layer;
                part.transform.SetParent(well, false);
                found = part.transform;
            }
            var image = found.GetComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            return image;
        }
    }
}
