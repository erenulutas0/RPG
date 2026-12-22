namespace Cryptforge.UI
{
    // The full page's frame (PageShell: the achievements page, the settings page), in canvas units: the surface's sides in the
    // 1080-wide safe area and its ends, and from the surface's top the title band with Back at its left. Pure, so
    // SettingsLayout and its tests stand on the same numbers.
    public static class PageLayout
    {
        public const float Side = 24f;
        public const float End = 16f;
        public const float Inset = 40f;
        public const float TitleTop = 26f;
        public const float TitleHeight = 90f;
        public const float BackLeft = 14f;
        public const float BackWidth = 186f;
    }
}
