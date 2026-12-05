using System.Collections;
using System.IO;
using Cryptforge.Combat;
using Cryptforge.Content;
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
    // The foundry floor's continuous horde (docs/27 decision 9): it walks in beside the node waves, the hero fights it as
    // it fights them, it pays a share of its experience and no gold, and it never holds a wave's end back.
    public sealed class HordeFlowTests
    {
        [UnitySetUp] public IEnumerator Begin(){TestProfile.Begin();Time.timeScale=1;yield return null;}
        [UnityTearDown] public IEnumerator End()
        {
            Time.timeScale=1;Time.captureDeltaTime=0;var old=SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Horde cleanup"));
            yield return SceneManager.UnloadSceneAsync(old);TestProfile.End();
        }

        private static IEnumerator Load(string region)
        {
            File.WriteAllText(DevelopmentStart.RegionPreviewPath,region);
            yield return SceneManager.LoadSceneAsync("Assets/_Project/Scenes/Gameplay/Gameplay.unity");yield return null;
            foreach(var attack in Object.FindObjectsByType<AttackController>(FindObjectsSortMode.None))attack.enabled=false;
            Object.FindFirstObjectByType<HeroMovementInput>().enabled=false;
        }

        private static IEnumerator Until(System.Func<bool> condition,float seconds)
        {
            float deadline=Time.realtimeSinceStartup+seconds;
            while(!condition()&&Time.realtimeSinceStartup<deadline)yield return null;
        }

        [UnityTest, Timeout(90000)] public IEnumerator TheHordeWalksInBesideTheWavesAndPaysExperienceButNoGold()
        {
            yield return Load("foundry");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            yield return Until(()=>encounters.HordeAliveCount>=3,15);
            Assert.That(encounters.IsHordeActive,Is.True,"The foundry floor has a horde.");
            Assert.That(encounters.HordeAliveCount,Is.GreaterThanOrEqualTo(3),"It walks in on its own.");
            Assert.That(encounters.HordeAliveCount,Is.LessThanOrEqualTo(encounters.HordeTarget));
            Assert.That(encounters.AllAliveCount,Is.LessThanOrEqualTo(HordeRule.SceneCap),"Never past the phone's cap.");
            int waveAlive=encounters.AliveEnemyCount;
            Health horde=null;
            for(int i=0;i<encounters.HordeEnemyCount&&horde==null;i++){var h=encounters.HordeEnemyAt(i);if(h!=null&&h.IsAlive)horde=h;}
            Assert.That(horde,Is.Not.Null);
            Assert.That(encounters.GoldRewardOf(horde),Is.Zero,"The horde pays no gold.");
            int authored=encounters.DefinitionOf(horde).ExperienceReward;
            Assert.That(encounters.ExperienceRewardOf(horde),Is.EqualTo(HordeRule.Experience(authored)));
            int drops=setup.Drops.Count;int hordeAlive=encounters.HordeAliveCount;
            horde.ApplyDamage(new DamageContext(PackTestUtility.Lethal));
            Assert.That(encounters.HordeAliveCount,Is.EqualTo(hordeAlive-1));
            Assert.That(encounters.AliveEnemyCount,Is.EqualTo(waveAlive),"A horde kill is not the wave's.");
            Assert.That(setup.Drops.Count,Is.EqualTo(drops+1),"It drops where it fell.");
            var drop=setup.Drops.At(setup.Drops.Count-1);
            Assert.That((drop.Experience,drop.Gold),Is.EqualTo((HordeRule.Experience(authored),0)));
            // The wave ends with the horde still standing: the floor moves on to its next hall.
            int room=encounters.RoomNumber;
            float deadline=Time.realtimeSinceStartup+30;
            while(encounters.RoomNumber==room&&Time.realtimeSinceStartup<deadline)
            {
                if(setup.Choices.IsOpen)setup.Choices.TrySelect(setup.Choices.Current,0);else PackTestUtility.KillWave(encounters);
                yield return null;
            }
            Assert.That(encounters.RoomNumber,Is.EqualTo(room+1),"The halls advance though the horde stands.");
            Assert.That(encounters.IsHordeActive,Is.True);
            // With the wave gone the hero's targeting finds the horde.
            var targeting=Object.FindFirstObjectByType<HeroMovementInput>().GetComponent<Targeting>();
            yield return Until(()=>encounters.HordeAliveCount>0,10);
            Health target=targeting.Acquire(1000f);
            Assert.That(target,Is.Not.Null);Assert.That(encounters.ExperienceRewardOf(target),Is.EqualTo(HordeRule.Experience(encounters.DefinitionOf(target).ExperienceReward)),"The hero aims at the horde.");
            LogAssert.NoUnexpectedReceived();
        }

        // The floor's clock (HordeClock, the owner's five-minute floor): the HUD counts down under the top panel, in ember
        // through the last minute, and once the floor is overrun counts up in red while the horde aims for the scene's cap.
        // The development flag starts the clock three seconds short of the overrun.
        [UnityTest, Timeout(60000)] public IEnumerator TheFloorClockCountsDownAndTheOverrunFloodsTheFloor()
        {
            File.WriteAllText(DevelopmentStart.FloorClockPath,"297");
            yield return Load("foundry");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            var clock=Object.FindFirstObjectByType<RunHud>().FloorClock;
            Assert.That(clock,Is.Not.Null,"The HUD carries the floor's clock.");
            yield return Until(()=>encounters.IsHordeActive&&clock.IsShown,10);
            Assert.That(clock.IsShown,Is.True,"Shown wherever a horde runs.");
            Assert.That(encounters.FloorClockSeconds,Is.InRange(297f,300f));
            Assert.That(clock.ShownText,Does.Match("^0:0[0-3]$"),"Seconds left before the overrun.");
            Assert.That(clock.IsOverrunShown,Is.False);
            float before=encounters.FloorClockSeconds;
            yield return Until(()=>clock.IsOverrunShown,10);
            Assert.That(encounters.FloorClockSeconds,Is.GreaterThan(before),"The clock runs with the fight.");
            Assert.That(encounters.IsFloorOvertime,Is.True);
            Assert.That(clock.IsOverrunShown,Is.True,"Overrun: the clock says so.");
            Assert.That(clock.ShownText,Does.StartWith("OVERRUN +0:0"));
            Assert.That(encounters.HordeTarget,Is.EqualTo(HordeRule.SceneCap),"The horde aims for the scene's cap.");
            Assert.That(encounters.FloorClockRemaining,Is.Zero);
            // A horde enemy that walked in after the overrun pays nothing.
            // Slots are reused, so the newcomer is read by the slot its arrival names.
            int lateSlot=-1;System.Action<int> arrived=slot=>lateSlot=slot;encounters.HordeEnemySpawned+=arrived;
            yield return Until(()=>lateSlot>=0,10);
            encounters.HordeEnemySpawned-=arrived;
            Assert.That(lateSlot,Is.GreaterThanOrEqualTo(0),"The overrun keeps walking in.");
            Health late=encounters.HordeEnemyAt(lateSlot);
            Assert.That(late,Is.Not.Null);
            Assert.That(encounters.ExperienceRewardOf(late),Is.Zero,"The overrun is a reason to leave, not a farm.");
            LogAssert.NoUnexpectedReceived();
        }

        // Presentation only: a newcomer fades in rather than popping into being, and a fallen one's bar goes at once while
        // its pooled remains fade (and settle) away before the encounter retires the body.
        [UnityTest, Timeout(90000)] public IEnumerator AHordeEnemyFadesInAndAFallenOneFadesOut()
        {
            yield return Load("foundry");
            // Even frames, so a slow batch frame cannot step over the short fades this watches.
            Time.captureDeltaTime=1f/60;
            var encounters=Object.FindFirstObjectByType<CombatSetup>().Encounters;
            Health fresh=null;float startAlpha=-1f,spawnedAt=0f;
            System.Action<int> spawned=slot=>
            {
                if(fresh!=null)return;
                fresh=encounters.HordeEnemyAt(slot);
                startAlpha=fresh.GetComponent<EnemyLookView>().Body.color.a;
                spawnedAt=Time.time;
            };
            // The effects view listened first, so the arrival has begun by the time this hears of the newcomer.
            encounters.HordeEnemySpawned+=spawned;
            yield return Until(()=>fresh!=null,15);
            encounters.HordeEnemySpawned-=spawned;
            Assert.That(fresh,Is.Not.Null,"A horde enemy walks in.");
            var look=fresh.GetComponent<EnemyLookView>();
            Assert.That(startAlpha,Is.LessThan(1f),"It appears faded, not whole.");
            float last=startAlpha;bool between=false;
            float deadline=Time.realtimeSinceStartup+10;
            while(Time.time-spawnedAt<.4f&&Time.realtimeSinceStartup<deadline)
            {
                yield return null;
                float alpha=look.Body.color.a;
                Assert.That(alpha,Is.GreaterThanOrEqualTo(last),"The arrival only ever brightens.");
                between|=alpha>0f&&alpha<1f;
                last=alpha;
            }
            Assert.That(Time.time-spawnedAt,Is.GreaterThanOrEqualTo(.4f),"The arrival had its game time.");
            Assert.That(between,Is.True,"It fades in over frames.");
            Assert.That(look.Body.color.a,Is.EqualTo(1f),"Whole within 0.4 s.");
            Assert.That(look.ArrivalProgress,Is.EqualTo(1f));
            Assert.That(look.Body.transform.localPosition,Is.EqualTo(Vector3.zero),"Risen to its rest.");
            foreach(var part in look.Bar.GetComponentsInChildren<SpriteRenderer>())Assert.That(part.color.a,Is.EqualTo(1f));

            var set=look.PaintedArt;
            Assert.That(set,Is.Not.Null,"The foundry's horde wears painted art, whose remains are its fall.");
            Assert.That(fresh.IsAlive,Is.True);
            fresh.ApplyDamage(new DamageContext(PackTestUtility.Lethal));
            Assert.That(look.Bar.gameObject.activeSelf,Is.False,"The bar hides at once.");
            Assert.That(look.Body.gameObject.activeSelf,Is.False,"The standing body gives way to its remains.");
            SpriteRenderer remains=null;
            // Each of the Foundry's kinds falls in a death of its own (art round 3); a set without one, in the two remains.
            Sprite first=set.HasOwnDeath?set.GetOwnDeath(look.RearFacing)[0]:set.Death[0];
            foreach(var renderer in GameObject.Find("Combat Effects").GetComponentsInChildren<SpriteRenderer>())
                if(renderer.enabled&&renderer.sprite==first)remains=renderer;
            Assert.That(remains,Is.Not.Null,"The fall shows where it happened.");
            float fallAlpha=remains.color.a,fallY=remains.transform.position.y,fellAt=Time.time;
            float faded=fallAlpha,lowest=fallY;
            deadline=Time.realtimeSinceStartup+10;
            while(remains.enabled&&Time.time-fellAt<HordeRule.RetireSeconds&&Time.realtimeSinceStartup<deadline)
            {
                yield return null;
                if(!remains.enabled)break;
                Assert.That(remains.color.a,Is.LessThanOrEqualTo(faded),"The remains only ever fade.");
                faded=remains.color.a;lowest=Mathf.Min(lowest,remains.transform.position.y);
            }
            Assert.That(faded,Is.LessThan(fallAlpha),"The remains fade out.");
            Assert.That(lowest,Is.LessThan(fallY),"They settle into the floor as they go.");
            Assert.That(remains.enabled,Is.False,"Gone before the encounter retires the body.");
            LogAssert.NoUnexpectedReceived();
        }

        // The forge freezes the horde and the floor's clock while it stands - its offer and the second after it - and only
        // then: the walk from it to the next hall's district is the horde's, as every other walk is. IsInNonCombatRoom, which
        // the horde reads, was set by the forge and cleared only by a wave's or a swarm's spawn, and a marked hall spawns
        // nothing until it is reached: on Floor_EmberHalls the horde stood still and the clock stopped from the forge to the
        // Captain's Post, five to nine seconds a floor in the simulation (the run flow's review, 2026-11-11).
        [UnityTest, Timeout(180000)] public IEnumerator TheWalkFromTheForgeToTheNextHallIsTheHordes()
        {
            yield return Load("foundry");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            var hero=Object.FindFirstObjectByType<HeroMovementInput>().transform;var heroHealth=hero.GetComponent<Health>();
            // Floor_EmberHalls as the foundry plays it: three halls, each after the first at its own district, then the forge.
            float deadline=Time.realtimeSinceStartup+120;
            while(!AtForge(setup)&&!setup.Run.HasEnded&&Time.realtimeSinceStartup<deadline)
            {
                KeepUp(setup,heroHealth);
                if(encounters.IsRoomSiteOpen)hero.position=new Vector3(encounters.RoomSiteFloorX,ArenaFloor.WorldY(encounters.RoomSiteFloorY),0);
                else if(!encounters.IsInNonCombatRoom)PackTestUtility.KillWave(encounters);
                yield return null;
            }
            Assert.That(AtForge(setup),Is.True,$"The forge is reached; stopped in room {encounters.RoomNumber}.");
            Assert.That(encounters.IsHordeActive,Is.True);

            // The forge holds the clock through its offer and the second after it.
            float atForge=encounters.FloorClockSeconds;
            Assert.That(setup.Choices.TrySelect(setup.Choices.Current,0),Is.True,"Mend.");
            float end=Time.time+.4f;
            deadline=Time.realtimeSinceStartup+20;
            while(Time.time<end&&Time.realtimeSinceStartup<deadline){KeepUp(setup,heroHealth);yield return null;}
            Assert.That(encounters.IsInNonCombatRoom,Is.True,"Still the forge's second.");
            Assert.That(encounters.FloorClockSeconds,Is.EqualTo(atForge),"The forge holds the floor's clock.");
            while(!encounters.IsRoomSiteOpen&&Time.realtimeSinceStartup<deadline){KeepUp(setup,heroHealth);yield return null;}
            Assert.That(encounters.IsRoomSiteOpen,Is.True,"The Captain's Post waits at its district.");
            Assert.That(encounters.CurrentRoom.Kind,Is.EqualTo(RoomKind.Elite));
            Assert.That(encounters.IsInNonCombatRoom,Is.False,"The forge is behind the hero.");

            // The walk is the horde's: the floor's clock runs on it, the hero standing where the forge found it.
            float walkFrom=encounters.FloorClockSeconds;
            end=Time.time+1f;
            deadline=Time.realtimeSinceStartup+20;
            while(Time.time<end&&Time.realtimeSinceStartup<deadline){KeepUp(setup,heroHealth);yield return null;}
            Assert.That(Time.time,Is.GreaterThanOrEqualTo(end),"Game time passed.");
            Assert.That(encounters.IsRoomSiteOpen,Is.True,"The hero has not walked onto the Post.");
            Assert.That(encounters.IsHordeActive,Is.True);
            Assert.That(encounters.FloorClockSeconds,Is.GreaterThan(walkFrom+.5f),"The floor's clock runs on the walk.");
            LogAssert.NoUnexpectedReceived();
        }

        // The forge's frozen horde holds its strikes too (2026-12-05: HordeRule.HoldsStrike, through EncounterController's
        // HordeFightHold): through the forge's pick and the second after it a horde enemy frozen with the hero in its reach
        // neither readies nor strikes, where before it struck on at a hero the frozen crowd still stood round; once the
        // floor moves on from the forge the hold lets go and it strikes.
        [UnityTest, Timeout(180000)] public IEnumerator TheForgesFrozenHordeHoldsItsStrikes()
        {
            yield return Load("foundry");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            var hero=Object.FindFirstObjectByType<HeroMovementInput>().transform;var heroHealth=hero.GetComponent<Health>();
            float deadline=Time.realtimeSinceStartup+120;
            while(!AtForge(setup)&&!setup.Run.HasEnded&&Time.realtimeSinceStartup<deadline)
            {
                KeepUp(setup,heroHealth);
                if(encounters.IsRoomSiteOpen)hero.position=new Vector3(encounters.RoomSiteFloorX,ArenaFloor.WorldY(encounters.RoomSiteFloorY),0);
                else if(!encounters.IsInNonCombatRoom)PackTestUtility.KillWave(encounters);
                yield return null;
            }
            Assert.That(AtForge(setup),Is.True,$"The forge is reached; stopped in room {encounters.RoomNumber}.");
            Assert.That(encounters.IsInNonCombatRoom,Is.True);

            // A horde enemy standing at the forge whose attacker the load left on - out of the pit's band if one is, so no
            // spill fells it meanwhile - and the hero set down in its reach.
            AttackController frozen=null;
            for(int pass=0;pass<2&&frozen==null;pass++)
            for(int i=0;i<encounters.HordeEnemyCount&&frozen==null;i++)
            {
                Health enemy=encounters.HordeEnemyAt(i);
                if(enemy==null||!enemy.IsAlive||!enemy.GetComponent<AttackController>().enabled)continue;
                Vector3 p=enemy.transform.position;
                if(pass==0&&PitEruptionRule.InBand(p.x,ArenaFloor.FloorY(p.y)))continue;
                frozen=enemy.GetComponent<AttackController>();
            }
            Assert.That(frozen,Is.Not.Null,"A horde enemy stands at the forge.");
            Assert.That(frozen.FightHold,Is.SameAs(encounters.HordeFightHold),"The horde's own hold.");
            Assert.That(frozen.FightHold(),Is.True,"The forge holds it.");
            Vector3 at=frozen.transform.position;
            hero.position=new Vector3(at.x+frozen.Weapon.Range*.5f,at.y,0);
            int struck=frozen.AttackCount;float cooldown=frozen.Weapon.CooldownRemaining;

            Assert.That(setup.Choices.TrySelect(setup.Choices.Current,0),Is.True,"Mend.");
            float picked=Time.time;
            deadline=Time.realtimeSinceStartup+20;
            while(encounters.IsInNonCombatRoom&&Time.realtimeSinceStartup<deadline)
            {
                Assert.That(frozen.FightHold(),Is.True,"The forge holds its strike.");
                Assert.That((frozen.AttackCount,frozen.Weapon.CooldownRemaining),Is.EqualTo((struck,cooldown)),
                    "Frozen with the hero in its reach, it neither readies nor strikes.");
                KeepUp(setup,heroHealth);yield return null;
            }
            Assert.That(Time.time-picked,Is.GreaterThan(.9f),"The forge's second passed.");
            Assert.That(encounters.IsInNonCombatRoom,Is.False,"The floor moved on from the forge.");
            Assert.That(frozen.FightHold(),Is.False,"The hold lets go with it.");

            float end=Time.time+3f;
            deadline=Time.realtimeSinceStartup+20;
            while(frozen.AttackCount==struck&&Time.time<end&&Time.realtimeSinceStartup<deadline){KeepUp(setup,heroHealth);yield return null;}
            Assert.That(frozen.AttackCount,Is.GreaterThan(struck),"Once the hold lets go it strikes the hero in its reach.");
            LogAssert.NoUnexpectedReceived();
        }

        // On the walk from the forge the HUD names the hall ahead, not the forge: the forge's lines stayed on the enemy and
        // status labels to the Captain's Post, as only the next enemy's replaced them (the run flow's review, 2026-11-11).
        [UnityTest, Timeout(180000)] public IEnumerator TheHudNamesTheNextHallOnTheWalkFromTheForge()
        {
            yield return Load("foundry");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            var hero=Object.FindFirstObjectByType<HeroMovementInput>().transform;var heroHealth=hero.GetComponent<Health>();
            float deadline=Time.realtimeSinceStartup+120;
            while(!AtForge(setup)&&!setup.Run.HasEnded&&Time.realtimeSinceStartup<deadline)
            {
                KeepUp(setup,heroHealth);
                if(encounters.IsRoomSiteOpen)hero.position=new Vector3(encounters.RoomSiteFloorX,ArenaFloor.WorldY(encounters.RoomSiteFloorY),0);
                else if(!encounters.IsInNonCombatRoom)PackTestUtility.KillWave(encounters);
                yield return null;
            }
            Assert.That(AtForge(setup),Is.True,$"The forge is reached; stopped in room {encounters.RoomNumber}.");
            string forge=encounters.CurrentRoom.DisplayName,forgeStatus=HudLabel("Status Label");
            Assert.That(HudLabel("Enemy Label"),Is.EqualTo(forge),"The forge is named while it stands.");
            Assert.That(forgeStatus,Is.Not.Empty);

            Assert.That(setup.Choices.TrySelect(setup.Choices.Current,0),Is.True,"Mend.");
            deadline=Time.realtimeSinceStartup+20;
            while(!encounters.IsRoomSiteOpen&&Time.realtimeSinceStartup<deadline){KeepUp(setup,heroHealth);yield return null;}
            Assert.That(encounters.IsRoomSiteOpen,Is.True,"The Captain's Post waits at its district.");
            yield return null;
            string hall=encounters.CurrentRoom.DisplayName;
            Assert.That(hall,Is.Not.EqualTo(forge));
            Assert.That(HudLabel("Enemy Label"),Is.EqualTo(hall),"The hall ahead is named on the walk.");
            Assert.That(HudLabel("Status Label"),Is.Not.EqualTo(forgeStatus),"The forge's line is gone.");
            LogAssert.NoUnexpectedReceived();
        }

        // The walk from a combat room reads true as the walk from the forge does: the last enemy's health and the room's
        // victory line stayed on the enemy and status labels until the next hall spawned (the run flow's review, 2026-11-11).
        [UnityTest, Timeout(120000)] public IEnumerator TheHudNamesTheNextHallOnTheWalkFromACombatRoom()
        {
            yield return Load("foundry");
            var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
            var heroHealth=Object.FindFirstObjectByType<HeroMovementInput>().GetComponent<Health>();
            var hud=Object.FindFirstObjectByType<RunHud>();
            // The first hall's waves fall where they stand; each one's victory shows for a second before the floor moves on.
            string fight=null,victory=null;
            float deadline=Time.realtimeSinceStartup+60;
            while(!encounters.IsRoomSiteOpen&&!setup.Run.HasEnded&&Time.realtimeSinceStartup<deadline)
            {
                KeepUp(setup,heroHealth);
                if(encounters.IsCleared){fight=HudLabel("Enemy Label");victory=HudLabel("Status Label");}
                else PackTestUtility.KillWave(encounters);
                yield return null;
            }
            Assert.That(encounters.IsRoomSiteOpen,Is.True,$"The second hall waits at its district; stopped in room {encounters.RoomNumber}.");
            Assert.That(encounters.RoomNumber,Is.EqualTo(2),"The walk is the one after the first hall.");
            Assert.That(victory,Is.Not.Null.And.Not.Empty,"The first hall's victory was shown before the walk.");
            yield return null;
            string hall=encounters.CurrentRoom.DisplayName;
            Assert.That(fight,Is.Not.EqualTo(hall));
            Assert.That(HudLabel("Enemy Label"),Is.EqualTo(hall),"The hall ahead is named on the walk, not the last enemy.");
            Assert.That(HudLabel("Status Label"),Is.Empty,"The fight's victory line is gone.");
            Assert.That(hud.ShownEnemy,Is.Null,"The bar shows nobody.");
            LogAssert.NoUnexpectedReceived();
        }

        // The pause overlay's language toggle on the walk between halls: the readout names the hall ahead in the language
        // chosen, at once while the pause is open and as the pause shows it. The walk's line is kept once, as the room is
        // left (RunHud.RefreshEncounter), and the toggle wrote that line again in the language it had been named in until
        // the next hall's spawn (the visual-state review, 2026-12-05). Floor 1's halls have their Turkish names (docs/60).
        [UnityTest, Timeout(120000)] public IEnumerator TheHallAheadIsNamedInTheLanguageTheToggleChoseOnTheWalk()
        {
            Language? language=Loc.Override;
            try
            {
                yield return Load("foundry");
                var setup=Object.FindFirstObjectByType<CombatSetup>();var encounters=setup.Encounters;
                var heroHealth=Object.FindFirstObjectByType<HeroMovementInput>().GetComponent<Health>();
                var hud=Object.FindFirstObjectByType<RunHud>();
                float deadline=Time.realtimeSinceStartup+60;
                while(!encounters.IsRoomSiteOpen&&!setup.Run.HasEnded&&Time.realtimeSinceStartup<deadline)
                {
                    KeepUp(setup,heroHealth);
                    if(!encounters.IsCleared)PackTestUtility.KillWave(encounters);
                    yield return null;
                }
                Assert.That(encounters.IsRoomSiteOpen,Is.True,$"The second hall waits at its district; stopped in room {encounters.RoomNumber}.");
                yield return null;
                // Any offer the last kills raised answered, so the player may pause on the walk.
                deadline=Time.realtimeSinceStartup+20;
                while(!setup.Pause.CanPause&&Time.realtimeSinceStartup<deadline){KeepUp(setup,heroHealth);yield return null;}
                Assert.That(setup.Pause.CanPause,Is.True,"No offer left open.");
                Assert.That(encounters.IsRoomSiteOpen,Is.True,"Still on the walk.");
                Assert.That(hud.ShownEnemy,Is.Null,"Nobody stands to show: the walk's line.");
                RoomDefinition hall=encounters.CurrentRoom;
                string english=hall.DisplayName;
                Assert.That(HudLabel("Enemy Label"),Is.EqualTo(english),"The hall ahead is named on the walk.");

                Assert.That(setup.Pause.TryPause(),Is.True);
                var enemy=GameObject.Find("Enemy Label").GetComponent<UnityEngine.UI.Text>();
                Assert.That(enemy.text,Is.EqualTo(english),"The pause opens on it.");
                Loc.Override=Language.Turkish;
                string turkish=hall.DisplayName;
                Assert.That(turkish,Is.Not.EqualTo(english),"The hall has its Turkish name.");
                Assert.That(enemy.text,Is.EqualTo(turkish),"The toggle names the hall ahead in Turkish at once.");
                Assert.That(PauseReadout.Line("Enemy Label"),Is.EqualTo(turkish),"As the pause shows it.");
                Loc.Override=Language.English;
                Assert.That(enemy.text,Is.EqualTo(english),"And in English again.");
                Assert.That(setup.Pause.TryResume(),Is.True);

                // Toggled while the readout is hidden (the pause shut), the line waits for the pause and opens in it.
                Loc.Override=Language.Turkish;
                Assert.That(setup.Pause.TryPause(),Is.True);
                Assert.That(enemy.text,Is.EqualTo(turkish),"The pause opens on the hall's Turkish name.");
                Assert.That(setup.Pause.TryResume(),Is.True);
                Loc.Override=Language.English;
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Loc.Override=language;
            }
        }

        // A line of the pause screen's readout, as the pause shows it (PauseReadout).
        private static string HudLabel(string name)
        {
            PauseReadout.Write();
            foreach(var label in Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(label.name==name)return label.text;
            Assert.Fail($"The HUD has no {name}.");return null;
        }

        private static bool AtForge(CombatSetup setup)=>setup.Choices.Current!=null&&setup.Choices.Current.Kind==ChoiceKind.Forge;

        // Every offer but the forge's answered with its first card, and the hero kept standing.
        private static void KeepUp(CombatSetup setup,Health hero)
        {
            for(int i=0;i<4&&setup.Choices.IsOpen&&!AtForge(setup);i++)setup.Choices.TrySelect(setup.Choices.Current,0);
            if(hero.IsAlive)hero.Heal(hero.Maximum);
        }

        [UnityTest, Timeout(90000)] public IEnumerator TheHallArenaHasNoHorde()
        {
            yield return Load("hall");
            var encounters=Object.FindFirstObjectByType<CombatSetup>().Encounters;
            float until=Time.realtimeSinceStartup+3;
            while(Time.realtimeSinceStartup<until)yield return null;
            Assert.That(encounters.IsHordeActive,Is.False);Assert.That(encounters.HordeAliveCount,Is.Zero);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
