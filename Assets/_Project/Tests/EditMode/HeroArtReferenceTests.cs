using System.Collections.Generic;
using System.Linq;
using Cryptforge.Art;
using Cryptforge.Content;
using NUnit.Framework;
using UnityEditor;

namespace Cryptforge.Tests
{
    // HeroArtReference: a hero's pictures come into memory when the hero is drawn, not with whatever knows the hero.
    public sealed class HeroArtReferenceTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";

        private static List<HeroDefinition> Heroes()
        {
            List<HeroDefinition> heroes = AssetDatabase.FindAssets("t:HeroDefinition").Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<HeroDefinition>).ToList();
            Assert.That(heroes.Count, Is.EqualTo(6));
            return heroes;
        }

        private static IEnumerable<string> SetsHeldBy(string path) => AssetDatabase.GetDependencies(path, true)
            .Where(each => AssetDatabase.GetMainAssetTypeAtPath(each) == typeof(RenderedCharacterArtSet));

        [Test]
        public void EveryHeroFindsASetOfItsOwn()
        {
            var seen = new HashSet<RenderedCharacterArtSet>();
            foreach (HeroDefinition hero in Heroes())
            {
                Assert.That(hero.RenderedArt != null && hero.RenderedArt.IsValid, Is.True, hero.Id);
                Assert.That(seen.Add(hero.RenderedArt), Is.True, hero.Id + " wears another hero's");
            }
            Assert.That(HeroArtReference.For(null), Is.Null);
            Assert.That(HeroArtReference.For("hero_none"), Is.Null);
        }

        [Test]
        public void NoDefinitionAndNotTheSceneHoldsAHerosSet()
        {
            var sets = new List<string>();
            foreach (HeroDefinition hero in Heroes())
            {
                Assert.That(SetsHeldBy(AssetDatabase.GetAssetPath(hero)), Is.Empty, hero.Id);
                sets.Add(AssetDatabase.GetAssetPath(hero.RenderedArt));
            }
            Assert.That(SetsHeldBy(ScenePath).Intersect(sets), Is.Empty);
        }
    }
}
