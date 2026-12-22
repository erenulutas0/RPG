using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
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
    // Every rendered hero shows each of its three skills with a pose of its own (2026-12-22): slot 1 the set's cast, slots 2
    // and 3 their optional casts, the Vanguard's Shield Rush its dash. Pressed in the real scene with development/skills.txt,
    // every frame of the clip shows once and the hero stands again; and a throw is drawn toward its line. The encounter and
    // every attack are off, one dummy stands beside the hero. Written without Unity: the lead runs them.
    public sealed class SkillPoseFlowTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay/Gameplay.unity";

        public static readonly string[] HeroIds =
        {
            "hero_vanguard", "hero_cinder_arcanist", "hero_riftblade", BastionRule.HeroId, VoltwrightRule.HeroId, BeaconkeeperRule.HeroId
        };

        private Health _hero;
        private AbilityController _ability;
        private RenderedCharacterAnimator _drawn;
        private Health _target;

        private IEnumerator Load(string heroId)
        {
            TestProfile.Begin();
            string wip = heroId == "hero_riftblade" ? DevelopmentStart.RiftbladePath
                : heroId == BastionRule.HeroId ? DevelopmentStart.BastionPath
                : heroId == VoltwrightRule.HeroId ? DevelopmentStart.VoltwrightPath
                : heroId == BeaconkeeperRule.HeroId ? DevelopmentStart.BeaconkeeperPath : null;
            if (wip != null)
                File.WriteAllText(wip, "on");
            File.WriteAllText(DevelopmentStart.HeroPath, heroId);
            File.WriteAllText(DevelopmentStart.SkillsPath, "3");
            LogAssert.Expect(LogType.Log, new Regex(@"^\[Skills\] the run carries"));
            Time.timeScale = 1;
            Time.captureDeltaTime = 1f / 60;
            yield return SceneManager.LoadSceneAsync(ScenePath);
            yield return null;
            Object.FindFirstObjectByType<EncounterController>().enabled = false;
            foreach (AttackController attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))
                attack.enabled = false;
            _hero = Object.FindFirstObjectByType<HeroLookView>().GetComponent<Health>();
            _ability = _hero.GetComponent<AbilityController>();
            _drawn = _hero.GetComponent<RenderedCharacterAnimator>();
            _target = new GameObject("Skill pose target").AddComponent<Health>();
            _target.Initialize(100000);
            _target.transform.position = _hero.transform.position + Vector3.right * 1.5f;
            _hero.GetComponent<Targeting>().SetCandidates(new[] { _target });
        }

        [UnityTearDown]
        public IEnumerator Unload()
        {
            Time.timeScale = 1;
            Time.captureDeltaTime = 0;
            RunStartRequest.Clear();
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Skill pose cleanup " + System.Guid.NewGuid().ToString("N")));
            yield return SceneManager.UnloadSceneAsync(scene);
            TestProfile.End();
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator EverySkillShowsItsOwnPoseWholeThenTheHeroStands([ValueSource(nameof(HeroIds))] string heroId)
        {
            yield return Load(heroId);
            var shown = new HashSet<RenderedMotion>();
            for (int slot = 1; slot <= 3; slot++)
            {
                AbilityRuntime skill = _ability.SkillAt(slot);
                Assert.That(skill, Is.Not.Null, "skill " + slot);
                RenderedMotion pose = skill.Kind == AbilityKind.Rush ? RenderedMotion.Dash : RenderedCharacterFrames.CastOf(slot);
                Assert.That(_drawn.Art.Draws(pose), Is.True, heroId + " draws " + pose);
                Assert.That(_ability.TryUse(slot, Vector2.right), Is.True, "skill " + slot + " is ready");
                Assert.That(_drawn.Motion, Is.EqualTo(pose), "skill " + slot + " at the press");
                Assert.That(shown.Add(pose), Is.True, "no two skills share a pose");
                var frames = new HashSet<int> { _drawn.FrameIndex };
                int waited = 0;
                while (_drawn.Motion == pose && waited++ < 90)
                {
                    frames.Add(_drawn.FrameIndex);
                    Assert.That(_drawn.Renderer.sprite, Is.SameAs(_drawn.Art.Frame(pose, _drawn.Facing, _drawn.FrameIndex)));
                    yield return null;
                }
                Assert.That(frames.Count, Is.EqualTo(_drawn.Art.FrameCount(pose)), "every frame of skill " + slot);
                // A dash or a leap (the Rush, the Phase Dash) may still carry the hero for a moment.
                for (int i = 0; i < 45; i++)
                    yield return null;
                Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Idle), "standing again after skill " + slot);
            }
        }

        // Halo Cast and Piercing Volley: the body throws the way the line goes, though the hero looked the other way.
        [UnityTest, Timeout(90000)]
        public IEnumerator AThrowIsDrawnTowardItsLine()
        {
            yield return Load(BastionRule.HeroId);
            _drawn.Player.FaceToward(1f, 0f);
            Assert.That(_ability.TryUse(3, Vector2.left), Is.True);
            Assert.That(_drawn.Motion, Is.EqualTo(RenderedMotion.Skill3));
            Assert.That(_drawn.Facing, Is.EqualTo(RenderedFacing.West));
            yield return null;
            Assert.That(_drawn.Facing, Is.EqualTo(RenderedFacing.West));
        }
    }
}
