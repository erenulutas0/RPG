using System.Collections;
using System.IO;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Localisation;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/62's P0a behind development/outworks.txt: floor 1 of the foundry begins with the Outworks phase - its anvils
    // capture into a card offer, the Keeper walks on and its fall hands over the key, a pad - stood on, never walked across -
    // carries the hero over the pit untouched, the edge arrows name the way in Turkish inside the screen, the Bell raises
    // the swarm and opens the stair, and the stair held leads into the floor's first hall on the same clock. Without the
    // file the floor begins with its first hall as shipped.
    //
    // Two things about Unity's frame these tests read by. A coroutine's "yield return null" resumes after every Update and
    // before any LateUpdate: an Update's change (the leap landing, the Keeper walking on, the stair held) is seen at once,
    // but a view that draws it in its LateUpdate (OutworksView) shows it a frame later - the tests wait that frame (Drawn)
    // before reading a view. And the first frame after a batch-mode scene load is long, its deltaTime a spike that could
    // walk the hero past a pad or through half an arc in one step: every frame here is a fixed 1/60 s of game time
    // (Time.captureDeltaTime, as HordePacingMeasurement plays), so a step is a step.
    public sealed class OutworksFlowTests
    {
        private const float Step = 1f / 60f;

        [UnitySetUp] public IEnumerator Begin(){TestProfile.Begin();Time.timeScale=1;Time.captureDeltaTime=Step;yield return null;}
        [UnityTearDown] public IEnumerator End()
        {
            Time.captureDeltaTime=0f;Time.timeScale=1;var old=SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Outworks flow cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);TestProfile.End();
        }

        // The shipped floor 1 on the foundry, with the switch on or not; nothing strikes and the stick is the test's.
        private static IEnumerator Load(bool outworks,bool walks=false)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.OutworksPath));
            File.WriteAllText(DevelopmentStart.RegionPreviewPath,"foundry");
            if(outworks)File.WriteAllText(DevelopmentStart.OutworksPath,"on");
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");yield return null;
            foreach(var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))attack.enabled=false;
            Object.FindFirstObjectByType<HeroMovementInput>().enabled=walks;
        }

        // Game time until the condition holds, with a real-time bound; the hero healed every frame so the horde's walk-ins
        // (their strikes on) never end the test, and no offer left open.
        private static IEnumerator Until(CombatSetup setup,System.Func<bool> condition,float seconds,bool answer=true)
        {
            float deadline=Time.realtimeSinceStartup+seconds;
            Health hero=setup.Encounters!=null?Object.FindFirstObjectByType<HeroMovementInput>().GetComponent<Health>():null;
            while(!condition()&&Time.realtimeSinceStartup<deadline)
            {
                if(hero!=null&&hero.IsAlive)hero.Heal(hero.Maximum);
                if(answer)Answer(setup);
                yield return null;
            }
            if(answer)Answer(setup);
        }

        private static void Answer(CombatSetup setup)
        {
            for(int i=0;i<8&&setup.Choices.Current!=null&&setup.Choices.Current.Kind==ChoiceKind.Upgrade;i++)
                Assert.That(setup.Choices.TrySelect(setup.Choices.Current,0),Is.True);
        }

        private static IEnumerator Seconds(CombatSetup setup,float seconds)
        {
            float end=Time.time+seconds;
            yield return Until(setup,()=>Time.time>=end,seconds+10f);
        }

        private static void Put(Transform hero,float x,float y)=>hero.position=new Vector3(x,ArenaFloor.WorldY(y),hero.position.z);

        // One frame more, so the views' LateUpdate has drawn what this frame's Updates changed.
        private static IEnumerator Drawn()
        {
            yield return null;
        }

        private static string TelemetryText()
        {
            var text=new System.Text.StringBuilder();
            string folder=Cryptforge.Analytics.TelemetryLocation.Resolve();
            // Sharing write access: the scene still recording holds the current file open (TelemetryRuntime.HoldFile).
            if(Directory.Exists(folder))foreach(string file in Directory.GetFiles(folder,"*",SearchOption.AllDirectories))
                using(var reader=new StreamReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)))text.Append(reader.ReadToEnd());
            return text.ToString();
        }

        [UnityTest, Timeout(90000)] public IEnumerator TheOutworksBeginsFloorOneBeforeItsFirstHall()
        {
            yield return Load(true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            Assert.That(encounter.PlaysOutworks,Is.True,"The file turns the probe on.");
            Assert.That(encounter.IsInOutworks,Is.True,"The floor begins with the Outworks.");
            Assert.That(encounter.Leap,Is.Not.Null);
            Assert.That(Object.FindFirstObjectByType<HeroMovementInput>().Leap,Is.SameAs(encounter.Leap),"The pads are the hero's walk's.");
            Assert.That(encounter.RoomNumber,Is.Zero,"No hall yet.");
            Assert.That(encounter.AliveEnemyCount,Is.Zero,"No wave stands.");
            yield return Seconds(setup,1.5f);
            Assert.That(encounter.IsHordeActive,Is.True,"The floor's horde walks the court from the first frame.");
            Assert.That(encounter.Outworks.Seconds,Is.GreaterThan(1f),"The phase's clock runs.");
            Assert.That(encounter.FloorClockSeconds,Is.EqualTo(encounter.Outworks.Seconds).Within(.1f),"One clock for the floor.");
            var view=setup.GetComponent<OutworksView>();
            Assert.That(view,Is.Not.Null);Assert.That(view.IsShown,Is.True,"The phase is drawn.");
            for(int i=0;i<OutworksRule.AnvilCount;i++)Assert.That(view.IsAnvilShown(i),Is.True,"Anvil "+i+" stands.");
            var clock=Object.FindFirstObjectByType<FloorClockView>();
            Assert.That(clock.ShownText,Does.StartWith("Bell in"),"The clock counts to the Bell.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)] public IEnumerator StandingInAnAnvilsRingCapturesItIntoACardOffer()
        {
            yield return Load(true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var view=setup.GetComponent<OutworksView>();
            var hero=Object.FindFirstObjectByType<HeroMovementInput>().transform;
            int captured=-1;encounter.AnvilCaptured+=anvil=>captured=anvil;
            int bonus=setup.Run.BonusUpgrades;
            float difficulty=setup.HeroStats.Difficulty;
            OutworksRule.AnvilSite(0,out float x,out float y);
            Put(hero,x+.5f,y);
            yield return Seconds(setup,OutworksRule.AnvilChargeSeconds*.5f);
            Assert.That(encounter.Outworks.Anvils.Standing,Is.EqualTo(0),"The hero stands in its ring.");
            Assert.That(view.ShownCharge(0),Is.GreaterThan(0f),"Its charge shows.");
            Assert.That(captured,Is.EqualTo(-1));
            yield return Until(setup,()=>captured>=0,OutworksRule.AnvilChargeSeconds+10f,false);
            Assert.That(captured,Is.EqualTo(0),"The anvil is captured.");
            Assert.That(setup.Run.BonusUpgrades,Is.EqualTo(bonus+1),"Its capture is a card offer.");
            yield return null;
            Assert.That(setup.Choices.Current,Is.Not.Null);
            Assert.That(setup.Choices.Current.Kind,Is.EqualTo(ChoiceKind.Upgrade),"The level-up's card panel opens.");
            Assert.That(setup.HeroStats.Difficulty,Is.EqualTo(difficulty),"An anvil costs no danger, as an altar does.");
            // The offer opening flushed the run's log, the capture before it.
            Assert.That(TelemetryText(),Does.Contain("\"outworks_step\""),"The capture is in the run's log.");
            Answer(setup);
            yield return Seconds(setup,1f);
            Assert.That(encounter.Outworks.Anvils.IsCaptured(0),Is.True);
            Assert.That(view.IsAnvilShown(0),Is.False,"A captured anvil goes dark.");
            Assert.That(setup.Run.BonusUpgrades,Is.EqualTo(bonus+1),"It answers once.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)] public IEnumerator TheKeeperWalksOnAndItsFallHandsOverTheStairKey()
        {
            yield return Load(true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var seal=setup.GetComponent<ExitSealView>();
            bool fell=false;encounter.KeeperFell+=()=>fell=true;
            Assert.That(encounter.IsStairOpen,Is.False,"The stair is sealed.");
            encounter.SkipOutworksClock(OutworksRule.KeeperSpawnSeconds);
            yield return Until(setup,()=>encounter.KeeperLeader!=null,10f);
            Health keeper=encounter.KeeperLeader;
            Assert.That(keeper,Is.Not.Null,"The Keeper walks on.");
            Assert.That(encounter.OutworksKindOf(keeper),Is.EqualTo("keeper"));
            Assert.That(encounter.EliteLeader,Is.SameAs(keeper),"The Keeper is the elite room's Captain.");
            Assert.That(encounter.Outworks.Keeper,Is.EqualTo(KeeperState.Patrolling));
            Assert.That(encounter.AliveEnemyCount,Is.GreaterThan(1),"It walks with its escort.");
            // The Keeper walked on in this frame's Update; its lantern is drawn in this frame's LateUpdate.
            yield return Drawn();
            Assert.That(encounter.KeeperLeader,Is.SameAs(keeper),"It still stands.");
            Assert.That(setup.GetComponent<OutworksView>().IsLanternShown,Is.True,"Its lantern marks it.");
            keeper.ApplyDamage(new DamageContext(10000000f));
            yield return null;
            Assert.That(fell,Is.True);
            Assert.That(encounter.Outworks.KeyHeld,Is.True,"Its fall hands over the Stair Key.");
            Assert.That(encounter.IsStairOpen,Is.True,"The key opens the stair before the Bell.");
            Assert.That(encounter.Outworks.BellRung,Is.False);
            yield return null;
            Assert.That(seal.IsVisible,Is.True,"The open stair's seal stands.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)] public IEnumerator APadCarriesTheHeroOverThePitWhereNoBlowLands()
        {
            yield return Load(true,true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var movement=Object.FindFirstObjectByType<HeroMovementInput>();
            var health=movement.GetComponent<Health>();
            var view=setup.GetComponent<OutworksView>();
            OutworksRule.PadLaunch(0,out float lx,out float ly);
            OutworksRule.PadLanding(0,out float tx,out float ty);
            System.Func<float> fromCentre=()=>Mathf.Sqrt(ArenaFloor.FloorDistanceSquared(movement.Motion.X,movement.Motion.Y,lx,ly));
            // Two units short of the west pad, on the far side from the pit, then walked straight across its centre and on:
            // a walk never launches the hero (the P0a captures' unasked leaps).
            FoundryMap.ToFloor(-21.5f,5f,out float sx,out float sy);
            movement.Motion.Place(sx,sy,ArenaGeometry.Foundry);
            Put(movement.transform,sx,sy);
            Vector2 across=new Vector2(lx-sx,ly-sy).normalized;
            movement.Hold(across);
            bool crossed=false;
            yield return Until(setup,()=>
            {
                crossed|=fromCentre()<OutworksRule.PadTriggerRadius*.5f;
                return encounter.Leap.IsAirborne||(crossed&&fromCentre()>OutworksRule.PadRadius+.5f);
            },10f);
            Assert.That(crossed,Is.True,"The walk crossed the pad's centre.");
            Assert.That(encounter.Leap.IsAirborne,Is.False,"Walking across a pad does not launch the hero.");
            Assert.That(encounter.Leap.Launches,Is.Zero);
            // Back onto its centre, and the stick let go: after the pad's beat, the leap.
            movement.Hold(-across);
            yield return Until(setup,()=>fromCentre()<OutworksRule.PadTriggerRadius*.5f,10f);
            movement.Release();
            float stood=Time.time;
            yield return Until(setup,()=>encounter.Leap.IsAirborne,10f);
            Assert.That(encounter.Leap.IsAirborne,Is.True,"Standing still on the pad's centre launches the hero.");
            Assert.That(Time.time-stood,Is.GreaterThanOrEqualTo(OutworksRule.PadDwellSeconds-.02f),"After the pad's beat.");
            Assert.That(encounter.Leap.Pad,Is.EqualTo(0));
            // The Vanguard is drawn from its rendered set, which hangs beside the body (RenderedCharacterAnimator): the
            // drawing rises with the body's lift in the frame the view sets it, while the shadow keeps the floor and the
            // drawing its sorting.
            var heroView=movement.GetComponent<CombatantView>();
            var drawn=movement.GetComponent<RenderedCharacterAnimator>();
            Assert.That(drawn,Is.Not.Null,"The Vanguard is drawn from its rendered set.");
            Transform shadow=movement.GetComponentInChildren<ContactShadowView>().transform;
            Vector3 shadowRest=shadow.localPosition;
            int drawnOrder=drawn.Renderer.sortingOrder;
            bool overThePit=false,lifted=false,untouched=true,drawnLifted=false,followed=true,grounded=true;
            float deadline=Time.realtimeSinceStartup+10f;
            while(encounter.Leap.IsAirborne&&Time.realtimeSinceStartup<deadline)
            {
                // What the last frame's LateUpdate left: the view's lift on the body, and the drawing placed by it.
                drawnLifted|=drawn.Root.localPosition.y>0f;
                followed&=Mathf.Abs(drawn.Root.localPosition.y-(heroView.Lift+drawn.Shove.y))<1e-5f&&heroView.Lift==view.ShownLift;
                grounded&=shadow.localPosition==shadowRest&&drawn.Renderer.sortingOrder==drawnOrder;
                float before=health.Current;
                health.ApplyDamage(new DamageContext(5f));
                untouched&=health.Current==before;
                overThePit|=!FoundryMap.Contains(movement.Motion.X,movement.Motion.Y,0f);
                lifted|=view.ShownLift>0f;
                yield return null;
            }
            Assert.That(encounter.Leap.IsAirborne,Is.False,"The leap lands.");
            Assert.That(overThePit,Is.True,"The arc crosses the pit.");
            Assert.That(lifted,Is.True,"The body rises off its shadow.");
            Assert.That(drawnLifted,Is.True,"The drawing rises with it: the hero leaps rather than slides.");
            Assert.That(followed,Is.True,"Every frame the drawing stands at the body's lift, in the frame the view set it.");
            Assert.That(grounded,Is.True,"The shadow keeps the floor and the drawing its sorting.");
            Assert.That(untouched,Is.True,"No blow lands on the hero mid-arc.");
            Assert.That(movement.Motion.X,Is.EqualTo(tx).Within(1e-3f));
            Assert.That(movement.Motion.Y,Is.EqualTo(ty).Within(1e-3f));
            Assert.That(movement.transform.position.x,Is.EqualTo(tx).Within(1e-3f),"The hero stands on the landing.");
            Assert.That(encounter.Leap.Launches,Is.EqualTo(1));
            // The leap landed in this frame's Update; the view lowers the body in this frame's LateUpdate.
            yield return Drawn();
            Assert.That(view.ShownLift,Is.EqualTo(0f),"Landed, the body stands on its shadow again.");
            Assert.That(drawn.Root.localPosition.y,Is.EqualTo(drawn.Shove.y),"And the drawing with it.");
            LogAssert.NoUnexpectedReceived();
        }

        // The edge arrows in Turkish (docs/60): the short names, each label whole inside the screen and none on another -
        // the P0a captures had two ANVIL labels stacked on one another and ASCENT STAIR cut by the screen's right edge.
        [UnityTest, Timeout(90000)] public IEnumerator TheEdgeArrowsNameTheWayInTurkishInsideTheScreen()
        {
            yield return Load(true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();
            var view=setup.GetComponent<OutworksView>();
            Language? pinned=Loc.Override;
            try
            {
                Loc.Override=Language.Turkish;
                yield return Seconds(setup,.5f);
                yield return Drawn();
                Assert.That(view.ArrowLabelsShown,Is.GreaterThan(0),"Where the floor begins, the anvils and the stair lie off the screen.");
                Assert.That(view.ArrowsShown,Is.LessThanOrEqualTo(OutworksRule.MaxArrows));
                Camera camera=Camera.main;
                for(int i=0;i<view.ArrowLabelsShown;i++)
                {
                    string label=view.ArrowLabel(i);
                    Assert.That(label,Is.EqualTo("\u00D6RS").Or.EqualTo("MERD\u0130VEN").Or.EqualTo("MUHAFIZ"),"Arrow "+i+" in Turkish.");
                    Bounds box=view.ArrowLabelBounds(i);
                    Vector3 low=camera.WorldToViewportPoint(box.min),high=camera.WorldToViewportPoint(box.max);
                    Assert.That(low.x,Is.GreaterThanOrEqualTo(0f),"Arrow "+i+"'s label inside the screen's left edge.");
                    Assert.That(high.x,Is.LessThanOrEqualTo(1f),"Arrow "+i+"'s label inside the screen's right edge.");
                    Assert.That(low.y,Is.GreaterThanOrEqualTo(0f));Assert.That(high.y,Is.LessThanOrEqualTo(1f));
                    for(int j=0;j<i;j++)
                        Assert.That(box.Intersects(view.ArrowLabelBounds(j)),Is.False,$"Arrows {j} and {i}'s labels apart.");
                }
            }
            finally{Loc.Override=pinned;}
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)] public IEnumerator TheBellRaisesTheSwarmAndOpensTheStair()
        {
            yield return Load(true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            bool rang=false;encounter.BellRang+=()=>rang=true;
            yield return Seconds(setup,.5f);
            encounter.SkipOutworksClock(OutworksRule.BellSeconds);
            Assert.That(rang,Is.True,"The Bell rings at its time.");
            Assert.That(encounter.Outworks.BellRung,Is.True);
            Assert.That(encounter.IsBellSwarm,Is.True,"The swarm rises.");
            Assert.That(encounter.IsStairOpen,Is.True,"The stair opens for everyone.");
            Assert.That(encounter.AliveEnemyCount,Is.EqualTo(OutworksRule.BellWaveSize(0)),"The ladder's first wave walks in.");
            for(int i=0;i<encounter.WaveEnemyCount;i++)
                Assert.That(encounter.OutworksKindOf(encounter.WaveEnemyAt(i)),Is.EqualTo("bell"));
            yield return Seconds(setup,1f);
            Assert.That(encounter.IsInOutworks,Is.True,"The stair must be held to leave.");
            var clock=Object.FindFirstObjectByType<FloorClockView>();
            Assert.That(clock.ShownText,Is.EqualTo("THE BELL - Reach the stair"));
            // A fallen Bell enemy's place fills again after its breath, as a swarm's does.
            Health first=encounter.WaveEnemyAt(0);
            first.ApplyDamage(new DamageContext(10000000f));
            int alive=encounter.AliveEnemyCount;
            yield return Seconds(setup,SwarmRule.RespawnSeconds+.5f);
            Assert.That(encounter.AliveEnemyCount,Is.GreaterThan(alive),"Its place filled again.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(120000)] public IEnumerator HoldingTheStairLeadsIntoTheFirstHallOnTheSameClock()
        {
            yield return Load(true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            var hero=Object.FindFirstObjectByType<HeroMovementInput>().transform;
            bool left=false;encounter.OutworksLeft+=()=>left=true;
            yield return Seconds(setup,.5f);
            encounter.SkipOutworksClock(OutworksRule.BellSeconds);
            OutworksRule.StairSpot(out float x,out float y);
            Put(hero,x+.3f,y);
            yield return Until(setup,()=>left,ExitRule.DwellSeconds+10f);
            Assert.That(left,Is.True,"Standing still on the open stair leaves the Outworks.");
            Assert.That(encounter.IsInOutworks,Is.False);
            Assert.That(encounter.IsStairOpen,Is.False);
            Assert.That(encounter.RoomNumber,Is.EqualTo(1),"The floor's first hall begins.");
            Assert.That(encounter.AliveEnemyCount,Is.GreaterThan(0),"Its wave forms up round the hero.");
            for(int i=0;i<encounter.WaveEnemyCount;i++)
                Assert.That(encounter.OutworksKindOf(encounter.WaveEnemyAt(i)),Is.Null,"No Bell enemy stays.");
            Assert.That(encounter.IsHordeActive,Is.True,"The horde runs on.");
            Assert.That(encounter.FloorClockSeconds,Is.GreaterThanOrEqualTo(OutworksRule.BellSeconds),"On the same floor clock.");
            // The stair was held in this frame's Update; the view hides the phase in this frame's LateUpdate.
            yield return Drawn();
            Assert.That(setup.GetComponent<OutworksView>().IsShown,Is.False,"The phase is no longer drawn.");
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest, Timeout(90000)] public IEnumerator WithoutTheFileFloorOneBeginsWithItsFirstHall()
        {
            yield return Load(false);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounter=setup.Encounters;
            yield return null;
            Assert.That(encounter.PlaysOutworks,Is.False);
            Assert.That(encounter.IsInOutworks,Is.False);
            Assert.That(encounter.Leap,Is.Null);
            Assert.That(Object.FindFirstObjectByType<HeroMovementInput>().Leap,Is.Null);
            Assert.That(setup.GetComponent<OutworksView>(),Is.Null);
            Assert.That(encounter.RoomNumber,Is.EqualTo(1),"The first hall, as shipped.");
            Assert.That(encounter.AliveEnemyCount,Is.GreaterThan(0));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
