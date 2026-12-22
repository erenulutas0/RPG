using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Combat;
using Cryptforge.Sound;
using NUnit.Framework;

namespace Cryptforge.CombatChecks
{
    // The clips against the book and the rules they speak for (docs/85): every variant is there and nothing else is, a tell
    // is its telegraph long, and the import settings and the size keep to the budget. Without Unity: Unity's own reading of
    // the .meta files is SoundImportTests' to check.
    public sealed class SoundClipTests
    {
        private static readonly string[] Floors =
        {
            "floor_ember_halls", "floor_quicksilver_vaults", "floor_gloam_gardens", "floor_choir_of_gears", "floor_ashen_observatory"
        };

        private static IEnumerable<string> Effects()
        {
            foreach (SoundCue cue in Enum.GetValues(typeof(SoundCue)))
                for (int v = 0; v < SoundBook.Of(cue).Variants; v++)
                    yield return SoundBook.Of(cue).PathOf(v);
        }

        [Test]
        public void EveryClipOfTheBookIsThereAndNoOther()
        {
            string[] wanted = Effects().Concat(Floors.Select(SoundBook.AmbientOf)).Select(p => Path.GetFileName(p)).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            string[] found = Directory.GetFiles(Path.Combine(SoundClips.Folder, "Sound"), "*.wav").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Assert.That(found, Is.EqualTo(wanted));
            Assert.That(SoundBook.AmbientOf("floor_final_swarm"), Is.Null);
        }

        [Test]
        public void EveryClipIsMonoSixteenBitAndShort()
        {
            foreach (string effect in Effects())
            {
                var clip = SoundClips.Read(SoundClips.PathOf(effect));
                Assert.That((clip.Channels, clip.Rate, clip.Bits), Is.EqualTo((1, 44100, 16)), effect);
                Assert.That(clip.Seconds, Is.InRange(.01f, 4f), effect);
            }
            foreach (string floor in Floors)
            {
                var clip = SoundClips.Read(SoundClips.PathOf(SoundBook.AmbientOf(floor)));
                Assert.That((clip.Channels, clip.Rate, clip.Bits), Is.EqualTo((1, 22050, 16)), floor);
                Assert.That(clip.Seconds, Is.EqualTo(16f).Within(1e-3f), floor);
            }
        }

        // The clip ends as the blow lands: a telegraph retuned in its rule must have its tell made again.
        [TestCase(SoundCue.TellWarden, WardenRule.Telegraph)]
        [TestCase(SoundCue.TellRegent, RegentRule.Telegraph)]
        [TestCase(SoundCue.TellMyrr, MyrrRule.Telegraph)]
        [TestCase(SoundCue.TellAstronomer, AstronomerRule.SpotTelegraph)]
        [TestCase(SoundCue.TellNine, ChoirmasterRule.DownbeatTelegraph)]
        [TestCase(SoundCue.TellNineBreath, ChoirmasterRule.BreathSeconds)]
        [TestCase(SoundCue.TellBell, BellRule.WarningSeconds)]
        [TestCase(SoundCue.TellAsh, AshTideRule.WarningSeconds)]
        [TestCase(SoundCue.TellPit, PitEruptionRule.Warning)]
        public void ATellIsAsLongAsItsTelegraph(SoundCue tell, float telegraph) =>
            Assert.That(SoundClips.Read(SoundClips.PathOf(SoundBook.Of(tell).PathOf(0))).Seconds, Is.EqualTo(telegraph).Within(.002f));

        // Half a second and under: ADPCM (a frame of a phone's time to decode), 4 bits a sample and a few of header; longer:
        // Vorbis. The figures of 1.5 MB are docs/85's; the size of a Vorbis clip is reckoned, 12 kB a second at most.
        [Test]
        public void TheImportSettingsKeepTheClipsSmall()
        {
            double bytes = 0;
            foreach (string wav in Directory.GetFiles(Path.Combine(SoundClips.Folder, "Sound"), "*.wav"))
            {
                string name = Path.GetFileNameWithoutExtension(wav);
                string meta = File.ReadAllText(wav + ".meta");
                var clip = SoundClips.Read(wav);
                bool floor = name.StartsWith("floor_", StringComparison.Ordinal);
                bool small = clip.Seconds <= .5f;
                Assert.That(meta, Does.Contain("forceToMono: 1"), name);
                Assert.That(meta, Does.Contain("normalize: 0"), name + ": its level is the generator's");
                Assert.That(meta, Does.Contain($"loadType: {(floor ? 1 : 0)}"), name);
                Assert.That(meta, Does.Contain($"compressionFormat: {(small ? 2 : 1)}"), name);
                bytes += small ? clip.Seconds * clip.Rate * .57 : clip.Seconds * (floor ? 3600 : 12000);
            }
            Assert.That(bytes, Is.LessThan(1.5e6));
        }
    }
}
