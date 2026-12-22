using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cryptforge.Tests
{
    // Nix Vane's imported sprites (docs/46 "Nix's art", 2026-12-06; rendered by Tools/ArtReview/BuildBlenderRiftblade.py,
    // packed by PackRiftbladeSprites.py), as CinderArcanistArtSetTests pins Ilya's: the set is complete in all eight
    // facings - the west three rendered, not mirrored - every frame is cut from the Riftblade atlases at 100 pixels a unit
    // with its pivot on the floor under the feet, the atlases import as Ilya's do (bilinear, no mipmaps, not readable, ASTC
    // 4x4 on Android) inside the measured memory, the portrait is the south idle, and the Riftblade - only the Riftblade -
    // wears the set. Phase Dash plays the Cast clip (the hero's skill 1 raises AbilityController.Used), so the set draws no
    // optional Dash motion, and the Cast clip outlasts the dash's travel.
    public sealed class RiftbladeArtSetTests
    {
        private const string Folder = "Assets/_Project/Art/Characters/Riftblade";
        private const string SetPath = Folder + "/RiftbladeArtSet.asset";
        private const string HeroPath = "Assets/_Project/Resources/DevelopmentHeroes/Hero_Riftblade.asset";
        // 2026-12-06: one 1664x1764 page, 2,935,296 texels as ASTC 4x4 (8 bits a texel; 2.80 MB) for the eight facings,
        // under Ilya's 4.20 MB (docs/46 section 5's target: about Ilya's) - no staff, hood or crucible's halo to hold. A
        // little headroom, so a repack that grows is noticed. 2026-12-22: a second page, 1664x716, holds the poses of
        // Quicksilver Flurry and Mirror Riposte: 4,126,720 texels, 3.94 MB.
        private const long BudgetBytes = 4_350_000L;
        // The most texels a standing frame's lowest pixels lie under the floor pivot: the near boot and its outline, the
        // lunge's front foot reaching toward the camera (16 measured).
        private const float FeetBelowPivot = 20f;

        private static readonly Dictionary<RenderedMotion, int> Frames = new Dictionary<RenderedMotion, int>
        {
            { RenderedMotion.Idle, 8 }, { RenderedMotion.Walk, 8 }, { RenderedMotion.WalkStrike, 8 },
            { RenderedMotion.Strike, 5 }, { RenderedMotion.Cast, 5 }, { RenderedMotion.Hit, 3 }, { RenderedMotion.Death, 5 },
            { RenderedMotion.Skill2, 6 }, { RenderedMotion.Skill3, 5 }
        };

        private static RenderedCharacterArtSet Set()
        {
            var set = AssetDatabase.LoadAssetAtPath<RenderedCharacterArtSet>(SetPath);
            Assert.That(set, Is.Not.Null, SetPath);
            return set;
        }

        private static HeroDefinition Hero(string path)
        {
            var hero = AssetDatabase.LoadAssetAtPath<HeroDefinition>(path);
            Assert.That(hero, Is.Not.Null, path);
            return hero;
        }

        [Test]
        public void TheSetHasEveryMotionInEveryFacing()
        {
            RenderedCharacterArtSet set = Set();
            Assert.That(set.IsValid, Is.True);
            Assert.That(set.DrawsWest, Is.True, "All eight facings are rendered: nothing is mirrored.");
            Assert.That(set.StrideLength, Is.EqualTo(1.25f).Within(1e-5f), "The render's stride (BuildBlenderRiftblade.STRIDE).");
            var seen = new HashSet<Sprite>();
            foreach (KeyValuePair<RenderedMotion, int> clip in Frames)
            {
                Assert.That(set.FrameCount(clip.Key), Is.EqualTo(clip.Value), clip.Key.ToString());
                for (int f = 0; f < RenderedCharacterFrames.FacingCount; f++)
                    for (int k = 0; k < clip.Value; k++)
                    {
                        Sprite sprite = set.Frame(clip.Key, (RenderedFacing)f, k);
                        Assert.That(sprite, Is.Not.Null, $"{clip.Key} {(RenderedFacing)f} {k}");
                        Assert.That(seen.Add(sprite), Is.True, $"{clip.Key} {(RenderedFacing)f} {k} is its own frame.");
                        Assert.That(sprite.name, Is.EqualTo($"riftblade_{Clip(clip.Key)}_{Facing((RenderedFacing)f)}_{k}"),
                            "The packer's frame for that motion, facing and step.");
                    }
            }
            Assert.That(seen.Count, Is.EqualTo(424), "42 frames and the two skill poses' 11 in each of the eight facings.");
            RenderedClipTiming[] timings = set.Timings();
            Assert.That(timings[(int)RenderedMotion.Idle].Loops, Is.True);
            Assert.That(timings[(int)RenderedMotion.Walk].Loops, Is.True);
            Assert.That(timings[(int)RenderedMotion.Death].Loops, Is.False, "Death holds its last frame.");
            foreach (RenderedMotion timed in new[] { RenderedMotion.Idle, RenderedMotion.Strike, RenderedMotion.Cast,
                         RenderedMotion.Hit, RenderedMotion.Death })
                Assert.That(timings[(int)timed].FramesPerSecond, Is.GreaterThan(0f), timed.ToString());
            foreach (RenderedMotion skill in new[] { RenderedMotion.Skill2, RenderedMotion.Skill3 })
            {
                Assert.That(timings[(int)skill].Loops, Is.False, skill.ToString());
                Assert.That(timings[(int)skill].Seconds, Is.InRange(0.35f, 0.5f), skill.ToString());
            }
        }

        // The poses follow the hero's slots (docs/46 section 9): skill 2 is Quicksilver Flurry, 3 Mirror Riposte.
        [Test]
        public void TheSkillsAreInTheSlotsThePosesWereDrawnFor()
        {
            HeroDefinition nix = Hero(HeroPath);
            Assert.That(nix.SkillAt(2).CreateRuntime().Kind, Is.EqualTo(AbilityKind.QuicksilverFlurry));
            Assert.That(nix.SkillAt(3).CreateRuntime().Kind, Is.EqualTo(AbilityKind.MirrorRiposte));
        }

        [Test]
        public void EveryFrameIsCutFromTheAtlasesAtTheGamesScaleWithItsFeetOnThePivot()
        {
            RenderedCharacterArtSet set = Set();
            foreach (KeyValuePair<RenderedMotion, int> clip in Frames)
                for (int f = 0; f < RenderedCharacterFrames.FacingCount; f++)
                    for (int k = 0; k < clip.Value; k++)
                    {
                        Sprite sprite = set.Frame(clip.Key, (RenderedFacing)f, k);
                        string at = $"{clip.Key} {(RenderedFacing)f} {k}";
                        Assert.That(AssetDatabase.GetAssetPath(sprite.texture), Does.StartWith(Folder + "/CHR_Riftblade_"), at);
                        Assert.That(sprite.pixelsPerUnit, Is.EqualTo(100f), at);
                        Assert.That(sprite.packed, Is.False, at);
                        Rect rect = sprite.rect;
                        Assert.That(sprite.pivot.x, Is.InRange(0f, rect.width), at);
                        Assert.That(sprite.pivot.y, Is.InRange(0f, rect.height * 0.5f), at);
                        // Standing, in every facing the feet stand on the pivot: only the near boot, its outline and a
                        // dagger's point reach below it, so the west frames register with the east ones on one floor point.
                        // (At least the outline's texel: a running foot's lowest frames sit at 0.9999998 of one.)
                        if (clip.Key != RenderedMotion.Death)
                            Assert.That(sprite.pivot.y, Is.InRange(0.5f, FeetBelowPivot), at);
                        // About 1.2 units tall standing; nothing is huge.
                        Assert.That(rect.height / sprite.pixelsPerUnit, Is.InRange(0.5f, 2.1f), at);
                    }
        }

        [Test]
        public void TheHeroPortraitIsItsSouthIdle()
        {
            // Hero_Riftblade._portrait names the sprite by its atlas's GUID; the packer keeps it on that atlas.
            Assert.That(Hero(HeroPath).Portrait, Is.SameAs(Set().Frame(RenderedMotion.Idle, RenderedFacing.South, 0)));
        }

        [Test]
        public void TheAtlasesImportLikeIlyasInsideTheBudget()
        {
            long bytes = 0;
            string[] guids = AssetDatabase.FindAssets("CHR_Riftblade_ t:Texture2D", new[] { Folder });
            Assert.That(guids.Length, Is.GreaterThan(0));
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple), path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Bilinear), path);
                Assert.That(importer.isReadable, Is.False, path);
                Assert.That(importer.alphaIsTransparency, Is.True, path);
                Assert.That(importer.npotScale, Is.EqualTo(TextureImporterNPOTScale.None), path);
                TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
                Assert.That(android.overridden, Is.True, path);
                Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ASTC_4x4), path);
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.That(texture.width, Is.LessThanOrEqualTo(android.maxTextureSize), path + " is never downscaled.");
                Assert.That(texture.height, Is.LessThanOrEqualTo(android.maxTextureSize), path);
                bytes += (long)((texture.width + 3) / 4 * 4) * ((texture.height + 3) / 4 * 4);
            }
            Assert.That(bytes, Is.LessThanOrEqualTo(BudgetBytes), "Nix's frames as ASTC 4x4.");
        }

        // The Riftblade wears its own set (the placeholder of 2026-12-06 - Ilya's set tinted silver - is gone), and no
        // other hero wears it.
        [Test]
        public void OnlyTheRiftbladeWearsThisSet()
        {
            RenderedCharacterArtSet set = Set();
            HeroDefinition nix = Hero(HeroPath);
            Assert.That(nix.RenderedArt, Is.SameAs(set));
            Assert.That(AssetDatabase.GetAssetPath(nix.Portrait.texture), Does.StartWith(Folder + "/CHR_Riftblade_"));
            HeroDefinition ilya = Hero("Assets/_Project/Data/Heroes/Hero_CinderArcanist.asset");
            HeroDefinition vanguard = Hero("Assets/_Project/Data/Heroes/Hero_Vanguard.asset");
            Assert.That(ilya.RenderedArt, Is.Not.Null.And.Not.SameAs(set), "Ilya wears its own.");
            Assert.That(vanguard.RenderedArt, Is.Not.Null.And.Not.SameAs(set), "The Vanguard wears its own.");
            Assert.That(nix.RenderedArt, Is.Not.SameAs(ilya.RenderedArt));
            Assert.That(nix.Portrait, Is.Not.SameAs(ilya.Portrait));
        }

        // Phase Dash is skill 1, so it raises AbilityController.Used and the drawing plays the Cast clip: the set's Cast is
        // the dash's lunge, and it plays at least as long as the dash's travel. No optional Dash motion is drawn (that is
        // the Shield Rush's, a skill 2 or 3), and the set stays valid without it.
        [Test]
        public void TheDashIsTheCastClipAndOutlastsTheTravel()
        {
            RenderedCharacterArtSet set = Set();
            Assert.That(set.Draws(RenderedMotion.Dash), Is.False);
            Assert.That(set.FrameCount(RenderedMotion.Dash), Is.Zero);
            Assert.That(set.Draws(RenderedMotion.Cast), Is.True);
            AbilityDefinition dash = Hero(HeroPath).Ability;
            Assert.That(dash.CreateRuntime().Kind, Is.EqualTo(AbilityKind.Dash), "Phase Dash in skill 1's slot");
            RenderedClipTiming cast = set.Timings()[(int)RenderedMotion.Cast];
            Assert.That(cast.Loops, Is.False);
            Assert.That(cast.Seconds, Is.GreaterThanOrEqualTo(dash.Duration), "The lunge spans the 0.2 s of travel.");
            Assert.That(cast.Seconds, Is.LessThanOrEqualTo(dash.Duration + 0.1f), "And settles soon after it.");
        }

        // The packer's names: riftblade_<clip>_<facing>_<frame>, as frames.json lists them.
        private static string Clip(RenderedMotion motion) => motion switch
        {
            RenderedMotion.WalkStrike => "walk-strike",
            _ => motion.ToString().ToLowerInvariant()
        };

        private static string Facing(RenderedFacing facing) => facing switch
        {
            RenderedFacing.SouthEast => "south-east",
            RenderedFacing.NorthEast => "north-east",
            RenderedFacing.NorthWest => "north-west",
            RenderedFacing.SouthWest => "south-west",
            _ => facing.ToString().ToLowerInvariant()
        };
    }
}
