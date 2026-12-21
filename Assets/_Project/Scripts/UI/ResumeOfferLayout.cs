using System;

namespace Cryptforge.UI
{
    // Where the resume offer's parts stand (ResumeOfferView), in the canvas's units (1080 wide, CanvasScaler 1080x1920 with
    // the width matched), apart from the view so the tests can hold it to the screen: every box inside its plate, every
    // button at least MinTouch each way, Resume in one place on every screen, End climb never where New run was.
    //
    // The buttons hang from the safe area's foot, in the thumb's reach; a plate stands in the room above them, so a tall
    // phone gets more air and no part grows. A safe area shorter than MinHeight (a tablet's) scales the whole down.
    public static class ResumeOfferLayout
    {
        // A box from its parent's top left corner, y down.
        public readonly struct Box
        {
            public readonly float X, Y, Width, Height;

            public Box(float x, float y, float width, float height)
            {
                X = x;
                Y = y;
                Width = width;
                Height = height;
            }

            public float Right => X + Width;
            public float Bottom => Y + Height;
        }

        public const float Width = 1080f;
        // The least a finger needs each way on a button.
        public const float MinTouch = 120f;

        // The buttons, from the safe area's foot up: Resume, New run, and the line saying what New run ends.
        private const float FootMargin = 120f;
        private const float PrimaryHeight = 230f;
        private const float ButtonGap = 100f;
        private const float NewRunHeight = 120f;
        private const float NoteGap = 26f;
        private const float NoteHeight = 48f;

        // The plates. The offer's and the question's are one size, so the question takes the offer's place exactly.
        private const float PlateInset = 60f;
        public const float PlateWidth = Width - 2f * PlateInset;
        public const float PlateHeight = 860f;
        public const float NoticePlateHeight = 660f;
        // The crest over a plate's top edge: this large against its painted size, and this much of it above the edge.
        public const float CrestScale = 1.25f;
        public const float CrestRise = 85f;
        private const float LeastGap = 20f;

        public const float MinHeight = CrestRise + PlateHeight + 2f * LeastGap + NoteHeight + NoteGap + NewRunHeight + ButtonGap +
            PrimaryHeight + FootMargin;

        // The offer's plate.
        public static readonly Box HeaderPlate = new Box(40f, 62f, 880f, 100f);
        public static readonly Box Title = new Box(130f, 66f, 700f, 92f);
        public static readonly Box MapPicture = new Box(60f, 222f, 400f, 300f);
        public static readonly Box HeroPicture = new Box(500f, 222f, 400f, 300f);
        public static readonly Box MapName = new Box(50f, 544f, 420f, 50f);
        public static readonly Box HeroName = new Box(490f, 544f, 420f, 50f);
        public static readonly Box Detail = new Box(60f, 630f, 840f, 56f);
        public static readonly Box Pips = new Box(60f, 712f, 840f, 44f);
        public static readonly Box Rule = new Box(80f, 794f, 800f, 12f);
        public const float PipSpacing = 44f;
        public const float PipSize = 28f;
        public const float CurrentPipSize = 40f;

        // The question's plate.
        public static readonly Box EndTitle = new Box(60f, 132f, 840f, 84f);
        public static readonly Box EndDetail = new Box(80f, 248f, 800f, 116f);
        public static readonly Box EndBanked = new Box(80f, 388f, 800f, 80f);
        public static readonly Box EndRule = new Box(80f, 512f, 800f, 12f);
        public static readonly Box EndClimb = new Box(190f, 592f, 580f, 130f);

        // The notice's plate. The title's plate is painted with its glow's margin round it.
        public static readonly Box NoticeTitlePlate = new Box(26f, 50f, 908f, 126f);
        public static readonly Box NoticeTitle = new Box(150f, 67f, 660f, 92f);
        public static readonly Box NoticeReason = new Box(80f, 236f, 800f, 100f);
        public static readonly Box NoticeNext = new Box(80f, 356f, 800f, 54f);
        public static readonly Box NoticeRule = new Box(80f, 450f, 800f, 12f);
        public static readonly Box NoticeBanked = new Box(80f, 500f, 800f, 80f);

        // Font sizes at which every line of both languages fits its box (best fit may still shrink a longer name).
        public const int TitleSize = 50;
        public const int NameSize = 34;
        public const int DetailSize = 38;
        public const int NoteSize = 30;
        public const int EndTitleSize = 58;
        public const int EndDetailSize = 36;
        public const int BankedSize = 30;
        public const int NoticeTitleSize = 40;
        public const int NoticeNextSize = 34;
        public const int NewRunSize = 46;
        public const int EndClimbSize = 46;
        public const int PrimarySize = 84;

        // How much the whole is drawn down to show in a safe area of this size; never up.
        public static float Scale(float safeWidth, float safeHeight) =>
            Math.Min(1f, Math.Min(safeWidth / Width, safeHeight / MinHeight));

        // The parts below, on a stage this tall (the safe area's height over the scale).
        public static Box Primary(float height) =>
            new Box(70f, height - FootMargin - PrimaryHeight, Width - 140f, PrimaryHeight);

        public static Box NewRun(float height) =>
            new Box(230f, Primary(height).Y - ButtonGap - NewRunHeight, Width - 460f, NewRunHeight);

        public static Box Note(float height) =>
            new Box(PlateInset, NewRun(height).Y - NoteGap - NoteHeight, PlateWidth, NoteHeight);

        // The offer's and the question's plate, in the middle of the room above the note.
        public static Box Plate(float height) => Between(Note(height).Y, PlateHeight, .5f);

        // The notice has no note or second button under it; its plate stands a little above the middle of its larger room.
        public static Box NoticePlate(float height) => Between(Primary(height).Y, NoticePlateHeight, .42f);

        private static Box Between(float foot, float plateHeight, float share) =>
            new Box(PlateInset, CrestRise + (foot - CrestRise - plateHeight) * share, PlateWidth, plateHeight);
    }
}
