using Box = Cryptforge.UI.ResumeOfferLayout.Box;

namespace Cryptforge.UI
{
    // Where the settings page's parts stand (SettingsView), on its surface in the canvas's units, from the surface's top left
    // corner; apart from the view so the tests can hold it: every button TouchFloor or more each way, nothing over anything, an
    // absent entry leaves no hole, and the question's yes never where Delete was. The title band is the achievements page's.
    //
    // The entries hang from the title, the deletion and the version stand at the foot, apart from them.
    public static class SettingsLayout
    {
        public const float SurfaceWidth = HudLayout.CanvasWidth - 2f * PageLayout.Side;
        public const float Inset = PageLayout.Inset;
        public const float InnerWidth = SurfaceWidth - 2f * Inset;

        private const float EntriesTop = 196f;
        private const float SoundHeight = 132f;
        private const float LanguageHeight = 148f;
        private const float SkipHeight = 120f;
        private const float SkipInset = 100f;
        private const float LinkHeight = 124f;
        private const float RowGap = 36f;
        private const float LinksGap = 60f;
        private const float LinkBetween = 28f;

        private const float VersionFoot = 40f;
        private const float VersionHeight = 44f;
        private const float DeleteWidth = 620f;
        private const float DeleteHeight = 124f;
        private const float DeleteGap = 22f;
        private const float NoteHeight = 84f;
        private const float NoteGap = 14f;
        private const float RuleHeight = 12f;
        private const float RuleGap = 44f;

        // The question's plate, and its parts from the plate's own corner.
        public const float PlateWidth = 920f;
        public const float PlateHeight = 680f;
        public static readonly Box QuestionTitle = new Box(60f, 62f, PlateWidth - 120f, 80f);
        public static readonly Box QuestionDetail = new Box(60f, 166f, PlateWidth - 120f, 210f);
        public static readonly Box QuestionBought = new Box(60f, 392f, PlateWidth - 120f, 48f);
        public static readonly Box QuestionRule = new Box(60f, 460f, PlateWidth - 120f, RuleHeight);
        public static readonly Box Confirm = new Box(150f, 500f, PlateWidth - 300f, 128f);

        // The least surface the page and the question stand on (ShortScreenFit draws a shorter screen's canvas smaller).
        public const float MinHeight = 1300f;

        // Back, 90 units tall in the title band: free above it to the surface's edge, and below it to the first entry.
        public static readonly TouchRoom BackRoom = TouchRoom.Vertical(40f, 24f);

        // Which entries this build and this moment have (SettingsView.Entries).
        public readonly struct Entries
        {
            public readonly bool Sound, Skip, Privacy;

            public Entries(bool sound, bool skip, bool privacy)
            {
                Sound = sound;
                Skip = skip;
                Privacy = privacy;
            }
        }

        public static Box Sound => new Box(Inset, EntriesTop, InnerWidth, SoundHeight);

        public static Box Language(Entries entries) =>
            new Box(Inset, entries.Sound ? Sound.Bottom + RowGap : EntriesTop, InnerWidth, LanguageHeight);

        public static Box Skip(Entries entries) =>
            new Box(Inset + SkipInset, Language(entries).Bottom + RowGap, InnerWidth - 2f * SkipInset, SkipHeight);

        // The policy at the left; without it the credits take the whole row.
        public static Box Privacy(Entries entries) => new Box(Inset, LinksTop(entries), LinkWidth, LinkHeight);

        public static Box Credits(Entries entries) => entries.Privacy
            ? new Box(Inset + LinkWidth + LinkBetween, LinksTop(entries), LinkWidth, LinkHeight)
            : new Box(Inset, LinksTop(entries), InnerWidth, LinkHeight);

        private const float LinkWidth = (InnerWidth - LinkBetween) / 2f;

        private static float LinksTop(Entries entries) => (entries.Skip ? Skip(entries) : Language(entries)).Bottom + LinksGap;

        // ---- The foot, up from the surface's lower edge. ----

        public static Box Version(float height) => new Box(Inset, height - VersionFoot - VersionHeight, InnerWidth, VersionHeight);

        public static Box Delete(float height) =>
            new Box((SurfaceWidth - DeleteWidth) / 2f, Version(height).Y - DeleteGap - DeleteHeight, DeleteWidth, DeleteHeight);

        // Why the deletion is closed, over its button.
        public static Box Note(float height) => new Box(Inset, Delete(height).Y - NoteGap - NoteHeight, InnerWidth, NoteHeight);

        public static Box Rule(float height, bool note) =>
            new Box(Inset, (note ? Note(height).Y - NoteGap : Delete(height).Y - RuleGap) - RuleHeight, InnerWidth, RuleHeight);

        // The question's no, exactly where Delete stood: the second tap of a double tap there keeps the data.
        public static Box Keep(float height) => Delete(height);

        public static Box Plate(float height)
        {
            // In the middle of the room between the title and Keep.
            float top = PageLayout.TitleTop + PageLayout.TitleHeight;
            return new Box((SurfaceWidth - PlateWidth) / 2f, top + (Keep(height).Y - top - PlateHeight) / 2f, PlateWidth, PlateHeight);
        }
    }
}
