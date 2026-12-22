namespace Cryptforge.Sound
{
    // The player's volume as the pause screen shows it: four steps, a tap each, round again after the lowest. Pure.
    public static class SoundVolume
    {
        public const int Full = 100;
        public const int Step = 25;
        // The PlayerPrefs keys of the switch and the volume (SoundRuntime).
        public const string OnPreferenceKey = "cryptforge.sound";
        public const string VolumePreferenceKey = "cryptforge.volume";

        public static int Next(int percent) => percent <= Step ? Full : Clean(percent) - Step;

        // A stored value brought to a step: anything else in the preferences is not the player's.
        public static int Clean(int percent) =>
            percent >= Full ? Full : percent <= Step ? Step : percent / Step * Step;

        // The ear hears a level by its square and more: half the bar sounds about half as loud.
        public static float Gain(int percent)
        {
            float share = Clean(percent) / (float)Full;
            return share * share;
        }
    }
}
