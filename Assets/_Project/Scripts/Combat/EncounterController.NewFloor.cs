using System;
using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.Combat
{
    // docs/66 step M1, the two new floors in the scene as greyboxes: with development/new-floor.txt in the Editor or a
    // development build (DevelopmentStart.NewFloorSwitch; "choir" or "observatory", either case, any other text the Choir), a
    // run that begins on floor 1 of the foundry plays that floor on the new map in place of the court - a fresh OpenMap for
    // the run from its layout (NewFloorStart: the Choir of Gears or the Ashen Observatory) with its sites and hazard
    // (OpenMapSites: E, D1-D4, F, Y1-Y2, G; FloorHazard.Bell or AshTide), carried by the arena's geometry
    // (ArenaView.ShowOpenMap). Everything the floor plays then asks the map and its sites through docs/65's and docs/66 M0's
    // seams: the hero's walk and every pack's (IFloorMap), the horde's ring by walk, the first hall at E, the later halls at
    // their districts (TryRoomSite), the Forge at F (TryForgeSite), the Warden out of G as the stand-in boss and the gate held
    // at its landing (PlaceAtGate, GateExitSpot), the altars at Y (AltarService), a room's chest off the map's solid centre
    // (IFloorSites.ChestSpot). The floor's rule is its hazard's service (BellService, AshTideService, gated on the sites'
    // hazard as the pit's service is). No jump: the floor plays no Outworks and no open phase. It takes precedence over
    // open-map.txt and outworks.txt. Without the file nothing here runs, and the shipped floor is the floor.
    //
    // docs/71 M3 (docs/66 M3), the new floors placed: shipped since docs/95 decision 24 (DevelopmentStart.FloorsFourFive;
    // floors-4-5.txt "off" takes them away), a run on the authored Descent climbs six stages - the Gloam Gardens go on to the Choir of Gears as floor
    // 4 (FloorDefinition.PlacedNextFloor, NextFloorOf), the Choir to the Ashen Observatory as floor 5, the Observatory to the
    // Final Swarm as floor 6 - the simulation's FoundryLevers.NewFloorsPlaced chain. A floor whose asset names a new floor's
    // map (FloorDefinition.NewFloorMap) is played on it as M1 plays floor 1: the map built and shown as the floor is entered
    // (EnterFloorMap), the hero at E, its rooms at the map's sites, its rule its hazard's, the leash; the descent off it hands
    // the floor back to the court (LeaveNewFloor) before the next floor is entered, so the Choir's map gives way to the
    // Observatory's and the Observatory's to the court for the finale. The switch takes precedence over new-floor.txt,
    // open-map.txt and outworks.txt (floors 1-3 play as shipped, as the simulation's placement refuses M2's floor-1 lever).
    //
    // Here: the decisions and the maps shown, the hero at E; each frame on a map the horde's leash (docs/65 B4a's, its guard
    // kept: OpenMapRun.StepLeash by the map's own walk, OpenMapRun.LeashNav); the descent off a map handing the floor back to
    // the court - the greybox dark, the court shown, the hero at the court's entry (the simulation's EnterFloorMap: a floor on
    // another map starts at its entry); and a test hook on the floor's clock.
    public sealed partial class EncounterController
    {
        // The new floor this run plays floor 1 on ("choir", "observatory"; M1), null otherwise; the sites of the new floor's
        // map in play (M1's floor 1, or M3's floor 4 or 5) and its key, null on the court.
        private string _newFloorKey;
        private OpenMapSites _newFloorSites;
        private string _floorMapKey;
        // Whether this run places the new floors (M3), read once: -1 not yet read, 0 no, 1 yes.
        private int _placesNewFloors = -1;

        // Whether this run's floor 1 plays a new floor's map, and which (NewFloorStart's key).
        public bool PlaysNewFloor => _newFloorKey != null;
        public string NewFloorKey => _newFloorKey;
        // The sites of the new floor's map in play (its map: Sites.Map); M1's floor 1 keeps them after its descent, as built.
        // Null on a run that has played none.
        public OpenMapSites NewFloorSites => _newFloorSites;
        // Whether the floor in play is a new floor's map: M1's floor 1, or a placed floor 4 or 5, until its gate is left.
        public bool IsOnNewFloor => _floorMapKey != null && _arena != null && _arena.IsOpenMapShown;
        // The key of the new floor's map in play ("choir", "observatory"), null on the court.
        public string FloorMapKey => IsOnNewFloor ? _floorMapKey : null;

        // docs/71 M3: whether this run climbs the six stages - the switch on (DevelopmentStart.FloorsFourFive), the foundry,
        // the authored Descent (no start-floor file). Read once a run (before Initialize too: CombatSetup resolves the start
        // floor and the map choice reads the starts with it).
        public bool PlacesNewFloors
        {
            get
            {
                if (_placesNewFloors < 0)
                    _placesNewFloors = _arena != null && _arena.IsFoundryRegion && _floor != null &&
                                       ReferenceEquals(DevelopmentStart.FirstFloor(_floor), _floor) &&
                                       DevelopmentStart.FloorsFourFive()
                        ? 1
                        : 0;
                return _placesNewFloors == 1;
            }
        }

        // Whether this run may play a new floor's map at all (M1's floor 1 or M3's floors): the composition root adds the
        // floors' rule services and their views, and follows the maps' hand-overs, on such a run only.
        public bool HasNewFloors => PlaysNewFloor || PlacesNewFloors;

        // The floor a run goes down to from floor: with the new floors placed its PlacedNextFloor where it names one (the
        // Gloam Gardens' the Choir of Gears), else its NextFloor - the one reading of the chain the run, its validation, a
        // deeper start and the checkpoint share.
        public FloorDefinition NextFloorOf(FloorDefinition floor)
        {
            if (floor == null)
                return null;
            return PlacesNewFloors && floor.PlacedNextFloor != null ? floor.PlacedNextFloor : floor.NextFloor;
        }

        // The chain's floor by its number (NextFloorOf), whatever floor the run began on; null past its last.
        public FloorDefinition FloorAt(int number)
        {
            if (_floor == null || number < 1)
                return null;
            FloorDefinition floor = DescentFloor(_floor, number, PlacesNewFloors, out int reached, out int _);
            return reached == number ? floor : null;
        }

        // The floor below the one in play (NextFloorOf), null on the last.
        public FloorDefinition NextFloor => NextFloorOf(_currentFloor);

        // The new floor's map hands the floor back to the court (the descent off a new floor's map): the hero stands at the
        // court's entry (x, y); the walk and the camera are put there by the listener (CombatSetup).
        public event Action<float, float> NewFloorLeft;
        // docs/71 M3: a placed floor's map was shown as its floor began (a descent onto it, or a deeper start on it), the hero
        // at its entry (x, y); the walk and the camera are put there by the listener (CombatSetup).
        public event Action<float, float> NewFloorEntered;

        // The new floor a run beginning on startFloor (CombatSetup's StartFloor) plays, before Initialize decides it the same
        // way: the switch on, the foundry, floor 1 of the authored Descent (no start-floor file), the new floors not placed.
        // Null for none. CombatSetup writes it on run_start (new_floor), which is logged before Initialize.
        public string NewFloorKeyFor(int startFloor)
        {
            if (_arena == null || !_arena.IsFoundryRegion || _floor == null || startFloor > 1 ||
                !ReferenceEquals(DevelopmentStart.FirstFloor(_floor), _floor) || PlacesNewFloors)
                return null;
            return NewFloorStart.KeyFromSwitch(DevelopmentStart.NewFloorSwitch());
        }

        // Initialize, before the first floor is entered and before the open map and the Outworks are decided: whether this
        // run's floor 1 plays a new floor. If so the run's map is built with its sites and hazard, shown (the court hidden,
        // the floor in play the map's, its sites the floor's), and the hero stood at its entry, E.
        private void DecideNewFloor(FloorDefinition first, int firstNumber)
        {
            _newFloorKey = _arena != null && _arena.IsFoundryRegion && firstNumber == 1 && ReferenceEquals(first, _floor) &&
                           !PlacesNewFloors
                ? NewFloorStart.KeyFromSwitch(DevelopmentStart.NewFloorSwitch())
                : null;
            if (_newFloorKey == null)
                return;
            ShowNewFloorMap(_newFloorKey);
        }

        // EnterFloor, as a floor begins (the run's first, a deeper start's, or a descent's): docs/71 M3's placed floor on the
        // map its asset names - built fresh, shown, the hero at E - and NewFloorEntered raised once the hero stands there.
        // Nothing without the placement or on a court floor.
        private void EnterFloorMap(FloorDefinition floor)
        {
            string key = PlacesNewFloors ? floor.NewFloorMap : null;
            if (key == null)
                return;
            ShowNewFloorMap(NewFloorStart.KeyFromSwitch(key));
            _newFloorSites.Entry(out float x, out float y);
            NewFloorEntered?.Invoke(x, y);
        }

        // The key's map built fresh with its sites and hazard, shown in place of the court, and the hero stood at its E.
        private void ShowNewFloorMap(string key)
        {
            OpenMap map = NewFloorStart.Build(key);
            _newFloorSites = NewFloorStart.Sites(map, key);
            _floorMapKey = key;
            _arena.ShowOpenMap(map, _newFloorSites, key);
            _newFloorSites.Entry(out float x, out float y);
            _hero.transform.position = new Vector3(x, ArenaFloor.WorldY(y), _hero.transform.position.z);
        }

        // One frame on a new floor's map, after the packs, the horde and the drops: the horde's leash - a horde enemy left
        // behind beyond OpenMapNav.LeashUnits of walk, or cut off, for OpenMapNav.LeashSeconds in which it came no nearer,
        // leaves unpaid and the director fills its place - while the horde walks: nothing behind an open choice, the forge's
        // freeze or a frozen frame, as the horde itself. Internal for the allocation test (NewFloorsFlowTests).
        internal void TickNewFloor(float deltaTime)
        {
            if (deltaTime <= 0f || _choices.IsOpen || IsInNonCombatRoom || !IsOnNewFloor)
                return;
            if (_horde != null && _hordeMotion != null)
                StepLeashes(deltaTime);
        }

        // DescendToNextFloor, its horde released: the new floor's map leaves play - the greybox dark, the court shown and the
        // floor in play for every walk, spawn, lift and site (ArenaView.HideOpenMap) - and the hero stands at the court's entry
        // (its sites' Entry, the origin), where a floor on another map than the one above it starts (the simulation's
        // EnterFloorMap). A placed floor below shows its own map next (EnterFloorMap). Nothing on any other run or floor.
        private void LeaveNewFloor()
        {
            if (!IsOnNewFloor)
                return;
            Array.Clear(_leashBodies, 0, _leashBodies.Length);
            _floorMapKey = null;
            _arena.HideOpenMap();
            _arena.Geometry.Sites.Entry(out float x, out float y);
            _hero.transform.position = new Vector3(x, ArenaFloor.WorldY(y), _hero.transform.position.z);
            NewFloorLeft?.Invoke(x, y);
        }

        // ---- docs/72, the floors' own enemies ---------------------------------------------------------------------------

        // The horde's role whose next enemy walks in as the Husher: the Grunt.
        private const int HusherRole = 1;
        // The Husher standing (his record, null for none), and the floor's clock as the last one fell or left (NaN: none yet).
        private SpawnedEnemy _husher;
        private float _husherGoneAt = float.NaN;

        // The Husher standing on the floor, null for none.
        public Health Husher => _husher != null ? _husher.Health : null;

        // Whether the horde's next enemy, of this role, walks in as the floor's Husher (HusherRule.IsDue on the floor's clock).
        private bool HusherWalksIn(int role) =>
            role == HusherRole && _currentFloor.HordeHusher != null && IsOnNewFloor &&
            HusherRule.IsDue(FloorClockSeconds, _husher != null, _gateBossWave || _gateExitOpen, _husherGoneAt);

        // A horde enemy fell or left the floor standing: the Husher's going starts the next one's wait.
        private void NoteHusherGone(SpawnedEnemy enemy)
        {
            if (!ReferenceEquals(enemy, _husher))
                return;
            _husher = null;
            _husherGoneAt = FloorClockSeconds;
        }

        // SetWalkShare for a standing horde enemy (the Husher by his pillar). False for any other.
        public bool SetHordeWalkShare(Health enemy, float walkShare)
        {
            if (enemy == null || _hordeMotion == null)
                return false;
            for (int i = 0; i < _hordeEnemies.Count; i++)
            {
                SpawnedEnemy spawned = _hordeEnemies[i];
                if (spawned.Defeated || !ReferenceEquals(spawned.Health, enemy) || spawned.Slot >= _hordeMotion.Count)
                    continue;
                _hordeMotion.SetSpeed(spawned.Slot, spawned.Definition.MoveSpeed * walkShare);
                return true;
            }
            return false;
        }

        // A node wave's enemy stood at a floor point (the Lens Stalker's leap, LensStalkerClock), flying there or not: in the
        // air it passes over anything; back on its feet the map must hold it (PackMotion.Place). False, the enemy where it
        // stood, for a point that does not, and for an enemy not of the standing wave.
        public bool PlaceWaveEnemy(Health enemy, float floorX, float floorY, bool flying)
        {
            if (enemy == null || _motion == null)
                return false;
            for (int i = 0; i < _wave.Count; i++)
            {
                SpawnedEnemy spawned = _wave[i];
                if (spawned == null || !ReferenceEquals(spawned.Health, enemy) || spawned.Slot >= _motion.Count)
                    continue;
                _motion.SetFlying(spawned.Slot, flying || spawned.Definition.Flies);
                if (!_motion.Place(spawned.Slot, floorX, floorY))
                    return false;
                enemy.transform.position = WorldPosition(floorX, floorY);
                return true;
            }
            return false;
        }

        // Where nobody of the horde is sent in: a floor's rule names the spots it holds just now (AshTideService's ash); null for
        // none.
        internal Func<float, float, bool> SpotRefused { get; set; }

        // For tests and captures: the floor's clock (the horde's) moved on by seconds in one step, as a development
        // floor-clock.txt starts it on - the gate's hold, the ash tide's cycle. Nothing where no horde runs.
        internal void SkipFloorClock(float seconds)
        {
            if (!(seconds > 0f))
                return;
            _horde?.SkipClock(seconds);
        }
    }
}
