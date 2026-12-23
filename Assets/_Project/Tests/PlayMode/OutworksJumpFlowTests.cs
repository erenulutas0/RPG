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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/62 section 13's double-tap jump probe behind development/outworks.txt: a double tap on the stick's field jumps the
    // hero across the greybox lava channel while the Outworks phase runs - a blow mid-air lands, unlike on a pad's leap - and
    // the first hall after the phase never jumps; development/jump-button.txt adds a button that jumps the same way while the
    // phase runs and hides outside it; and a jump that lands in the pit's glowing band is burnt by the spill as a hero that
    // walked there is ("I landed in fire").
    //
    // The legacy Input cannot be driven from a test, so the touches are handed to the stick (HeroMovementInput.TestTouches)
    // and the double tap reads the game's clock (ClockOverride: Time.time), which here moves a fixed 1/60 s a frame
    // (Time.captureDeltaTime, as OutworksFlowTests play): a tap of one frame is 17 ms, the second press's 35 ms window ends on
    // its third frame. A coroutine's "yield return null" resumes after every Update and before any LateUpdate, so a view
    // (OutworksView, drawn in its LateUpdate) shows a change a frame after the Update that made it.
    public sealed class OutworksJumpFlowTests
    {
        private const float Step = 1f / 60f;

        [UnitySetUp] public IEnumerator Begin(){TestProfile.Begin();Time.timeScale=1;Time.captureDeltaTime=Step;yield return null;}
        [UnityTearDown] public IEnumerator End()
        {
            Time.captureDeltaTime=0f;Time.timeScale=1;var old=SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Outworks jump cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);TestProfile.End();
            Assert.That(FoundryMap.OutworksChannelOpen,Is.False,"The channel goes with its scene.");
        }

        // The shipped floor 1 on the foundry with the Outworks on (and the jump's button when asked); the hero strikes nothing,
        // walks by the test's stick and its touches.
        private static IEnumerator Load(bool button=false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.OutworksPath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath,"foundry");
            File.WriteAllText(DevelopmentStart.OutworksPath,"on");
            if(button)File.WriteAllText(DevelopmentStart.JumpButtonPath,"on");
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");yield return null;
            foreach(var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))attack.enabled=false;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            movement.enabled=true;
            movement.ClockOverride=()=>Time.time;
            movement.TestTouches=new List<Touch>();
        }

        private static Touch At(TouchPhase phase,Vector2 position)=>
            new Touch{fingerId=0,phase=phase,position=position,rawPosition=position,tapCount=1};

        // One frame with these touches on the screen (none: nothing), the hero healed so the horde's walk-ins never end a test.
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

        // A thumb's double tap in the screen's middle: a one-frame tap, a frame's gap, then the second press held through its
        // window (the launch at its third frame) and lifted.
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

        // A step's walk that way and the stick let go: the heading the jump remembers.
        private static IEnumerator Face(HeroMovementInput movement,Vector2 way,int frames=1)
        {
            movement.Hold(way);
            yield return Frames(movement,frames);
            movement.Release();
        }

        private static void Place(HeroMovementInput movement,float x,float y)
        {
            movement.Motion.Place(x,y,ArenaGeometry.Foundry);
            movement.transform.position=new Vector3(x,ArenaFloor.WorldY(y),movement.transform.position.z);
        }

        private static string TelemetryText()
        {
            TelemetryRuntime.SessionFor(TelemetryLocation.Resolve()).Flush();
            var text=new System.Text.StringBuilder();
            string folder=TelemetryLocation.Resolve();
            // Sharing write access: the scene still recording holds the current file open (TelemetryRuntime.HoldFile).
            if(Directory.Exists(folder))foreach(string file in Directory.GetFiles(folder,"*",SearchOption.AllDirectories))
                using(var reader=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)))text.Append(reader.ReadToEnd());
            return text.ToString();
        }

        // Walked into the channel's lip, the stick let go, and a double tap: the hero jumps across the lava along the heading
        // it walked - the body up off its shadow, a blow mid-air landing as on the ground - and lands on the far side; a second
        // double tap in the cooldown is refused, and both are in the run's log.
        [UnityTest, Timeout(90000)] public IEnumerator ADoubleTapJumpsTheHeroAcrossTheChannelDuringThePhase()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var health=movement.GetComponent<Health>();
            var view=setup.GetComponent<OutworksView>();
            HeroJump jump=encounter.Jump;
            Assert.That(encounter.IsInOutworks,Is.True);
            Assert.That(jump,Is.Not.Null,"An Outworks run jumps.");
            Assert.That(movement.Jump,Is.SameAs(jump),"The jump is the hero's walk's.");
            Assert.That(FoundryMap.OutworksChannelOpen,Is.True,"The phase opens the channel.");
            Assert.That(Object.FindFirstObjectByType<JumpButtonView>(),Is.Null,"No button without its file.");
            yield return Frame(movement);
            Assert.That(view.IsChannelShown,Is.True,"The channel is drawn.");

            float lipWest=FoundryMap.ChannelX-FoundryMap.ChannelWidth*.5f,lipEast=FoundryMap.ChannelX+FoundryMap.ChannelWidth*.5f;
            Place(movement,lipWest-2f,0f);
            yield return Face(movement,Vector2.right,60);
            Assert.That(movement.Motion.X,Is.InRange(lipWest-HeroMotion.EdgeMargin-.16f,lipWest-HeroMotion.EdgeMargin),"Walked into the lip, it stops there.");
            float fromY=movement.Motion.Y;
            yield return DoubleTap(movement);
            Assert.That(movement.Taps.Recognised,Is.EqualTo(1),"The double tap is read.");
            Assert.That(jump.Jumps,Is.EqualTo(1));
            Assert.That((jump.Moving,jump.IsEdgeStop,jump.Source),Is.EqualTo((true,false,JumpSource.DoubleTap)),"Along the walk's heading, to the far side.");
            Assert.That(jump.ChargesLeft,Is.Zero,"It spent its charge.");

            bool lifted=false,overLava=false,hurt=false;
            float deadline=Time.realtimeSinceStartup+10f;
            while(jump.IsAirborne&&Time.realtimeSinceStartup<deadline)
            {
                float before=health.Current;
                health.ApplyDamage(new DamageContext(5f));
                hurt|=health.Current<before;
                lifted|=view.ShownLift>0f;
                overLava|=!FoundryMap.Contains(movement.Motion.X,movement.Motion.Y,0f);
                Assert.That(movement.transform.position.x,Is.EqualTo(movement.Motion.X).Within(1e-4f),"The hero's place is the shadow's.");
                yield return Frame(movement);
            }
            Assert.That(jump.IsAirborne,Is.False,"It lands.");
            // Raised as it landed, in this frame's Update; the view's LateUpdate has not aged it yet.
            Assert.That(view.IsLandingDustShown,Is.True,"A little dust where it landed.");
            Assert.That(view.IsEdgeDustShown,Is.False,"No edge stopped it.");
            Assert.That(lifted,Is.True,"The body rose off its shadow.");
            Assert.That(overLava,Is.True,"Its ground track crossed the lava.");
            Assert.That(hurt,Is.True,"No guard mid-air: a blow lands where the shadow stands (the owner's 5B).");
            Assert.That(movement.Motion.X,Is.GreaterThan(lipEast+HeroMotion.EdgeMargin),"It landed across the channel.");
            Assert.That(movement.Motion.Y,Is.EqualTo(fromY).Within(.01f));
            Assert.That(FoundryMap.Contains(movement.Motion.X,movement.Motion.Y,HeroMotion.EdgeMargin),Is.True);
            yield return Frame(movement);
            Assert.That(view.ShownLift,Is.Zero,"Landed, the body stands on its shadow.");

            yield return DoubleTap(movement);
            Assert.That((jump.Jumps,jump.LastRefusal,jump.IsAirborne),Is.EqualTo((1,JumpRefusal.Cooldown,false)),"In the cooldown a double tap is refused.");
            yield return Frames(movement,Mathf.CeilToInt(JumpRule.RechargeSeconds/Step)+2);
            Assert.That((jump.ChargesLeft,jump.IsAirborne),Is.EqualTo((1,false)),"The charge is back, and nothing launched by itself.");
            string log=TelemetryText();
            Assert.That(log,Does.Contain("\"jump\""),"The jump is in the run's log.");
            Assert.That(log,Does.Contain("\"jump_refused\""));
            Assert.That(log,Does.Contain("\"double_tap\""));
            LogAssert.NoUnexpectedReceived();
        }

        // The stair held, the first hall begins: the channel goes, nothing is drawn, and a double tap there jumps nothing -
        // the dungeon never jumps - but is counted as a press the phase's end refused.
        [UnityTest, Timeout(120000)] public IEnumerator NoJumpInTheFirstHallAfterThePhase()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            HeroJump jump=encounter.Jump;
            bool left=false;encounter.OutworksLeft+=()=>left=true;
            yield return Frames(movement,30);
            encounter.SkipOutworksClock(OutworksRule.BellSeconds);
            OutworksRule.StairSpot(out float x,out float y);
            Place(movement,x+.3f,y);
            for(int i=0;i<600&&!left;i++)yield return Frame(movement);
            Assert.That(left,Is.True,"The stair held.");
            Assert.That(encounter.IsInOutworks,Is.False);
            Assert.That(encounter.RoomNumber,Is.EqualTo(1),"The first hall.");
            Assert.That(FoundryMap.OutworksChannelOpen,Is.False,"The halls play the court as shipped.");
            yield return Frame(movement);
            Assert.That(setup.GetComponent<OutworksView>().IsChannelShown,Is.False);

            float hallX=movement.Motion.X,hallY=movement.Motion.Y;
            yield return Face(movement,Vector2.down);
            yield return DoubleTap(movement);
            Assert.That(movement.Taps.Recognised,Is.EqualTo(1),"The double tap is read...");
            Assert.That((jump.Jumps,jump.IsAirborne,jump.LastRefusal),Is.EqualTo((0,false,JumpRefusal.NotOutworks)),"...and refused: no jump in the dungeon.");
            Assert.That(jump.ChargesLeft,Is.EqualTo(1),"It spent nothing.");
            Assert.That(movement.TryJump(JumpSource.Button),Is.False,"Nor by the button's press.");
            Assert.That(ArenaFloor.FloorDistanceSquared(hallX,hallY,movement.Motion.X,movement.Motion.Y),Is.LessThan(.2f),
                "The hero stood where it was (but for the one step it faced).");
            Assert.That(TelemetryText(),Does.Contain("\"not_outworks\""),"The refused press is in the run's log.");
            LogAssert.NoUnexpectedReceived();
        }

        // development/jump-button.txt: a round button at the bottom right, clear of the ability button, shown while the
        // phase runs; a press on it jumps (a hop where the hero stands, with no walk remembered); hidden in the first hall,
        // where a press on it does nothing at all.
        [UnityTest, Timeout(120000)] public IEnumerator TheButtonFileShowsAButtonThatJumpsWhileThePhaseRuns()
        {
            yield return Load(true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            HeroJump jump=encounter.Jump;
            var button=Object.FindFirstObjectByType<JumpButtonView>();
            Assert.That(button,Is.Not.Null,"The file adds the button.");
            yield return Frame(movement);
            Assert.That(button.IsShown,Is.True,"Shown while the phase runs.");
            Assert.That(button.Size,Is.InRange(JumpButtonView.MinimumSize,JumpButtonView.MaximumSize));
            Assert.That(button.ShownFill,Is.EqualTo(1f),"Its ring full: the jump is ready.");
            AbilityButtonView ability=null;
            foreach(var candidate in Object.FindObjectsByType<AbilityButtonView>(FindObjectsSortMode.None))if(candidate.Slot==1)ability=candidate;
            Assert.That(ability,Is.Not.Null);
            Assert.That(ScreenRect(button.Rect).Overlaps(ScreenRect(ability.ButtonRect)),Is.False,"Clear of the ability button.");
            Assert.That(button.transform.parent,Is.SameAs(ability.transform.parent),"On the HUD's safe area, beside the skills.");

            float startX=movement.Motion.X,startY=movement.Motion.Y;
            yield return Frames(movement,Mathf.CeilToInt(JumpRule.WalkMemorySeconds/Step)+2);
            Assert.That(button.Press(),Is.True,"A press jumps.");
            Assert.That((jump.Source,jump.Moving),Is.EqualTo((JumpSource.Button,false)),"With no walk remembered, a hop where it stands.");
            Assert.That(movement.Taps.Recognised,Is.Zero,"The button is its own input; the double tap stays on beside it.");
            while(jump.IsAirborne)yield return Frame(movement);
            Assert.That((movement.Motion.X,movement.Motion.Y),Is.EqualTo((startX,startY)));
            yield return Frame(movement);
            Assert.That(button.ShownFill,Is.LessThan(.1f),"Its ring refills from empty as the charge comes back.");

            bool left=false;encounter.OutworksLeft+=()=>left=true;
            encounter.SkipOutworksClock(OutworksRule.BellSeconds);
            OutworksRule.StairSpot(out float x,out float y);
            Place(movement,x+.3f,y);
            for(int i=0;i<600&&!left;i++)yield return Frame(movement);
            Assert.That(left,Is.True);
            yield return Frame(movement);
            Assert.That(button.IsShown,Is.False,"Hidden in the first hall.");
            int refusals=jump.Refusals;
            Assert.That(button.Press(),Is.False);
            Assert.That((jump.Jumps,jump.Refusals),Is.EqualTo((1,refusals)),"Hidden, it takes no press at all.");
            LogAssert.NoUnexpectedReceived();
        }

        // The pit's band glows (its spill's warning); a hero standing just outside it jumps into it and lands before the
        // spill: the spill burns it as it burns a hero that walked there - the jump guards nothing.
        [UnityTest, Timeout(90000)] public IEnumerator AJumpIntoALiveEruptionMarkIsBurntByTheSpill()
        {
            yield return Load();
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var health=movement.GetComponent<Health>();
            HeroJump jump=encounter.Jump;
            PitEruptionService pit=setup.Pit;
            for(int i=0;i<600&&!pit.IsRunning;i++)yield return Frame(movement);
            Assert.That(pit.IsRunning,Is.True,"The horde stands: the pit's clock runs.");
            // Just outside the band east of the pit, facing it.
            FoundryMap.ToFloor(FoundryMap.PitEast+PitEruptionRule.Reach+.6f,8f,out float x,out float y);
            Place(movement,x,y);
            Assert.That(PitEruptionRule.InBand(movement.Motion.X,movement.Motion.Y),Is.False,"It starts outside the mark.");
            float burnt=0f;bool erupted=false,airborneAtSpill=true;
            health.Damaged+=context=>{if(pit.IsBurningHero)burnt+=context.Amount;};
            pit.Erupted+=()=>{erupted=true;airborneAtSpill=jump.IsAirborne;};
            pit.Clock.Step(PitEruptionRule.Period-PitEruptionRule.Warning-pit.Clock.Seconds+.02f);
            Assert.That(pit.Clock.IsWarning,Is.True,"The band glows: a live mark.");

            FoundryMap.ToFloor(-1f,0f,out float wx,out float wy);
            yield return Face(movement,new Vector2(wx,wy));
            yield return DoubleTap(movement);
            Assert.That((jump.Jumps,jump.Moving,jump.IsEdgeStop),Is.EqualTo((1,true,false)),"It jumps toward the pit, onto the band.");
            while(jump.IsAirborne)yield return Frame(movement);
            Assert.That(PitEruptionRule.InBand(movement.Motion.X,movement.Motion.Y),Is.True,"It landed in the glowing band.");
            Assert.That(erupted,Is.False,"Before the spill.");
            float landedX=movement.Motion.X,landedY=movement.Motion.Y;
            for(int i=0;i<600&&!erupted;i++)yield return Frame(movement);
            Assert.That(erupted,Is.True,"The pit spills.");
            Assert.That(airborneAtSpill,Is.False);
            Assert.That((movement.Motion.X,movement.Motion.Y),Is.EqualTo((landedX,landedY)),"It stood where it landed.");
            Assert.That(pit.LastHeroBurnt,Is.True,"The spill finds the hero in its mark...");
            Assert.That(burnt,Is.EqualTo(health.Maximum*PitEruptionRule.FloorOne.HeroShare*(1f-health.State.DamageReduction)).Within(.01f),
                "...and burns it as it burns any hero standing there: its share, through the hero's own armour and nothing more.");
            LogAssert.NoUnexpectedReceived();
        }

        // A RectTransform's box on the screen (the HUD's canvas is an overlay, where world and screen are one).
        private static Rect ScreenRect(RectTransform rect)
        {
            var corners=new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
        }
    }
}
