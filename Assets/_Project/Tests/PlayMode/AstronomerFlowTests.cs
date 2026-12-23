using System.Collections;
using System.IO;
using Cryptforge.Analytics;
using Cryptforge.Art;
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
    // docs/71 step A2 (2026-12-10): the Starved Astronomer in the scene, at the placed Observatory's gate behind
    // development/floors-4-5.txt (docs/71 M3). A run on floor 5 reaching the Observatory's gate meets him - his definition out
    // of G with two Mites at his fitted share, the clock tuned to his sun spot, his lens aimed away from the hero and frozen
    // through the reveal, the called tide made ready; then the first spot's gold ring at the hero's spot with his sextant
    // held and the lens dark, his lines. His beam strikes a hero who stands in its light past the dwell (0.4 s) for
    // AstronomerRule.BeamDamage, spares one who crosses it back against its turn, and a wall's shadow keeps a hero in its
    // lane unstruck (the light drawn short of it); each pass is logged (lens_pass). At half his health he calls the ash: the
    // called line ember through the warning, the ash rising to y 35 and holding - slowing and draining a hero on the middle
    // terrace, sparing one on the north terrace - and after his fall it ebbs off the floor, draining nothing (called_tide,
    // astronomer_fight). A frame of his fight allocates nothing.
    //
    // As NineFlowTests: every frame a fixed 1/60 s (Time.captureDeltaTime), the hero held and carried (FoundryRunDriver), the
    // floor driven to the gate by the test hooks (EncounterController.SkipFloorClock); his clock, lens and called tide run in
    // real frames.
    public sealed class AstronomerFlowTests
    {
        private const float Step = 1f / 60f;
        private const string AstronomerId = "enemy_starved_astronomer";
        // The north terrace east of the dome, north of the called line (dry in phase two), and the middle terrace's floor under
        // the called ash (never under the floor's own: NewFloorSpots.Dry).
        private const float NorthX = 10.5f, NorthY = 40.5f;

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
            SceneManager.SetActiveScene(SceneManager.CreateScene("Astronomer cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);
            TestProfile.End();
        }

        // A deeper start on floor 5 with floors-4-5.txt "on" (the run's seed pinned), the hero held and carried.
        private static IEnumerator LoadOnTheObservatory()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.FloorsFourFivePath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            File.WriteAllText(DevelopmentStart.RunSeedPath, FoundryRunDriver.Seed);
            File.WriteAllText(DevelopmentStart.FloorsFourFivePath, "on");
            RunStartRequest.Set(5);
            yield return SceneManager.LoadSceneAsync(FoundryRunDriver.ScenePath);
            yield return null;
            FoundryRunDriver.HoldHero();
        }

        // The Observatory driven to its gate with the hero held, as NineFlowTests drives the Choir.
        private static IEnumerator ToTheGate(CombatSetup setup, Health hero)
        {
            EncounterController encounter = setup.Encounters;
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
            Assert.That(setup.Run.HasEnded, Is.False);
            Assert.That(encounter.GateBoss, Is.Not.Null, $"Floor {encounter.FloorNumber}'s gate boss walks out (room {encounter.RoomNumber}).");
            Assert.That(encounter.GateBossDefinition.Id, Is.EqualTo(AstronomerId), "The Starved Astronomer at the Observatory's gate.");
        }

        // Frames with the hero held at a spot (healed, every offer answered) until the condition holds; false on the deadline.
        private static IEnumerator HoldAt(CombatSetup setup, Health hero, float x, float y, System.Func<bool> until, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!until() && !setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                FoundryRunDriver.Place(hero, x, y);
                FoundryRunDriver.Keep(setup, hero);
                yield return null;
            }
            FoundryRunDriver.Place(hero, x, y);
            FoundryRunDriver.Keep(setup, hero);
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

        private static void BossAt(EncounterController encounter, Health boss, out float x, out float y) =>
            Assert.That(encounter.TryFloorPositionOf(boss, out x, out y), Is.True, "Where he stands.");

        // A point on the beam's line r from him that a hero can stand on, out of every wall's shadow.
        private static bool InTheLight(OpenMap map, float bx, float by, float ux, float uy, float r, out float x, out float y)
        {
            x = bx + ux * r;
            y = by + uy * r;
            return map.Contains(x, y, 0f) && !map.SolidBetween(bx, by, x, y);
        }

        // Whether the clock leaves the lens lit for at least seconds more (no spot marked, the next mark that far off).
        private static bool LitFor(WardenSlamService warden, float seconds)
        {
            WardenSlamClock clock = warden.Clock;
            float every = warden.IsEnraged ? AstronomerRule.SpotEveryPhaseTwo : AstronomerRule.SpotEvery;
            return warden.Lens.Lit && !warden.Lens.Flaring && !clock.IsMarked &&
                   every - AstronomerRule.SpotTelegraph - clock.Seconds >= seconds;
        }

        // ---- His gate -----------------------------------------------------------------------------------------------------

        // The Observatory's gate on floor 5: the Astronomer out of G with two Mites at his share, the clock his spot's, the
        // lens aimed away from the hero and still through the reveal, the called tide made ready (not called); then his
        // first spot's gold ring at the hero's spot, the lens dark and his sextant held (the hero far from his feet), his
        // telegraph line; the hero steps out of the ring, the spot burns nothing and the lens lights again, its wedge ahead.
        [UnityTest, Timeout(600000)]
        public IEnumerator WithTheSwitchARunReachingTheObservatorysGateMeetsTheAstronomer()
        {
            yield return LoadOnTheObservatory();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            Assert.That((encounter.PlacesNewFloors, encounter.FloorNumber, encounter.Floor.Id), Is.EqualTo((true, 5, "floor_ashen_observatory")));
            WardenSlamService warden = setup.Warden;
            AshTideService ash = setup.AshTide;
            Assert.That(ash.IsActive, Is.True);
            Assert.That(ash.Called, Is.Null, "No call before he walks out.");

            yield return ToTheGate(setup, hero);
            Health boss = encounter.GateBoss;
            Assert.That(boss.GetComponent<StarvedAstronomer>(), Is.Not.Null);
            Assert.That(encounter.WaveEnemyCount, Is.EqualTo(3), "Two small ones beside him.");
            float expected = FloorScaling.Health(encounter.GateBossDefinition.MaximumHealth,
                FloorScaling.TierHealth(encounter.Floor.ClimbHealthAt(5) * ClimbScaling.Boss(5), encounter.Tier) *
                encounter.RunDifficulty * WardenRule.GateHealthShareOn(encounter.Floor.FoundryGateHealthShare), 0f);
            Assert.That(boss.Maximum, Is.EqualTo(expected).Within(.5f).Percent, "At his floor's share.");
            yield return null;
            Assert.That(warden.TurnsLens, Is.True, "His lens turns.");
            Assert.That(warden.Clock.Telegraph, Is.EqualTo(AstronomerRule.SpotTelegraph), "The clock is his sun spot's.");
            Assert.That(warden.MarkRadius, Is.EqualTo(AstronomerRule.SpotRadius));
            Assert.That(ash.Called, Is.Not.Null, "The called tide made ready as he walks out.");
            Assert.That(ash.IsCalled, Is.False);
            LensSweep lens = warden.Lens;
            BossAt(encounter, boss, out float bx, out float by);
            float hx = hero.transform.position.x, hy = ArenaFloor.FloorY(hero.transform.position.y);
            Assert.That(lens.UnitX * (bx - hx) + lens.UnitY * (by - hy), Is.GreaterThan(0f), "It starts pointing away from the hero.");
            if (encounter.IsRevealHeld)
            {
                yield return null;
                Assert.That(lens.Travelled, Is.Zero, "Still through the reveal.");
            }
            var barks = setup.GetComponent<BossBarkView>();
            Assert.That(barks.SpawnsSaid, Is.GreaterThanOrEqualTo(1), "His spawn line.");
            Assert.That(BossBark.TryLine(AstronomerId, BarkMoment.Spawn, out Cryptforge.Localisation.LocText sun), Is.True);
            Assert.That(sun.English, Is.EqualTo("Do not look at the sun."));
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            yield return HoldAt(setup, hero, hx, hy, () => lens.Travelled > 0, 10f);
            Assert.That(lens.Travelled, Is.GreaterThan(0), "It turns once the reveal lets go.");

            // Far from his feet (at E, out of G), the hero meets his first spot: the gold ring at its spot, the lens dark.
            encounter.NewFloorSites.Entry(out float ex, out float ey);
            yield return HoldAt(setup, hero, ex, ey, () => warden.IsMarked, 60f);
            Assert.That(warden.IsMarked, Is.True, "His first sun spot is marked.");
            Assert.That(warden.MarkX, Is.EqualTo(ex).Within(1e-3f), "At the hero's spot.");
            Assert.That(warden.MarkY, Is.EqualTo(ey).Within(1e-3f));
            Assert.That(warden.SextantFree, Is.False);
            Assert.That(boss.GetComponent<AttackController>().IsHeld, Is.True, "His sextant held through the mark.");
            Assert.That((lens.Lit, lens.Focusing), Is.EqualTo((false, true)), "The lens holds one light at a time: the beam is dark.");
            yield return null;
            Assert.That(setup.GetComponent<WardenSlamView>().IsMarkShown, Is.True, "The spot's ring.");
            var view = setup.GetComponent<LensSweepView>();
            Assert.That((view.IsBeamShown, view.IsBeamLit, view.IsWedgeShown), Is.EqualTo((true, false, false)), "The dark beam.");
            Assert.That(barks.TelegraphBarks, Is.EqualTo(1), "His telegraph line with the first spot.");
            Assert.That(BossBark.TryLine(AstronomerId, BarkMoment.Telegraph, out Cryptforge.Localisation.LocText found), Is.True);
            Assert.That(barks.LastLine, Is.EqualTo(found.Get()));
            Assert.That(found.English, Is.EqualTo("The lens has found you."));

            // Out of the ring (2.2 away): the spot burns nothing, the lens lights again where it stopped, its wedge ahead.
            int tenths = lens.Tenths;
            bool? hit = null;
            warden.Slammed += h => hit = h;
            float ox = ex + AstronomerRule.SpotRadius + .8f;
            yield return HoldAt(setup, hero, ox, ey, () => hit.HasValue, 10f);
            Assert.That(hit, Is.False, "Walked out of the spot.");
            yield return HoldAt(setup, hero, ox, ey, () => lens.Lit, 2f);
            Assert.That(lens.Lit, Is.True);
            Assert.That(AstronomerRule.Wrap(lens.Tenths - tenths), Is.LessThan(20), "It resumes where it stopped.");
            yield return null;
            Assert.That((view.IsBeamLit, view.IsWedgeShown), Is.EqualTo((true, true)));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The beam -----------------------------------------------------------------------------------------------------

        // The beam on the hero: crossing its lane back against its turn (0.29 s in the light) the hero is spared, the pass
        // logged as escaped; standing in its lane behind a wall it is never struck, its dwell held at 0 and the light drawn
        // short of it; standing in its light it is struck once the light has rested its dwell, for 12 % at the floor's blow.
        [UnityTest, Timeout(900000)]
        public IEnumerator TheBeamStrikesAHeroWhoStandsInItSparesOneWhoCrossesAndAWallShadesIt()
        {
            yield return LoadOnTheObservatory();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            WardenSlamService warden = setup.Warden;
            var view = setup.GetComponent<LensSweepView>();
            yield return ToTheGate(setup, hero);
            Health boss = encounter.GateBoss;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            OpenMap map = Object.FindFirstObjectByType<ArenaView>().OpenMap;
            LensSweep lens = warden.Lens;
            var strikes = new System.Collections.Generic.List<float>();
            warden.BeamStruck += pay => strikes.Add(pay);
            int passes = 0;
            LensPassOutcome lastPass = LensPassOutcome.Spent;
            float lastDwell = 0f;
            warden.LensPassEnded += () =>
            {
                passes++;
                lastPass = warden.PassOutcome;
                lastDwell = warden.PassDwell;
            };
            float deadline;
            // The beam's travel when the hero's pass was last spent - by a spot's burn (LensSweep.Burnt) or a strike: until it
            // has travelled PassTenths more the light holds no dwell on the hero (LensSweep.Strikes).
            int spentAt = LensSweep.NoStrike;
            warden.Slammed += hit =>
            {
                if (hit)
                    spentAt = lens.Travelled;
            };
            warden.BeamStruck += _ => spentAt = lens.Travelled;
            System.Func<bool> passOpen = () => spentAt == LensSweep.NoStrike || lens.Travelled - spentAt >= AstronomerRule.PassTenths;

            // 1. Across it: in the beam's own frame, from 1.2 ahead of its line to 1.2 behind at 4.8 a second (the hero's
            // 3.5 against the lane turning the other way), 3 units out - 0.29 s in its 1.4 width, under the dwell.
            bool crossed = false;
            deadline = Time.realtimeSinceStartup + 90f;
            while (!crossed && Time.realtimeSinceStartup < deadline && !setup.Run.HasEnded)
            {
                FoundryRunDriver.Keep(setup, hero);
                BossAt(encounter, boss, out float bx, out float by);
                float ux = lens.UnitX, uy = lens.UnitY, nx = -uy * lens.Direction, ny = ux * lens.Direction;
                if (!LitFor(warden, 1f) || !passOpen() || !InTheLight(map, bx, by, ux, uy, 3f, out _, out _) ||
                    !InTheLight(map, bx + nx * 1.2f, by + ny * 1.2f, ux, uy, 3f, out _, out _) ||
                    !InTheLight(map, bx - nx * 1.2f, by - ny * 1.2f, ux, uy, 3f, out _, out _))
                {
                    FoundryRunDriver.Place(hero, bx - ux * 4f, by - uy * 4f);
                    yield return null;
                    continue;
                }
                int before = strikes.Count, passesBefore = passes;
                float maxDwell = 0f;
                bool reached = false;
                for (float s = 1.2f; s >= -1.2f; s -= 4.8f * Step)
                {
                    BossAt(encounter, boss, out bx, out by);
                    ux = lens.UnitX;
                    uy = lens.UnitY;
                    nx = -uy * lens.Direction;
                    ny = ux * lens.Direction;
                    FoundryRunDriver.Place(hero, bx + ux * 3f + nx * s, by + uy * 3f + ny * s);
                    FoundryRunDriver.Keep(setup, hero);
                    yield return null;
                    maxDwell = Mathf.Max(maxDwell, warden.HeroDwell);
                    if (warden.HeroInLane && !warden.HeroShaded)
                        reached = true;
                }
                FoundryRunDriver.Place(hero, bx - ux * 4f, by - uy * 4f);
                yield return null;
                Assert.That(strikes.Count, Is.EqualTo(before), "Crossing back through the light, the hero is spared.");
                // The lane checked as the crossing began can turn behind a solid cell (a post, a telescope) by the time the
                // hero is in it: a crossing the light never reached is no crossing - try the next.
                if (!reached)
                    continue;
                Assert.That(maxDwell, Is.GreaterThan(0f).And.LessThan(AstronomerRule.DwellSeconds), "In the light, under its dwell.");
                Assert.That(passes, Is.GreaterThan(passesBefore));
                Assert.That(lastPass, Is.EqualTo(LensPassOutcome.Escaped), "The pass logged as escaped.");
                Assert.That(lastDwell, Is.GreaterThan(0f).And.LessThan(AstronomerRule.DwellSeconds));
                crossed = true;
            }
            Assert.That(crossed, Is.True, "A crossing was found.");

            // 2. Behind a wall: in the lit lane past a solid cell (the dome, a stair's post, a telescope), never struck, the
            // dwell held at 0, the light drawn short of the hero. Parked in the centre stairway (he follows it there, between
            // the posts), the hero is placed wherever the lane lies behind a wall within its reach.
            int shaded = 0, strikesBefore = strikes.Count;
            deadline = Time.realtimeSinceStartup + 120f;
            while (shaded < 40 && Time.realtimeSinceStartup < deadline && !setup.Run.HasEnded)
            {
                FoundryRunDriver.Keep(setup, hero);
                BossAt(encounter, boss, out float bx, out float by);
                float ux = lens.UnitX, uy = lens.UnitY;
                bool found = false;
                float px = 0f, py = 0f;
                for (float r = 1.8f; r <= lens.Reach - .2f && !found; r += .2f)
                {
                    px = bx + ux * r;
                    py = by + uy * r;
                    found = lens.Lit && map.Contains(px, py, 0f) && map.SolidBetween(bx, by, px, py);
                }
                if (found)
                    FoundryRunDriver.Place(hero, px, py);
                else
                    FoundryRunDriver.Place(hero, 0f, 37.5f);
                yield return null;
                if (found && warden.HeroInLane && warden.HeroShaded)
                {
                    shaded++;
                    Assert.That(warden.HeroDwell, Is.Zero, "The light never rests on a hero in a wall's shadow.");
                    yield return null;
                    float hx = hero.transform.position.x, hy = ArenaFloor.FloorY(hero.transform.position.y);
                    float d = Mathf.Sqrt((hx - warden.LensX) * (hx - warden.LensX) + (hy - warden.LensY) * (hy - warden.LensY));
                    // The view draws the beam's centre line to its first wall; the hero's shadow is read on the line from his
                    // lens to the hero, which the turning beam leaves a frame on. Where the wall still stands on the centre
                    // line within the hero's distance, the light is drawn short of it.
                    float lx = warden.LensX + lens.UnitX * d, ly = warden.LensY + lens.UnitY * d;
                    if (view.IsBeamShown && warden.HeroShaded && map.SolidBetween(warden.LensX, warden.LensY, lx, ly))
                        Assert.That(view.ShownLength, Is.LessThan(d), "The light drawn short of the hero, stopped at the wall.");
                }
            }
            Assert.That(shaded, Is.GreaterThanOrEqualTo(40), "The hero stood in the lit lane behind a wall for longer than the dwell.");
            Assert.That(strikes.Count, Is.EqualTo(strikesBefore), "No strike in a wall's shadow.");

            // 3. In it: placed 3.5 out along the lit beam each frame (out of his sextant's reach), the hero is struck once the
            // light has rested on it its dwell - not a frame sooner - for BeamDamage at the floor's blow (1).
            bool struck = false;
            deadline = Time.realtimeSinceStartup + 120f;
            float dwellBefore = 0f;
            while (!struck && Time.realtimeSinceStartup < deadline && !setup.Run.HasEnded)
            {
                FoundryRunDriver.Keep(setup, hero);
                BossAt(encounter, boss, out float bx, out float by);
                if (!LitFor(warden, 1.5f) || !InTheLight(map, bx, by, lens.UnitX, lens.UnitY, 3.5f, out float px, out float py))
                {
                    FoundryRunDriver.Place(hero, bx - lens.UnitX * 4f, by - lens.UnitY * 4f);
                    yield return null;
                    continue;
                }
                int before = strikes.Count;
                for (int frame = 0; frame < 75 && strikes.Count == before; frame++)
                {
                    BossAt(encounter, boss, out bx, out by);
                    if (!InTheLight(map, bx, by, lens.UnitX, lens.UnitY, 3.5f, out px, out py))
                        break;
                    dwellBefore = warden.HeroDwell;
                    FoundryRunDriver.Place(hero, px, py);
                    FoundryRunDriver.Keep(setup, hero);
                    yield return null;
                }
                if (strikes.Count == before)
                    continue;
                struck = true;
                Assert.That(strikes.Count, Is.EqualTo(before + 1), "Struck once.");
                Assert.That(dwellBefore + Step, Is.GreaterThanOrEqualTo(AstronomerRule.DwellSeconds - 1e-4f),
                    "Not before the light has rested its dwell.");
                Assert.That(strikes[strikes.Count - 1],
                    Is.EqualTo(AstronomerRule.BeamDamage(hero.Maximum, AstronomerRule.BeamShare, warden.BlowScale)).Within(1e-3f),
                    "12 % of its maximum, at the floor's blow scale.");
                Assert.That(warden.BlowScale, Is.EqualTo(setup.Encounters.Floor.FoundryGateBlowScale).And.GreaterThan(0f));
            }
            Assert.That(struck, Is.True, "Standing in the light, the hero is struck.");
            yield return HoldAt(setup, hero, NorthX, NorthY, () => passes > 0 && lastPass == LensPassOutcome.Struck, 5f);
            Assert.That(warden.AstroBeamHits, Is.GreaterThanOrEqualTo(1));

            string log = TelemetryText();
            Assert.That(log, Does.Contain("\"event\":\"lens_pass\""));
            Assert.That(log, Does.Contain("\"outcome\":\"escaped\""));
            Assert.That(log, Does.Contain("\"outcome\":\"shaded\"").Or.Contain("\"outcome\":\"struck\""));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The called tide ----------------------------------------------------------------------------------------------

        // At half his health he calls the ash: his line, the called line ember through the warning (the floor's lines
        // hidden), the ash rising from the floor's front to y 35 and holding; a hero on the middle terrace is in it (slowed,
        // its ticks drained), one on the north terrace is dry. At his fall it ebbs off the floor, draining nothing; the call
        // and the fight are logged.
        [UnityTest, Timeout(900000)]
        public IEnumerator TheCalledTideRisesAtHalfHealthAndEbbsAfterHisFall()
        {
            yield return LoadOnTheObservatory();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            WardenSlamService warden = setup.Warden;
            AshTideService ash = setup.AshTide;
            var ashView = setup.GetComponent<AshTideView>();
            var barks = setup.GetComponent<BossBarkView>();
            var movement = hero.GetComponent<HeroMovementInput>();
            yield return ToTheGate(setup, hero);
            Health boss = encounter.GateBoss;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            yield return HoldAt(setup, hero, NorthX, NorthY, () => ash.IsRunning, 10f);
            Assert.That(ash.IsRunning, Is.True, "The floor's ash runs through his fight.");

            // Half his health: the call.
            boss.ApplyDamage(new DamageContext(boss.Current - boss.Maximum * .45f));
            yield return HoldAt(setup, hero, NorthX, NorthY, () => warden.IsEnraged, 5f);
            Assert.That(warden.IsEnraged, Is.True);
            Assert.That((warden.AstroCalled, ash.IsCalled), Is.EqualTo((true, true)), "He calls the tide.");
            Assert.That(ash.CalledAt, Is.GreaterThan(0f));
            yield return null;
            Assert.That(ash.CalledPhase, Is.EqualTo(CalledTidePhase.Warning));
            Assert.That(ashView.IsCalledLineShown, Is.True, "The line jumps to the called line, ember.");
            Assert.That((ashView.IsLineShown, ashView.IsBandLineShown), Is.EqualTo((false, false)), "The floor's own line gives way.");
            // His half-health line, said once as he calls (his phase's first spot may say its telegraph line over it after).
            Assert.That(barks.PhaseTwoSaid, Is.EqualTo(1), "Then let it be dark.");
            Assert.That(BossBark.TryLine(AstronomerId, BarkMoment.PhaseTwo, out Cryptforge.Localisation.LocText dark), Is.True);
            Assert.That(dark.English, Is.EqualTo("Then let it be dark."));

            // It rises from the floor's front to the line and holds; the view draws it up the middle terrace.
            float lastFront = float.NegativeInfinity;
            bool rose = true;
            float deadline = Time.realtimeSinceStartup + 120f;
            while (ash.CalledPhase != CalledTidePhase.Holding && Time.realtimeSinceStartup < deadline && !setup.Run.HasEnded)
            {
                FoundryRunDriver.Place(hero, NorthX, NorthY);
                FoundryRunDriver.Keep(setup, hero);
                yield return null;
                if (ash.CalledPhase == CalledTidePhase.Rising)
                {
                    rose &= ash.CalledFrontY >= lastFront;
                    lastFront = ash.CalledFrontY;
                }
            }
            Assert.That(ash.CalledPhase, Is.EqualTo(CalledTidePhase.Holding), "It holds at its line.");
            Assert.That(rose, Is.True, "It rose, never fell back.");
            Assert.That(ash.CalledFrontY, Is.EqualTo(AstronomerRule.CallLineY));
            Assert.That(ash.HeroInAsh, Is.False, "The north terrace is dry.");
            yield return null;
            Assert.That(ashView.ShownFront, Is.EqualTo(AstronomerRule.CallLineY), "Drawn to the line.");
            Assert.That(ashView.ShownCalledCells, Is.GreaterThan(0), "Over the middle terrace.");

            // On the middle terrace it slows and drains (the floor's own ash never reaches there).
            int ticks = ash.CalledTicks;
            yield return HoldAt(setup, hero, NewFloorSpots.DryX, NewFloorSpots.DryY, () => ash.CalledTicks > ticks + 1, 10f);
            Assert.That((ash.HeroInAsh, ash.HeroInCalledAsh), Is.EqualTo((true, true)));
            Assert.That(ash.CalledTicks, Is.GreaterThan(ticks + 1), "Its drain's ticks while it holds.");
            Assert.That(movement.FloorPace, Is.Not.Null);
            Assert.That(movement.FloorPace(Step), Is.LessThan(Step), "The walk slowed in it.");
            Assert.That(ash.CalledHoldSeconds, Is.GreaterThan(0f));

            // His fall: it ebbs off the floor, draining nothing, the hero's walk slowed under it until it has gone.
            boss.ApplyDamage(new DamageContext(boss.Maximum * 10f));
            Assert.That(boss.IsAlive, Is.False, "He falls.");
            yield return HoldAt(setup, hero, NewFloorSpots.DryX, NewFloorSpots.DryY, () => ash.CalledPhase == CalledTidePhase.Ebbing, 5f);
            Assert.That(ash.CalledPhase, Is.EqualTo(CalledTidePhase.Ebbing), "It ebbs after his fall.");
            Assert.That(ash.Called.Released, Is.True);
            Assert.That(warden.AstroFell, Is.True);
            int drained = ash.CalledTicks;
            float ebbing = ash.CalledFrontY;
            for (int i = 0; i < 30; i++)
            {
                FoundryRunDriver.Place(hero, NewFloorSpots.DryX, NewFloorSpots.DryY);
                FoundryRunDriver.Keep(setup, hero);
                yield return null;
            }
            Assert.That(ash.CalledFrontY, Is.LessThan(ebbing), "Walking back south.");
            Assert.That(ashView.IsCalledLineShown, Is.False, "The called line gone with him.");
            yield return HoldAt(setup, hero, NewFloorSpots.DryX, NewFloorSpots.DryY, () => ash.CalledPhase == CalledTidePhase.Quiet, 30f);
            Assert.That(ash.CalledPhase, Is.EqualTo(CalledTidePhase.Quiet), "Off the floor.");
            Assert.That(float.IsNaN(ash.CalledFrontY), Is.True);
            Assert.That(ash.CalledTicks, Is.EqualTo(drained), "The ebbing ash drains nothing.");

            string log = TelemetryText();
            Assert.That(log, Does.Contain("\"event\":\"called_tide\""));
            Assert.That(log, Does.Contain("\"event\":\"astronomer_fight\""));
            Assert.That(log, Does.Contain("\"fell\":true"));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The review's fixes (docs/71 15.8) ----------------------------------------------------------------------------

        // A hero his beam fells in phase two: the pass that struck it (lens_pass, struck), the called tide and his fight
        // (fell false) are logged before run_end, in that order, and run_end names the beam (killed_by:lens_beam); behind the
        // result screen the lens is not drawn, and the screen's cause is his beam (docs/83 group 1).
        [UnityTest, Timeout(900000)]
        public IEnumerator TheBeamThatFellsTheHeroLogsHisFightBeforeTheRunsEnd()
        {
            yield return LoadOnTheObservatory();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            WardenSlamService warden = setup.Warden;
            AshTideService ash = setup.AshTide;
            var view = setup.GetComponent<LensSweepView>();
            yield return ToTheGate(setup, hero);
            Health boss = encounter.GateBoss;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            yield return HoldAt(setup, hero, NorthX, NorthY, () => ash.IsRunning, 10f);
            boss.ApplyDamage(new DamageContext(boss.Current - boss.Maximum * .45f));
            yield return HoldAt(setup, hero, NorthX, NorthY, () => warden.IsEnraged, 5f);
            Assert.That((warden.AstroCalled, ash.IsCalled), Is.EqualTo((true, true)), "He calls the tide.");
            FellTheMites(encounter, boss);
            OpenMap map = Object.FindFirstObjectByType<ArenaView>().OpenMap;
            LensSweep lens = warden.Lens;

            // Placed 3.5 out along the lit beam each frame; the frame before its light has rested its dwell (out of the ash,
            // so the drain cannot take it first) the hero is left a hundredth of a point, and the beam's strike fells it.
            float deadline = Time.realtimeSinceStartup + 240f;
            while (!setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                BossAt(encounter, boss, out float bx, out float by);
                if (!LitFor(warden, 1.5f) || !InTheLight(map, bx, by, lens.UnitX, lens.UnitY, 3.5f, out float px, out float py))
                {
                    FoundryRunDriver.Place(hero, bx - lens.UnitX * 4f, by - lens.UnitY * 4f);
                    FoundryRunDriver.Keep(setup, hero);
                    yield return null;
                    continue;
                }
                FoundryRunDriver.Place(hero, px, py);
                bool strikesNext = warden.HeroInLane && !warden.HeroShaded && !ash.HeroInAsh &&
                                   warden.HeroDwell + 1.5f * Step >= AstronomerRule.DwellSeconds;
                FoundryRunDriver.Keep(setup, hero, !strikesNext);
                if (strikesNext)
                {
                    NineFlowTests.ClearBiters(encounter, px, py, 6f);
                    NineFlowTests.Wound(hero, .01f);
                }
                yield return null;
            }
            Assert.That((setup.Run.HasEnded, hero.IsAlive), Is.EqualTo((true, false)), "The beam fells the hero.");
            Assert.That(setup.KillerTelemetryId, Is.EqualTo(WardenSlamService.BeamKillerId));

            string log = TelemetryText();
            int pass = log.LastIndexOf("\"event\":\"lens_pass\""), tide = log.LastIndexOf("\"event\":\"called_tide\"");
            int fight = log.LastIndexOf("\"event\":\"astronomer_fight\""), end = log.LastIndexOf("\"event\":\"run_end\"");
            Assert.That(pass, Is.GreaterThanOrEqualTo(0), "The pass that struck is logged.");
            Assert.That(tide, Is.GreaterThan(pass), "Then the called tide...");
            Assert.That(fight, Is.GreaterThan(tide), "...then his fight...");
            Assert.That(end, Is.GreaterThan(fight), "...then run_end, the run's last line.");
            Assert.That(NineFlowTests.LineAt(log, pass), Does.Contain("\"outcome\":\"struck\""));
            Assert.That(NineFlowTests.LineAt(log, fight), Does.Contain("\"fell\":false"));
            Assert.That(NineFlowTests.LineAt(log, end), Does.Contain("killed_by:lens_beam"));
            yield return null;
            Assert.That((view.IsBeamShown, view.IsWedgeShown, view.IsFocusShown, view.IsFlareShown),
                Is.EqualTo((false, false, false, false)), "No lens behind the result screen.");
            // docs/83 group 1: the result screen names his beam, not the enemy whose hit came last.
            NewFloorsPlacedFlowTests.AssertHazardCause(setup, "{0} was burnt by the lens's beam in {1}");
            LogAssert.NoUnexpectedReceived();
        }

        // docs/83 group 1: a hero his called ash fells - on the middle terrace, in the called ash alone (never the floor's
        // own) and out of his beam's lane, the frame before a tick of its drain lands it is left a hundredth of a point (no
        // enemy near) - is named by the result screen as choked by the ash (CombatSetup.LastHurtByHazard = called_ash), not
        // by the enemy whose hit came last.
        [UnityTest, Timeout(900000)]
        public IEnumerator TheCalledAshThatFellsTheHeroIsTheResultScreensCause()
        {
            yield return LoadOnTheObservatory();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            WardenSlamService warden = setup.Warden;
            AshTideService ash = setup.AshTide;
            yield return ToTheGate(setup, hero);
            Health boss = encounter.GateBoss;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            yield return HoldAt(setup, hero, NorthX, NorthY, () => ash.IsRunning, 10f);
            boss.ApplyDamage(new DamageContext(boss.Current - boss.Maximum * .45f));
            yield return HoldAt(setup, hero, NorthX, NorthY, () => warden.IsEnraged, 5f);
            Assert.That((warden.AstroCalled, ash.IsCalled), Is.EqualTo((true, true)), "He calls the tide.");
            FellTheMites(encounter, boss);
            yield return HoldAt(setup, hero, NorthX, NorthY, () => ash.CalledPhase == CalledTidePhase.Holding, 120f);
            Assert.That(ash.CalledPhase, Is.EqualTo(CalledTidePhase.Holding), "It holds at its line.");

            float deadline = Time.realtimeSinceStartup + 120f;
            while (!setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                FoundryRunDriver.Place(hero, NewFloorSpots.DryX, NewFloorSpots.DryY);
                AshExposure exposure = ash.Exposure;
                bool drainsNext = ash.HeroInCalledAsh && !warden.HeroInLane &&
                                  exposure.TickShare + 1.5f * Step / exposure.TickSeconds >= 1f;
                FoundryRunDriver.Keep(setup, hero, !drainsNext);
                if (drainsNext)
                {
                    NineFlowTests.ClearBiters(encounter, NewFloorSpots.DryX, NewFloorSpots.DryY, 6f);
                    NineFlowTests.Wound(hero, .01f);
                }
                yield return null;
            }
            Assert.That((setup.Run.HasEnded, hero.IsAlive), Is.EqualTo((true, false)), "His called ash fells the hero.");
            Assert.That(setup.LastHurtByHazard, Is.EqualTo(AshTideService.CalledKillerId));
            Assert.That(setup.KillerTelemetryId, Is.EqualTo(AshTideService.CalledKillerId));
            yield return null;
            NewFloorsPlacedFlowTests.AssertHazardCause(setup, "{0} was choked by the ash in {1}");
            LogAssert.NoUnexpectedReceived();
        }

        // A swing of his sextant that the Phase Dash guard turns away lands nothing on the hero (its Damaged never hears it),
        // but it is his landing all the same, as the simulation marks every swing: counted, and the beam's spacing reads it.
        [UnityTest, Timeout(600000)]
        public IEnumerator ADashTurnedSextantSwingStillSpacesTheBeam()
        {
            yield return LoadOnTheObservatory();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            WardenSlamService warden = setup.Warden;
            yield return ToTheGate(setup, hero);
            Health boss = encounter.GateBoss;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            FellTheMites(encounter, boss);
            int swings = 0, unguarded = 0, landed = 0;
            boss.GetComponent<AttackController>().Struck += target =>
            {
                if (!ReferenceEquals(target, hero))
                    return;
                swings++;
                if (!hero.State.Guarded)
                    unguarded++;
            };
            hero.Damaged += context =>
            {
                if (ReferenceEquals(context.Source, boss))
                    landed++;
            };
            int counted = warden.AstroSextantHits;

            // Guarded, at his feet (his sextant free there) until he swings.
            hero.State.SetGuarded(true);
            float deadline = Time.realtimeSinceStartup + 120f;
            while (swings == 0 && !setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                BossAt(encounter, boss, out float bx, out float by);
                FoundryRunDriver.Place(hero, bx + .6f, by);
                FoundryRunDriver.Keep(setup, hero);
                yield return null;
            }
            float now = Time.time;
            hero.State.SetGuarded(false);
            Assert.That(swings, Is.GreaterThanOrEqualTo(1), "His sextant swung at the hero.");
            Assert.That((unguarded, landed), Is.EqualTo((0, 0)), "The guard turned every swing away: nothing landed.");
            Assert.That(warden.AstroSextantHits, Is.EqualTo(counted + swings), "Each turned swing counted.");
            Assert.That(warden.SextantLandedAt, Is.EqualTo(now).Within(1e-4f), "The landing the beam's spacing reads.");
            Assert.That(AstronomerRule.SpacingSeconds, Is.GreaterThan(0f), "So the beam waits its spacing after it.");
            LogAssert.NoUnexpectedReceived();
        }

        // Every Mite beside him felled, so nothing but his own moves reaches the hero.
        private static void FellTheMites(EncounterController encounter, Health boss)
        {
            for (int i = 0; i < encounter.WaveEnemyCount; i++)
            {
                Health enemy = encounter.WaveEnemyAt(i);
                if (enemy != null && enemy.IsAlive && !ReferenceEquals(enemy, boss))
                    enemy.ApplyDamage(new DamageContext(enemy.Maximum * 10f));
            }
        }

        // ---- The frame ----------------------------------------------------------------------------------------------------

        // In his fight - the beam sweeping, the light resting on the hero, a spot marked, the called tide rising - his frame
        // (the clock, the lens and its strike), the beam's view, the spot's ring, the ash's frame and its view allocate nothing.
        [UnityTest, Timeout(600000)]
        public IEnumerator AFrameOfHisFightAllocatesNothing()
        {
            yield return LoadOnTheObservatory();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            WardenSlamService warden = setup.Warden;
            AshTideService ash = setup.AshTide;
            var lensView = setup.GetComponent<LensSweepView>();
            var slamView = setup.GetComponent<WardenSlamView>();
            var ashView = setup.GetComponent<AshTideView>();
            yield return ToTheGate(setup, hero);
            Health boss = encounter.GateBoss;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            OpenMap map = Object.FindFirstObjectByType<ArenaView>().OpenMap;
            LensSweep lens = warden.Lens;

            System.Action fight = () => warden.StepFrame();
            System.Action beam = () => lensView.Refresh();
            System.Action spot = () => slamView.LateTick();
            System.Action tide = () => { encounter.SkipFloorClock(1e-4f); ash.StepFrame(1e-4f); };
            System.Action floor = () => ashView.Refresh();
            var report = new System.Text.StringBuilder();
            int total = 0;

            void Measure(string moment)
            {
                foreach (var (name, action) in new[] { ("fight", fight), ("beam", beam), ("spot", spot), ("tide", tide), ("ash", floor) })
                {
                    action();
                    int allocations = Allocations(action);
                    report.Append(moment).Append(' ').Append(name).Append(' ').Append(allocations).Append("; ");
                    total += allocations;
                }
            }

            // The beam sweeping, the hero dry on the north terrace behind it.
            yield return HoldAt(setup, hero, NorthX, NorthY, () => LitFor(warden, 1f), 30f);
            BossAt(encounter, boss, out float bx, out float by);
            FoundryRunDriver.Place(hero, bx - lens.UnitX * 4f, by - lens.UnitY * 4f);
            Measure("sweep");

            // The light resting on the hero (its dwell growing, short of the strike).
            yield return HoldAt(setup, hero, NorthX, NorthY, () => LitFor(warden, 1f) &&
                InTheLight(map, LensAt(encounter, boss, true), LensAt(encounter, boss, false), lens.UnitX, lens.UnitY, 3.5f, out _, out _), 60f);
            BossAt(encounter, boss, out bx, out by);
            Assert.That(InTheLight(map, bx, by, lens.UnitX, lens.UnitY, 3.5f, out float px, out float py), Is.True);
            FoundryRunDriver.Place(hero, px, py);
            fight();
            Assert.That(warden.HeroInLane, Is.True, "The light on the hero.");
            Measure("light");
            FoundryRunDriver.Place(hero, bx - lens.UnitX * 4f, by - lens.UnitY * 4f);

            // A spot marked.
            yield return HoldAt(setup, hero, NorthX, NorthY, () => warden.IsMarked, 30f);
            Assert.That(warden.IsMarked, Is.True);
            Measure("spot");

            // Phase two, the called tide rising.
            boss.ApplyDamage(new DamageContext(boss.Current - boss.Maximum * .45f));
            yield return HoldAt(setup, hero, NorthX, NorthY, () => ash.CalledPhase == CalledTidePhase.Rising, 30f);
            Assert.That(ash.CalledPhase, Is.EqualTo(CalledTidePhase.Rising));
            Measure("called");
            TestContext.Out.WriteLine("GC.Alloc samples a call in the Astronomer's fight: " + report);
            Assert.That(total, Is.Zero, report.ToString());
            LogAssert.NoUnexpectedReceived();
        }

        private static float LensAt(EncounterController encounter, Health boss, bool x)
        {
            encounter.TryFloorPositionOf(boss, out float bx, out float by);
            return x ? bx : by;
        }

        // GC.Alloc samples on this thread while the action runs, as NineFlowTests counts them.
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
