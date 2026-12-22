using System;
using Cryptforge.UI;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // The interface's numbers against their rules (HudLayout; the audit of 2026-12-17, ArtDirection/2026-12-17/hud-audit):
    // every small button's touch reaches 120 units and never meets its neighbour's, a screen too short for a panel gets a
    // wider canvas and a phone keeps its own, and development/hud-clear.txt's sizes and colours are what the audit asks.
    // Tools/CombatChecks runs these too.
    public sealed class HudLayoutTests
    {
        private const float Tolerance = .01f;

        // The buttons under the least size, as their views place them.
        private static readonly object[] SmallButtons =
        {
            new object[] { "Pause", 104f, 104f, HudLayout.PauseRoom },
            // Its row is .047 of the safe height less 8: at the shortest screen the forge is laid out for, and at a phone's.
            new object[] { "Forge entry, 1760", 178f, .047f * 1760f - 8f, HudLayout.ForgeEntryRoom },
            new object[] { "Forge entry, 2232", 178f, .047f * 2232f - 8f, HudLayout.ForgeEntryRoom },
            new object[] { "Anvil tab", 174.4f, 104f, HudLayout.AnvilTabRoom },
            new object[] { "Anvil tab, hud-clear", 174.4f, HudLayout.Clear.TabsHeight, HudLayout.AnvilTabRoom },
            new object[] { "Seal and Hammer", 454f, 112f, HudLayout.AnvilBoosterRoom },
            new object[] { "Arena entry and language", 260f, 84f, HudLayout.TitleBandRoom },
            new object[] { "Offer", 760f, 100f, HudLayout.OfferButtonRoom },
            new object[] { "Skip link", 760f, 52f, HudLayout.OfferLinkRoom },
            new object[] { "Arena Close", 150f, 76f, HudLayout.ArenaCloseRoom },
            new object[] { "Arena tab", 470f, 104f, HudLayout.ArenaTabRoom },
            new object[] { "Arena Edit build", 266f, 88f, HudLayout.ArenaEditRoom },
            new object[] { "Arena line chip", 470f, HudLayout.ArenaLineHeight, HudLayout.ArenaChipRoom },
            new object[] { "Arena weapon chip", 310f, 116f, HudLayout.ArenaChipRoom },
            new object[] { "Arena Speed and Skip", 300f, 120f, HudLayout.ArenaPlaybackRoom }
        };

        [TestCaseSource(nameof(SmallButtons))]
        public void ASmallButtonsTouchReachesTheLeastSizeWithinItsRoom(string name, float width, float height, TouchRoom room)
        {
            HudLayout.Grow(width, room.Left, room.Right, out float left, out float right);
            HudLayout.Grow(height, room.Bottom, room.Top, out float bottom, out float top);
            Assert.That(width + left + right, Is.GreaterThanOrEqualTo(HudLayout.TouchLeast - Tolerance), name + " across");
            Assert.That(height + bottom + top, Is.GreaterThanOrEqualTo(HudLayout.TouchLeast - Tolerance), name + " down");
            Assert.That(width + left + right, Is.LessThanOrEqualTo(Math.Max(width, HudLayout.TouchWanted) + Tolerance), name);
            Assert.That(height + bottom + top, Is.LessThanOrEqualTo(Math.Max(height, HudLayout.TouchWanted) + Tolerance), name);
            Assert.That(left, Is.InRange(0f, room.Left));
            Assert.That(right, Is.InRange(0f, room.Right));
            Assert.That(bottom, Is.InRange(0f, room.Bottom));
            Assert.That(top, Is.InRange(0f, room.Top));
        }

        // The arena's surface is drawn smaller on the shortest screen: its touches still measure the floor there.
        [Test]
        public void TheArenasTouchesHoldOnTheShortestScreen()
        {
            float scale = HudLayout.ArenaScale(HudLayout.PanelHeight);
            Assert.That(scale, Is.EqualTo(.9644f).Within(.0001f));
            Assert.That(HudLayout.ArenaScale(2164f), Is.EqualTo(1f), "a phone's is whole");
            int seen = 0;
            foreach (object[] button in SmallButtons)
            {
                var name = (string)button[0];
                if (!name.StartsWith("Arena ") || name.StartsWith("Arena entry"))
                    continue;
                var room = (TouchRoom)button[3];
                HudLayout.Grow((float)button[2], room.Bottom, room.Top, out float bottom, out float top);
                Assert.That(((float)button[2] + bottom + top) * scale, Is.GreaterThanOrEqualTo(HudLayout.TouchFloor), name);
                Assert.That((float)button[1] * scale, Is.GreaterThanOrEqualTo(HudLayout.TouchFloor), name);
                seen++;
            }
            Assert.That(seen, Is.EqualTo(6));
            // Close reaches over the surface's top edge by less than the margin there; the last line chip ends over the policy's
            // heading.
            Assert.That((HudLayout.ArenaCloseRoom.Top - 24f) * scale, Is.LessThan(HudLayout.ArenaFitMargin));
            Assert.That(806f + 2f * HudLayout.ArenaLineStep + HudLayout.ArenaLineHeight + HudLayout.ArenaChipRoom.Bottom, Is.LessThan(1180f));
        }

        [TestCase(128f, 40f, 40f, 0f, 0f)]
        [TestCase(300f, 40f, 40f, 0f, 0f)]
        [TestCase(104f, 40f, 40f, 12f, 12f)]
        [TestCase(76f, 20f, 24f, 20f, 24f)]
        [TestCase(76f, 20f, 60f, 20f, 32f)]
        [TestCase(100f, 60f, 3f, 25f, 3f)]
        [TestCase(100f, -5f, 0f, 0f, 0f)]
        public void TheTouchGrowsEvenlyAndTakesFromTheFreeSideWhatTheOtherLacks(float size, float roomLow, float roomHigh,
            float low, float high)
        {
            HudLayout.Grow(size, roomLow, roomHigh, out float gotLow, out float gotHigh);
            Assert.That((gotLow, gotHigh), Is.EqualTo((low, high)));
        }

        // The pairs that stand one over the other: the space between them holds both rooms.
        [Test]
        public void NeighboursNeverShareATouch()
        {
            Assert.That(HudLayout.OfferButtonRoom.Bottom + HudLayout.OfferLinkRoom.Top, Is.LessThanOrEqualTo(6f), "the offer over its link");
            Assert.That(HudLayout.ArenaCloseRoom.Bottom + HudLayout.ArenaTabRoom.Top, Is.LessThanOrEqualTo(20f), "Close over the tabs");
            Assert.That(2f * HudLayout.ArenaChipRoom.Top, 
                Is.LessThanOrEqualTo(HudLayout.ArenaLineStep - HudLayout.ArenaLineHeight), "the line chips");
            Assert.That(HudLayout.AnvilTabRoom.Left + HudLayout.AnvilTabRoom.Right, Is.LessThanOrEqualTo(14f), "the Anvil's tabs");
            Assert.That(HudLayout.AnvilBoosterRoom.Left + HudLayout.AnvilBoosterRoom.Right, Is.LessThanOrEqualTo(20f), "Seal and Hammer");
            Assert.That(HudLayout.TitleBandRoom.Bottom, Is.LessThanOrEqualTo(44f), "the title band over the hero cards");
            Assert.That(HudLayout.Clear.TabsTop + HudLayout.Clear.TabsHeight, Is.LessThanOrEqualTo(286f), "the clear tabs over the wallet");
        }

        // Phones from 16:9 to 21:9 keep the 1080-wide canvas for every panel; a tablet's grows until the panel stands clear.
        [TestCase(1080, 2340, 2164)]
        [TestCase(1080, 2400, 2280)]
        [TestCase(1440, 3120, 3000)]
        [TestCase(1080, 1920, 1920)]
        [TestCase(720, 1280, 1280)]
        [TestCase(1080, 2520, 2400)]
        public void APhoneKeepsItsCanvas(int width, int height, int safe)
        {
            Assert.That(HudLayout.WidthFor(width, height, safe, HudLayout.PauseHeight), Is.EqualTo(HudLayout.CanvasWidth));
            Assert.That(HudLayout.WidthFor(width, height, safe, HudLayout.PanelHeight), Is.EqualTo(HudLayout.CanvasWidth));
        }

        [TestCase(1536, 2048, 2048)]
        [TestCase(1200, 1920, 1872)]
        [TestCase(1600, 2560, 2480)]
        [TestCase(2000, 2000, 2000)]
        public void ATabletsCanvasIsTallEnoughForThePanel(int width, int height, int safe)
        {
            foreach (float needed in new[] { HudLayout.PauseHeight, HudLayout.PanelHeight })
            {
                float across = HudLayout.WidthFor(width, height, safe, needed);
                Assert.That(across, Is.GreaterThan(HudLayout.CanvasWidth));
                Assert.That(safe * across / width, Is.EqualTo(needed).Within(.05f), "the safe height in canvas units");
            }
        }

        [TestCase(0, 0, 0)]
        [TestCase(1920, 1080, 1080)]
        [TestCase(1080, 1920, 0)]
        public void NoScreenYetOrOneOnItsSideKeepsTheCanvas(int width, int height, int safe) =>
            Assert.That(HudLayout.WidthFor(width, height, safe, HudLayout.PauseHeight), Is.EqualTo(HudLayout.CanvasWidth));

        [Test]
        public void TheClearColoursStandOutFromThePanel()
        {
            byte[] today = { 60, 60, 79 };
            Assert.That(HudLayout.Contrast(today, HudLayout.Clear.PanelGround), Is.LessThan(2.0), "what the audit measured");
            Assert.That(HudLayout.Contrast(HudLayout.Clear.RoomPipAhead, HudLayout.Clear.PanelGround), Is.GreaterThanOrEqualTo(3.0));
            Assert.That(HudLayout.Contrast(HudLayout.Clear.RoomPipReached, HudLayout.Clear.RoomPipAhead), Is.GreaterThanOrEqualTo(2.0),
                "a room reached still leads the ones ahead");
            foreach (byte[] row in HudLayout.Clear.ExperienceFill)
                Assert.That(HudLayout.Contrast(row, HudLayout.Clear.ExperienceTrough), Is.GreaterThanOrEqualTo(2.0), "the fill on its trough");
            Assert.That(HudLayout.Contrast(new byte[] { 0, 0, 0 }, new byte[] { 255, 255, 255 }), Is.EqualTo(21.0).Within(1e-6));
        }

        // The lower panel, from the safe area's foot (60 to 312): the experience bar and its frame, its line, the stamina bar
        // and the health bar stand in that order without touching, and beside the third skill's ring where it stands.
        [Test]
        public void TheClearLowerPanelsRowsDoNotTouch()
        {
            const float frame = 4f, healthFrame = 6f, healthFrameEnd = 12f, healthFoot = 210f, staminaFoot = 175f;
            float barTop = HudLayout.Clear.ExperienceBarFoot + HudLayout.Clear.ExperienceBarHeight + frame;
            Assert.That(HudLayout.Clear.ExperienceBarFoot - frame, Is.GreaterThanOrEqualTo(60f + 20f), "over the panel's frame");
            Assert.That(HudLayout.Clear.ExperienceLabelFoot, Is.GreaterThanOrEqualTo(barTop));
            Assert.That(HudLayout.Clear.ExperienceLabelFoot + HudLayout.Clear.ExperienceLabelHeight, Is.LessThanOrEqualTo(staminaFoot));
            Assert.That(HudLayout.Clear.ExperienceLabelHeight, Is.GreaterThanOrEqualTo(HudLayout.Clear.ExperienceLabelSize * 1.15f),
                "a line's height at its size");
            Assert.That(healthFoot - healthFrame, Is.GreaterThan(staminaFoot + 14f));
            float ringLeft = 1080f + AbilityLeft;
            Assert.That(HudLayout.Clear.BarRightBesideSkill + healthFrameEnd, Is.LessThanOrEqualTo(ringLeft), "clear of the ring");
            Assert.That(HudLayout.Clear.StaminaLeft, Is.GreaterThan(64f + HudLayout.Clear.MovementLabelWidth));
        }

        // AbilityButtonView.SkillThreePosition.x less its size: anchored by its right edge.
        private const float AbilityLeft = -306f - 176f;

        // An equipped piece's card, 236 tall: two lines of the name over its plate's rule, the slot's word under it, and the
        // selected card's mark (at 226) under that word's letters.
        [Test]
        public void ThePieceCardsWordsStandInOrder()
        {
            const float line = 1.15f, ruleInsideFoot = 3f, descent = .22f;
            float nameFoot = HudLayout.Clear.PieceNameTop + HudLayout.Clear.PieceNameHeight;
            float words = 2f * HudLayout.Clear.PieceNameSize * line;
            Assert.That((HudLayout.Clear.PieceNameHeight + words) / 2f, Is.LessThanOrEqualTo(HudLayout.Clear.PieceNameHeight - ruleInsideFoot));
            Assert.That(HudLayout.Clear.PieceInfoTop, Is.GreaterThanOrEqualTo(nameFoot - 1f));
            Assert.That(HudLayout.Clear.PieceInfoHeight, Is.GreaterThanOrEqualTo(HudLayout.Clear.PieceInfoSize * line));
            float letters = HudLayout.Clear.PieceInfoTop + (HudLayout.Clear.PieceInfoHeight + HudLayout.Clear.PieceInfoSize * line) / 2f -
                HudLayout.Clear.PieceInfoSize * descent;
            Assert.That(letters, Is.LessThanOrEqualTo(226f));
        }

        [Test]
        public void ALabelsClearMinimumIsSixUnderItsSizeAndNeverUnderTwentyTwo()
        {
            Assert.That((HudLayout.Clear.MinSize(20), HudLayout.Clear.MinSize(24), HudLayout.Clear.MinSize(28),
                HudLayout.Clear.MinSize(34), HudLayout.Clear.MinSize(56)), Is.EqualTo((20, 22, 22, 28, 50)));
        }
    }
}
