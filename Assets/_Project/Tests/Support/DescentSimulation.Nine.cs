using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;

namespace Cryptforge.Tests
{
    // docs/71 step N1 (2026-12-09): Choirmaster Nine, the Choir of Gears' gate boss (ChoirmasterRule, NineCount), in the
    // simulation only, behind a research lever: FoundryLevers.NewFloorBoss (None - the Warden stand-in, the default - or Own).
    // With it, a floor that plays the Choir (B0's floor 4, NewFloorsPlacedOf; or M2's floor 1, NewFloorOf) has Nine at its
    // gate in the stand-in's place, his two Cinder Mites kept, at NineGateShare of his authored 300 (NineFloorOneShare on
    // floor 1, set by the caller as floor 1's levers), and:
    // - his count (NineCount) is stepped where the Warden's slam clock is (StepWarden), so his downbeat is the Warden's mark
    //   for everything that reads one (the pilots' escape, the skills' footwork; GateMarked and its kin below);
    // - he conducts the floor's bell (StepNewFloor's StepBell): the bell's clock stands from the frame he is the gate boss
    //   (his reveal) to his fall (BellClock.Conduct), and tolls on his count (BellClock.Ring); his waves are read by
    //   ChoirmasterRule.TollReach (BellClock.ReadConducted) - no shelter out of the hall, the hushed pillar's shadow none;
    //   the hero pays TollShare at the floor's blow scale, an enemy TollOnEnemies, Nine TollOnNine;
    // - in phase two, as each of his waves ends, the pillar nearest the hero is hushed for the next (ChoirmasterRule.
    //   HushedPillar, NineCount.Hush);
    // - his baton is held from each downbeat's mark and from each breath (NineCount.HoldsBatonFor), never for a hero at his
    //   feet as the mark or the breath began (MyrrRule.HoldsHook, GateBossHeld).
    // The pilots (docs/71 2.6, on the new floor's habit dice): careful and standing shelter every toll from the breath's
    // reaction in the nearest un-hushed shadow they reach before the front, and hold still until it passes; the first-card
    // pilot answers 3 breaths in 4 and reads the hush only on arriving in its shadow (then runs on); the clumsy pilot half the
    // breaths, half a second late, never reading the hush; the auto-farmer never. Every behaviour keys on Nine's definition,
    // which only the lever puts at a gate: without it the run is the run it was.
    internal static partial class DescentSimulation
    {
        // Nine's body (docs/71 2.4): the Warden's 300, the Grafting Hook's 5.5 every 1.8 s as his baton, a slow walk.
        public static readonly Enemy ChoirmasterNine = new Enemy { Name = "Choirmaster Nine", Health = 300f, Damage = 5.5f, Interval = 1.8f, InitialDelay = 1f, EnrageAt = .5f, Gold = 50, Experience = 10, Speed = .8f, Reach = 1.7f };

        // FoundryResult.Killer of his toll and his downbeat.
        public const string NineTollHarm = "nine toll";
        public const string NineDownbeatHarm = "nine downbeat";
        // FoundryResult.Killer of the Warden's, the Regent's and Myrr's slam (docs/76 section 3.1 reads it: AchievementRecord).
        public const string WardenSlamHarm = "Warden slam";

        // His share of his authored 300 at B0b's floor 4 (FoundryLevers.NewFloorsTiered: x2.058 health, the gate boss's
        // x1.3225) with his toll and downbeat at NineGateBlowScale: docs/82 section 9.2's fit, every hero's careful fight
        // with human hands in 45-65 s. Before it docs/71 section 11's 3.5 with both at 1 (NineFittedShare).
        public const float NineGateShare = 4.4f;
        public const float NineGateBlowScale = .56f;
        public const float NineFittedShare = 3.5f;
        // ...and on M2's floor 1 (new-floor.txt's greybox placement: floor 1's tier, its blow and weapon at floor 1's own).
        public const float NineFloorOneShare = 9f;
        // His baton's scale at B0b's floor 4 (the floor's _foundryGateWeaponScale; FoundryLevers.NineWeaponScale 0 reads
        // it): NineGateBlowScale of the 2.5 it was fitted at (NineFittedWeaponScale).
        public const float NineGateWeaponScale = 1.4f;
        // docs/71 N1b's fit with ChoirmasterRule.FeetReach 1.8, so his baton takes from each cohort about what the
        // stand-in's hammer took (seeds 1-200: careful 4.3 / 5.1 %, standing 15.2 / 15.9 %, first-card 4.6 / 6.0 %, clumsy
        // 5.6 / 5.1 % of the hero's maximum a fight). He swings rarely - held through most of his count, out of reach while
        // the hero shelters - so each swing weighs more than the hammer's.
        public const float NineFittedWeaponScale = 2.5f;

        // Which boss a new floor's gate holds (docs/71 section 4).
        internal enum NewFloorBoss
        {
            // The Forge Warden stands in (B0, M2).
            None = 0,
            // The floor's own: Choirmaster Nine on the Choir (the Starved Astronomer is A1's, not built).
            Own = 1
        }

        // How a cohort reads the hush (docs/71 2.6).
        internal enum NineHushRead
        {
            // As it is shown (careful, standing): the hushed pillar is never its goal.
            Ahead,
            // Only on arriving in its shadow (first-card): then it runs on to another.
            OnArrival,
            // Never (clumsy): it stays in the hollow shadow.
            Never
        }

        internal static NineHushRead NineHushOf(AutopilotCohort cohort)
        {
            if (cohort == null)
                return NineHushRead.Never;
            switch (cohort.Name)
            {
                case "first-card": return NineHushRead.OnArrival;
                case "clumsy": return NineHushRead.Never;
                default: return NineHushRead.Ahead;
            }
        }

        internal sealed partial class FoundryLevers
        {
            // docs/71: the new floors' own gate bosses (off: the Warden stand-in). Read only on a floor that plays the Choir.
            public NewFloorBoss NewFloorBoss;
            // Research only: Nine's numbers (null: ChoirmasterRule's), his share on B0's floor 4 (0: NineGateShare), his blow
            // against the rule's (0: NineGateBlowScale; 1 is the rule's own) and his baton's (0: NineGateWeaponScale).
            public ChoirmasterLevers NineLevers;
            public float NineHealthShare;
            public float NineBlowScale;
            public float NineWeaponScale;
            // Research only (docs/71 N1b): his walk in floor units a second (0: his body's, ChoirmasterNine.Speed).
            public float NineWalk;
        }

        // Nine at a placed floor's gate where the levers ask for him (NewFloorsPlacedOf): the Choir's gate boss replaced in
        // its rooms, the floor's share and scales his. Nothing without the lever, or on a floor that is not the Choir.
        internal static void NineAtGate(FoundryFloor floor, FoundryLevers levers)
        {
            if (levers == null || levers.NewFloorBoss != NewFloorBoss.Own || floor == null || floor.Rule != NewFloor.Choir)
                return;
            SwapGateBoss(floor, levers);
            floor.GateHealthShare = levers.NineHealthShare > 0f ? levers.NineHealthShare : NineGateShare;
            floor.GateBlowScale = levers.NineBlowScale > 0f ? levers.NineBlowScale : NineGateBlowScale;
            floor.GateWeaponScale = levers.NineWeaponScale > 0f ? levers.NineWeaponScale : NineGateWeaponScale;
        }

        // M2's floor 1 on the Choir with Nine at its gate (NewFloorOf): only his body; floor 1's share and scales are the
        // run's levers (WardenHealthShare and its kin, NineFloorOneShare for the research).
        internal static void NineAtFloorOne(FoundryFloor floor, FoundryLevers levers)
        {
            if (levers == null || levers.NewFloorBoss != NewFloorBoss.Own || floor == null || floor.Rule != NewFloor.Choir)
                return;
            SwapGateBoss(floor, levers);
        }

        private static void SwapGateBoss(FoundryFloor floor, FoundryLevers levers)
        {
            Enemy nine = ChoirmasterNine;
            if (levers.NineWalk > 0f)
                nine = new Enemy
                {
                    Name = nine.Name, Health = nine.Health, Damage = nine.Damage, Interval = nine.Interval,
                    InitialDelay = nine.InitialDelay, EnrageAt = nine.EnrageAt, Gold = nine.Gold, Experience = nine.Experience,
                    Speed = levers.NineWalk, Reach = nine.Reach
                };
            var rooms = new Enemy[floor.Rooms.Length][][];
            for (int r = 0; r < rooms.Length; r++)
            {
                if (floor.Rooms[r] == null)
                    continue;
                rooms[r] = new Enemy[floor.Rooms[r].Length][];
                for (int w = 0; w < rooms[r].Length; w++)
                {
                    Enemy[] wave = (Enemy[])floor.Rooms[r][w].Clone();
                    if (floor.Kinds[r] == RoomKind.Boss && wave.Length > 0)
                        wave[0] = nine;
                    rooms[r][w] = wave;
                }
            }
            floor.Rooms = rooms;
        }

        internal sealed partial class FoundryResult
        {
            // docs/71 N1's readings (0, or -1, on a floor without Nine). His fight: fought, the run second phase two began
            // (from the gate wave's start); his tolls; the hero's readings of them - struck (in the open, in the hushed
            // shadow, out of the hall), sheltered; the pilot's - answered (it headed for a shadow), no un-hushed shadow it
            // could reach before the front, let pass by its habit, found its shadow hollow on arriving; the health his tolls
            // took from the hero; the enemies his tolls struck, the tolls that struck him and the health they took; his
            // downbeats marked and landed, at his feet; his breaths; the hushes; his baton's landings (at his feet).
            public int NineFought;
            public float NinePhaseTwoAt = -1f;
            public int NineTolls;
            public int NineStruck;
            public int NineStruckHushed;
            public int NineStruckOutside;
            public int NineSheltered;
            public int NineAnswered;
            public int NineUnreachable;
            public int NineIgnored;
            public int NineHollowFound;
            public float NineTollTaken;
            public int NineEnemiesTolled;
            public int NineBossTolled;
            public float NineBossTollTaken;
            public float NineMaximum;
            public int NineDownbeats;
            public int NineDownbeatHits;
            public int NineFeetBeats;
            public int NineBreaths;
            public int NineHushes;
            // The hushes the pilot walked out of before the breath (NineHushRead.Ahead).
            public int NineHushLeft;
            public int NineBatonHits;
            public int NineBatonFeetHits;
        }

        private sealed partial class FoundryRun
        {
            // His count while he is the gate boss (null otherwise) and its levers; whether his baton is free through this
            // beat (the hero at his feet as the mark or the breath began); his tolls on the bell's count - the toll the bell
            // had rung as he took it (-1 with no Nine on this floor) and the last of his (int.MaxValue while he stands); the
            // hush of the wave running; whether one of his waves ran last frame.
            private NineCount _nine;
            private ChoirmasterLevers _nineLevers;
            private bool _nineBatonFree;
            private int _nineTollFrom = -1;
            private int _nineTollTo = int.MaxValue;
            private int _nineWaveHush = -1;
            private bool _nineWaveLive;
            // The pilot: the shadow nodes (no node out of the hall), their pillars and distances from the bell; the toll it
            // last decided on, whether it answers it, when the breath began and for which toll, its goal node and pillar,
            // whether it found its shadow hollow this toll.
            private int[] _nineNodes;
            private int[] _ninePillar;
            private float[] _nineRadius;
            private int _nineDecidedFor = -1;
            private bool _nineAnswers;
            private int _nineBreathFor = -1;
            private float _nineBreathAt;
            private int _nineTarget = -1;
            private int _nineTargetPillar = -1;
            private bool _nineFoundHollow;
            // When the hush was last shown, and the hush the pilot last walked out of.
            private float _nineHushAt;
            private int _nineHushLeftFor = -1;

            private static bool IsNine(Foe foe) =>
                foe != null && (ReferenceEquals(foe.Definition, ChoirmasterNine) || foe.Definition.Name == ChoirmasterNine.Name);

            // ---- What reads the gate boss's mark (the Warden's clock, or Nine's count) -------------------------------

            private bool GateMarked => _nine != null ? _nine.IsMarked : _slam.IsMarked;
            private float GateTelegraphProgress => _nine != null ? _nine.TelegraphProgress : _slam.TelegraphProgress;
            private float GateTelegraph => _nine != null ? _nine.Telegraph : _slam.Telegraph;
            private bool GateHoldsWeaponFor(float recoverySeconds) =>
                _nine != null ? _nine.HoldsBatonFor(_nineLevers.BatonRecovery) : _slam.HoldsWeaponFor(recoverySeconds);

            // How far from the mark the pilots step: Myrr's snare, Nine's downbeat, the Warden's circle (its 0.6 margin).
            private float MarkEscapeReach() =>
                IsMyrr(_slamBoss) ? MyrrRule.EscapeReach(_levers.MyrrSnareRadius)
                : _nine != null ? MyrrRule.EscapeReach(_nineLevers.DownbeatRadius)
                : _lens != null ? MyrrRule.EscapeReach(_astroLevers.SpotRadius)
                : WardenRule.SlamRadius + .6f;

            // ---- His fight --------------------------------------------------------------------------------------------

            // StepWarden's new gate boss: his count and the bell's conductor for Nine; nothing for any other (his last
            // fight's end given back first).
            private void NineTune(Foe gate)
            {
                if (_nine != null)
                {
                    _nine = null;
                    _nineBatonFree = false;
                    if (_choirBell != null)
                    {
                        _choirBell.Conduct(false);
                        _nineTollTo = _choirBell.Tolls;
                    }
                }
                if (gate == null || !IsNine(gate))
                    return;
                _nineLevers = (_levers.NineLevers ?? new ChoirmasterLevers()).Copy();
                _nine = new NineCount(_nineLevers);
                _nineBatonFree = false;
                _result.NineFought++;
                _result.NineMaximum = gate.Health.Maximum;
                _nineDecidedFor = -1;
                _nineBreathFor = -1;
                _nineTarget = -1;
                _nineTargetPillar = -1;
                if (_choirBell == null)
                    return;
                _choirBell.Conduct(true);
                _nineTollFrom = _choirBell.Tolls;
                _nineTollTo = int.MaxValue;
                _nineWaveHush = -1;
                _nineWaveLive = false;
                NineShelters(_choirBell.Hall);
            }

            // The pilot's shelters in his fight: the floor's shelter nodes deep in a pillar's shadow (none out of the hall).
            private void NineShelters(BellHall hall)
            {
                var map = (OpenMap)Ground;
                var nodes = new List<int>();
                var pillars = new List<int>();
                var radius = new List<float>();
                for (int i = 0; _shelterNodes != null && i < _shelterNodes.Length; i++)
                {
                    int node = _shelterNodes[i];
                    float x = map.NodeX(node), y = map.NodeY(node);
                    if (!Around(hall, x, y, ShadowDeep, true))
                        continue;
                    nodes.Add(node);
                    pillars.Add(hall.Shadow(x, y));
                    radius.Add(_shelterRadius[i]);
                }
                _nineNodes = nodes.ToArray();
                _ninePillar = pillars.ToArray();
                _nineRadius = radius.ToArray();
            }

            // Phase two (StepWarden, the frame he crosses half his health).
            private void NinePhaseTwo()
            {
                _result.NinePhaseTwoAt = _seconds - _waveStartedAt;
                if (_trace != null)
                    Emit($"nine_phase_two hp={N(_heroHealth.Current)}");
            }

            // StepWarden for Nine, every running frame of his fight: his count, its mark, landing, breath and toll.
            private void NineStep(Foe boss)
            {
                switch (_nine.Advance(Step, _slamEnraged))
                {
                    case NineCount.Step.Marked:
                        _markX = HeroX;
                        _markY = HeroY;
                        WatchMark(boss);
                        _result.NineDownbeats++;
                        _nineBatonFree = _nineLevers.FeetReach > 0f &&
                                         MyrrRule.AtHerFeet(_markX, _markY, boss.X, boss.Y, _nineLevers.FeetReach);
                        if (_nineBatonFree)
                            _result.NineFeetBeats++;
                        if (_trace != null)
                            Emit($"nine_downbeat_mark x={N(_markX)} y={N(_markY)} feet={_nineBatonFree} d={N((float)Math.Sqrt(ArenaFloor.FloorDistanceSquared(_markX, _markY, boss.X, boss.Y)))} hp={N(_heroHealth.Current)}");
                        break;
                    case NineCount.Step.Landed:
                    {
                        _result.Slams++;
                        WatchBlow();
                        bool hit = _heroHealth.IsAlive && MyrrRule.InSnare(HeroX, HeroY, _markX, _markY, _nineLevers.DownbeatRadius);
                        if (hit)
                        {
                            _result.SlamHits++;
                            _result.NineDownbeatHits++;
                            _harmIsSlam = true;
                            _hero.ApplyDamage(new DamageContext(ChoirmasterRule.DownbeatDamage(_heroHealth.Maximum,
                                _nineLevers.DownbeatShare, _levers.WardenBlowScale), boss));
                            _harmIsSlam = false;
                        }
                        if (_trace != null)
                            Emit($"nine_downbeat hit={hit} hp={N(_heroHealth.Current)}");
                        break;
                    }
                    case NineCount.Step.Breath:
                        _result.NineBreaths++;
                        _nineBreathFor = _choirBell != null ? _choirBell.Tolls + 1 : -1;
                        _nineBreathAt = _seconds;
                        _nineBatonFree = _nineLevers.FeetReach > 0f &&
                                         MyrrRule.AtHerFeet(HeroX, HeroY, boss.X, boss.Y, _nineLevers.FeetReach);
                        if (_nineBatonFree)
                            _result.NineFeetBeats++;
                        if (_trace != null)
                            Emit($"nine_breath hushed={_nine.Hushed} x={N(HeroX)} y={N(HeroY)} feet={_nineBatonFree} d={N((float)Math.Sqrt(ArenaFloor.FloorDistanceSquared(HeroX, HeroY, boss.X, boss.Y)))} hp={N(_heroHealth.Current)}");
                        break;
                    case NineCount.Step.Toll:
                        _result.NineTolls++;
                        if (_choirBell != null)
                        {
                            _nineWaveHush = _nine.Hushed;
                            _choirBell.Ring();
                        }
                        if (_trace != null)
                            Emit($"nine_toll toll={_nine.Tolls} hushed={_nineWaveHush} x={N(HeroX)} y={N(HeroY)} hp={N(_heroHealth.Current)}");
                        break;
                }
            }

            // Whether his baton is held now (GateBossHeld): his count's hold, but never when it is free.
            private bool NineBatonHeld() =>
                MyrrRule.HoldsHook(_nine != null && _nine.HoldsBatonFor(_nineLevers.BatonRecovery), _nineBatonFree);

            // EnemyAttack's hook: his baton landed on the hero.
            private void NineBatonStruck(Foe boss)
            {
                _result.NineBatonHits++;
                if (MyrrRule.AtHerFeet(HeroX, HeroY, boss.X, boss.Y, ChoirmasterRule.FeetReach))
                    _result.NineBatonFeetHits++;
            }

            // ---- His waves (StepBell) ---------------------------------------------------------------------------------

            // Whether the bell's running toll is his (rung on his count).
            private bool NineWave => _nineTollFrom >= 0 && _choirBell.Tolls > _nineTollFrom && _choirBell.Tolls <= _nineTollTo;

            // StepBell's hook before it reads a wave: as one of his waves ends, phase two's hush for the next toll, chosen by
            // where the hero stands. Nothing without Nine on this floor.
            private void NineWaveEnds()
            {
                if (_nineTollFrom < 0)
                    return;
                bool live = _choirBell.WaveRunning && NineWave;
                if (_nineWaveLive && !live && _nine != null && _nine.PhaseTwo && _nineLevers.Hush > 0 && _heroHealth.IsAlive)
                {
                    int pillar = ChoirmasterRule.HushedPillar(_choirBell.Hall, HeroX, HeroY);
                    _nine.Hush(pillar);
                    _nineHushAt = _seconds;
                    _result.NineHushes++;
                    if (_trace != null)
                        Emit($"nine_hush pillar={pillar} x={N(HeroX)} y={N(HeroY)}");
                }
                _nineWaveLive = live;
            }

            // StepBell for one of his waves: the hero, then every enemy, read by his rule (BellClock.ReadConducted).
            private void NineReads()
            {
                BellHall hall = _choirBell.Hall;
                bool outside = _nineLevers != null && _nineLevers.OutsideShelters;
                float tollShare = _nineLevers != null ? _nineLevers.TollShare : ChoirmasterRule.TollShare;
                BellReach reach = _choirBell.ReadConducted(ref _heroToll, HeroX, HeroY, _nineWaveHush, outside);
                if (reach == BellReach.Struck)
                {
                    _result.BellStruck++;
                    _result.NineStruck++;
                    BellReach floor = BellRule.Reach(hall, _choirBell.Front, HeroX, HeroY);
                    if (floor == BellReach.Sheltered)
                        _result.NineStruckHushed++;
                    else if (floor != BellReach.Struck)
                        _result.NineStruckOutside++;
                    float lost = _heroHealth.Current;
                    _hazardHarm = NineTollHarm;
                    _harmIsSlam = false;
                    _hero.ApplyDamage(new DamageContext(ChoirmasterRule.TollDamage(_heroHealth.Maximum, tollShare,
                        _levers.WardenBlowScale)));
                    _hazardHarm = null;
                    _result.BellTaken += lost - _heroHealth.Current;
                    _result.NineTollTaken += lost - _heroHealth.Current;
                    if (_trace != null)
                        Emit($"nine_struck toll={_choirBell.Tolls} floor={floor} hp={N(_heroHealth.Current)} x={N(HeroX)} y={N(HeroY)}");
                }
                else if (reach != BellReach.Ahead)
                {
                    _result.NineSheltered++;
                    if (reach == BellReach.Sheltered)
                        _result.BellSheltered++;
                    else
                        _result.BellOutside++;
                }
                Foe gate = GateBoss;
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (!IsValid(foe) || !foe.BellSeen)
                        continue;
                    if (_choirBell.ReadConducted(ref foe.BellToll, foe.X, foe.Y, _nineWaveHush, outside) != BellReach.Struck)
                        continue;
                    bool boss = ReferenceEquals(foe, gate);
                    bool nine = boss && IsNine(foe);
                    _result.BellEnemiesStruck++;
                    _result.NineEnemiesTolled++;
                    if (boss)
                        _result.BellBossStruck++;
                    if (nine)
                        _result.NineBossTolled++;
                    float share = nine ? _nineLevers.TollOnNine : boss ? _bellLevers.BossShare
                        : _nineLevers != null ? _nineLevers.TollOnEnemies : _bellLevers.EnemyShare;
                    float before = foe.Health.Current;
                    _source = DamageSource.Pit;
                    foe.ApplyDamage(new DamageContext(BellRule.Pay(foe.Health.Maximum, share)));
                    if (nine)
                        _result.NineBossTollTaken += before - foe.Health.Current;
                    if (!foe.IsAlive)
                        _result.BellKills++;
                }
            }

            // ---- The pilot --------------------------------------------------------------------------------------------

            // Whether the pilot reads his breath and waves (NewFloorShelterGoal): while he conducts, and while his last wave
            // runs on after his fall.
            private bool NineConducts() =>
                _nineTollFrom >= 0 && _choirBell != null && (_choirBell.Conducted || (_choirBell.WaveRunning && NineWave));

            // From his breath until his wave has passed the hero: the nearest shadow it reaches before the front, the hushed
            // pillar's never for a cohort that reads the hush; in a shadow already it holds still.
            private bool NineShelterGoal(float x, float y, ref float gx, ref float gy, ref float stop)
            {
                bool breathing = _nine != null && _nine.IsBreathing;
                int toll = breathing ? _choirBell.Tolls + 1
                    : _choirBell.WaveRunning && NineWave && _heroToll != _choirBell.Tolls ? _choirBell.Tolls
                    : -1;
                if (toll < 0)
                {
                    _nineTarget = -1;
                    return NineLeavesTheHush(x, y, ref gx, ref gy, ref stop);
                }
                if (_nineDecidedFor != toll)
                {
                    _nineDecidedFor = toll;
                    _nineTarget = -1;
                    _nineTargetPillar = -1;
                    _nineFoundHollow = false;
                    _nineAnswers = TakesOnNewFloor(_habits.BellShare);
                    if (!_nineAnswers)
                        _result.NineIgnored++;
                }
                if (!_nineAnswers)
                    return false;
                float onset = _nineBreathFor == toll ? _nineBreathAt : _seconds;
                float reaction = (_realism != null ? _realism.GlowReaction : 0f) + _habits.BellDelay;
                if (reaction > 0f && !Perceived(onset, reaction))
                    return false;
                BellHall hall = _choirBell.Hall;
                // The hush this toll reads: the next toll's while he breathes, the running wave's after.
                int hushed = breathing ? _nine.Hushed : _nineWaveHush;
                NineHushRead read = NineHushOf(_levers.Cohort);
                int under = BellRule.ShelteringPillar(hall, x, y);
                if (read == NineHushRead.OnArrival && !_nineFoundHollow && hushed >= 0 && under == hushed)
                {
                    _nineFoundHollow = true;
                    _nineTarget = -1;
                    _result.NineHollowFound++;
                }
                int avoid = read == NineHushRead.Ahead || (read == NineHushRead.OnArrival && _nineFoundHollow) ? hushed : -1;
                if (BellRule.ShelteringPillar(hall, x, y, avoid) >= 0)
                {
                    stop = 0f;
                    return true;
                }
                if (_nineTarget >= 0 && _nineTargetPillar == avoid)
                    _nineTarget = -1;
                if (_nineTarget == -1)
                {
                    _nineTarget = NearestNineShelter(x, y, avoid, out _nineTargetPillar);
                    if (_nineTarget < 0)
                    {
                        _nineTarget = -2;
                        _result.NineUnreachable++;
                        if (_trace != null)
                            Emit($"nine_no_shelter toll={toll} hushed={hushed} x={N(x)} y={N(y)}");
                        return false;
                    }
                    _result.NineAnswered++;
                }
                if (_nineTarget < 0)
                    return false;
                var map = (OpenMap)Ground;
                gx = map.NodeX(_nineTarget);
                gy = map.NodeY(_nineTarget);
                stop = .1f;
                return true;
            }

            // Between his tolls, a pilot that reads the hush as it is shown (NineHushRead.Ahead: careful, standing) walks out
            // of the hushed pillar's shadow - it will shelter nothing at the next toll, and its far end by the wall is out of
            // the race to any other shadow (R4-hush's cells) - to the nearest other shadow node, a reaction after it was shown;
            // then it plays on. docs/71 2.3: the hush is "read 9 s ahead".
            private bool NineLeavesTheHush(float x, float y, ref float gx, ref float gy, ref float stop)
            {
                if (_nine == null || !_nine.PhaseTwo || _nine.Hushed < 0 || NineHushOf(_levers.Cohort) != NineHushRead.Ahead ||
                    !NineReadsTheHush)
                    return false;
                BellHall hall = _choirBell.Hall;
                if (BellRule.ShelteringPillar(hall, x, y) != _nine.Hushed)
                    return false;
                if (_realism != null && !Perceived(_nineHushAt, _realism.GlowReaction))
                    return false;
                int node = NearestNineShelter(x, y, _nine.Hushed, out _, false);
                if (node < 0)
                    return false;
                if (_nineHushLeftFor != _result.NineHushes)
                {
                    _nineHushLeftFor = _result.NineHushes;
                    _result.NineHushLeft++;
                }
                var map = (OpenMap)Ground;
                gx = map.NodeX(node);
                gy = map.NodeY(node);
                stop = .1f;
                return true;
            }

            // Whether the pilot reads the hush at all (the auto-farmer has no habit).
            private bool NineReadsTheHush => _habits.BellShare > 0f;

            // The shadow node (of a pillar other than avoid) the hero walks to soonest among those it reaches before the
            // front: the floor's race (NearestShelter) against his breath's seconds left; -1 for none.
            private int NearestNineShelter(float x, float y, int avoid, out int pillar, bool race = true)
            {
                pillar = -1;
                var map = (OpenMap)Ground;
                OpenMapNav nav = map.Nav;
                nav.TrackHero(x, y);
                OpenMapField field = nav.HeroField;
                float pace = _heroMotion.Speed * _stamina.SpeedFactor;
                if (!(pace > 0f) || _nineNodes == null)
                    return -1;
                float toToll = _nine != null && _nine.IsBreathing ? _nine.ToToll : 0f;
                float front = _choirBell.WaveRunning ? _choirBell.Front : 0f;
                float speed = _bellLevers.WaveSpeed;
                int best = -1;
                float bestWalk = float.PositiveInfinity;
                for (int i = 0; i < _nineNodes.Length; i++)
                {
                    if (_ninePillar[i] == avoid)
                        continue;
                    int cost = field[_nineNodes[i]];
                    if (cost == OpenMapField.Unreached)
                        continue;
                    float walk = cost / (float)OpenMapField.Unit / pace;
                    if (walk >= bestWalk)
                        continue;
                    float available = toToll + Math.Max(0f, _nineRadius[i] - front) / speed;
                    if (race && walk > available)
                        continue;
                    best = _nineNodes[i];
                    pillar = _ninePillar[i];
                    bestWalk = walk;
                }
                return best;
            }
        }
    }
}
