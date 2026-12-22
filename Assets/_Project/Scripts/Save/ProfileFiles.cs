namespace Cryptforge.Save
{
    // The profile's file names, apart from ProfileStore (which needs Unity's JsonUtility) so SavedData and its tests read them.
    public static class ProfileFiles
    {
        public const string Main = "profile.json";
        public const string Temp = Main + ".tmp";
        public const string Backup = Main + ".bak";
        public const string Unreadable = Main + ".unreadable";
    }
}
