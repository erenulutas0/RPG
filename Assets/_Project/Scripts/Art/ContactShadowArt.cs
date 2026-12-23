using System;

namespace Cryptforge.Art
{
    // One small ground ellipse shared by every actor, darkest under the feet and gone at its rim. No light, outline, or baked
    // body shape. Four times finer than the placeholders' grid and smoothly filtered: it lies under bodies painted at 128
    // texels a unit, where the four hard steps it had until 2026-12-23 showed as blocks.
    public static class ContactShadowArt
    {
        private const int Fineness = 4;
        public const int Width = 32 * Fineness;
        public const int Height = 16 * Fineness;
        // The patch stays one world unit wide at scale 1.
        public const float TexelsPerUnit = 32f * Fineness;
        public const byte Darkest = 132;

        public static PixelCanvas Draw()
        {
            var canvas = new PixelCanvas(Width, Height);
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    double nx = (x + .5 - Width * .5) / (15 * Fineness);
                    double ny = (y + .5 - Height * .5) / (7 * Fineness);
                    double within = 1 - nx * nx - ny * ny;
                    // As dark over the whole patch as the four steps were (70 of 255 on average).
                    if (within > 0)
                        canvas.Set(x, y, new Rgba(9, 10, 20, (byte)Math.Round(Darkest * Math.Pow(within, .88))));
                }
            }
            return canvas;
        }

        // Conservatively fit the whole sprite rectangle on the diamond. Near a rim the footprint contracts rather
        // than painting darkness onto the vertical face/void. Inputs are projected world units relative to the arena.
        public static float Fit(ArenaGeometry geometry, float x, float y, float width)
        {
            if (!(width > 0f) || float.IsInfinity(width))
                throw new ArgumentOutOfRangeException(nameof(width));
            float halfDepth = (geometry.WorldTop - geometry.WorldBottom) * .5f;
            float available = 1f - Math.Abs(x) / geometry.HalfWidth - Math.Abs(y - geometry.WorldMiddle) / halfDepth;
            float footprint = width * .5f / geometry.HalfWidth + width * .25f / halfDepth;
            return Math.Max(0f, Math.Min(1f, (available - .00001f) / footprint));
        }
    }
}
