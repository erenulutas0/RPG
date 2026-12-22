using System;
using Box = Cryptforge.UI.ResumeOfferLayout.Box;

namespace Cryptforge.UI
{
    // Where the trial of the day's parts stand (docs/89), in the canvas's units; apart from the views so the tests and the
    // pictures read the same numbers.
    public static class TrialLayout
    {
        // ---- The map choice: one card between the title's band and what stands under it (MapChoiceView.Trial). ----

        // The panel's title band ends at 144; its small buttons' touch reaches 30 past them, to 166.
        public const float CardTop = 168f;
        public const float CardHeight = 186f;
        public const float CardWidth = 912f;
        // How far everything under the card moves down, and how much taller the panel is.
        public const float CardShift = 204f;

        // From the card's own corner. The badge and the stamps' button stand at its ends, the three lines between them.
        public static readonly Box Badge = new Box(20f, 18f, 150f, 150f);
        public static readonly Box Ribbon = new Box(16f, 134f, 158f, 36f);
        public static readonly Box StampsButton = new Box(CardWidth - 18f - 132f, 18f, 132f, 150f);
        private const float LinesLeft = 182f;
        private const float LinesWidth = CardWidth - LinesLeft - 18f - 132f - 12f;
        public static readonly Box Title = new Box(LinesLeft, 18f, LinesWidth, 48f);
        public static readonly Box Twist = new Box(LinesLeft, 72f, LinesWidth, 42f);
        public static readonly Box Goal = new Box(LinesLeft, 122f, LinesWidth, 42f);
        public const int TitleSize = 34;
        public const int LineSize = 27;
        // No line of the table shrinks below it.
        public const int LineLeast = 22;

        // ---- The HUD's small line, at the left of the floor's clock and stepping down with it under a boss's name. ----

        public const float HudLeft = 28f;
        public const float HudWidth = 298f;
        public const float HudPad = 14f;
        public const float HudHeight = 44f;
        public const float HudTop = 272f;
        public const float HudTopUnderBoss = 348f;
        public const int HudSize = 28;
        public const int HudLeast = 22;

        // ---- The result: the run's numbers with the trial's line under them, in the room the scene leaves between the cause
        // and the gold. Three lines, as the longest one breaks beside the portrait (docs/90). ----

        public const float ResultHeight = 108f;
        public const float ResultRise = 3f;

        // ---- The stamp page, on PageShell's surface. ----

        public const float SurfaceWidth = HudLayout.CanvasWidth - 2f * PageLayout.Side;
        public const float InnerWidth = SurfaceWidth - 2f * PageLayout.Inset;
        public static readonly Box Count = new Box(PageLayout.Inset, 136f, InnerWidth, 48f);
        public static readonly Box Next = new Box(PageLayout.Inset, 188f, InnerWidth, 40f);
        public static readonly Box Bar = new Box((SurfaceWidth - 700f) / 2f, 240f, 700f, 18f);
        public const float GiftsTop = 284f;
        public const float GiftSize = 112f;
        public const float GiftWordHeight = 36f;
        public const float ListTop = 468f;
        public const float FootHeight = 44f;
        public const float FootBottom = 32f;
        public const float ListBottom = FootBottom + FootHeight + 16f;

        public const int Columns = 5;
        public const float CellWidth = InnerWidth / Columns;
        public const float CellHeight = 204f;
        public const float StampSize = 148f;
        public const float StampWordHeight = 38f;

        public static Box Gift(int index, int count)
        {
            float place = InnerWidth / count;
            return new Box(PageLayout.Inset + index * place + (place - GiftSize) / 2f, GiftsTop, GiftSize, GiftSize);
        }

        public static int Rows(int cells) => (cells + Columns - 1) / Columns;

        // The rows a list this tall ever shows at once; only as many are built, and moved as it scrolls.
        public static int RowsBuilt(float viewHeight) => (int)Math.Ceiling(Math.Max(0f, viewHeight) / CellHeight) + 1;

        // The first row built for a list scrolled this far down.
        public static int FirstRow(float scrolled, int rows, int built) =>
            Math.Max(0, Math.Min(rows - built, (int)Math.Floor(Math.Max(0f, scrolled) / CellHeight)));
    }
}
