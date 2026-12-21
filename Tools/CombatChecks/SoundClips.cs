using System;
using System.IO;
using Cryptforge.Sound;
using NUnit.Framework;

namespace Cryptforge.CombatChecks
{
    // The generated WAVs as Tools/Audio wrote them, read from the repository: their headers and lengths.
    internal static class SoundClips
    {
        public static readonly string Folder = Find();

        private static string Find()
        {
            string directory = TestContext.CurrentContext.TestDirectory;
            while (directory != null && !Directory.Exists(Path.Combine(directory, "Assets", "_Project")))
                directory = Path.GetDirectoryName(directory);
            return Path.Combine(directory ?? ".", "Assets", "_Project", "Resources");
        }

        public static string PathOf(string resource) => Path.Combine(Folder, resource.Replace('/', Path.DirectorySeparatorChar) + ".wav");

        public static (int Channels, int Rate, int Bits, float Seconds) Read(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            int channels = BitConverter.ToInt16(bytes, 22), rate = BitConverter.ToInt32(bytes, 24), bits = BitConverter.ToInt16(bytes, 34);
            int at = 12;
            while (System.Text.Encoding.ASCII.GetString(bytes, at, 4) != "data")
                at += 8 + BitConverter.ToInt32(bytes, at + 4);
            return (channels, rate, bits, BitConverter.ToInt32(bytes, at + 4) / (float)(channels * bits / 8) / rate);
        }

        public static float[][] Seconds()
        {
            var seconds = new float[SoundBook.CueCount][];
            for (int i = 0; i < seconds.Length; i++)
            {
                SoundSpec spec = SoundBook.Of((SoundCue)i);
                seconds[i] = new float[spec.Variants];
                for (int v = 0; v < spec.Variants; v++)
                    seconds[i][v] = Read(PathOf(spec.PathOf(v))).Seconds;
            }
            return seconds;
        }
    }
}
