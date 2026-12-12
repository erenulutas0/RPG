using System;
using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.Combat
{
    // docs/65 step B4, the open map in the scene: with development/open-map.txt in the Editor or a development build
    // (DevelopmentStart.OpenMapSwitch; "A", "B" or "C", any other text A), a run that begins on floor 1 of the foundry plays
    // on the owner's open map in place of the court - a fresh OpenMap for the run, carried by the arena's geometry
    // (ArenaView.ShowOpenMap), so the hero's walk, the packs' steps and their pursuit, the horde's spots and the jump's
    // landing all ask it through B0's seam (IFloorMap). It takes precedence over outworks.txt. Without the file nothing here
    // runs, and the shipped floor is the floor.
    //
    // B4a (docs/65 2.5) built the map, the walk, the horde's walk-ins and the jump; B4b (2.6) plays B3's open phase on it
    // (OpenPhase, one a run on the run's map), each frame after the packs, the horde and the drops - the simulation's order
    // (OpenPhase's comment):
    // - the horde's state is the phase's (HordeState: Ramp, Horde from 0:30, Pressure from 1:30 and through the Bell) and
    //   its pay the phase's lever (OpenPhaseRule.HordeExperience at OpenPhaseLevers.HordeExperienceShare, the shipped
    //   horde's 0.2 until B6 fits it: the simulation's share, docs/65 B5); its spots and the Bell's come
    //   from the phase's spawns (OpenSpawns.Fill - the ring by walk, the edge mouths off the screen first; the Bell's stair
    //   share first; after a landing, the jump's or the pad's, nothing nearer the hero on foot than its nearest follower),
    //   the first a body's spacing clear of the living horde (TryHordeSpot's rule);
    // - a horde enemy left behind - beyond OpenMapNav.LeashUnits of walk, or cut off, for OpenMapNav.LeashSeconds in which
    //   it came no nearer - leaves the floor unpaid for the body pool and the director fills its place (OpenMapRun.StepLeash:
    //   B4a's guard kept, since the spawns' last tier may be a far mouth beyond the leash when nothing nearer stands off the
    //   screen, and that enemy is still walking in);
    // - the frame's events (OpenPhase.Step) answered in their bits' order: the Bell (the Keeper's pack or the challenge's
    //   wave leaves, the swarm rises over P0a's ladder), the stair's light, the Keeper walking on at its start stop (the
    //   floor's first elite room's first wave, its Captain at the Keeper's share, walking the layout's K stops by
    //   OpenPhase.KeeperGoal until it turns on the hero, and its fall the key), an anvil's card (AnvilCaptured, CombatSetup's
    //   grant as P0a's), a chest (ChestSpawner pays it by its order), a crate's or the secret's drops on the ground, the hall
    //   challenge's wave round its ring (the floor's ChallengeHall's ChallengeWave; its fall the reward chest), and the
    //   stair held: the swap to the boss room (SwapToBoss, docs/65 2.4 and 6.1) - the open map's packs released, the court
    //   the floor again, the hero at the court's origin, the forge, the Captain's post and then the boss, the gate holding
    //   for no clock.
    // After the swap the floor plays the court's forge, its first elite room at its district (docs/65 7.6, the owner's answer
    // of 2026-12-05) and the Warden as shipped, and floor 2 on as it always has.
    public sealed partial class EncounterController
    {
        // The layout this run plays (OpenMapStart: "A", "B" or "C"), null on the court; whether the open phase has begun;
        // the phase itself, made with the run on its map (null on the court).
        private string _openMapKey;
        private bool _openMapPhase;
        private OpenPhase _openPhase;
        // Each horde place's seconds left behind, the nearest walk to the hero it has had (field cost), and the body they
        // were counted for.
        private readonly float[] _leashSeconds = new float[PackLayout.MaxPackSize];
        private readonly int[] _leashNearest = new int[PackLayout.MaxPackSize];
        private readonly Health[] _leashBodies = new Health[PackLayout.MaxPackSize];
        // The wave standing is the hall challenge's (W); the Keeper's pack's strikes since it walked on (a rise turns it,
        // OpenPhase.KeeperGoal); the Bell's spawns so far (their ordinals for OpenSpawns.Fill: the stair's share); whether
        // the pad's leap was in the air last frame (its landing begins the spawns' grace); the secrets whose drops lie.
        private bool _challengePack;
        private int _keeperStrikes;
        private int _bellOrdinal;
        private bool _leapWasAirborne;
        private int _secretsLaid;
        // The rooms after the stair at their places on today's floor 1 (OpenMapRooms): each room's index into the floor as
        // the foundry plays it today, and that floor's kinds - its district, its chest and the horde's halls cleared.
        private int[] _openMapShipped;
        private RoomKind[] _openMapShippedKinds;

        // Whether this run plays the open map, and which layout.
        public bool PlaysOpenMap => _openMapKey != null;
        public string OpenMapKey => _openMapKey;
        // The run's open phase (OpenPhase: its clock, the Bell, the anvils, the chests, the caches, the challenge, the
        // Keeper, the stair), during and after it runs; null on the court.
        public OpenPhase OpenPhase => _openPhase;
        // Whether the open phase runs: from the first encounter until its stair is held.
        public bool IsInOpenMap => _openMapPhase && _openPhase != null && !_openPhase.Left;
        // The stair was held: the floor plays the court's forge, its first elite room and its boss.
        public bool HasSwappedToBoss => _openPhase != null && _openPhase.Left;
        // Whether docs/62 section 13's jump may launch now: P0a's Outworks phase, or the open map's - never in the boss room.
        public bool IsJumpFloor => IsInOutworks || IsInOpenMap;
        // Whether a pad's leap may launch now (HeroMovementInput): the same phases.
        public bool IsPadFloor => IsInOutworks || IsInOpenMap;
        // The hall challenge's wave stands.
        public bool IsChallengeStanding => IsInOpenMap && _challengePack && AliveEnemyCount > 0;
        // Horde enemies the leash has taken off the open map, for tests.
        public int LeashedCount { get; private set; }
        // Where the Keeper's Captain fell, the key's spot, for the views (NaN before).
        public float KeyDropX { get; private set; } = float.NaN;
        public float KeyDropY { get; private set; } = float.NaN;
        // The last swap's own work, wall-clock milliseconds: the release, the court shown, the hero carried, the walk and the
        // camera put there (OpenMapSwapped's listeners), the forge opened. docs/65 8.1: under 50 ms in the Editor.
        public double SwapMilliseconds { get; private set; }

        // A moment of the open phase (OpenMapMoment, with its index): the telemetry's open_map_step, ChestSpawner's pay, the
        // views' marks. Raised after the encounter has answered it.
        public event Action<OpenMapMoment, int> OpenMapStepped;
        // The stair was held and the swap is done but for the rooms: the court is the floor and the hero stands at its
        // origin; the walk and the camera are put there by the listener (CombatSetup), and the run's telemetry logs the
        // phase's account. The forge opens right after.
        public event Action<BossSwap> OpenMapSwapped;

        // The layout a run beginning on startFloor (CombatSetup's StartFloor, as ResolveStartFloor gives it) plays, before
        // Initialize decides it the same way: the switch on, the foundry, floor 1 of the authored Descent (no start-floor
        // file). Null for the court. CombatSetup writes it on run_start (open_map), which is logged before Initialize.
        public string OpenMapKeyFor(int startFloor)
        {
            if (_arena == null || !_arena.IsFoundryRegion || _floor == null || startFloor > 1 ||
                !ReferenceEquals(DevelopmentStart.FirstFloor(_floor), _floor))
                return null;
            // docs/66 M1: a new floor takes precedence over the open map; docs/71 M3: so do the placed new floors.
            if (NewFloorKeyFor(startFloor) != null || PlacesNewFloors)
                return null;
            return OpenMapStart.KeyFromSwitch(DevelopmentStart.OpenMapSwitch());
        }

        // Initialize, before the first floor is entered: whether this run plays the open map. If so the run's map is built
        // with its static fields (every site's, so nothing is built mid-run), its phase made on it, the map shown (the court
        // hidden, the floor in play the map's), the run's jump and the layout's pad made, and the hero stood at its entry.
        private void DecideOpenMap(FloorDefinition first, int firstNumber)
        {
            // docs/66 M1: a run on a new floor plays no open map (new-floor.txt takes precedence over open-map.txt).
            // docs/71 M3: nor does a run with the new floors placed (floors-4-5.txt takes precedence over both).
            _openMapKey = !PlaysNewFloor && !PlacesNewFloors && _arena != null && _arena.IsFoundryRegion && firstNumber == 1 &&
                          ReferenceEquals(first, _floor)
                ? OpenMapStart.KeyFromSwitch(DevelopmentStart.OpenMapSwitch())
                : null;
            if (_openMapKey == null)
                return;
            OpenMap map = OpenMapStart.Build(_openMapKey);
            map.Nav.PrepareSiteFields();
            _openPhase = new OpenPhase(map);
            _arena.ShowOpenMap(map);
            Jump = new HeroJump();
            Jump.Landed += OnOpenMapLanded;
            Leap = new HeroLeap(_openPhase.Pads);
            OpenMapStart.Entry(map, out float x, out float y);
            _hero.transform.position = new Vector3(x, ArenaFloor.WorldY(y), _hero.transform.position.z);
        }

        // BeginFirstEncounter on an open-map run's floor 1: the open phase begins instead of the first room. False, and
        // nothing touched, otherwise.
        private bool BeginOpenMap()
        {
            if (!PlaysOpenMap || _openMapPhase || FloorNumber != 1)
                return false;
            _openMapPhase = true;
            ProgressChanged?.Invoke();
            return true;
        }

        // The floor's rooms on an open-map run's floor 1: those the swap plays (OpenMapRun.RoomsAfterSwap - the forge, the
        // first elite room, then the boss's room), the halls and the extra elite not played (the challenge and the Keeper
        // field their waves). Picked from the floor as today's foundry plays it (FoundryRooms), each keeping its place there
        // (_openMapShipped): the elite room opens at its shipped district, stands behind three halls for the horde's state and
        // stands its shipped chest (docs/65 7.6), as the simulation's OpenSwap reads the same body.
        private RoomDefinition[] OpenMapRooms(FloorDefinition floor)
        {
            RoomDefinition[] shipped = FoundryRooms(floor, ExtraElitesOn(floor));
            _openMapShippedKinds = new RoomKind[shipped.Length];
            for (int i = 0; i < shipped.Length; i++)
                _openMapShippedKinds[i] = shipped[i].Kind;
            var picked = new int[OpenPhaseRule.RoomsAfterCount];
            int count = OpenMapRun.RoomsAfterSwap(_openMapShippedKinds, picked);
            var rooms = new RoomDefinition[count];
            _openMapShipped = new int[count];
            for (int i = 0; i < count; i++)
            {
                rooms[i] = shipped[picked[i]];
                _openMapShipped[i] = picked[i];
            }
            return rooms;
        }

        // Whether the floor's rooms are the open map's after-the-stair rooms (OpenMapRooms): floor 1 of an open-map run.
        private bool PlaysOpenMapRooms => PlaysOpenMap && FloorNumber == 1 && _openMapShipped != null;

        // A room after the swap (its index among OpenMapRooms') at its place on today's floor 1.
        private int ShippedRoomIndex(int roomIndex) => _openMapShipped[roomIndex];

        // The floor's authored rooms' kinds, in order.
        private static RoomKind[] KindsOf(FloorDefinition floor)
        {
            var kinds = new RoomKind[floor.RoomCount];
            for (int i = 0; i < kinds.Length; i++)
                kinds[i] = floor.RoomAt(i).Kind;
            return kinds;
        }

        // The horde's state while the open phase runs: the phase's.
        private bool OpenMapHordeState(out HordeState state)
        {
            state = HordeState.Ramp;
            if (!IsInOpenMap)
                return false;
            state = _openPhase.HordeState;
            return true;
        }

        // One frame of the open phase, after the packs, the horde and the drops: the leash, the pad's landing, the Bell's
        // swarm, then the phase's step and its events. Nothing behind an open choice or a frozen frame, as the horde itself.
        // Internal for the allocation test (OpenMapFlowTests, OpenMapObjectivesFlowTests): it allocates nothing.
        internal void TickOpenMap(float deltaTime)
        {
            if (deltaTime <= 0f || _choices.IsOpen || !IsInOpenMap)
                return;
            if (_horde != null && _hordeMotion != null)
                StepLeashes(deltaTime);
            NoteLeapLanding();
            if (_bell != null)
            {
                _bell.Tick(deltaTime, AliveEnemyCount, _bellSpawns);
                for (int i = 0; i < _bellSpawns.Count; i++)
                    SpawnBellEnemy(_bellSpawns[i]);
                if (_bellSpawns.Count > 0)
                {
                    RebuildTargets();
                    ProgressChanged?.Invoke();
                }
            }
            OpenPhaseEvent events = _openPhase.Step(deltaTime, HeroFloorX, HeroFloorY);
            if (events != OpenPhaseEvent.None)
                AnswerOpenPhase(events);
        }

        // The leash on every standing horde enemy (OpenMapRun.StepLeash), by its walk to the hero on the hero's field of the
        // floor in play's open map (OpenMapRun.LeashNav: the open phase's map, or docs/66 M1's new floor's); nothing off one.
        private void StepLeashes(float deltaTime)
        {
            OpenMapNav nav = OpenMapRun.LeashNav(_arena.Geometry.Map);
            if (nav == null)
                return;
            float heroX = HeroFloorX, heroY = HeroFloorY;
            bool leashed = false;
            for (int i = 0; i < _hordeEnemies.Count; i++)
            {
                SpawnedEnemy enemy = _hordeEnemies[i];
                // docs/72: nothing on the floor cuts a flying enemy off.
                if (enemy.Defeated || enemy.Health == null || enemy.Slot >= _hordeMotion.Count || enemy.Definition.Flies)
                {
                    _leashBodies[i] = null;
                    continue;
                }
                if (!ReferenceEquals(_leashBodies[i], enemy.Health))
                {
                    _leashBodies[i] = enemy.Health;
                    _leashSeconds[i] = 0f;
                    _leashNearest[i] = OpenMapField.Unreached;
                }
                int walk = nav.PathCost(_hordeMotion.XOf(enemy.Slot), _hordeMotion.YOf(enemy.Slot), heroX, heroY);
                if (!OpenMapRun.StepLeash(walk, ref _leashNearest[i], ref _leashSeconds[i], deltaTime))
                    continue;
                LeashHordeEnemy(enemy);
                _leashBodies[i] = null;
                leashed = true;
            }
            // The hero's targets forget the bodies the leash took.
            if (leashed)
                RebuildTargets();
        }

        // A horde enemy left behind leaves the floor standing: no kill, no pay, its body to the pool (RetireHordeBody), its
        // place empty for the director to fill (it counts the horde standing, HordeAliveCount, each frame).
        private void LeashHordeEnemy(SpawnedEnemy enemy)
        {
            enemy.Defeated = true;
            enemy.FellAt = _hordeSeconds;
            HordeAliveCount--;
            NoteHusherGone(enemy);
            RetireHordeBody(enemy);
            LeashedCount++;
        }

        // A landing - the jump's (HeroJump.Landed) or the pad's (its leap seen down this frame) - begins the spawns' grace.
        private void OnOpenMapLanded()
        {
            if (IsInOpenMap)
                _openPhase.Spawns.Landed();
        }

        private void NoteLeapLanding()
        {
            bool airborne = Leap != null && Leap.IsAirborne;
            if (_leapWasAirborne && !airborne)
                _openPhase.Spawns.Landed();
            _leapWasAirborne = airborne;
        }

        // A spot for the horde's (or, bell, the Bell's) ordinal-th spawn round a hero at (heroX, heroY): the phase's spawns'
        // candidates (OpenSpawns.Fill) - read with the hero's nearest follower while the landing's grace runs - the first a
        // body's spacing clear of the living horde. With none clear the horde waits (false, as TryHordeSpot); a Bell spawn
        // takes the first candidate. False when the ring has none.
        private bool TryOpenSpot(int ordinal, bool bell, float heroX, float heroY, out float x, out float y)
        {
            OpenSpawns spawns = _openPhase.Spawns;
            int follower = spawns.GraceActive ? NearestFollower(heroX, heroY) : OpenMapField.Unreached;
            int count = spawns.Fill(ordinal, heroX, heroY, bell, follower);
            float clearSquared = _bodySpacing * _bodySpacing;
            for (int c = 0; c < count; c++)
            {
                spawns.Spot(c, out x, out y);
                if (ClearOfHorde(x, y, clearSquared))
                    return true;
            }
            if (bell && count > 0)
            {
                spawns.Spot(0, out x, out y);
                return true;
            }
            x = y = 0f;
            return false;
        }

        private bool ClearOfHorde(float x, float y, float clearSquared)
        {
            for (int i = 0; i < _hordeEnemies.Count; i++)
            {
                SpawnedEnemy other = _hordeEnemies[i];
                if (!other.Defeated && ArenaFloor.FloorDistanceSquared(x, y, _hordeMotion.XOf(other.Slot),
                        _hordeMotion.YOf(other.Slot)) < clearSquared)
                    return false;
            }
            return true;
        }

        // The walk from the hero to its nearest living follower - the horde's or a wave's - in field cost; Unreached for none.
        private int NearestFollower(float heroX, float heroY)
        {
            OpenMapNav nav = _openPhase.Map.Nav;
            int nearest = OpenMapField.Unreached;
            for (int i = 0; _hordeMotion != null && i < _hordeEnemies.Count; i++)
            {
                SpawnedEnemy enemy = _hordeEnemies[i];
                if (enemy.Defeated || enemy.Health == null || enemy.Slot >= _hordeMotion.Count)
                    continue;
                nearest = Math.Min(nearest, nav.PathCost(_hordeMotion.XOf(enemy.Slot), _hordeMotion.YOf(enemy.Slot), heroX, heroY));
            }
            for (int i = 0; _motion != null && i < _wave.Count; i++)
            {
                SpawnedEnemy enemy = _wave[i];
                if (enemy.Defeated || enemy.Health == null || enemy.Slot >= _motion.Count)
                    continue;
                nearest = Math.Min(nearest, nav.PathCost(_motion.XOf(enemy.Slot), _motion.YOf(enemy.Slot), heroX, heroY));
            }
            return nearest;
        }

        // The frame's events, in their bits' order (OpenPhaseEvent).
        private void AnswerOpenPhase(OpenPhaseEvent events)
        {
            OpenPhase phase = _openPhase;
            if ((events & OpenPhaseEvent.BellRang) != 0)
            {
                if ((events & OpenPhaseEvent.KeeperWithdrew) != 0)
                    Moment(OpenMapMoment.KeeperWithdrew, phase.KeeperStop);
                if ((events & OpenPhaseEvent.ChallengeWithdrew) != 0)
                    Moment(OpenMapMoment.ChallengeWithdrew, -1);
                // The Keeper's pack or the challenge's wave leaves, unpaid, and the swarm rises (P0a's BeginBell, its spots
                // the phase's: SpawnBellEnemy).
                _challengePack = false;
                _bellOrdinal = 0;
                BeginBell();
                Moment(OpenMapMoment.Bell, 0);
            }
            if ((events & OpenPhaseEvent.HordePayEnded) != 0)
                EndHordePay();
            if ((events & OpenPhaseEvent.StairOpened) != 0)
                Moment(OpenMapMoment.StairOpened, phase.KeyHeld && !phase.BellRung ? 1 : 0);
            if ((events & OpenPhaseEvent.KeeperDue) != 0)
                SpawnOpenMapKeeper();
            if ((events & OpenPhaseEvent.AnvilCaptured) != 0)
            {
                // Logged before the grant, whose offer follows it in the run's log (as P0a's).
                Moment(OpenMapMoment.Anvil, phase.FrameAnvil);
                AnvilCaptured?.Invoke(phase.FrameAnvil);
            }
            if ((events & OpenPhaseEvent.ChestOpened) != 0)
                Moment(OpenMapMoment.Chest, phase.FrameChest);
            if ((events & OpenPhaseEvent.CrateBroken) != 0)
            {
                LayCache(phase.Crates, phase.FrameCrate);
                Moment(OpenMapMoment.Crate, phase.FrameCrate);
            }
            if ((events & OpenPhaseEvent.SecretOpened) != 0)
                for (int i = 0; i < phase.Secret.Count && i < 31; i++)
                {
                    if (!phase.Secret.IsBroken(i) || (_secretsLaid & (1 << i)) != 0)
                        continue;
                    _secretsLaid |= 1 << i;
                    LayCache(phase.Secret, i);
                    Moment(OpenMapMoment.Secret, i);
                }
            if ((events & OpenPhaseEvent.ChallengeStarted) != 0)
                SpawnChallenge();
            if ((events & OpenPhaseEvent.SwapToBoss) != 0)
                SwapToBoss();
        }

        private void Moment(OpenMapMoment moment, int index) => OpenMapStepped?.Invoke(moment, index);

        // docs/65 B6 (HordePayEnded, the lead's call on farming in place): the horde and the Bell's swarm stop paying - every
        // one still standing pays nothing when it falls, as every one walking in from now (OpenPhase.HordeExperienceNow). The
        // simulation's OpenHordePayEnded alike.
        private void EndHordePay()
        {
            for (int i = 0; i < _hordeEnemies.Count; i++)
                if (!_hordeEnemies[i].Defeated)
                    _hordeEnemies[i].Experience = 0;
            for (int i = 0; i < _wave.Count; i++)
                if (!_wave[i].Defeated && _wave[i].Bell)
                    _wave[i].Experience = 0;
        }

        // A crate's or the secret's cluster on the ground (CacheField.Drop), each drop its experience and gold, picked up as
        // a kill's drops are (GroundDrops).
        private void LayCache(CacheField cache, int index)
        {
            if (_drops == null || index < 0)
                return;
            for (int d = 0; d < cache.Drops; d++)
            {
                cache.Drop(index, d, out float x, out float y);
                _drops.Add(x, y, cache.Experience, cache.Gold);
            }
        }

        // The Keeper walks on at its start stop (OpenPhase.KeeperStart: the farthest on foot out of the hero's view): the
        // floor's first elite room's first wave round the stop (P0a's pack, SpawnKeeperPack). Its arrival is the views' to
        // mark (the lantern's rise): the pack is placed in sight of the stop, which may lie near the view's edge.
        private void SpawnOpenMapKeeper()
        {
            int stop = _openPhase.KeeperStart(HeroFloorX, HeroFloorY);
            _openPhase.KeeperArrived(stop);
            _openPhase.KeeperStopSpot(stop, out float x, out float y);
            int elite = OpenMapRun.FirstOf(KindsOf(_currentFloor), RoomKind.Elite);
            RoomDefinition room = elite >= 0 ? _currentFloor.RoomAt(elite) : null;
            if (room != null && room.WaveCount > 0)
            {
                _challengePack = false;
                SpawnKeeperPack(room.WaveAt(0), x, y, _openPhase.Levers.KeeperExperienceShare);
                _keeperStrikes = 0;
            }
            Moment(OpenMapMoment.KeeperArrived, stop);
        }

        // MovePack: the open map's Keeper walks its K stops at its patrol pace (OpenPhase.KeeperGoal), turns on the hero
        // within its aggro on foot or once its pack is struck - its pace restored - and walks back to its loop, at its patrol
        // pace again, once the hero leaves it past its leash. The escort of a fallen Captain hunts as a wave.
        private bool OpenMapKeeperGoal(float deltaTime, out float goalX, out float goalY)
        {
            goalX = goalY = 0f;
            if (!IsInOpenMap || !_keeperPack || _wave.Count == 0)
                return false;
            if (_wave[0].Defeated)
            {
                RestoreKeeperPace();
                return false;
            }
            bool wasHunting = _openPhase.Keeper == KeeperState.Hunting;
            if (!_openPhase.KeeperGoal(_motion.XOf(0), _motion.YOf(0), HeroFloorX, HeroFloorY, _keeperStrikes, deltaTime,
                    out goalX, out goalY))
                return false;
            if (_openPhase.Keeper == KeeperState.Hunting)
                RestoreKeeperPace();
            else if (wasHunting)
                PatrolKeeperPace();
            return true;
        }

        // The Keeper's pack back at its patrol pace (it gave the hunt up past the leash).
        private void PatrolKeeperPace()
        {
            _keeperHunting = false;
            for (int i = 0; i < _wave.Count; i++)
            {
                SpawnedEnemy enemy = _wave[i];
                if (!enemy.Defeated && enemy.Keeper && enemy.Slot < _motion.Count)
                    _motion.SetSpeed(enemy.Slot, enemy.Definition.MoveSpeed * OpenPhaseRule.KeeperPatrolShare);
            }
        }

        // The hall challenge (W) started: the floor's ChallengeHall-th combat room's ChallengeWave-th wave walks on round
        // the ring (IFloorMap.PlacePack, in view: the player started it), at the hall's strength and pay; no room starts (no
        // EncounterStarted). A standing escort of a fallen Keeper leaves with it (one wave pack at a time, docs/65 row 12).
        // A floor without that hall pays the ring at once.
        private void SpawnChallenge()
        {
            HallChallenge challenge = _openPhase.Challenge;
            int hall = OpenMapRun.ChallengeRoom(KindsOf(_currentFloor));
            RoomDefinition room = hall >= 0 ? _currentFloor.RoomAt(hall) : null;
            if (room == null || room.WaveCount <= OpenPhaseRule.ChallengeWave)
            {
                Moment(OpenMapMoment.ChallengeStarted, 0);
                ChallengeFell();
                return;
            }
            WaveDefinition wave = room.WaveAt(OpenPhaseRule.ChallengeWave);
            ReleaseWave(true);
            _keeperPack = false;
            IsInNonCombatRoom = false;
            FloorModifierDefinition modifier = _currentFloor.Modifier;
            float healthPercent = modifier != null ? modifier.EnemyHealthPercent : 0f;
            float damagePercent = modifier != null ? modifier.EnemyDamagePercent : 0f;
            float goldPercent = modifier != null ? modifier.GoldPercent : 0f;
            float scale = RunDifficulty;
            float damageBonus = FloorScaling.DamageBonus(FloorDamageMultiplier * scale, damagePercent);
            float floorHealth = FloorHealthMultiplier(false);
            int count = wave.EnemyCount;
            _motion = new PackMotion(_bodySpacing, PackLayout.HalfWidth * _formationSpacing, _arena.Geometry, challenge.X,
                challenge.Y);
            _arena.Geometry.Map.PlacePack(_waveOrdinal, count, challenge.X, challenge.Y, _bodySpacing, _placements);
            _gateBossWave = false;
            _eliteWave = false;
            var candidates = new Health[count];
            for (int i = 0; i < count; i++)
            {
                EnemyDefinition definition = wave.EnemyAt(i);
                SpawnedEnemy spawn = CreateEnemy(definition, $"Challenge {definition.Prefab.name} {i + 1}", floorHealth * scale,
                    healthPercent, damageBonus, goldPercent, out float reach);
                spawn.Challenge = true;
                int slot = _motion.Add(spawn.Health, _placements[i], definition.MoveSpeed, reach);
                spawn.Slot = slot;
                spawn.Health.transform.position = WorldPosition(_motion.XOf(slot), _motion.YOf(slot));
                _wave.Add(spawn);
                candidates[i] = spawn.Health;
                SwarmEnemySpawned?.Invoke(slot);
            }
            _challengePack = true;
            AliveEnemyCount = count;
            _waveOrdinal++;
            SetWaveTargets(candidates);
            _fight.Begin();
            Moment(OpenMapMoment.ChallengeStarted, count);
            ProgressChanged?.Invoke();
        }

        // The challenge's wave fell: its reward - a chest at the ring (ChestSpawner pays it as the map's chests), or a card,
        // granted as an anvil's (AnvilCaptured with -1).
        private void ChallengeFell()
        {
            _challengePack = false;
            if (!_openPhase.ChallengeCleared(out ChallengeReward reward))
                return;
            Moment(OpenMapMoment.ChallengeCleared, reward == ChallengeReward.Chest ? _openPhase.ChallengeChest : -1);
            if (reward == ChallengeReward.Card)
                AnvilCaptured?.Invoke(-1);
        }

        // OnEnemyDied for the open phase's waves: the Keeper's Captain hands over the key, a Bell enemy's place fills again
        // after its breath, the challenge's last enemy clears the ring. True when the enemy was the phase's (its death fully
        // answered here).
        private bool OnOpenMapEnemyDied(SpawnedEnemy enemy)
        {
            if (!IsInOpenMap || (!enemy.Bell && !enemy.Keeper && !enemy.Challenge))
                return false;
            enemy.Defeated = true;
            _lastDefeated = enemy;
            AliveEnemyCount--;
            if (enemy.Keeper && _openPhase.KeeperStands && _wave.Count > 0 && ReferenceEquals(_wave[0], enemy))
            {
                if (TryFloorPositionOf(enemy.Health, out float x, out float y))
                {
                    KeyDropX = x;
                    KeyDropY = y;
                }
                _openPhase.KeeperFell();
                Moment(OpenMapMoment.KeeperFell, _openPhase.KeeperStop);
            }
            if (enemy.Bell && _bell != null)
                _bell.Fell(enemy.Slot);
            if (AliveEnemyCount == 0 && !enemy.Bell)
                _fight.Clear();
            EnemyDefeated?.Invoke(enemy.Health);
            if (enemy.Challenge && _challengePack && AliveEnemyCount == 0)
                ChallengeFell();
            ProgressChanged?.Invoke();
            return true;
        }

        // The stair held (docs/65 2.4 and 6.1): one scene, two map roots, a cut. The open map's packs leave - the Bell's swarm,
        // the Keeper's pack, the challenge's wave and the horde's bodies - while the horde's director walks on, its clock the
        // floor's (about 200 s at the Warden against the court's 210, section 6.1), into the court's own pack; whatever lies
        // on the open map flies to the hero, as at a floor's clear; the court is the floor in play again (ArenaView.HideOpenMap:
        // the greybox dark, the court shown, every walk, pursuit, spawn and lift the court's; its pit and altars run again);
        // the hero stands at the court's origin, where every run starts (the walk and the camera put there by
        // OpenMapSwapped's listener); and the rooms after the stair begin - the forge at once, then the Captain's post at its
        // district (TryRoomSite: the hero walks to it), then the boss's room, the gate holding for no clock (GateNotBeforeOn). The jump and the pads are refused from here (IsJumpFloor, IsPadFloor).
        private void SwapToBoss()
        {
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            BossSwap swap = _openPhase.Swap;
            _bell = null;
            _keeperPack = false;
            _challengePack = false;
            ReleaseWave(true);
            Array.Clear(_swarmCandidates, 0, _swarmCandidates.Length);
            ReleaseHordeBodies(true);
            Array.Clear(_leashBodies, 0, _leashBodies.Length);
            TrimBodyPools();
            SetWaveTargets(Array.Empty<Health>());
            _drops?.CollectAll();
            _arena.HideOpenMap();
            if (_horde != null)
                _hordeMotion = new PackMotion(_bodySpacing, PackLayout.HalfWidth * _formationSpacing, _arena.Geometry,
                    swap.ArriveX, swap.ArriveY);
            _hero.transform.position = new Vector3(swap.ArriveX, ArenaFloor.WorldY(swap.ArriveY), _hero.transform.position.z);
            OpenMapSwapped?.Invoke(swap);
            AdvanceFloor();
            ProgressChanged?.Invoke();
            SwapMilliseconds = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000.0 /
                               System.Diagnostics.Stopwatch.Frequency;
        }

        // For the allocation test (OpenMapObjectivesFlowTests): one step of the packs' walk on its own (MovePack - the
        // Keeper's goal on its loop, OpenMapKeeperGoal).
        internal void MovePacksFor(float deltaTime) => MovePack(deltaTime);

        // For tests and captures: the phase's clock moved on by seconds (to the Keeper's walk-on, to the Bell) in one step
        // where the hero stands, and the floor's horde clock with it, so the floor keeps one clock - as SkipOutworksClock does.
        internal void SkipOpenMapClock(float seconds)
        {
            if (!IsInOpenMap || !(seconds > 0f))
                return;
            _horde?.SkipClock(seconds);
            OpenPhaseEvent events = _openPhase.Step(seconds, HeroFloorX, HeroFloorY);
            if (events != OpenPhaseEvent.None)
                AnswerOpenPhase(events);
        }
    }
}
