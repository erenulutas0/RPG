using System.Collections;
using System.IO;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Economy;
using Cryptforge.Progression;
using Cryptforge.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Cryptforge.Tests
{
    // docs/67's progression and time pressure in the scene (development/progression.txt): past the floor's knee the horde
    // still pays, the HUD's clock says the danger's rank, the crowd climbs towards the cap rather than jumping to it, and
    // without the file the overrun is today's. The development floor clock starts each run near the knee. The gate's magnet
    // (docs/67 section 14): with the gate boss out a drop past the hero's own reach drifts to it; without the file it lies.
    public sealed class ProgressionFlowTests
    {
        [UnitySetUp] public IEnumerator Begin(){TestProfile.Begin();Time.timeScale=1;yield return null;}
        [UnityTearDown] public IEnumerator End()
        {
            Time.timeScale=1;Time.captureDeltaTime=0;var old=SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Progression cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);TestProfile.End();
        }

        private static IEnumerator Load(bool progression, string clock)
        {
            File.WriteAllText(DevelopmentStart.RegionPreviewPath,"foundry");
            File.WriteAllText(DevelopmentStart.FloorClockPath,clock);
            if(progression)File.WriteAllText(DevelopmentStart.ProgressionPath,"on");
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");yield return null;
            foreach(var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))attack.enabled=false;
            Object.FindFirstObjectByType<HeroMovementInput>().enabled=false;
        }

        // Resources/Development/Floor_GateBossProof: the gate floor opening with its single boss.
        private static IEnumerator LoadGate(bool progression)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DevelopmentStart.StartFloorPath));
            File.WriteAllText(DevelopmentStart.StartFloorPath,"floor_gate_boss_proof");
            File.WriteAllText(DevelopmentStart.RegionPreviewPath,"foundry");
            if(progression)File.WriteAllText(DevelopmentStart.ProgressionPath,"on");
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");yield return null;
            foreach(var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))attack.enabled=false;
            Object.FindFirstObjectByType<HeroMovementInput>().enabled=false;
        }

        private static IEnumerator Until(System.Func<bool> condition,float seconds)
        {
            float deadline=Time.realtimeSinceStartup+seconds;
            while(!condition()&&Time.realtimeSinceStartup<deadline)yield return null;
        }

        // The knee crossed: the clock names the danger's rank in place of OVERRUN, a newcomer still pays its share, and the
        // crowd's target has begun its climb to the cap without reaching it.
        [UnityTest, Timeout(60000)] public IEnumerator PastTheKneeTheHordePaysAndTheClockSaysTheDanger()
        {
            yield return Load(true,"297");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            Assert.That(setup.Progression,Is.Not.Null,"progression.txt turns the lever on.");
            Assert.That(setup.Upgrades.Overlevels,Is.True,"...the overlevel with it.");
            var clock=Object.FindFirstObjectByType<RunHud>().FloorClock;
            yield return Until(()=>encounters.IsHordeActive&&clock.IsShown,10);
            Assert.That(encounters.FloorDangerCurve,Is.Not.Null,"The horde grows by the danger curve.");
            yield return Until(()=>clock.IsOverrunShown,10);
            Assert.That(clock.IsOverrunShown,Is.True);
            Assert.That(clock.ShownText,Does.StartWith("DANGER 4 +0:0"),"The rank, not the overrun's word.");
            Assert.That(clock.ShownDangerRank,Is.EqualTo(4));
            Assert.That(encounters.DangerLevel,Is.EqualTo(4));
            Assert.That(encounters.HordeTarget,Is.LessThan(HordeRule.SceneCap),"The crowd climbs to the cap; it does not jump.");
            int lateSlot=-1;System.Action<int> arrived=slot=>lateSlot=slot;encounters.HordeEnemySpawned+=arrived;
            yield return Until(()=>lateSlot>=0,10);
            encounters.HordeEnemySpawned-=arrived;
            Assert.That(lateSlot,Is.GreaterThanOrEqualTo(0),"The horde keeps walking in.");
            Health late=encounters.HordeEnemyAt(lateSlot);
            Assert.That(late,Is.Not.Null);
            int authored=encounters.DefinitionOf(late).ExperienceReward;
            int paid=encounters.ExperienceRewardOf(late);
            Assert.That(paid,Is.GreaterThan(0),"Past the knee the horde still pays: the danger is the reason to leave.");
            Assert.That(paid,Is.EqualTo(HordeRule.Experience(authored)).Or.EqualTo(HordeRule.Experience(authored)*setup.Progression.Danger.ChampionExperience));
            LogAssert.NoUnexpectedReceived();
        }

        // Minutes past the knee the rank has climbed, champions walk in bigger and pay five times, and the clock is violet-red.
        [UnityTest, Timeout(60000)] public IEnumerator MinutesPastTheKneeChampionsWalkIn()
        {
            yield return Load(true,"540");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            var clock=Object.FindFirstObjectByType<RunHud>().FloorClock;
            yield return Until(()=>encounters.IsHordeActive&&clock.IsOverrunShown,10);
            Assert.That(encounters.DangerLevel,Is.EqualTo(8),"Four minutes past the knee: rank 4 + 4.");
            Assert.That(clock.ShownText,Does.StartWith("DANGER 8 +4:0"));
            FloorDanger danger=setup.Progression.Danger;
            Assert.That(danger.ChampionPermille(encounters.DangerSeconds),Is.EqualTo(System.Math.Min(4*danger.ChampionPermillePerMinute,danger.ChampionPermilleCap)));
            Health champion=null;int seen=0;
            System.Action<int> arrived=slot=>
            {
                seen++;Health h=encounters.HordeEnemyAt(slot);
                if(h!=null&&encounters.ExperienceRewardOf(h)>=HordeRule.Experience(encounters.DefinitionOf(h).ExperienceReward)*danger.ChampionExperience)champion=h;
            };
            encounters.HordeEnemySpawned+=arrived;
            yield return Until(()=>champion!=null,20);
            encounters.HordeEnemySpawned-=arrived;
            Assert.That(champion,Is.Not.Null,$"A champion among {seen} walkers.");
            Assert.That(champion.transform.localScale.x,
                Is.EqualTo(encounters.DefinitionOf(champion).Prefab.transform.localScale.x*EncounterController.ChampionBodyScale).Within(1e-4f),
                "A champion stands bigger.");
            LogAssert.NoUnexpectedReceived();
        }

        // The gate's magnet: no magnet before the gate boss; once it has walked out (and the camera is back) a drop lying two
        // units off - past the hero's own reach - is gathered, and its pile drifts across to the hero, nearer each frame.
        [UnityTest, Timeout(90000)] public IEnumerator WithTheGateBossOutADropDriftsToTheHero()
        {
            yield return LoadGate(true);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            Assert.That(setup.Progression,Is.Not.Null,"progression.txt turns the lever on.");
            // The proof floor's gate wave may spawn on the scene's first frames, before this line runs: the magnet is off
            // only while no gate boss stands.
            if(encounters.GateBoss==null)Assert.That(setup.Drops.MagnetRadius,Is.Zero,"No magnet before the gate boss.");
            yield return Until(()=>encounters.GateBoss!=null,10);
            Assert.That(encounters.GateBoss,Is.Not.Null,"The gate floor opens with its boss.");
            Assert.That(setup.Drops.MagnetRadius,Is.EqualTo(DropRule.MagnetRadius),"The magnet is on while the boss stands.");
            yield return Until(()=>!encounters.IsRevealHeld,10);
            Assert.That(encounters.IsRevealHeld,Is.False,"The camera is back on the hero.");
            var hero=Object.FindFirstObjectByType<HeroMovementInput>().transform;
            var view=Object.FindFirstObjectByType<GroundDropView>();
            int lying=setup.Drops.Count,flying=view.FlyingCount,experience=setup.Run.Experience;
            setup.Drops.Add(hero.position.x+2f,ArenaFloor.FloorY(hero.position.y),1,1);
            Assert.That(setup.Drops.Count,Is.EqualTo(lying+1));
            yield return Until(()=>setup.Drops.Count==lying,5);
            Assert.That(setup.Drops.Count,Is.EqualTo(lying),"Two units off, past the hero's own reach, the magnet gathers it.");
            Assert.That(setup.Run.Experience,Is.GreaterThan(experience),"...and it pays.");
            Assert.That(view.FlyingCount,Is.GreaterThan(flying),"Its pile drifts to the hero.");
            Transform drift=view.ShownBody(view.GroundCount+view.FlyingCount-1).transform.parent;
            float before=Vector2.Distance(drift.position,hero.position);
            yield return null;yield return null;
            Assert.That(Vector2.Distance(drift.position,hero.position),Is.LessThan(before),"Across the floor, nearer each frame.");
            LogAssert.NoUnexpectedReceived();
        }

        // Without the file the gate boss brings no magnet: the same drop two units off lies.
        [UnityTest, Timeout(90000)] public IEnumerator WithoutTheFileTheGateBossBringsNoMagnet()
        {
            yield return LoadGate(false);
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            Assert.That(setup.Progression,Is.Null);
            yield return Until(()=>encounters.GateBoss!=null&&!encounters.IsRevealHeld,15);
            Assert.That(encounters.GateBoss,Is.Not.Null,"The gate floor opens with its boss.");
            Assert.That(setup.Drops.MagnetRadius,Is.Zero);
            var hero=Object.FindFirstObjectByType<HeroMovementInput>().transform;
            int lying=setup.Drops.Count;
            setup.Drops.Add(hero.position.x+2f,ArenaFloor.FloorY(hero.position.y),1,1);
            float end=Time.time+.5f,deadline=Time.realtimeSinceStartup+5f;
            while(Time.time<end&&Time.realtimeSinceStartup<deadline)yield return null;
            Assert.That(setup.Drops.Count,Is.EqualTo(lying+1),"Past the hero's own reach it lies, as today.");
            LogAssert.NoUnexpectedReceived();
        }

        // Without the file the overrun is today's: OVERRUN in red, the cap at once, nothing paid.
        [UnityTest, Timeout(60000)] public IEnumerator WithoutTheFileTheOverrunIsTodays()
        {
            yield return Load(false,"297");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            Assert.That(setup.Progression,Is.Null);
            Assert.That(setup.Upgrades.Overlevels,Is.False);
            var clock=Object.FindFirstObjectByType<RunHud>().FloorClock;
            yield return Until(()=>encounters.IsHordeActive&&clock.IsOverrunShown,10);
            Assert.That(encounters.FloorDangerCurve,Is.Null);
            Assert.That(clock.ShownText,Does.StartWith("OVERRUN +0:0"));
            Assert.That(clock.ShownDangerRank,Is.Zero);
            Assert.That(encounters.HordeTarget,Is.EqualTo(HordeRule.SceneCap));
            LogAssert.NoUnexpectedReceived();
        }
    }
}
