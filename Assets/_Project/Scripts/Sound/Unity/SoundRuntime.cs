using System;
using UnityEngine;

namespace Cryptforge.Sound
{
    // The player's sound setting, kept as LocalisationRuntime keeps the language: in PlayerPrefs, apart from the profile save.
    // Read by SoundStage alone, which stands only behind development/sound.txt.
    public static class SoundRuntime
    {
        public const string OnKey = SoundVolume.OnPreferenceKey;
        public const string VolumeKey = SoundVolume.VolumePreferenceKey;

        public static event Action Changed;

        public static bool IsOn => PlayerPrefs.GetInt(OnKey, 1) != 0;
        public static int VolumePercent => SoundVolume.Clean(PlayerPrefs.GetInt(VolumeKey, SoundVolume.Full));

        public static void SetOn(bool on)
        {
            PlayerPrefs.SetInt(OnKey, on ? 1 : 0);
            Store();
        }

        public static void SetVolume(int percent)
        {
            PlayerPrefs.SetInt(VolumeKey, SoundVolume.Clean(percent));
            Store();
        }

        private static void Store()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
