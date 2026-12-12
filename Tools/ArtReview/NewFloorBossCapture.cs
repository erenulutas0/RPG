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
    // Run-NewFloorBossProof.ps1 for one run (Choirmaster Nine on floor 4, the Starved Astronomer on floor 5); and of the two
    // floors themselves (ChoirHall, ObservatoryHall): the whole hall from above, then the phone's view at a few places.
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

        [UnityTest, Timeout(900000)] public IEnumerator ChoirHall()
        {
            yield return Tour(4, "choir", new[] { (0f, 11f), (0f, 22f), (12f, 22f), (-19f, 30f), (-17f, 47f), (0f, 51f), (-11f, 18f), (12f, 27.6f) });
        }

        [UnityTest, Timeout(900000)] public IEnumerator ObservatoryHall()
        {
            yield return Tour(5, "observatory", new[] { (0f, 10f), (0f, 17f), (-14f, 25f), (9f, 30f), (0f, 40f), (16f, 42f), (-18f, 46.6f), (9f, 34.5f) });
        }

        // docs/72: the floors' own enemies - the crowd, the Husher's hush, then the elite post's Thrall or Stalker in his acts.
        [UnityTest, Timeout(900000)] public IEnumerator ChoirEnemies() { yield return Enemies(4, "choir-enemies"); }
        [UnityTest, Timeout(900000)] public IEnumerator ObservatoryEnemies() { yield return Enemies(5, "observatory-enemies"); }

        private static IEnumerator Enemies(int floor, string name)
        {
            yield return Begin(floor);
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsDescending && encounter.AliveEnemyCount > 0, 30f);
            encounter.SkipFloorClock(32f);
            float x = encounter.HeroFloorX, y = encounter.HeroFloorY;
            if (setup.Bell != null && setup.Bell.Hall != null)
            {
                BellHall hall = setup.Bell.Hall;
                int near = 0;
                for (int k = 1; k < hall.PillarCount; k++)
                    if (ArenaFloor.FloorDistanceSquared(x, y, hall.PillarX(k), hall.PillarY(k)) < ArenaFloor.FloorDistanceSquared(x, y, hall.PillarX(near), hall.PillarY(near)))
                        near = k;
                x = hall.PillarX(near);
                y = hall.PillarY(near) - 3.4f;
            }
            bool rising = false, hushed = false;
            for (int i = 0; i < 2400 && !hushed; i++)
            {
                FoundryRunDriver.Place(hero, x, y);
                FoundryRunDriver.Keep(setup, hero);
                yield return null;
                if (i == 420) Capture(name + "-1-crowd");
                if (floor != 4) { if (i > 700) break; continue; }
                Health body = encounter.Husher;
                var husher = body != null ? body.GetComponent<Husher>() : null;
                if (husher == null) continue;
                if (!rising && husher.Clock.IsRising && husher.Clock.HushProgress > .5f) { rising = true; Capture(name + "-2-hush-rises"); }
                if (husher.HushedPillar >= 0) { hushed = true; }
            }
            if (hushed)
            {
                yield return Stand(setup, hero, x, y, 20);
                Capture(name + "-3-hushed");
            }
            if (floor == 4) Assert.That(hushed, Is.True, "The Husher puts a pillar out.");
            float deadline = Time.realtimeSinceStartup + 180f;
            while (encounter.EliteLeader == null && !setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                FoundryRunDriver.Keep(setup, hero);
                if (encounter.IsRoomSiteOpen)
                    FoundryRunDriver.Place(hero, encounter.RoomSiteFloorX, encounter.RoomSiteFloorY);
                else if (encounter.RoomNumber < 5)
                    PackTestUtility.KillWave(encounter);
                yield return null;
            }
            Health elite = encounter.EliteLeader;
            Assert.That(elite, Is.Not.Null);
            x = encounter.HeroFloorX;
            y = encounter.HeroFloorY;
            if (floor == 4)
            {
                BellThrallClock clock = elite.GetComponent<BellThrall>().Clock;
                yield return Until(setup, hero, x, y, () => clock.IsWarning && clock.WarningProgress > .7f);
                Capture(name + "-4-warning");
                yield return Until(setup, hero, x, y, () => clock.Front > 2.6f);
                Capture(name + "-5-ring");
                yield return Until(setup, hero, x, y, () => clock.Rings >= 2 && clock.Front > 4f);
                Capture(name + "-6-ring-wide");
            }
            else
            {
                LensStalkerClock clock = elite.GetComponent<LensStalker>().Clock;
                yield return Until(setup, hero, x, y, () => clock.IsFocusing && clock.SpotProgress > .25f);
                Capture(name + "-4-focus");
                yield return Until(setup, hero, x, y, () => clock.IsFocusing && clock.SpotProgress > .8f);
                Capture(name + "-5-blaze");
                yield return Until(setup, hero, x, y, () => !clock.IsFocusing);
                encounter.TryFloorPositionOf(elite, out float ex, out float ey);
                x = ex - 1f;
                y = ey - 1.5f;
                yield return Until(setup, hero, x, y, () => clock.Leap == LensStalkerLeap.Crouch);
                Capture(name + "-6-crouch");
                yield return Until(setup, hero, x, y, () => clock.Leap == LensStalkerLeap.Air && clock.LeapProgress > .45f);
                Capture(name + "-7-leap");
                yield return Until(setup, hero, x, y, () => clock.Leap == LensStalkerLeap.None);
                yield return Stand(setup, hero, x, y, 12);
                Capture(name + "-8-landed");
            }
            elite.ApplyDamage(new DamageContext(elite.Maximum * 10f));
            for (int i = 0; i < 24; i++)
            {
                yield return null;
                if (i == 8) Capture(name + "-9-dying");
            }
            Capture(name + "-9-remains");
        }

        private static IEnumerator Stand(CombatSetup setup, Health hero, float x, float y, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                FoundryRunDriver.Place(hero, x, y);
                FoundryRunDriver.Keep(setup, hero);
                yield return null;
            }
        }

        private static IEnumerator Until(CombatSetup setup, Health hero, float x, float y, System.Func<bool> done)
        {
            for (int i = 0; i < 1800 && !done(); i++)
            {
                FoundryRunDriver.Place(hero, x, y);
                FoundryRunDriver.Keep(setup, hero);
                yield return null;
            }
            Assert.That(done(), Is.True, "The act comes.");
        }

        private static IEnumerator Tour(int floor, string name, (float x, float y)[] stops)
        {
            yield return Begin(floor);
            CombatSetup setup = FoundryRunDriver.Setup;
            Health hero = FoundryRunDriver.Hero;
            yield return FoundryRunDriver.Until(setup, hero, () => !setup.Encounters.IsDescending && setup.Encounters.AliveEnemyCount > 0, 30f);
            for (int i = 0; i < stops.Length; i++)
            {
                for (int frame = 0; frame < 75; frame++)
                {
                    FoundryRunDriver.Place(hero, stops[i].x, stops[i].y);
                    FoundryRunDriver.Keep(setup, hero);
                    yield return null;
                }
                Capture(name + "-hall-" + (i + 1));
            }
            Camera c = Camera.main;
            c.GetComponent<ArenaCameraFollow>().enabled = false;
            c.transform.position = new Vector3(0f, 14.5f, c.transform.position.z);
            c.orthographicSize = 33f;
            Render(name + "-hall-whole", 2160, 2340);
        }

        private static IEnumerator Shoot(int floor, string name)
        {
            yield return Begin(floor);
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            yield return Gate(setup, encounter, hero, name);
        }

        private static IEnumerator Begin(int floor)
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
        }

        private static IEnumerator Gate(CombatSetup setup, EncounterController encounter, Health hero, string name)
        {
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
            // The test runs between the frame's Update and its LateUpdate: the views that draw over the look draw now.
            foreach (var act in Object.FindObjectsByType<EnemyActView>(FindObjectsSortMode.None)) act.SendMessage("LateUpdate");
            foreach (var moth in Object.FindObjectsByType<VoidMothView>(FindObjectsSortMode.None)) moth.SendMessage("LateUpdate");
            foreach (var view in Object.FindObjectsByType<NewFloorEnemyView>(FindObjectsSortMode.None)) view.SendMessage("LateUpdate");
            Camera c = Camera.main;
            c.aspect = (float)width / height;
            // The phone's zoom: the test runner's own window would frame it closer. The band is the HUD's free rows, about.
            c.GetComponent<ArenaCameraFollow>().Frame(width, height, 560f, 2020f);
            Object.FindFirstObjectByType<ArenaView>().Backdrop.FrameCavern();
            Render(name, width, height);
        }

        private static void Render(string name, int width, int height)
        {
            Camera c = Camera.main;
            c.aspect = (float)width / height;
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
