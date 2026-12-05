using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Analytics;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Content;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/65 step B4b behind development/open-map.txt: the open phase played on the owner's layout A (OpenPhase, one a run on
    // the run's map) - its clock and the HUD's count to the Bell, the edge marks, an anvil's capture into a card offer, the
    // chests paid by their order, a crate's drops, the hall challenge's wave and its reward chest, the Keeper walking on and
    // its fall opening the stair, the Bell's swarm off the screen, and the stair held: the swap to the boss room - the court
    // the floor again with the hero at its origin, the jump refused, the forge, the Captain's post at its district (docs/65
    // 7.6) and then the Warden - its own work measured.
    // Nothing allocates a frame with the objectives live, and without the file the court plays as shipped.
    //
    // As OpenMapFlowTests: the stick is the test's (HeroMovementInput.TestTouches, ClockOverride), every frame a fixed 1/60 s
    // (Time.captureDeltaTime); the hero is carried to an objective (HeroMovementInput.PlaceAt) rather than walked, and the
    // phase's clock is moved on by a test hook (EncounterController.SkipOpenMapClock) rather than by real minutes.
    public sealed class OpenMapObjectivesFlowTests
    {
        private const float Step = 1f / 60f;

        [UnitySetUp] public IEnumerator Begin(){TestProfile.Begin();Time.timeScale=1;Time.captureDeltaTime=Step;yield return null;}
        [UnityTearDown] public IEnumerator End()
        {
            Time.captureDeltaTime=0f;Time.timeScale=1;var old=SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Open map objectives cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);TestProfile.End();
            Assert.That(FoundrySurface.IsOpenMapInPlay,Is.False,"The open map goes with its scene.");
        }

        // The shipped floor 1 on the foundry with open-map.txt holding the layout (none: no file); the hero strikes nothing,
        // and the stick is the test's.
        private static IEnumerator Load(string layout="A")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.OpenMapPath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath,"foundry");
            if(layout!=null)File.WriteAllText(DevelopmentStart.OpenMapPath,layout);
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");yield return null;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            movement.GetComponent<AttackController>().enabled=false;
            movement.enabled=true;
            movement.ClockOverride=()=>Time.time;
            movement.TestTouches=new List<Touch>();
        }

        // One frame, the hero healed so the horde never ends a test.
        private static IEnumerator Frame(HeroMovementInput movement)
        {
            movement.TestTouches.Clear();
            Health hero=movement.GetComponent<Health>();
            if(hero.IsAlive)hero.Heal(hero.Maximum);
            yield return null;
        }

        private static IEnumerator Frames(HeroMovementInput movement,int frames)
        {
            for(int i=0;i<frames;i++)yield return Frame(movement);
        }

        // Frames until the condition holds, at most limit; every open choice answered with its first slot when answer is set.
        private static IEnumerator Until(CombatSetup setup,HeroMovementInput movement,System.Func<bool> condition,int limit,
            bool answer=false)
        {
            for(int i=0;i<limit&&!condition();i++)
            {
                if(answer)Answer(setup);
                yield return Frame(movement);
            }
        }

        private static void Answer(CombatSetup setup)
        {
            for(int i=0;i<12&&setup.Choices.Current!=null&&setup.Choices.Current.Kind!=ChoiceKind.Checkpoint;i++)
                Assert.That(setup.Choices.TrySelect(setup.Choices.Current,0),Is.True);
        }

        private static string TelemetryText()
        {
            TelemetryRuntime.SessionFor(TelemetryLocation.Resolve()).Flush();
            var text=new System.Text.StringBuilder();
            string folder=TelemetryLocation.Resolve();
            if(Directory.Exists(folder))foreach(string file in Directory.GetFiles(folder,"*",SearchOption.AllDirectories))
                using(var reader=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)))text.Append(reader.ReadToEnd());
            return text.ToString();
        }

        // ---- Start to the swap ----------------------------------------------------------------------------------------------

        // Layout A from E: one phase on the run's map, its clock the floor's and the HUD counting to the Bell, the stair marked
        // from the start; the Bell (the clock moved on) opens the stair, its swarm walking in off the screen; held standing
        // still, the stair swaps the open map for the court in one frame - the hero at the court's origin, the court shown, the
        // open map dark, the jump refused and its cue dark - and the floor plays the forge, then the Warden out of the gate.
        [UnityTest, Timeout(150000)] public IEnumerator FromTheEntryThroughTheBellTheStairSwapsToTheBossRoom()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var seal=setup.GetComponent<ExitSealView>();
            var ready=setup.GetComponent<JumpReadyView>();
            var clock=Object.FindFirstObjectByType<FloorClockView>();
            OpenPhase phase=encounter.OpenPhase;
            Assert.That(phase,Is.Not.Null,"One open phase a run.");
            Assert.That(phase.Map,Is.SameAs(arena.OpenMap),"On the run's own map.");
            Assert.That(encounter.Leap,Is.Not.Null);
            Assert.That(encounter.Leap.Pads.Count,Is.EqualTo(1),"The layout's pad, not P0a's court pads.");
            Assert.That(movement.Leap,Is.SameAs(encounter.Leap),"The pad is the hero's walk's.");
            Assert.That(encounter.RoomCount,Is.EqualTo(3),"The rooms after the stair: the forge, the Captain's post and the boss's.");
            var view=setup.GetComponent<OpenMapObjectivesView>();
            Assert.That(view,Is.Not.Null);

            yield return Frames(movement,60);
            Assert.That(view.IsShown,Is.True,"The objectives are drawn.");
            Assert.That(view.MarksChosen,Is.InRange(2,OpenMapRun.MaxMarks));
            Assert.That(view.MarkAt(0).Kind,Is.EqualTo(OpenMapMarkKind.Stair),"The stair is marked from the start.");
            Assert.That(phase.Seconds,Is.GreaterThan(.9f),"The phase's clock runs.");
            Assert.That(encounter.FloorClockSeconds,Is.EqualTo(phase.Seconds).Within(.1f),"One clock for the floor.");
            Assert.That(encounter.HordeStateNow,Is.EqualTo(phase.HordeState),"The horde's state is the phase's.");
            Assert.That(clock.ShownText,Does.StartWith("Bell in"),"The HUD counts to the Bell.");
            Assert.That(encounter.IsJumpFloor&&encounter.IsPadFloor,Is.True);

            // The Bell: the stair opens for everyone and the swarm walks in off the screen.
            var bellSpots=new List<Vector4>();
            encounter.SwarmEnemySpawned+=slot=>
            {
                if(encounter.TryFloorPositionOf(encounter.WaveEnemyAt(slot),out float x,out float y))
                    bellSpots.Add(new Vector4(x,y,encounter.HeroFloorX,encounter.HeroFloorY));
            };
            encounter.SkipOpenMapClock(phase.BellSeconds-phase.Seconds+.05f);
            Assert.That(phase.BellRung,Is.True);
            Assert.That(encounter.IsStairOpen,Is.True,"The Bell opens the stair.");
            Assert.That(encounter.IsBellSwarm,Is.True);
            Assert.That(bellSpots.Count,Is.GreaterThan(0),"The swarm rises.");
            foreach(Vector4 spot in bellSpots)
                Assert.That(OpenMapNav.InView(spot.z,spot.w,spot.x,spot.y),Is.False,$"({spot.x}, {spot.y}): no pop-in in view.");
            yield return Frame(movement);
            yield return Frame(movement);
            Assert.That(clock.ShownText,Is.EqualTo("THE BELL - Reach the stair"));
            Assert.That(seal.IsVisible,Is.True,"The open stair's seal.");
            Assert.That(view.IsStairFlowing,Is.True,"Its light flows up.");

            // The stair held standing still: the swap.
            int swaps=0;BossSwap swap=default;
            encounter.OpenMapSwapped+=s=>{swaps++;swap=s;};
            movement.PlaceAt(phase.StairX,phase.StairY);
            yield return Until(setup,movement,()=>swaps>0,120);
            Assert.That(swaps,Is.EqualTo(1),"Held 0.7 s standing still, the stair swaps once.");
            Assert.That((swap.BellRung,swap.ByKey),Is.EqualTo((true,false)));
            TestContext.Out.WriteLine($"The swap's own work: {encounter.SwapMilliseconds:0.00} ms");
            Assert.That(encounter.SwapMilliseconds,Is.LessThan(50.0),"docs/65 8.1: the swap's frame under 50 ms in the Editor.");
            Assert.That(encounter.HasSwappedToBoss,Is.True);
            Assert.That((encounter.IsInOpenMap,encounter.IsJumpFloor,encounter.IsPadFloor,encounter.IsStairOpen),
                Is.EqualTo((false,false,false,false)));
            Assert.That(arena.OpenMap,Is.Null,"The court is the floor in play...");
            Assert.That(arena.IsOpenMapShown,Is.False);
            Assert.That(arena.Geometry.IsFoundry,Is.True);
            Assert.That(FoundrySurface.IsOpenMapInPlay,Is.False);
            Assert.That(arena.IsCourtShown,Is.True,"...shown again...");
            Assert.That(arena.OpenMapView.gameObject.activeSelf,Is.False,"...and the open map dark.");
            Assert.That((movement.Motion.X,movement.Motion.Y),Is.EqualTo((OpenPhaseRule.ArriveX,OpenPhaseRule.ArriveY)),
                "The hero stands at the court's origin.");
            Assert.That(movement.transform.position.x,Is.EqualTo(OpenPhaseRule.ArriveX).Within(1e-4f));
            Assert.That(ArenaFloor.FloorY(movement.transform.position.y),Is.EqualTo(OpenPhaseRule.ArriveY).Within(1e-4f));
            Assert.That(encounter.AliveEnemyCount,Is.Zero,"The Bell's swarm stayed on the open map.");
            Assert.That(encounter.HordeAliveCount,Is.Zero,"So did the horde's bodies...");
            Assert.That(encounter.IsHordeActive,Is.True,"...while its director walks on into the boss room...");
            Assert.That(encounter.FloorClockSeconds,Is.GreaterThanOrEqualTo(phase.BellSeconds),"...on the floor's clock.");
            Assert.That(encounter.CurrentRoom.Kind,Is.EqualTo(RoomKind.Forge),"The forge first.");
            Assert.That(encounter.IsInNonCombatRoom,Is.True);
            Assert.That(encounter.GateOpensIn,Is.Zero);

            // The jump is refused in the boss room, its cue dark and its view hidden.
            JumpRefusal refusal=JumpRefusal.None;
            encounter.Jump.Refused+=(source,why)=>refusal=why;
            Answer(setup);
            yield return Frame(movement);
            Assert.That(movement.TryJump(JumpSource.Button),Is.False);
            Assert.That(refusal,Is.EqualTo(JumpRefusal.NotOutworks),"No jump in the dungeon.");
            yield return Frame(movement);
            Assert.That(ready.IsLit,Is.False,"The ready cue is dark.");
            Assert.That(view.IsShown,Is.False,"The open map's marks are gone.");
            Assert.That(seal.IsVisible,Is.False);
            Assert.That(Object.FindFirstObjectByType<AltarView>().IsShown(0),Is.True,"The court's altars stand again.");

            // The forge's pick, then the Captain's post at its district (docs/65 7.6), then the Warden walks out of the gate,
            // which holds for no clock.
            yield return Until(setup,movement,()=>encounter.IsRoomSiteOpen,600,true);
            Assert.That(encounter.CurrentRoom.Kind,Is.EqualTo(RoomKind.Elite),"Then the Captain's post...");
            movement.PlaceAt(encounter.RoomSiteFloorX,encounter.RoomSiteFloorY);
            yield return Until(setup,movement,()=>encounter.EliteLeader!=null,120,true);
            Assert.That(encounter.EliteLeader,Is.Not.Null,"...its Captain on its district.");
            for(int i=0;i<encounter.WaveEnemyCount;i++)encounter.WaveEnemyAt(i).ApplyDamage(new DamageContext(10000000f));
            yield return Until(setup,movement,()=>encounter.CurrentRoom!=null&&encounter.CurrentRoom.Kind==RoomKind.Boss,600,true);
            Assert.That(encounter.CurrentRoom.Kind,Is.EqualTo(RoomKind.Boss),"Then the boss's room.");
            Assert.That(encounter.GateBoss,Is.Not.Null,"The Warden walks out of the gate.");
            Assert.That(encounter.IsHoldingForGate,Is.False);
            Assert.That(encounter.RoomNumber,Is.EqualTo(3));
            // The Warden's fall opens the gate, the way up, as shipped.
            yield return Until(setup,movement,()=>!encounter.IsRevealHeld,900,true);
            Assert.That(encounter.IsRevealHeld,Is.False,"The boss's reveal ends.");
            encounter.GateBoss.ApplyDamage(new DamageContext(10000000f));
            yield return null;Answer(setup);yield return null;Answer(setup);yield return null;
            Assert.That(encounter.IsFloorCleared,Is.True,"The Warden falls...");
            Assert.That(encounter.IsGateExitOpen,Is.True,"...and its gate is the way up.");
            string log=TelemetryText();
            Assert.That(log,Does.Contain("\"open_map_swap\""),"The swap is in the run's log...");
            Assert.That(log,Does.Contain("\"by\":\"bell\""));
            Assert.That(log,Does.Contain("\"step\":\"bell\""),"...after the Bell.");
            LogAssert.NoUnexpectedReceived();
        }

        // Layouts B and C swap the same way: the Bell, the stair held, the hero at the court's origin and the forge open.
        [UnityTest, Timeout(150000)] public IEnumerator TheStairSwapsOnBrokenSpine(){yield return SwapsOn("B");}
        [UnityTest, Timeout(150000)] public IEnumerator TheStairSwapsOnCrossScaffold(){yield return SwapsOn("C");}

        private static IEnumerator SwapsOn(string layout)
        {
            yield return Load(layout);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            OpenPhase phase=encounter.OpenPhase;
            Assert.That(encounter.OpenMapKey,Is.EqualTo(layout));
            yield return Frames(movement,10);
            encounter.SkipOpenMapClock(phase.BellSeconds-phase.Seconds+.05f);
            Assert.That(encounter.IsStairOpen,Is.True);
            int swaps=0;
            encounter.OpenMapSwapped+=s=>swaps++;
            movement.PlaceAt(phase.StairX,phase.StairY);
            yield return Until(setup,movement,()=>swaps>0,120);
            Assert.That(swaps,Is.EqualTo(1),layout+": the stair swaps.");
            TestContext.Out.WriteLine($"{layout}: the swap's own work {encounter.SwapMilliseconds:0.00} ms");
            Assert.That(encounter.SwapMilliseconds,Is.LessThan(50.0));
            Assert.That((movement.Motion.X,movement.Motion.Y),Is.EqualTo((OpenPhaseRule.ArriveX,OpenPhaseRule.ArriveY)));
            Assert.That((arena.OpenMap==null,arena.IsCourtShown,encounter.IsJumpFloor),Is.EqualTo((true,true,false)));
            Assert.That(encounter.CurrentRoom.Kind,Is.EqualTo(RoomKind.Forge));
            LogAssert.NoUnexpectedReceived();
        }

        // docs/65 7.6 (the owner's answer 1 of 2026-12-05): after the stair the court plays the forge, then its own first elite
        // room as today's floor 1 plays it - the Captain's post at its district, the horde pressing as behind its three halls,
        // its chest where and as shipped - and only then the Warden out of the gate; the swap's log line names the rooms.
        [UnityTest, Timeout(150000)] public IEnumerator AfterTheForgeTheCaptainsPostOpensAtItsDistrictThenTheWarden()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var spawner=Object.FindFirstObjectByType<ChestSpawner>();
            OpenPhase phase=encounter.OpenPhase;
            RoomDefinition[] shipped=EncounterController.FoundryRooms(encounter.Floor);
            Assert.That(shipped.Length,Is.EqualTo(7),"Today's floor 1: three halls, the forge, two posts, the Warden.");
            Assert.That(encounter.RoomCount,Is.EqualTo(3),"The forge, the Captain's post, the boss's.");
            yield return Frames(movement,10);
            encounter.SkipOpenMapClock(phase.BellSeconds-phase.Seconds+.05f);
            int swaps=0;
            encounter.OpenMapSwapped+=s=>swaps++;
            movement.PlaceAt(phase.StairX,phase.StairY);
            yield return Until(setup,movement,()=>swaps>0,120);
            Assert.That(swaps,Is.EqualTo(1));
            Assert.That(encounter.CurrentRoom,Is.SameAs(shipped[3]),"The forge first...");
            Assert.That(encounter.IsInNonCombatRoom,Is.True);

            // The forge's pick: the Captain's post opens at its own district and waits for the hero.
            yield return Until(setup,movement,()=>encounter.IsRoomSiteOpen,600,true);
            Assert.That(encounter.IsRoomSiteOpen,Is.True);
            Assert.That(encounter.CurrentRoom,Is.SameAs(shipped[4]),"...then today's first elite room, the Captain's post...");
            Assert.That(encounter.CurrentRoom.Kind,Is.EqualTo(RoomKind.Elite));
            Assert.That(encounter.RoomNumber,Is.EqualTo(2));
            FoundryMap.RoomSite(0,3,out float siteX,out float siteY);
            Assert.That((encounter.RoomSiteFloorX,encounter.RoomSiteFloorY),Is.EqualTo((siteX,siteY)),
                "...at its own district on today's floor 1, the fourth hall's.");
            yield return Frame(movement);
            yield return Frame(movement);
            Assert.That(encounter.HordeStateNow,Is.EqualTo(HordeState.Pressure),"The horde presses as behind three halls.");
            Assert.That(encounter.AliveEnemyCount,Is.Zero,"Nothing stands at the post before the hero comes.");

            // Reached, its wave walks on - the Captain an elite, its escort as authored - and its chest stands where today's
            // fifth room's does.
            movement.PlaceAt(siteX,siteY);
            yield return Until(setup,movement,()=>encounter.EliteLeader!=null,120,true);
            Assert.That(encounter.EliteLeader,Is.Not.Null,"The post's Captain walks on, an elite.");
            Assert.That(encounter.WaveEnemyCount,Is.EqualTo(shipped[4].WaveAt(0).EnemyCount),"Its wave as authored.");
            Assert.That(encounter.ChestRoomIndex,Is.EqualTo(4),"Its chest is today's fifth room's (a heal).");
            ChestRule.SpotFor(4,arena.Geometry,out float chestX,out float chestY);
            Assert.That((spawner.ChestFloorX,spawner.ChestFloorY),Is.EqualTo((chestX,chestY)));
            for(int i=0;i<encounter.WaveEnemyCount;i++)encounter.WaveEnemyAt(i).ApplyDamage(new DamageContext(10000000f));

            // Then the Warden walks out of the gate, its room the floor's last; the gate holds for no clock.
            yield return Until(setup,movement,()=>encounter.CurrentRoom!=null&&encounter.CurrentRoom.Kind==RoomKind.Boss,600,true);
            Assert.That(encounter.CurrentRoom,Is.SameAs(shipped[shipped.Length-1]),"Then the Warden's Crucible.");
            Assert.That(encounter.RoomNumber,Is.EqualTo(3));
            Assert.That(encounter.GateBoss,Is.Not.Null,"The Warden walks out of the gate.");
            Assert.That(encounter.IsHoldingForGate,Is.False);
            Assert.That(encounter.ChestRoomIndex,Is.EqualTo(shipped.Length-1),"Its chest as shipped (the seventh room's heal).");
            string log=TelemetryText();
            Assert.That(log,Does.Contain("\"rooms\":\"forge+elite+boss\""),"The swap names its rooms.");
            Assert.That(log,Does.Contain("\"hall_reached\""),"The post was walked to.");
            Assert.That(log,Does.Contain("\"room_kind\":\"elite\""));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The objectives -------------------------------------------------------------------------------------------------

        // Standing in an anvil's ring captures it into a card offer; staying at a chest opens it and pays by its order - a
        // heal, then gold; walking over a crate breaks it into its cluster of drops; each is in the run's log.
        [UnityTest, Timeout(150000)] public IEnumerator AnAnvilGivesTheCardAChestPaysAndACrateDrops()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var view=setup.GetComponent<OpenMapObjectivesView>();
            var spawner=Object.FindFirstObjectByType<ChestSpawner>();
            OpenPhase phase=encounter.OpenPhase;

            int captured=-1;encounter.AnvilCaptured+=anvil=>captured=anvil;
            int bonus=setup.Run.BonusUpgrades;
            AnvilField anvils=phase.Anvils;
            movement.PlaceAt(anvils.XOf(0),anvils.YOf(0));
            yield return Frames(movement,90);
            Assert.That(anvils.Standing,Is.EqualTo(0),"The hero stands in its ring.");
            Assert.That(view.ShownAnvilCharge(0),Is.GreaterThan(0f),"Its charge shows.");
            yield return Until(setup,movement,()=>captured>=0,600);
            Assert.That(captured,Is.EqualTo(0),"The anvil is captured.");
            Assert.That(setup.Run.BonusUpgrades,Is.EqualTo(bonus+1),"Its capture is a card offer.");
            yield return null;
            Assert.That(setup.Choices.Current,Is.Not.Null);
            Assert.That(setup.Choices.Current.Kind,Is.EqualTo(ChoiceKind.Upgrade),"The level-up's card panel opens.");
            Assert.That(view.IsAnvilTakenShown(0),Is.True,"A captured anvil shows its ring and tick.");
            Answer(setup);

            var rewards=new List<ChestReward>();
            spawner.Opened+=(reward,position)=>rewards.Add(reward);
            ChestField chests=phase.Chests;
            movement.PlaceAt(chests.XOf(0),chests.YOf(0));
            yield return Until(setup,movement,()=>chests.IsOpen(0),120,true);
            Assert.That(chests.IsOpen(0),Is.True,"Staying 0.65 s at a chest opens it.");
            Assert.That(rewards.Count,Is.EqualTo(1));
            Assert.That(rewards[0].Kind,Is.EqualTo(ChestRewardKind.Heal),"The first chest opened heals.");
            int gold=setup.Run.Gold;
            movement.PlaceAt(chests.XOf(1),chests.YOf(1));
            yield return Until(setup,movement,()=>chests.IsOpen(1),120,true);
            Assert.That(rewards.Count,Is.EqualTo(2));
            Assert.That(rewards[1].Kind,Is.EqualTo(ChestRewardKind.Gold),"The second pays gold.");
            FloorModifierDefinition modifier=encounter.Floor.Modifier;
            Assert.That(setup.Run.Gold-gold,Is.EqualTo(FloorScaling.Gold(ChestRule.GoldReward,modifier!=null?modifier.GoldPercent:0f,encounter.Tier)));
            Assert.That(spawner.OpenMapChestsOpened,Is.EqualTo(2));
            yield return Frame(movement);
            Assert.That(view.IsChestOpenShown(0)&&view.IsChestOpenShown(1),Is.True,"An opened chest shows its lid thrown back.");

            int dropped=0;
            setup.Drops.Dropped+=drop=>dropped++;
            CacheField crates=phase.Crates;
            int crate=-1;
            for(int i=0;i<crates.Count&&crate<0;i++)if(!crates.IsBroken(i))crate=i;
            movement.PlaceAt(crates.XOf(crate),crates.YOf(crate));
            yield return Frame(movement);
            yield return Frame(movement);
            Assert.That(crates.IsBroken(crate),Is.True,"Walked over, a crate breaks.");
            Assert.That(dropped,Is.GreaterThanOrEqualTo(crates.Drops),"Its cluster lies on the ground.");
            Assert.That(view.IsCrateBrokenShown(crate),Is.True,"Its rubble shows.");
            string log=TelemetryText();
            Assert.That(log,Does.Contain("\"step\":\"anvil\""));
            Assert.That(log,Does.Contain("\"step\":\"chest\""));
            Assert.That(log,Does.Contain("\"step\":\"crate\""));
            Assert.That(log,Does.Contain("\"chest_opened\""));
            LogAssert.NoUnexpectedReceived();
        }

        // The Keeper walks on at its time (1:45 since B6) at its start stop, its arrival lit and its lantern under it, the second edge mark while
        // it stands; the hall challenge is sealed meanwhile. Its Captain's fall hands over the key: the stair opens before the
        // Bell, the key's ring where it fell.
        [UnityTest, Timeout(150000)] public IEnumerator TheKeeperWalksOnAndItsFallOpensTheStair()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var view=setup.GetComponent<OpenMapObjectivesView>();
            var seal=setup.GetComponent<ExitSealView>();
            OpenPhase phase=encounter.OpenPhase;
            Assert.That(encounter.IsStairOpen,Is.False,"The stair is sealed.");
            encounter.SkipOpenMapClock(phase.KeeperSeconds-phase.Seconds+.05f);
            Assert.That(phase.Keeper,Is.EqualTo(KeeperState.Patrolling),"The Keeper walks on at its time.");
            Health keeper=encounter.KeeperLeader;
            Assert.That(keeper,Is.Not.Null);
            Assert.That(encounter.OutworksKindOf(keeper),Is.EqualTo("keeper"));
            Assert.That(encounter.EliteLeader,Is.SameAs(keeper),"Its Captain is the elite room's.");
            Assert.That(encounter.AliveEnemyCount,Is.GreaterThan(1),"It walks with its escort.");
            Assert.That(phase.ChallengeSealed,Is.True,"The challenge is sealed while it stands.");
            yield return Frame(movement);
            yield return Frame(movement);
            Assert.That(view.IsLanternShown,Is.True,"Its lantern marks it.");
            Assert.That(view.IsArrivalShown,Is.True,"Its arrival's light rises.");
            Assert.That(view.MarksChosen,Is.GreaterThanOrEqualTo(2));
            Assert.That(view.MarkAt(1).Kind,Is.EqualTo(OpenMapMarkKind.Keeper),"The second mark while it stands.");
            yield return Frames(movement,30);
            Assert.That(encounter.KeeperLeader,Is.SameAs(keeper),"It still stands, walking its loop.");

            keeper.ApplyDamage(new DamageContext(10000000f));
            yield return null;
            Assert.That(phase.Keeper,Is.EqualTo(KeeperState.Fallen));
            Assert.That(phase.KeyHeld,Is.True,"Its fall hands over the key.");
            Assert.That(encounter.IsStairOpen,Is.True,"The key opens the stair before the Bell.");
            Assert.That(phase.BellRung,Is.False);
            yield return Frame(movement);
            yield return Frame(movement);
            Assert.That(seal.IsVisible,Is.True,"The open stair's seal.");
            Assert.That(view.IsKeyShown,Is.True,"The key's ring where it fell.");
            string log=TelemetryText();
            Assert.That(log,Does.Contain("\"step\":\"keeper_arrived\""));
            Assert.That(log,Does.Contain("\"step\":\"keeper_fell\""));
            Assert.That(log,Does.Contain("\"step\":\"stair_open\""));
            LogAssert.NoUnexpectedReceived();
        }

        // docs/65 B6, the lead's calls (a) and (b) in the scene: leaving by the key before the Bell, the swap pays the stair's
        // top-up (OpenPhaseRule.StairTopUp for the seconds left to the Bell, the simulation's body) into the run, and the open
        // floor's forge offers its Mend at the open floor's share (OpenPhaseRule.ForgeOptionOnOpenFloor), not Forge_Mend's.
        [UnityTest, Timeout(150000)] public IEnumerator TheKeysEarlyExitPaysItsTopUpAndTheForgeMendsTheOpenFloorsShare()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            OpenPhase phase=encounter.OpenPhase;
            encounter.SkipOpenMapClock(phase.KeeperSeconds-phase.Seconds+.05f);
            Health keeper=encounter.KeeperLeader;
            Assert.That(keeper,Is.Not.Null);
            keeper.ApplyDamage(new DamageContext(10000000f));
            yield return null;
            Assert.That(phase.KeyHeld&&!phase.BellRung,Is.True,"The key before the Bell.");
            int before=setup.Run.Experience;
            int swaps=0;BossSwap swap=default;
            encounter.OpenMapSwapped+=s=>{swaps++;swap=s;};
            movement.PlaceAt(phase.StairX,phase.StairY);
            yield return Until(setup,movement,()=>swaps>0,120);
            Assert.That(swaps,Is.EqualTo(1));
            Assert.That(swap.ByKey,Is.True);
            Assert.That(swap.TopUpExperience,
                Is.EqualTo(OpenPhaseRule.StairTopUp(phase.Levers.BellSeconds-swap.Seconds,phase.Levers.StairTopUpPerSecond)));
            Assert.That(swap.TopUpExperience,Is.GreaterThan(0),"About 70 s left to the Bell pay the scene's rate.");
            Assert.That(setup.Run.Experience,Is.GreaterThanOrEqualTo(before+swap.TopUpExperience),
                "The top-up is the run's (beside the Keeper's drops swept to the hero).");
            Assert.That(encounter.CurrentRoom.Kind,Is.EqualTo(RoomKind.Forge));
            ForgeOffer offer=setup.Forge.CurrentOffer;
            Assert.That(offer,Is.Not.Null,"The forge's choice is open.");
            bool mended=false;
            foreach(ForgeOption option in offer.Choices)
                if(option.Effect==ForgeEffect.Heal)
                {
                    mended=true;
                    Assert.That(option.Amount,Is.EqualTo(OpenPhaseRule.ForgeMendFraction),"The open floor's Mend.");
                }
            Assert.That(mended,Is.True,"The forge offers its Mend.");
            Assert.That(TelemetryText(),Does.Contain("\"top_up\":"+swap.TopUpExperience));
            LogAssert.NoUnexpectedReceived();
        }

        // Staying in the W ring starts the floor's third hall's first wave round it; its clear leaves a chest at the ring,
        // which pays as the map's chests do.
        [UnityTest, Timeout(150000)] public IEnumerator TheHallChallengesClearLeavesAChestAtItsRing()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var view=setup.GetComponent<OpenMapObjectivesView>();
            var spawner=Object.FindFirstObjectByType<ChestSpawner>();
            OpenPhase phase=encounter.OpenPhase;
            HallChallenge challenge=phase.Challenge;
            Assert.That(challenge,Is.Not.Null,"Layout A has its W.");
            int layoutChests=phase.Chests.Count;
            movement.PlaceAt(challenge.X,challenge.Y);
            yield return Until(setup,movement,()=>encounter.IsChallengeStanding,150);
            Assert.That(challenge.State,Is.EqualTo(ChallengeState.Running),"Staying 1.5 s in the ring starts its wave.");
            int count=encounter.AliveEnemyCount;
            Assert.That(count,Is.EqualTo(4),"The Slag Gate's first wave: a Grunt, a Runner and two Cinder Mites.");
            for(int i=0;i<encounter.WaveEnemyCount;i++)
                Assert.That(encounter.OutworksKindOf(encounter.WaveEnemyAt(i)),Is.EqualTo("challenge"));
            yield return Frame(movement);
            Assert.That(view.IsChallengeRingShown,Is.True,"Its ring beats while the wave stands.");
            for(int i=0;i<encounter.WaveEnemyCount;i++)
                encounter.WaveEnemyAt(i).ApplyDamage(new DamageContext(10000000f));
            yield return null;
            Assert.That(challenge.State,Is.EqualTo(ChallengeState.Cleared));
            Assert.That(phase.ChallengeChest,Is.EqualTo(layoutChests),"Its reward: a chest at the ring.");
            yield return Frame(movement);
            Assert.That(view.ChestsDrawn,Is.EqualTo(layoutChests+1),"The reward chest is drawn.");
            movement.PlaceAt(phase.Chests.XOf(phase.ChallengeChest),phase.Chests.YOf(phase.ChallengeChest));
            yield return Until(setup,movement,()=>phase.Chests.IsOpen(phase.ChallengeChest),120,true);
            Assert.That(phase.Chests.IsOpen(phase.ChallengeChest),Is.True);
            Assert.That(spawner.OpenMapChestsOpened,Is.EqualTo(1),"It pays as the map's chests.");
            string log=TelemetryText();
            Assert.That(log,Does.Contain("\"step\":\"challenge_start\""));
            Assert.That(log,Does.Contain("\"step\":\"challenge_clear\""));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The frame ----------------------------------------------------------------------------------------------------

        // With the objectives live - the Keeper walking its loop, an anvil charging under the hero, the horde on the map - a
        // frame's own open-map work allocates nothing: the phase's step and its leash, the packs' walk (the Keeper's goal),
        // the objectives' marks and the three edge marks, the stair's seal - GC.Alloc samples on this thread.
        [UnityTest, Timeout(150000)] public IEnumerator TheOpenPhaseWithItsObjectivesLiveAllocatesNothing()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var view=setup.GetComponent<OpenMapObjectivesView>();
            var seal=setup.GetComponent<ExitSealView>();
            OpenPhase phase=encounter.OpenPhase;
            encounter.SkipOpenMapClock(phase.KeeperSeconds-phase.Seconds+.05f);
            Assert.That(encounter.KeeperLeader,Is.Not.Null,"The Keeper walks.");
            movement.PlaceAt(phase.Anvils.XOf(0),phase.Anvils.YOf(0));
            yield return Frames(movement,60);
            Assert.That(phase.Anvils.Standing,Is.EqualTo(0),"An anvil charges.");
            Assert.That(encounter.HordeAliveCount+encounter.AliveEnemyCount,Is.GreaterThan(0));
            System.Action tick=()=>encounter.TickOpenMap(1e-4f);
            System.Action packs=()=>encounter.MovePacksFor(1e-4f);
            System.Action marks=()=>view.Refresh();
            System.Action stair=()=>seal.Refresh();
            tick();packs();marks();stair();
            var report=new System.Text.StringBuilder();
            int total=0;
            foreach(var (name,action) in new[]{("phase",tick),("packs",packs),("marks",marks),("seal",stair)})
            {
                int count=Allocations(action);
                report.Append(name).Append(' ').Append(count).Append("; ");
                total+=count;
            }
            TestContext.Out.WriteLine("GC.Alloc samples a call with the objectives live: "+report);
            Assert.That(total,Is.Zero,report.ToString());
            LogAssert.NoUnexpectedReceived();
        }

        private static int Allocations(System.Action action)
        {
            Recorder recorder=Recorder.Get("GC.Alloc");
            recorder.enabled=false;
            recorder.FilterToCurrentThread();
            recorder.enabled=true;
            action();
            recorder.enabled=false;
            recorder.CollectFromAllThreads();
            return recorder.sampleBlockCount;
        }

        // ---- Without the file -------------------------------------------------------------------------------------------

        // No open-map.txt: no open phase, no objectives' view, no pad, the court's rooms as shipped (the first hall begun), the
        // HUD's floor clock and no open-map line in the run's log.
        [UnityTest, Timeout(90000)] public IEnumerator WithoutTheFileTheCourtPlaysAsShipped()
        {
            yield return Load(layout:null);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            yield return Frames(movement,30);
            Assert.That(encounter.OpenPhase,Is.Null);
            Assert.That((encounter.PlaysOpenMap,encounter.IsInOpenMap,encounter.HasSwappedToBoss,encounter.IsPadFloor,encounter.IsStairOpen),
                Is.EqualTo((false,false,false,false,false)));
            Assert.That(encounter.Leap,Is.Null);
            Assert.That(movement.Leap,Is.Null);
            Assert.That(setup.GetComponent<OpenMapObjectivesView>(),Is.Null);
            Assert.That(encounter.RoomNumber,Is.EqualTo(1),"The first hall, as shipped.");
            Assert.That(encounter.CurrentRoom.Kind,Is.EqualTo(RoomKind.Combat));
            Assert.That(encounter.RoomCount,Is.EqualTo(EncounterController.FoundryRooms(encounter.Floor).Length));
            Assert.That(Object.FindFirstObjectByType<FloorClockView>().ShownText,Does.Not.StartWith("Bell in"));
            Assert.That(setup.GetComponent<ExitSealView>().IsVisible,Is.False);
            Assert.That(Object.FindFirstObjectByType<ChestSpawner>().OpenMapChestsOpened,Is.Zero);
            Assert.That(TelemetryText(),Does.Not.Contain("open_map"));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
