using System.Collections;
using System.IO;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // Stills of a new floor's gate boss in the scene at the phone's view, for review: copied into the PlayMode tests by
    // Run-NewFloorBossProof.ps1 for one run (Choirmaster Nine on floor 4, the Starved Astronomer on floor 5).
    public sealed class NewFloorBossCapture
    {
        private const string Root = "TestResults/new-floor-boss/";

        [UnitySetUp]
        public IEnumerator Begin()
        {
            TestProfile.Begin();
            Time.timeScale = 1;
            Time.captureDeltaTime = 1f / 60f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1;
            RunStartRequest.Clear();
            var old = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Boss capture cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);
            TestProfile.End();
        }

        [UnityTest, Timeout(900000)] public IEnumerator Nine() { yield return Shoot(4, "nine"); }
        [UnityTest, Timeout(900000)] public IEnumerator Astronomer() { yield return Shoot(5, "astronomer"); }

        private static IEnumerator Shoot(int floor, string name)
        {
            Directory.CreateDirectory(Root);
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.FloorsFourFivePath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            File.WriteAllText(DevelopmentStart.RunSeedPath, FoundryRunDriver.Seed);
            File.WriteAllText(DevelopmentStart.FloorsFourFivePath, "on");
            RunStartRequest.Set(floor);
            yield return SceneManager.LoadSceneAsync(FoundryRunDriver.ScenePath);
            yield return null;
            FoundryRunDriver.HoldHero();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsDescending && encounter.AliveEnemyCount > 0, 30f);
            float deadline = Time.realtimeSinceStartup + 180f;
            while (encounter.GateBoss == null && !setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                FoundryRunDriver.Keep(setup, hero);
                if (encounter.IsRoomSiteOpen)
                    FoundryRunDriver.Place(hero, encounter.RoomSiteFloorX, encounter.RoomSiteFloorY);
                else if (encounter.IsHoldingForGate)
                    encounter.SkipFloorClock(encounter.GateOpensIn + .25f);
                else if (!encounter.IsInSwarmRoom)
                    PackTestUtility.KillWave(encounter);
                yield return null;
            }
            Health boss = encounter.GateBoss;
            Assert.That(boss, Is.Not.Null);
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            WardenSlamService warden = setup.Warden;
            yield return Follow(setup, hero, encounter, boss, -2.6f, -2.6f, () => false, 90);
            Capture(name + "-1-walk");
            yield return Follow(setup, hero, encounter, boss, 0f, -3f, () => warden.IsMarked, 1200);
            yield return Follow(setup, hero, encounter, boss, 0f, -3f, () => false, 25);
            Capture(name + "-2-windup");
            yield return Follow(setup, hero, encounter, boss, -1f, 2.6f, () => false, 120);
            Capture(name + "-3-rear");
            boss.ApplyDamage(new DamageContext(boss.Current - boss.Maximum * .45f));
            yield return Follow(setup, hero, encounter, boss, 0f, -2.8f, () => false, 120);
            Capture(name + "-4-phase-two");
            yield return Follow(setup, hero, encounter, boss, -1f, -1f, () => warden.IsMarked, 1200);
            yield return Follow(setup, hero, encounter, boss, 0f, -2.8f, () => false, 25);
            Capture(name + "-5-phase-two-windup");
            boss.ApplyDamage(new DamageContext(boss.Maximum * 10f));
            for (int i = 0; i < 100; i++)
            {
                if (i == 6) Capture(name + "-6-fall-struck");
                if (i == 24) Capture(name + "-7-fall-knee");
                if (i == 40) Capture(name + "-8-fall-topple");
                if (i == 60) Capture(name + "-9-fall-down");
                yield return null;
            }
        }

        // Frames with the hero healed and held at an offset from where the boss stood as they began.
        private static IEnumerator Follow(CombatSetup setup, Health hero, EncounterController encounter, Health boss, float dx, float dy,
            System.Func<bool> until, int frames)
        {
            encounter.TryFloorPositionOf(boss, out float x, out float y);
            for (int i = 0; i < frames && !until() && !setup.Run.HasEnded; i++)
            {
                FoundryRunDriver.Place(hero, x + dx, y + dy);
                FoundryRunDriver.Keep(setup, hero);
                yield return null;
            }
        }

        private static void Capture(string name)
        {
            const int width = 1080, height = 2340;
            Camera c = Camera.main;
            c.aspect = (float)width / height;
            // The phone's zoom: the test runner's own window would frame it closer. The band is the HUD's free rows, about.
            c.GetComponent<ArenaCameraFollow>().Frame(width, height, 560f, 2020f);
            Object.FindFirstObjectByType<ArenaView>().Backdrop.FrameCavern();
            var rt = RenderTexture.GetTemporary(width, height, 24);
            var previous = RenderTexture.active;
            c.targetTexture = rt;
            c.Render();
            RenderTexture.active = rt;
            var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            // No ImageConversion in the PlayMode tests: a raw dump, bottom row first, which the script converts.
            File.WriteAllBytes(Root + name + ".rgb", pixels.GetRawTextureData());
            Object.DestroyImmediate(pixels);
            c.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
