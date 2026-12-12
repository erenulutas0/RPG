using System.Collections;
using System.IO;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/72: floors 4 and 5's own enemies in the scene (NewFloorEnemyService, EnemyActView, NewFloorEnemyView), on a deeper
    // start behind floors-4-5.txt. The Bell Thrall leads Clapper Post: rooted and his weapon held through his warning and his
    // ring, which strikes a hero in its band once for BellThrallRule's share and never one beside him. The Husher walks in on
    // the Choir's clock, one at a time, puts out the pillar he stands by - drawn, and read by the great bell - and it is back
    // as he falls. The Void Moth flies: over a wall a walker goes round. The Lens Stalker leads Telescope Post: his spot burns
    // a hero who stays and misses one who steps out, and he leaps away once as the hero reaches him, onto floor that holds him.
    public sealed class NewFloorEnemiesFlowTests
    {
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
            SceneManager.SetActiveScene(SceneManager.CreateScene("New floor enemies cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);
            TestProfile.End();
            Assert.That(ActingEnemy.StandingCount, Is.Zero, "None outlives its scene.");
        }

        private static CombatSetup Setup => FoundryRunDriver.Setup;

        private static IEnumerator Load(int floor)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.FloorsFourFivePath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            File.WriteAllText(DevelopmentStart.RunSeedPath, FoundryRunDriver.Seed);
            File.WriteAllText(DevelopmentStart.FloorsFourFivePath, "on");
            RunStartRequest.Set(floor);
            yield return SceneManager.LoadSceneAsync(FoundryRunDriver.ScenePath);
            yield return null;
            FoundryRunDriver.HoldHero();
            CombatSetup setup = Setup;
            yield return FoundryRunDriver.Until(setup, FoundryRunDriver.Hero,
                () => !setup.Encounters.IsDescending && setup.Encounters.AliveEnemyCount > 0, 30f);
        }

        // The floor driven to its elite post, its leader standing.
        private static IEnumerator ToTheElite(Health hero)
        {
            CombatSetup setup = Setup;
            EncounterController encounter = setup.Encounters;
            float deadline = Time.realtimeSinceStartup + 180f;
            while (encounter.EliteLeader == null && !setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                FoundryRunDriver.Keep(setup, hero);
                if (encounter.IsRoomSiteOpen)
                    FoundryRunDriver.Place(hero, encounter.RoomSiteFloorX, encounter.RoomSiteFloorY);
                else
                    PackTestUtility.KillWave(encounter);
                yield return null;
            }
            Assert.That(encounter.EliteLeader, Is.Not.Null, "The elite walks in.");
        }

        // Frames with the hero healed and held at a point, until done.
        private static IEnumerator Hold(Health hero, System.Func<Vector2> at, System.Func<bool> done, int frames = 1800)
        {
            for (int i = 0; i < frames && !done(); i++)
            {
                Vector2 p = at();
                FoundryRunDriver.Place(hero, p.x, p.y);
                FoundryRunDriver.Keep(Setup, hero);
                yield return null;
            }
            Assert.That(done(), Is.True, "It comes to pass.");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheThrallsRingStrikesTheBandOnceAndSparesWhoStandsBesideHim()
        {
            yield return Load(4);
            Health hero = FoundryRunDriver.Hero;
            yield return ToTheElite(hero);
            CombatSetup setup = Setup;
            EncounterController encounter = setup.Encounters;
            Health body = encounter.EliteLeader;
            Assert.That(encounter.DefinitionOf(body).Id, Is.EqualTo("enemy_bell_thrall"));
            var thrall = body.GetComponent<BellThrall>();
            var weapon = body.GetComponent<AttackController>();
            var act = body.GetComponent<EnemyActView>();
            var view = Object.FindFirstObjectByType<NewFloorEnemyView>();
            int blows = 0;
            float paid = 0f;
            setup.FloorEnemies.RingStruck += (who, pay) =>
            {
                Assert.That(who, Is.SameAs(thrall));
                blows++;
                paid = pay;
            };
            Vector2 Beside(float away)
            {
                encounter.TryFloorPositionOf(body, out float x, out float y);
                return new Vector2(x, y - away);
            }
            // In the band: rooted through the warning, struck once by the ring, for the rule's share.
            yield return Hold(hero, () => Beside(3f), () => thrall.Clock.IsWarning);
            encounter.TryFloorPositionOf(body, out float fromX, out float fromY);
            var band = new Vector2(fromX, fromY - 3f);
            bool shown = false;
            yield return Hold(hero, () => band, () =>
            {
                if (thrall.Clock.IsRooted)
                {
                    Assert.That(weapon.IsHeld, Is.True, "His weapon is held through the act.");
                    encounter.TryFloorPositionOf(body, out float x, out float y);
                    Assert.That(new Vector2(x, y), Is.EqualTo(new Vector2(fromX, fromY)), "Rooted.");
                }
                shown |= view.ShownFront > 0f && act.ShownFrame == 1;
                return thrall.Clock.Rings == 1 && !thrall.Clock.IsRooted;
            });
            Assert.That(shown, Is.True, "The ring and his swing are drawn.");
            Assert.That(blows, Is.EqualTo(1), "One ring, one blow.");
            Assert.That(paid, Is.EqualTo(BellThrallRule.HeroDamage(hero.Maximum, thrall.Clock.Levers.HeroShare)));
            // Beside him: never.
            yield return Hold(hero, () => Beside(1.1f), () => thrall.Clock.Rings == 2 && !thrall.Clock.IsRooted);
            Assert.That(blows, Is.EqualTo(1), "Beside him the ring passes nobody.");
            Assert.That(weapon.IsHeld, Is.False, "Between rings he swings again.");
            // A frame of his act allocates nothing.
            yield return Hold(hero, () => band, () => thrall.Clock.IsWarning);
            view.Refresh(1f / 60f);
            Recorder recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            for (int i = 0; i < 30; i++)
                view.Refresh(1f / 60f);
            recorder.enabled = false;
            recorder.CollectFromAllThreads();
            Assert.That(recorder.sampleBlockCount, Is.Zero, "Drawn without an allocation.");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheHusherPutsOutThePillarHeStandsByUntilHeFalls()
        {
            yield return Load(4);
            Health hero = FoundryRunDriver.Hero;
            CombatSetup setup = Setup;
            EncounterController encounter = setup.Encounters;
            Assert.That(encounter.Husher, Is.Null, "None before his time.");
            BellHall hall = setup.Bell.Hall;
            int near = 0;
            for (int k = 1; k < hall.PillarCount; k++)
                if (Away(hall, k, encounter) < Away(hall, near, encounter))
                    near = k;
            var stand = new Vector2(hall.PillarX(near), hall.PillarY(near) - 3.4f);
            encounter.SkipFloorClock(HusherRule.FirstSeconds);
            yield return Hold(hero, () => stand, () => encounter.Husher != null, 2400);
            Health body = encounter.Husher;
            var husher = body.GetComponent<Husher>();
            yield return Hold(hero, () => stand, () => husher.HushedPillar >= 0, 2400);
            Assert.That(body.GetComponent<AttackController>().IsHeld, Is.True);
            int pillar = husher.HushedPillar;
            yield return Hold(hero, () => stand, () => setup.Bell.HushedPillar == pillar, 1800);
            yield return null;
            Assert.That(Object.FindFirstObjectByType<BellView>().ShownHush, Is.EqualTo(pillar), "The strip is drawn out.");
            Assert.That(encounter.Husher, Is.SameAs(body), "One at a time.");
            body.ApplyDamage(new DamageContext(body.Maximum * 10f));
            Assert.That(encounter.Husher, Is.Null);
            yield return null;
            yield return null;
            Assert.That(setup.FloorEnemies.HushedPillar, Is.EqualTo(-1));
            yield return Hold(hero, () => stand, () => setup.Bell.HushedPillar == -1, 10);
            for (int i = 0; i < 300; i++)
            {
                FoundryRunDriver.Keep(setup, hero);
                Assert.That(encounter.Husher, Is.Null, "The next waits its twenty seconds.");
                yield return null;
            }
        }

        private static float Away(BellHall hall, int pillar, EncounterController encounter) =>
            ArenaFloor.FloorDistanceSquared(encounter.HeroFloorX, encounter.HeroFloorY, hall.PillarX(pillar), hall.PillarY(pillar));

        [UnityTest, Timeout(600000)]
        public IEnumerator TheStalkerBurnsTheSpotAndLeapsAwayOnce()
        {
            yield return Load(5);
            Health hero = FoundryRunDriver.Hero;
            CombatSetup setup = Setup;
            EncounterController encounter = setup.Encounters;
            var moth = Object.FindFirstObjectByType<VoidMothView>();
            Assert.That(moth, Is.Not.Null, "The Observatory's small ones are moths.");
            Assert.That(encounter.DefinitionOf(moth.GetComponent<Health>()).Flies, Is.True);
            yield return ToTheElite(hero);
            Health body = encounter.EliteLeader;
            Assert.That(encounter.DefinitionOf(body).Id, Is.EqualTo("enemy_lens_stalker"));
            var stalker = body.GetComponent<LensStalker>();
            LensStalkerClock clock = stalker.Clock;
            var act = body.GetComponent<EnemyActView>();
            var view = Object.FindFirstObjectByType<NewFloorEnemyView>();
            int burnt = 0, struck = 0;
            setup.FloorEnemies.SpotBurnt += (who, pay) =>
            {
                burnt++;
                if (pay > 0f)
                    struck++;
            };
            var stand = new Vector2(encounter.HeroFloorX, encounter.HeroFloorY);
            bool blazed = false;
            yield return Hold(hero, () => stand, () =>
            {
                blazed |= view.IsSpotShown && act.ShownFrame == 1;
                return burnt == 1;
            });
            Assert.That(struck, Is.EqualTo(1), "A hero who stays burns.");
            Assert.That(blazed, Is.True, "The spot and the blazing lens are drawn.");
            yield return Hold(hero, () => stand, () => clock.IsFocusing);
            Vector2 aside = stand + new Vector2(stand.x > 0f ? -1.6f : 1.6f, 0f);
            yield return Hold(hero, () => aside, () => burnt == 2);
            Assert.That(struck, Is.EqualTo(1), "A hero who steps out does not.");
            // The hero reaches him: he leaps, once, onto floor that holds him.
            Vector2 Reach()
            {
                encounter.TryFloorPositionOf(body, out float x, out float y);
                return new Vector2(x, y - 1.6f);
            }
            Assert.That(clock.HasLeapt, Is.False);
            var at = Reach();
            yield return Hold(hero, () => at, () => clock.Leap == LensStalkerLeap.Air);
            bool lifted = false;
            yield return Hold(hero, () => at, () =>
            {
                lifted |= stalker.Lift > .5f;
                return clock.Leap == LensStalkerLeap.None;
            });
            Assert.That(lifted, Is.True, "Through the air.");
            encounter.TryFloorPositionOf(body, out float landedX, out float landedY);
            Assert.That(Object.FindFirstObjectByType<ArenaView>().OpenMap.Contains(landedX, landedY, HeroMotion.EdgeMargin), Is.True);
            Assert.That(ArenaFloor.FloorDistanceSquared(landedX, landedY, at.x, at.y), Is.GreaterThan(16f), "Away from the hero.");
            at = Reach();
            for (int i = 0; i < 120; i++)
            {
                FoundryRunDriver.Place(hero, at.x, at.y);
                FoundryRunDriver.Keep(setup, hero);
                Assert.That(clock.Leap, Is.EqualTo(LensStalkerLeap.None), "Once.");
                yield return null;
            }
        }
    }
}
