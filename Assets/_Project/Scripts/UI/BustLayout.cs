namespace Cryptforge.UI
{
    // Where a bust stands (docs/90; the owner's looks of 2026-12-22): in a picture's well larger than the well and cut by it, so
    // the face reads on a phone; beside a boss's spoken line in one of the arena's four corners, its words on the band it
    // stands on; and at the left of the result's first lines. Pure numbers, held by CombatChecks: BustWell, BossBarkView and
    // RunResultView lay them out.
    public static class BustLayout
    {
        // Resources/Portraits/<definition id>.png: a hero's or a boss's bust; a boss's second phase and a hero's face on the
        // result under the same id with an ending.
        public const string Folder = "Portraits/";
        public const string SecondPhase = "_phase2";
        public const string Victory = "_victory";
        public const string Fallen = "_fallen";
        public const string Glow = Folder + "Glow";

        public static string Boss(string id, bool enraged) => Folder + id + (enraged ? SecondPhase : string.Empty);

        public static string Mood(string heroId, bool won) => Folder + heroId + (won ? Victory : Fallen);

        // A bust's square against its well's height, and how much of what does not fit is cut above rather than below.
        public const float WellZoom = 1.35f;
        public const float WellRise = .3f;

        // The bust's foot and head in shares of the well's height, from the well's foot.
        public const float WellFoot = -(WellZoom - 1f) * (1f - WellRise);
        public const float WellHead = WellFoot + WellZoom;

        // Beside a spoken line (canvas units, 1080 across): the bust's side, how far the words' band runs in under it, the
        // band's lift over its foot, and the gap to the edge of the free band.
        public const float BarkSide = 270f;
        public const float BarkUnder = 104f;
        public const float BarkLift = 16f;
        public const float BarkGap = 14f;
        public const int Corners = 4;

        // The bust and its words as one block.
        public static float BarkWidth(float wordsWidth) => BarkSide - BarkUnder + wordsWidth;

        // The corners in the order they are tried: above left, above right, below left, below right. On the right the bust
        // stands at the block's right end, so it is always at the screen's side and clear of the clock in the middle.
        public static bool OnRight(int corner) => corner % 2 == 1;

        // The middle of a block of width x height in a corner of [left, right] x [bottom, top]; a block wider than the band
        // keeps the bust's end on screen.
        public static void InCorner(int corner, float left, float right, float bottom, float top, float width, float height,
            out float x, out float y)
        {
            x = OnRight(corner) ? right - width / 2f : left + width / 2f;
            y = corner < 2 ? top - height / 2f : bottom + height / 2f;
        }

        // The words' middle from the block's, and the bust's middle from the words': the words' band starts under the bust.
        public static float WordsFromBlock(bool onRight) => (onRight ? -1f : 1f) * (BarkSide - BarkUnder) / 2f;

        public static float BustFromWords(float wordsWidth, bool onRight) =>
            (onRight ? 1f : -1f) * (wordsWidth / 2f - BarkUnder + BarkSide / 2f);

        // The result's portrait: a square beside the lines that say how the run ended, and the gap before their words.
        public const float ResultSide = 296f;
        public const float ResultInset = 14f;
        public const float ResultGap = 30f;

        // The square's middle and the words' middle and width in a column of [left, right].
        public static void OnResult(float left, float right, out float portraitX, out float wordsX, out float wordsWidth)
        {
            portraitX = left + ResultInset + ResultSide / 2f;
            float start = left + ResultInset + ResultSide + ResultGap;
            wordsWidth = right - start;
            wordsX = (start + right) / 2f;
        }
    }
}
