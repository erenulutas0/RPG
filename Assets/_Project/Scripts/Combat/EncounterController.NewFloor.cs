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
    // Here: the decision and the map shown, the hero at E; each frame on the map the horde's leash (docs/65 B4a's, its guard
    // kept: OpenMapRun.StepLeash by the map's own walk, OpenMapRun.LeashNav); the descent from floor 1 handing the floor back
    // to the court - the greybox dark, the court shown, the hero at the court's entry (the simulation's EnterFloorMap: a
    // floor on another map starts at its entry), floor 2 on as shipped; and a test hook on the floor's clock.
    public sealed partial class EncounterController
    {
        // The new floor this run plays floor 1 on ("choir", "observatory"), null otherwise; the floor's sites on its map.
        private string _newFloorKey;
        private OpenMapSites _newFloorSites;

        // Whether this run's floor 1 plays a new floor's map, and which (NewFloorStart's key).
        public bool PlaysNewFloor => _newFloorKey != null;
        public string NewFloorKey => _newFloorKey;
        // The run's new floor's sites (its map: Sites.Map), null on any other run.
        public OpenMapSites NewFloorSites => _newFloorSites;
        // Whether the floor in play is the new floor's map: floor 1 of such a run, until its gate is left.
        public bool IsOnNewFloor => _newFloorKey != null && _arena != null && _arena.IsOpenMapShown;

        // The new floor's map handed the floor back to the court (the descent from its floor 1): the hero stands at the
        // court's entry (x, y); the walk and the camera are put there by the listener (CombatSetup).
        public event Action<float, float> NewFloorLeft;

        // The new floor a run beginning on startFloor (CombatSetup's StartFloor) plays, before Initialize decides it the same
        // way: the switch on, the foundry, floor 1 of the authored Descent (no start-floor file). Null for none. CombatSetup
        // writes it on run_start (new_floor), which is logged before Initialize.
        public string NewFloorKeyFor(int startFloor)
        {
            if (_arena == null || !_arena.IsFoundryRegion || _floor == null || startFloor > 1 ||
                !ReferenceEquals(DevelopmentStart.FirstFloor(_floor), _floor))
                return null;
            return NewFloorStart.KeyFromSwitch(DevelopmentStart.NewFloorSwitch());
        }

        // Initialize, before the first floor is entered and before the open map and the Outworks are decided: whether this
        // run's floor 1 plays a new floor. If so the run's map is built with its sites and hazard, shown (the court hidden,
        // the floor in play the map's, its sites the floor's), and the hero stood at its entry, E.
        private void DecideNewFloor(FloorDefinition first, int firstNumber)
        {
            _newFloorKey = _arena != null && _arena.IsFoundryRegion && firstNumber == 1 && ReferenceEquals(first, _floor)
                ? NewFloorStart.KeyFromSwitch(DevelopmentStart.NewFloorSwitch())
                : null;
            if (_newFloorKey == null)
                return;
            OpenMap map = NewFloorStart.Build(_newFloorKey);
            _newFloorSites = NewFloorStart.Sites(map, _newFloorKey);
            _arena.ShowOpenMap(map, _newFloorSites);
            _newFloorSites.Entry(out float x, out float y);
            _hero.transform.position = new Vector3(x, ArenaFloor.WorldY(y), _hero.transform.position.z);
        }

        // One frame on the new floor's map, after the packs, the horde and the drops: the horde's leash - a horde enemy left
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
        // EnterFloorMap). Nothing on any other run or floor.
        private void LeaveNewFloor()
        {
            if (!IsOnNewFloor)
                return;
            Array.Clear(_leashBodies, 0, _leashBodies.Length);
            _arena.HideOpenMap();
            _arena.Geometry.Sites.Entry(out float x, out float y);
            _hero.transform.position = new Vector3(x, ArenaFloor.WorldY(y), _hero.transform.position.z);
            NewFloorLeft?.Invoke(x, y);
        }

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
