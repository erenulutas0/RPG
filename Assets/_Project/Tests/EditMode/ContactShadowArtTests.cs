using System;
using Cryptforge.Art;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    public sealed class ContactShadowArtTests
    {
        [Test]
        public void ShadowHasTransparentPaddingAndASymmetricTranslucentContactCentre()
        {
            PixelCanvas canvas = ContactShadowArt.Draw();
            for (int y = 0; y < canvas.Height; y++)
            {
                for (int x = 0; x < canvas.Width; x++)
                {
                    Rgba pixel = canvas.Get(x, y);
                    Assert.That(pixel, Is.EqualTo(canvas.Get(canvas.Width - x - 1, y)));
                    Assert.That(pixel, Is.EqualTo(canvas.Get(x, canvas.Height - y - 1)));
                    Assert.That(pixel.A, Is.LessThanOrEqualTo(ContactShadowArt.Darkest), "Never obscure floor information with opaque black.");
                    if (x == 0 || y == 0 || x == canvas.Width - 1 || y == canvas.Height - 1)
                        Assert.That(pixel.IsTransparent, Is.True);
                }
            }
            Assert.That(canvas.Width / ContactShadowArt.TexelsPerUnit, Is.EqualTo(1f), "One unit wide.");
            Assert.That((int)ContactShadowArt.Darkest, Is.EqualTo(132));
            Assert.That(canvas.Get(canvas.Width / 2, canvas.Height / 2).A, Is.GreaterThanOrEqualTo(131));
        }

        // From its middle to its rim it only fades, and by no visible step; over the whole patch as dark as it was.
        [Test]
        public void ItFadesWithoutAStepAndIsAsDarkAsTheFourStepsWere()
        {
            PixelCanvas canvas = ContactShadowArt.Draw();
            int middle = canvas.Height / 2;
            for (int x = canvas.Width / 2 + 1; x < canvas.Width; x++)
                Assert.That(canvas.Get(x - 1, middle).A - canvas.Get(x, middle).A, Is.InRange(0, 8), "At " + x);
            double sum = 0;
            int covered = 0;
            foreach (Rgba pixel in canvas.Pixels)
            {
                sum += pixel.A;
                covered += pixel.IsTransparent ? 0 : 1;
            }
            Assert.That(sum / covered, Is.EqualTo(70).Within(2));
        }

        [Test]
        public void FootprintsStayOnBothShiftedAndSymmetricPlatformsIncludingTheirRims()
        {
            foreach (ArenaGeometry geometry in new[] { new ArenaGeometry(-9, 9, 9), new ArenaGeometry(-3, 14, 3.3f) })
            {
                foreach (float width in new[] { .38f, .78f, 1.26f })
                {
                    for (int s = 0; s <= 20; s++)
                    {
                        for (int t = 0; t <= 20; t++)
                        {
                            geometry.TopPoint(s / 20f, t / 20f, out float x, out float y);
                            float fit = ContactShadowArt.Fit(geometry, x, y, width);
                            Assert.That(fit, Is.InRange(0f, 1f));
                            foreach (int dx in new[] { -1, 1 })
                            foreach (int dy in new[] { -1, 1 })
                            {
                                float px = x + dx * width * .5f * fit;
                                float py = y + dy * width * .25f * fit;
                                float bounds = Math.Abs(px) / geometry.HalfWidth +
                                    Math.Abs(py - geometry.WorldMiddle) / ((geometry.WorldTop - geometry.WorldBottom) * .5f);
                                Assert.That(bounds, Is.LessThanOrEqualTo(1.000001f), "All four quad corners stay on the floor.");
                            }
                        }
                    }
                    Assert.That(ContactShadowArt.Fit(geometry, 0, geometry.WorldMiddle, width), Is.EqualTo(1));
                    Assert.That(ContactShadowArt.Fit(geometry, geometry.HalfWidth + 1, geometry.WorldMiddle, width), Is.Zero);
                }
            }
        }
    }
}
