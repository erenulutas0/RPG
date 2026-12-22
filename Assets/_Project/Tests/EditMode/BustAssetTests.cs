using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cryptforge.Tests
{
    // docs/90: the shipped busts - one for every hero and every boss that speaks, small enough for the phone.
    public sealed class BustAssetTests
    {
        private const string Folder = "Assets/_Project/Resources/Portraits";
        private static readonly string[] Bosses =
            { BossBark.WardenId, BossBark.RegentId, BossBark.MyrrId, BossBark.NineId, BossBark.AstronomerId };

        private static IEnumerable<HeroDefinition> Heroes()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:HeroDefinition", new[] { "Assets/_Project" }))
                yield return AssetDatabase.LoadAssetAtPath<HeroDefinition>(AssetDatabase.GUIDToAssetPath(guid));
        }

        [Test]
        public void EveryBossThatSpeaksHasABustForEachPhase([ValueSource(nameof(Bosses))] string id)
        {
            Sprite calm = BustArt.Boss(id, false), hot = BustArt.Boss(id, true);
            Assert.That(calm, Is.Not.Null);
            Assert.That(hot, Is.Not.Null.And.Not.SameAs(calm));
            Assert.That(BossBark.TryLine(id, BarkMoment.Spawn, out _), Is.True);
            Assert.That(BustArt.Light(id), Is.Not.EqualTo(BustArt.Light("nobody")), "Its own light.");
        }

        [Test]
        public void NoBustForWhatHasNone()
        {
            Assert.That(BustArt.Boss(null, true), Is.Null);
            Assert.That(BustArt.Boss("enemy_runner", false), Is.Null);
            Assert.That(BustArt.OnResult(null, true), Is.Null);
        }

        [Test]
        public void EveryHerosPortraitIsItsOwnBust()
        {
            int seen = 0;
            foreach (HeroDefinition hero in Heroes())
            {
                seen++;
                Assert.That(hero.Portrait, Is.Not.Null, hero.name);
                Assert.That(AssetDatabase.GetAssetPath(hero.Portrait), Is.EqualTo(Folder + "/" + hero.Id + ".png"), hero.name);
                Assert.That(BustArt.OnResult(hero, true), Is.Not.Null);
                Assert.That(BustArt.OnResult(hero, false), Is.Not.Null);
            }
            Assert.That(seen, Is.EqualTo(6));
        }

        [Test]
        public void TheFirstTwoHeroesHaveAFaceForEachEnd()
        {
            foreach (HeroDefinition hero in Heroes())
            {
                bool painted = hero.Id == "hero_vanguard" || hero.Id == "hero_cinder_arcanist";
                Assert.That(BustArt.OnResult(hero, true) != hero.Portrait, Is.EqualTo(painted), hero.Id);
                Assert.That(BustArt.OnResult(hero, false) != hero.Portrait, Is.EqualTo(painted), hero.Id);
            }
        }

        [Test]
        public void ABosssHazardIsTheBosssAndAFloorsIsNobodys()
        {
            Assert.That(BustArt.BossOfHazard(BellService.NineKillerId), Is.EqualTo(BossBark.NineId));
            Assert.That(BustArt.BossOfHazard(AshTideService.CalledKillerId), Is.EqualTo(BossBark.AstronomerId));
            Assert.That(BustArt.BossOfHazard(WardenSlamService.BeamKillerId), Is.EqualTo(BossBark.AstronomerId));
            Assert.That(BustArt.BossOfHazard(BellService.KillerId), Is.Null);
            Assert.That(BustArt.BossOfHazard(AshTideService.KillerId), Is.Null);
            Assert.That(BustArt.BossOfHazard(null), Is.Null);
        }

        [Test]
        public void TheBustsAreImportedForThePhone()
        {
            int seen = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                seen++;
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.mipmapEnabled && importer.alphaIsTransparency && !importer.isReadable, Is.True, path);
                TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
                Assert.That(android.overridden, Is.True, path);
                Assert.That(android.maxTextureSize, Is.LessThanOrEqualTo(512), path);
                if (!path.EndsWith("Glow.png"))
                    Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ASTC_6x6), path);
            }
            Assert.That(seen, Is.EqualTo(21), "Six heroes, four faces, five bosses twice, the glow.");
        }
    }
}
