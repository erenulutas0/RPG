using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.UI;
using UnityEngine;

namespace Cryptforge.Core
{
    // docs/66 M1: the Choir of Gears' bell in the scene (BellRule), on a floor whose sites name it (IFloorSites.Hazard,
    // FloorHazard.Bell: development/new-floor.txt's Choir), as the pit's service runs on the court's. The bell's clock
    // (BellClock, BellRule's defaults: BellLevers) starts at the floor's start and runs on the floor's clock - every second
    // the horde's clock runs, none while a choice, the forge or the boss's reveal freezes it - so it tolls every
    // PeriodSeconds of the floor's own time. At each toll its wave runs from the bell to the walls; the frame its front
    // reaches a walker reads it once (BellClock.Strikes, each walker's own memory of the last toll that reached it): struck
    // in the open hall, sheltered in a pillar's shadow, outside the hall in a chapel, the gate's alcove or the entry passage
    // (BellRule.Reach). A struck hero pays HeroShare of its maximum health, a struck enemy EnemyShare of its own, the gate's
    // boss BossShare (BellRule.Pay, the one body the simulation pays through). An enemy that walks on while a wave runs is
    // not read by it. Nothing runs off the bell's floor, without a horde (the boss fallen, the walk out of the gate), with
    // the hero down or once the run has ended. BellView draws it; the run's telemetry logs each toll as its wave ends
    // (bell_toll).
    // docs/71 M3: on a run with the new floors placed (development/floors-4-5.txt) the bell's floor is floor 4, whose map
    // comes into play by a descent (or a deeper start): the service binds to it - its clock fresh from the floor's start -
    // the first frame the floor in play is a bell's map it has not bound to (Bound), and the view builds then.
    public sealed class BellService : MonoBehaviour
    {
        // The bell as the telemetry's killer (run_end's killed_by:bell_toll) when a toll fells the hero.
        public const string KillerId = "bell_toll";
        // The longest step the bell's clock takes at once: a frame's advance, or a test's skip, is stepped in pieces no
        // longer than this, so no step passes a period (BellClock refuses one).
        public const float MaxStepSeconds = .5f;

        private CombatSetup _setup;
        private Health _hero;
        private ArenaView _arena;
        private BellLevers _levers;
        private BellClock _clock;
        // The map the clock was built on (the floor in play's as it bound).
        private OpenMap _boundMap;
        // Whether the floor's clock was read last frame, and its reading then.
        private bool _clockRead;
        private float _floorSeconds;
        private bool _waveWasRunning;
        // Each walker's memory of the toll that last reached it (BellClock.Strikes): the hero's, and each wave place's and
        // horde place's with the body it was kept for and whether that body stood last frame - a new body, or one stood up
        // again from the pool, starts from the toll now ringing, so a wave already running does not read it.
        private int _heroToll;
        private readonly Health[] _waveBodies = new Health[PackLayout.MaxPackSize];
        private readonly int[] _waveTolls = new int[PackLayout.MaxPackSize];
        private readonly bool[] _waveStood = new bool[PackLayout.MaxPackSize];
        private readonly Health[] _hordeBodies = new Health[PackLayout.MaxPackSize];
        private readonly int[] _hordeTolls = new int[PackLayout.MaxPackSize];
        private readonly bool[] _hordeStood = new bool[PackLayout.MaxPackSize];

        // The bell's clock (its hall: ChoirOfGearsLayout.Hall on the floor's map); null off the bell's floor.
        public BellClock Clock => _clock;
        public BellHall Hall => _clock != null ? _clock.Hall : null;
        // A copy: the scene plays BellRule's defaults.
        public BellLevers Levers => _levers != null ? _levers.Copy() : null;
        public bool IsActive => _clock != null;
        // True while the bell's floor is in play and its clock runs (the floor's does).
        public bool IsRunning { get; private set; }
        // True while a toll's blow lands on the hero: that blow has no attacker, so whoever hears the hero's damage reads the
        // bell as its cause here (CombatSetup.OnHeroDamaged), as the pit's IsBurningHero.
        public bool IsTollingHero { get; private set; }

        // The last toll's account (bell_toll): its number, the floor's clock as it rang, what its front did to the hero
        // (Ahead until it reached it), what the hero paid, the enemies it struck and felled.
        public int Toll { get; private set; }
        public float TolledAt { get; private set; }
        public BellReach HeroReach { get; private set; }
        public float HeroPaid { get; private set; }
        public int EnemiesStruck { get; private set; }
        public int EnemiesKilled { get; private set; }
        // The toll's wave has run to the walls (or the bell stopped under it): its account is whole.
        public event Action Tolled;
        // The front reached the hero: struck, with the health it paid; or sheltered (a shadow) or outside the hall.
        public event Action<float> HeroStruck;
        public event Action<BellReach> HeroSpared;
        // The service bound to a bell's floor (its clock built): at Initialize on M1's floor 1, or the first frame a placed
        // floor 4's map is in play (docs/71 M3). A view built on the bell's hall waits for it.
        public event Action Bound;

        internal void Initialize(CombatSetup setup, Health hero)
        {
            _setup = setup;
            _hero = hero;
            _arena = FindFirstObjectByType<ArenaView>();
            Bind();
        }

        // Binds the bell to the floor in play when its sites name the bell and its map is not the one bound: BellRule's
        // defaults (BellLevers), the clock fresh, every walker's memory cleared. Nothing on any other floor.
        private void Bind()
        {
            ArenaView arena = _arena;
            if (arena == null || !arena.IsFoundryRegion || arena.OpenMap == null || ReferenceEquals(arena.OpenMap, _boundMap) ||
                !Rings(arena.Geometry))
                return;
            _boundMap = arena.OpenMap;
            _levers = new BellLevers();
            _clock = new BellClock(ChoirOfGearsLayout.Hall(arena.OpenMap, _levers.ShadowHalfWidth), _levers);
            _clockRead = false;
            _waveWasRunning = false;
            _heroToll = 0;
            Array.Clear(_waveBodies, 0, _waveBodies.Length);
            Array.Clear(_hordeBodies, 0, _hordeBodies.Length);
            Bound?.Invoke();
        }

        // Whether the floor in play rings the bell: its sites' hazard is the bell's (IFloorSites.Hazard).
        public static bool Rings(ArenaGeometry geometry) => geometry.Sites != null && geometry.Sites.Hazard == FloorHazard.Bell;

        private void Update() => StepFrame();

        // One frame: the floor's clock read, the bell stepped by its advance, every walker tracked and those the front
        // reaches this frame read. Internal for the allocation test (NewFloorsFlowTests): it allocates nothing.
        internal void StepFrame()
        {
            // docs/71 M3: a placed floor 4's map in play for the first time binds the bell (nothing allocated otherwise).
            if (_arena != null && _arena.OpenMap != null && !ReferenceEquals(_arena.OpenMap, _boundMap))
                Bind();
            if (_clock == null)
                return;
            EncounterController encounter = _setup.Encounters;
            IsRunning = !_setup.Run.HasEnded && _hero.IsAlive && Rings(_arena.Geometry) && encounter.IsHordeActive;
            if (!IsRunning)
            {
                _clockRead = false;
                // A wave the floor left under (the boss's fall, the hero's) is accounted for as it stops.
                if (_waveWasRunning)
                {
                    _waveWasRunning = false;
                    Tolled?.Invoke();
                }
                return;
            }
            float now = encounter.FloorClockSeconds;
            if (!_clockRead)
            {
                // The floor's start (or the bell's floor coming into play): the bell's clock begins here.
                _clockRead = true;
                _floorSeconds = now;
                Track(false);
                return;
            }
            float advance = now - _floorSeconds;
            _floorSeconds = now;
            if (!(advance > 0f))
                return;
            Advance(advance);
            Track(_clock.WaveRunning);
        }

        // The bell's clock moved on by seconds, in steps of at most MaxStepSeconds: each toll opens its account, each wave
        // that has run to the walls closes it. No walker is read here.
        private void Advance(float seconds)
        {
            while (seconds > 0f)
            {
                float step = Math.Min(seconds, MaxStepSeconds);
                seconds -= step;
                if (_clock.Step(step))
                    BeginToll();
                if (_waveWasRunning && !_clock.WaveRunning)
                    Tolled?.Invoke();
                _waveWasRunning = _clock.WaveRunning;
            }
        }

        private void BeginToll()
        {
            Toll = _clock.Tolls;
            TolledAt = _floorSeconds;
            HeroReach = BellReach.Ahead;
            HeroPaid = 0f;
            EnemiesStruck = 0;
            EnemiesKilled = 0;
        }

        // Every walker tracked, and with strike, read by the running wave: the hero, the wave's places, the horde's. A toll
        // that fells the last of a wave may move the floor on (a new wave, the gate opened, the horde released), so each
        // count is read again at every step and a place whose body changed starts again.
        private void Track(bool strike)
        {
            float heroX = _hero.transform.position.x, heroY = ArenaFloor.FloorY(_hero.transform.position.y);
            if (strike)
                StrikeHero(heroX, heroY);
            EncounterController encounter = _setup.Encounters;
            for (int i = 0; i < encounter.WaveEnemyCount && i < _waveBodies.Length; i++)
                StrikeEnemy(encounter, encounter.WaveEnemyAt(i), _waveBodies, _waveTolls, _waveStood, i, strike);
            for (int i = 0; i < encounter.HordeEnemyCount && i < _hordeBodies.Length; i++)
                StrikeEnemy(encounter, encounter.HordeEnemyAt(i), _hordeBodies, _hordeTolls, _hordeStood, i, strike);
        }

        private void StrikeHero(float x, float y)
        {
            int before = _heroToll;
            bool struck = _clock.Strikes(ref _heroToll, x, y);
            if (_heroToll == before)
                return;
            if (!struck)
            {
                HeroReach = BellRule.Reach(_clock.Hall, _clock.Front, x, y);
                HeroSpared?.Invoke(HeroReach);
                return;
            }
            HeroReach = BellReach.Struck;
            float pay = BellRule.Pay(_hero.Maximum, _levers.HeroShare);
            IsTollingHero = true;
            try
            {
                _hero.ApplyDamage(new DamageContext(pay));
            }
            finally
            {
                IsTollingHero = false;
            }
            HeroPaid = pay;
            HeroStruck?.Invoke(pay);
        }

        private void StrikeEnemy(EncounterController encounter, Health enemy, Health[] bodies, int[] tolls, bool[] stood,
            int place, bool strike)
        {
            bool alive = enemy != null && enemy.IsAlive;
            if (!ReferenceEquals(bodies[place], enemy) || (alive && !stood[place]))
            {
                bodies[place] = enemy;
                tolls[place] = _clock.Tolls;
                stood[place] = alive;
                return;
            }
            stood[place] = alive;
            if (!alive || !strike)
                return;
            Vector3 p = enemy.transform.position;
            if (!_clock.Strikes(ref tolls[place], p.x, ArenaFloor.FloorY(p.y)))
                return;
            float share = ReferenceEquals(enemy, encounter.GateBoss) ? _levers.BossShare : _levers.EnemyShare;
            enemy.ApplyDamage(new DamageContext(BellRule.Pay(enemy.Maximum, share)));
            EnemiesStruck++;
            if (!enemy.IsAlive)
                EnemiesKilled++;
        }

        // For tests and captures: the bell's clock moved on by seconds where everyone stands, no walker read - so the next
        // frames bring the warning and the toll without minutes of play. The floor's clock is untouched.
        internal void SkipBell(float seconds)
        {
            if (_clock == null || !(seconds > 0f))
                return;
            Advance(seconds);
        }
    }
}
