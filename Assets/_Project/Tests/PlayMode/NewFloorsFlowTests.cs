using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Analytics;
using Cryptforge.Art;
using Cryptforge.Combat;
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
    // docs/66 step M1 behind development/new-floor.txt: a run that begins on floor 1 of the foundry plays it on a new floor's
    // map - the Choir of Gears ("choir") or the Ashen Observatory ("observatory") - as a greybox in place of the court, over
    // open-map.txt and outworks.txt: the hero at E, the rooms at the map's sites, the floor's rule (the bell, the ash tide),
    // the Warden out of G; floor 2 on the court as shipped. The bell's toll strikes a hero in the open lane and spares one in a
    // pillar's shadow; the ash drains and slows the hero in the basin and not on the dry terrace; a floor 1 run on each map
    // reaches the Warden and its gate, and floor 2 shows the court again; without the file nothing changes; a frame on
    // either floor allocates nothing.
    //
    // As OpenMapFlowTests: every frame a fixed 1/60 s (Time.captureDeltaTime), the stick the test's (TestTouches,
    // HeroMovementInput.Hold) or the hero held and carried (FoundryRunDriver); the floor's clock and the bell's moved on by
    // test hooks (EncounterController.SkipFloorClock, BellService.SkipBell) rather than by real minutes. "yield return null"
    // resumes after every Update and before any LateUpdate, so a view drawn in its LateUpdate shows an Update's change a frame
    // later.
    public sealed class NewFloorsFlowTests
    {
        private const float Step = 1f / 60f;

        [UnitySetUp] public IEnumerator Begin(){TestProfile.Begin();Time.timeScale=1;Time.captureDeltaTime=Step;yield return null;}
        [UnityTearDown] public IEnumerator End()
        {
            Time.captureDeltaTime=0f;Time.timeScale=1;var old=SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("New floors cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);TestProfile.End();
            Assert.That(FoundrySurface.IsOpenMapInPlay,Is.False,"The new floor's map goes with its scene.");
        }

        // The shipped floor 1 on the foundry with new-floor.txt holding the word (null: no file), the run's seed pinned;
        // rivals writes open-map.txt and outworks.txt beside it. The hero strikes nothing; held, its walk is off too and the
        // test carries it (FoundryRunDriver), else the stick is the test's.
        private static IEnumerator Load(string floor,bool rivals=false,bool held=false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.NewFloorPath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath,"foundry");
            File.WriteAllText(DevelopmentStart.RunSeedPath,FoundryRunDriver.Seed);
            if(floor!=null)File.WriteAllText(DevelopmentStart.NewFloorPath,floor);
            if(rivals)
            {
                File.WriteAllText(DevelopmentStart.OpenMapPath,"A");
                File.WriteAllText(DevelopmentStart.OutworksPath,"on");
            }
            yield return SceneManager.LoadSceneAsync(FoundryRunDriver.ScenePath);yield return null;
            if(held)
            {
                FoundryRunDriver.HoldHero();
                yield break;
            }
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            movement.GetComponent<AttackController>().enabled=false;
            movement.enabled=true;
            movement.ClockOverride=()=>Time.time;
            movement.TestTouches=new List<Touch>();
        }

        // One frame: every open offer answered with its first card (never a checkpoint), the hero healed so nothing ends a
        // test but the test.
        private static IEnumerator Frame(CombatSetup setup,HeroMovementInput movement)
        {
            if(movement.TestTouches!=null)movement.TestTouches.Clear();
            Answer(setup);
            Health hero=movement.GetComponent<Health>();
            if(hero.IsAlive)hero.Heal(hero.Maximum);
            yield return null;
        }

        private static IEnumerator Frames(CombatSetup setup,HeroMovementInput movement,int frames)
        {
            for(int i=0;i<frames;i++)yield return Frame(setup,movement);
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

        // ---- The switch ---------------------------------------------------------------------------------------------------

        // "Choir" in new-floor.txt (any case), open-map.txt and outworks.txt beside it: floor 1 begins on the Choir of Gears at E
        // - no open map, no Outworks, no jump - its greybox built with every site marked, the court built but hidden, the map
        // and its sites the floor in play (the bell its hazard), the first hall fought at E, the bell running, the altars at Y,
        // the court's pit idle; run_start names the floor.
        [UnityTest, Timeout(90000)] public IEnumerator TheSwitchStartsTheChoirAtItsEntryWithTheGreyboxAndTheCourtHidden()
        {
            yield return Load("Choir",rivals:true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            Assert.That((encounter.PlaysNewFloor,encounter.NewFloorKey,encounter.IsOnNewFloor),Is.EqualTo((true,"choir",true)));
            Assert.That((encounter.PlaysOpenMap,encounter.OpenMapKey,encounter.PlaysOutworks,FoundryMap.OutworksChannelOpen),
                Is.EqualTo((false,(string)null,false,false)),"new-floor.txt takes precedence over open-map.txt and outworks.txt.");
            Assert.That((encounter.Jump,encounter.Leap),Is.EqualTo(((HeroJump)null,(HeroLeap)null)),"No jump on the new floors.");
            Assert.That(setup.GetComponent<JumpReadyView>(),Is.Null);
            Assert.That(setup.GetComponent<OpenMapRunView>(),Is.Null);

            OpenMap map=arena.OpenMap;
            Assert.That(map,Is.Not.Null);
            Assert.That(map.Name,Is.EqualTo(ChoirOfGearsLayout.Name));
            OpenMapSites sites=encounter.NewFloorSites;
            Assert.That(sites.Map,Is.SameAs(map));
            Assert.That(arena.Geometry.Map,Is.SameAs(map),"The floor in play is the Choir's map...");
            Assert.That(arena.Geometry.Sites,Is.SameAs(sites),"...with its sites.");
            Assert.That(sites.Hazard,Is.EqualTo(FloorHazard.Bell));
            Assert.That((arena.IsFoundryRegion,arena.IsCourtShown,arena.HoldsCourtSites),Is.EqualTo((true,false,false)),
                "The court built and hidden; the floor's own sites, not the court's.");
            Assert.That(FoundrySurface.IsOpenMapInPlay,Is.True);
            sites.Entry(out float ex,out float ey);
            Assert.That((movement.Motion.X,movement.Motion.Y),Is.EqualTo((ex,ey)),"The hero starts at E.");
            Assert.That(ArenaFloor.FloorY(movement.transform.position.y),Is.EqualTo(ey).Within(1e-4f));

            OpenMapView view=arena.OpenMapView;
            Assert.That(view,Is.Not.Null);
            Assert.That(view.IsPainted,Is.True,"The Choir wears its painted stone (docs/66 section 10)...");
            Assert.That(view.VertexCount,Is.InRange(1000,20000),"...of a few thousand vertices...");
            Assert.That(view.LabelCount,Is.Zero,"...and no greybox letters.");
            int queue=0;
            foreach(MeshRenderer renderer in view.Renderers)
                if(renderer.name.StartsWith("Stone"))
                {
                    bool wall=renderer.name=="Stone walls"||renderer.name=="Stone caps";
                    Assert.That(renderer.sortingOrder,Is.EqualTo(wall?OpenMapView.StoneWallOrder:OpenMapView.TerrainOrder),renderer.name);
                    Assert.That(renderer.sortingOrder,wall?Is.GreaterThanOrEqualTo(BellView.RingOrder):Is.LessThan(BellView.StripOrder));
                    Assert.That(renderer.sharedMaterial.renderQueue,Is.GreaterThan(queue),"Drawn in the plan's order.");
                    queue=renderer.sharedMaterial.renderQueue;
                }
            Assert.That(queue,Is.GreaterThan(3000));
            HallPropsView props=view.Props;
            Assert.That(props,Is.Not.Null,"Its objects stand on it (docs/66 section 11)...");
            Assert.That(props.Count,Is.EqualTo(3+ChoirOfGearsLayout.PillarCount),"...the bell, the forge, the gate and the pillars.");
            foreach(OpenMapGreyboxChunk chunk in view.Plan.Chunks)
                Assert.That(chunk.Markers.IsEmpty,Is.True,"No greybox mark is left.");
            for(int i=0;i<props.Count;i++)
            {
                HallProp prop=props.PropOf(i);
                Transform stand=props.PictureOf(i).transform.parent;
                Assert.That(stand.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder,Is.EqualTo(GroundedSorting.ActorOrder),prop.Name);
                Assert.That(stand.position.y,Is.EqualTo(ArenaFloor.WorldY(prop.Y)).Within(1e-4f),prop.Name+" sorts by its footprint's centre, as actors by their feet.");
            }
            Assert.That((props.BellFrame,props.IsDoorOpen),Is.EqualTo((0,false)),"The bell at rest, the gate shut.");

            yield return Frames(setup,movement,30);
            Assert.That(encounter.RoomNumber,Is.EqualTo(1),"The first hall...");
            Assert.That(encounter.AliveEnemyCount,Is.GreaterThan(0),"...fought at E.");
            Assert.That(encounter.IsHordeActive,Is.True);
            Assert.That(setup.Bell,Is.Not.Null);
            Assert.That((setup.Bell.IsActive,setup.Bell.IsRunning),Is.EqualTo((true,true)),"The bell rings on its floor.");
            Assert.That(setup.AshTide.IsActive,Is.False,"No ash on the Choir.");
            Assert.That(setup.GetComponent<BellView>().StripCount,Is.EqualTo(ChoirOfGearsLayout.PillarCount));
            Assert.That(setup.Pit.IsRunning,Is.False,"The court's pit is the court's.");
            Assert.That(setup.Altars.Sites,Is.SameAs(sites),"The altars stand at the floor's Y.");
            sites.AltarSite(0,out float ax,out float ay);
            Assert.That((setup.Altars.Field.Count,setup.Altars.Field.XOf(0),setup.Altars.Field.YOf(0)),Is.EqualTo((2,ax,ay)));
            Assert.That(Object.FindFirstObjectByType<AltarView>().IsShown(0),Is.True);
            string log=TelemetryText();
            Assert.That(log,Does.Contain("\"new_floor\":\"choir\""),"run_start names the floor.");
            Assert.That(log,Does.Not.Contain("\"open_map\""));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The bell -----------------------------------------------------------------------------------------------------

        // The hero in the open lane nine units east of the bell: the warning glows and rings round the dais, the toll's wave
        // runs out, and its front strikes the hero once for a tenth of its maximum (BellRule.Pay) - an ember flash under it.
        // Then in the first pillar's shadow: the next toll's front passes it by - an indigo flash, nothing paid. Each toll is
        // logged as its wave ends.
        [UnityTest, Timeout(120000)] public IEnumerator TheBellsTollStrikesAnExposedHeroAndSparesOneInAShadow()
        {
            yield return Load("choir");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            Health hero=movement.GetComponent<Health>();
            BellService bell=setup.Bell;
            var view=setup.GetComponent<BellView>();
            OpenMap map=arena.OpenMap;
            yield return Frames(setup,movement,10);
            Assert.That(bell.IsRunning,Is.True);
            var paid=new List<float>();
            var spared=new List<BellReach>();
            bell.HeroStruck+=p=>paid.Add(p);
            bell.HeroSpared+=r=>spared.Add(r);

            NewFloorSpots.Exposed(map,out float ex,out float ey);
            movement.PlaceAt(ex,ey);
            int tolls=bell.Clock.Tolls;
            bell.SkipBell(BellRule.PeriodSeconds-bell.Clock.Seconds-.3f);
            yield return Frame(setup,movement);
            yield return Frame(setup,movement);
            Assert.That(bell.Clock.IsWarning,Is.True,"The swing before the toll.");
            Assert.That(view.IsWarningShown,Is.True,"A ring swells round the dais...");
            Assert.That(view.ShownGlow,Is.GreaterThan(0f),"...and the dais glows.");
            HallPropsView props=arena.OpenMapView.Props;
            bool waveSeen=false;
            int west=0,east=0;
            for(int i=0;i<240&&paid.Count==0;i++)
            {
                yield return Frame(setup,movement);
                waveSeen|=view.IsWaveShown;
                west=Mathf.Min(west,props.BellFrame);
                east=Mathf.Max(east,props.BellFrame);
            }
            Assert.That((west,east),Is.EqualTo((-BellSwing.Full,BellSwing.Full)),"The painted bell swings full both ways with its toll.");
            Assert.That(bell.Clock.Tolls,Is.EqualTo(tolls+1),"One toll.");
            Assert.That(paid.Count,Is.EqualTo(1),"Its front strikes the hero in the open lane once.");
            Assert.That(paid[0],Is.EqualTo(BellRule.Pay(hero.Maximum,BellRule.HeroShare)).Within(1e-4f),"A tenth of its maximum.");
            Assert.That(bell.HeroReach,Is.EqualTo(BellReach.Struck));
            Assert.That(spared,Is.Empty);
            Assert.That(waveSeen,Is.True,"The wave ran out as a ring.");
            yield return Frame(setup,movement);
            Assert.That((view.IsFlashShown,view.FlashShowsStruck),Is.EqualTo((true,true)),"An ember flash under the hero.");
            for(int i=0;i<240&&bell.Clock.WaveRunning;i++)yield return Frame(setup,movement);
            Assert.That(bell.Clock.WaveRunning,Is.False,"The wave ran to the walls.");

            NewFloorSpots.Sheltered(map,out float sx,out float sy);
            Assert.That(bell.Hall.Shadow(sx,sy),Is.EqualTo(0),"In the first pillar's shadow.");
            movement.PlaceAt(sx,sy);
            bell.SkipBell(BellRule.PeriodSeconds-bell.Clock.Seconds-.3f);
            for(int i=0;i<240&&spared.Count==0;i++)yield return Frame(setup,movement);
            Assert.That(bell.Clock.Tolls,Is.EqualTo(tolls+2));
            Assert.That(spared,Is.EqualTo(new[]{BellReach.Sheltered}),"The next toll's front passes it by.");
            Assert.That(paid.Count,Is.EqualTo(1),"Nothing paid in the shadow.");
            yield return Frame(setup,movement);
            Assert.That((view.IsFlashShown,view.FlashShowsStruck),Is.EqualTo((true,false)),"An indigo flash.");
            for(int i=0;i<240&&bell.Clock.WaveRunning;i++)yield return Frame(setup,movement);
            string log=TelemetryText();
            Assert.That(log,Does.Contain("\"event\":\"bell_toll\""),"Each toll logged as its wave ends.");
            Assert.That(log,Does.Contain("\"hero\":\"struck\""));
            Assert.That(log,Does.Contain("\"hero\":\"sheltered\""));
            LogAssert.NoUnexpectedReceived();
        }

        // docs/71 15.8 (the review's fix 1): a hero the floor's bell fells in the open lane - the frame before the front
        // reaches it, it is left a hundredth of a point. The toll's account (bell_toll, the hero struck) is logged before
        // run_end, which names the bell; until the fix it waited for the bell's next frame, after the log had closed.
        [UnityTest, Timeout(120000)] public IEnumerator TheBellsTollThatFellsTheHeroIsLoggedBeforeTheRunsEnd()
        {
            yield return Load("choir");
            var setup=Object.FindFirstObjectByType<CombatSetup>();
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            Health hero=movement.GetComponent<Health>();
            BellService bell=setup.Bell;
            yield return Frames(setup,movement,10);
            Assert.That(bell.IsRunning,Is.True);
            NewFloorSpots.Exposed(arena.OpenMap,out float ex,out float ey);
            movement.PlaceAt(ex,ey);
            bell.SkipBell(BellRule.PeriodSeconds-bell.Clock.Seconds-.3f);
            for(int i=0;i<360&&!setup.Run.HasEnded;i++)
            {
                movement.PlaceAt(ex,ey);
                if(!NineFlowTests.FrontReachesNext(bell,ex,ey)){yield return Frame(setup,movement);continue;}
                Answer(setup);
                NineFlowTests.ClearBiters(setup.Encounters,ex,ey,6f);
                NineFlowTests.Wound(hero,.01f);
                yield return null;
            }
            Assert.That((setup.Run.HasEnded,hero.IsAlive),Is.EqualTo((true,false)),"The toll fells the hero.");
            Assert.That(setup.KillerTelemetryId,Is.EqualTo(BellService.KillerId));
            string log=TelemetryText();
            int toll=log.LastIndexOf("\"event\":\"bell_toll\""),end=log.LastIndexOf("\"event\":\"run_end\"");
            Assert.That(toll,Is.GreaterThanOrEqualTo(0),"The toll that felled the hero is logged.");
            Assert.That(end,Is.GreaterThan(toll),"Before run_end, the run's last line.");
            Assert.That(NineFlowTests.LineAt(log,toll),Does.Contain("\"hero\":\"struck\""));
            Assert.That(NineFlowTests.LineAt(log,end),Does.Contain("killed_by:bell_toll"));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The ash tide -------------------------------------------------------------------------------------------------

        // "observatory": floor 1 begins on the Ashen Observatory at E on its three terraces - the basin, the middle terrace
        // and the north terrace each a level up, joined by stairways, the gate on the north terrace and the camera lifted by
        // the ground. Six seconds into the first tide (the floor's clock moved on) the ash holds the basin to its line: the hero
        // there walks at 60 % of its pace on the dry terrace (AshTide.HeroPace through the walk's step) and pays the drain's
        // ticks (AshTide.HeroTickDamage); on the dry terrace it pays nothing. The tide's ebb is logged.
        [UnityTest, Timeout(120000)] public IEnumerator TheObservatoryStartsOnThreeLevelsAndItsTideDrainsAndSlowsTheHeroInTheAsh()
        {
            yield return Load("OBSERVATORY");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            Health hero=movement.GetComponent<Health>();
            Assert.That(encounter.NewFloorKey,Is.EqualTo("observatory"));
            OpenMap map=arena.OpenMap;
            Assert.That(map.Name,Is.EqualTo(AshenObservatoryLayout.Name));
            OpenMapSites sites=encounter.NewFloorSites;
            Assert.That(sites.Hazard,Is.EqualTo(FloorHazard.AshTide));
            Assert.That(arena.IsCourtShown,Is.False);
            HallPropsView props=arena.OpenMapView.Props;
            Assert.That(props,Is.Not.Null);
            Assert.That((props.Count,props.IsDoorOpen),Is.EqualTo((6,false)),"The dome shut, two telescopes, two armillaries, the hearth.");
            for(int i=0;i<props.Count;i++)
                Assert.That(props.PictureOf(i).transform.localPosition.y,Is.EqualTo(props.PropOf(i).Level*OpenMap.LevelLift).Within(1e-4f),
                    props.PropOf(i).Name+" lifted onto its terrace.");
            // Behind the hearth the hero shows through it.
            int hearth=-1;
            for(int i=0;i<props.Count;i++)if(props.PropOf(i).Name==HallProps.Hearth)hearth=i;
            Assert.That(props.AlphaOf(hearth),Is.EqualTo(1f));
            movement.PlaceAt(props.PropOf(hearth).X,props.PropOf(hearth).Y+4f);
            for(int i=0;i<30;i++)yield return Frame(setup,movement);
            Assert.That(props.AlphaOf(hearth),Is.EqualTo(HallPropsView.ThinAlpha),"It thins while he stands behind it...");
            movement.PlaceAt(props.PropOf(hearth).X+4f,props.PropOf(hearth).Y);
            for(int i=0;i<30;i++)yield return Frame(setup,movement);
            Assert.That(props.AlphaOf(hearth),Is.EqualTo(1f),"...and stands whole again.");
            sites.Entry(out float startX,out float startY);
            movement.PlaceAt(startX,startY);
            yield return Frame(setup,movement);
            sites.Entry(out float ex,out float ey);
            sites.RoomSite(0,1,out float dx,out float dy);
            sites.GateExitSpot(out float gx,out float gy);
            Assert.That((map.Height(ex,ey),map.Height(dx,dy),map.Height(gx,gy)),
                Is.EqualTo((0f,OpenMap.LevelLift,2*OpenMap.LevelLift)),"E on the basin, D1 a terrace up, G two.");
            int ramps=0;
            for(int row=0;row<map.Rows;row++)
                for(int column=0;column<map.Columns;column++)
                    if(OpenMap.KindOf(map.Cell(column,row))==OpenMapCell.Ramp)ramps++;
            Assert.That(ramps,Is.EqualTo(6*6*3),"Six stairways, 6 wide and 3 deep.");
            Vector3 region=arena.transform.position;
            Assert.That(FoundrySurface.Lift(new Vector3(gx,ArenaFloor.WorldY(gy),0f)+region,region),
                Is.EqualTo(2*OpenMap.LevelLift).Within(1e-4f),"Every actor lifted by the ground at its feet.");

            AshTideService ash=setup.AshTide;
            var view=setup.GetComponent<AshTideView>();
            Assert.That((ash.IsActive,setup.Bell.IsActive),Is.EqualTo((true,false)));
            Assert.That(ash.FloorLength,Is.EqualTo(encounter.Floor.FoundryGateNotBeforeSeconds),"The floor's length: its gate.");
            yield return Frames(setup,movement,10);
            Assert.That(ash.IsRunning,Is.True);
            Assert.That(ash.Reading.Phase,Is.EqualTo(AshTidePhase.Dry),"One cycle of dry floor first.");
            yield return Frame(setup,movement);
            Assert.That((view.IsAshShown,view.IsLineShown),Is.EqualTo((false,true)),"The next tide's line on the floor.");

            encounter.SkipFloorClock(AshTideRule.FirstTideSeconds+6f-encounter.FloorClockSeconds);
            yield return Frame(setup,movement);
            yield return Frame(setup,movement);
            Assert.That(ash.Reading.Phase,Is.EqualTo(AshTidePhase.Holding),"Risen to its line.");
            Assert.That(ash.Reading.FrontY,Is.EqualTo(ash.Tide.NormalStopY));
            Assert.That(view.IsAshShown,Is.True,"The ash lies over the basin...");
            Assert.That(view.ShownFront,Is.EqualTo(ash.Tide.NormalStopY),"...to the line.");
            Assert.That((encounter.SpotRefused(NewFloorSpots.InAshX,NewFloorSpots.InAshY),encounter.SpotRefused(NewFloorSpots.DryX,NewFloorSpots.DryY)),
                Is.EqualTo((true,false)),"Nobody of the horde is sent in out of the ash.");

            // The walk: twenty frames east in the ash, then on the dry terrace, the bar full each time.
            var walked=new float[1];
            yield return Walk(setup,movement,NewFloorSpots.InAshX,NewFloorSpots.InAshY,walked);
            float inAsh=walked[0];
            Assert.That(ash.HeroInAsh,Is.True);
            yield return Walk(setup,movement,NewFloorSpots.DryX,NewFloorSpots.DryY,walked);
            float dry=walked[0];
            Assert.That(ash.HeroInAsh,Is.False);
            TestContext.Out.WriteLine($"Twenty frames' walk: {inAsh:0.000} in the ash, {dry:0.000} on dry ground");
            Assert.That(dry,Is.GreaterThan(.5f));
            Assert.That(inAsh/dry,Is.EqualTo(AshTideRule.HeroPaceShare).Within(.02f),"60 % of its pace in the ash.");

            // The drain: a second in the ash pays its ticks; a second on the dry terrace pays none.
            movement.PlaceAt(NewFloorSpots.InAshX,NewFloorSpots.InAshY);
            int ticks=ash.Exposure.Ticks;
            float drained=ash.HeroDrained;
            yield return Frames(setup,movement,60);
            int paid=ash.Exposure.Ticks-ticks;
            Assert.That(paid,Is.GreaterThanOrEqualTo(1),"A second in the ash pays the drain's ticks...");
            Assert.That(ash.HeroDrained-drained,Is.EqualTo(paid*ash.Tide.HeroTickDamage(hero.Maximum)).Within(1e-3f),
                "...each 6 % a second of its maximum, a half-second's worth.");
            movement.PlaceAt(NewFloorSpots.DryX,NewFloorSpots.DryY);
            yield return Frame(setup,movement);
            ticks=ash.Exposure.Ticks;
            drained=ash.HeroDrained;
            yield return Frames(setup,movement,60);
            Assert.That((ash.Exposure.Ticks,ash.HeroDrained),Is.EqualTo((ticks,drained)),"Dry ground pays nothing.");

            // The ebb: the tide leaves the floor and its account is logged.
            encounter.SkipFloorClock(AshTideRule.FirstTideSeconds+AshTideRule.FloodSeconds+4f-encounter.FloorClockSeconds);
            yield return Frames(setup,movement,3);
            Assert.That(ash.Reading.AshOnFloor,Is.False,"Ebbed.");
            string log=TelemetryText();
            Assert.That(log,Does.Contain("\"event\":\"ash_tide\""));
            Assert.That(log,Does.Contain("\"new_floor\":\"observatory\""));
            LogAssert.NoUnexpectedReceived();
        }

        // Twenty frames of the stick held east from (x, y), the bar full: how far the hero walked.
        private static IEnumerator Walk(CombatSetup setup,HeroMovementInput movement,float x,float y,float[] walked)
        {
            movement.PlaceAt(x,y);
            movement.Stamina.Fill();
            movement.Hold(Vector2.right);
            yield return Frame(setup,movement);
            float from=movement.Motion.X;
            for(int i=0;i<20;i++)yield return Frame(setup,movement);
            walked[0]=movement.Motion.X-from;
            movement.Release();
        }

        // ---- Floor 1 to the Warden, then floor 2 --------------------------------------------------------------------------

        [UnityTest, Timeout(300000)] public IEnumerator AFloorOneRunOnTheChoirReachesTheWardenAndFloorTwoShowsTheCourt()
        {
            yield return ThroughTheWarden("choir");
        }

        [UnityTest, Timeout(300000)] public IEnumerator AFloorOneRunOnTheObservatoryReachesTheWardenAndFloorTwoShowsTheCourt()
        {
            yield return ThroughTheWarden("observatory");
        }

        // Floor 1 on the floor's map from E: the halls at their districts and the Forge at F (the hero carried to each as it
        // is marked), every wave felled as it stands, the gate's hold moved on by the floor's clock; the Warden walks out of G,
        // falls, and its gate opens at G's landing; held there, the floor clears and its checkpoint opens. Descending: the
        // map goes dark and the court is the floor again - shown, in play, its sites the altars', the hero at its entry - and
        // floor 2 plays as shipped, the court's pit with it and the floor's rule idle.
        private static IEnumerator ThroughTheWarden(string floor)
        {
            yield return Load(floor,held:true);
            var setup=FoundryRunDriver.Setup;var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            Health hero=FoundryRunDriver.Hero;
            OpenMapSites sites=encounter.NewFloorSites;
            Assert.That(encounter.IsOnNewFloor,Is.True);
            var marked=new List<Vector2>();
            encounter.HallReached+=wait=>marked.Add(new Vector2(encounter.RoomSiteFloorX,encounter.RoomSiteFloorY));
            float deadline=Time.realtimeSinceStartup+150f;
            while(encounter.GateBoss==null&&!setup.Run.HasEnded&&Time.realtimeSinceStartup<deadline)
            {
                FoundryRunDriver.Keep(setup,hero);
                if(encounter.IsRoomSiteOpen)FoundryRunDriver.Place(hero,encounter.RoomSiteFloorX,encounter.RoomSiteFloorY);
                else if(encounter.IsHoldingForGate)encounter.SkipFloorClock(encounter.GateOpensIn+.25f);
                else if(!encounter.IsInSwarmRoom)PackTestUtility.KillWave(encounter);
                yield return null;
            }
            Assert.That(setup.Run.HasEnded,Is.False);
            Assert.That(encounter.GateBoss,Is.Not.Null,$"{floor}: the Warden walks out (room {encounter.RoomNumber}).");
            Assert.That((encounter.FloorNumber,encounter.IsOnNewFloor),Is.EqualTo((1,true)));
            Assert.That(encounter.CurrentRoom.Kind,Is.EqualTo(RoomKind.Boss));
            sites.RoomSite(0,1,out float d1x,out float d1y);
            sites.ForgeSite(out float fx,out float fy);
            Assert.That(marked.Contains(new Vector2(d1x,d1y)),Is.True,"The second hall opened at D1.");
            Assert.That(marked.Contains(new Vector2(fx,fy)),Is.True,"The forge waited at F.");
            sites.GateExitSpot(out float gx,out float gy);
            Assert.That(encounter.TryFloorPositionOf(encounter.GateBoss,out float bx,out float by),Is.True);
            Assert.That(Vector2.Distance(new Vector2(bx,by),new Vector2(gx,gy)),Is.LessThan(4f),"Out of G.");

            yield return FoundryRunDriver.Until(setup,hero,()=>!encounter.IsRevealHeld,30f);
            PackTestUtility.KillWave(encounter);
            yield return null;
            FoundryRunDriver.Keep(setup,hero);
            yield return null;
            FoundryRunDriver.Keep(setup,hero);
            Assert.That(encounter.IsGateExitOpen,Is.True,"The Warden's fall opens the gate.");
            Assert.That((encounter.ExitFloorX,encounter.ExitFloorY),Is.EqualTo((gx,gy)),"At G's landing.");
            Assert.That(arena.OpenMapView.Props.IsDoorOpen,Is.True,"Its painted door stands open.");
            FoundryRunDriver.Place(hero,gx,gy);
            yield return FoundryRunDriver.Until(setup,hero,()=>!encounter.IsGateExitOpen,20f);
            Assert.That(encounter.IsGateExitOpen,Is.False,"Held, the gate is walked out of.");
            yield return FoundryRunDriver.UntilCheckpoint(setup,hero);
            Assert.That(setup.Choices.TrySelect(setup.Choices.Current,FoundryRunDriver.CheckpointDescend),Is.True,"Descend.");

            Assert.That(encounter.FloorNumber,Is.EqualTo(2));
            Assert.That((arena.OpenMap,arena.IsCourtShown,arena.Geometry.IsFoundry,FoundrySurface.IsOpenMapInPlay),
                Is.EqualTo(((OpenMap)null,true,true,false)),"The court is the floor again.");
            Assert.That(arena.OpenMapView.gameObject.activeSelf,Is.False,"The new floor's greybox dark.");
            Assert.That((encounter.IsOnNewFloor,encounter.PlaysNewFloor),Is.EqualTo((false,true)));
            Assert.That(hero.transform.position.x,Is.EqualTo(FoundryMap.EntryX).Within(1e-4f),"The hero at the court's entry.");
            Assert.That(ArenaFloor.FloorY(hero.transform.position.y),Is.EqualTo(FoundryMap.EntryY).Within(1e-4f));
            yield return FoundryRunDriver.Until(setup,hero,()=>!encounter.IsDescending&&encounter.AliveEnemyCount>0,20f);
            Assert.That(encounter.RoomNumber,Is.EqualTo(1),"Floor 2's first hall, as shipped.");
            Assert.That(setup.Altars.Sites,Is.SameAs(FoundryMap.Court),"The court's altars again...");
            FoundryMap.AltarSite(0,out float ax,out float ay);
            Assert.That((setup.Altars.Field.XOf(0),setup.Altars.Field.YOf(0)),Is.EqualTo((ax,ay)));
            yield return null;
            Assert.That(Object.FindFirstObjectByType<AltarView>().IsShown(0),Is.True,"...on show.");
            Assert.That(PitEruptionService.Erupts(arena.Geometry),Is.True,"The court's pit with it.");
            Assert.That((setup.Bell.IsRunning,setup.AshTide.IsRunning),Is.EqualTo((false,false)),"The floor's rule stays behind.");
            LogAssert.NoUnexpectedReceived();
        }

        // ---- Without the switch -------------------------------------------------------------------------------------------

        // No new-floor.txt: the court plays as shipped - no map shown, the court on show and in play with its sites, no floor
        // rule's service or view, the walk's pace untouched, the first hall begun, run_start without the key.
        [UnityTest, Timeout(90000)] public IEnumerator WithoutTheFileNothingChanges()
        {
            yield return Load(null);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            yield return null;
            Assert.That((encounter.PlaysNewFloor,encounter.NewFloorKey,encounter.IsOnNewFloor,encounter.NewFloorSites),
                Is.EqualTo((false,(string)null,false,(OpenMapSites)null)));
            Assert.That((arena.OpenMap,arena.IsCourtShown,arena.Geometry.IsFoundry,FoundrySurface.IsOpenMapInPlay),
                Is.EqualTo(((OpenMap)null,true,true,false)));
            Assert.That((setup.Bell,setup.AshTide),Is.EqualTo(((BellService)null,(AshTideService)null)));
            Assert.That(setup.GetComponent<BellView>(),Is.Null);
            Assert.That(setup.GetComponent<AshTideView>(),Is.Null);
            Assert.That(movement.FloorPace,Is.Null,"The walk as shipped.");
            Assert.That(setup.Altars.Sites,Is.SameAs(FoundryMap.Court));
            Assert.That(encounter.RoomNumber,Is.EqualTo(1),"The first hall, as shipped.");
            Assert.That(encounter.AliveEnemyCount,Is.GreaterThan(0));
            string log=TelemetryText();
            Assert.That(log,Does.Not.Contain("new_floor"));
            Assert.That(log,Does.Not.Contain("bell_toll"));
            Assert.That(log,Does.Not.Contain("ash_tide"));
            LogAssert.NoUnexpectedReceived();
        }

        // ---- The frame ----------------------------------------------------------------------------------------------------

        // On the Choir with the horde standing, a frame's own work allocates nothing: the bell's frame (its clock on the
        // floor's, every walker tracked) through the warning, its view's warning and its wave's ring, the leash, the walk -
        // GC.Alloc samples on this thread as Unity's AllocatingGCMemoryConstraint counts them.
        [UnityTest, Timeout(120000)] public IEnumerator AFrameOnTheChoirAllocatesNothing()
        {
            yield return Load("choir");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var arena=Object.FindFirstObjectByType<ArenaView>();
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            BellService bell=setup.Bell;
            var view=setup.GetComponent<BellView>();
            yield return Frames(setup,movement,300);
            Assert.That(encounter.HordeAliveCount,Is.GreaterThan(0),"The horde stands.");
            bell.SkipBell(BellRule.PeriodSeconds-bell.Clock.Seconds-1f);
            yield return Frame(setup,movement);
            Assert.That(bell.Clock.IsWarning,Is.True);
            ArenaGeometry geometry=arena.Geometry;
            System.Action bellFrame=()=>{encounter.SkipFloorClock(1e-4f);bell.StepFrame();};
            System.Action warning=()=>view.Refresh(Step);
            System.Action leash=()=>encounter.TickNewFloor(1e-4f);
            System.Action walk=()=>{movement.Motion.Move(0f,1f,Step,geometry);movement.Motion.Move(0f,-1f,Step,geometry);};
            System.Action swing=()=>arena.OpenMapView.Props.Tick(Step);
            bellFrame();warning();leash();walk();swing();
            int total=0;
            var report=new System.Text.StringBuilder();
            foreach(var (name,action) in new[]{("bell",bellFrame),("warning",warning),("leash",leash),("walk",walk),("swing",swing)})
            {
                int count=Allocations(action);
                report.Append(name).Append(' ').Append(count).Append("; ");
                total+=count;
            }
            // The wave's ring, eight tenths of a second after the toll: nearly ten units out, off the dais.
            bell.SkipBell(1.8f);
            Assert.That(bell.Clock.WaveRunning,Is.True);
            System.Action wave=()=>view.Refresh(Step);
            wave();
            int waves=Allocations(wave);
            report.Append("wave ").Append(waves);
            total+=waves;
            TestContext.Out.WriteLine("GC.Alloc samples a call on the Choir: "+report);
            Assert.That(view.ShownWaveSegments,Is.GreaterThan(0));
            Assert.That(total,Is.Zero,report.ToString());
            LogAssert.NoUnexpectedReceived();
        }

        // On the Observatory with the tide rising and the horde standing, a frame's own work allocates nothing: the tide's
        // frame (the floor's clock read, the hero on dry ground), its view's ash moving with the front, the walk's pace in the
        // ash and out of it, the leash.
        [UnityTest, Timeout(120000)] public IEnumerator AFrameOnTheObservatoryAllocatesNothing()
        {
            yield return Load("observatory");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            AshTideService ash=setup.AshTide;
            var view=setup.GetComponent<AshTideView>();
            yield return Frames(setup,movement,300);
            Assert.That(encounter.HordeAliveCount,Is.GreaterThan(0),"The horde stands.");
            encounter.SkipFloorClock(AshTideRule.FirstTideSeconds+1f-encounter.FloorClockSeconds);
            movement.PlaceAt(NewFloorSpots.DryX,NewFloorSpots.DryY);
            yield return Frame(setup,movement);
            yield return Frame(setup,movement);
            Assert.That(ash.Reading.Phase,Is.EqualTo(AshTidePhase.Rising));
            System.Func<float,float> pace=movement.FloorPace;
            Assert.That(pace,Is.Not.Null);
            float sink=0f;
            System.Action tide=()=>{encounter.SkipFloorClock(1e-3f);ash.StepFrame(1e-4f);};
            System.Action ashView=()=>view.Refresh();
            System.Action dryPace=()=>sink+=pace(Step);
            System.Action leash=()=>encounter.TickNewFloor(1e-4f);
            tide();ashView();dryPace();leash();
            int total=0;
            var report=new System.Text.StringBuilder();
            foreach(var (name,action) in new[]{("tide",tide),("ash",ashView),("pace",dryPace),("leash",leash)})
            {
                int count=Allocations(action);
                report.Append(name).Append(' ').Append(count).Append("; ");
                total+=count;
            }
            movement.PlaceAt(NewFloorSpots.InAshX,NewFloorSpots.InAshY);
            System.Action ashPace=()=>sink+=pace(Step);
            ashPace();
            int inAsh=Allocations(ashPace);
            report.Append("pace in the ash ").Append(inAsh);
            total+=inAsh;
            TestContext.Out.WriteLine("GC.Alloc samples a call on the Observatory: "+report+$" (walked {sink:0.00})");
            Assert.That(view.IsAshShown,Is.True);
            Assert.That(total,Is.Zero,report.ToString());
            LogAssert.NoUnexpectedReceived();
        }

        // GC.Alloc samples on this thread while the action runs, as OpenMapFlowTests counts them.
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
