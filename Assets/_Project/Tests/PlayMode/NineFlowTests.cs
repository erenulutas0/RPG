using System.Collections;
using System.Collections.Generic;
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
    // docs/71 step N2 (2026-12-10): Choirmaster Nine in the scene, at the placed Choir's gate behind
    // development/floors-4-5.txt (docs/71 M3). A run on floor 4 reaching the Choir's gate meets him - his definition out of G
    // at his fitted share, the bell taken from the floor's clock, his count running once the reveal lets go (the downbeat's
    // ring at the hero's spot and his baton held, the count lit on the dais and over him, his lines); his ninth beat is the
    // bell's wave, which strikes a hero in the open lane for ChoirmasterRule.TollDamage, spares one in a pillar's shadow and
    // strikes one in a chapel (no shelter out of the hall in his fight), and strikes him in the open for the fitted 0.03; in
    // phase two each wave's end hushes the pillar nearest the hero, drawn hollow his whole next count ahead, and his next toll
    // strikes a hero in that shadow; each toll is logged (nine_toll). A frame of his fight allocates nothing.
    //
    // As NewFloorsPlacedFlowTests: every frame a fixed 1/60 s (Time.captureDeltaTime), the hero held and carried
    // (FoundryRunDriver), the floor driven to the gate by the test hooks (EncounterController.SkipFloorClock); his count runs
    // in real frames (a count is 11.25 s, 9 s in phase two).
    public sealed class NineFlowTests
    {
        private const float Step = 1f / 60f;
        private const string NineId = "enemy_choirmaster_nine";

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
            SceneManager.SetActiveScene(SceneManager.CreateScene("Nine cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);
            TestProfile.End();
        }

        // A deeper start on floor 4 with floors-4-5.txt "on" (the run's seed pinned), the hero held and carried.
        private static IEnumerator LoadOnTheChoir()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.FloorsFourFivePath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath, "foundry");
            File.WriteAllText(DevelopmentStart.RunSeedPath, FoundryRunDriver.Seed);
            File.WriteAllText(DevelopmentStart.FloorsFourFivePath, "on");
            RunStartRequest.Set(4);
            yield return SceneManager.LoadSceneAsync(FoundryRunDriver.ScenePath);
            yield return null;
            FoundryRunDriver.HoldHero();
        }

        // The Choir driven to its gate with the hero held, as NewFloorsPlacedFlowTests drives a placed floor: every offer
        // answered, each marked hall walked onto, each standing wave felled, the gate's hold moved on by the floor's clock.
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

        // ---- His gate -----------------------------------------------------------------------------------------------------

        // The Choir's gate on floor 4: Nine out of G with two Mites at his share, the bell his from the moment he walks out
        // (its own clock standing), his count frozen through the reveal; then his count runs - the first downbeat's ring at
        // the hero's spot with his baton held (the hero far from his feet), the count lit on the dais and over him - and his
        // first breath says his telegraph line.
        [UnityTest, Timeout(600000)]
        public IEnumerator WithTheSwitchARunReachingTheChoirsGateMeetsNine()
        {
            yield return LoadOnTheChoir();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            Assert.That((encounter.PlacesNewFloors, encounter.FloorNumber, encounter.Floor.Id), Is.EqualTo((true, 4, "floor_choir_of_gears")));
            BellService bell = setup.Bell;
            WardenSlamService warden = setup.Warden;
            Assert.That(bell.IsActive, Is.True);
            Assert.That(bell.IsConducted, Is.False, "The bell keeps its own clock until he walks out.");

            yield return ToTheGate(setup, hero);
            Assert.That(encounter.GateBossDefinition.Id, Is.EqualTo(NineId), "Choirmaster Nine at the Choir's gate.");
            Health nine = encounter.GateBoss;
            Assert.That(nine.GetComponent<ChoirmasterNine>(), Is.Not.Null);
            Assert.That(encounter.WaveEnemyCount, Is.EqualTo(3), "Two Cinder Mites beside him.");
            float expected = FloorScaling.Health(encounter.GateBossDefinition.MaximumHealth,
                FloorScaling.TierHealth(encounter.Floor.ClimbHealthAt(4) * ClimbScaling.Boss(4), encounter.Tier) *
                encounter.RunDifficulty * WardenRule.GateHealthShareOn(encounter.Floor.FoundryGateHealthShare), 0f);
            Assert.That(nine.Maximum, Is.EqualTo(expected).Within(.5f).Percent, "At his floor's share.");
            yield return null;
            Assert.That(warden.KeepsCount, Is.True, "He keeps his count, not the slam clock.");
            Assert.That(bell.IsConducted, Is.True, "He takes the bell as he walks out.");
            Assert.That(bell.Conductor, Is.SameAs(warden.Count));
            Assert.That(bell.Clock.Conducted, Is.True, "The bell's own clock stands.");
            float standing = bell.Clock.Seconds;
            if (encounter.IsRevealHeld)
            {
                yield return null;
                Assert.That(warden.Count.Seconds, Is.Zero, "Frozen through the reveal.");
            }
            var barks = setup.GetComponent<BossBarkView>();
            Assert.That(barks.SpawnsSaid, Is.GreaterThanOrEqualTo(1), "His spawn line.");
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);

            // Far from his feet, the hero meets his first downbeat: its ring at the hero's spot, his baton held.
            encounter.NewFloorSites.Entry(out float ex, out float ey);
            NewFloorSpots.Exposed(Object.FindFirstObjectByType<ArenaView>().OpenMap, out float ox, out float oy);
            float hx = ox, hy = oy;
            if (encounter.TryFloorPositionOf(nine, out float nx, out float ny) && (nx - ox) * (nx - ox) + (ny - oy) * (ny - oy) < 16f)
            {
                hx = ex;
                hy = ey;
            }
            yield return HoldAt(setup, hero, hx, hy, () => warden.IsMarked, 60f);
            Assert.That(warden.IsMarked, Is.True, "His first downbeat is marked.");
            Assert.That(warden.Count.Seconds, Is.EqualTo(2f * ChoirmasterRule.BeatSeconds).Within(Step * 1.5f), "On his second beat's end.");
            Assert.That(warden.MarkX, Is.EqualTo(hx).Within(1e-3f), "At the hero's spot.");
            Assert.That(warden.MarkY, Is.EqualTo(hy).Within(1e-3f));
            Assert.That(warden.BatonAtHisFeet, Is.False);
            Assert.That(nine.GetComponent<AttackController>().IsHeld, Is.True, "His baton held through the mark.");
            yield return null;
            Assert.That(setup.GetComponent<WardenSlamView>().IsMarkShown, Is.True, "The downbeat's ring.");
            Assert.That(setup.GetComponent<BellView>().ShownBeats, Is.GreaterThanOrEqualTo(2), "The count on the dais.");
            var lights = setup.GetComponent<NineView>();
            Assert.That(lights.IsShown, Is.True, "The count over him.");
            Assert.That(lights.ShownLit, Is.GreaterThanOrEqualTo(2));

            // His breath: the telegraph line, the dais's glow - and the bell's own clock still where he took it.
            yield return HoldAt(setup, hero, hx, hy, () => warden.Count.IsBreathing, 30f);
            Assert.That(warden.Count.IsBreathing, Is.True);
            yield return null;
            Assert.That(barks.TelegraphBarks, Is.EqualTo(1), "His telegraph line with the first breath.");
            Assert.That(barks.LastMoment, Is.EqualTo(BarkMoment.Telegraph));
            Assert.That(BossBark.TryLine(NineId, BarkMoment.Telegraph, out Cryptforge.Localisation.LocText kneel), Is.True);
            Assert.That(barks.LastLine, Is.EqualTo(kneel.Get()));
            Assert.That(kneel.English, Is.EqualTo("On the ninth beat\u2014kneel."));
            Assert.That(setup.GetComponent<BellView>().IsWarningShown, Is.True, "His breath swells the dais.");
            Assert.That(bell.Clock.Seconds, Is.EqualTo(standing), "The floor's period stands while he conducts.");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The ninth beat -------------------------------------------------------------------------------------------------

        // His tolls: in the open lane the front strikes the hero for TollShare of its maximum at the floor's blow scale; in a
        // pillar's shadow it passes it by; in the east chapel - out of the hall - it strikes it as it passes the octagon's
        // corner. Struck in the open he pays 0.03 of his maximum. In phase two the wave's end hushes the pillar nearest the
        // hero (shown hollow with a mute at once), and the next toll strikes the hero in that shadow. Each toll logged.
        [UnityTest, Timeout(900000)]
        public IEnumerator TheNinthBeatStrikesTheExposedAndSparesThePillarsShadowAndPhaseTwoHushesOne()
        {
            yield return LoadOnTheChoir();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            BellService bell = setup.Bell;
            WardenSlamService warden = setup.Warden;
            var view = setup.GetComponent<BellView>();
            yield return ToTheGate(setup, hero);
            Assert.That(encounter.GateBossDefinition.Id, Is.EqualTo(NineId));
            Health nine = encounter.GateBoss;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            OpenMap map = Object.FindFirstObjectByType<ArenaView>().OpenMap;
            NewFloorSpots.Exposed(map, out float ox, out float oy);
            NewFloorSpots.Sheltered(map, out float sx, out float sy);
            float cx = ChoirOfGearsLayout.FloorX(map, 26), cy = ChoirOfGearsLayout.FloorY(map, 0);
            // Out of the hall: past the octagon's corner circle the floor's reading is Ahead, inside it but beyond the walls
            // Outside; ChoirmasterRule.TollReach strikes both once the front has passed the corner, and the toll's account
            // logs both as outside.
            Assert.That(BellRule.Reach(bell.Hall, bell.Hall.EndRadius, cx, cy), Is.EqualTo(BellReach.Outside).Or.EqualTo(BellReach.Ahead), "The east chapel is out of the hall.");
            Assert.That(BellRule.ShelteringPillar(bell.Hall, sx, sy), Is.EqualTo(0), "The test's shadow is the first pillar's.");

            var paid = new List<float>();
            var spared = new List<BellReach>();
            bell.HeroStruck += p => paid.Add(p);
            bell.HeroSpared += r => spared.Add(r);
            int tolled = 0, bossStruck = 0;
            var bossPaid = new List<float>();
            bell.Tolled += () =>
            {
                if (!bell.TollIsNine)
                    return;
                tolled++;
                if (!bell.BossStruck)
                    return;
                bossStruck++;
                bossPaid.Add(bell.BossPaid);
            };
            float tollPay = ChoirmasterRule.TollDamage(hero.Maximum, ChoirmasterRule.TollShare, warden.BlowScale);
            Assert.That(warden.BlowScale, Is.EqualTo(encounter.Floor.FoundryGateBlowScale).And.GreaterThan(0f));

            // In the open lane, toll after toll until one has struck him in the open too (he walks to the hero there).
            for (int round = 0; round < 4 && (round == 0 || bossStruck == 0); round++)
            {
                int before = tolled;
                paid.Clear();
                yield return HoldAt(setup, hero, ox, oy, () => tolled > before, 60f);
                Assert.That(tolled, Is.EqualTo(before + 1), "His wave ran to the walls.");
                Assert.That(paid, Is.EqualTo(new[] { tollPay }).Within(1e-3f), "Struck in the open lane, once, for his toll's share.");
                Assert.That(bell.HeroStruckAt, Is.EqualTo(BellReach.Struck));
            }
            Assert.That(bossStruck, Is.GreaterThanOrEqualTo(1), "Struck in the open, the bell takes 3 % of him.");
            foreach (float taken in bossPaid)
                Assert.That(taken, Is.EqualTo(BellRule.Pay(nine.Maximum, ChoirmasterRule.TollOnNine)).Within(1e-2f),
                    "The bell strikes him in the open for 0.03 of his maximum (docs/71 11.2).");

            // In a pillar's shadow: passed by.
            paid.Clear();
            spared.Clear();
            int last = tolled;
            yield return HoldAt(setup, hero, sx, sy, () => tolled > last, 60f);
            Assert.That(paid, Is.Empty, "Sheltered.");
            Assert.That(spared, Is.EqualTo(new[] { BellReach.Sheltered }));

            // In the east chapel: no shelter out of the hall in his fight.
            paid.Clear();
            spared.Clear();
            last = tolled;
            yield return HoldAt(setup, hero, cx, cy, () => tolled > last, 60f);
            Assert.That(paid, Is.EqualTo(new[] { tollPay }).Within(1e-3f), "The chapels ring too.");
            Assert.That(bell.HeroStruckAt, Is.EqualTo(BellReach.Outside));

            // Phase two: below half his health. As his next wave ends with the hero in the first pillar's shadow, that pillar is
            // hushed - drawn hollow with its mute, a whole count ahead - and his next toll strikes the hero there.
            nine.ApplyDamage(new DamageContext(nine.Current - nine.Maximum * .45f));
            var hushes = new List<int>();
            bell.Hushed += p => hushes.Add(p);
            yield return HoldAt(setup, hero, sx, sy, () => warden.IsEnraged, 5f);
            Assert.That(warden.IsEnraged, Is.True);
            last = tolled;
            yield return HoldAt(setup, hero, sx, sy, () => hushes.Count > 0, 60f);
            Assert.That(hushes, Is.EqualTo(new[] { 0 }), "The pillar whose shadow the hero stood in.");
            Assert.That(warden.Count.Hushed, Is.EqualTo(0));
            Assert.That(warden.Count.PhaseTwo, Is.True);
            yield return null;
            Assert.That((view.ShownHush, view.IsMuteShown), Is.EqualTo((0, true)), "Drawn hollow, a mute on the pillar.");
            Assert.That(warden.Count.ToToll, Is.GreaterThan(5f), "Shown most of his count ahead.");
            paid.Clear();
            last = tolled;
            yield return HoldAt(setup, hero, sx, sy, () => tolled > last, 60f);
            Assert.That(bell.WaveHush, Is.EqualTo(0));
            Assert.That(paid, Is.EqualTo(new[] { tollPay }).Within(1e-3f), "The hushed shadow shelters nothing.");
            Assert.That(bell.HeroStruckAt, Is.EqualTo(BellReach.Sheltered), "Struck where the floor would shelter it.");

            string log = TelemetryText();
            Assert.That(log, Does.Contain("\"event\":\"nine_toll\""));
            Assert.That(log, Does.Contain("\"hero\":\"hushed\""));
            Assert.That(log, Does.Contain("\"hero\":\"outside\""));
            Assert.That(log, Does.Contain("\"boss_struck\":true"));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The review's fixes (docs/71 15.8) ----------------------------------------------------------------------------

        // A hero his toll fells in the open lane: run_end names his toll (killed_by:nine_toll, not the floor's bell_toll), and
        // that toll's account (nine_toll, the hero struck) is logged before it; behind the result screen his count is not
        // drawn over him, and the screen's cause is the bell's toll (docs/83 group 1).
        [UnityTest, Timeout(900000)]
        public IEnumerator HisTollThatFellsTheHeroIsLoggedAsHisBeforeTheRunsEnd()
        {
            yield return LoadOnTheChoir();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            BellService bell = setup.Bell;
            var lights = setup.GetComponent<NineView>();
            yield return ToTheGate(setup, hero);
            Assert.That(encounter.GateBossDefinition.Id, Is.EqualTo(NineId));
            Health nine = encounter.GateBoss;
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            for (int i = 0; i < encounter.WaveEnemyCount; i++)
            {
                Health mite = encounter.WaveEnemyAt(i);
                if (mite != null && mite.IsAlive && !ReferenceEquals(mite, nine))
                    mite.ApplyDamage(new DamageContext(mite.Maximum * 10f));
            }
            OpenMap map = Object.FindFirstObjectByType<ArenaView>().OpenMap;
            NewFloorSpots.Exposed(map, out float ox, out float oy);

            // In the open lane; the frame before his wave's front reaches the hero it is left a hundredth of a point.
            float deadline = Time.realtimeSinceStartup + 180f;
            while (!setup.Run.HasEnded && Time.realtimeSinceStartup < deadline)
            {
                FoundryRunDriver.Place(hero, ox, oy);
                bool reaching = bell.TollIsNine && FrontReachesNext(bell, ox, oy);
                FoundryRunDriver.Keep(setup, hero, !reaching);
                if (reaching)
                {
                    ClearBiters(encounter, ox, oy, 6f);
                    Wound(hero, .01f);
                }
                yield return null;
            }
            Assert.That((setup.Run.HasEnded, hero.IsAlive), Is.EqualTo((true, false)), "His toll fells the hero.");
            Assert.That(setup.KillerTelemetryId, Is.EqualTo(BellService.NineKillerId));

            string log = TelemetryText();
            int toll = log.LastIndexOf("\"event\":\"nine_toll\""), end = log.LastIndexOf("\"event\":\"run_end\"");
            Assert.That(toll, Is.GreaterThanOrEqualTo(0), "The toll that felled the hero is logged.");
            Assert.That(end, Is.GreaterThan(toll), "Before run_end, the run's last line.");
            Assert.That(LineAt(log, toll), Does.Contain("\"hero\":\"struck\""));
            Assert.That(LineAt(log, end), Does.Contain("killed_by:nine_toll"));
            Assert.That(log, Does.Not.Contain("killed_by:bell_toll"));
            yield return null;
            Assert.That(lights.IsShown, Is.False, "No count over him behind the result screen.");
            // docs/83 group 1: the result screen names the bell's toll (his is the bell's), not the enemy whose hit came last.
            NewFloorsPlacedFlowTests.AssertHazardCause(setup, "{0} fell to the bell's toll in {1}");
            LogAssert.NoUnexpectedReceived();
        }

        // Whether the running wave's front reaches the point within the next two frames, not yet this one.
        internal static bool FrontReachesNext(BellService bell, float x, float y)
        {
            BellClock clock = bell.Clock;
            return clock != null && clock.WaveRunning && BellRule.Reach(bell.Hall, clock.Front, x, y) == BellReach.Ahead &&
                   BellRule.Reach(bell.Hall, clock.Front + 2f * BellRule.WaveSpeed * Step, x, y) != BellReach.Ahead;
        }

        // The hero's health taken down to left by a blow with no attacker (the killer telemetry names stays the last
        // hazard's or enemy's), through its armour.
        internal static void Wound(Health hero, float left)
        {
            if (hero.Current > left)
                hero.ApplyDamage(new DamageContext((hero.Current - left) / (1f - hero.State.DamageReduction)));
        }

        // The horde enemies within radius of a floor point felled (with no attacker), so none bites the hero in the frames
        // a test leaves it a hundredth of a point before a hazard's blow - the killer the run names must be the hazard's.
        internal static void ClearBiters(EncounterController encounter, float x, float y, float radius)
        {
            for (int i = 0; i < encounter.HordeEnemyCount; i++)
            {
                Health enemy = encounter.HordeEnemyAt(i);
                if (enemy == null || !enemy.IsAlive || !encounter.TryFloorPositionOf(enemy, out float ex, out float ey))
                    continue;
                if ((ex - x) * (ex - x) + (ey - y) * (ey - y) < radius * radius)
                    enemy.ApplyDamage(new DamageContext(enemy.Maximum * 10f));
            }
        }

        // The log's line holding the character at index.
        internal static string LineAt(string log, int index)
        {
            int start = log.LastIndexOf('\n', index) + 1, stop = log.IndexOf('\n', index);
            return log.Substring(start, (stop < 0 ? log.Length : stop) - start);
        }

        // ---- The frame ----------------------------------------------------------------------------------------------------

        // In his fight, with his downbeat's ring down, through his breath and while his wave runs: his count's frame, the
        // bell's (conducted), the mark's view, the dais's count and the lights over him allocate nothing.
        [UnityTest, Timeout(600000)]
        public IEnumerator AFrameInHisFightAllocatesNothing()
        {
            yield return LoadOnTheChoir();
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounter = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            BellService bell = setup.Bell;
            WardenSlamService warden = setup.Warden;
            var bellView = setup.GetComponent<BellView>();
            var slamView = setup.GetComponent<WardenSlamView>();
            var lights = setup.GetComponent<NineView>();
            yield return ToTheGate(setup, hero);
            Assert.That(encounter.GateBossDefinition.Id, Is.EqualTo(NineId));
            yield return FoundryRunDriver.Until(setup, hero, () => !encounter.IsRevealHeld, 30f);
            encounter.NewFloorSites.Entry(out float ex, out float ey);

            System.Action count = () => warden.StepFrame();
            System.Action bellFrame = () => { encounter.SkipFloorClock(1e-4f); bell.StepFrame(); };
            System.Action dais = () => bellView.Refresh(Step);
            System.Action mark = () => slamView.LateTick();
            System.Action over = () => lights.Refresh();
            var report = new System.Text.StringBuilder();
            int total = 0;

            void Measure(string moment)
            {
                foreach (var (name, action) in new[] { ("count", count), ("bell", bellFrame), ("dais", dais), ("mark", mark), ("lights", over) })
                {
                    action();
                    int allocations = Allocations(action);
                    report.Append(moment).Append(' ').Append(name).Append(' ').Append(allocations).Append("; ");
                    total += allocations;
                }
            }

            yield return HoldAt(setup, hero, ex, ey, () => warden.IsMarked, 60f);
            Assert.That(warden.IsMarked, Is.True);
            Measure("marked");
            yield return HoldAt(setup, hero, ex, ey, () => warden.Count.IsBreathing, 30f);
            Assert.That(warden.Count.IsBreathing, Is.True);
            Measure("breath");
            yield return HoldAt(setup, hero, ex, ey, () => bell.TollIsNine && bell.Clock.WaveRunning, 30f);
            Assert.That(bell.Clock.WaveRunning, Is.True, "His wave runs.");
            Measure("wave");
            TestContext.Out.WriteLine("GC.Alloc samples a call in Nine's fight: " + report);
            Assert.That(total, Is.Zero, report.ToString());
            LogAssert.NoUnexpectedReceived();
        }

        // GC.Alloc samples on this thread while the action runs, as NewFloorsPlacedFlowTests counts them.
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
