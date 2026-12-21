#if CRYPTFORGE_AUDIO
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cryptforge.Tests
{
    // The .meta files Tools/Audio writes, as Unity reads them (docs/85 section 6), once the project has the Audio module. They
    // were written without an Editor at hand: a field Unity did not take would show here as its default.
    public sealed class SoundImportTests
    {
        private const string Folder = "Assets/_Project/Resources/Sound";

        private static IEnumerable<string> Paths()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }))
                yield return AssetDatabase.GUIDToAssetPath(guid);
        }

        [Test]
        public void EveryClipIsImportedAsItsLengthAsks()
        {
            int clips = 0;
            foreach (string path in Paths())
            {
                clips++;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                bool floor = path.Contains("/floor_");
                Assert.That(importer.forceToMono, Is.True, path);
                Assert.That(clip.channels, Is.EqualTo(1), path);
                Assert.That(settings.compressionFormat, Is.EqualTo(clip.length <= .5f ? AudioCompressionFormat.ADPCM : AudioCompressionFormat.Vorbis), path);
                Assert.That(settings.loadType, Is.EqualTo(floor ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad), path);
                Assert.That(settings.preloadAudioData, Is.True, path);
            }
            Assert.That(clips, Is.EqualTo(82));
        }
    }
}
#endif
