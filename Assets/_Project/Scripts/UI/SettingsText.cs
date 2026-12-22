using Cryptforge.Core;
using Cryptforge.Localisation;

namespace Cryptforge.UI
{
    // The settings page's words (SettingsView), apart from it so the tests can read them. Its rows' own words are their views'.
    public static class SettingsText
    {
        public static string Title => Loc.Text("settings.title", "Settings");
        public static string Credits => Loc.Text("settings.credits", "Credits and licences");
        public static string CreditsIntro => Loc.Text("settings.credits_intro",
            "Made with Unity. The game carries the parts below; each one's notice and licence is as its owner wrote it.");
        public static string Delete => Loc.Text("settings.delete", "Delete my data");
        public static string DeleteClosed => Loc.Text("settings.delete_closed", "Closed during a run. Open Settings on the map screen.");
        public static string Bought => Loc.Text("settings.delete_bought", "What you bought comes back from the store.");
        public static string Version(string version) => Loc.Format("settings.version", "Version {version}", ("version", version));

        // The question, and what stands in its place when a file could not be deleted.
        public static string QuestionTitle(SettingsScreen screen) => screen == SettingsScreen.Failed
            ? Loc.Text("settings.failed_title", "Not everything was deleted")
            : Loc.Text("settings.delete_title", "Delete all your data?");

        public static string QuestionDetail(SettingsScreen screen) => screen == SettingsScreen.Failed
            ? Loc.Text("settings.failed_detail", "The phone kept a file. Try again, or close the game, open it and try once more.")
            : Loc.Text("settings.delete_detail",
                "All your progress and your settings go from this phone, and the game starts as on its first day. This cannot be undone.");

        public static string Confirm(SettingsScreen screen) => screen == SettingsScreen.Failed
            ? Loc.Text("settings.failed_again", "Try again")
            : Loc.Text("settings.delete_confirm", "Delete everything");

        public static string Keep(SettingsScreen screen) => screen == SettingsScreen.Failed
            ? Loc.Text("settings.failed_back", "Go back")
            : Loc.Text("settings.delete_keep", "Keep my data");
    }
}
