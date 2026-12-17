using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Cryptforge.UI
{
    // Walks the hero by drag: a finger (or the mouse in the Editor) pressed anywhere that is not a button becomes a stick
    // whose displacement from where it landed steers the hero; lifting it stops the hero. Screen up is floor depth, so a
    // diagonal drag walks the hero along the same diagonal on screen. It runs before the encounter, so the packs chase the
    // hero's position of this frame, in the order the Descent simulation uses.
    //   On a run that plays docs/62's Outworks it also reads docs/62 section 13's jump: a double tap on the same field
    // (DoubleTapRecognizer, over the same touches) launches the run's HeroJump while the phase runs, along the walk's heading
    // remembered for JumpRule.WalkMemorySeconds, or as a hop where the hero stands; mid-air the jump has the walk step and the
    // stick turns its heading a little; landed, a finger still down walks on at once.
    //   On a run that plays docs/65's open map (step B4a) the same jump is read while the open phase runs, and lands by the
    // map (IFloorMap.CanLand: down a lip, over lava within the arc, never up a level) instead of on the court.
    [DefaultExecutionOrder(-60)]
    public sealed class HeroMovementInput : MonoBehaviour
    {
        [SerializeField] private CombatSetup _setup;
        [SerializeField] private Health _hero;
        [SerializeField] private ArenaView _arena;
        // Floor units per second at full steer.
        [SerializeField, Min(0.1f)] private float _speed = 2.5f;
        // Pixels of drag before the hero starts walking, and the drag that steers at full speed.
        [SerializeField, Min(1f)] private float _deadZonePixels = 24f;
        [SerializeField, Min(1f)] private float _fullSteerPixels = 110f;
        // The movement budget (26 Part 5). Seconds of walking a full bar buys, bar-seconds restored per second of
        // standing, and the share of its speed the hero keeps once the bar is empty.
        [SerializeField, Min(0.1f)] private float _staminaBar = HeroStamina.DefaultBar;
        [SerializeField, Min(0.1f)] private float _staminaRefill = HeroStamina.DefaultRefill;
        [SerializeField, Range(0f, 1f)] private float _staminaEmptySpeed = HeroStamina.DefaultEmptySpeed;
        public const float FoundryPace = 1.4f;
        private HeroMotion _motion;
        private Vector2 _dragStart;
        private bool _dragging;
        // The finger that holds the stick; -1 for none (or the mouse's drag).
        private int _fingerId = -1;
        private Vector2 _heldSteer;
        private Vector2 _steer;

        public HeroMotion Motion => _motion;
        // What the hero has left to run on, for a view to show and for the Descent simulation to mirror.
        public HeroStamina Stamina { get; private set; }
        // The steer in floor units, length up to one.
        public Vector2 Steer => _steer;
        public bool IsMoving { get; private set; }
        public bool IsDragging => _dragging;
        // The drag in screen pixels before the stick steers at all: a finger that has moved this far from where it landed
        // would have walked the hero. docs/57 5.3's stick_on_button reads a drag begun on a skill button against it.
        public float DeadZonePixels => _deadZonePixels;
        // Whether Rootmother Myrr's roots hold the hero where it stands (WardenSlamService.IsHeroPlanted): the stick steers
        // nothing until they let go.
        public bool IsPlanted => _setup != null && _setup.Warden != null && _setup.Warden.IsHeroPlanted;
        // docs/57's Shield Rush, or docs/46's Phase Dash (AbilityController.Dash, handed over by CombatSetup): while it
        // travels it moves the hero in the stick's place; a dash with a guard (Phase Dash's) is stepped at every walk step
        // and its guard read into the hero's health (HealthState.SetGuarded). Null for a hero without either.
        public HeroDash Dash { get; set; }
        // docs/46's Mirror Riposte (the Riftblade's skill 3, built 2026-12-09 behind development/nix.txt and skills.txt;
        // CombatSetup.StartQuicksilverStride hands it over): while its seconds hold, the walk step's guard turns every hit
        // away as Phase Dash's does (RiftbladeSkillRule.Guarded). Null for a run without it.
        public AbilityRuntime Riposte { get; set; }
        // docs/46's Quicksilver Stride (CombatSetup, the Riftblade behind development/nix.txt): the walk step feeds it the
        // hero's real displacement - the dash's travel included - and its clock runs on the walk step's time, as the
        // simulation's RiftWalk does at the same point of its frame. Null for every other hero.
        public MomentumState Momentum { get; set; }
        // docs/62 P0a's pads (EncounterController.Leap, handed over by CombatSetup on an Outworks run, and docs/65 B4b's layout
        // pad on an open-map run): standing still on a pad's centre launches the hero while the phase runs, and mid-arc the
        // leap has the walk step. Null without either.
        public HeroLeap Leap { get; set; }
        // docs/66 M1's ash tide (AshTideService, on the Ashen Observatory behind development/new-floor.txt): the walk's step -
        // its seconds times the stamina's factor, as the stamina's slow reaches the walk - handed through the floor's pace
        // (AshTide.HeroPace, the slow's one body) before the hero walks it. Null on every other floor: the walk as shipped.
        internal Func<float, float> FloorPace { get; set; }

        // docs/62 section 13's double-tap jump (EncounterController.Jump, handed over by CombatSetup on an Outworks run or a run
        // on docs/65's open map): read off the stick's own touches while the run lasts, launched only while the phase runs.
        // Null without either, and then no touch is read for it.
        public HeroJump Jump
        {
            get => _jump;
            set
            {
                _jump = value;
                _taps = value != null ? new DoubleTapRecognizer() : null;
            }
        }

        public bool IsJumpAirborne => _jump != null && _jump.IsAirborne;
        // The double tap being read (null without the jump), for tests.
        internal DoubleTapRecognizer Taps => _taps;

        // For tests: touches handed in for the next frames in place of the touch screen's (the legacy Input cannot be driven
        // from a test), read by the stick and the double tap alike; null reads the touch screen. And the double tap's clock in
        // place of the unscaled time.
        internal List<Touch> TestTouches { get; set; }
        internal Func<float> ClockOverride { get; set; }

        private HeroJump _jump;
        private DoubleTapRecognizer _taps;
        // The walk's last heading on the floor and when the stick last steered it, on the double tap's clock.
        private Vector2 _walkHeading;
        private float _walkAt = float.NegativeInfinity;

        private int TouchCount => TestTouches != null ? TestTouches.Count : Input.touchCount;
        private Touch GetTouch(int index) => TestTouches != null ? TestTouches[index] : Input.GetTouch(index);
        private float InputSeconds => ClockOverride != null ? ClockOverride() : Time.unscaledTime;

        // Holds a steer without any touch, until cleared; tests and later an auto-battle option drive the hero this way.
        public void Hold(Vector2 floorSteer) => _heldSteer = floorSteer;

        // Puts the hero down at a floor point of the floor in play, its walk and its drawing together: where docs/65 B4a's
        // open map starts a run (its entry), after the walk was first placed on the court in Awake.
        internal void PlaceAt(float floorX, float floorY)
        {
            _motion.Place(floorX, floorY, _arena.Geometry);
            transform.position = new Vector3(floorX, ArenaFloor.WorldY(floorY), transform.position.z);
        }

        // docs/75 section 11: a resumed climb's hero where it stood at the gate, and its walk (HeroMotion.RestoreClimb), its
        // drawing put there too. Not Place: the checkpoint holds a point the walk already stood on.
        internal void RestoreClimb(ClimbStateData.MotionData data)
        {
            _motion.RestoreClimb(data);
            transform.position = new Vector3(_motion.X, ArenaFloor.WorldY(_motion.Y), transform.position.z);
        }

        // What the jump lands on: the open map while a run plays on it, else the court (FoundryMap, the probe's channel).
        private IFloorMap JumpGround => _arena.IsOpenMapShown ? _arena.OpenMap : null;

        // Clears the held steer and lets go of the finger on the stick: the hero steers by nothing until a new touch lands.
        public void Release()
        {
            _heldSteer = Vector2.zero;
            ForgetDrag();
        }

        private void Awake()
        {
            if (_setup == null || _hero == null || _arena == null)
            {
                Debug.LogError("HeroMovementInput needs the combat setup, the hero and the arena.", this);
                enabled = false;
                return;
            }

            // The foundry is several times the hall's size: there the hero walks FoundryPace faster (owner, 2026-10-24 device
            // play: "karakter cok yavas"). The hall and the Descent simulation keep the measured walk.
            _motion = new HeroMotion(_arena.IsFoundryRegion ? _speed * FoundryPace : _speed);
            Stamina = new HeroStamina(_staminaBar, _staminaRefill, _staminaEmptySpeed, HeroStamina.CurrentRulesEnabled);
            _motion.Place(transform.position.x, ArenaFloor.FloorY(transform.position.y), _arena.Geometry);
            // Every wave starts with a full bar: the pause while the next pack forms up is the hero's breather, and it
            // keeps the budget in step with the Descent simulation, which fills it at the same moment.
            if (_setup.Encounters != null)
                _setup.Encounters.EncounterStarted += OnWaveStarted;
        }

        private void OnDestroy()
        {
            if (_setup != null && _setup.Encounters != null)
                _setup.Encounters.EncounterStarted -= OnWaveStarted;
        }

        // Switched off (the gate boss's reveal, the gate's arrival, the map choice), the stick watches no finger: the one it
        // held may lift meanwhile unseen, and a new touch that reuses its id (finger 0 again) steered by the old landing
        // point, so the hero walked on its own after the reveal. It forgets the drag, and steers nothing while off.
        private void OnDisable()
        {
            ForgetDrag();
            _steer = Vector2.zero;
            // docs/62 section 13: the double tap pending goes, and its fingers with it; a jump in the air lands at once, so the
            // hero never waits above the channel's lava.
            _taps?.Forget();
            if (_jump != null && _jump.IsAirborne && _motion != null)
            {
                _jump.Land(_motion);
                transform.position = new Vector3(_motion.X, ArenaFloor.WorldY(_motion.Y), transform.position.z);
            }
        }

        private void ForgetDrag()
        {
            _dragging = false;
            _fingerId = -1;
            _dragStart = Vector2.zero;
            _dragCurrent = Vector2.zero;
        }

        private void OnWaveStarted() => Stamina.Fill();

        private void Update()
        {
            ReadDrag();
            _steer = _dragging ? DragSteer() : _heldSteer;
            // docs/62 section 13: the walk's heading noted, then the double tap read - after the stick, so a press it takes
            // is the stick's as well.
            NoteWalk();
            ReadTaps();
            IsMoving = false;
            if (_setup.Run == null || _setup.Run.HasEnded || !_hero.IsAlive || Time.deltaTime <= 0f)
                return;
            // A jump still in the air once the phase is over (the stair is held standing still, so only a phase ended some
            // other way) lands at once: the halls never jump.
            if (_jump != null && _jump.IsAirborne && (_setup.Encounters == null || !_setup.Encounters.IsJumpFloor))
            {
                _jump.Land(_motion);
                transform.position = new Vector3(_motion.X, ArenaFloor.WorldY(_motion.Y), transform.position.z);
            }

            // Quicksilver Stride's clock runs on the fight's time (the Riftblade's alone; the stick is off through the boss's
            // reveal, which holds it, as the simulation holds it).
            Momentum?.Tick(Time.deltaTime);
            // Read the budget before walking and spend it after, on the displacement that really happened: a steer the
            // rim refuses costs nothing. The Descent simulation does the same in the same order.
            //
            // Only a live wave spends it. Walking between waves, to a chest or across an empty room, is free, and the
            // bar fills again for the next pack. That is also what keeps the scene and the simulation on one bar: the
            // simulation only steps frames while a wave is alive, and a frame that spends nothing still refills, so a
            // scene frame the simulation does not have would otherwise hand the hero a little more bar than it earned.
            bool fighting = _setup.Encounters != null && _setup.Encounters.AliveEnemyCount > 0;
            // docs/64's Rootmother Myrr: a hero her roots caught stands planted (WardenSlamService.IsHeroPlanted,
            // MyrrRule.PlantSeconds) - no walk, no dash's step, no pad - while its weapons and its ability still strike. A
            // dash in flight is stopped, not kept for later, and the Rush refused until the roots let go (AbilityController).
            // The simulation's Frame holds the same walk (DescentSimulation.Myrr.cs, Planted).
            if (IsPlanted)
                IsMoving = false;
            // docs/62 P0a's pad, mid-arc, has the walk step (HeroLeap.Move, the simulation's one body), over the pit and past
            // anything in the way; the stick waits. Never without the Outworks.
            else if (Leap != null && Leap.IsAirborne)
                IsMoving = Leap.Move(_motion, Time.deltaTime);
            // docs/62 section 13's jump, mid-air, has the walk step (HeroJump.Move): its arc carries the hero over whatever
            // lies under it - the channel's lava - while the stick turns its heading by at most JumpRule.SteerDegrees. Never
            // without the Outworks.
            else if (_jump != null && _jump.IsAirborne)
                IsMoving = JumpGround is IFloorMap ground
                    ? _jump.Move(_motion, _steer.x, _steer.y, Time.deltaTime, ground)
                    : _jump.Move(_motion, _steer.x, _steer.y, Time.deltaTime, FoundryMap.OutworksChannelOpen);
            // docs/57's Shield Rush or docs/46's Phase Dash, travelling, has the walk step (HeroDash.Move, the simulation's one
            // body); the stick waits. Phase Dash's guard is read for this frame first (HeroDash.StepGuard: from the dash's
            // first step for PhaseDashRule.GuardSeconds), and the walk - the dash's travel too - feeds Quicksilver Stride.
            // Null for a hero without either.
            else
            {
                float fromX = _motion.X, fromY = _motion.Y;
                // ...and Mirror Riposte's window beside it (RiftbladeSkillRule.Guarded, the simulation's RiftWalk alike).
                if (Dash != null && Dash.GuardSeconds > 0f)
                {
                    Dash.StepGuard(Time.deltaTime);
                    _hero.State.SetGuarded(RiftbladeSkillRule.Guarded(Dash.Guarded, Riposte));
                }
                else if (Riposte != null)
                    _hero.State.SetGuarded(RiftbladeSkillRule.Guarded(false, Riposte));
                if (Dash != null && Dash.IsDashing)
                    IsMoving = Dash.Move(_motion, _arena.Geometry, Time.deltaTime);
                else
                {
                    float step = Time.deltaTime * Stamina.SpeedFactor;
                    // docs/66 M1: the ash tide slows the walk in its ash (null everywhere else).
                    if (FloorPace != null)
                        step = FloorPace(step);
                    IsMoving = _motion.Move(_steer.x, _steer.y, step, _arena.Geometry);
                }
                Momentum?.Walk(MomentumRule.Stride(fromX, fromY, _motion.X, _motion.Y));
            }
            // ...and after the walk a pad launches the hero once it has stood still on the pad's centre for the pad's beat
            // (HeroLeap.TryLaunch, the simulation's one body), while the Outworks phase or docs/65's open phase runs - the
            // Bell's swarm too (IsPadFloor) - and the hero is not in a jump's air (a hop on a pad's centre stands still, but it
            // stands on nothing).
            if (Leap != null && !Leap.IsAirborne && !IsJumpAirborne && _setup.Encounters != null &&
                _setup.Encounters.IsPadFloor && !IsPlanted)
                Leap.TryLaunch(_motion.X, _motion.Y, Time.deltaTime);
            // The jump's charge comes back on the game's clock, as the skills' cooldowns do.
            _jump?.Tick(Time.deltaTime);
            Stamina.Step(Time.deltaTime, fighting && IsMoving);
            if (IsMoving)
                transform.position = new Vector3(_motion.X, ArenaFloor.WorldY(_motion.Y), transform.position.z);
        }

        // The stick follows its own finger (docs/57 section 5.2, two-handed play: the left thumb steers while the right one
        // taps the skill buttons): a touch that begins off the UI while no finger steers takes the stick, wherever it
        // stands in the touch list, and keeps it until it lifts - a tap on a button with the other thumb, before or during
        // the steer, neither starts, moves nor ends it. With one finger this is the stick as it always read touch 0.
        private void ReadDrag()
        {
            if (TouchCount > 0)
            {
                if (_dragging && _fingerId >= 0)
                {
                    bool found = false;
                    for (int i = 0; i < TouchCount; i++)
                    {
                        Touch held = GetTouch(i);
                        if (held.fingerId != _fingerId)
                            continue;
                        found = true;
                        if (held.phase == TouchPhase.Ended || held.phase == TouchPhase.Canceled)
                            _dragging = false;
                        else
                            _dragCurrent = held.position;
                        break;
                    }
                    if (!found)
                        _dragging = false;
                }
                else if (_fingerId < 0)
                {
                    // A drag the mouse began (the Editor) ends when touches arrive.
                    _dragging = false;
                }
                if (!_dragging)
                {
                    _fingerId = -1;
                    for (int i = 0; i < TouchCount; i++)
                    {
                        Touch touch = GetTouch(i);
                        if (touch.phase != TouchPhase.Began || OverUi(touch.fingerId))
                            continue;
                        _dragging = true;
                        _fingerId = touch.fingerId;
                        _dragStart = touch.position;
                        _dragCurrent = touch.position;
                        break;
                    }
                }
                return;
            }
            if (_fingerId >= 0)
            {
                _dragging = false;
                _fingerId = -1;
            }

            if (Input.GetMouseButtonDown(0) && !OverUi(-1))
            {
                _dragging = true;
                _dragStart = Input.mousePosition;
            }
            if (!Input.GetMouseButton(0))
                _dragging = false;
            if (_dragging)
                _dragCurrent = Input.mousePosition;
        }

        private Vector2 _dragCurrent;

        // docs/62 section 13: the double tap, read over the same touches as the stick (or the mouse in the Editor), each with
        // the frame's unscaled time and its place in dp (JumpRule.PixelsPerDp: the phone's density, not its pixels). A press
        // on the HUD drops what is pending (the recogniser's), and so do a card choice, the pause and a run that is over: a
        // double tap read then launches nothing and is not kept. One read launches the jump at most once (TryJump).
        private void ReadTaps()
        {
            if (_taps == null)
                return;
            float now = InputSeconds;
            float perDp = JumpRule.PixelsPerDp(Screen.dpi);
            bool fire = _taps.Tick(now);
            int count = TouchCount;
            if (count > 0)
            {
                for (int i = 0; i < count; i++)
                {
                    Touch touch = GetTouch(i);
                    float x = touch.position.x / perDp, y = touch.position.y / perDp;
                    switch (touch.phase)
                    {
                        case TouchPhase.Began:
                            _taps.Press(touch.fingerId, now, x, y, OverUi(touch.fingerId));
                            break;
                        case TouchPhase.Ended:
                            fire |= _taps.Release(touch.fingerId, now, x, y);
                            break;
                        case TouchPhase.Canceled:
                            _taps.Lift(touch.fingerId);
                            break;
                        default:
                            _taps.Move(touch.fingerId, now, x, y);
                            break;
                    }
                }
            }
            // The mouse only where there is no touch screen to read (the Editor): a phone mirrors its touches on the mouse, and
            // a mirrored press read in a frame with no touch would be a phantom tap.
            else if (TestTouches == null && (Application.isEditor || !Input.touchSupported))
            {
                Vector2 mouse = Input.mousePosition;
                float x = mouse.x / perDp, y = mouse.y / perDp;
                if (Input.GetMouseButtonDown(0))
                    _taps.Press(DoubleTapRecognizer.MouseFinger, now, x, y, OverUi(-1));
                else if (Input.GetMouseButton(0))
                    _taps.Move(DoubleTapRecognizer.MouseFinger, now, x, y);
                if (Input.GetMouseButtonUp(0))
                    fire |= _taps.Release(DoubleTapRecognizer.MouseFinger, now, x, y);
            }
            if (!IsRunLive)
            {
                _taps.Cancel();
                return;
            }
            if (fire)
                TryJump(JumpSource.DoubleTap);
        }

        // The run on, the hero standing, no card choice and no pause over it: a press then may jump.
        private bool IsRunLive => _setup.Run != null && !_setup.Run.HasEnded && _hero.IsAlive &&
                                  (_setup.Choices == null || !_setup.Choices.IsOpen) &&
                                  (_setup.Pause == null || !_setup.Pause.IsPlayerPaused);

        // The walk's heading for the jump, noted while the stick steers on the ground: a held steer, or a drag past a tap's
        // slop (a tap's own drift is no walk, on a screen dense enough for it to pass the dead zone). A steer the lip of the
        // channel refuses still counts - the hero pressed against the lava faces it.
        private void NoteWalk()
        {
            if (_jump == null || _jump.IsAirborne || (Dash != null && Dash.IsDashing) || (Leap != null && Leap.IsAirborne) ||
                _steer.sqrMagnitude < .05f * .05f)
                return;
            if (_dragging && (_dragCurrent - _dragStart).magnitude <= JumpRule.TapSlopDp * JumpRule.PixelsPerDp(Screen.dpi))
                return;
            _walkHeading = _steer.normalized;
            _walkAt = InputSeconds;
        }

        // A press of the jump - the double tap, or development/jump-button.txt's button (JumpButtonView): one body for both.
        // Nothing at all without the Outworks' jump, while the stick is switched off, or with the run over, a choice open or
        // the game paused; otherwise the jump launches, or refuses and says why (HeroJump.Refused: outside the phase, in the
        // air, a Shield Rush travelling, no charge - a press then is dropped, never kept). The walk's heading remembered within
        // JumpRule.WalkMemorySeconds aims it; past that the hero hops where it stands. True when it launched.
        internal bool TryJump(JumpSource source)
        {
            if (_jump == null || !isActiveAndEnabled || _motion == null || !IsRunLive)
                return false;
            EncounterController encounters = _setup.Encounters;
            bool moving = InputSeconds - _walkAt <= JumpRule.WalkMemorySeconds;
            bool jumpFloor = encounters != null && encounters.IsJumpFloor;
            bool otherAirborne = Leap != null && Leap.IsAirborne, dashing = Dash != null && Dash.IsDashing;
            return (JumpGround is IFloorMap ground
                ? _jump.TryLaunch(source, jumpFloor, otherAirborne, dashing, _motion.X, _motion.Y, moving, _walkHeading.x,
                    _walkHeading.y, ground)
                : _jump.TryLaunch(source, jumpFloor, otherAirborne, dashing, _motion.X, _motion.Y, moving, _walkHeading.x,
                    _walkHeading.y, FoundryMap.OutworksChannelOpen)) == JumpRefusal.None;
        }

        // Screen pixels to a floor steer: past the dead zone the drag grows to full speed; up on the screen is depth.
        private Vector2 DragSteer()
        {
            Vector2 drag = _dragCurrent - _dragStart;
            float pixels = drag.magnitude;
            if (pixels < _deadZonePixels)
                return Vector2.zero;
            float strength = Mathf.Clamp01((pixels - _deadZonePixels) / (_fullSteerPixels - _deadZonePixels));
            var floor = new Vector2(drag.x, drag.y / ArenaFloor.DepthScale);
            return floor.normalized * strength;
        }

        private static bool OverUi(int pointerId)
        {
            EventSystem events = EventSystem.current;
            if (events == null)
                return false;
            return pointerId < 0 ? events.IsPointerOverGameObject() : events.IsPointerOverGameObject(pointerId);
        }
    }
}
