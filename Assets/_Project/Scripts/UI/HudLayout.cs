using System;

namespace Cryptforge.UI
{
    // How far a button's touch may reach past its own edges, in canvas units: what is free on each side before a neighbour's
    // touch, a panel's edge or the screen's.
    public readonly struct TouchRoom
    {
        public readonly float Left;
        public readonly float Bottom;
        public readonly float Right;
        public readonly float Top;

        public TouchRoom(float left, float bottom, float right, float top)
        {
            Left = left;
            Bottom = bottom;
            Right = right;
            Top = top;
        }

        public static TouchRoom Vertical(float bottom, float top) => new TouchRoom(0f, bottom, 0f, top);
    }

    // The interface's sizes in one place, on the 1080-wide canvas (1 unit = 1 px on a 1080-wide phone, 2.66 units a dp on
    // the reference phone). No engine here, so Tools/CombatChecks holds the numbers to their rules (HudLayoutTests).
    //
    // Two layers (ArtDirection/2026-12-17/hud-audit):
    //   - always: how far the small buttons' touch reaches past their picture (TouchArea, nothing drawn), the arena's line
    //     chips 2 units further apart to give theirs its room (ArenaLineStep, 120 before it), and the canvas a screen shorter
    //     than a panel gets (ShortScreenFit: the panels there are drawn smaller);
    //   - Clear: the visible fixes, behind development/hud-clear.txt until the owner has seen them.
    public static class HudLayout
    {
        // 44 dp on the reference phone, the least a finger's target may measure.
        public const float TouchFloor = 117f;
        // What every small button grows to at least, and what it takes where its neighbours leave the room (48 dp).
        public const float TouchLeast = 120f;
        public const float TouchWanted = 128f;

        // Each small button's room. The sizes they start from are their views' own.
        public static readonly TouchRoom PauseRoom = new TouchRoom(14f, 24f, 30f, 24f);
        // Beside the forge's nameplate: the rows are shares of the screen's height, 75 units tall at the shortest, and only
        // words stand above and below.
        public static readonly TouchRoom ForgeEntryRoom = TouchRoom.Vertical(50f, 20f);
        public static readonly TouchRoom AnvilTabRoom = TouchRoom.Vertical(12f, 12f);
        public static readonly TouchRoom AnvilBoosterRoom = TouchRoom.Vertical(20f, 12f);
        // The map choice's Arena button and language toggle, in its title's band: the hero row starts 44 under them.
        public static readonly TouchRoom TitleBandRoom = TouchRoom.Vertical(30f, 40f);
        // The result's offer button and the link 6 units under it: the button takes the room above, the link the room below.
        public static readonly TouchRoom OfferButtonRoom = TouchRoom.Vertical(3f, 25f);
        public static readonly TouchRoom OfferLinkRoom = TouchRoom.Vertical(66f, 2f);
        // The arena: Close over the ladder's tabs (20 units between them, all Close's; above it, a little of the margin over
        // the surface), Edit build in its card, the build page's line chips, 16 apart, and the playback's two buttons. The
        // whole surface is drawn smaller on a short screen (ArenaScale), so each reaches TouchFloor / ArenaScale(PanelHeight).
        public static readonly TouchRoom ArenaCloseRoom = TouchRoom.Vertical(20f, 28f);
        public static readonly TouchRoom ArenaTabRoom = TouchRoom.Vertical(24f, 0f);
        public static readonly TouchRoom ArenaEditRoom = TouchRoom.Vertical(20f, 20f);
        public static readonly TouchRoom ArenaChipRoom = TouchRoom.Vertical(8f, 8f);
        public static readonly TouchRoom ArenaPlaybackRoom = TouchRoom.Vertical(4f, 4f);
        public const float ArenaLineHeight = 106f;
        public const float ArenaLineStep = 122f;
        public const float ArenaSurfaceHeight = 1800f;
        public const float ArenaFitMargin = 12f;

        // The arena surface's share of its size on a safe area this tall.
        public static float ArenaScale(float safeHeight) =>
            Math.Min(1f, (safeHeight - 2f * ArenaFitMargin) / ArenaSurfaceHeight);

        // How far one axis of a button moves out at its low and its high edge so that it measures the wanted size: evenly,
        // or what one side lacks on the other, and never past either side's room.
        public static void Grow(float size, float roomLow, float roomHigh, out float low, out float high)
        {
            float need = Math.Max(0f, TouchWanted - size);
            low = Math.Min(Math.Max(0f, roomLow), need / 2f);
            high = Math.Min(Math.Max(0f, roomHigh), need - low);
            low = Math.Min(Math.Max(0f, roomLow), need - high);
        }

        // ---- A screen shorter than a panel (a tablet, a phone with tall cutouts). ----

        // The safe height each canvas's panels need to stand clear of one another: the pause overlay's run details (down to
        // 600) over its title (1250 from the foot), and the shortest screen the forge's rows, the result with its offer row
        // and the level-up panel over the catch-up button are laid out for.
        public const float PauseHeight = 1880f;
        public const float PanelHeight = 1760f;
        public const float CanvasWidth = 1080f;

        // The canvas's width in units for a screen in pixels: 1080, or wider where the safe height would measure less than
        // height at that scale - the whole panel then draws smaller, as the Anvil's and the map choice's do. The game stands
        // upright; a screen on its side keeps 1080.
        public static float WidthFor(float screenWidth, float screenHeight, float safeHeight, float height)
        {
            if (!(screenWidth > 0f) || !(safeHeight > 0f) || screenHeight < screenWidth)
                return CanvasWidth;
            return Math.Max(CanvasWidth, screenWidth * height / safeHeight);
        }

        // ---- The visible fixes, development/hud-clear.txt. ----

        public static class Clear
        {
            // Where the hero's bar, its line and the stamina bar end while the third skill's button stands on the panel
            // (its ring starts at 598, the bar's frame reaches 12 past the bar).
            public const float BarRightBesideSkill = 580f;
            public const int HeroLabelMinSize = 26;
            // The experience line and bar, from the safe area's foot: the line's box over the bar's painted frame, the bar's
            // frame over the panel's (its foot at 60).
            public const int ExperienceLabelSize = 30;
            public const float ExperienceLabelFoot = 124f;
            public const float ExperienceLabelHeight = 40f;
            public const float ExperienceBarFoot = 102f;
            public const float ExperienceBarHeight = 14f;
            // The stamina bar's word and where the bar starts after it, wide enough for the Turkish one on one line.
            public const int MovementLabelSize = 28;
            public const float MovementLabelWidth = 138f;
            public const float MovementLabelHeight = 36f;
            public const float StaminaLeft = 210f;
            // The gold's number, left aligned beside its coin (drawn to 739 inside its 750-wide box), to where it ended.
            public const float GoldCountLeft = 752f;
            public const float GoldCountRight = 922f;
            // The room pips, about their old middle: the painted pip is bright across a little over half its height.
            public const float RoomPipHeight = 14f;
            public const int BossNameSize = 32;
            public const int LoadoutNameMinSize = 22;
            public const float LoadoutEmptyAlpha = .45f;
            // The smoke behind the floor's clock: the band fades out over its outer thirds, so it reaches past the words.
            public const float ClockPlateHeight = 60f;
            public const float ClockPlateShare = 1.4f;
            public const float ClockPlatePad = 56f;
            public const float ToastPlateAlpha = .88f;

            // The forge.
            public const int ForgeHeaderSize = 34;
            public const int ForgeDescriptionMinSize = 26;
            // The hero chooser's page dots: the sprite's size (its dot fills three quarters of it), their step and how far
            // under the card's foot they are centred.
            public const float HeroPipSize = 26f;
            public const float HeroPipStep = 32f;
            public const float HeroPipDrop = 18f;

            // The Anvil: its tabs up into the free band under the title, all their words at one size.
            public const float TabsTop = 152f;
            public const float TabsHeight = 120f;
            public const int TabLabelSize = 28;
            public const float TabLabelInset = 8f;
            public const int BoostersMinSize = 24;
            public const int CaptionSize = 30;
            public const int CaptionMinSize = 26;
            // The equipped row's cards: the name's box holds two lines over its plate's rule (3 inside the box's foot), and
            // the slot's word stands under it.
            public const float PieceNameTop = 130f;
            public const float PieceNameHeight = 70f;
            public const int PieceNameSize = 26;
            public const int PieceNameMinSize = 22;
            public const float PieceInfoTop = 199f;
            public const float PieceInfoHeight = 31f;
            public const int PieceInfoSize = 26;
            public const int PieceInfoMinSize = 22;

            // The smallest a label authored at size may shrink to, unless its words then do not fit (LegibleText).
            public static int MinSize(int size) => Math.Min(size, Math.Max(22, size - 6));

            // Colours as bytes: red, green, blue.
            public static readonly byte[] RoomPipAhead = { 110, 112, 138 };
            public static readonly byte[] RoomPipReached = { 218, 165, 84 };
            public static readonly byte[] ExperienceTrough = { 40, 46, 64 };
            // The experience fill from its lit top row to its foot, one tone a row.
            public static readonly byte[][] ExperienceFill =
            {
                new byte[] { 255, 236, 178 }, new byte[] { 250, 214, 132 }, new byte[] { 242, 192, 100 }, new byte[] { 232, 174, 80 },
                new byte[] { 218, 156, 64 }, new byte[] { 200, 138, 54 }, new byte[] { 176, 116, 44 }, new byte[] { 146, 92, 34 }
            };
            // The HUD panel's ground as drawn, which the contrasts are measured against.
            public static readonly byte[] PanelGround = { 12, 18, 38 };
        }

        // WCAG's contrast ratio between two colours, 1 (none) to 21.
        public static double Contrast(byte[] a, byte[] b)
        {
            double one = Luminance(a), other = Luminance(b);
            return (Math.Max(one, other) + .05) / (Math.Min(one, other) + .05);
        }

        private static double Luminance(byte[] colour) =>
            .2126 * Linear(colour[0]) + .7152 * Linear(colour[1]) + .0722 * Linear(colour[2]);

        private static double Linear(byte channel)
        {
            double value = channel / 255.0;
            return value <= .03928 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
        }
    }
}
