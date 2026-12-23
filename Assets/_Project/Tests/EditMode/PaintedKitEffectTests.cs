using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cryptforge.Tests
{
    // docs/70's shared weapons and docs/69's kits painted (Tools/ArtReview/build_shared_weapon_vfx.py): the scene's skill set
    // carries every strip SharedWeaponsView and HeroKitView draw, all on one sheet that imports as the other skill sheets do,
    // dense enough for the size each is shown at; and every ring's bright edge stands at the unit, so at the rule's radius once
    // the view has grown it, with the dark rim outside. Read back from the sheet as painted (the import is compressed).
    public sealed class PaintedKitEffectTests
    {
        private const string SetPath = "Assets/_Project/Art/Effects/Skills/SkillEffectArtSet.asset";
        // The painted actors' density: texels a world unit at the size shown.
        private const float Density = 128f;

        private SkillEffectArtSet _set;
        private Texture2D _painted;

        [OneTimeSetUp]
        public void Load()
        {
            _set = AssetDatabase.LoadAssetAtPath<SkillEffectArtSet>(SetPath);
            Assert.That(_set, Is.Not.Null, SetPath);
            _painted = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.That(_painted.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(_set.Anvil.Sheet))), Is.True);
        }

        [OneTimeTearDown]
        public void Unload() => Object.DestroyImmediate(_painted);

        // Each ring, whether its cell is a right half, and the largest radius a rule or a view gives it unwidened.
        private (string Name, SkillEffectArtSet.Strip Strip, bool Half, float Radius)[] Rings() => new[]
        {
            ("the Anvil's", _set.SteelRing, true, GravityAnvilRule.Radius),
            ("the mines' and Groundbreak's", _set.MoltenRing, true, Mathf.Max(EmberMineRule.BlastRadius, BastionRule.GroundbreakReach)),
            ("the flare's", _set.EmberRing, true, BastionRule.MoltenGuardReach),
            ("the coil's", _set.CyanRing, true, VoltwrightRule.CoilAnchorReach),
            ("Scatter Shot's", _set.OchreRing, true, BeaconkeeperRule.ScatterReach),
            ("the halo's", _set.HaloRing, false, HeroKitView.HeroRingRadius),
            ("Molten Guard's", _set.GuardRing, false, HeroKitView.GuardRingRadius),
            ("Overclock's", _set.OverclockRing, false, HeroKitView.HeroRingRadius + .12f),
            ("the beacon mark's", _set.MarkRing, false, HeroKitView.MarkRingRadius + .06f)
        };

        private (string Name, SkillEffectArtSet.Strip Strip)[] Others() => new[]
        {
            ("anvil", _set.Anvil), ("mine", _set.Mine), ("daze", _set.Daze), ("kindle", _set.Kindle), ("lance", _set.Lance),
            ("long bolt", _set.BoltLong), ("short bolt", _set.BoltShort), ("halo wake", _set.HaloWake), ("volley", _set.Volley)
        };

        [Test]
        public void TheSetCarriesEverySpriteOnOneSheetThatImportsAsTheOthersDo()
        {
            Assert.That(_set.IsValid && _set.HasBleed, Is.True, "The rest of the set is as it was.");
            Assert.That(_set.HasSharedWeapons, Is.True, "SharedWeaponsView's.");
            Assert.That(_set.HasHeroKits, Is.True, "HeroKitView's.");
            Texture2D sheet = _set.Anvil.Sheet;
            var taken = new List<RectInt>();
            foreach (var (name, strip) in Rings().Select(r => (r.Name, r.Strip)).Concat(Others()))
            {
                Assert.That(strip.Sheet, Is.SameAs(sheet), $"{name}: one sheet, so they batch.");
                Assert.That((strip.SheetWidth, strip.SheetHeight), Is.EqualTo((sheet.width, sheet.height)), $"{name}: imported as painted.");
                foreach (SkillEffectArtSet.Cell cell in strip.Frames)
                {
                    var rect = new RectInt(cell.X, cell.Y, cell.Width, cell.Height);
                    foreach (RectInt other in taken)
                        Assert.That(rect.Overlaps(other), Is.False, $"{name}: {rect} overlaps {other}.");
                    taken.Add(rect);
                }
            }
            Assert.That(Mathf.Max(sheet.width, sheet.height), Is.LessThanOrEqualTo(1024));
            Assert.That((_set.Mine.Length, _set.Daze.Length, _set.Kindle.Length), Is.EqualTo((5, 4, 4)),
                "The mine arming and its four glows; a loop of stars; a loop of flame.");
            string path = AssetDatabase.GetAssetPath(sheet);
            Assert.That(ImportSettings(path), Is.EqualTo(ImportSettings(AssetDatabase.GetAssetPath(_set.VentColumn.Sheet))),
                $"{path}: bilinear, no mipmaps, ASTC 4x4 on the phone.");
        }

        [Test]
        public void EachIsPaintedAtTheActorsDensity()
        {
            foreach (var (name, strip, _, radius) in Rings())
                Assert.That(strip.TexelsPerUnit / radius, Is.GreaterThanOrEqualTo(Density - .01f), $"{name} ring at {radius} units");
            foreach (var (name, strip) in Others())
                Assert.That(strip.TexelsPerUnit, Is.GreaterThanOrEqualTo(Density), name);
        }

        // Along rays round each ring: the outermost bright texel ends at the unit, and what stands outside it is the dark rim
        // (the halo's teeth, Overclock's sparks), never a second bright line.
        [Test]
        public void EachRingsBrightEdgeStandsAtItsRadius()
        {
            foreach (var (name, strip, half, radius) in Rings())
            {
                Assert.That(strip.Pivot.x, Is.EqualTo(half ? 0f : .5f).Within(1e-4f), $"{name}: pinned on its middle.");
                Assert.That(strip.Pivot.y, Is.EqualTo(.5f).Within(1e-4f), $"{name}: pinned on its middle.");
                foreach (float degrees in new[] { -88f, -60f, -25f, 2f, 30f, 62f, 87f })
                {
                    float edge = BrightEdge(strip, degrees * Mathf.Deg2Rad);
                    // Within a texel or two of the sheet: under .02 of the radius.
                    Assert.That(edge, Is.EqualTo(1f).Within(.025f), $"{name} ring at {degrees} degrees: {edge * radius} of {radius} units.");
                }
                if (half)
                    // The seam: the ring runs on past the half's middle line, so filtering there finds its own paint.
                    foreach (float side in new[] { -1f, 1f })
                    {
                        SkillEffectArtSet.Cell cell = strip.Frames[0];
                        int y = Mathf.FloorToInt(cell.Y + strip.Pivot.y * cell.Height + side * .985f * ArenaFloor.DepthScale * strip.TexelsPerUnit);
                        Assert.That(Bright(_painted.GetPixel(cell.X, y)) && Bright(_painted.GetPixel(cell.X - 1, y)), Is.True,
                            $"{name}: its halves meet.");
                    }
            }
        }

        // docs/52 section 2.1 rule 3: the telegraphs' red-orange (#FF5A3C, hue 9) is theirs alone.
        [Test]
        public void NothingIsPaintedInTheTelegraphsRedOrange()
        {
            foreach (Color32 texel in _painted.GetPixels32())
            {
                if (texel.a <= 32)
                    continue;
                Color.RGBToHSV(texel, out float hue, out float saturation, out float value);
                Assert.That(saturation >= .5f && value >= .6f && (hue * 360f < 18f || hue * 360f >= 340f), Is.False, texel.ToString());
            }
        }

        // Dull while it arms, then every drawing hotter than the one before: the player reads a live mine by its vent.
        [Test]
        public void AMineGlowsOnlyOnceArmed()
        {
            int last = -1;
            for (int i = 0; i < _set.Mine.Length; i++)
            {
                SkillEffectArtSet.Cell cell = _set.Mine.Frames[i];
                float heat = 0f;
                foreach (Color texel in _painted.GetPixels(cell.X, cell.Y, cell.Width, cell.Height))
                    if (texel.a > .5f)
                        heat += Mathf.Max(0f, texel.r - .7f);
                Assert.That(heat, Is.GreaterThan(last), $"drawing {i}");
                if (i == 1)
                    Assert.That(heat, Is.GreaterThan(last * 4f), "armed stands far from arming");
                last = Mathf.CeilToInt(heat);
            }
        }

        private float BrightEdge(SkillEffectArtSet.Strip ring, float angle)
        {
            SkillEffectArtSet.Cell cell = ring.Frames[0];
            float cx = cell.X + ring.Pivot.x * cell.Width, cy = cell.Y + ring.Pivot.y * cell.Height;
            for (float r = 1.2f; r > 0f; r -= .001f)
            {
                int x = Mathf.FloorToInt(cx + Mathf.Cos(angle) * r * ring.TexelsPerUnit);
                int y = Mathf.FloorToInt(cy + Mathf.Sin(angle) * r * ring.TexelsPerUnit * ArenaFloor.DepthScale);
                if (x >= cell.X && y >= cell.Y && x < cell.X + cell.Width && y < cell.Y + cell.Height && Bright(_painted.GetPixel(x, y)))
                    return r;
            }
            return 0f;
        }

        private static bool Bright(Color texel) => texel.a > .5f && texel.grayscale > .78f;

        // A sheet's .meta without the lines that are its own: its GUID, its sprite's and its density.
        private static string[] ImportSettings(string path) =>
            File.ReadAllLines(path + ".meta").Where(line => !line.Trim().StartsWith("guid:") && !line.Trim().StartsWith("spriteID:") &&
                !line.Trim().StartsWith("spritePixelsToUnits:")).ToArray();
    }
}
