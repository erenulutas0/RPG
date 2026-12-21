using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Analytics;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;
using Cryptforge.Save;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Cryptforge.Tests
{
    // docs/75 section 12: a foundry climb killed below its first gate goes on with the build the gate left. The climb is
    // the shipped one (Gameplay.unity's own floor 1, the foundry's seven rooms and its pit), not a development floor: a
    // start-floor file is a chain of its own, and the resume refuses any floor but the scene's (CombatSetup.ResumeProblem,
    // EncounterController.ResolveStartFloor). Floor 1's clock starts past its gate's wait, as the shipped climb's test
    // starts it (FoundryDescentFlowTests), and the run's seed is FoundryRunDriver's.
    //
    // Before the gate the run takes a second weapon and a tome from bonus offers (RunState.GrantBonusUpgrade, the forge's
    // Temper's own grant), so the resume has more than ClimbCheckpointFlowTests' one hall weapon to carry: the loadout's
    // slots with their levels and stats, the tomes, the stat sheet, the pit's clock, the weapons the hero's attacker fires,
    // and the HUD's badges. The telemetry then reads run_resume under the run's own id, and no second run_start.
    //
    // docs/75 section 13: the recorder's counters (RunTelemetry.CaptureClimb) are the checkpoint's at the gate and are set
    // back on the resume, so the resumed part goes on counting the whole climb, and the second kill's run_interrupted
    // reads the climb's active time, not the resumed part's.
    public sealed class FoundryClimbResumeFlowTests
    {
        // The shipped floor 1's gate waits for its floor's clock (FloorDefinition.FoundryGateNotBeforeSeconds, 210 s);
        // started just past it, its cleared elite opens the gate at once.
        private const float PastFloorOnesGate = 215f;

        [UnitySetUp]
        public IEnumerator Begin()
        {
            TestProfile.Begin();
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator End()
        {
            Time.timeScale = 1f;
            Scene gameplay = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Foundry Climb Resume Cleanup"));
            yield return SceneManager.UnloadSceneAsync(gameplay);
            FoundryMap.OutworksChannelOpen = false;
            TestProfile.End();
        }

        // A killed app, as ClimbCheckpointFlowTests.KillTheApp: the scene goes without the run ending, and what only the
        // process held is lost - the map choice's request, a profile a save could not write, the arena's unsaved state and
        // the Outworks' channel. The profile's folder, its development files and the checkpoint stay on disk.
        private static IEnumerator KillTheApp()
        {
            Scene gameplay = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Foundry Climb Killed"));
            yield return SceneManager.UnloadSceneAsync(gameplay);
            RunStartRequest.Clear();
            RunCheckpointStore.ForgetRefused();
            UnsavedProfile.Clear();
            ArenaSaveStore.ForgetUnsaved();
            FoundryMap.OutworksChannelOpen = false;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator AKilledFoundryClimbGoesOnWithItsWeaponsTomesAndPit()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.ResumePath));
            File.WriteAllText(DevelopmentStart.ResumePath, "on");
            yield return FoundryRunDriver.Load(null, PastFloorOnesGate);
            CombatSetup setup = FoundryRunDriver.Setup;
            EncounterController encounters = setup.Encounters;
            Health hero = FoundryRunDriver.Hero;
            Assert.That(encounters.Floor.Id, Is.EqualTo("floor_ember_halls"), "The scene's own floor: the climb the game ships.");
            Assert.That(setup.Climb, Is.Not.Null, "resume.txt turns the checkpoint on.");
            Assert.That(setup.IsResumedClimb, Is.False);
            Assert.That(setup.Upgrades.IsCategoryMode, Is.True, "The foundry builds by category.");
            Assert.That(setup.Pit.Clock, Is.Not.Null, "The foundry's floor has its pit.");

            yield return TakeASecondWeaponAndATome(setup);

            // Floor 1 to its gate, the gate's wave felled and the opened gate walked out of (FoundryRunDriver.
            // ClearThroughTheGate, with room for the shipped floor's seven rooms).
            yield return FoundryRunDriver.Drive(setup, hero, () => encounters.GateBoss != null, 90f);
            PackTestUtility.KillWave(encounters);
            Assert.That(encounters.IsGateExitOpen, Is.True, "Floor 1's gate opens as its wave falls.");
            yield return FoundryRunDriver.WalkOutOfTheGate(setup, hero);
            yield return FoundryRunDriver.UntilCheckpoint(setup, hero);
            // docs/75 section 15: the unlocks' feats so far and the skills' counts go down the gate too.
            setup.Feats.TookSlam();
            setup.Feats.Struck(HeroUnlock.StrikeKills);
            setup.Feats.FelledElite(1f);
            var skills = hero.GetComponent<AbilityController>();
            skills.RestoreClimb(new ClimbStateData.CountersData { dashesMade = 3, flareDealtBits = ClimbBits.Of(12.5f) });
            Assert.That(setup.Choices.TrySelect(setup.Choices.Current, FoundryRunDriver.CheckpointDescend), Is.True, "Descend.");

            // Read in the Descend's own frame: the checkpoint was written in it, and nothing has stepped since.
            Record atGate = Record.Of(setup);
            var feats = (setup.Feats.SlamsTaken, setup.Feats.ThreeKillStrikes, setup.Feats.SwiftElites);
            Assert.That(feats.SlamsTaken * feats.ThreeKillStrikes * feats.SwiftElites, Is.GreaterThan(0));
            Assert.That(atGate.Floor, Is.EqualTo(2));
            Assert.That(atGate.WeaponIds.Length, Is.GreaterThanOrEqualTo(2), "The climb carries two weapons or more.");
            Assert.That(atGate.TomesHeld, Is.GreaterThanOrEqualTo(1), "And a tome.");
            Assert.That(atGate.PitSeconds, Is.GreaterThan(0f), "Floor 1's fights ran the pit's clock.");
            atGate.AssertTheHeroFiresTheLoadout(setup, "At the gate");
            Assert.That(File.Exists(Path.Combine(TestProfile.Folder, RunCheckpointStore.FileName)), Is.True);
            // The run's telemetry counters in the same frame: floor 1 behind the climb, and the checkpoint keeps them.
            ClimbStateData.TelemetryData countersAtGate = Counters(setup);
            Assert.That(countersAtGate.held, Is.True, "The recorder is recording at the gate.");
            Assert.That(countersAtGate.floorsCompleted, Is.EqualTo(1), "Floor 1's floor_complete is counted.");
            Assert.That(countersAtGate.roomsCompleted, Is.GreaterThan(0), "Floor 1's rooms are counted.");
            Assert.That(countersAtGate.kills, Is.GreaterThan(0), "Floor 1's kills are counted.");
            Assert.That(ClimbBits.Double(countersAtGate.activeBits), Is.GreaterThan(0d), "Floor 1's active time is counted.");
            Assert.That(setup.Climb.Load(out RunCheckpoint checkpoint), Is.EqualTo(CheckpointRead.Resumed));
            AssertCarried(countersAtGate, ClimbCheckpoints.StateOf(checkpoint.State).telemetry, 0d, "The checkpoint");
            yield return null;
            int profileGold = TestProfile.ReadSaved().Gold;
            Assert.That(profileGold, Is.EqualTo(setup.Profile.Gold), "The gate's deposit is on disk before the kill.");
            // The HUD's row as the gate left it (it refreshes on each pick, so it shows the build).
            string[] badgesAtGate = WeaponBadges(Object.FindFirstObjectByType<RunHud>().LoadoutBadges, atGate.WeaponIds.Length);
            string[] tomeBadgesAtGate = TomeBadges(Object.FindFirstObjectByType<RunHud>().LoadoutBadges);
            Assert.That(tomeBadgesAtGate.Length, Is.EqualTo(atGate.TomesHeld), "Every tome held is on the row before the kill.");

            yield return KillTheApp();
            yield return SceneManager.LoadSceneAsync(FoundryRunDriver.ScenePath);
            setup = FoundryRunDriver.Setup;
            encounters = setup.Encounters;

            // Read as the load returns, before the resumed floor has played a frame of its own.
            Assert.That(setup.IsResumedClimb, Is.True, "The climb resumes.");
            Record resumed = Record.Of(setup);
            atGate.AssertSame(resumed);
            resumed.AssertTheHeroFiresTheLoadout(setup, "Resumed");
            // The gate's counters are the resumed recorder's: nothing counted again from zero. The resumed floor's first frame
            // may already have added its seconds.
            AssertCarried(countersAtGate, Counters(setup), 2d * Time.maximumDeltaTime, "Resumed");
            Assert.That(setup.RunId, Is.EqualTo(atGate.RunId), "The run keeps its id.");
            Assert.That((setup.Feats.SlamsTaken, setup.Feats.ThreeKillStrikes, setup.Feats.SwiftElites), Is.EqualTo(feats), "The unlocks' feats.");
            skills = FoundryRunDriver.Hero.GetComponent<AbilityController>();
            Assert.That((skills.DashesMade, skills.FlareDealt), Is.EqualTo((3, 12.5f)), "What the skills did, for run_end.");
            Assert.That(setup.Profile.Gold, Is.EqualTo(profileGold), "Nothing was deposited again on the resume.");
            FoundryRunDriver.HoldHero();
            hero = FoundryRunDriver.Hero;

            // The views read the run in Start (docs/75 section 11): the HUD's row shows the restored weapons and tomes.
            yield return null;
            LoadoutBadgesView badges = Object.FindFirstObjectByType<RunHud>().LoadoutBadges;
            Assert.That(badges, Is.Not.Null, "The resumed foundry run builds the loadout row.");
            Assert.That(badges.ShownWeaponBadges, Is.EqualTo(atGate.WeaponIds.Length), "A badge for every weapon restored.");
            Assert.That(WeaponBadges(badges, atGate.WeaponIds.Length), Is.EqualTo(badgesAtGate),
                "Each weapon's badge as the gate left it: its name and its level.");
            // The tomes' row is drawn in the order they were taken, which the checkpoint does not keep: the same badges,
            // in the catalogue's order after a resume (docs/75 section 12).
            Assert.That(TomeBadges(badges), Is.EquivalentTo(tomeBadgesAtGate), "A badge for every tome restored, at its level.");
            Assert.That(encounters.IsFirstEncounterPending, Is.False, "The resumed floor's first encounter has begun.");
            Assert.That(setup.Profile.Gold, Is.EqualTo(profileGold));
            Assert.That(TestProfile.ReadSaved().Gold, Is.EqualTo(profileGold), "The profile's gold is unchanged on disk.");

            // The floor below is logged as usual: its first room, then the kill's run_interrupted, under the run's id.
            yield return FoundryRunDriver.Until(setup, hero, () => encounters.RoomNumber >= 1, 10f);
            Assert.That(encounters.RoomNumber, Is.GreaterThanOrEqualTo(1), "Floor 2's first room has begun.");
            yield return KillTheApp();
            AssertTheResumedRunIsLogged(TelemetryFlowTests.ReadLog(), atGate, ClimbBits.Double(countersAtGate.activeBits));
        }

        // The scene's recorder's counters as they stand (RunTelemetryBridge.CaptureClimb, what the checkpoint writes).
        private static ClimbStateData.TelemetryData Counters(CombatSetup setup)
        {
            var bridge = setup.GetComponent<RunTelemetryBridge>();
            Assert.That(bridge, Is.Not.Null, "The scene records its run.");
            return bridge.CaptureClimb();
        }

        // Every count as the gate left it; the times not below the gate's, the active time at most later seconds ahead.
        private static void AssertCarried(ClimbStateData.TelemetryData gate, ClimbStateData.TelemetryData now, double later, string what)
        {
            Assert.That(now.held, Is.True, what + ": held.");
            Assert.That((now.kills, now.floorsCompleted, now.roomsCompleted, now.floorRoomsCompleted, now.hordeKills),
                Is.EqualTo((gate.kills, gate.floorsCompleted, gate.roomsCompleted, gate.floorRoomsCompleted, gate.hordeKills)),
                what + ": kills, floors, rooms, the floor's rooms, horde kills.");
            Assert.That((now.burnSeen, now.burnKills, now.burnSpreads, now.bleedsOpened, now.bleedKills, now.dashTurned, now.dashSlamsTurned),
                Is.EqualTo((gate.burnSeen, gate.burnKills, gate.burnSpreads, gate.bleedsOpened, gate.bleedKills, gate.dashTurned,
                    gate.dashSlamsTurned)), what + ": the burn's, the bleed's and the dash's counts.");
            Assert.That(now.skillUses, Is.EqualTo(gate.skillUses), what + ": each skill's uses.");
            Assert.That((now.lifetimeRunKnown, now.lifetimeRun), Is.EqualTo((gate.lifetimeRunKnown, gate.lifetimeRun)),
                what + ": the install's run (first_death's lifetime_run).");
            double active = ClimbBits.Double(gate.activeBits);
            Assert.That(ClimbBits.Double(now.activeBits), Is.InRange(active, active + later), what + ": the run's active seconds.");
            Assert.That(ClimbBits.Double(now.choiceBits), Is.GreaterThanOrEqualTo(ClimbBits.Double(gate.choiceBits)), what + ": choice seconds.");
            Assert.That(ClimbBits.Double(now.pauseBits), Is.GreaterThanOrEqualTo(ClimbBits.Double(gate.pauseBits)), what + ": pause seconds.");
            Assert.That(ClimbBits.Double(now.floorChoiceBits), Is.GreaterThanOrEqualTo(ClimbBits.Double(gate.floorChoiceBits)),
                what + ": the floor's choice seconds (the gate's own).");
        }

        // Bonus offers (the forge's Temper grants one the same way) until the run holds a second weapon and a tome: a new
        // weapon's card while it holds one weapon, a new tome's while it holds none, otherwise the first card.
        private static IEnumerator TakeASecondWeaponAndATome(CombatSetup setup)
        {
            UpgradeService upgrades = setup.Upgrades;
            for (int i = 0; i < 60 && (upgrades.Loadout.Count < 2 || upgrades.TomesHeld < 1); i++)
            {
                if (upgrades.CurrentOffer == null)
                    setup.Run.GrantBonusUpgrade();
                yield return null;
                UpgradeOffer offer = upgrades.CurrentOffer;
                ChoicePrompt prompt = setup.Choices.Current;
                if (offer == null || prompt == null || prompt.Kind != ChoiceKind.Upgrade)
                    continue;
                int slot = 0;
                OfferCategory wanted = upgrades.Loadout.Count < 2 ? OfferCategory.NewWeapon
                    : upgrades.TomesHeld < 1 ? OfferCategory.NewTome : OfferCategory.General;
                for (int c = 0; c < offer.Choices.Count; c++)
                    if (offer.Choices[c].Category == wanted)
                    {
                        slot = c;
                        break;
                    }
                Assert.That(setup.Choices.TrySelect(prompt, slot), Is.True);
            }
            Assert.That(upgrades.Loadout.Count, Is.GreaterThanOrEqualTo(2), "A new weapon came within sixty offers.");
            Assert.That(upgrades.TomesHeld, Is.GreaterThanOrEqualTo(1), "A tome came within sixty offers.");
            FoundryRunDriver.Keep(setup, FoundryRunDriver.Hero);
        }

        private static string[] WeaponBadges(LoadoutBadgesView badges, int count)
        {
            Assert.That(badges, Is.Not.Null, "The foundry's HUD shows the loadout's row.");
            var texts = new string[count];
            for (int i = 0; i < count; i++)
                texts[i] = badges.WeaponBadgeText(i);
            return texts;
        }

        private static string[] TomeBadges(LoadoutBadgesView badges)
        {
            var texts = new string[badges.ShownTomeBadges];
            for (int i = 0; i < texts.Length; i++)
                texts[i] = badges.TomeBadgeText(i);
            return texts;
        }

        // docs/75 section 12: one run_start for the run's id (the first scene's), its run_interrupted at the kill, then
        // run_resume under the same id at floor 2 with the climb's floor, hero, seed and tier, then the floor below's lines
        // under it, closed by the second kill's run_interrupted. No second run_start for the id.
        // docs/75 section 13: the second kill's run_interrupted reads the climb's active seconds, the gate's among them.
        private static void AssertTheResumedRunIsLogged(List<TelemetryFlowTests.Line> log, Record atGate, double activeAtGate)
        {
            string runId = atGate.RunId;
            int starts = 0, resumes = 0, interrupted = 0;
            int resumeAt = -1;
            for (int i = 0; i < log.Count; i++)
            {
                TelemetryFlowTests.Line line = log[i];
                if (line.Run != runId)
                    continue;
                if (line.Event == "run_start")
                    starts++;
                else if (line.Event == "run_resume")
                {
                    resumes++;
                    resumeAt = i;
                    Assert.That(interrupted, Is.EqualTo(1), "run_resume follows the killed scene's run_interrupted.");
                }
                else if (line.Event == "run_interrupted")
                    interrupted++;
            }
            Assert.That(starts, Is.EqualTo(1), "The resumed run writes no second run_start.");
            Assert.That(resumes, Is.EqualTo(1), "One run_resume.");
            Assert.That(interrupted, Is.EqualTo(2), "Each kill closes the part it interrupted.");

            TelemetryFlowTests.Line resume = log[resumeAt];
            Assert.That(resume.Number("floor_index"), Is.EqualTo(2), resume.Raw);
            Assert.That(resume.Number("start_floor"), Is.EqualTo(1), resume.Raw);
            Assert.That(resume.Text("hero_id"), Is.EqualTo(atGate.HeroId), resume.Raw);
            Assert.That(resume.Number("seed"), Is.EqualTo(atGate.Seed), resume.Raw);
            Assert.That(resume.Text("tier"), Is.EqualTo(DifficultyTiers.Id(atGate.Tier)), resume.Raw);
            Assert.That(resume.Number("run_level"), Is.EqualTo(atGate.Level), resume.Raw);

            // From run_resume to the next run_interrupted, every line is the run's, and floor 2's first room is among them.
            bool floorTwoRoom = false;
            int at = resumeAt + 1;
            for (; at < log.Count && log[at].Event != "run_interrupted"; at++)
            {
                Assert.That(log[at].Run, Is.EqualTo(runId), "Lines after run_resume carry the run's id: " + log[at].Raw);
                Assert.That(log[at].Event, Is.Not.EqualTo("run_start"), log[at].Raw);
                floorTwoRoom |= log[at].Event == "room_start" && log[at].Number("floor_index") == 2;
            }
            Assert.That(at, Is.LessThan(log.Count), "The second kill closes the resumed part.");
            Assert.That(log[at].Run, Is.EqualTo(runId), log[at].Raw);
            Assert.That(floorTwoRoom, Is.True, "The floor below is logged as usual: its first room_start.");
            Assert.That(log[at].Number("active_sec"), Is.GreaterThanOrEqualTo(activeAtGate - .001),
                "The resumed part's run_interrupted counts the climb's time from its start: " + log[at].Raw);
        }

        // What the run holds, read the same way in the Descend's frame and as the resumed scene's load returns.
        private sealed class Record
        {
            public int Level, Experience, Gold, SecuredGold, BankDeposited, UpgradesApplied, BonusUpgrades, Seed, Floor;
            public int TomesHeld;
            public float MaximumHealth, Health, PitSeconds;
            public string HeroId, RunId;
            public DifficultyTier Tier;
            public string[] WeaponIds;
            public int[] WeaponLevels;
            public float[] WeaponStats;
            public int[] TomeLevels;
            public float[] HeroStats;

            public static Record Of(CombatSetup setup)
            {
                Health hero = FoundryRunDriver.Hero;
                UpgradeService upgrades = setup.Upgrades;
                WeaponLoadout loadout = upgrades.Loadout;
                var record = new Record
                {
                    Level = setup.Run.Level,
                    Experience = setup.Run.Experience,
                    Gold = setup.Run.Gold,
                    SecuredGold = setup.Run.SecuredGold,
                    BankDeposited = setup.Bank.Deposited,
                    UpgradesApplied = setup.Run.UpgradesApplied,
                    BonusUpgrades = setup.Run.BonusUpgrades,
                    Seed = setup.Run.Seed,
                    Floor = setup.Encounters.FloorNumber,
                    TomesHeld = upgrades.TomesHeld,
                    MaximumHealth = hero.Maximum,
                    Health = hero.Current,
                    PitSeconds = setup.Pit.Clock.Seconds,
                    HeroId = setup.Hero.Id,
                    RunId = setup.RunId,
                    Tier = setup.Tier,
                    WeaponIds = new string[loadout.Count],
                    WeaponLevels = new int[loadout.Count],
                    WeaponStats = new float[loadout.Count * 4],
                    TomeLevels = new int[upgrades.Tomes.Count],
                    HeroStats = new[]
                    {
                        setup.HeroStats.MaxHealth, setup.HeroStats.Armor, setup.HeroStats.MoveSpeed, setup.HeroStats.StaminaBar,
                        setup.HeroStats.Luck, setup.HeroStats.Difficulty, setup.HeroStats.GuardArmor
                    }
                };
                for (int i = 0; i < loadout.Count; i++)
                {
                    WeaponLoadout.Slot slot = loadout.At(i);
                    record.WeaponIds[i] = slot.WeaponId;
                    record.WeaponLevels[i] = slot.Level;
                    record.WeaponStats[i * 4] = slot.Runtime.Damage;
                    record.WeaponStats[i * 4 + 1] = slot.Runtime.Interval;
                    record.WeaponStats[i * 4 + 2] = slot.Runtime.Range;
                    record.WeaponStats[i * 4 + 3] = slot.Runtime.CritChance;
                }
                for (int i = 0; i < upgrades.Tomes.Count; i++)
                    record.TomeLevels[i] = upgrades.TomeLevel(upgrades.Tomes[i].Id);
                return record;
            }

            // The weapons the hero swings are the loadout's own runtimes, slot by slot: the restore announced each weapon
            // picked up (UpgradeService.WeaponAcquired) to the hero's attacker, not only to the loadout.
            public void AssertTheHeroFiresTheLoadout(CombatSetup setup, string when)
            {
                AttackController attack = FoundryRunDriver.Hero.GetComponent<AttackController>();
                WeaponLoadout loadout = setup.Upgrades.Loadout;
                Assert.That(attack.WeaponCount, Is.EqualTo(loadout.Count), when + ": the hero fires every weapon it holds.");
                for (int i = 0; i < loadout.Count; i++)
                    Assert.That(ReferenceEquals(attack.WeaponAt(i), loadout.At(i).Runtime), Is.True,
                        $"{when}: slot {i} ({loadout.At(i).WeaponId}) is the weapon the hero swings.");
            }

            // Exactly: the restore sets the sums back by their bits and recomputes them through the same body. The pit's
            // clock may have run a frame of the resumed floor's first wave as the load returns.
            public void AssertSame(Record resumed)
            {
                Assert.That(resumed.HeroId, Is.EqualTo(HeroId), "hero");
                Assert.That(resumed.Tier, Is.EqualTo(Tier), "tier");
                Assert.That(resumed.Seed, Is.EqualTo(Seed), "seed");
                Assert.That(resumed.Floor, Is.EqualTo(Floor), "floor");
                Assert.That(resumed.Level, Is.EqualTo(Level), "level");
                Assert.That(resumed.Experience, Is.EqualTo(Experience), "experience");
                Assert.That(resumed.Gold, Is.EqualTo(Gold), "gold");
                Assert.That(resumed.SecuredGold, Is.EqualTo(SecuredGold), "secured gold");
                Assert.That(resumed.BankDeposited, Is.EqualTo(BankDeposited), "bank deposited");
                Assert.That(resumed.UpgradesApplied, Is.EqualTo(UpgradesApplied), "upgrades applied");
                Assert.That(resumed.BonusUpgrades, Is.EqualTo(BonusUpgrades), "bonus upgrades");
                Assert.That(resumed.MaximumHealth, Is.EqualTo(MaximumHealth), "maximum health");
                Assert.That(resumed.Health, Is.EqualTo(Health), "health");
                Assert.That(resumed.HeroStats, Is.EqualTo(HeroStats), "hero stats");
                Assert.That(resumed.WeaponIds, Is.EqualTo(WeaponIds), "weapon ids");
                Assert.That(resumed.WeaponLevels, Is.EqualTo(WeaponLevels), "weapon levels");
                Assert.That(resumed.WeaponStats, Is.EqualTo(WeaponStats), "weapon stats (damage, interval, range, crit chance)");
                Assert.That(resumed.TomesHeld, Is.EqualTo(TomesHeld), "tomes held");
                Assert.That(resumed.TomeLevels, Is.EqualTo(TomeLevels), "tome levels");
                Assert.That(resumed.PitSeconds, Is.InRange(PitSeconds, PitSeconds + 2f * Time.maximumDeltaTime), "the pit's clock");
            }
        }
    }
}
