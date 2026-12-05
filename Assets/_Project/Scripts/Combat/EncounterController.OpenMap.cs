using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.Combat
{
    // docs/65 step B4a, the open map's first playable greybox: with development/open-map.txt in the Editor or a development
    // build (DevelopmentStart.OpenMapSwitch; "A", "B" or "C", any other text A), a run that begins on floor 1 of the
    // foundry plays on the owner's open map in place of the court - a fresh OpenMap for the run, carried by the arena's
    // geometry (ArenaView.ShowOpenMap), so the hero's walk, the packs' steps and their pursuit, the horde's spots and the
    // jump's landing all ask it through B0's seam (IFloorMap). It takes precedence over outworks.txt. Without the file
    // nothing here runs, and the shipped floor is the floor.
    //
    // The open phase (the successor of P0a's Outworks phase; B3 brings its rules, B4b its objectives, the Bell and the stair):
    // the hero starts at the layout's entry (E); the floor's rooms wait, as they wait through P0a's phase; the floor's horde -
    // HordeDirector as the court's, its roles, targets, cap and clock - walks in by path from the edge mouths first, never on
    // ground in view (OpenMap.HordeSpot, docs/65 3.4), its state by the floor's clock on P0a's timings (OutworksRule.
    // HordeStateAt) and its pay P0a's open-phase share (OutworksRule.HordeExperience: no hall pays beside it); a horde enemy
    // left behind - more than OpenMapNav.LeashUnits of walk from the hero, or cut off from it, for OpenMapNav.LeashSeconds
    // in which it came no nearer than it had been - leaves the floor unpaid for the body pool, and the director fills its
    // place where the hero is going (docs/65 3.4's leash; one walking in from a far mouth, still closing, is never taken);
    // and docs/62 section 13's jump (HeroMovementInput, the run's HeroJump) lands by the map. Nothing ends the phase yet -
    // the stair (S) is an inert mark - so a run on the open map ends as the hero falls, or by the pause's own way out.
    public sealed partial class EncounterController
    {
        // The layout this run plays (OpenMapStart: "A", "B" or "C"), null on the court; whether the open phase runs.
        private string _openMapKey;
        private bool _openMapPhase;
        // Each horde place's seconds left behind, the nearest walk to the hero it has had (field cost), and the body they
        // were counted for.
        private readonly float[] _leashSeconds = new float[PackLayout.MaxPackSize];
        private readonly int[] _leashNearest = new int[PackLayout.MaxPackSize];
        private readonly Health[] _leashBodies = new Health[PackLayout.MaxPackSize];

        // Whether this run plays the open map, and which layout.
        public bool PlaysOpenMap => _openMapKey != null;
        public string OpenMapKey => _openMapKey;
        // Whether the open phase runs: from the first encounter on (B4a has no end to it).
        public bool IsInOpenMap => _openMapPhase;
        // Whether docs/62 section 13's jump may launch now: P0a's Outworks phase, or the open map's.
        public bool IsJumpFloor => IsInOutworks || IsInOpenMap;
        // Horde enemies the leash has taken off the open map, for tests.
        public int LeashedCount { get; private set; }

        // The layout a run beginning on startFloor (CombatSetup's StartFloor, as ResolveStartFloor gives it) plays, before
        // Initialize decides it the same way: the switch on, the foundry, floor 1 of the authored Descent (no start-floor
        // file). Null for the court. CombatSetup writes it on run_start (open_map), which is logged before Initialize.
        public string OpenMapKeyFor(int startFloor)
        {
            if (_arena == null || !_arena.IsFoundryRegion || _floor == null || startFloor > 1 ||
                !ReferenceEquals(DevelopmentStart.FirstFloor(_floor), _floor))
                return null;
            return OpenMapStart.KeyFromSwitch(DevelopmentStart.OpenMapSwitch());
        }

        // Initialize, before the first floor is entered: whether this run plays the open map. If so the run's map is built and
        // shown (the court hidden, the floor in play the map's), the run's jump made, and the hero stood at the layout's entry.
        private void DecideOpenMap(FloorDefinition first, int firstNumber)
        {
            _openMapKey = _arena != null && _arena.IsFoundryRegion && firstNumber == 1 && ReferenceEquals(first, _floor)
                ? OpenMapStart.KeyFromSwitch(DevelopmentStart.OpenMapSwitch())
                : null;
            if (_openMapKey == null)
                return;
            OpenMap map = OpenMapStart.Build(_openMapKey);
            _arena.ShowOpenMap(map);
            Jump = new HeroJump();
            OpenMapStart.Entry(map, out float x, out float y);
            _hero.transform.position = new Vector3(x, ArenaFloor.WorldY(y), _hero.transform.position.z);
        }

        // BeginFirstEncounter on an open-map run's floor 1: the open phase begins instead of the first hall. False, and nothing
        // touched, otherwise.
        private bool BeginOpenMap()
        {
            if (!PlaysOpenMap || _openMapPhase || FloorNumber != 1)
                return false;
            _openMapPhase = true;
            ProgressChanged?.Invoke();
            return true;
        }

        // The horde's state while the open phase runs: by the floor's clock, on P0a's timings.
        private bool OpenMapHordeState(out HordeState state)
        {
            state = HordeState.Ramp;
            if (!IsInOpenMap)
                return false;
            state = OutworksRule.HordeStateAt(FloorClockSeconds);
            return true;
        }

        // One frame of the open phase, after the horde has stepped (TickHorde): the leash. Nothing behind an open choice or
        // a frozen frame, as the horde itself. Internal for the allocation test (OpenMapFlowTests): it allocates nothing.
        internal void TickOpenMap(float deltaTime)
        {
            if (deltaTime <= 0f || _choices.IsOpen || _horde == null || _hordeMotion == null || _arena.OpenMap == null)
                return;
            OpenMapNav nav = _arena.OpenMap.Nav;
            float heroX = HeroFloorX, heroY = HeroFloorY;
            const int leash = (int)(OpenMapNav.LeashUnits * OpenMapField.Unit);
            bool leashed = false;
            for (int i = 0; i < _hordeEnemies.Count; i++)
            {
                SpawnedEnemy enemy = _hordeEnemies[i];
                if (enemy.Defeated || enemy.Health == null || enemy.Slot >= _hordeMotion.Count)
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
                // The walk to the hero by the hero's field (Unreached: cut off); within the leash, or nearer than ever, it
                // is no follower left behind.
                int walk = nav.PathCost(_hordeMotion.XOf(enemy.Slot), _hordeMotion.YOf(enemy.Slot), heroX, heroY);
                if (walk <= leash || walk < _leashNearest[i])
                {
                    _leashNearest[i] = walk;
                    _leashSeconds[i] = 0f;
                    continue;
                }
                _leashSeconds[i] += deltaTime;
                if (_leashSeconds[i] < OpenMapNav.LeashSeconds)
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
            RetireHordeBody(enemy);
            LeashedCount++;
        }
    }
}
