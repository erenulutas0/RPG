using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // Nix Vane drawn from its own pre-rendered set (docs/46 "Nix's art", 2026-12-06; Tools/ArtReview/
    // BuildBlenderRiftblade.py) in the real scene, as CinderArcanistAnimationTests follows Ilya's: development/nix.txt puts
    // the Riftblade on the roster and hero.txt plays it, its HeroDefinition carries RiftbladeArtSet, and HeroLookView hands
    // the hero to RenderedCharacterAnimator - untinted (the placeholder of Ilya's set tinted silver is gone) and with
    // nothing of the loadout drawn: the daggers are in the render. Presentation only.
    //
    // As Ilya's tests do, the walks move the hero's transform a known floor distance each frame with HeroMovementInput
    // switched off; Phase Dash's test switches it back on, since the walk step carries the dash.
    public sealed class RiftbladeAnimationTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";
        private const string RiftbladeId = "hero_riftblade";
        // Floor units a second: the foundry's walking pace (HeroMovementInput, 2.5 x FoundryPace).
        private const float Speed = 3.5f;
        private RenderedCharacterAnimator _drawn;
        private HeroLookView _look;
        private AttackController _attack;
        private Health _hero;
        private Health _target;

        private IEnumerator Load()
        {
            TestProfile.Begin();
            File.WriteAllText(DevelopmentStart.RiftbladePath, "on");
            File.WriteAllText(DevelopmentStart.HeroPath, RiftbladeId);
            Time.timeScale = 1;
            Time.captureDeltaTime = 1f / 60;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            foreach (var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None)) attack.enabled = false;
            _look = Object.FindFirstObjectByType<HeroLookView>();
            _look.GetComponent<HeroMovementInput>().enabled = false;
            _drawn = _look.GetComponent<RenderedCharacterAnimator>();
            _attack = _look.GetComponent<AttackController>();
            _hero = _look.GetComponent<Health>();
            _target = new GameObject("Riftblade animation target").AddComponent<Health>();
            _target.Initialize(100000);
            _target.transform.position = _look.transform.position + Vector3.right * .3f;
            _look.GetComponent<Targeting>().SetCandidates(new[] { _target });
        }

        private IEnumerator Step(Vector2 floorDirection)
        {
            Vector2 step = floorDirection.normalized * (Speed * Time.deltaTime);
            _look.transform.position += new Vector3(step.x, ArenaFloor.WorldY(step.y), 0f);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            var scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Riftblade animation cleanup"));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        [UnityTest]
        public IEnumerator NixIsDrawnFromItsOwnSetUntintedWithNoLoadoutDrawn()
        {
            yield return Load();
            CombatSetup setup = Object.FindFirstObjectByType<CombatSetup>();
            Assert.That(setup.Hero.Id, Is.EqualTo(RiftbladeId));
            Assert.That(_drawn, Is.Not.Null, "Nix's rendered set takes the hero over.");
            Assert.That(_look.enabled, Is.False, "The painted Vanguard look steps aside.");
            Assert.That(_drawn.Art, Is.SameAs(setup.Hero.RenderedArt));
            Assert.That(_drawn.Art.name, Is.EqualTo("RiftbladeArtSet"), "Its own, not Ilya's.");
            Assert.That(_drawn.Art.IsValid && _drawn.Art.DrawsWest, Is.True, "All eight facings rendered.");
            Assert.That(_drawn.Player.WestDrawn, Is.True, "So the player never mirrors.");
            Assert.That(_drawn.Renderer.color, Is.EqualTo(Color.white), "Drawn as rendered: no placeholder tint.");
            Assert.That(_look.Body.sprite, Is.Null, "The body draws nothing; CombatantView keeps its renderer.");
            yield return null;
            Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Idle));
            Assert.That(_drawn.Renderer.sprite, Is.SameAs(_drawn.Art.Frame(RenderedMotion.Idle, _drawn.Facing, _drawn.FrameIndex)));
            Assert.That(_drawn.Renderer.sprite.name, Does.StartWith("riftblade_idle_"));
            Assert.That(_drawn.Renderer.sprite.texture.isReadable, Is.False, "Shared imported pixels.");
            // The daggers are part of the render: nothing under the body draws, the carried Daggers' loadout included.
            foreach (SpriteRenderer part in _look.Body.GetComponentsInChildren<SpriteRenderer>())
                Assert.That(part.enabled && part.sprite != null, Is.False, part.name + " still draws.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator WalkingTurnsTheDrawingToEveryFacingUnmirroredAndStepsThroughTheStride()
        {
            yield return Load();
            var walks = new (Vector2 steer, RenderedFacing facing)[]
            {
                (Vector2.right, RenderedFacing.East), (Vector2.left, RenderedFacing.West), (Vector2.up, RenderedFacing.North),
                (Vector2.down, RenderedFacing.South), (new Vector2(1, 1), RenderedFacing.NorthEast),
                (new Vector2(-1, -1), RenderedFacing.SouthWest), (new Vector2(-1, 1), RenderedFacing.NorthWest),
                (new Vector2(1, -1), RenderedFacing.SouthEast)
            };
            int stride = _drawn.Art.FrameCount(RenderedMotion.Walk);
            foreach (var walk in walks)
            {
                var poses = new HashSet<int>();
                for (int i = 0; i < 40; i++)
                {
                    yield return Step(walk.steer);
                    string at = walk.steer + " frame " + i;
                    Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Walk), at);
                    Assert.That(_drawn.Facing, Is.EqualTo(walk.facing), at);
                    Assert.That(_drawn.Mirrored, Is.False, at);
                    Assert.That(_drawn.Root.localScale.x, Is.EqualTo(1f), at + ": nothing is flipped.");
                    Assert.That(_drawn.Renderer.sprite, Is.SameAs(_drawn.Art.Frame(RenderedMotion.Walk, walk.facing,
                        _drawn.FrameIndex)), at);
                    Assert.That(_drawn.FrameIndex, Is.EqualTo(RenderedCharacterFrames.WalkFrame(_drawn.Player.WalkDistance,
                        _drawn.Art.StrideLength, stride)), at + ": the pose follows the distance walked.");
                    poses.Add(_drawn.FrameIndex);
                }
                // 40 frames at 3.5 units a second are 2.3 units: nearly two of the 1.25-unit strides.
                Assert.That(poses.Count, Is.EqualTo(stride), walk.steer + ": every pose of the stride shows.");
            }
            for (int i = 0; i < 12; i++)
                yield return null;
            Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Idle), "Standing idles.");
            Assert.That(_drawn.Facing, Is.EqualTo(RenderedFacing.SouthEast), "And keeps the facing it last walked in.");
            LogAssert.NoUnexpectedReceived();
        }

        // The Daggers strike every 0.3 s, so the strike plays over 0.195 s of it (RenderedCharacterFrames.StrikeSeconds):
        // shown at the hit, turned to the target, played through, back to the idle before the next.
        [UnityTest]
        public IEnumerator AStandingStrikeShowsAtTheHitFacesTheTargetAndPlaysThrough()
        {
            yield return Load();
            _target.transform.position = _look.transform.position + new Vector3(-.3f, 0f, 0f);
            int strikes = 0;
            RenderedMotion atTheHit = RenderedMotion.Idle;
            _attack.Struck += target => { strikes++; atTheHit = _drawn.Motion; };
            _attack.enabled = true;
            var poses = new HashSet<int>();
            bool idleBetween = false;
            for (int i = 0; i < 90 && strikes < 3; i++)
            {
                yield return null;
                if (_drawn.Motion == RenderedMotion.Strike)
                    poses.Add(_drawn.FrameIndex);
                else if (strikes > 0 && _drawn.Motion == RenderedMotion.Idle)
                    idleBetween = true;
            }
            _attack.enabled = false;
            Assert.That(strikes, Is.GreaterThan(1));
            Assert.That(atTheHit, Is.EqualTo(RenderedMotion.Strike), "The damage has landed: the strike shows at once.");
            Assert.That(poses.Count, Is.GreaterThanOrEqualTo(4), "The cut plays through its frames.");
            Assert.That(idleBetween, Is.True, "The arms are back before the next strike.");
            Assert.That(_drawn.Facing, Is.EqualTo(RenderedFacing.West), "Turned to the target on its left.");
            Assert.That(_drawn.Mirrored, Is.False, "As rendered: the long dagger stays in the right hand.");
            LogAssert.NoUnexpectedReceived();
        }

        // Phase Dash is skill 1: its press raises AbilityController.Used and the drawing plays the Cast clip - the lunge -
        // whole, drawn in the facing of the dash's own travel, then stands.
        [UnityTest, Timeout(60000)]
        public IEnumerator PhaseDashPlaysTheLungeWholeAlongItsTravel()
        {
            yield return Load();
            var movement = _look.GetComponent<HeroMovementInput>();
            movement.enabled = true;
            var ability = _hero.GetComponent<AbilityController>();
            yield return null;
            float x0 = movement.Motion.X, y0 = movement.Motion.Y;
            IFloorMap map = Object.FindFirstObjectByType<ArenaView>().Geometry.Map;
            Vector2 heading = Vector2.zero;
            for (int i = 0; i < 8 && heading == Vector2.zero; i++)
            {
                float angle = (i * 45f + 180f) * Mathf.Deg2Rad;
                var candidate = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float tx = x0 + candidate.x * (PhaseDashRule.Length + .5f), ty = y0 + candidate.y * (PhaseDashRule.Length + .5f);
                if (map == null || map.Segment(x0, y0, tx, ty, HeroMotion.EdgeMargin))
                    heading = candidate;
            }
            Assert.That(heading, Is.Not.EqualTo(Vector2.zero), "an open heading round the hero");
            RenderedFacing expected = RenderedCharacterFrames.FacingOf(RenderedCharacterFrames.Sector(heading.x, heading.y),
                true, out bool mirrored);
            Assert.That(ability.TryUse(1, heading), Is.True);
            Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Cast), "The lunge shows at the press.");
            var poses = new HashSet<int> { _drawn.FrameIndex };
            bool facedTheTravel = false;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
                if (_drawn.Motion != RenderedMotion.Cast)
                    continue;
                poses.Add(_drawn.FrameIndex);
                Assert.That(_drawn.Renderer.sprite, Is.SameAs(_drawn.Art.Frame(RenderedMotion.Cast, _drawn.Facing,
                    _drawn.FrameIndex)), "frame " + i);
                Assert.That(_drawn.Mirrored, Is.False);
                facedTheTravel |= _drawn.Facing == expected;
            }
            Assert.That(mirrored, Is.False);
            Assert.That(facedTheTravel, Is.True, "Drawn in the facing of the dash's travel: " + expected);
            Assert.That(poses.Count, Is.EqualTo(_drawn.Art.FrameCount(RenderedMotion.Cast)), "Every frame of the lunge shows.");
            Assert.That(MomentumRule.Stride(x0, y0, movement.Motion.X, movement.Motion.Y), Is.GreaterThan(2f),
                "The dash carried the hero.");
            Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Idle), "Then it stands.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator AHitFlinchesThenDeathPlaysOnceAndLiesStill()
        {
            yield return Load();
            yield return null;
            _hero.ApplyDamage(new DamageContext(1));
            Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Hit), "A standing hero flinches at the hit.");
            yield return null;
            Assert.That(_drawn.IsFlashing, Is.True, "And flashes while CombatantView does.");
            for (int i = 0; i < 30; i++)
                yield return null;
            Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Idle));
            Assert.That(_drawn.Renderer.color, Is.EqualTo(Color.white), "No tint is left behind by the flash.");

            _hero.ApplyDamage(new DamageContext(100000));
            yield return null;
            Assert.That(_drawn.Root.gameObject.activeInHierarchy, Is.True, "The drawing stays to fall.");
            Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Death));
            int last = -1;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Death));
                Assert.That(_drawn.FrameIndex, Is.GreaterThanOrEqualTo(last), "It only ever falls further.");
                last = _drawn.FrameIndex;
            }
            Assert.That(last, Is.EqualTo(_drawn.Art.FrameCount(RenderedMotion.Death) - 1), "Then it lies still.");
            LogAssert.NoUnexpectedReceived();
        }
    }
}
