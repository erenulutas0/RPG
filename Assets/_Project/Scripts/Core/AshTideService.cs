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
    // docs/71 A2, the Starved Astronomer's called tide (the Starving Tide, the owner's permanent squeeze): as he walks out of
    // the Observatory's gate the service makes ready a CalledTide on the floor's AshTide (PrepareCall: the view builds its
    // called line and ash then); at half his health he calls it at the floor's clock (CallTide) - the line jumps to
    // AstronomerRule.CallLineY and turns ember, then the ash rises from the floor's front to it and holds. From the call the
    // ash is CalledTide's (the one body the simulation calls): the walk slowed wherever CalledTide.InAsh, the drain paid
    // wherever CalledTide.Drains (the floor's own ash always, the called ash only while it holds) through the hero's one
    // AshExposure. As he falls (ReleaseTide) the called front ebbs from where it stood at AstronomerRule.CallEbbUnitsPerSecond
    // on a clock of its own from the floor's last reading - the floor's horde, and its clock, go with him - slowing the walk
    // but draining nothing, until it is off the floor. Without his call nothing here differs from M1's tide.
    // It runs after every strike of the frame and where the pit's does (AltarService says the whole order).
    [DefaultExecutionOrder(13)]
    public sealed class AshTideService : MonoBehaviour
    {
        // The ash as the telemetry's killer (run_end's killed_by:ash_tide) when its drain fells the hero.
        public const string KillerId = "ash_tide";
        // docs/71 A2: the called ash as the killer (run_end's killed_by:called_ash) when its drain, not the floor's own, fells
        // the hero.
        public const string CalledKillerId = "called_ash";

        private CombatSetup _setup;
        private Health _hero;
        private ArenaView _arena;
        private HeroMovementInput _movement;
        private Func<float, float> _pace;
        private Func<float, float, bool> _refuses;
        private AshTide _tide;
        private AshExposure _exposure;
        // The map the tide was bound on (the floor in play's as it bound).
        private OpenMap _boundMap;
        private float _length;
        private bool _clockRead;
        private float _floorSeconds;
        private bool _tideOpen;
        // docs/71 A2: the Astronomer's called tide (null until he walks out on this floor) and its clock: the floor's while
        // he stands, its own from his fall (the ebb).
        private CalledTide _called;
        private float _calledClock;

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

        // docs/71 A2, the called tide. The Astronomer's CalledTide on the floor's ash (null until he walks out here), whether
        // he has called it, where it stands (Quiet before the call and once ebbed away) and its front as the floor shows it
        // (NaN while there is none: before the call and once ebbed); whether the hero stands in its part of the ash (not the
        // floor's own).
        public CalledTide Called => _called;
        public bool IsCalled => _called != null && _called.Called;
        public CalledTidePhase CalledPhase { get; private set; }
        public float CalledFrontY { get; private set; } = float.NaN;
        public bool HeroInCalledAsh { get; private set; }
        // True while a tick of the drain lands on the hero standing in the called ash alone (run_end's called_ash).
        public bool IsCalledDrain { get; private set; }
        // The call's account (called_tide): the floor's clock it was called at (-1 before); the seconds from the call to the
        // hero standing north of the line (-1 before); the hero's seconds in the called ash alone, and while it held; its
        // drain's ticks and their health.
        public float CalledAt { get; private set; } = -1f;
        public float CalledWalkNorth { get; private set; } = -1f;
        public float CalledHeroSeconds { get; private set; }
        public float CalledHoldSeconds { get; private set; }
        public int CalledTicks { get; private set; }
        public float CalledDrained { get; private set; }
        // He walked out (the called line and ash may be built); he called the tide; he fell and it was released (its account
        // whole).
        public event Action CallPrepared;
        public event Action TideCalled;
        public event Action CalledTideEnded;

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
            _called = null;
            CalledPhase = CalledTidePhase.Quiet;
            CalledFrontY = float.NaN;
            HeroInCalledAsh = false;
            _movement = _hero != null ? _hero.GetComponent<HeroMovementInput>() : null;
            if (_movement != null)
                _movement.FloorPace = _pace = Pace;
            _refuses = Refuses;
            Bound?.Invoke();
        }

        // Whether the floor in play floods with ash: its sites' hazard is the tide's (IFloorSites.Hazard).
        public static bool Floods(ArenaGeometry geometry) =>
            geometry.Sites != null && geometry.Sites.Hazard == FloorHazard.AshTide;

        // The hero's walk step this frame (HeroMovementInput.FloorPace, before the walk): slowed in the ash where the hero
        // stands on the floor's clock (AshTide.HeroPace, the slow's one body), whole on dry ground and off the tide's floor.
        private float Pace(float step)
        {
            if (_hero == null || (!IsRunning && !IsEbbing))
                return step;
            float x = _hero.transform.position.x, y = ArenaFloor.FloorY(_hero.transform.position.y);
            return _tide.HeroPace(step, IsRunning ? InAshAt(_setup.Encounters.FloorClockSeconds, x, y) : InEbb(y));
        }

        // Nobody of the horde is sent in where the ash lies as the clock was last read (EncounterController.SpotRefused; the
        // simulation's NewFloorRefusesSpot).
        private bool Refuses(float x, float y) => _clockRead && InAshAt(_floorSeconds, x, y);

        // docs/71 A2: whether the floor point is in the ash at the floor's clock - the called tide's while he stands
        // (CalledTide.InAsh, the one body), the floor's own and the ebbing called front after his fall, the floor's own
        // without his call (AshTide.InAsh).
        private bool InAshAt(float now, float x, float y)
        {
            if (_called != null && _called.Called && !_called.Released)
                return _called.InAsh(now, _length, x, y);
            return _tide.InAsh(now, _length, x, y) || InEbb(y);
        }

        // Whether the floor point drains at the floor's clock: CalledTide.Drains while he stands, the floor's own ash else.
        private bool DrainsAt(float now, float x, float y)
        {
            if (_called != null && _called.Called && !_called.Released)
                return _called.Drains(now, _length, x, y);
            return _tide.InAsh(now, _length, x, y);
        }

        // After his fall: whether a floor y lies under the ebbing called front (the hall's full width, as CalledTide.InAsh).
        private bool InEbb(float y) => IsEbbing && y >= _tide.BasinSouthY && y < CalledFrontY;

        // The called ash ebbs after his fall, still on the floor.
        public bool IsEbbing => CalledPhase == CalledTidePhase.Ebbing && !float.IsNaN(CalledFrontY);

        // docs/71 A2: the Astronomer walks out of the Observatory's gate - a called tide made ready on the floor's ash (the
        // view builds its line and ash now, not at the call). Nothing off the tide's floor; one per fight.
        internal void PrepareCall()
        {
            if (_tide == null)
                return;
            if (_called == null || _called.Released)
            {
                _called = new CalledTide(_tide);
                CalledPhase = CalledTidePhase.Quiet;
                CalledFrontY = float.NaN;
                CalledAt = -1f;
                CalledWalkNorth = -1f;
                CalledHeroSeconds = CalledHoldSeconds = CalledDrained = 0f;
                CalledTicks = 0;
            }
            CallPrepared?.Invoke();
        }

        // docs/71 A2: at half his health he calls the tide, at the floor's clock as this service last read it (the
        // simulation's rule clock as its StepWarden reads it, before the frame's own step). False, and nothing called, with no
        // tide made ready or the floor's clock not running.
        internal bool CallTide()
        {
            if (_called == null || _called.Called || !IsRunning || !_clockRead)
                return false;
            _called.Call(_floorSeconds);
            _calledClock = _floorSeconds;
            CalledAt = _floorSeconds;
            CalledPhase = _called.Phase(_floorSeconds, _length);
            TideCalled?.Invoke();
            return true;
        }

        // docs/71 A2: he falls (or his fight ends): the called front ebbs from where it stands on the floor's last clock, and
        // the call's account is whole. Nothing before the call.
        internal void ReleaseTide()
        {
            if (_called == null || !_called.Called || _called.Released)
                return;
            _called.Release(_calledClock);
            CalledTideEnded?.Invoke();
        }

        private void Update() => StepFrame(Time.deltaTime);

        // docs/71 15.8: the run is ending (CombatSetup's RunState.Ending, before the telemetry's run_end): a tide still on the
        // floor has its account closed now (TideEnded: ash_tide), as the frame after would have closed it on the ash's stop -
        // once, for the next frame finds none open. The called tide is the Astronomer's fight's to release
        // (WardenSlamService.CloseOnRunEnding, before this). Nothing off the tide's floor or between tides.
        internal void CloseOnRunEnding()
        {
            if (_tide == null || !_tideOpen)
                return;
            EndTide();
        }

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
            if (IsRunning)
                encounter.SpotRefused = _refuses;
            else if (encounter.SpotRefused == _refuses)
                encounter.SpotRefused = null;
            if (!IsRunning)
            {
                _clockRead = false;
                HeroInAsh = false;
                if (_tideOpen)
                    EndTide();
                // docs/71 A2: his called ash ebbs on after his fall, the floor's horde gone with him.
                StepCalled(false, 0f, deltaTime, 0f, 0f, false);
                if (IsEbbing)
                    HeroInAsh = InEbb(ArenaFloor.FloorY(_hero.transform.position.y));
                return;
            }
            float now = encounter.FloorClockSeconds;
            bool advanced = _clockRead && now > _floorSeconds;
            _clockRead = true;
            _floorSeconds = now;
            AshTideReading reading = _tide.Read(now, _length);
            Reading = reading;
            float x = _hero.transform.position.x, y = ArenaFloor.FloorY(_hero.transform.position.y);
            StepCalled(true, now, deltaTime, x, y, advanced);
            // The ash the walk is slowed in: the floor's own, or with his call CalledTide's (InAshAt); and the ash it drains
            // in (DrainsAt) - both the floor's own without his call.
            bool inFloorAsh = _tide.InAsh(now, _length, x, y);
            HeroInAsh = _called == null ? inFloorAsh : InAshAt(now, x, y);
            bool drains = _called == null ? inFloorAsh : DrainsAt(now, x, y);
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
            int ticks = _exposure.Step(drains, deltaTime);
            if (inFloorAsh && _tideOpen)
                TideHeroSeconds += deltaTime;
            if (ticks > 0)
                Drain(ticks, drains && !inFloorAsh);
        }

        // docs/71 A2: the called tide on this frame - the floor's clock while he stands (its front, its phase, the hero's
        // seconds in its part of the ash and the walk north of its line), its own clock from his fall (the ebb, while the
        // tide's floor is in play and the run goes on). Nothing allocated.
        private void StepCalled(bool running, float now, float deltaTime, float x, float y, bool advanced)
        {
            CalledTide called = _called;
            if (called == null || !called.Called)
            {
                CalledPhase = CalledTidePhase.Quiet;
                CalledFrontY = float.NaN;
                HeroInCalledAsh = false;
                return;
            }
            if (!called.Released)
            {
                if (running)
                {
                    _calledClock = now;
                    HeroInCalledAsh = called.InCalledAshOnly(now, _length, x, y);
                    if (advanced && deltaTime > 0f && HeroInCalledAsh)
                    {
                        CalledHeroSeconds += deltaTime;
                        if (called.Holds(now, _length))
                            CalledHoldSeconds += deltaTime;
                    }
                    if (CalledWalkNorth < 0f && y >= called.LineY)
                        CalledWalkNorth = Mathf.Max(0f, now - called.CalledAt);
                }
                CalledPhase = called.Phase(_calledClock, _length);
                CalledFrontY = CalledPhase == CalledTidePhase.Quiet ? float.NaN : called.CalledFrontY(_calledClock, _length);
                return;
            }
            HeroInCalledAsh = false;
            if (_setup.Run.HasEnded || _arena == null || !Floods(_arena.Geometry))
            {
                CalledPhase = CalledTidePhase.Quiet;
                CalledFrontY = float.NaN;
                return;
            }
            if (deltaTime > 0f)
                _calledClock = (float)(_calledClock + deltaTime);
            CalledPhase = called.Phase(_calledClock, _length);
            CalledFrontY = CalledPhase == CalledTidePhase.Ebbing ? called.CalledFrontY(_calledClock, _length) : float.NaN;
        }

        private void Drain(int ticks, bool called)
        {
            float tick = _tide.HeroTickDamage(_hero.Maximum);
            IsDrainingHero = true;
            IsCalledDrain = called;
            try
            {
                for (int i = 0; i < ticks && _hero.IsAlive; i++)
                {
                    // The accounts first: a tick that fells the hero closes them as the run ends (docs/71 15.8).
                    HeroDrained += tick;
                    if (_tideOpen)
                        TideDamage += tick;
                    if (called)
                    {
                        CalledTicks++;
                        CalledDrained += tick;
                    }
                    _hero.ApplyDamage(new DamageContext(tick, null, false, true));
                    HeroDrainedTick?.Invoke(tick);
                }
            }
            finally
            {
                IsDrainingHero = false;
                IsCalledDrain = false;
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
