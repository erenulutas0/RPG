using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cryptforge.Tests
{
    // Sable Quill's imported sprites (docs/68 "Beaconkeeper", 2026-12-06; rendered by
    // Tools/ArtReview/BuildBlenderBeaconkeeper.py, packed by PackBeaconkeeperSprites.py), as RiftbladeArtSetTests pins
    // Nix's: the set is complete in all eight facings - the west three rendered, not mirrored - every frame is cut from the
    // Beaconkeeper atlases at 100 pixels a unit with its pivot on the floor under the feet, the atlases import as the
    // family's do (bilinear, no mipmaps, not readable, ASTC 4x4 on Android) inside the measured memory, and the strike - the
    // Forge Bow's draw and loose - fills exactly the time the drawing gives a strike at the bow's 1.2 s rhythm. No hero
    // wears the set yet: wiring it (the HeroDefinition, its portrait - the south idle, beaconkeeper_idle_south_0) is a
    // later step, which adds its own assertions.
    public sealed class BeaconkeeperArtSetTests
    {
        private const string Folder = "Assets/_Project/Art/Characters/Beaconkeeper";
        private const string SetPath = Folder + "/BeaconkeeperArtSet.asset";
        private const string ForgeBowPath = "Assets/_Project/Data/Weapons/Weapon_ForgeBow.asset";
        // 2026-12-06: one 1984x2048 page, 4,063,232 texels as ASTC 4x4 (8 bits a texel; 3.88 MB) for the eight facings -
        // Nix's 2.80 MB and 38 % more, under Ilya's 4.20 MB: the frames are as wide as Nix's but about 38 % taller, the
        // lantern's ring at 1.43 units and the bow's tip above it (docs/68 "Atlas budget"). A little headroom, so a repack
        // that grows is noticed.
        // 2026-12-22: skills 2 and 3 add 96 frames on a page of their own, 888x1880: 5,732,672 texels in all, 5.47 MB.
        private const long BudgetBytes = 5_950_000L;
        // The most texels a standing frame's lowest pixels lie under the floor pivot: the near boot and its outline in a
        // stride toward the camera (14 measured).
        private const float FeetBelowPivot = 18f;
        // Skills 2 and 3 (2026-12-22): the front boot of the Piercing Volley's lunge (21 measured).
        private const float SkillBelowPivot = 24f;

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
            Assert.That(set.StrideLength, Is.EqualTo(1.35f).Within(1e-5f), "The render's stride (BuildBlenderBeaconkeeper.STRIDE).");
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
                        Assert.That(sprite.name, Is.EqualTo($"beaconkeeper_{Clip(clip.Key)}_{Facing((RenderedFacing)f)}_{k}"),
                            "The packer's frame for that motion, facing and step.");
                    }
            }
            Assert.That(seen.Count, Is.EqualTo(432), "54 frames in each of the eight facings: the family's 42 and the two skill casts' 12.");
            RenderedClipTiming[] timings = set.Timings();
            Assert.That(timings[(int)RenderedMotion.Idle].Loops, Is.True);
            Assert.That(timings[(int)RenderedMotion.Walk].Loops, Is.True);
            Assert.That(timings[(int)RenderedMotion.Death].Loops, Is.False, "Death holds its last frame.");
            foreach (RenderedMotion timed in new[] { RenderedMotion.Idle, RenderedMotion.Strike, RenderedMotion.Cast,
                         RenderedMotion.Hit, RenderedMotion.Death, RenderedMotion.Skill2, RenderedMotion.Skill3 })
                Assert.That(timings[(int)timed].FramesPerSecond, Is.GreaterThan(0f), timed.ToString());
            Assert.That(set.Draws(RenderedMotion.Dash), Is.False, "No optional Dash motion, as Ilya's and Nix's.");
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
                        Assert.That(AssetDatabase.GetAssetPath(sprite.texture), Does.StartWith(Folder + "/CHR_Beaconkeeper_"), at);
                        Assert.That(sprite.pixelsPerUnit, Is.EqualTo(100f), at);
                        Assert.That(sprite.packed, Is.False, at);
                        Rect rect = sprite.rect;
                        Assert.That(sprite.pivot.x, Is.InRange(0f, rect.width), at);
                        Assert.That(sprite.pivot.y, Is.InRange(0f, rect.height * 0.5f), at);
                        // Standing, in every facing the feet stand on the pivot: only the near boot, its outline and the
                        // bow's lower tip reach below it, so the west frames register with the east ones on one floor point.
                        if (clip.Key != RenderedMotion.Death)
                            Assert.That(sprite.pivot.y, Is.InRange(0.5f, IsSkill(clip.Key) ? SkillBelowPivot : FeetBelowPivot), at);
                        // Taller than Nix with the bow (its tip about 1.52 units up standing, 2.25 raised in the cast; the
                        // frames 2.32 units at most and 0.93 wide; the Scatter Shot's bow laid flat 1.53): nothing is huge.
                        Assert.That(rect.height / sprite.pixelsPerUnit, Is.InRange(0.5f, 2.4f), at);
                        Assert.That(rect.width / sprite.pixelsPerUnit, Is.LessThanOrEqualTo(IsSkill(clip.Key) ? 1.6f : 1.0f), at);
                    }
        }

        [Test]
        public void TheAtlasesImportLikeTheFamilysInsideTheBudget()
        {
            long bytes = 0;
            string[] guids = AssetDatabase.FindAssets("CHR_Beaconkeeper_ t:Texture2D", new[] { Folder });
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
            Assert.That(bytes, Is.LessThanOrEqualTo(BudgetBytes), "Sable's frames as ASTC 4x4.");
        }

        // The Forge Bow shoots every 1.2 s; the drawing plays a strike over RenderedCharacterFrames.StrikeSeconds of the
        // interval (0.25 s), so the clip's five frames - full draw, loose, follow-through, lowering, settle - fill it at
        // 20 a second and none is skipped or held. The cast (the bow raised skyward) plays once and briefly.
        [Test]
        public void TheShotFillsTheForgeBowsStrike()
        {
            RenderedClipTiming[] timings = Set().Timings();
            var bow = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(ForgeBowPath);
            Assert.That(bow, Is.Not.Null, ForgeBowPath);
            RenderedClipTiming strike = timings[(int)RenderedMotion.Strike];
            Assert.That(strike.Loops, Is.False);
            Assert.That(strike.Seconds, Is.EqualTo(RenderedCharacterFrames.StrikeSeconds(bow.Interval)).Within(1e-4f));
            RenderedClipTiming cast = timings[(int)RenderedMotion.Cast];
            Assert.That(cast.Loops, Is.False);
            Assert.That(cast.Seconds, Is.InRange(0.25f, 0.5f), "As the family's casts (Ilya's and the Vanguard's 0.36 s).");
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

        // The packer's names: beaconkeeper_<clip>_<facing>_<frame>, as frames.json lists them.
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
