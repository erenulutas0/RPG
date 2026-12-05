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
    // docs/65 step B4a behind development/open-map.txt: a run that begins on floor 1 of the foundry plays on the owner's open
    // map - layout A, Crane Way - in place of the court (and in place of P0a's Outworks, which the file takes precedence
    // over): the hero starts at E, its walk and every pack's ask the map (lava and walls hold them, ramps carry them), the
    // horde walks in off the screen by path, docs/62 section 13's double tap jumps the owner's chest gap into its pocket and
    // the ready cue lights as the charge comes back, and nothing allocates a frame. Without the file the court plays as
    // shipped.
    //
    // As OutworksJumpFlowTests: the legacy Input cannot be driven from a test, so touches are handed to the stick
    // (HeroMovementInput.TestTouches) on the game's clock (ClockOverride: Time.time), every frame a fixed 1/60 s
    // (Time.captureDeltaTime); "yield return null" resumes after every Update and before any LateUpdate, so a view drawn in its
    // LateUpdate shows an Update's change a frame later.
    public sealed class OpenMapFlowTests
    {
        private const float Step = 1f / 60f;

        [UnitySetUp] public IEnumerator Begin(){TestProfile.Begin();Time.timeScale=1;Time.captureDeltaTime=Step;yield return null;}
        [UnityTearDown] public IEnumerator End()
        {
            Time.captureDeltaTime=0f;Time.timeScale=1;var old=SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Open map cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);TestProfile.End();
            Assert.That(FoundrySurface.IsOpenMapInPlay,Is.False,"The open map goes with its scene.");
        }

        // The shipped floor 1 on the foundry with open-map.txt (and outworks.txt or jump-button.txt when asked); nothing strikes
        // but the horde's walk-ins, and the stick is the test's.
        private static IEnumerator Load(string layout="A",bool outworks=false,bool button=false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.OpenMapPath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath,"foundry");
            if(layout!=null)File.WriteAllText(DevelopmentStart.OpenMapPath,layout);
            if(outworks)File.WriteAllText(DevelopmentStart.OutworksPath,"on");
            if(button)File.WriteAllText(DevelopmentStart.JumpButtonPath,"on");
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");yield return null;
            // The hero strikes nothing, so the horde it meets stays standing.
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            movement.GetComponent<AttackController>().enabled=false;
            movement.enabled=true;
            movement.ClockOverride=()=>Time.time;
            movement.TestTouches=new List<Touch>();
        }

        private static Touch At(TouchPhase phase,Vector2 position)=>
            new Touch{fingerId=0,phase=phase,position=position,rawPosition=position,tapCount=1};

        // One frame with these touches on the screen (none: nothing), the hero healed so the horde never ends a test.
        private static IEnumerator Frame(HeroMovementInput movement,params Touch[] touches)
        {
            movement.TestTouches.Clear();
            movement.TestTouches.AddRange(touches);
            Health hero=movement.GetComponent<Health>();
            if(hero.IsAlive)hero.Heal(hero.Maximum);
            yield return null;
        }

        private static IEnumerator Frames(HeroMovementInput movement,int frames)
        {
            for(int i=0;i<frames;i++)yield return Frame(movement);
        }

        // A thumb's double tap in the screen's middle, as OutworksJumpFlowTests taps.
        private static IEnumerator DoubleTap(HeroMovementInput movement)
        {
            var at=new Vector2(Screen.width*.5f,Screen.height*.5f);
            yield return Frame(movement,At(TouchPhase.Began,at));
            yield return Frame(movement,At(TouchPhase.Ended,at));
            yield return Frame(movement);
            yield return Frame(movement,At(TouchPhase.Began,at));
            for(int i=0;i<3;i++)yield return Frame(movement,At(TouchPhase.Stationary,at));
            yield return Frame(movement,At(TouchPhase.Ended,at));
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

        // ---- The switch ---------------------------------------------------------------------------------------------------

        // "A" in open-map.txt, outworks.txt beside it: floor 1 begins on Crane Way at E - no Outworks, no channel, no hall - its
        // greybox built in chunks a few thousand vertices strong, the court built but hidden, the open map the floor in play
        // for the walk and for every lift; the horde walks in off the screen, on the map's own ground; run_start names the
        // layout.
        [UnityTest, Timeout(90000)] public IEnumerator TheSwitchStartsARunAtTheEntryOfLayoutA()
        {
            yield return Load("A",outworks:true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            Assert.That((encounter.PlaysOpenMap,encounter.OpenMapKey,encounter.IsInOpenMap),Is.EqualTo((true,"A",true)));
            Assert.That((encounter.PlaysOutworks,encounter.IsInOutworks,FoundryMap.OutworksChannelOpen),Is.EqualTo((false,false,false)),
                "open-map.txt takes precedence over outworks.txt.");
            Assert.That(encounter.Leap,Is.Not.Null,"docs/65 B4b: the layout's pad...");
            Assert.That(encounter.Leap.Pads,Is.Not.SameAs(PadSet.Court),"...not P0a's court pads.");
            Assert.That(setup.GetComponent<OutworksView>(),Is.Null);
            Assert.That(encounter.RoomNumber,Is.Zero,"No hall: the floor's rooms wait.");

            OpenMap map=arena.OpenMap;
            Assert.That(map,Is.Not.Null);
            Assert.That(map.Name,Is.EqualTo(OpenMapLayouts.CraneWay.Name));
            Assert.That(arena.Geometry.Map,Is.SameAs(map),"The floor in play is the open map.");
            Assert.That(arena.Geometry.IsFoundry,Is.False);
            Assert.That(arena.IsFoundryRegion,Is.True,"The court stays built, for the boss room the stair will lead to...");
            Assert.That(arena.IsCourtShown,Is.False,"...and hidden.");
            OpenMapStart.Entry(map,out float ex,out float ey);
            Assert.That((movement.Motion.X,movement.Motion.Y),Is.EqualTo((ex,ey)),"The hero starts at E.");
            Assert.That(movement.transform.position.x,Is.EqualTo(ex).Within(1e-4f));
            Assert.That(ArenaFloor.FloorY(movement.transform.position.y),Is.EqualTo(ey).Within(1e-4f));

            OpenMapView view=arena.OpenMapView;
            Assert.That(view,Is.Not.Null);
            Assert.That(view.RendererCount,Is.InRange(21,63),"Chunks of 12 x 12 cells, a renderer a layer.");
            Assert.That(view.VertexCount,Is.InRange(1000,9000),"A few thousand vertices (the court's floor: about 170,000).");
            Assert.That(view.LabelCount,Is.EqualTo(view.Plan.Labels.Count));
            foreach(MeshRenderer renderer in view.Renderers)
                Assert.That(renderer.bounds.size.x,Is.LessThanOrEqualTo(OpenMapGreybox.ChunkCells+5f),renderer.name+"'s bounds stay tight.");

            // The open map lifts every actor and the camera: S stands on level 2.
            int stair=map.SiteIndex(OpenMapSiteKind.Stair,1);
            Vector3 region=arena.transform.position;
            var atStair=new Vector3(map.Sites[stair].X,ArenaFloor.WorldY(map.Sites[stair].Y),0f)+region;
            Assert.That(FoundrySurface.IsOpenMapInPlay,Is.True);
            Assert.That(FoundrySurface.Lift(atStair,region),Is.EqualTo(2*OpenMap.LevelLift).Within(1e-4f));
            Assert.That(FoundrySurface.CourtLift(atStair,region),Is.EqualTo(FoundryMap.Height(atStair.x-region.x,(atStair.y-region.y)*2)),
                "The court's own features keep the court's ramp.");

            Assert.That(encounter.Jump,Is.Not.Null,"The open map jumps.");
            Assert.That(movement.Jump,Is.SameAs(encounter.Jump));
            Assert.That(setup.GetComponent<OpenMapRunView>(),Is.Not.Null);
            Assert.That(setup.GetComponent<JumpReadyView>(),Is.Not.Null);
            Assert.That(Object.FindFirstObjectByType<JumpButtonView>(),Is.Null,"No button without its file.");

            // The horde walks in off the screen, on the open map's ground, by path.
            var spawns=new List<Vector4>();
            encounter.HordeEnemySpawned+=slot=>
            {
                if(encounter.TryFloorPositionOf(encounter.HordeEnemyAt(slot),out float x,out float y))
                    spawns.Add(new Vector4(x,y,movement.Motion.X,movement.Motion.Y));
            };
            yield return Frames(movement,240);
            Assert.That(encounter.IsHordeActive,Is.True,"The floor's horde walks the open map from the first frame.");
            Assert.That(spawns.Count,Is.GreaterThan(0));
            foreach(Vector4 spawn in spawns)
            {
                Assert.That(OpenMapNav.InView(spawn.z,spawn.w,spawn.x,spawn.y),Is.False,$"({spawn.x}, {spawn.y}): no pop-in on ground in view.");
                Assert.That(map.Contains(spawn.x,spawn.y,HeroMotion.EdgeMargin),Is.True);
                Assert.That(map.Nav.PathUnits(spawn.x,spawn.y,spawn.z,spawn.w),Is.GreaterThanOrEqualTo(OpenMapNav.SpawnNear-1f),"Walked in from the ring by path.");
            }
            Assert.That(PitEruptionRuleIsIdle(setup),Is.True,"The court's pit does not run on the open map.");
            Assert.That(setup.Altars.Field!=null&&setup.Altars.IsActive,Is.True);
            Assert.That(Object.FindFirstObjectByType<AltarView>().IsShown(0),Is.False,"The court's altars are hidden.");
            Assert.That(TelemetryText(),Does.Contain("\"open_map\":\"A\""),"run_start names the layout.");
            LogAssert.NoUnexpectedReceived();
        }

        private static bool PitEruptionRuleIsIdle(CombatSetup setup)=>setup.Pit==null||!setup.Pit.IsRunning;

        // "B" plays Broken Spine.
        [UnityTest, Timeout(90000)] public IEnumerator TheSwitchNamesTheLayout()
        {
            yield return Load("B");
            var arena=Object.FindFirstObjectByType<ArenaView>();
            Assert.That(arena.OpenMap.Name,Is.EqualTo(OpenMapLayouts.BrokenSpine.Name));
            Assert.That(Object.FindFirstObjectByType<CombatSetup>().Encounters.OpenMapKey,Is.EqualTo("B"));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The walk -----------------------------------------------------------------------------------------------------

        // The hero walks the open map and its edges hold it: walked into a lava channel it stops a margin short of the lava;
        // into the entry lane's wall, a margin short of the wall; up ramp R5 it rises from level 0 to level 1 - lifted, and
        // the camera with it - never leaving the ground.
        [UnityTest, Timeout(90000)] public IEnumerator TheHeroWalksAndIsHeldByLavaAndWalls()
        {
            yield return Load();
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var follow=Camera.main.GetComponent<ArenaCameraFollow>();
            OpenMap map=arena.OpenMap;
            const float margin=HeroMotion.EdgeMargin;

            // The entry lane runs x -3 to 2: west into its wall.
            movement.Hold(Vector2.left);
            yield return Frames(movement,90);
            Assert.That(movement.Motion.X,Is.InRange(-3f+margin,-3f+margin+.15f),"Held by the lane's wall.");

            // Owner (15; 35), a lava cell between two level-1 floors: walked east into it from the west.
            int column=14,row=map.Rows-35;
            Assert.That(OpenMap.KindOf(map.Cell(column,row)),Is.EqualTo(OpenMapCell.Lava));
            float lavaWest=column+map.OriginX;
            movement.PlaceAt(lavaWest-2.5f,map.CentreY(row));
            movement.Hold(Vector2.right);
            yield return Frames(movement,90);
            Assert.That(movement.Motion.X,Is.InRange(lavaWest-margin-.15f,lavaWest-margin),"Held at the lava's edge.");
            Assert.That(map.Contains(movement.Motion.X,movement.Motion.Y,margin),Is.True);

            // Up ramp R5 (owner x 16-22, y 37-40) from level 0 to level 1.
            movement.PlaceAt(.5f,41.5f);
            Assert.That(map.Height(.5f,41.5f),Is.Zero);
            movement.Hold(Vector2.up);
            float lastHeight=0f;bool rising=false,grounded=true;
            for(int i=0;i<150;i++)
            {
                yield return Frame(movement);
                float height=map.Height(movement.Motion.X,movement.Motion.Y);
                rising|=height>0f&&height<OpenMap.LevelLift;
                Assert.That(height,Is.GreaterThanOrEqualTo(lastHeight-1e-5f),"The walk north only climbs.");
                lastHeight=height;
                grounded&=map.Contains(movement.Motion.X,movement.Motion.Y,margin);
            }
            movement.Release();
            Assert.That(rising,Is.True,"Up the ramp's slope...");
            Assert.That(lastHeight,Is.EqualTo(OpenMap.LevelLift).Within(1e-5f),"...onto level 1.");
            Assert.That(grounded,Is.True,"Never off the ground.");
            Vector3 hero=movement.transform.position;
            Assert.That(follow.Goal().y,Is.EqualTo(hero.y-follow.OffsetY+OpenMap.LevelLift).Within(1e-4f),"The camera is lifted with the ground.");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The horde ----------------------------------------------------------------------------------------------------

        // The hero stands on layout A's east terrace (level 1, owner (30; 30)), joined to the rest only by ramps R3 (up) and
        // R6 (down): every enemy that reaches it came by a ramp, none ever stands on lava or a wall, and none changes height
        // but up a ramp's slope.
        [UnityTest, Timeout(180000)] public IEnumerator EnemiesReachTheHeroByRampsNeverThroughLava()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            OpenMap map=arena.OpenMap;
            float hx=map.CentreX(29),hy=map.CentreY(map.Rows-30);
            movement.PlaceAt(hx,hy);
            Assert.That(map.Height(hx,hy),Is.EqualTo(OpenMap.LevelLift).Within(1e-5f));
            var lastHeight=new Dictionary<Health,float>();
            var onRamp=new HashSet<Health>();
            // A body walks in again from the pool (the leash, docs/65 3.4): its record starts over where it stands up.
            encounter.HordeEnemySpawned+=slot=>
            {
                Health body=encounter.HordeEnemyAt(slot);
                lastHeight.Remove(body);
                onRamp.Remove(body);
            };
            Health arrived=null;
            float deadline=Time.realtimeSinceStartup+150f;
            for(int frame=0;frame<3600&&arrived==null&&Time.realtimeSinceStartup<deadline;frame++)
            {
                yield return Frame(movement);
                for(int i=0;i<encounter.HordeEnemyCount;i++)
                {
                    Health enemy=encounter.HordeEnemyAt(i);
                    if(enemy==null||!enemy.IsAlive||!encounter.TryFloorPositionOf(enemy,out float x,out float y))
                        continue;
                    Assert.That(map.Contains(x,y,0f),Is.True,$"{enemy.name} at ({x}, {y}) stands on walkable ground.");
                    float height=map.Height(x,y);
                    if(OpenMap.KindOf(map.Cell(map.ColumnOf(x),map.RowOf(y)))==OpenMapCell.Ramp)onRamp.Add(enemy);
                    if(lastHeight.TryGetValue(enemy,out float before))
                        Assert.That(Mathf.Abs(height-before),Is.LessThan(.1f),$"{enemy.name} changes height only along a ramp.");
                    lastHeight[enemy]=height;
                    if(Mathf.Sqrt(ArenaFloor.FloorDistanceSquared(x,y,hx,hy))<=2.5f)
                        arrived=enemy;
                }
            }
            Assert.That(arrived,Is.Not.Null,"The horde reaches the hero.");
            Assert.That(onRamp.Contains(arrived),Is.True,"It came by a ramp: the terrace has no other way in.");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The jump -----------------------------------------------------------------------------------------------------

        // Layout A's chest gap, the owner's acceptance scene: walked south into the lip, the stick let go, a double tap jumps the
        // lava row into the chest's pocket - the body up off its shadow, dust where it lands - and the ready cue under the
        // hero's feet goes dark until the charge comes back 2.5 s after the landing, when it lights with a swell. The button's
        // file adds the button, shown on the open map.
        [UnityTest, Timeout(90000)] public IEnumerator ADoubleTapAcrossTheChestGapLandsInThePocket()
        {
            yield return Load(button:true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var run=setup.GetComponent<OpenMapRunView>();
            var ready=setup.GetComponent<JumpReadyView>();
            var button=Object.FindFirstObjectByType<JumpButtonView>();
            OpenMap map=arena.OpenMap;
            HeroJump jump=encounter.Jump;
            yield return Frame(movement);
            Assert.That(button,Is.Not.Null,"The button's file adds the button...");
            Assert.That(button.IsShown,Is.True,"...shown on the open map.");
            Assert.That(ready.IsLit,Is.True,"Ready at the start: the cue is lit.");
            Assert.That(ready.Renderer.sortingOrder,Is.EqualTo(arena.GroundEffectSortingOrder+1));

            OpenMapLayoutLip lip=OpenMapLayouts.CraneWay.Lips[0];
            int column=(lip.X0+lip.X1)/2-1,row=map.Rows-lip.Y;
            float lipEdge=row+map.OriginY;
            movement.PlaceAt(map.CentreX(column),lipEdge+1.5f);
            movement.Hold(Vector2.down);
            yield return Frames(movement,60);
            movement.Release();
            Assert.That(movement.Motion.Y,Is.InRange(lipEdge+HeroMotion.EdgeMargin,lipEdge+HeroMotion.EdgeMargin+.15f),"Walked into the lip, it stops there.");
            yield return DoubleTap(movement);
            Assert.That(movement.Taps.Recognised,Is.EqualTo(1),"The double tap is read.");
            Assert.That((jump.Jumps,jump.Moving,jump.IsEdgeStop,jump.Source),Is.EqualTo((1,true,false,JumpSource.DoubleTap)),"South, across.");
            bool lifted=false,dark=true,overLava=false;
            float deadline=Time.realtimeSinceStartup+10f;
            while(jump.IsAirborne&&Time.realtimeSinceStartup<deadline)
            {
                lifted|=run.ShownLift>0f;
                dark&=!ready.IsLit;
                overLava|=OpenMap.KindOf(map.Cell(map.ColumnOf(movement.Motion.X),map.RowOf(movement.Motion.Y)))==OpenMapCell.Lava;
                yield return Frame(movement);
            }
            Assert.That(jump.IsAirborne,Is.False,"It lands.");
            Assert.That(lifted,Is.True,"The body rose off its shadow.");
            Assert.That(dark,Is.True,"In the air the cue is dark.");
            Assert.That(overLava,Is.True,"Its shadow crossed the lava row.");
            Assert.That(map.Height(movement.Motion.X,movement.Motion.Y),Is.Zero,"Down on level 0...");
            Assert.That(movement.Motion.Y,Is.LessThan(lipEdge-1f),"...in the pocket.");
            Assert.That(map.Contains(movement.Motion.X,movement.Motion.Y,HeroMotion.EdgeMargin),Is.True);
            int chest=map.SiteIndex(OpenMapSiteKind.Chest,1);
            Assert.That(Mathf.Abs(movement.Motion.X-map.Sites[chest].X),Is.LessThan(.6f),"Beside the chest.");
            Assert.That(run.IsLandingDustShown,Is.True,"Dust where it landed.");

            // Dark through the recharge, then lit with a swell 2.5 s after the landing (the cue is drawn in LateUpdate, a frame
            // after the Update that brought the charge back).
            int frames=0,swells=ready.Swells;
            while(jump.ChargesLeft==0&&frames<400)
            {
                yield return Frame(movement);
                frames++;
                Assert.That(ready.IsLit,Is.False,"Dark through the recharge.");
            }
            Assert.That(frames*Step,Is.EqualTo(JumpRule.RechargeSeconds).Within(3*Step),"The charge is back 2.5 s after the landing.");
            yield return Frame(movement);
            Assert.That(ready.IsLit,Is.True,"The cue lights...");
            Assert.That(ready.Swells,Is.EqualTo(swells+1),"...with a swell.");
            Assert.That(ready.ShownScale,Is.GreaterThan(1f));
            string log=TelemetryText();
            Assert.That(log,Does.Contain("\"jump\""),"The jump is in the run's log.");
            Assert.That(log,Does.Contain("\"open_map\":\"A\""));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- Without the switch -------------------------------------------------------------------------------------------

        // No open-map.txt: the court plays as shipped - no map shown, the court on show, the floor in play the court's, no
        // jump, no open-map view, the first hall begun, and run_start without the key.
        [UnityTest, Timeout(90000)] public IEnumerator WithoutTheSwitchNothingChanges()
        {
            yield return Load(layout:null);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            yield return null;
            Assert.That((encounter.PlaysOpenMap,encounter.OpenMapKey,encounter.IsInOpenMap),Is.EqualTo((false,(string)null,false)));
            Assert.That(arena.OpenMap,Is.Null);
            Assert.That(arena.IsOpenMapShown,Is.False);
            Assert.That(arena.OpenMapView,Is.Null);
            Assert.That(arena.Geometry.IsFoundry,Is.True,"The court is the floor.");
            Assert.That(arena.IsCourtShown,Is.True);
            Assert.That(FoundrySurface.IsOpenMapInPlay,Is.False);
            Assert.That(encounter.Jump,Is.Null,"No jump without a jump floor.");
            Assert.That(setup.GetComponent<OpenMapRunView>(),Is.Null);
            Assert.That(setup.GetComponent<JumpReadyView>(),Is.Null);
            Assert.That(encounter.RoomNumber,Is.EqualTo(1),"The first hall, as shipped.");
            Assert.That(encounter.AliveEnemyCount,Is.GreaterThan(0));
            Assert.That(TelemetryText(),Does.Not.Contain("open_map"));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The frame ----------------------------------------------------------------------------------------------------

        // Walking the open map with the horde on it, a frame's own work allocates nothing: the walk through the map, the lava's
        // breath, the jump's view and its ready cue, the depth pass lifting every actor onto the open map, the camera's lift,
        // and the encounter's leash - GC.Alloc samples on this thread as Unity's AllocatingGCMemoryConstraint counts them.
        [UnityTest, Timeout(120000)] public IEnumerator WalkingOnTheOpenMapAllocatesNothing()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var follow=Camera.main.GetComponent<ArenaCameraFollow>();
            var visibility=arena.Region.GetComponent<FoundryVisibilityView>();
            var run=setup.GetComponent<OpenMapRunView>();
            var ready=setup.GetComponent<JumpReadyView>();
            OpenMapView view=arena.OpenMapView;
            movement.Hold(Vector2.up);
            yield return Frames(movement,300);
            Assert.That(encounter.HordeAliveCount,Is.GreaterThan(0),"The horde stands.");
            Camera camera=Camera.main;
            ArenaGeometry geometry=arena.Geometry;
            float clock=Time.unscaledTime;
            System.Action walk=()=>{movement.Motion.Move(0f,1f,Step,geometry);movement.Motion.Move(0f,-1f,Step,geometry);};
            System.Action glow=()=>view.Tick(clock+=Step);
            System.Action jumpViews=()=>{run.Refresh();ready.Refresh(Step);};
            System.Action depth=()=>{visibility.ApplyActorDepth(camera);visibility.RestoreActorDepth();};
            System.Action lift=()=>follow.Goal();
            // The leash's bookkeeping on a sliver of time, so no enemy left behind is taken off the floor inside the count.
            System.Action leash=()=>encounter.TickOpenMap(1e-4f);
            // Warm each once: the first pass grows the lists it keeps.
            walk();glow();jumpViews();depth();lift();leash();
            var report=new System.Text.StringBuilder();
            int total=0;
            foreach(var (name,action) in new[]{("walk",walk),("glow",glow),("jump views",jumpViews),("depth",depth),("camera",lift),("leash",leash)})
            {
                int count=Allocations(action);
                report.Append(name).Append(' ').Append(count).Append("; ");
                total+=count;
            }
            TestContext.Out.WriteLine("GC.Alloc samples a call on the open map: "+report);
            Assert.That(total,Is.Zero,report.ToString());
            movement.Release();
            LogAssert.NoUnexpectedReceived();
        }

        // GC.Alloc samples on this thread while the action runs, as FoundryActorDepthTests counts them.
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
    }
}
