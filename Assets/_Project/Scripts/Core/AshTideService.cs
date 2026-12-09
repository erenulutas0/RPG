using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.UI;
using UnityEngine;

namespace Cryptforge.Core
{
    // docs/66 M1: the Ashen Observatory's ash tide in the scene (AshTideRule), on a floor whose sites name it
    // (IFloorSites.Hazard, FloorHazard.AshTide: development/new-floor.txt's Observatory), as the pit's service runs on the
    // court's. The tide is a function of the floor's clock (the horde's: frozen through a choice, the forge and the boss's
    // reveal) and the floor's length, which this passes to every call (AshTide: the gate's opening, NewFloorStart.FloorLength
    // - floor 1's 210 s - so the last minute is the minute before the gate opens). AshTideRule's defaults (AshTideLevers).
    // Each frame the floor's clock runs, the hero standing in the ash (AshTide.InAsh, the one body) adds its seconds to its
    // exposure (AshExposure) and pays AshTide.HeroTickDamage a whole tick of it; and the hero's walk is slowed in the ash
    // through AshTide.HeroPace (HeroMovementInput.FloorPace: the walk's step, as the stamina's slow reaches it). Enemies walk
    // the ash unhurt and unslowed (AshTideRule's proposal: EnemyPaceShare 1, EnemyDrainPerSecond 0). Nothing runs off the
    // tide's floor, without a horde (the boss fallen, the walk out of the gate), with the hero down or once the run has ended.
    // AshTideView draws it; the run's telemetry logs each tide as it leaves the floor (ash_tide).
    // docs/71 M3: on a run with the new floors placed (development/floors-4-5.txt) the tide's floor is floor 5, whose map
    // comes into play by a descent (or a deeper start): the service binds to it - the floor's length its own gate's 3:00 -
    // the first frame the floor in play is a tide's map it has not bound to (Bound), and the view builds then.
    public sealed class AshTideService : MonoBehaviour
    {
        // The ash as the telemetry's killer (run_end's killed_by:ash_tide) when its drain fells the hero.
        public const string KillerId = "ash_tide";

        private CombatSetup _setup;
        private Health _hero;
        private ArenaView _arena;
        private HeroMovementInput _movement;
        private Func<float, float> _pace;
        private AshTide _tide;
        private AshExposure _exposure;
        // The map the tide was bound on (the floor in play's as it bound).
        private OpenMap _boundMap;
        private float _length;
        private bool _clockRead;
        private float _floorSeconds;
        private bool _tideOpen;

        // The floor's tide (the Observatory's basin, AshTideRule's defaults); null off the tide's floor.
        public AshTide Tide => _tide;
        public bool IsActive => _tide != null;
        // True while the tide's floor is in play and its clock runs (the floor's does).
        public bool IsRunning { get; private set; }
        // The floor's length every call passes (NewFloorStart.FloorLength: the gate's opening).
        public float FloorLength => _length;
        // The floor's clock as last read, the tide as it shows on it, and whether the hero stood in its ash.
        public float FloorSeconds => _floorSeconds;
        public AshTideReading Reading { get; private set; }
        public bool HeroInAsh { get; private set; }
        // The hero's exposure on this floor (its seconds in the ash, the ticks paid) and the health its drain took.
        public AshExposure Exposure => _exposure;
        public float HeroDrained { get; private set; }
        // True while a tick of the drain lands on the hero: that blow has no attacker, so whoever hears the hero's damage reads
        // the ash as its cause here (CombatSetup.OnHeroDamaged), as the pit's IsBurningHero.
        public bool IsDrainingHero { get; private set; }

        // The last tide's account (ash_tide): its number, the floor's clock it set out at, whether it was the last minute's
        // band, the hero's seconds in its ash and the health its drain took.
        public int TideIndex { get; private set; } = -1;
        public float TideStart { get; private set; }
        public bool TideBand { get; private set; }
        public float TideHeroSeconds { get; private set; }
        public float TideDamage { get; private set; }
        // A tide has left the floor (ebbed, or the rule stopped under it): its account is whole.
        public event Action TideEnded;
        // A tick of the drain landed on the hero: the health it took.
        public event Action<float> HeroDrainedTick;
        // The service bound to a tide's floor: at Initialize on M1's floor 1, or the first frame a placed floor 5's map is in
        // play (docs/71 M3). A view built on the tide waits for it.
        public event Action Bound;

        internal void Initialize(CombatSetup setup, Health hero)
        {
            _setup = setup;
            _hero = hero;
            _arena = FindFirstObjectByType<ArenaView>();
            Bind();
        }

        // Binds the tide to the floor in play when its sites name the ash tide and its map is not the one bound: AshTideRule's
        // defaults (AshTideLevers), the hero's exposure fresh, the floor's length its gate's (NewFloorStart.FloorLength: M1's
        // floor 1 210 s, a placed floor 5 180 s), and the walk's pace through the tide. Nothing on any other floor.
        private void Bind()
        {
            ArenaView arena = _arena;
            if (arena == null || !arena.IsFoundryRegion || arena.OpenMap == null || ReferenceEquals(arena.OpenMap, _boundMap) ||
                !Floods(arena.Geometry))
                return;
            _boundMap = arena.OpenMap;
            _tide = new AshTide(new AshTideLevers(), AshenObservatoryLayout.BasinSouthY, AshenObservatoryLayout.FirstBreakY);
            _exposure = new AshExposure(_tide.DrainTickSeconds);
            _length = NewFloorStart.FloorLength(_setup.Encounters.GateNotBeforeSeconds);
            _clockRead = false;
            _tideOpen = false;
            TideIndex = -1;
            HeroDrained = 0f;
            _movement = _hero != null ? _hero.GetComponent<HeroMovementInput>() : null;
            if (_movement != null)
                _movement.FloorPace = _pace = Pace;
            Bound?.Invoke();
        }

        // Whether the floor in play floods with ash: its sites' hazard is the tide's (IFloorSites.Hazard).
        public static bool Floods(ArenaGeometry geometry) =>
            geometry.Sites != null && geometry.Sites.Hazard == FloorHazard.AshTide;

        // The hero's walk step this frame (HeroMovementInput.FloorPace, before the walk): slowed in the ash where the hero
        // stands on the floor's clock (AshTide.HeroPace, the slow's one body), whole on dry ground and off the tide's floor.
        private float Pace(float step)
        {
            if (!IsRunning || _hero == null)
                return step;
            float x = _hero.transform.position.x, y = ArenaFloor.FloorY(_hero.transform.position.y);
            return _tide.HeroPace(step, _tide.InAsh(_setup.Encounters.FloorClockSeconds, _length, x, y));
        }

        private void Update() => StepFrame(Time.deltaTime);

        // One frame (internal for the allocation test, NewFloorsFlowTests: it allocates nothing but a tide's account as it
        // closes): the floor's clock read, the tide on it, the hero in its ash or not, its exposure and the drain's ticks.
        internal void StepFrame(float deltaTime)
        {
            // docs/71 M3: a placed floor 5's map in play for the first time binds the tide (nothing allocated otherwise).
            if (_arena != null && _arena.OpenMap != null && !ReferenceEquals(_arena.OpenMap, _boundMap))
                Bind();
            if (_tide == null)
                return;
            EncounterController encounter = _setup.Encounters;
            IsRunning = !_setup.Run.HasEnded && _hero.IsAlive && Floods(_arena.Geometry) && encounter.IsHordeActive;
            if (!IsRunning)
            {
                _clockRead = false;
                HeroInAsh = false;
                if (_tideOpen)
                    EndTide();
                return;
            }
            float now = encounter.FloorClockSeconds;
            bool advanced = _clockRead && now > _floorSeconds;
            _clockRead = true;
            _floorSeconds = now;
            AshTideReading reading = _tide.Read(now, _length);
            Reading = reading;
            float x = _hero.transform.position.x, y = ArenaFloor.FloorY(_hero.transform.position.y);
            HeroInAsh = _tide.InAsh(now, _length, x, y);
            if (reading.AshOnFloor)
            {
                if (!_tideOpen || reading.Tide != TideIndex)
                {
                    if (_tideOpen)
                        EndTide();
                    BeginTide(reading.Tide);
                }
            }
            else if (_tideOpen)
                EndTide();
            if (!advanced || !(deltaTime > 0f))
                return;
            int ticks = _exposure.Step(HeroInAsh, deltaTime);
            if (HeroInAsh && _tideOpen)
                TideHeroSeconds += deltaTime;
            if (ticks > 0)
                Drain(ticks);
        }

        private void Drain(int ticks)
        {
            float tick = _tide.HeroTickDamage(_hero.Maximum);
            IsDrainingHero = true;
            try
            {
                for (int i = 0; i < ticks && _hero.IsAlive; i++)
                {
                    _hero.ApplyDamage(new DamageContext(tick, null, false, true));
                    HeroDrained += tick;
                    if (_tideOpen)
                        TideDamage += tick;
                    HeroDrainedTick?.Invoke(tick);
                }
            }
            finally
            {
                IsDrainingHero = false;
            }
        }

        private void BeginTide(int tide)
        {
            _tideOpen = true;
            TideIndex = tide;
            TideStart = _tide.TideStart(tide);
            TideBand = _tide.ReachesBand(tide, _length);
            TideHeroSeconds = 0f;
            TideDamage = 0f;
        }

        private void EndTide()
        {
            _tideOpen = false;
            TideEnded?.Invoke();
        }

        private void OnDestroy()
        {
            if (_movement != null && _pace != null && _movement.FloorPace == _pace)
                _movement.FloorPace = null;
        }
    }
}
