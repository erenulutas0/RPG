using System.Collections.Generic;
using System.IO;
using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cryptforge.Tests
{
    // The painted sets of the new floors' gate bosses (docs/71 N3 and A3), rendered from their own Blender scripts and packed by
    // Tools/ArtReview/PackBossSprites.py onto the contract of the Forge Warden, the Glass Regent and Rootmother Myrr: every
    // row in both facings and both phases, each body sharing its flash's rect and a pivot at the feet on its middle, a fall
    // of four beats whose knee and last drawing are the remains, nothing near the telegraphs' red-orange, the textures
    // imported as the Regent's.
    [TestFixture("ChoirmasterNine", "CHR_Nine_")]
    [TestFixture("StarvedAstronomer", "CHR_Astronomer_")]
    public sealed class DeliveredBossArtSetTests
    {
        // Choirmaster Nine is the widest boss (the pipes, both arms and the baton): packed at 5.33 MiB; the Astronomer
        // at 4.71.
        private const long BudgetBytes = (long)(5.6 * 1024 * 1024);
        private readonly string _name, _folder, _prefix;

        public DeliveredBossArtSetTests(string name, string prefix)
        {
            _name = name;
            _prefix = prefix;
            _folder = "Assets/_Project/Art/Characters/" + name;
        }

        private EnemyArtSet Set()
        {
            string path = _folder + "/" + _name + "ArtSet.asset";
            var set = AssetDatabase.LoadAssetAtPath<EnemyArtSet>(path);
            Assert.That(set, Is.Not.Null, path);
            return set;
        }

        private static List<EnemyArtSet.Frame> Bodies(EnemyArtSet set)
        {
            var frames = new List<EnemyArtSet.Frame>();
            foreach (bool rear in new[] { false, true })
                foreach (bool hot in new[] { false, true })
                {
                    for (int i = 0; i < 6; i++) frames.Add(set.GetFrame(i, rear, hot));
                    for (int quarter = 0; quarter < 4; quarter++) frames.Add(set.GetWalkingWindup(quarter, rear, hot));
                }
            return frames;
        }

        private static HashSet<Sprite> Falls(EnemyArtSet set)
        {
            var falls = new HashSet<Sprite>(set.GetFall(false));
            falls.UnionWith(set.GetFall(true));
            return falls;
        }

        [Test]
        public void TheSetIsCompleteOnTheBossContract()
        {
            EnemyArtSet set = Set();
            Assert.That(set.IsValid && set.HasPassingFrames && set.HasWindup && set.HasEnragedFrames, Is.True);
            Assert.That(set.HasWalkingWindup(false) && set.HasWalkingWindup(true), Is.True);
            Assert.That(set.HasFall && set.HasRearFall, Is.True);
            Assert.That(set.HasStrikeWindup || set.HasOwnDeath, Is.False, "a boss's contract, not a horde enemy's");
            var seen = new HashSet<Sprite>();
            foreach (EnemyArtSet.Frame frame in Bodies(set))
            {
                Assert.That(seen.Add(frame.Body), Is.True, frame.Body.name + ": its own drawing.");
                Assert.That(set.FlashOf(frame.Body), Is.SameAs(frame.Flash), frame.Body.name);
                Assert.That(frame.Flash.name, Is.EqualTo(frame.Body.name.Replace("_hot", "") + "_Flash"), "one silhouette for both phases");
            }
            Assert.That(seen.Count, Is.EqualTo(40));
            foreach (bool rear in new[] { false, true })
                foreach (bool hot in new[] { false, true })
                    Assert.That(set.GetWalkingWindup(2, rear, hot).Body, Is.SameAs(set.GetWindup(rear, hot).Body), "the hold is contact B");
            Sprite[] front = set.GetFall(false), back = set.GetFall(true);
            Assert.That((front.Length, back.Length, Falls(set).Count), Is.EqualTo((4, 4, 6)), "the last two beats shared");
            Assert.That((front[2], front[3]), Is.EqualTo((back[2], back[3])));
            Assert.That(set.Death, Is.EqualTo(new[] { front[1], front[3] }));
            Assert.That(set.FallSeconds, Is.EqualTo(1.32f).Within(1e-4f), "the bosses' beat");
            foreach (FloorTheme theme in new[] { FloorTheme.Foundry, FloorTheme.Ice, FloorTheme.Gloam })
                Assert.That(set.ForTheme(theme), Is.Null, "his own look on every floor");
            var look = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/" + _name + ".prefab").GetComponent<EnemyLookView>();
            Assert.That(new SerializedObject(look).FindProperty("_paintedArt").objectReferenceValue, Is.SameAs(set), "his prefab wears it");
        }

        [Test]
        public void EveryFrameStandsOnItsFeetAtTheBossesScale()
        {
            EnemyArtSet set = Set();
            foreach (EnemyArtSet.Frame frame in Bodies(set))
            {
                Rect rect = frame.Body.rect;
                string at = frame.Body.name;
                Assert.That((frame.Flash.rect, frame.Flash.pivot), Is.EqualTo((rect, frame.Body.pivot)), at);
                Assert.That((frame.Body.pixelsPerUnit, frame.Flash.pixelsPerUnit), Is.EqualTo((128f, 128f)), at);
                Assert.That(frame.Body.pivot.x, Is.EqualTo(rect.width / 2f).Within(1e-3f), at);
                Assert.That(frame.Body.pivot.y, Is.InRange(0f, rect.height * .4f), at);
                Assert.That(rect.height / 128f, Is.InRange(2f, 3.6f), at);
            }
            foreach (Sprite fall in Falls(set))
                Assert.That(fall.pixelsPerUnit, Is.EqualTo(128f), fall.name);
            Assert.That(set.VisualTop, Is.InRange(2f, 2.8f), "the bar over his crown");
            Assert.That(set.WalkCycleDistance, Is.InRange(.5f, 1.2f));
        }

        [Test]
        public void NothingOfHisIsTheTelegraphsRedOrange()
        {
            EnemyArtSet set = Set();
            HashSet<Sprite> drawings = Falls(set);
            foreach (EnemyArtSet.Frame frame in Bodies(set)) drawings.Add(frame.Body);
            foreach (Sprite drawing in drawings)
            {
                int warning = 0;
                foreach (Color32 texel in Texels(drawing))
                    if (texel.a >= 128 && Mathf.Abs(texel.r - 255) < 28 && Mathf.Abs(texel.g - 90) < 28 && Mathf.Abs(texel.b - 60) < 28)
                        warning++;
                Assert.That(warning, Is.Zero, drawing.name + ": #FF5A3C is the telegraphs' alone (docs/52 2.1 rule 3).");
            }
            double sum = 0;
            int count = 0;
            foreach (Color32 texel in Texels(set.GetFrame(0, false).Body))
                if (texel.a >= 128)
                {
                    sum += (.2126 * texel.r + .7152 * texel.g + .0722 * texel.b) / 255.0;
                    count++;
                }
            Assert.That(sum / count, Is.InRange(.28, .38), "The idle stands out of the dark floor, no brighter than the Regent.");
        }

        // BossFeelView lays its light over the whole body through a tell: the Warden's ember turned these bosses' own colours
        // (the Astronomer's indigo robe above all) into the telegraph's.
        [Test]
        public void HisTellGlowsInHisOwnLightNotTheWardensEmber()
        {
            GameObject boss = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/" + _name + ".prefab");
            GameObject warden = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/ForgeWarden.prefab");
            BossFeelView.Palette light = BossFeelView.LightOf(boss.transform), ember = BossFeelView.LightOf(warden.transform);
            Assert.That(light.Tell, Is.Not.EqualTo(ember.Tell));
            foreach (Color colour in new[] { light.Tell, light.Hot, light.Spark })
                Assert.That(colour.g, Is.GreaterThanOrEqualTo(.7f), "no red-orange: that is the telegraphs' and the Warden's furnace");
        }

        [Test]
        public void TheTexturesImportAsTheRegentsInsideTheBudget()
        {
            string[] guids = AssetDatabase.FindAssets(_prefix + " t:Texture2D", new[] { _folder });
            Assert.That(guids.Length, Is.EqualTo(66), "20 drawings a phase, 20 flashes, the fall's 6");
            long bytes = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That((importer.spriteImportMode, importer.mipmapEnabled, importer.filterMode, importer.isReadable, importer.npotScale),
                    Is.EqualTo((SpriteImportMode.Single, false, FilterMode.Bilinear, false, TextureImporterNPOTScale.None)), path);
                TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
                bool flash = path.EndsWith("_Flash.png");
                Assert.That((android.overridden, android.format), Is.EqualTo((true, flash ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4)), path);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.That(Mathf.Max(texture.width, texture.height), Is.LessThanOrEqualTo(android.maxTextureSize), path);
                Assert.That((texture.width % 4, texture.height % 4), Is.EqualTo((0, 0)), path);
                int block = flash ? 6 : 4;
                bytes += (long)((texture.width + block - 1) / block) * ((texture.height + block - 1) / block) * 16;
            }
            Assert.That(bytes, Is.LessThanOrEqualTo(BudgetBytes));
        }

        // The source PNG as packed: the textures import non-readable.
        private static Color32[] Texels(Sprite sprite)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite.texture))), Is.True, sprite.name);
                return texture.GetPixels32();
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }
    }
}
