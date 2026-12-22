using System.Collections.Generic;
using Cryptforge.Art;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cryptforge.Tests
{
    // Tess Coil's imported sprites (docs/68 "Voltwright", 2026-12-06; rendered by Tools/ArtReview/BuildBlenderVoltwright.py,
    // packed by PackVoltwrightSprites.py), as RiftbladeArtSetTests pins Nix's: the set is complete in all eight facings -
    // the west three rendered, not mirrored - every frame is cut from the Voltwright atlases at 100 pixels a unit with its
    // pivot on the floor under the feet, the atlases import as Nix's and Ilya's do (bilinear, no mipmaps, not readable,
    // ASTC 4x4 on Android) inside the measured memory, and the frame the portrait will be (the south idle, as the family's)
    // is there. The Cast clip is the Overclock, so the set draws no optional Dash motion. No hero wears the set yet: the
    // HeroDefinition that does is a later step, and its own tests pin the wiring.
    public sealed class VoltwrightArtSetTests
    {
        private const string Folder = "Assets/_Project/Art/Characters/Voltwright";
        private const string SetPath = Folder + "/VoltwrightArtSet.asset";
        // 2026-12-06: one 1728x2048 page, 3,538,944 texels as ASTC 4x4 (8 bits a texel; 3.38 MB) for the eight facings -
        // Nix's is 2.80 MB, Ilya's 4.20 MB: the coil out past the left shoulder, Pip and the hair's puff over the head and
        // the wrench make Tess's frames about 9 texels taller and 7 wider than Nix's. A little headroom, so a repack that
        // grows is noticed (the page is already at the 2048 limit: more would be a second page).
        // 2026-12-22: skills 2 and 3 add 96 frames on a page of their own, 704x1716: 4,747,008 texels in all, 4.53 MB.
        private const long BudgetBytes = 4_950_000L;
        // The most texels a standing frame's lowest pixels lie under the floor pivot: the near boot and its outline, a
        // running foot reaching toward the camera (15 measured).
        private const float FeetBelowPivot = 20f;
        // Skills 2 and 3 (2026-12-22): the Coil Anchor's lightning over the floor toward the camera (43 measured).
        private const float SkillBelowPivot = 46f;

        private static readonly Dictionary<RenderedMotion, int> Frames = new Dictionary<RenderedMotion, int>
        {
            { RenderedMotion.Idle, 8 }, { RenderedMotion.Walk, 8 }, { RenderedMotion.WalkStrike, 8 },
            { RenderedMotion.Strike, 5 }, { RenderedMotion.Cast, 5 }, { RenderedMotion.Hit, 3 }, { RenderedMotion.Death, 5 },
            { RenderedMotion.Skill2, 6 }, { RenderedMotion.Skill3, 6 }
        };

        private static RenderedCharacterArtSet Set()
        {
            var set = AssetDatabase.LoadAssetAtPath<RenderedCharacterArtSet>(SetPath);
            Assert.That(set, Is.Not.Null, SetPath);
            return set;
        }

        [Test]
        public void TheSetHasEveryMotionInEveryFacing()
        {
            RenderedCharacterArtSet set = Set();
            Assert.That(set.IsValid, Is.True);
            Assert.That(set.DrawsWest, Is.True, "All eight facings are rendered: nothing is mirrored.");
            Assert.That(set.StrideLength, Is.EqualTo(1.2f).Within(1e-5f), "The render's stride (BuildBlenderVoltwright.STRIDE).");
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
                        Assert.That(sprite.name, Is.EqualTo($"voltwright_{Clip(clip.Key)}_{Facing((RenderedFacing)f)}_{k}"),
                            "The packer's frame for that motion, facing and step.");
                    }
            }
            Assert.That(seen.Count, Is.EqualTo(432), "54 frames in each of the eight facings: the family's 42 and the two skill casts' 12.");
            RenderedClipTiming[] timings = set.Timings();
            Assert.That(timings[(int)RenderedMotion.Idle].Loops, Is.True);
            Assert.That(timings[(int)RenderedMotion.Walk].Loops, Is.True);
            Assert.That(timings[(int)RenderedMotion.WalkStrike].Loops, Is.True);
            Assert.That(timings[(int)RenderedMotion.Strike].Loops, Is.False);
            Assert.That(timings[(int)RenderedMotion.Death].Loops, Is.False, "Death holds its last frame.");
            foreach (RenderedMotion timed in new[] { RenderedMotion.Idle, RenderedMotion.Strike, RenderedMotion.Cast,
                         RenderedMotion.Hit, RenderedMotion.Death, RenderedMotion.Skill2, RenderedMotion.Skill3 })
                Assert.That(timings[(int)timed].FramesPerSecond, Is.GreaterThan(0f), timed.ToString());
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
                        Assert.That(AssetDatabase.GetAssetPath(sprite.texture), Does.StartWith(Folder + "/CHR_Voltwright_"), at);
                        Assert.That(sprite.pixelsPerUnit, Is.EqualTo(100f), at);
                        Assert.That(sprite.packed, Is.False, at);
                        Rect rect = sprite.rect;
                        Assert.That(sprite.pivot.x, Is.InRange(0f, rect.width), at);
                        Assert.That(sprite.pivot.y, Is.InRange(0f, rect.height * 0.5f), at);
                        // Standing, in every facing the feet stand on the pivot: only the near boot, its outline and the
                        // wrench's jaw reach below it, so the west frames register with the east ones on one floor point.
                        // (At least the outline's texel.)
                        if (clip.Key != RenderedMotion.Death)
                            Assert.That(sprite.pivot.y, Is.InRange(0.5f, IsSkill(clip.Key) ? SkillBelowPivot : FeetBelowPivot), at);
                        // About 1.35 units tall standing with the hair's puff and Pip; nothing is huge.
                        Assert.That(rect.height / sprite.pixelsPerUnit, Is.InRange(0.5f, 2.1f), at);
                    }
        }

        // The family's portraits are their south idle frame (Nix's riftblade_idle_south_0, Ilya's, the Vanguard's): the
        // HeroDefinition that wears this set will name voltwright_idle_south_0 on its atlas.
        [Test]
        public void ThePortraitFrameIsTheSouthIdle()
        {
            Sprite portrait = Set().Frame(RenderedMotion.Idle, RenderedFacing.South, 0);
            Assert.That(portrait, Is.Not.Null);
            Assert.That(portrait.name, Is.EqualTo("voltwright_idle_south_0"));
            Assert.That(AssetDatabase.GetAssetPath(portrait.texture), Does.StartWith(Folder + "/CHR_Voltwright_"));
            Assert.That(portrait.rect.height / portrait.pixelsPerUnit, Is.InRange(1.2f, 1.6f),
                "Standing whole, the hair's puff and Pip over the shoulder in the frame.");
        }

        [Test]
        public void TheAtlasesImportLikeNixsInsideTheBudget()
        {
            long bytes = 0;
            string[] guids = AssetDatabase.FindAssets("CHR_Voltwright_ t:Texture2D", new[] { Folder });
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
            Assert.That(bytes, Is.LessThanOrEqualTo(BudgetBytes), "Tess's frames as ASTC 4x4.");
        }

        // The Cast clip is the Overclock (the coil flaring): played once, a little over a third of a second. No optional
        // Dash motion is drawn (that is the Shield Rush's), and the set stays valid without it.
        [Test]
        public void TheCastIsTheOverclockAndTheSetDrawsNoDash()
        {
            RenderedCharacterArtSet set = Set();
            Assert.That(set.Draws(RenderedMotion.Dash), Is.False);
            Assert.That(set.FrameCount(RenderedMotion.Dash), Is.Zero);
            Assert.That(set.Draws(RenderedMotion.Cast), Is.True);
            RenderedClipTiming cast = set.Timings()[(int)RenderedMotion.Cast];
            Assert.That(cast.Loops, Is.False);
            Assert.That(cast.Seconds, Is.InRange(0.3f, 0.45f), "Five frames at 14 a second, Ilya's cast timing.");
        }

        // Skills 2 and 3 (docs/68 "Skill casts", 2026-12-22): each plays once over 0.43 s, and its frames lie on pages of their
        // own: the pages packed before hold what they held.
        [Test]
        public void TheSkillCastsPlayOnceFromTheirOwnPages()
        {
            RenderedCharacterArtSet set = Set();
            Texture2D stance = set.Frame(RenderedMotion.Idle, RenderedFacing.South, 0).texture;
            foreach (RenderedMotion skill in new[] { RenderedMotion.Skill2, RenderedMotion.Skill3 })
            {
                Assert.That(set.Draws(skill), Is.True, skill.ToString());
                RenderedClipTiming timing = set.Timings()[(int)skill];
                Assert.That(timing.Loops, Is.False, skill.ToString());
                Assert.That(timing.Seconds, Is.InRange(0.35f, 0.5f), skill.ToString());
                for (int f = 0; f < RenderedCharacterFrames.FacingCount; f++)
                    for (int k = 0; k < timing.Frames; k++)
                        Assert.That(set.Frame(skill, (RenderedFacing)f, k).texture, Is.Not.SameAs(stance), $"{skill} {(RenderedFacing)f} {k}");
            }
        }

        private static bool IsSkill(RenderedMotion motion) => motion == RenderedMotion.Skill2 || motion == RenderedMotion.Skill3;

        // The packer's names: voltwright_<clip>_<facing>_<frame>, as frames.json lists them.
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
