using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Analytics;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Core;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/71 M3 (docs/66 M3) behind development/floors-4-5.txt: the new floors placed as floors 4 and 5. A run descends
    // from the Gloam Gardens onto the Choir of Gears (its map, the hero at E, the bell ringing and striking at the Choir's
    // tier), through its gate (Choirmaster Nine out of G, docs/71 N2) onto the Ashen Observatory (the Choir's map dark, the
    // Observatory's shown, the ash running against its 3:00), through its gate (the Starved Astronomer out of G, docs/71 A2)
    // back onto the court for the Final Swarm at floor 6, raised x1.96, which it walks out of; the logs name the floors. A
    // deeper start on floor 4 or 5 begins on its map at its arrival level; the map choice offers five maps; floor 1 plays as
    // shipped over new-floor.txt, open-map.txt and outworks.txt; without the switch nothing changes; a frame on each new
    // floor allocates nothing.
    //
    // As NewFloorsFlowTests: every frame a fixed 1/60 s (Time.captureDeltaTime), the hero held and carried
    // (FoundryRunDriver) or the stick the test's (HeroMovementInput.TestTouches); the floor's clock and the bell's moved on
    // by test hooks (EncounterController.SkipFloorClock, BellService.SkipBell) rather than by real minutes; every offer
    // answered with its first card, so a deeper start's catch-up level-ups are taken as they come.
    public sealed class NewFloorsPlacedFlowTests
    {
        private const float Step = 1f / 60f;
        private const string ChoirId = "floor_choir_of_gears";
        private const string ObservatoryId = "floor_ashen_observatory";
        private const string FinaleId = "floor_final_swarm";

        [UnitySetUp]
        public IEnumerator Begin()
        {
            TestProfile.Begin();
            Time.timeScale = 1;
            Time.captureDeltaTime = Step;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1;
            RunStartRequest.Clear();
            var old = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("New floors placed cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);
            TestProfile.End();
            Assert.That(FoundrySurface.IsOpenMapInPlay, Is.False, "The new floor's map goes with its scene.");
        }

        // The shipped climb on the foundry with floors-4-5.txt holding "on" (placed false: no file), the run's seed pinned,
        // begun on startFloor (a deeper start, RunStartRequest, as the map choice's tap reloads it); rivals writes
        // new-floor.txt, open-map.txt and outworks.txt beside it. Held, the hero's walk and strikes are off and the test
        // carries it (FoundryRunDriver); else the stick is the test's and the hero strikes nothing.
        private static IEnumerator Load(bool placed, int startFloor = 1, bool rivals = false, bool held = false,
            PlayerProfile profile = null, bool mapChoice = false)
        {
            if (profile != null)
                TestProfile.Begin(profile);
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.FloorsFourFivePath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            File.WriteAllText(DevelopmentStart.RunSeedPath, FoundryRunDriver.Seed);
            if (placed)
                File.WriteAllText(DevelopmentStart.FloorsFourFivePath, "on");
            if (rivals)
            {
                File.WriteAllText(DevelopmentStart.NewFloorPath, "choir");
                File.WriteAllText(DevelopmentStart.OpenMapPath, "A");
                File.WriteAllText(DevelopmentStart.OutworksPath, "on");
            }
            if (mapChoice)
                File.Delete(DevelopmentStart.MapChoicePath);
            if (startFloor > 1)
                RunStartRequest.Set(startFloor);
            yield return SceneManager.LoadSceneAsync(FoundryRunDriver.ScenePath);
            yield return null;
            if (mapChoice)
                yield break;
            if (held)
            {
                FoundryRunDriver.HoldHero();
                yield break;
            }
            var movement = Object.FindFirstObjectByType<HeroMovementInput>();
            movement.GetComponent<AttackController>().enabled = false;
            movement.enabled = true;
            movement.ClockOverride = () => Time.time;
            movement.TestTouches = new List<Touch>();
        }

        // One frame: every open offer answered with its first card (never a checkpoint), the hero healed so nothing ends a
        // test but the test.
        private static IEnumerator Frame(CombatSetup setup, HeroMovementInput movement)
        {
            if (movement.TestTouches != null)
                movement.TestTouches.Clear();
            for (int i = 0; i < 12 && setup.Choices.Current != null && setup.Choices.Current.Kind != ChoiceKind.Checkpoint; i++)
                Assert.That(setup.Choices.TrySelect(setup.Choices.Current, 0), Is.True);
            Health hero = movement.GetComponent<Health>();
            if (hero.IsAlive)
                hero.Heal(hero.Maximum);
            yield return null;
        }

        private static IEnumerator Frames(CombatSetup setup, HeroMovementInput movement, int frames)
        {
            for (int i = 0; i < frames; i++)
                yield return Frame(setup, movement);
        }

        private static string TelemetryText()
        {
            TelemetryRuntime.SessionFor(TelemetryLocation.Resolve()).Flush();
            var text = new System.Text.StringBuilder();
            string folder = TelemetryLocation.Resolve();
            if (Directory.Exists(folder))
                foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                    using (var reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
                        text.Append(reader.ReadToEnd());
            return text.ToString();
        }

        // The floor in play driven to its gate with the hero held: every offer answered, each marked hall or forge walked
        // onto, each standing wave felled, the gate's hold moved on by the floor's clock - until the gate's boss walks out.
        private static IEnumerator ToTheGate(CombatSetup setup, Health hero)
        {
            EncounterController encounter = setup.Encounters;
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
            Assert.That(setup.Run.HasEnded, Is.False);
            Assert.That(encounter.GateBoss, Is.Not.Null, $"Floor {encounter.FloorNumber}'s gate boss walks out (room {encounter.RoomNumber}).");
        }

        // The gate's whole wave felled once the boss's reveal lets go, the opened gate walked out of from its landing, and the
        // floor's checkpoint answered with Descend.
        private static IEnumerator OutOfTheGateAndDown(CombatSetup setup, Health hero)
        {
            EncounterController encounter = setup.Encounters;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            PackTestUtility.KillWave(encounter);
            yield return null;
            FoundryRunDriver.Keep(setup, hero);
            yield return null;
            FoundryRunDriver.Keep(setup, hero);
            Assert.That(encounter.IsGateExitOpen, Is.True, $"Floor {encounter.FloorNumber}'s gate opens as its wave falls.");
            FoundryRunDriver.Place(hero, encounter.ExitFloorX, encounter.ExitFloorY);
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsGateExitOpen, 20f);
            Assert.That(encounter.IsGateExitOpen, Is.False, "Held, the gate is walked out of.");
            yield return FoundryRunDriver.UntilCheckpoint(setup, hero);
            Assert.That(setup.Choices.TrySelect(setup.Choices.Current, FoundryRunDriver.CheckpointDescend), Is.True, "Descend.");
        }

        // Frames until the floor's first wave stands after a descent (or a deeper start's catch-up).
        private static IEnumerator UntilTheFirstWave(CombatSetup setup, Health hero)
        {
            EncounterController encounter = setup.Encounters;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsDescending && encounter.AliveEnemyCount > 0, 30f);
            Assert.That(encounter.AliveEnemyCount, Is.GreaterThan(0), $"Floor {encounter.FloorNumber}'s first wave.");
        }

        // A new floor as it was descended onto: its asset, its number, its map shown in place of the court with its sites in
        // play, the hero at E, the floor's 3:00 hold.
        private static void AssertOnTheMap(EncounterController encounter, ArenaView arena, Health hero, int number, string id,
            string key, string mapName)
        {
            Assert.That((encounter.FloorNumber, encounter.Floor.Id), Is.EqualTo((number, id)));
            Assert.That((encounter.IsOnNewFloor, encounter.FloorMapKey), Is.EqualTo((true, key)));
            Assert.That(arena.OpenMap, Is.Not.Null);
            Assert.That(arena.OpenMap.Name, Is.EqualTo(mapName));
            OpenMapSites sites = encounter.NewFloorSites;
            Assert.That(sites.Map, Is.SameAs(arena.OpenMap));
            Assert.That(arena.Geometry.Sites, Is.SameAs(sites), "The floor in play is the map's, with its sites.");
            Assert.That((arena.IsCourtShown, FoundrySurface.IsOpenMapInPlay), Is.EqualTo((false, true)), "The court hidden.");
            Assert.That(arena.OpenMapView.gameObject.activeSelf, Is.True, "Its greybox on show.");
            Assert.That(encounter.GateNotBeforeSeconds, Is.EqualTo(180f), "The gate held to 3:00, the Gardens'.");
        }

        private static void AssertAtEntry(EncounterController encounter, Health hero)
        {
            encounter.NewFloorSites.Entry(out float ex, out float ey);
            Assert.That(hero.transform.position.x, Is.EqualTo(ex).Within(1e-4f), "The hero at E.");
            Assert.That(ArenaFloor.FloorY(hero.transform.position.y), Is.EqualTo(ey).Within(1e-4f));
        }

        // An enemy's maximum against its definition at the floor's tier as the scene reckons it (FloorScaling.Health of the
        // floor's tier, the run's difficulty as it walked in and a gate share), within a tenth of a percent: the tier the
        // floor's asset gives (B0b's x1.05 a floor above floor 3), not ClimbScaling's x1.4.
        private static void AssertTier(Health enemy, EnemyDefinition definition, float floorHealth, float difficulty, float share,
            string where, float percent = .1f)
        {
            Assert.That(enemy, Is.Not.Null, where);
            Assert.That(definition, Is.Not.Null, where);
            float expected = FloorScaling.Health(definition.MaximumHealth, floorHealth * difficulty * share, 0f);
            Assert.That(enemy.Maximum, Is.EqualTo(expected).Within(percent).Percent, where);
        }

        // ---- The climb ----------------------------------------------------------------------------------------------------

        // From the Gardens (a deeper start on floor 3) down the six stages' chain: the Gardens' checkpoint offers the Choir;
        // floor 4 is the Choir of Gears on its map at its tier, its bell ringing and striking the hero in the open; its gate
        // sends Choirmaster Nine out of G with two Mites at his share; floor 5 is the Ashen Observatory (the Choir's map
        // dark), its ash against the floor's 3:00 draining the hero in the basin; its gate sends the Starved Astronomer out of
        // G with two Mites at his share, his lens turning; floor 6 the Final Swarm on the court at x1.96, walked out of: the
        // Descent completed. The logs: floor_complete names floors 4 and 5 by id, run_start says floors_placed, run_end
        // names the finale.
        [UnityTest, Timeout(900000)]
        public IEnumerator WithTheSwitchARunDescendsFromTheGardensToTheChoirAndTheObservatoryThenTheFinale()
        {
            yield return Load(true, startFloor: 3, held: true);
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            var arena = Object.FindFirstObjectByType<ArenaView>();
            Health hero = FoundryRunDriver.Hero;
            Assert.That((encounter.PlacesNewFloors, encounter.HasNewFloors, encounter.PlaysNewFloor), Is.EqualTo((true, true, false)));
            Assert.That((setup.StartFloor, encounter.FloorNumber, encounter.Floor.Id), Is.EqualTo((3, 3, "floor_gloam_gardens")));
            Assert.That(encounter.NextFloor.Id, Is.EqualTo(ChoirId), "The Gardens go on to the Choir of Gears.");
            Assert.That(encounter.Floor.NextFloor.Id, Is.EqualTo(FinaleId), "The asset's own next floor is the shipped finale's.");
            Assert.That(setup.Bell, Is.Not.Null, "The floors' rule services stand by on a run with the switch.");
            Assert.That(setup.AshTide, Is.Not.Null);
            Assert.That((setup.Bell.IsActive, setup.AshTide.IsActive), Is.EqualTo((false, false)), "Neither rule on the court.");
            float difficulty = 1f;
            encounter.EncounterStarted += () => difficulty = encounter.RunDifficulty;

            // Floor 3, the Gardens, as shipped: through Myrr's gate to the checkpoint.
            yield return UntilTheFirstWave(setup, hero);
            Assert.That(arena.OpenMap, Is.Null, "The Gardens on the court.");
            yield return ToTheGate(setup, hero);
            Assert.That(encounter.GateBossDefinition.Id, Is.EqualTo("enemy_rootmother_myrr"));
            yield return OutOfTheGateAndDown(setup, hero);

            // Floor 4, the Choir of Gears.
            AssertOnTheMap(encounter, arena, hero, 4, ChoirId, NewFloorStart.Choir, ChoirOfGearsLayout.Name);
            AssertAtEntry(encounter, hero);
            FloorDefinition choir = encounter.Floor;
            Assert.That(encounter.NextFloor.Id, Is.EqualTo(ObservatoryId));
            yield return UntilTheFirstWave(setup, hero);
            Assert.That(encounter.RoomNumber, Is.EqualTo(1), "The first hall, fought at E.");
            AssertTier(encounter.WaveEnemyAt(0), encounter.DefinitionOf(encounter.WaveEnemyAt(0)),
                FloorScaling.TierHealth(choir.ClimbHealthAt(4), encounter.Tier), difficulty, 1f, "the Choir's hall at its tier");
            BellService bell = setup.Bell;
            var bellView = setup.GetComponent<BellView>();
            // The bell is bound on its floor at once; it runs once the floor's horde is active (BellService.IsRunning), which
            // can come a little after the first hall's wave.
            Assert.That((bell.IsActive, setup.AshTide.IsActive), Is.EqualTo((true, false)), "The bell is the floor's rule, not the ash.");
            yield return FoundryRunDriver.Until(setup, hero, () => bell.IsRunning, 30f);
            Assert.That(bell.IsRunning, Is.True, "The bell rings on its floor.");
            Assert.That(bellView.StripCount, Is.EqualTo(ChoirOfGearsLayout.PillarCount), "Its view built on the Choir's hall.");
            Assert.That(setup.Altars.Sites, Is.SameAs(encounter.NewFloorSites), "The altars at the Choir's Y.");
            Assert.That(PitEruptionService.Erupts(arena.Geometry), Is.False, "No pit.");

            // A toll strikes the hero in the open lane: BellRule's fitted 7 %.
            var paid = new List<float>();
            bell.HeroStruck += p => paid.Add(p);
            NewFloorSpots.Exposed(arena.OpenMap, out float ox, out float oy);
            int tolls = bell.Clock.Tolls;
            bell.SkipBell(BellRule.PeriodSeconds - bell.Clock.Seconds - .3f);
            for (int i = 0; i < 300 && paid.Count == 0; i++)
            {
                FoundryRunDriver.Place(hero, ox, oy);
                float before = hero.Maximum;
                yield return null;
                if (paid.Count > 0)
                    Assert.That(paid[0], Is.EqualTo(BellRule.Pay(before, BellRule.HeroShare)).Within(1e-3f), "7 % of its maximum.");
                FoundryRunDriver.Keep(setup, hero);
            }
            Assert.That(bell.Clock.Tolls, Is.EqualTo(tolls + 1), "The bell tolled.");
            Assert.That(paid.Count, Is.EqualTo(1), "Its front struck the hero in the open once.");

            // Through the Choir to its gate: Choirmaster Nine out of G (docs/71 N2), two Mites beside him, at his floor's share.
            yield return ToTheGate(setup, hero);
            Assert.That((encounter.FloorNumber, encounter.CurrentRoom.Kind), Is.EqualTo((4, RoomKind.Boss)));
            Assert.That(encounter.GateBossDefinition.Id, Is.EqualTo("enemy_choirmaster_nine"), "Nine at the Choir's gate.");
            Assert.That(encounter.WaveEnemyCount, Is.EqualTo(3), "Two small ones beside him.");
            AssertTier(encounter.GateBoss, encounter.GateBossDefinition,
                FloorScaling.TierHealth(choir.ClimbHealthAt(4) * ClimbScaling.Boss(4), encounter.Tier), difficulty,
                WardenRule.GateHealthShareOn(choir.FoundryGateHealthShare), "the Choir's Nine at its floor's share");
            Assert.That(bell.IsConducted, Is.True, "He takes the bell as he walks out.");
            encounter.NewFloorSites.GateExitSpot(out float gx, out float gy);
            Assert.That(encounter.TryFloorPositionOf(encounter.GateBoss, out float bx, out float by), Is.True);
            Assert.That(Vector2.Distance(new Vector2(bx, by), new Vector2(gx, gy)), Is.LessThan(4f), "Out of G.");
            yield return OutOfTheGateAndDown(setup, hero);

            // Floor 5, the Ashen Observatory: the Choir's map dark, the Observatory's shown, the hero at its E.
            AssertOnTheMap(encounter, arena, hero, 5, ObservatoryId, NewFloorStart.Observatory, AshenObservatoryLayout.Name);
            AssertAtEntry(encounter, hero);
            FloorDefinition observatory = encounter.Floor;
            Assert.That(encounter.NextFloor.Id, Is.EqualTo(FinaleId), "The Observatory goes on to the finale.");
            Assert.That(bell.IsRunning, Is.False, "The bell stayed on the Choir.");
            yield return UntilTheFirstWave(setup, hero);
            AssertTier(encounter.WaveEnemyAt(0), encounter.DefinitionOf(encounter.WaveEnemyAt(0)),
                FloorScaling.TierHealth(observatory.ClimbHealthAt(5), encounter.Tier), difficulty, 1f, "the Observatory's hall at its tier");
            AshTideService ash = setup.AshTide;
            Assert.That(ash.IsActive, Is.True, "The ash is the floor's rule.");
            yield return FoundryRunDriver.Until(setup, hero, () => ash.IsRunning, 30f);
            Assert.That(ash.IsRunning, Is.True, "The ash runs on its floor.");
            Assert.That(ash.FloorLength, Is.EqualTo(180f), "Its last minute counted back from the floor's own 3:00.");
            // Built on the Observatory and drawing its tide: the dashed stop line between tides, the ash while one is in,
            // the warning swell before a rise or the last minute's band - which of them depends on the tide's phase.
            yield return null; // the view refreshes in LateUpdate: let it draw the frame the tide began to run
            var ashView = setup.GetComponent<AshTideView>();
            Assert.That(ashView.IsLineShown || ashView.IsAshShown || ashView.IsWarningShown || ashView.IsBandLineShown, Is.True,
                "Its view built on the Observatory.");
            Assert.That(setup.Altars.Sites, Is.SameAs(encounter.NewFloorSites));

            // The first tide holds the basin: the hero there pays the drain's ticks.
            encounter.SkipFloorClock(AshTideRule.FirstTideSeconds + 6f - encounter.FloorClockSeconds);
            int ticks = ash.Exposure.Ticks;
            for (int i = 0; i < 90; i++)
            {
                FoundryRunDriver.Place(hero, NewFloorSpots.InAshX, NewFloorSpots.InAshY);
                yield return null;
                FoundryRunDriver.Keep(setup, hero);
            }
            Assert.That(ash.Reading.AshOnFloor, Is.True, "The tide holds the basin.");
            Assert.That(ash.HeroInAsh, Is.True);
            Assert.That(ash.Exposure.Ticks, Is.GreaterThan(ticks), "The drain's ticks paid in the ash.");

            // Through the Observatory to its gate: the Starved Astronomer (docs/71 A2) at his floor's share, two Mites beside him.
            yield return ToTheGate(setup, hero);
            Assert.That(encounter.GateBossDefinition.Id, Is.EqualTo("enemy_starved_astronomer"), "The Astronomer at the Observatory's gate.");
            Assert.That(encounter.WaveEnemyCount, Is.EqualTo(3), "Two small ones beside him.");
            AssertTier(encounter.GateBoss, encounter.GateBossDefinition,
                FloorScaling.TierHealth(observatory.ClimbHealthAt(5) * ClimbScaling.Boss(5), encounter.Tier), difficulty,
                WardenRule.GateHealthShareOn(observatory.FoundryGateHealthShare), "the Observatory's Astronomer at its floor's share");
            yield return null;
            Assert.That(setup.Warden.TurnsLens, Is.True, "His lens turns.");
            yield return OutOfTheGateAndDown(setup, hero);

            // Floor 6, the Final Swarm on the court, raised x1.96.
            Assert.That((encounter.FloorNumber, encounter.Floor.Id, encounter.NextFloor), Is.EqualTo((6, FinaleId, (FloorDefinition)null)));
            Assert.That((arena.OpenMap, arena.IsCourtShown, arena.Geometry.IsFoundry, FoundrySurface.IsOpenMapInPlay),
                Is.EqualTo(((OpenMap)null, true, true, false)), "The court is the floor again.");
            Assert.That(encounter.IsOnNewFloor, Is.False);
            Assert.That(hero.transform.position.x, Is.EqualTo(FoundryMap.EntryX).Within(1e-4f), "The hero at the court's entry.");
            Assert.That(encounter.Floor.AuthoredHealthAt(6), Is.EqualTo(1.96f).Within(1e-5f), "The finale raised with its height.");
            Health swarmer = null;
            float swarmDifficulty = 1f;
            encounter.SwarmEnemySpawned += place =>
            {
                if (swarmer != null)
                    return;
                swarmer = encounter.WaveEnemyAt(place);
                swarmDifficulty = encounter.SwarmDifficulty * encounter.RunDifficulty;
            };
            yield return FoundryRunDriver.Until(setup, hero, () => encounter.IsInSwarmRoom && swarmer != null, 30f);
            Assert.That(swarmer, Is.Not.Null, "The swarm walks in.");
            Assert.That((ash.IsRunning, bell.IsRunning), Is.EqualTo((false, false)), "Neither rule on the court.");
            EnemyDefinition swarmDefinition = encounter.DefinitionOf(swarmer);
            Assert.That(swarmDefinition, Is.Not.Null);
            AssertTier(swarmer, swarmDefinition, FloorScaling.TierHealth(encounter.Floor.AuthoredHealthAt(6), encounter.Tier),
                swarmDifficulty, 1f, "the swarm at x1.96", 2f);

            // Walked out of: the Descent completed at floor 6.
            float deadline = Time.realtimeSinceStartup + 60f;
            while (!setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                FoundryRunDriver.Place(hero, encounter.ExitFloorX, encounter.ExitFloorY);
                FoundryRunDriver.Keep(setup, hero);
                yield return null;
            }
            Assert.That(setup.Run.Outcome, Is.EqualTo(RunOutcome.Victory), "The six stages walked out of.");

            string log = TelemetryText();
            Assert.That(log, Does.Contain("\"floors_placed\":true"), "run_start says so.");
            Assert.That(log, Does.Contain("\"floor_id\":\"" + ChoirId + "\""), "floor_complete names the Choir.");
            Assert.That(log, Does.Contain("\"floor_id\":\"" + ObservatoryId + "\""), "...and the Observatory.");
            Assert.That(log, Does.Contain("\"event\":\"bell_toll\""));
            Assert.That(log, Does.Contain("\"event\":\"ash_tide\""));
            int end = log.LastIndexOf("\"event\":\"run_end\"");
            Assert.That(end, Is.GreaterThanOrEqualTo(0));
            string runEnd = log.Substring(end, log.IndexOf('\n', end) > end ? log.IndexOf('\n', end) - end : log.Length - end);
            Assert.That(runEnd, Does.Contain("\"floor_id\":\"" + FinaleId + "\""), "run_end names the floor it ended on.");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- Deeper starts ------------------------------------------------------------------------------------------------

        // A start on floor 4 (the map choice's tap reloads with it): the run begins on the Choir's map at E - the walk and
        // the camera there too - at the Choir's arrival level (53, every level-up of it taken), its first hall at E, the bell
        // bound and ringing.
        [UnityTest, Timeout(180000)]
        public IEnumerator ADeeperStartOnFloorFourBeginsOnTheChoirAtItsEntry()
        {
            yield return Load(true, startFloor: 4);
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            EncounterController encounter = setup.Encounters;
            var arena = Object.FindFirstObjectByType<ArenaView>();
            var movement = Object.FindFirstObjectByType<HeroMovementInput>();
            Health hero = movement.GetComponent<Health>();
            Assert.That(setup.StartFloor, Is.EqualTo(4));
            AssertOnTheMap(encounter, arena, hero, 4, ChoirId, NewFloorStart.Choir, ChoirOfGearsLayout.Name);
            AssertAtEntry(encounter, hero);
            encounter.NewFloorSites.Entry(out float ex, out float ey);
            Assert.That((movement.Motion.X, movement.Motion.Y), Is.EqualTo((ex, ey)), "The walk at E.");
            Assert.That(setup.Run.Level, Is.EqualTo(DescentStart.FloorFourArrivalLevel), "The Choir's arrival level.");
            yield return Frames(setup, movement, 30);
            Assert.That(setup.Run.PendingUpgrades, Is.Zero, "Every catch-up level-up taken.");
            Assert.That((encounter.RoomNumber, encounter.AliveEnemyCount > 0), Is.EqualTo((1, true)), "The first hall at E.");
            Assert.That((setup.Bell.IsActive, setup.Bell.IsRunning), Is.EqualTo((true, true)));
            string log = TelemetryText();
            Assert.That(log, Does.Contain("\"start_floor\":4"));
            Assert.That(log, Does.Contain("\"floors_placed\":true"));
            LogAssert.NoUnexpectedReceived();
        }

        // A start on floor 5: the Observatory's map at E, its arrival level (60), the ash bound against the floor's 3:00,
        // the walk paced by it, no bell.
        [UnityTest, Timeout(180000)]
        public IEnumerator ADeeperStartOnFloorFiveBeginsOnTheObservatoryAtItsEntry()
        {
            yield return Load(true, startFloor: 5);
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            EncounterController encounter = setup.Encounters;
            var arena = Object.FindFirstObjectByType<ArenaView>();
            var movement = Object.FindFirstObjectByType<HeroMovementInput>();
            Health hero = movement.GetComponent<Health>();
            AssertOnTheMap(encounter, arena, hero, 5, ObservatoryId, NewFloorStart.Observatory, AshenObservatoryLayout.Name);
            AssertAtEntry(encounter, hero);
            Assert.That(setup.Run.Level, Is.EqualTo(DescentStart.FloorFiveArrivalLevel), "The Observatory's arrival level.");
            yield return Frames(setup, movement, 30);
            Assert.That((setup.AshTide.IsActive, setup.AshTide.IsRunning, setup.Bell.IsActive), Is.EqualTo((true, true, false)));
            Assert.That(setup.AshTide.FloorLength, Is.EqualTo(180f));
            Assert.That(movement.FloorPace, Is.Not.Null, "The walk paced by the ash.");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- Death lines (docs/83 group 1) --------------------------------------------------------------------------------

        // A start on floor 4, the hero in the Choir's open lane: the frame before the floor's toll reaches it, it is left a
        // hundredth of a point (no enemy near), and the toll fells it. The result screen names the bell, not the enemy whose
        // hit landed last (CombatSetup.LastHurtByHazard = bell_toll).
        [UnityTest, Timeout(180000)]
        public IEnumerator TheBellsTollThatFellsTheHeroOnFloorFourIsTheResultScreensCause()
        {
            yield return Load(true, startFloor: 4, held: true);
            CombatSetup setup = FoundryRunDriver.Setup;
            Health hero = FoundryRunDriver.Hero;
            BellService bell = setup.Bell;
            Assert.That(setup.Encounters.FloorNumber, Is.EqualTo(4));
            yield return UntilTheFirstWave(setup, hero);
            yield return FoundryRunDriver.Until(setup, hero, () => bell.IsRunning, 10f);
            Assert.That(bell.IsRunning, Is.True);
            NewFloorSpots.Exposed(Object.FindFirstObjectByType<ArenaView>().OpenMap, out float ex, out float ey);
            FoundryRunDriver.Place(hero, ex, ey);
            bell.SkipBell(BellRule.PeriodSeconds - bell.Clock.Seconds - .3f);
            float deadline = Time.realtimeSinceStartup + 90f;
            while (!setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                FoundryRunDriver.Place(hero, ex, ey);
                bool reaching = NineFlowTests.FrontReachesNext(bell, ex, ey);
                FoundryRunDriver.Keep(setup, hero, !reaching);
                if (reaching)
                {
                    NineFlowTests.ClearBiters(setup.Encounters, ex, ey, 6f);
                    NineFlowTests.Wound(hero, .01f);
                }
                yield return null;
            }
            Assert.That((setup.Run.HasEnded, hero.IsAlive), Is.EqualTo((true, false)), "The toll fells the hero.");
            Assert.That(setup.LastHurtByHazard, Is.EqualTo(BellService.KillerId));
            yield return null;
            AssertHazardCause(setup, "{0} fell to the bell's toll in {1}");
            LogAssert.NoUnexpectedReceived();
        }

        // A start on floor 5, the hero in the Observatory's basin under the first tide's ash: the frame before a tick of the
        // drain lands, it is left a hundredth of a point (no enemy near), and the tick fells it. The result screen names the
        // ash (CombatSetup.LastHurtByHazard = ash_tide).
        [UnityTest, Timeout(180000)]
        public IEnumerator TheAshThatFellsTheHeroOnFloorFiveIsTheResultScreensCause()
        {
            yield return Load(true, startFloor: 5, held: true);
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            AshTideService ash = setup.AshTide;
            Assert.That(encounter.FloorNumber, Is.EqualTo(5));
            yield return UntilTheFirstWave(setup, hero);
            yield return FoundryRunDriver.Until(setup, hero, () => ash.IsRunning, 10f);
            Assert.That(ash.IsRunning, Is.True);
            FoundryRunDriver.Place(hero, NewFloorSpots.InAshX, NewFloorSpots.InAshY);
            encounter.SkipFloorClock(AshTideRule.FirstTideSeconds + 6f - encounter.FloorClockSeconds);
            float deadline = Time.realtimeSinceStartup + 90f;
            while (!setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                FoundryRunDriver.Place(hero, NewFloorSpots.InAshX, NewFloorSpots.InAshY);
                AshExposure exposure = ash.Exposure;
                bool drainsNext = ash.HeroInAsh && exposure.TickShare + 1.5f * Step / exposure.TickSeconds >= 1f;
                FoundryRunDriver.Keep(setup, hero, !drainsNext);
                if (drainsNext)
                {
                    NineFlowTests.ClearBiters(encounter, NewFloorSpots.InAshX, NewFloorSpots.InAshY, 6f);
                    NineFlowTests.Wound(hero, .01f);
                }
                yield return null;
            }
            Assert.That((setup.Run.HasEnded, hero.IsAlive), Is.EqualTo((true, false)), "The drain fells the hero.");
            Assert.That(setup.LastHurtByHazard, Is.EqualTo(AshTideService.KillerId));
            yield return null;
            AssertHazardCause(setup, "{0} was choked by the ash in {1}");
            LogAssert.NoUnexpectedReceived();
        }

        // The result screen's cause after a defeat by a new floor's hazard (docs/83 group 1), read off its label: the
        // hazard's English line with the hero's name and the room (the floor's while no room stands), as RunResultView
        // writes it - not the enemy line ("fell to a"). NineFlowTests and AstronomerFlowTests read their bosses' hazards
        // with it.
        internal static void AssertHazardCause(CombatSetup setup, string english)
        {
            EncounterController encounter = setup.Encounters;
            string room = encounter.CurrentRoom != null ? encounter.CurrentRoom.DisplayName : string.Empty;
            string expected = string.Format(english, HeroText.Name(setup.Hero), room.Length > 0 ? room : encounter.Floor.DisplayName);
            string cause = FoundryRunDriver.Label("Cause Label");
            TestContext.Out.WriteLine("The result screen's cause: " + cause);
            Assert.That(setup.Run.Outcome, Is.EqualTo(RunOutcome.Defeat));
            Assert.That(setup.LastHurtByPit, Is.False);
            Assert.That(cause, Is.EqualTo(expected), "The hazard is the cause, not the last enemy.");
            Assert.That(cause, Does.Not.Contain(" fell to a "));
        }

        // ---- The switch ---------------------------------------------------------------------------------------------------

        // The switch with new-floor.txt, open-map.txt and outworks.txt beside it: floor 1 plays the court as shipped - no new
        // floor, no open map, no Outworks - the chain the six stages' (floor 1 goes on to floor 2 as ever), the floors'
        // rule services standing by unbound, run_start saying floors_placed.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheSwitchKeepsFloorOneAsShippedOverTheOtherMapSwitches()
        {
            yield return Load(true, rivals: true);
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            EncounterController encounter = setup.Encounters;
            var arena = Object.FindFirstObjectByType<ArenaView>();
            var movement = Object.FindFirstObjectByType<HeroMovementInput>();
            Assert.That((encounter.PlacesNewFloors, encounter.PlaysNewFloor, encounter.NewFloorKey), Is.EqualTo((true, false, (string)null)),
                "floors-4-5.txt takes precedence over new-floor.txt.");
            Assert.That((encounter.PlaysOpenMap, encounter.PlaysOutworks), Is.EqualTo((false, false)), "...and over the other two.");
            Assert.That((arena.OpenMap, arena.IsCourtShown, encounter.IsOnNewFloor), Is.EqualTo(((OpenMap)null, true, false)));
            Assert.That((encounter.Floor.Id, encounter.NextFloor.Id), Is.EqualTo(("floor_ember_halls", "floor_quicksilver_vaults")));
            Assert.That((setup.Bell.IsActive, setup.AshTide.IsActive), Is.EqualTo((false, false)));
            Assert.That(movement.FloorPace, Is.Null, "The walk as shipped until the Observatory.");
            yield return Frames(setup, movement, 30);
            Assert.That((encounter.RoomNumber, encounter.AliveEnemyCount > 0), Is.EqualTo((1, true)), "The first hall, as shipped.");
            string log = TelemetryText();
            Assert.That(log, Does.Contain("\"floors_placed\":true"));
            Assert.That(log, Does.Not.Contain("\"new_floor\""));
            Assert.That(log, Does.Not.Contain("\"open_map\""));
            LogAssert.NoUnexpectedReceived();
        }

        // The map choice with the switch, on a profile that has cleared floor 3: five maps - the Choir of Gears open (its
        // line and arrival level on the card), the Ashen Observatory locked until floor 4 is cleared.
        [UnityTest, Timeout(90000)]
        public IEnumerator TheMapChoiceOffersFiveMapsEachOpeningWhenReached()
        {
            yield return Load(true, profile: new PlayerProfile(0, null, null, 3), mapChoice: true);
            var view = Object.FindFirstObjectByType<MapChoiceView>();
            Assert.That(view, Is.Not.Null);
            Assert.That(view.IsOpen, Is.True);
            Assert.That(view.CardCount, Is.EqualTo(5));
            for (int slot = 0; slot < 5; slot++)
                Assert.That(view.FloorAt(slot), Is.EqualTo(slot + 1));
            Assert.That((view.NameAt(3), view.NameAt(4)), Is.EqualTo(("Choir of Gears", "Ashen Observatory")));
            Assert.That((view.IsMapOpenAt(2), view.IsMapOpenAt(3), view.IsMapOpenAt(4)), Is.EqualTo((true, true, false)),
                "The Choir opens with floor 3 cleared, the Observatory with floor 4.");
            Assert.That(view.MapStateAt(4), Does.Contain("4"), "Locked: clear floor 4.");
            Assert.That(view.DescriptionAt(3), Does.Contain("53"), "The Choir's arrival level on its card.");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- Without the switch -------------------------------------------------------------------------------------------

        // No floors-4-5.txt: the Gardens go on to the finale as shipped, no rule service stands, the map choice offers three.
        [UnityTest, Timeout(120000)]
        public IEnumerator WithoutTheSwitchNothingChanges()
        {
            yield return Load(false, startFloor: 3);
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            EncounterController encounter = setup.Encounters;
            var movement = Object.FindFirstObjectByType<HeroMovementInput>();
            Assert.That((encounter.PlacesNewFloors, encounter.HasNewFloors), Is.EqualTo((false, false)));
            Assert.That((encounter.FloorNumber, encounter.Floor.Id, encounter.NextFloor.Id), Is.EqualTo((3, "floor_gloam_gardens", FinaleId)));
            Assert.That((setup.Bell, setup.AshTide), Is.EqualTo(((BellService)null, (AshTideService)null)));
            Assert.That(setup.GetComponent<BellView>(), Is.Null);
            Assert.That(movement.FloorPace, Is.Null);
            Assert.That(setup.PlacesNewFloors, Is.False);
            Assert.That(setup.IsMapOpen(4), Is.False, "No floor 4 start.");
            yield return Frames(setup, movement, 30);
            string log = TelemetryText();
            Assert.That(log, Does.Not.Contain("floors_placed"));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The frame ----------------------------------------------------------------------------------------------------

        // On the placed Choir (a deeper start on floor 4) with the horde standing, a frame's own work allocates nothing: the
        // bell's frame through its warning, its view's warning and wave, the leash, the walk.
        [UnityTest, Timeout(180000)]
        public IEnumerator AFrameOnThePlacedChoirAllocatesNothing()
        {
            yield return Load(true, startFloor: 4);
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            EncounterController encounter = setup.Encounters;
            var arena = Object.FindFirstObjectByType<ArenaView>();
            var movement = Object.FindFirstObjectByType<HeroMovementInput>();
            BellService bell = setup.Bell;
            var view = setup.GetComponent<BellView>();
            yield return Frames(setup, movement, 300);
            Assert.That(encounter.HordeAliveCount, Is.GreaterThan(0), "The horde stands.");
            bell.SkipBell(BellRule.PeriodSeconds - bell.Clock.Seconds - 1f);
            yield return Frame(setup, movement);
            Assert.That(bell.Clock.IsWarning, Is.True);
            ArenaGeometry geometry = arena.Geometry;
            System.Action bellFrame = () => { encounter.SkipFloorClock(1e-4f); bell.StepFrame(); };
            System.Action warning = () => view.Refresh(Step);
            System.Action leash = () => encounter.TickNewFloor(1e-4f);
            System.Action walk = () => { movement.Motion.Move(0f, 1f, Step, geometry); movement.Motion.Move(0f, -1f, Step, geometry); };
            bellFrame();
            warning();
            leash();
            walk();
            int total = 0;
            var report = new System.Text.StringBuilder();
            foreach (var (name, action) in new[] { ("bell", bellFrame), ("warning", warning), ("leash", leash), ("walk", walk) })
            {
                int count = Allocations(action);
                report.Append(name).Append(' ').Append(count).Append("; ");
                total += count;
            }
            bell.SkipBell(1.8f);
            Assert.That(bell.Clock.WaveRunning, Is.True);
            System.Action wave = () => view.Refresh(Step);
            wave();
            int waves = Allocations(wave);
            report.Append("wave ").Append(waves);
            total += waves;
            TestContext.Out.WriteLine("GC.Alloc samples a call on the placed Choir: " + report);
            Assert.That(total, Is.Zero, report.ToString());
            LogAssert.NoUnexpectedReceived();
        }

        // On the placed Observatory (a deeper start on floor 5) with the tide rising and the horde standing: the tide's frame,
        // its view, the walk's pace in the ash and out of it, the leash.
        [UnityTest, Timeout(180000)]
        public IEnumerator AFrameOnThePlacedObservatoryAllocatesNothing()
        {
            yield return Load(true, startFloor: 5);
            var setup = Object.FindFirstObjectByType<CombatSetup>();
            EncounterController encounter = setup.Encounters;
            var movement = Object.FindFirstObjectByType<HeroMovementInput>();
            AshTideService ash = setup.AshTide;
            var view = setup.GetComponent<AshTideView>();
            yield return Frames(setup, movement, 300);
            Assert.That(encounter.HordeAliveCount, Is.GreaterThan(0), "The horde stands.");
            encounter.SkipFloorClock(AshTideRule.FirstTideSeconds + 1f - encounter.FloorClockSeconds);
            movement.PlaceAt(NewFloorSpots.DryX, NewFloorSpots.DryY);
            yield return Frame(setup, movement);
            yield return Frame(setup, movement);
            Assert.That(ash.Reading.Phase, Is.EqualTo(AshTidePhase.Rising));
            System.Func<float, float> pace = movement.FloorPace;
            Assert.That(pace, Is.Not.Null);
            float sink = 0f;
            System.Action tide = () => { encounter.SkipFloorClock(1e-3f); ash.StepFrame(1e-4f); };
            System.Action ashView = () => view.Refresh();
            System.Action dryPace = () => sink += pace(Step);
            System.Action leash = () => encounter.TickNewFloor(1e-4f);
            tide();
            ashView();
            dryPace();
            leash();
            int total = 0;
            var report = new System.Text.StringBuilder();
            foreach (var (name, action) in new[] { ("tide", tide), ("ash", ashView), ("pace", dryPace), ("leash", leash) })
            {
                int count = Allocations(action);
                report.Append(name).Append(' ').Append(count).Append("; ");
                total += count;
            }
            movement.PlaceAt(NewFloorSpots.InAshX, NewFloorSpots.InAshY);
            System.Action ashPace = () => sink += pace(Step);
            ashPace();
            int inAsh = Allocations(ashPace);
            report.Append("pace in the ash ").Append(inAsh);
            total += inAsh;
            TestContext.Out.WriteLine($"GC.Alloc samples a call on the placed Observatory: {report} (walked {sink:0.00})");
            Assert.That(view.IsAshShown, Is.True);
            Assert.That(total, Is.Zero, report.ToString());
            LogAssert.NoUnexpectedReceived();
        }

        // GC.Alloc samples on this thread while the action runs, as NewFloorsFlowTests counts them.
        private static int Allocations(System.Action action)
        {
            Recorder recorder = Recorder.Get("GC.Alloc");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            recorder.enabled = true;
            action();
            recorder.enabled = false;
            recorder.CollectFromAllThreads();
            return recorder.sampleBlockCount;
        }
    }
}
