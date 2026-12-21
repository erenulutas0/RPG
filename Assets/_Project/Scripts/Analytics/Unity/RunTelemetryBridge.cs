using System;
using Cryptforge.Combat;
using Cryptforge.Content;
using Cryptforge.Economy;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cryptforge.Analytics
{
    // Connects one scene's run recorder to the Unity side: encounter progress, waves, the horde, kills, floor clears, the
    // ability and the skills (each slot's uses, a use that found nothing in reach, the HUD's refused taps and drags begun on
    // a button: AbilityController's events) and the chest reach the pure RunTelemetry through here, as do frames and the
    // app leaving the foreground. The composition root adds it at runtime (it is never placed in a scene) before its own
    // reactions subscribe, and it goes away with the scene, unsubscribing and disposing the recorder, so a restart never
    // keeps an old subscription. It only reads state and never logs: telemetry must not change a run or add console output
    // that scene tests would flag.
    [AddComponentMenu("")]
    public sealed class RunTelemetryBridge : MonoBehaviour
    {
        private RunTelemetry _telemetry;
        private bool _holdsFile;
        private EncounterController _encounters;
        private AbilityController _ability;
        private ChestSpawner _chests;
        private GroundDrops _drops;

        // Builds the recorder from the context (which validates it before anything is added), adds the bridge to host and
        // subscribes. Call before the composition root subscribes to the same encounter events, so telemetry sees a kill
        // or floor clear before the reaction to it, and call Begin before the first wave spawns.
        public static RunTelemetryBridge Attach(GameObject host, RunTelemetryContext context, EncounterController encounters,
            AbilityController ability)
        {
            if (host == null)
                throw new ArgumentNullException(nameof(host));
            if (context == null)
                throw new ArgumentNullException(nameof(context));
            if (encounters == null)
                throw new ArgumentNullException(nameof(encounters));
            if (ability == null)
                throw new ArgumentNullException(nameof(ability));

            // The recorder subscribes to an offer, a pick and a weapon taken as it is made; a scope opened just before its
            // handlers and closed just after them times them for the perf probe (PerformanceMarkers.PickTelemetry), since
            // the pure recorder holds no Unity marker of its own.
            bool timed = context.Choices != null && context.Upgrades != null;
            if (timed)
                TimeChoices(context, true);
            RunTelemetry telemetry;
            try
            {
                telemetry = new RunTelemetry(context);
            }
            catch
            {
                if (timed)
                    UntimeChoices(context);
                throw;
            }
            if (timed)
                TimeChoices(context, false);
            RunTelemetryBridge bridge = host.AddComponent<RunTelemetryBridge>();
            bridge.Bind(telemetry, encounters, ability, FindChestSpawner(host.scene));
            // The session's file stays open while this scene records (TelemetryRuntime.HoldFile): a flush is then one
            // write, not an open, a write and a close.
            TelemetryRuntime.HoldFile();
            bridge._holdsFile = true;
            return bridge;
        }

        // Before the recorder is made (open) the scopes' openings, after it (closed) their closings, on each event it hears
        // of an offer, a pick or a weapon taken: handlers run in the order they subscribed, so each scope holds exactly the
        // recorder's own handler. They go with the services, which go with the scene.
        private static void TimeChoices(RunTelemetryContext context, bool open)
        {
            if (open)
            {
                context.Choices.Changed += OpenScope;
                context.Upgrades.OfferChanged += OpenScope;
                context.Upgrades.Selected += OpenScope;
                context.Upgrades.WeaponAcquired += OpenScope;
                return;
            }
            context.Choices.Changed += CloseScope;
            context.Upgrades.OfferChanged += CloseScope;
            context.Upgrades.Selected += CloseScope;
            context.Upgrades.WeaponAcquired += CloseScope;
        }

        private static void UntimeChoices(RunTelemetryContext context)
        {
            context.Choices.Changed -= OpenScope;
            context.Upgrades.OfferChanged -= OpenScope;
            context.Upgrades.Selected -= OpenScope;
            context.Upgrades.WeaponAcquired -= OpenScope;
        }

        private static void OpenScope() => Cryptforge.Core.PerformanceMarkers.PickTelemetry.Begin();
        private static void OpenScope(Cryptforge.Progression.UpgradeOption option, int slot) => OpenScope();
        private static void OpenScope(Cryptforge.Progression.WeaponCard card, WeaponRuntime runtime) => OpenScope();
        private static void CloseScope() => Cryptforge.Core.PerformanceMarkers.PickTelemetry.End();
        private static void CloseScope(Cryptforge.Progression.UpgradeOption option, int slot) => CloseScope();
        private static void CloseScope(Cryptforge.Progression.WeaponCard card, WeaponRuntime runtime) => CloseScope();

        // The Descent's drops: a dropped kill's gold is kill gold when it is picked up (docs/27, S6d). Before the
        // composition root's own subscriptions, like everything else here.
        public void WatchDrops(GroundDrops drops)
        {
            if (drops == null)
                throw new ArgumentNullException(nameof(drops));
            if (_drops != null)
                throw new InvalidOperationException("The bridge already watches the run's drops.");
            _drops = drops;
            _drops.Collecting += OnDropCollecting;
        }

        private void OnDropCollecting(GroundDrops.Drop drop) => _telemetry.RecordDropCollecting(drop.Gold);

        // The foundry's altars and pit: each altar taken and each eruption, as the composition root wires them up.
        public void WatchFoundry(Cryptforge.Core.AltarService altars, Cryptforge.Core.PitEruptionService pit, Func<float> difficulty)
        {
            if (altars != null)
                altars.Taken += altar => _telemetry.RecordAltarTaken(altar, difficulty());
            if (pit != null)
                pit.Erupted += () => _telemetry.RecordPitEruption(pit.LastHeroBurnt, pit.LastEnemiesBurnt, pit.LastEnemiesKilled);
        }

        // docs/66 M1's floor rules, on a run whose floor 1 plays a new floor: each toll of the Choir's bell as its wave ends
        // (bell_toll: the hero struck, sheltered or outside, the enemies struck and felled) and each of the Observatory's ash
        // tides as it leaves the floor (ash_tide: its start, the band, the hero's seconds in it and the drain's damage). An
        // inactive rule writes nothing; a court run's lines are untouched.
        public void WatchFloorRules(Cryptforge.Core.BellService bell, Cryptforge.Core.AshTideService ash)
        {
            // Each rule's service, bound or not yet: docs/71 M3's placed floors bind theirs as each map comes into play.
            // Choirmaster Nine's tolls are his fight's (nine_toll, WatchNine), not the floor's bell's.
            if (bell != null)
                bell.Tolled += () =>
                {
                    if (!bell.TollIsNine)
                        _telemetry.RecordBellToll(bell.Toll, bell.TolledAt, BellHeroName(bell.HeroReach), bell.EnemiesStruck,
                            bell.EnemiesKilled);
                };
            if (ash != null)
                ash.TideEnded += () => _telemetry.RecordAshTide(ash.TideIndex, ash.TideStart, ash.TideBand, ash.TideHeroSeconds,
                    ash.TideDamage, ash.FloorSeconds);
        }

        // docs/76 section 3.1 (the achievements' harm): the gate boss's own blows on the hero - each hit whose source is the
        // gate boss standing (EncounterController.GateBoss, as the simulation's foe.GateBoss: its strikes and its slams) with
        // what it took, and each of its slams that landed - for boss_end's boss_harm and boss_slam_hits. A hit the guard turned
        // away, or a ward took whole, never reaches Damaged, as it never reaches the simulation's harm either.
        public void WatchBossHarm(Cryptforge.Core.WardenSlamService warden, Health hero)
        {
            if (hero == null || _harmHero != null)
                return;
            _harmHero = hero;
            _harmWarden = warden;
            hero.Damaged += OnHeroHurt;
            if (warden != null)
                warden.Slammed += OnBossSlammed;
        }

        private Health _harmHero;
        private Cryptforge.Core.WardenSlamService _harmWarden;

        private void OnHeroHurt(DamageContext hit)
        {
            if (_telemetry == null || hit.Source == null)
                return;
            Health gate = _encounters.GateBoss;
            if (gate == null || !ReferenceEquals(hit.Source, gate))
                return;
            _telemetry.ObserveGateBoss();
            _telemetry.RecordGateBossHarm(hit.Amount);
        }

        private void OnBossSlammed(bool hit)
        {
            if (_telemetry == null || _encounters.GateBoss == null)
                return;
            _telemetry.ObserveGateBoss();
            _telemetry.RecordGateBossSlam(hit);
        }

        // docs/71 N2: Choirmaster Nine's fight on the placed Choir - each of his tolls as its wave ends (nine_toll: his toll's
        // number in the fight, its phase and hush, the hero struck in the open, in the hushed shadow or out of the hall, or
        // sheltered, what each side paid, and his downbeats since the toll before). A run without the bell writes nothing.
        public void WatchNine(Cryptforge.Core.BellService bell, Cryptforge.Core.WardenSlamService warden)
        {
            if (bell == null || warden == null)
                return;
            int tolls = 0, downbeats = 0, hits = 0;
            Health fought = null;
            bell.Tolled += () =>
            {
                if (!bell.TollIsNine)
                    return;
                // A new fight counts from its start.
                if (!ReferenceEquals(fought, warden.Boss) && warden.Boss != null)
                {
                    fought = warden.Boss;
                    tolls = 0;
                }
                tolls++;
                _telemetry.RecordNineToll(tolls, bell.TollInPhaseTwo ? 2 : 1, bell.WaveHush, NineHeroName(bell),
                    bell.HeroPaid, bell.BossStruck, bell.BossPaid, bell.EnemiesStruck, bell.EnemiesKilled,
                    warden.NineDownbeats - downbeats, warden.NineDownbeatHits - hits, bell.TolledAt);
                downbeats = warden.NineDownbeats;
                hits = warden.NineDownbeatHits;
            };
        }

        // docs/71 A2: the Starved Astronomer's fight on the placed Observatory - each pass of his lit beam over the hero as it
        // closes (lens_pass), the called tide's account (called_tide) and the fight's as it ends (astronomer_fight). A run
        // without the ash writes nothing.
        public void WatchAstronomer(Cryptforge.Core.WardenSlamService warden, Cryptforge.Core.AshTideService ash)
        {
            if (warden == null || ash == null)
                return;
            warden.LensPassEnded += () => _telemetry.RecordLensPass(warden.AstroPasses, warden.IsEnraged ? 2 : 1,
                LensPassName(warden.PassOutcome), warden.PassDwell, warden.PassInAsh, warden.PassPaid, ash.FloorSeconds);
            ash.CalledTideEnded += () => _telemetry.RecordCalledTide(ash.CalledAt, ash.CalledWalkNorth, ash.CalledHeroSeconds,
                ash.CalledHoldSeconds, ash.CalledTicks, ash.CalledDrained, ash.FloorSeconds);
            warden.AstronomerFightEnded += () => _telemetry.RecordAstronomerFight(warden.AstroFell, warden.AstroFightSeconds,
                warden.AstroPhaseTwoAt, warden.AstroSpots, warden.AstroSpotHits, warden.AstroFeetSpots, warden.AstroPasses,
                warden.AstroBeamHits, warden.AstroBeamEscapes, warden.AstroBeamShaded, warden.AstroSextantHits,
                warden.AstroSextantFeetHits, warden.AstroReversals, warden.AstroCalled);
        }

        private static string LensPassName(Cryptforge.Core.LensPassOutcome outcome)
        {
            switch (outcome)
            {
                case Cryptforge.Core.LensPassOutcome.Struck: return RunTelemetry.LensPassStruck;
                case Cryptforge.Core.LensPassOutcome.Escaped: return RunTelemetry.LensPassEscaped;
                case Cryptforge.Core.LensPassOutcome.Shaded: return RunTelemetry.LensPassShaded;
                default: return RunTelemetry.LensPassSpent;
            }
        }

        private static string NineHeroName(Cryptforge.Core.BellService bell)
        {
            if (bell.HeroReach != BellReach.Struck)
                return BellHeroName(bell.HeroReach);
            switch (bell.HeroStruckAt)
            {
                case BellReach.Sheltered: return RunTelemetry.NineHeroHushed;
                case BellReach.Outside: return RunTelemetry.NineHeroOutside;
                default: return RunTelemetry.NineHeroStruck;
            }
        }

        private static string BellHeroName(BellReach reach)
        {
            switch (reach)
            {
                case BellReach.Struck: return RunTelemetry.BellHeroStruck;
                case BellReach.Sheltered: return RunTelemetry.BellHeroSheltered;
                case BellReach.Outside: return RunTelemetry.BellHeroOutside;
                default: return RunTelemetry.BellHeroUnread;
            }
        }

        // docs/62 P0a's Outworks phase, on a run that plays it: each anvil captured, the Keeper's fall, the Bell and the stair
        // held, with the phase's clock (RunTelemetry.RecordOutworks).
        public void WatchOutworks(EncounterController encounters)
        {
            if (encounters == null || !encounters.PlaysOutworks)
                return;
            encounters.AnvilCaptured += anvil => _telemetry.RecordOutworks("anvil", anvil, OutworksClock(encounters));
            encounters.KeeperFell += () => _telemetry.RecordOutworks("keeper_killed", 0, OutworksClock(encounters));
            encounters.BellRang += () => _telemetry.RecordOutworks("bell", 0, OutworksClock(encounters));
            encounters.OutworksLeft += () => _telemetry.RecordOutworks("stair_held", encounters.Outworks.KeyHeld ? 1 : 0,
                OutworksClock(encounters));
        }

        private static float OutworksClock(EncounterController encounters) =>
            encounters.Outworks != null ? encounters.Outworks.Seconds : 0f;

        // docs/65 B4b's open phase, on a run that plays the open map: each of its moments - an anvil, a chest, a crate or the
        // secret, the challenge's start, clear or withdrawal, the Keeper's arrival, fall or withdrawal, the Bell, the stair's
        // light (RunTelemetry.RecordOpenMap) - and the swap with the phase's account (RecordOpenMapSwap), with the phase's
        // clock and the floor's. A court run's lines are untouched.
        public void WatchOpenMap(EncounterController encounters)
        {
            if (encounters == null || !encounters.PlaysOpenMap)
                return;
            encounters.OpenMapStepped += (moment, index) =>
                _telemetry.RecordOpenMap(moment, index, OpenPhaseClock(encounters), encounters.FloorClockSeconds);
            encounters.OpenMapSwapped += swap => _telemetry.RecordOpenMapSwap(swap, encounters.FloorClockSeconds);
        }

        private static float OpenPhaseClock(EncounterController encounters) =>
            encounters.OpenPhase != null ? encounters.OpenPhase.Seconds : 0f;

        // The recorder's run id (RunTelemetry.RunId): null before Begin and once the scene is going away.
        public string RunId => _telemetry != null ? _telemetry.RunId : null;

        // Writes run_start; the run's other events follow it.
        public void Begin()
        {
            if (_telemetry != null)
                _telemetry.Begin();
        }

        // The new player's hints (docs/10 Onboarding), as the record marks each; the record goes with the scene.
        internal void WatchFirstRun(Cryptforge.Core.FirstRunRecord record) => record.Marked += OnFirstRunMarked;

        private void OnFirstRunMarked(Cryptforge.Core.FirstRunMark mark)
        {
            if (_telemetry != null)
                _telemetry.ReportFirstRunHint(mark);
        }

        // docs/75 section 12: a climb resumed from its checkpoint writes run_resume under the run's own id instead of
        // run_start (RunTelemetry.Resume); the run's other events follow it.
        public void Resume(string runId, int floorNumber)
        {
            if (_telemetry != null)
                _telemetry.Resume(runId, floorNumber);
        }

        // docs/75 section 13: the same, with the counters the gate's checkpoint kept set back first (RunTelemetry.Resume), so
        // the run's run_end counts the whole climb.
        internal void Resume(string runId, int floorNumber, Cryptforge.Core.ClimbStateData.TelemetryData carried)
        {
            if (_telemetry != null)
                _telemetry.Resume(runId, floorNumber, carried);
        }

        // The recorder's counters for the gate's checkpoint (RunTelemetry.CaptureClimb); not held without a recorder.
        internal Cryptforge.Core.ClimbStateData.TelemetryData CaptureClimb() =>
            _telemetry != null ? _telemetry.CaptureClimb() : new Cryptforge.Core.ClimbStateData.TelemetryData();

        private void Bind(RunTelemetry telemetry, EncounterController encounters, AbilityController ability, ChestSpawner chests)
        {
            _telemetry = telemetry;
            _encounters = encounters;
            _ability = ability;
            _chests = chests;

            _encounters.EncounterStarted += OnEncounterStarted;
            _encounters.WaveCleared += OnWaveCleared;
            _encounters.SwarmStepped += OnSwarmStepped;
            _encounters.SwarmLeft += OnSwarmLeft;
            _encounters.HallReached += OnHallReached;
            _encounters.ProgressChanged += OnProgressChanged;
            _encounters.EnemyDefeated += OnEnemyDefeated;
            _encounters.FloorCleared += OnFloorCleared;
            _encounters.HordeEnemySpawned += OnHordeEnemySpawned;
            _encounters.HordeReleased += OnHordeReleased;
            _ability.Used += OnAbilityUsed;
            _ability.SkillUsed += OnSkillUsed;
            _ability.Wasted += OnAbilityWasted;
            _ability.PressRefused += OnPressRefused;
            _ability.DraggedFromButton += OnDraggedFromButton;
            BurnStatus.BurnKill += OnBurnKill;
            BurnStatus.Spread += OnBurnSpread;
            if (_chests != null)
                _chests.Opened += OnChestOpened;
        }

        // The spawner in this scene only: while a restart loads, the previous scene's spawner may not be destroyed yet.
        // A scene without chests is fine.
        private static ChestSpawner FindChestSpawner(Scene scene)
        {
            ChestSpawner[] spawners = FindObjectsByType<ChestSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < spawners.Length; i++)
            {
                if (spawners[i].gameObject.scene == scene)
                    return spawners[i];
            }
            return null;
        }

        // Progress fires on every hit, so this only reads a few values; the toughest enemy is looked up for boss rooms
        // alone, the only rooms that report one. No room (before the first step or while descending) is nothing to report.
        private void OnProgressChanged()
        {
            RoomDefinition room = _encounters.CurrentRoom;
            if (room == null)
                return;

            FloorDefinition floor = _encounters.Floor;
            string toughestId = null;
            if (room.Kind == RoomKind.Boss)
            {
                EnemyDefinition toughest = _encounters.ToughestDefinition;
                toughestId = toughest != null ? toughest.Id : null;
            }
            _telemetry.ObserveProgress(_encounters.FloorNumber, floor != null ? floor.Id : null, _encounters.RoomNumber, room.Kind,
                toughestId);
            // The foundry's gate sent its boss out (a hall arena's boss room has none): its boss_end reads the boss's blows.
            if (room.Kind == RoomKind.Boss && _encounters.GateBoss != null)
                _telemetry.ObserveGateBoss();
        }

        // A wave spawning: the room it opens is observed first, so wave_start follows its room_start. A swarm room opens
        // once and reports the steps of its ramp instead, so it has no waves here.
        private void OnEncounterStarted()
        {
            OnProgressChanged();
            if (!_encounters.IsInSwarmRoom)
                _telemetry.RecordWaveStart(_encounters.WaveNumber, _encounters.WaveCount, _encounters.WaveEnemyCount);
        }

        // Raised before the floor moves on, so the wave and room numbers are still the cleared wave's.
        private void OnWaveCleared()
        {
            if (!_encounters.IsInSwarmRoom)
                _telemetry.RecordWaveClear(_encounters.WaveNumber, _encounters.WaveCount, _encounters.HitsTaken);
        }

        // A continuous swarm reports each step of its ramp and the moment the hero walks out.
        private void OnSwarmStepped() =>
            _telemetry.RecordSwarmStep(_encounters.SwarmWave, _encounters.SwarmSeconds, _encounters.SwarmDifficulty);

        private void OnHallReached(float walkSeconds) => _telemetry.RecordHallReached(walkSeconds);

        private void OnSwarmLeft() => _telemetry.RecordSwarmExit(_encounters.SwarmSeconds, _encounters.SwarmWave);

        // Heard before the composition root pays the kill, which the recorder needs to tell kill gold from chest gold.
        private void OnEnemyDefeated(Health enemy)
        {
            EnemyDefinition definition = _encounters.DefinitionOf(enemy);
            // A kill in the Descent drops its gold, which is expected when it is picked up rather than now.
            int gold = _encounters.IsInSwarmRoom || _drops == null ? _encounters.GoldRewardOf(enemy) : 0;
            _telemetry.RecordKill(definition != null ? definition.Id : null, gold);
            if (_encounters.IsHordeActive && IsHordeEnemy(enemy))
                _telemetry.RecordHordeKill();
        }

        // EnemyDefeated is raised for a horde enemy while it still holds its place in the horde; its body is retired later.
        private bool IsHordeEnemy(Health enemy)
        {
            int count = _encounters.HordeEnemyCount;
            for (int i = 0; i < count; i++)
            {
                if (ReferenceEquals(_encounters.HordeEnemyAt(i), enemy))
                    return true;
            }
            return false;
        }

        private void OnHordeEnemySpawned(int slot) => _telemetry.RecordHordeSpawn();

        private void OnBurnKill(Health enemy) => _telemetry?.RecordBurnKill();

        private void OnBurnSpread(Health from, Health to) => _telemetry?.RecordBurnSpread();

        private void OnHordeReleased() => _telemetry.RecordHordeReleased();

        // Heard before the composition root opens the checkpoint or ends the Descent.
        private void OnFloorCleared()
        {
            FloorDefinition floor = _encounters.Floor;
            _telemetry.RecordFloorCleared(_encounters.FloorNumber, floor != null ? floor.Id : null);
        }

        // docs/57 section 5.3: each slot's use under its own id and slot, a use that found nothing in its reach, and the HUD's
        // presses that fired nothing (a tap refused, a drag begun on a button).
        private void OnAbilityUsed() => _telemetry.RecordAbilityUsed(1);

        private void OnSkillUsed(int slot, AbilityRuntime skill) => _telemetry.RecordAbilityUsed(slot);

        private void OnAbilityWasted(int slot, AbilityRuntime skill) => _telemetry.RecordAbilityWasted(slot);

        private void OnPressRefused(int slot, AbilityRefusal reason)
        {
            AbilityRuntime skill = _ability.SkillAt(slot);
            _telemetry.RecordAbilityRefused(slot, RefusalName(reason), skill != null ? skill.Remaining : 0f);
        }

        private void OnDraggedFromButton(int slot, bool stickHeld) => _telemetry.RecordStickOnButton(slot, stickHeld);

        private static string RefusalName(AbilityRefusal reason)
        {
            switch (reason)
            {
                case AbilityRefusal.Held:
                    return RunTelemetry.RefusedHeld;
                case AbilityRefusal.Locked:
                    return RunTelemetry.RefusedLocked;
                case AbilityRefusal.Planted:
                    return RunTelemetry.RefusedPlanted;
                case AbilityRefusal.Airborne:
                    return RunTelemetry.RefusedAirborne;
                default:
                    return RunTelemetry.RefusedCooling;
            }
        }

        // docs/46's Riftblade (behind development/nix.txt), on a run of a hero with Quicksilver Stride: each wound opened and
        // each bleed kill (BleedStatus), each hit Phase Dash's guard turned away - the gate boss's blows told apart
        // (WardenSlamService.IsLandingBlow) - and each frame held at the gate boss's feet with the dash ready through its
        // telegraph (PhaseDashRule.HoldsAtTheFeet, at the Daggers' reach), for run_end's Riftblade keys.
        public void WatchRiftblade(Cryptforge.Core.WardenSlamService warden, Health hero, Func<float> daggersReach)
        {
            if (warden == null || hero == null || hero.State == null || daggersReach == null || _riftWarden != null)
                return;
            _riftWarden = warden;
            _riftHero = hero;
            _daggersReach = daggersReach;
            BleedStatus.Wounded += OnWounded;
            BleedStatus.BleedKill += OnBleedKill;
            hero.State.Turned += OnTurned;
        }

        private Cryptforge.Core.WardenSlamService _riftWarden;
        private Health _riftHero;
        private Func<float> _daggersReach;

        private void OnWounded(Health enemy, float worth) => _telemetry?.RecordBleedOpened();

        private void OnBleedKill(Health enemy) => _telemetry?.RecordBleedKill();

        // A hit Phase Dash's guard turned; one Mirror Riposte's window turned (docs/46 section 9) is the skill's, not the dash's.
        private void OnTurned(DamageContext hit)
        {
            if (_ability != null && RiftbladeSkillRule.TurnedByRiposte(_ability.SkillOf(AbilityKind.MirrorRiposte),
                    _ability.Dash != null && _ability.Dash.Guarded))
                return;
            _telemetry?.RecordDashTurned(_riftWarden != null && _riftWarden.IsLandingBlow);
        }

        // The frame's hold at the gate boss's feet: the dash ready, the boss's mark down round the hero (the Warden's circle's
        // escape reach) and the boss within the Daggers' reach.
        internal void ObserveDashHold(float deltaTime)
        {
            Cryptforge.Core.WardenSlamService warden = _riftWarden;
            if (_telemetry == null || deltaTime <= 0f || warden == null || !warden.IsFighting || !warden.IsMarked ||
                _ability == null || _ability.Ability == null || !_ability.Ability.IsReady || _riftHero == null ||
                !_riftHero.IsAlive)
                return;
            Vector3 at = _riftHero.transform.position;
            float x = at.x, y = ArenaFloor.FloorY(at.y);
            if (!_encounters.TryFloorPositionOf(warden.Boss, out float bossX, out float bossY))
                return;
            if (PhaseDashRule.HoldsAtTheFeet(ArenaFloor.FloorDistanceSquared(x, y, warden.MarkX, warden.MarkY),
                    ArenaFloor.FloorDistanceSquared(x, y, bossX, bossY), _daggersReach()))
                _telemetry.AddDashHold(deltaTime);
        }

        // docs/62 section 13's jump on a run that plays the Outworks: each jump (its way, its input, how it lands) and each
        // press it refused (why), on clock - the floor's (RunTelemetry.RecordJump, RecordJumpRefused) - so the device session
        // counts the jumps, the edge stops and the refused presses.
        public void WatchJump(HeroJump jump, Func<float> clock)
        {
            if (jump == null || clock == null || _jump != null)
                return;
            _jump = jump;
            _jumpClock = clock;
            _jump.Launched += OnJumped;
            _jump.Refused += OnJumpRefused;
        }

        private HeroJump _jump;
        private Func<float> _jumpClock;

        private void OnJumped() => _telemetry?.RecordJump(
            _jump.Moving ? RunTelemetry.JumpMoving : RunTelemetry.JumpStanding, JumpSourceName(_jump.Source),
            _jump.IsEdgeStop ? RunTelemetry.JumpLandedEdgeStop : RunTelemetry.JumpLandedOk, _jumpClock());

        private void OnJumpRefused(JumpSource source, JumpRefusal reason) =>
            _telemetry?.RecordJumpRefused(JumpRefusalName(reason), JumpSourceName(source), _jumpClock());

        private static string JumpSourceName(JumpSource source) =>
            source == JumpSource.Button ? RunTelemetry.JumpFromButton : RunTelemetry.JumpFromDoubleTap;

        private static string JumpRefusalName(JumpRefusal reason)
        {
            switch (reason)
            {
                case JumpRefusal.Airborne:
                    return RunTelemetry.JumpRefusedAirborne;
                case JumpRefusal.NotOutworks:
                    return RunTelemetry.JumpRefusedNotOutworks;
                case JumpRefusal.Rush:
                    return RunTelemetry.JumpRefusedRush;
                default:
                    return RunTelemetry.JumpRefusedCooldown;
            }
        }

        // The spawner raises Opened after it applied the reward, so chest gold has already reached the run.
        private void OnChestOpened(ChestReward reward, Vector3 position) =>
            _telemetry.RecordChestOpened(reward.Kind, reward.HealFraction, _chests.LastBook?.Id,
                _chests.LastBookRarity);

        // Scaled time for the run's active seconds, unscaled for choices and the player's pause, which stop scaled time.
        // The horde is sampled after the frame's time is counted, on the same active clock.
        private void Update()
        {
            if (_telemetry == null)
                return;

            // A pre-encounter presentation is not active combat time. Keep unscaled flush/pause handling. The encounter has
            // already run this frame (it runs first), so the gate's hold it reports is the one this frame's time belongs to.
            _telemetry.ObserveGateHold(_encounters != null && _encounters.IsHoldingForGate);
            _telemetry.Tick(_encounters != null && _encounters.IsFirstEncounterPending ? 0f : Time.deltaTime,
                Time.unscaledDeltaTime);
            if (_encounters != null && _encounters.IsHordeActive)
                _telemetry.ObserveHorde(_encounters.HordeStateNow, _encounters.HordeAliveCount, _encounters.HordeTarget,
                    _encounters.AliveEnemyCount, _encounters.FloorClockSeconds);
            if (_riftWarden != null)
                ObserveDashHold(Time.deltaTime);
        }

        private void OnApplicationPause(bool paused)
        {
            if (_telemetry != null)
                _telemetry.ApplicationPaused(paused);
        }

        // Unsubscribes from the managed events even when a source component was destroyed first, then lets the recorder
        // close an unfinished run as interrupted and write what it buffered.
        private void OnDestroy()
        {
            if (!ReferenceEquals(_encounters, null))
            {
                _encounters.EncounterStarted -= OnEncounterStarted;
                _encounters.WaveCleared -= OnWaveCleared;
                _encounters.SwarmStepped -= OnSwarmStepped;
                _encounters.SwarmLeft -= OnSwarmLeft;
                _encounters.HallReached -= OnHallReached;
                _encounters.ProgressChanged -= OnProgressChanged;
                _encounters.EnemyDefeated -= OnEnemyDefeated;
                _encounters.FloorCleared -= OnFloorCleared;
                _encounters.HordeEnemySpawned -= OnHordeEnemySpawned;
                _encounters.HordeReleased -= OnHordeReleased;
            }
            if (!ReferenceEquals(_ability, null))
            {
                _ability.Used -= OnAbilityUsed;
                _ability.SkillUsed -= OnSkillUsed;
                _ability.Wasted -= OnAbilityWasted;
                _ability.PressRefused -= OnPressRefused;
                _ability.DraggedFromButton -= OnDraggedFromButton;
            }
            BurnStatus.BurnKill -= OnBurnKill;
            BurnStatus.Spread -= OnBurnSpread;
            if (!ReferenceEquals(_chests, null))
                _chests.Opened -= OnChestOpened;
            if (_drops != null)
                _drops.Collecting -= OnDropCollecting;
            if (_jump != null)
            {
                _jump.Launched -= OnJumped;
                _jump.Refused -= OnJumpRefused;
                _jump = null;
            }
            if (!ReferenceEquals(_harmHero, null))
            {
                _harmHero.Damaged -= OnHeroHurt;
                _harmHero = null;
            }
            if (!ReferenceEquals(_harmWarden, null))
            {
                _harmWarden.Slammed -= OnBossSlammed;
                _harmWarden = null;
            }
            if (_riftWarden != null)
            {
                BleedStatus.Wounded -= OnWounded;
                BleedStatus.BleedKill -= OnBleedKill;
                if (_riftHero != null && _riftHero.State != null)
                    _riftHero.State.Turned -= OnTurned;
                _riftWarden = null;
            }

            if (_telemetry != null)
            {
                _telemetry.Dispose();
                _telemetry = null;
            }
            // After the recorder's last write: the file is closed once no scene holds it (TelemetryRuntime.HoldFile).
            if (_holdsFile)
            {
                _holdsFile = false;
                TelemetryRuntime.ReleaseFile();
            }
        }
    }
}
