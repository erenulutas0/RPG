using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cryptforge.Tests
{
    // docs/72: the painted sets of the Husher, the Bell Thrall, the Void Moth and the Lens Stalker (the owner's Blender
    // delivery, packed by Tools/ArtReview/PackNewFloorEnemies.py) keep the horde's and the elites' contract; their prefabs
    // wear them, carry their act and its drawings; and the textures import as the bosses' do. The two floors' crowds (docs/72 10-11)
    // keep the same contract without an act, each the body and the numbers of the creature it stands in for.
    public sealed class NewFloorEnemyArtSetTests
    {
        private const string Characters = "Assets/_Project/Art/Characters/";

        private static EnemyArtSet Set(string name) =>
            AssetDatabase.LoadAssetAtPath<EnemyArtSet>(Characters + name + "/" + name + "ArtSet.asset");

        private static EnemyDefinition Definition(string name) =>
            AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/Enemy_" + name + ".asset");

        [TestCase("Husher", 6, 1.3f, 1.6f)]
        [TestCase("BellThrall", 6, 1.5f, 1.8f)]
        [TestCase("VoidMoth", 4, .7f, 1f)]
        [TestCase("LensStalker", 6, 1.6f, 1.9f)]
        [TestCase("TinChorister", 6, .5f, .7f)]
        [TestCase("BellowsDrudge", 6, .95f, 1.1f)]
        [TestCase("Ticker", 6, 1.05f, 1.25f)]
        [TestCase("CogPenitent", 6, 1.2f, 1.35f)]
        [TestCase("AshScribe", 6, .95f, 1.1f)]
        [TestCase("ArcHound", 6, .75f, .9f)]
        [TestCase("FallenStar", 6, 1.2f, 1.35f)]
        public void TheSetKeepsTheContract(string name, int frames, float low, float high)
        {
            EnemyArtSet set = Set(name);
            Assert.That(set, Is.Not.Null);
            Assert.That(set.IsValid, Is.True);
            Assert.That(set.HasPassingFrames, Is.EqualTo(frames == 6));
            Assert.That(set.HasStrikeWindup, Is.True);
            Assert.That(set.HasOwnRearDeath, Is.True);
            Assert.That(set.OwnDeathStep, Is.EqualTo(.06f));
            Assert.That(set.HasWindup, Is.False, "a telegraphed act is the act view's, not a boss's windup");
            Assert.That(set.HasEnragedFrames, Is.False);
            Assert.That(set.HasFall, Is.False);
            Assert.That(set.VisualTop, Is.InRange(low, high));
            foreach (FloorTheme theme in new[] { FloorTheme.Foundry, FloorTheme.Ice, FloorTheme.Gloam })
                Assert.That(set.ForTheme(theme), Is.Null, "born on its floor: its own look on every floor");
            foreach (bool rear in new[] { false, true })
            {
                for (int i = 0; i < frames; i++)
                    AssertFrame(set.GetFrame(i, rear), name);
                AssertFrame(set.GetStrikeWindup(rear), name);
            }
        }

        private static void AssertFrame(EnemyArtSet.Frame frame, string name)
        {
            Assert.That(frame.Body.name, Does.StartWith("CHR_" + name + "_"));
            Assert.That(frame.Body.name, Does.Not.Contain("_Flash"));
            Assert.That(frame.Flash.name, Is.EqualTo(frame.Body.name + "_Flash"));
            Assert.That(frame.Flash.rect, Is.EqualTo(frame.Body.rect), frame.Body.name);
            Assert.That(frame.Flash.pivot, Is.EqualTo(frame.Body.pivot), frame.Body.name);
            Assert.That(frame.Body.pivot.x, Is.EqualTo(frame.Body.rect.width * .5f), "mirrored about its floor point");
        }

        [TestCase("Husher", typeof(Husher), 2)]
        [TestCase("BellThrall", typeof(BellThrall), 2)]
        [TestCase("LensStalker", typeof(LensStalker), 4)]
        [TestCase("VoidMoth", null, 0)]
        public void ThePrefabWearsTheSetAndCarriesItsAct(string name, System.Type act, int drawings)
        {
            EnemyDefinition definition = Definition(name);
            Assert.That(definition, Is.Not.Null);
            Assert.That(definition.Prefab, Is.Not.Null);
            Assert.That(definition.Weapon, Is.Not.Null);
            Assert.That(definition.Flies, Is.EqualTo(name == "VoidMoth"));
            GameObject prefab = definition.Prefab.gameObject;
            var look = new SerializedObject(prefab.GetComponent<EnemyLookView>());
            Assert.That(look.FindProperty("_paintedArt").objectReferenceValue, Is.SameAs(Set(name)));
            if (act == null)
            {
                Assert.That(prefab.GetComponent<ActingEnemy>(), Is.Null);
                Assert.That(prefab.GetComponent<VoidMothView>(), Is.Not.Null);
                return;
            }
            Assert.That(prefab.GetComponent<ActingEnemy>(), Is.TypeOf(act));
            var view = new SerializedObject(prefab.GetComponent<EnemyActView>());
            foreach (string side in new[] { "_front", "_rear" })
            {
                SerializedProperty frames = view.FindProperty(side);
                Assert.That(frames.arraySize, Is.EqualTo(drawings), side);
                for (int i = 0; i < drawings; i++)
                    AssertFrame(new EnemyArtSet.Frame
                    {
                        Body = (Sprite)frames.GetArrayElementAtIndex(i).FindPropertyRelative("Body").objectReferenceValue,
                        Flash = (Sprite)frames.GetArrayElementAtIndex(i).FindPropertyRelative("Flash").objectReferenceValue
                    }, name);
            }
        }

        [TestCase("TinChorister", "PollenWraith", .9f)]
        [TestCase("TinChorister", "CinderMite", .9f)]
        [TestCase("BellowsDrudge", "Grunt", .7f)]
        [TestCase("Ticker", "Runner", 1f)]
        [TestCase("CogPenitent", "Tank", .6f)]
        [TestCase("AshScribe", "Grunt", .7f)]
        [TestCase("ArcHound", "Runner", 1f)]
        [TestCase("FallenStar", "Tank", .6f)]
        public void TheNewFloorsCrowdIsWhatItReplacesInItsOwnLook(string name, string replaced, float cycle)
        {
            EnemyDefinition own = Definition(name), old = Definition(replaced);
            Assert.That(own, Is.Not.Null);
            Assert.That((own.MaximumHealth, own.MoveSpeed, own.GoldReward, own.ExperienceReward, own.Flies),
                Is.EqualTo((old.MaximumHealth, old.MoveSpeed, old.GoldReward, old.ExperienceReward, old.Flies)));
            Assert.That(own.Weapon, Is.SameAs(old.Weapon));
            Assert.That(own.Id, Is.Not.EqualTo(old.Id));
            Assert.That(own.Prefab, Is.Not.Null.And.Not.SameAs(old.Prefab));
            GameObject prefab = own.Prefab.gameObject;
            Assert.That(prefab.name, Is.EqualTo(name));
            Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(prefab), Is.Not.Null, "a variant of the Grunt's");
            Assert.That(prefab.GetComponent<ActingEnemy>(), Is.Null);
            var look = new SerializedObject(prefab.GetComponent<EnemyLookView>());
            var oldLook = new SerializedObject(old.Prefab.GetComponent<EnemyLookView>());
            Assert.That(look.FindProperty("_paintedArt").objectReferenceValue, Is.SameAs(Set(name)));
            Assert.That(look.FindProperty("_look").intValue, Is.EqualTo(oldLook.FindProperty("_look").intValue));
            Assert.That(new SerializedObject(Set(name)).FindProperty("_walkCycleDistance").floatValue, Is.EqualTo(cycle));
            if (replaced != "CinderMite")
                Assert.That(Set(name).StrikeWindupSeconds,
                    Is.EqualTo(((EnemyArtSet)oldLook.FindProperty("_paintedArt").objectReferenceValue).StrikeWindupSeconds));
        }

        [TestCase("Husher", 48)]
        [TestCase("BellThrall", 48)]
        [TestCase("VoidMoth", 30)]
        [TestCase("LensStalker", 56)]
        [TestCase("TinChorister", 40)]
        [TestCase("BellowsDrudge", 40)]
        [TestCase("Ticker", 40)]
        [TestCase("CogPenitent", 40)]
        [TestCase("AshScribe", 40)]
        [TestCase("ArcHound", 40)]
        [TestCase("FallenStar", 40)]
        public void TheTexturesImportAsThePhoneReadsThem(string name, int count)
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Characters + name });
            Assert.That(guids.Length, Is.EqualTo(count));
            long bytes = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(128f), path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
                Assert.That(importer.isReadable, Is.False, path);
                TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
                bool flash = path.Contains("_Flash");
                Assert.That(android.overridden, Is.True, path);
                Assert.That(android.format, Is.EqualTo(flash ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4), path);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.That(Mathf.Max(texture.width, texture.height), Is.LessThanOrEqualTo(android.maxTextureSize), path);
                int block = flash ? 6 : 4;
                bytes += 16L * ((texture.width + block - 1) / block) * ((texture.height + block - 1) / block);
            }
            Assert.That(bytes, Is.LessThan(2.5f * 1024 * 1024), "a set's memory on the phone");
        }
    }
}
