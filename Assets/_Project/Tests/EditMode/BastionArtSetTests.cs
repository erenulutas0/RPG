using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cryptforge.Tests
{
    // Orr Bramm's imported sprites (docs/68 "Bastion", 2026-12-06; rendered by Tools/ArtReview/BuildBlenderBastion.py,
    // packed by PackBastionSprites.py), as RiftbladeArtSetTests pins Nix's: the set is complete in all eight facings - the
    // west three rendered, not mirrored - every frame is cut from the Bastion atlases at its own 64 texels a unit with its
    // pivot on the floor under the feet, the atlases import as the family's do (bilinear, no mipmaps, not readable, ASTC
    // 4x4 on Android) inside the measured memory, and the giant stands taller than the Vanguard. The set is not worn by a
    // hero yet: the hero's own tests (its portrait, bastion_idle_south_0, and its skill's Cast clip) come with its wiring.
    public sealed class BastionArtSetTests
    {
        private const string Folder = "Assets/_Project/Art/Characters/Bastion";
        private const string SetPath = Folder + "/BastionArtSet.asset";
        private const string VanguardSetPath = "Assets/_Project/Art/Characters/Vanguard/VanguardRenderedArtSet.asset";
        // The giant renders at 64 texels a world unit (the family's 100 would take 9.45 MB for its frames); its
        // sprites import at 64 pixels a unit, so they draw at the same world size.
        private const float TexelsPerUnit = 64f;
        // 2026-12-06: three pages, 2040x1024, 2028x920 and 868x120, 4,058,880 texels as ASTC 4x4 (8 bits a texel; 3.87 MB),
        // under Ilya's 4.20 MB, 1.4 times Nix's 2.80 for a figure holding 3.4 times Nix's texels at one density (docs/68
        // "Bastion"). 2026-12-22: a fourth page, 1836x644, holds the poses of Molten Guard and Halo Cast: 5,241,264 texels,
        // 5.00 MB. A little headroom, so a repack that grows is noticed.
        private const long BudgetBytes = 5_500_000L;
        // The most texels a standing frame's lowest pixels lie under the floor pivot: the near boot reaching forward in the
        // walk, the bell's front hem and Groundbreak's slam in front of the feet (21 measured).
        private const float FeetBelowPivot = 25f;

        private static readonly Dictionary<RenderedMotion, int> Frames = new Dictionary<RenderedMotion, int>
        {
            { RenderedMotion.Idle, 8 }, { RenderedMotion.Walk, 8 }, { RenderedMotion.WalkStrike, 8 },
            { RenderedMotion.Strike, 5 }, { RenderedMotion.Cast, 5 }, { RenderedMotion.Hit, 3 }, { RenderedMotion.Death, 5 },
            { RenderedMotion.Skill2, 5 }, { RenderedMotion.Skill3, 6 }
        };

        private static RenderedCharacterArtSet Set(string path = SetPath)
        {
            var set = AssetDatabase.LoadAssetAtPath<RenderedCharacterArtSet>(path);
            Assert.That(set, Is.Not.Null, path);
            return set;
        }

        [Test]
        public void TheSetHasEveryMotionInEveryFacing()
        {
            RenderedCharacterArtSet set = Set();
            Assert.That(set.IsValid, Is.True);
            Assert.That(set.DrawsWest, Is.True, "All eight facings are rendered: nothing is mirrored.");
            Assert.That(set.StrideLength, Is.EqualTo(1.35f).Within(1e-5f), "The render's stride (BuildBlenderBastion.STRIDE).");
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
                        Assert.That(sprite.name, Is.EqualTo($"bastion_{Clip(clip.Key)}_{Facing((RenderedFacing)f)}_{k}"),
                            "The packer's frame for that motion, facing and step.");
                    }
            }
            Assert.That(seen.Count, Is.EqualTo(424), "42 frames and the two new poses' 11 in each of the eight facings.");
            Assert.That(set.Draws(RenderedMotion.Dash), Is.False, "No optional Dash motion.");
            RenderedClipTiming[] timings = set.Timings();
            Assert.That(timings[(int)RenderedMotion.Idle].Loops, Is.True);
            Assert.That(timings[(int)RenderedMotion.Walk].Loops, Is.True);
            Assert.That(timings[(int)RenderedMotion.Death].Loops, Is.False, "Death holds its last frame.");
            foreach (RenderedMotion timed in new[] { RenderedMotion.Idle, RenderedMotion.Strike, RenderedMotion.Cast,
                         RenderedMotion.Hit, RenderedMotion.Death })
                Assert.That(timings[(int)timed].FramesPerSecond, Is.GreaterThan(0f), timed.ToString());
            RenderedClipTiming cast = timings[(int)RenderedMotion.Cast];
            Assert.That(cast.Loops, Is.False);
            Assert.That(cast.Seconds, Is.InRange(0.35f, 0.5f), "Molten Guard: the arms shut, held, opened again.");
            RenderedClipTiming slam = timings[(int)RenderedMotion.Skill2];
            Assert.That(slam.Loops, Is.False);
            Assert.That(slam.Seconds, Is.InRange(0.3f, 0.45f), "Groundbreak: the rise, the slam, the shock, the rise again.");
            RenderedClipTiming thrown = timings[(int)RenderedMotion.Skill3];
            Assert.That(thrown.Loops, Is.False);
            Assert.That(thrown.Seconds, Is.InRange(0.35f, 0.5f), "Halo Cast: the throw, the empty hubs, the halo back.");
        }

        // The poses follow the hero's slots (docs/69): skill 1 is Molten Guard (Cast), 2 Groundbreak, 3 Halo Cast.
        [Test]
        public void TheSkillsAreInTheSlotsThePosesWereDrawnFor()
        {
            const string path = "Assets/_Project/Resources/DevelopmentHeroes/Hero_Bastion.asset";
            var hero = AssetDatabase.LoadAssetAtPath<HeroDefinition>(path);
            Assert.That(hero, Is.Not.Null, path);
            Assert.That(hero.RenderedArt, Is.SameAs(Set()));
            Assert.That(hero.Ability.CreateRuntime().Kind, Is.EqualTo(AbilityKind.Guard));
            Assert.That(hero.SkillAt(2).CreateRuntime().Kind, Is.EqualTo(AbilityKind.Groundbreak));
            Assert.That(hero.SkillAt(3).CreateRuntime().Kind, Is.EqualTo(AbilityKind.HaloCast));
        }

        [Test]
        public void EveryFrameIsCutFromTheAtlasesAtItsScaleWithItsFeetOnThePivot()
        {
            RenderedCharacterArtSet set = Set();
            foreach (KeyValuePair<RenderedMotion, int> clip in Frames)
                for (int f = 0; f < RenderedCharacterFrames.FacingCount; f++)
                    for (int k = 0; k < clip.Value; k++)
                    {
                        Sprite sprite = set.Frame(clip.Key, (RenderedFacing)f, k);
                        string at = $"{clip.Key} {(RenderedFacing)f} {k}";
                        Assert.That(AssetDatabase.GetAssetPath(sprite.texture), Does.StartWith(Folder + "/CHR_Bastion_"), at);
                        Assert.That(sprite.pixelsPerUnit, Is.EqualTo(TexelsPerUnit), at);
                        Assert.That(sprite.packed, Is.False, at);
                        Rect rect = sprite.rect;
                        Assert.That(sprite.pivot.x, Is.InRange(0f, rect.width), at);
                        Assert.That(sprite.pivot.y, Is.InRange(0f, rect.height * 0.5f), at);
                        // Standing, in every facing the feet stand on the pivot: only the near boot, its outline and
                        // Groundbreak's slammed bell reach below it, so the west frames register with the east ones.
                        if (clip.Key != RenderedMotion.Death)
                            Assert.That(sprite.pivot.y, Is.InRange(0.5f, FeetBelowPivot), at);
                        // The giant: about 2.1 units tall with its halo standing, never less than a unit even sat down.
                        Assert.That(rect.height / sprite.pixelsPerUnit, Is.InRange(1f, 2.6f), at);
                    }
        }

        // The scale the set was built to (docs/68): standing, the Bastion's top - its halo's teeth - rises at least 1.5
        // times the Vanguard's helm above the floor, and its frame is wider than the Vanguard's body.
        [Test]
        public void TheGiantStandsTallerThanTheVanguard()
        {
            Sprite bastion = Set().Frame(RenderedMotion.Idle, RenderedFacing.South, 0);
            Sprite vanguard = Set(VanguardSetPath).Frame(RenderedMotion.Idle, RenderedFacing.South, 0);
            float bastionTop = (bastion.rect.height - bastion.pivot.y) / bastion.pixelsPerUnit;
            float vanguardTop = (vanguard.rect.height - vanguard.pivot.y) / vanguard.pixelsPerUnit;
            Assert.That(bastionTop, Is.GreaterThan(1.5f * vanguardTop), "The halo's top over the Vanguard's helm.");
            Assert.That(bastionTop, Is.LessThan(2.2f), "Inside its canvas (2.19 units above the floor).");
            Assert.That(bastion.rect.width / bastion.pixelsPerUnit, Is.GreaterThan(1.2f), "Its bell and fists' width.");
        }

        [Test]
        public void TheAtlasesImportLikeTheFamilysInsideTheBudget()
        {
            long bytes = 0;
            string[] guids = AssetDatabase.FindAssets("CHR_Bastion_ t:Texture2D", new[] { Folder });
            Assert.That(guids.Length, Is.GreaterThan(0));
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple), path);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(TexelsPerUnit), path);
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
            Assert.That(bytes, Is.LessThanOrEqualTo(BudgetBytes), "The Bastion's frames as ASTC 4x4.");
        }

        // The packer's names: bastion_<clip>_<facing>_<frame>, as frames.json lists them. Groundbreak shipped as the Cast
        // clip, so its frames keep the name bastion_cast_*; Molten Guard's are bastion_guard_*.
        private static string Clip(RenderedMotion motion) => motion switch
        {
            RenderedMotion.Cast => "guard",
            RenderedMotion.Skill2 => "cast",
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
