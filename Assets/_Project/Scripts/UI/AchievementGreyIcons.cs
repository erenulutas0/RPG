using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Cryptforge.UI
{
    // An icon's grey twin for the badge of an achievement not earned yet. The interface's own material only multiplies by a
    // colour, which darkens an icon and leaves its hue, and a shader that takes the hue away is one more variant to ship:
    // the twin is a small copy of the icon, made once, the first time the page shows it locked. The icons' textures cannot
    // be read on the CPU, so the copy goes over the GPU. Where that fails the icon itself is shown, darkened as before.
    internal sealed class AchievementGreyIcons : IDisposable
    {
        // A badge's icon is drawn at most 86 units across (AchievementsView.BadgeSize by AchievementBadgeArt.PaintedShare).
        internal const int Side = 128;

        private readonly Dictionary<Sprite, Sprite> _made = new Dictionary<Sprite, Sprite>();

        internal Sprite Of(Sprite icon)
        {
            if (icon == null)
                return null;
            if (!_made.TryGetValue(icon, out Sprite grey))
                _made[icon] = grey = Make(icon);
            return grey != null ? grey : icon;
        }

        private static Sprite Make(Sprite icon)
        {
            Texture source = icon.texture;
            if (source == null || icon.packed)
                return null;
            Rect rect = icon.rect;
            float scale = Side / Mathf.Max(rect.width, rect.height);
            int width = Mathf.Max(1, Mathf.RoundToInt(rect.width * scale)), height = Mathf.Max(1, Mathf.RoundToInt(rect.height * scale));
            var share = new Vector2(rect.width / source.width, rect.height / source.height);
            var from = new Vector2(rect.x / source.width, rect.y / source.height);
            RenderTexture before = RenderTexture.active;
            RenderTexture copy = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = icon.name + " Grey", hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp
            };
            try
            {
                Graphics.Blit(source, copy, share, from);
                RenderTexture.active = copy;
                texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                Color32[] pixels = texture.GetPixels32();
                Drain(pixels);
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(copy);
            }
            var made = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
            made.name = texture.name;
            made.hideFlags = HideFlags.DontSave;
            return made;
        }

        // Each pixel to the light the eye takes it for, its coverage kept.
        internal static void Drain(Color32[] pixels)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                var light = (byte)((p.r * 77 + p.g * 150 + p.b * 29) >> 8);
                pixels[i] = new Color32(light, light, light, p.a);
            }
        }

        public void Dispose()
        {
            foreach (Sprite grey in _made.Values)
            {
                if (grey == null)
                    continue;
                Object.Destroy(grey.texture);
                Object.Destroy(grey);
            }
            _made.Clear();
        }
    }
}
