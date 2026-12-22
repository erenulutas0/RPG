using Cryptforge.UI;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/90: where the busts stand, without a scene.
    public sealed class BustLayoutTests
    {
        [Test]
        public void ABustInAWellIsCutAboveAndBelowButKeepsItsFace()
        {
            Assert.That(BustLayout.WellHead - BustLayout.WellFoot, Is.EqualTo(BustLayout.WellZoom).Within(1e-5f));
            Assert.That(BustLayout.WellFoot, Is.LessThan(0f), "It stands on the well's edge, never over it.");
            // What goes above: at most a tenth of the picture, the tip of a hat or a staff and no face.
            Assert.That((BustLayout.WellHead - 1f) / BustLayout.WellZoom, Is.InRange(0f, .1f));
        }

        [Test]
        public void EveryCornerKeepsTheBlockInsideTheBandAndTheBustAtTheScreensSide([Range(0, 3)] int corner, [Values(180f, 420f, 640f)] float words)
        {
            const float left = 32f, right = 1048f, bottom = 560f, top = 1560f;
            float width = BustLayout.BarkWidth(words), height = BustLayout.BarkSide;
            BustLayout.InCorner(corner, left, right, bottom, top, width, height, out float x, out float y);
            Assert.That(x - width / 2f >= left - .01f && x + width / 2f <= right + .01f, Is.True);
            Assert.That(y - height / 2f >= bottom - .01f && y + height / 2f <= top + .01f, Is.True);

            bool onRight = BustLayout.OnRight(corner);
            float wordsX = x + BustLayout.WordsFromBlock(onRight);
            float bustX = wordsX + BustLayout.BustFromWords(words, onRight);
            float half = BustLayout.BarkSide / 2f;
            // Flush with its side of the block, and the words' band with the other.
            Assert.That(onRight ? bustX + half : bustX - half, Is.EqualTo(onRight ? right : left).Within(.01f));
            Assert.That(onRight ? wordsX - words / 2f : wordsX + words / 2f, Is.EqualTo(onRight ? x - width / 2f : x + width / 2f).Within(.01f));
            // Clear of the clock in the middle of the screen, 540 with 60 to each side.
            Assert.That(onRight ? bustX - half > 600f : bustX + half < 480f, Is.True);
        }

        [Test]
        public void TheResultsPortraitAndItsWordsShareTheRowsWidth()
        {
            BustLayout.OnResult(-422f, 422f, out float portrait, out float words, out float width);
            Assert.That(portrait - BustLayout.ResultSide / 2f, Is.GreaterThanOrEqualTo(-422f + 10f), "Room for its frame.");
            Assert.That(words - width / 2f, Is.GreaterThan(portrait + BustLayout.ResultSide / 2f + 20f));
            Assert.That(words + width / 2f, Is.EqualTo(422f).Within(.01f));
            Assert.That(width, Is.GreaterThan(480f), "The cause in two or three lines at its own size.");
        }

        [Test]
        public void TheNamesAreTheIdsWithTheirEndings()
        {
            Assert.That(BustLayout.Boss("enemy_forge_warden", false), Is.EqualTo("Portraits/enemy_forge_warden"));
            Assert.That(BustLayout.Boss("enemy_forge_warden", true), Is.EqualTo("Portraits/enemy_forge_warden_phase2"));
            Assert.That(BustLayout.Mood("hero_vanguard", true), Is.EqualTo("Portraits/hero_vanguard_victory"));
            Assert.That(BustLayout.Mood("hero_vanguard", false), Is.EqualTo("Portraits/hero_vanguard_fallen"));
        }
    }
}
