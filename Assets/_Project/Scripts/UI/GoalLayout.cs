namespace Cryptforge.UI
{
    public enum GoalCardShape
    {
        None = 0,
        // A heading, and rows of a title, what is left and a bar one under another.
        Full = 1,
        // The heading, and rows of one line over a bar.
        Small = 2,
        // The small rows alone.
        Bare = 3
    }

    // The near goals' card on the result screen (docs/88), in canvas units from the card's top-left. It takes the forge hint's
    // place, which is Slot tall as the scene lays it out, and asks the screen for the rest. Pure, so its tests, its pictures
    // and the view stand on the same numbers.
    public static class GoalLayout
    {
        public const float Width = 880f;
        // What the card keeps to the build's words above it and to the button below.
        public const float GapAbove = 14f;
        public const float GapBelow = 20f;
        // From the card's frame to its rows, on every side.
        public const float Edge = 16f;
        public const float RowWidth = Width - 2f * Edge;
        public const float HeadingHeight = 44f;
        public const float RowGap = 4f;
        public const float FullRow = 98f;
        public const float SmallRow = 60f;

        public const float RowInset = 10f;
        public const float FullIcon = 78f;
        public const float SmallIcon = 48f;
        public const float FullTitleTop = 7f;
        public const float FullTitleHeight = 38f;
        public const float FullLeftTop = 44f;
        public const float FullLeftHeight = 30f;
        public const float FullBarTop = 79f;
        public const float FullBarHeight = 11f;
        public const float SmallLineTop = 6f;
        public const float SmallLineHeight = 34f;
        public const float SmallBarTop = 44f;
        public const float SmallBarHeight = 8f;
        // Of a small row's line: the title's share; what is left has the rest.
        public const float SmallTitleShare = .53f;

        public static float RowHeight(GoalCardShape shape) => shape == GoalCardShape.Full ? FullRow : SmallRow;

        public static float RowTop(GoalCardShape shape, int row) =>
            Edge + (shape == GoalCardShape.Bare ? 0f : HeadingHeight) + row * (RowHeight(shape) + RowGap);

        public static float Height(GoalCardShape shape, int rows) =>
            shape == GoalCardShape.None || rows < 1 ? 0f : RowTop(shape, rows - 1) + RowHeight(shape) + Edge;

        // The largest shape that holds every goal in the room there is; then fewer goals, the nearest first. slot: what the
        // hint's place gives already, free: what the surface may still grow by. grow: what the card takes of free.
        public static GoalCardShape Choose(float slot, float free, int goals, out int rows, out float grow)
        {
            for (rows = goals; rows > 0; rows--)
            {
                for (GoalCardShape shape = GoalCardShape.Full; shape <= GoalCardShape.Bare; shape++)
                {
                    grow = Height(shape, rows) - slot;
                    if (grow < 0f)
                        grow = 0f;
                    if (grow <= free || grow <= 0f)
                        return shape;
                }
            }
            grow = 0f;
            return GoalCardShape.None;
        }
    }
}
