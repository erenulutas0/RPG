using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Content;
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
    // docs/71 N2, the conductor mode: from the frame Choirmaster Nine walks out of the Choir's gate to his fall
    // (WardenSlamService, Conduct) the bell's own clock stands (BellClock.Conduct) and it tolls only on his count (Ring).
    // His waves run as the floor's - the same front, the same per-walker memory - but each walker is read by his rule
    // (BellClock.ReadConducted, ChoirmasterRule.TollReach): out of the hall (a chapel, the gate's alcove, the entry passage)
    // is struck once the front passes the octagon's corner, and in phase two the hushed pillar's shadow (WaveHush, the one
    // chosen as his last wave ended) shelters nothing. The hero pays ChoirmasterRule.TollDamage (TollShare at the floor's
    // blow scale), Nine TollOnNine of his maximum, every other enemy TollOnEnemies. As each of his waves ends in phase two
    // the pillar whose shadow lies nearest the hero is hushed for the next toll (ChoirmasterRule.HushedPillar, NineCount.Hush;
    // Hushed). The simulation reads his waves through the same bodies (DescentSimulation.Nine.cs).
    // It runs after every strike of the frame and where the pit's does (AltarService says the whole order).
    [DefaultExecutionOrder(12)]
    public sealed class BellService : MonoBehaviour
    {
        // The bell as the telemetry's killer (run_end's killed_by:bell_toll) when a toll fells the hero.
        public const string KillerId = "bell_toll";
        // docs/71 15.8: Choirmaster Nine's toll as the killer (run_end's killed_by:nine_toll) when one of his waves fells the
        // hero (TollIsNine), as the simulation names it.
        public const string NineKillerId = "nine_toll";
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
        // docs/71 N2: the count conducting (null while the bell keeps its own clock), the tolls the bell had rung as he took
        // it and as he gave it back (his waves lie between: -1 with no conductor on this floor, int.MaxValue while he holds
        // it), and the hush of the wave running.
        private NineCount _conductor;
        private int _conductFrom = -1;
        private int _conductTo = int.MaxValue;
        private int _waveHush = -1;
        // docs/72: the standing Husher's pillar, as the great bell reads it (TollHush: put out during the swing, it counts
        // only from the next toll).
        private readonly TollHush _tollHush = new TollHush();

        // The pillar that shelters nobody from the floor's own toll - the next one's, or the one now ringing - because the
        // Husher holds its shadow out; -1 for none. Nine's hush is his own (WaveHush, NineCount.Hushed).
        public int HushedPillar => _clock != null && !_clock.Conducted ? _tollHush.Pillar : -1;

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

        // docs/71 N2, the conductor mode. The count holding the bell (null while it keeps its own clock).
        public NineCount Conductor => _conductor;
        public bool IsConducted => _conductor != null;
        // Whether the toll of the last account (Toll) is one of his: rung on his count, read by his rule.
        public bool TollIsNine { get; private set; }
        // The pillar whose shadow his running (or last) wave did not shelter: -1 for none.
        public int WaveHush => _waveHush;
        // His toll's account beyond the floor's: the phase it was rung in, where the front struck the hero (HeroStruckAt:
        // Struck in the open, Sheltered in the hushed pillar's shadow, Outside out of the hall; Ahead while unread or
        // spared), and whether it struck him and what he paid.
        public bool TollInPhaseTwo { get; private set; }
        public BellReach HeroStruckAt { get; private set; }
        public bool BossStruck { get; private set; }
        public float BossPaid { get; private set; }
        // As one of his waves ends in phase two: the pillar hushed for the next toll.
        public event Action<int> Hushed;
        // The bell's account of the hushes chosen in this scene.
        public int Hushes { get; private set; }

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
            _conductor = null;
            _conductFrom = -1;
            _conductTo = int.MaxValue;
            _waveHush = -1;
            _tollHush.Reset();
            Bound?.Invoke();
        }

        // docs/71 N2: Choirmaster Nine takes the bell (his count) or gives it back (null): its own clock stands from here
        // and runs on from where it stood once he gives it back; a floor's wave running as he takes it runs on
        // (BellClock.Conduct). The simulation's NineTune. Nothing off the bell's floor.
        internal void Conduct(NineCount count)
        {
            if (_clock == null)
                return;
            if (count != null)
            {
                _clock.Conduct(true);
                _conductor = count;
                _conductFrom = _clock.Tolls;
                _conductTo = int.MaxValue;
                _waveHush = -1;
                return;
            }
            if (_conductor == null)
                return;
            _clock.Conduct(false);
            _conductor = null;
            _conductTo = _clock.Tolls;
        }

        // docs/71 N2: his toll now (his count's ninth beat, WardenSlamService): a new toll of the bell, its wave from the next
        // step, the hush it reads the one his count holds now. Nothing unless he holds the bell.
        internal void Ring()
        {
            if (_conductor == null || _clock == null || !_clock.Conducted)
                return;
            _waveHush = _conductor.Hushed;
            _clock.Ring();
            BeginToll();
            TollInPhaseTwo = _conductor.PhaseTwo;
        }

        // Whether the bell's running (or last) toll is one of his.
        private bool NineWave => _conductFrom >= 0 && _clock.Tolls > _conductFrom && _clock.Tolls <= _conductTo;

        // Whether the floor in play rings the bell: its sites' hazard is the bell's (IFloorSites.Hazard).
        public static bool Rings(ArenaGeometry geometry) => geometry.Sites != null && geometry.Sites.Hazard == FloorHazard.Bell;

        private void Update() => StepFrame();

        // docs/71 15.8: the run is ending (CombatSetup's RunState.Ending, before the telemetry's run_end): a wave still running
        // has its account closed now (Tolled: bell_toll, or nine_toll for his), as the frame after would have closed it on
        // the bell's stop - once, for the next frame finds no wave running. Its enemies struck later in this frame are not in
        // it. Nothing off the bell's floor or between waves.
        internal void CloseOnRunEnding()
        {
            if (_clock == null || !_waveWasRunning)
                return;
            _waveWasRunning = false;
            Tolled?.Invoke();
        }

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
                _tollHush.Read(_clock, _setup.FloorEnemies != null ? _setup.FloorEnemies.HushedPillar : -1);
                if (_waveWasRunning && !_clock.WaveRunning)
                {
                    // docs/71 N2: as one of his waves ends in phase two, the hush for his next toll (the simulation's
                    // NineWaveEnds), before the toll's account closes.
                    if (TollIsNine)
                        HushAsTheWaveEnds();
                    Tolled?.Invoke();
                }
                _waveWasRunning = _clock.WaveRunning;
            }
        }

        // The pillar whose shadow lies nearest the hero, hushed for his next toll: in his phase two, the hero standing, while
        // he holds the bell (ChoirmasterRule.HushedPillar; his last wave after his fall hushes nothing).
        private void HushAsTheWaveEnds()
        {
            NineCount count = _conductor;
            if (count == null || !count.PhaseTwo || count.Levers.Hush <= 0 || !_hero.IsAlive)
                return;
            int pillar = ChoirmasterRule.HushedPillar(_clock.Hall, _hero.transform.position.x,
                ArenaFloor.FloorY(_hero.transform.position.y));
            count.Hush(pillar);
            Hushes++;
            Hushed?.Invoke(pillar);
        }

        private void BeginToll()
        {
            Toll = _clock.Tolls;
            TolledAt = _floorSeconds;
            HeroReach = BellReach.Ahead;
            HeroPaid = 0f;
            EnemiesStruck = 0;
            EnemiesKilled = 0;
            TollIsNine = NineWave;
            TollInPhaseTwo = false;
            HeroStruckAt = BellReach.Ahead;
            BossStruck = false;
            BossPaid = 0f;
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
            if (NineWave)
            {
                StrikeHeroConducted(x, y);
                return;
            }
            int before = _heroToll;
            bool struck = _clock.Strikes(ref _heroToll, x, y, _tollHush.Pillar);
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
            // The account whole before the blow lands: a toll that fells the hero closes it as the run ends (docs/71 15.8).
            HeroPaid = pay;
            IsTollingHero = true;
            try
            {
                _hero.ApplyDamage(new DamageContext(pay));
            }
            finally
            {
                IsTollingHero = false;
            }
            HeroStruck?.Invoke(pay);
        }

        // docs/71 N2: the hero read by his rule (BellClock.ReadConducted): struck in the open, out of the hall once the front
        // passes the octagon's corner and in the hushed pillar's shadow, for ChoirmasterRule.TollDamage at the floor's blow
        // scale; sheltered in any other pillar's shadow.
        private void StrikeHeroConducted(float x, float y)
        {
            BellReach reach = _clock.ReadConducted(ref _heroToll, x, y, _waveHush, false);
            if (reach == BellReach.Ahead)
                return;
            if (reach != BellReach.Struck)
            {
                HeroReach = reach;
                HeroSpared?.Invoke(reach);
                return;
            }
            HeroReach = BellReach.Struck;
            // Where it stood as the floor reads it: the open (Struck), the hushed shadow (Sheltered), out of the hall.
            BellReach floor = BellRule.Reach(_clock.Hall, _clock.Front, x, y);
            HeroStruckAt = floor == BellReach.Struck || floor == BellReach.Sheltered ? floor : BellReach.Outside;
            FloorDefinition definition = _setup.Encounters.Floor;
            float blowScale = WardenRule.GateBlowScaleOn(definition != null ? definition.FoundryGateBlowScale : 0f);
            float pay = ChoirmasterRule.TollDamage(_hero.Maximum, ChoirmasterRule.TollShare, blowScale);
            HeroPaid = pay;
            IsTollingHero = true;
            try
            {
                _hero.ApplyDamage(new DamageContext(pay));
            }
            finally
            {
                IsTollingHero = false;
            }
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
            bool boss = ReferenceEquals(enemy, encounter.GateBoss);
            float share;
            if (NineWave)
            {
                // docs/71 N2: his wave, read by his rule; Nine pays his own share (he is the gate boss while he stands), every
                // other enemy the floor's.
                if (_clock.ReadConducted(ref tolls[place], p.x, ArenaFloor.FloorY(p.y), _waveHush, false) != BellReach.Struck)
                    return;
                share = boss ? ChoirmasterRule.TollOnNine : ChoirmasterRule.TollOnEnemies;
            }
            else
            {
                if (!_clock.Strikes(ref tolls[place], p.x, ArenaFloor.FloorY(p.y), _tollHush.Pillar))
                    return;
                share = boss ? _levers.BossShare : _levers.EnemyShare;
            }
            float before = enemy.Current;
            enemy.ApplyDamage(new DamageContext(BellRule.Pay(enemy.Maximum, share)));
            EnemiesStruck++;
            if (boss && TollIsNine)
            {
                BossStruck = true;
                BossPaid += before - enemy.Current;
            }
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
