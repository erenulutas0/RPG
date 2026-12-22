namespace Cryptforge.UI
{
    // Where the map choice's hero cards and floor cards stand (MapChoiceView), in the canvas's units; apart from the view so the
    // tests read the same numbers. Up to three heroes stand in one row, as they always did. More stand in two: six across are
    // 129 wide, where the bust's well has no width left and not one card's words fit. More than three floors stand on lower
    // cards, which gives back what the second row takes: with six heroes and five floors the panel is as tall as with one row
    // and full floor cards.
    public static class ChoicePageLayout
    {
        public const float SurfaceWidth = 992f;
        public const float CardInset = 40f;
        public const float InnerWidth = SurfaceWidth - 2f * CardInset;

        public const float HeroCardHeight = 420f;
        public const float HeroGap = 28f;
        private const int MostHeroesInOneRow = 3;

        public static int HeroRows(int heroes) => heroes > MostHeroesInOneRow ? 2 : 1;

        public static int HeroColumns(int heroes) => (heroes + HeroRows(heroes) - 1) / HeroRows(heroes);

        public static float HeroesHeight(int heroes) =>
            HeroRows(heroes) * HeroCardHeight + (HeroRows(heroes) - 1) * HeroGap;

        public static float HeroWidth(int heroes) =>
            (InnerWidth - (HeroColumns(heroes) - 1) * HeroGap) / HeroColumns(heroes);

        // A hero card's row, and its left and top edges from the first card's own.
        public static int HeroRow(int slot, int heroes) => slot / HeroColumns(heroes);

        public static float HeroLeft(int slot, int heroes) =>
            slot % HeroColumns(heroes) * (HeroWidth(heroes) + HeroGap);

        public static float HeroTop(int slot, int heroes) => HeroRow(slot, heroes) * (HeroCardHeight + HeroGap);

        // A line of a hero card: its top edge from the card's, its height and its inset at both sides.
        public readonly struct Band
        {
            public readonly float Top;
            public readonly float Height;
            public readonly float Inset;

            public Band(float top, float height, float inset)
            {
                Top = top;
                Height = height;
                Inset = inset;
            }
        }

        public static readonly Band Portrait = new Band(18f, 168f, 64f);
        public static readonly Band Name = new Band(196f, 66f, 20f);

        // On the narrower cards of two rows the role takes the room between the name and the weapon whole: it runs to four lines.
        public static Band Role(int heroes) => HeroRows(heroes) > 1 ? new Band(264f, 82f, 16f) : new Band(270f, 64f, 24f);

        public static Band Weapon(int heroes) => HeroRows(heroes) > 1 ? new Band(350f, 26f, 16f) : new Band(336f, 32f, 20f);

        // How a locked hero is unlocked runs to three lines there, so it takes the weapon's line too, and that card leaves the
        // weapon out.
        public static Band State(int heroes, bool locked) =>
            HeroRows(heroes) == 1 ? new Band(370f, 36f, 16f) : locked ? new Band(346f, 66f, 14f) : new Band(376f, 32f, 16f);

        private const int MostFullFloorCards = 3;

        public static bool LowFloorCards(int floors) => floors > MostFullFloorCards;

        public static float FloorCardHeight(int floors) => LowFloorCards(floors) ? 220f : 300f;

        public static float FloorGap(int floors) => LowFloorCards(floors) ? 20f : 30f;

        public static float FloorsHeight(int floors) => floors * FloorCardHeight(floors) + (floors - 1) * FloorGap(floors);

        // On a floor card: the picture's height, the name's edges and the words' top edge from the card's top, and the words'
        // foot from its bottom, open or over the line that says how it opens.
        public static float FloorPictureHeight(int floors) => LowFloorCards(floors) ? 164f : 236f;

        public static float FloorNameTop(int floors) => LowFloorCards(floors) ? 16f : 28f;

        public static float FloorNameFoot(int floors) => LowFloorCards(floors) ? 72f : 100f;

        public static float FloorWordsTop(int floors) => LowFloorCards(floors) ? 78f : 112f;

        public static float FloorWordsFoot(int floors, bool open) =>
            LowFloorCards(floors) ? open ? 18f : 58f : open ? 26f : 70f;

        // The locked line's edges from the card's bottom.
        public static float FloorStateFoot(int floors) => LowFloorCards(floors) ? 16f : 24f;

        public static float FloorStateTop(int floors) => LowFloorCards(floors) ? 54f : 64f;
    }
}
