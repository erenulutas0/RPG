using Cryptforge.UI;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // The map choice's hero cards and floor cards, without a scene: a release build shows six heroes and five floors (docs/95).
    public sealed class ChoicePageLayoutTests
    {
        // A card as wide as a row of three's is the narrowest the hero cards' words were written for; six in one row were 129.
        [Test]
        public void EveryHeroCardIsWideEnoughForItsWordsAndItsBust([Range(2, 6)] int heroes)
        {
            float width = ChoicePageLayout.HeroWidth(heroes);
            Assert.That(width, Is.GreaterThanOrEqualTo(285f));
            Assert.That(width - 2f * ChoicePageLayout.Portrait.Inset, Is.GreaterThanOrEqualTo(150f), "The bust's well has room for a face.");
        }

        [Test]
        public void TheHeroCardsStandApartInsideThePanelInTheRostersOrder([Range(2, 6)] int heroes)
        {
            float width = ChoicePageLayout.HeroWidth(heroes);
            for (int i = 0; i < heroes; i++)
            {
                float left = ChoicePageLayout.HeroLeft(i, heroes), top = ChoicePageLayout.HeroTop(i, heroes);
                Assert.That(left, Is.GreaterThanOrEqualTo(0f));
                Assert.That(left + width, Is.LessThanOrEqualTo(ChoicePageLayout.InnerWidth + .01f));
                Assert.That(top + ChoicePageLayout.HeroCardHeight, Is.LessThanOrEqualTo(ChoicePageLayout.HeroesHeight(heroes) + .01f));
                if (i == 0)
                    continue;
                bool sameRow = ChoicePageLayout.HeroRow(i, heroes) == ChoicePageLayout.HeroRow(i - 1, heroes);
                if (sameRow)
                    Assert.That(left - ChoicePageLayout.HeroLeft(i - 1, heroes), Is.EqualTo(width + ChoicePageLayout.HeroGap).Within(.01f));
                else
                    Assert.That((left, top - ChoicePageLayout.HeroTop(i - 1, heroes)),
                        Is.EqualTo((0f, ChoicePageLayout.HeroCardHeight + ChoicePageLayout.HeroGap)));
            }
            Assert.That(ChoicePageLayout.HeroRow(heroes - 1, heroes) + 1, Is.EqualTo(ChoicePageLayout.HeroRows(heroes)));
        }

        // Two and three heroes stand as they always did, and three floors too.
        [Test]
        public void ASmallRosterAndTheShortClimbKeepTheirPlaces()
        {
            Assert.That(ChoicePageLayout.HeroWidth(2), Is.EqualTo(442f));
            Assert.That(ChoicePageLayout.HeroesHeight(2), Is.EqualTo(420f));
            Assert.That(ChoicePageLayout.HeroesHeight(3), Is.EqualTo(420f));
            Assert.That((ChoicePageLayout.Role(3).Top, ChoicePageLayout.Weapon(3).Top, ChoicePageLayout.State(3, true).Top),
                Is.EqualTo((270f, 336f, 370f)));
            Assert.That(ChoicePageLayout.FloorsHeight(3), Is.EqualTo(3 * 300f + 2 * 30f));
        }

        [Test]
        public void AHeroCardsLinesStandOneUnderAnother([Values(2, 3, 6)] int heroes)
        {
            Under(ChoicePageLayout.Portrait, ChoicePageLayout.Name);
            Under(ChoicePageLayout.Name, ChoicePageLayout.Role(heroes));
            Under(ChoicePageLayout.Role(heroes), ChoicePageLayout.Weapon(heroes));
            Under(ChoicePageLayout.Weapon(heroes), ChoicePageLayout.State(heroes, false));
            foreach (bool locked in new[] { false, true })
                Assert.That(Foot(ChoicePageLayout.State(heroes, locked)), Is.LessThanOrEqualTo(ChoicePageLayout.HeroCardHeight - 8f));
        }

        // How a hero is unlocked runs to three lines on a card of two rows ("Locked: Clear the Quicksilver Vaults with five
        // strikes that each fell three"): 60 units at 17, the least it is read at.
        [Test]
        public void ALockedHeroOfSixHasRoomToSayHowItIsUnlocked()
        {
            ChoicePageLayout.Band hint = ChoicePageLayout.State(6, true);
            Under(ChoicePageLayout.Role(6), hint);
            Assert.That(hint.Height, Is.GreaterThanOrEqualTo(60f));
        }

        // The second row is paid by the lower floor cards, so the panel shrinks no further on a phone than it did.
        [Test]
        public void SixHeroesAndFiveFloorsAreNoTallerThanOneRowAndFullFloorCards()
        {
            float whole = ChoicePageLayout.HeroesHeight(6) + ChoicePageLayout.FloorsHeight(5);
            Assert.That(whole, Is.LessThanOrEqualTo(420f + 5 * 300f + 4 * 30f + 10f));
        }

        [Test]
        public void AFloorCardHoldsItsPictureItsNameAndItsWords([Values(3, 5)] int floors)
        {
            float height = ChoicePageLayout.FloorCardHeight(floors);
            Assert.That(ChoicePageLayout.FloorPictureHeight(floors), Is.LessThanOrEqualTo(height - 40f));
            Assert.That(ChoicePageLayout.FloorNameFoot(floors) - ChoicePageLayout.FloorNameTop(floors), Is.GreaterThanOrEqualTo(54f), "One line at 46.");
            Assert.That(ChoicePageLayout.FloorWordsTop(floors), Is.GreaterThan(ChoicePageLayout.FloorNameFoot(floors)));
            Assert.That(ChoicePageLayout.FloorWordsFoot(floors, false), Is.GreaterThan(ChoicePageLayout.FloorStateTop(floors)));
            // Three lines at 24 while locked, four at 24 while open.
            Assert.That(height - ChoicePageLayout.FloorWordsTop(floors) - ChoicePageLayout.FloorWordsFoot(floors, false), Is.GreaterThanOrEqualTo(83f));
            Assert.That(height - ChoicePageLayout.FloorWordsTop(floors) - ChoicePageLayout.FloorWordsFoot(floors, true), Is.GreaterThanOrEqualTo(111f));
        }

        private static float Foot(ChoicePageLayout.Band band) => band.Top + band.Height;

        private static void Under(ChoicePageLayout.Band above, ChoicePageLayout.Band below) =>
            Assert.That(below.Top, Is.GreaterThanOrEqualTo(Foot(above) - .01f));
    }
}
