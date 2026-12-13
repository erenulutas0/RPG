using System;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;

namespace Cryptforge.Tests
{
    // docs/72 (E1, 2026-12-13): floors 4 and 5's own enemies in the simulation, behind research levers (off by default), on
    // the placed floors only (FoundryLevers.NewFloorsPlaced, NewFloorsPlacedOf) - the Bell Thrall at the Choir's elite post and
    // the Lens Stalker at the Observatory's, each in the Cinder Bloom's place; the Husher, now and then the Choir's horde's next
    // Grunt; the Void Moth in the Pollen Wraith's place in the Observatory's halls, as the elite post's two small ones and as the
    // gate boss's escort (NewFloorMothEscorts) - and in its horde (FoundryLevers.MothEvery), with the Astronomer's sextant at
    // MothHordeSextantScale: a horde of moths alone eases the standing cohort past docs/72's bar (sections 8.5 and 8.11).
    //
    // Their rules are the pure ones the scene plays (BellThrallRule, HusherRule, VoidMothRule, LensStalkerRule, PackMotion.
    // SetFlying and Place), their clocks stepped where the Bloom's is (StepGloam, GloamService's point of the frame), never on
    // the frame a body walks in, held while a choice is open or the reveal holds - the Husher's in the forge's freeze too. The
    // great bell (StepBell, later in the frame) reads the pillar put out through TollHush.
    //
    // The pilots answer with the new floors' habits (NewFloorHabits: the share answered, the lateness), a mark's reaction
    // after the warning: the ring by the nearer way out it can still make, in or away; the spot by the side step out of any
    // mark; a hushed pillar as Nine's (NineHushOf: careful and standing never choose it, the first-card pilot finds it hollow
    // on arriving, the clumsy one never reads it). Where the ring and the great bell overlap, whichever lands first is
    // answered first. Every pilot walks up to a Lens Stalker (he stands off; nobody else would end the fight). Nothing here runs without a lever: the run is the run it was.
    internal static partial class DescentSimulation
    {
        // Their bodies: the Bloom's walk, pay and maul (docs/72 section 2 and 5); the healths E1's fit on seeds 1-200 (docs/72
        // section 8): the elite fight's P50 the Bloom's on that floor, careful and standing.
        public const float BellThrallHealth = 370f;
        public const float LensStalkerHealth = 360f;

        // The Starved Astronomer's sextant where the horde's small ones are all moths (docs/72 section 8.11): what their wings
        // ease on the floor is given back at its gate. Not where the research sets his scale itself.
        public const float MothHordeSextantScale = 1.5f;

        public static readonly Enemy BellThrall = new Enemy
        {
            Name = "Bell Thrall", Health = BellThrallHealth, Damage = CinderBloom.Damage, Interval = CinderBloom.Interval,
            InitialDelay = CinderBloom.InitialDelay, Gold = CinderBloom.Gold, Experience = CinderBloom.Experience,
            Speed = CinderBloom.Speed, Reach = CinderBloom.Reach
        };

        public static readonly Enemy LensStalker = new Enemy
        {
            Name = "Lens Stalker", Health = LensStalkerHealth, Damage = CinderBloom.Damage, Interval = CinderBloom.Interval,
            InitialDelay = CinderBloom.InitialDelay, Gold = CinderBloom.Gold, Experience = CinderBloom.Experience,
            Speed = CinderBloom.Speed, Reach = CinderBloom.Reach
        };

        public static readonly Enemy VoidMoth = new Enemy
        {
            Name = "Void Moth", Health = VoidMothRule.Health, Damage = VoidMothRule.Damage, Interval = VoidMothRule.AttackSeconds,
            Gold = VoidMothRule.Gold, Experience = VoidMothRule.Experience, Speed = VoidMothRule.Speed, Reach = VoidMothRule.Reach
        };

        public const string HusherName = "Husher";

        // FoundryResult.Killer of the ring and the spot.
        public const string ThrallRingHarm = "bell thrall ring";
        public const string StalkerSpotHarm = "lens stalker spot";

        internal sealed partial class FoundryLevers
        {
            // docs/72's four, each alone or all of them; and the moths as the elite post's small ones and the gate's escort too
            // (read only with the moths; on, as measured).
            public bool NewFloorEnemies;
            public bool NewFloorThrall;
            public bool NewFloorHusher;
            public bool NewFloorMoths;
            public bool NewFloorStalker;
            public bool NewFloorMothEscorts = true;
            // Research only: their numbers (null: the rules'), the elites' healths and the moth's walk (0: the constants').
            public BellThrallLevers ThrallLevers;
            public float ThrallHealth;
            public HusherLevers HusherLevers;
            public LensStalkerLevers StalkerLevers;
            public float StalkerHealth;
            public float MothSpeed;
            // ...the moth's health and reach (0: the rule's), and a moth that walks as the Wraith does: what the wings do on their own.
            public float MothHealth;
            public float MothReach;
            public bool MothWalks;
            // Every n-th small one of the Observatory's horde is a moth, the rest stay Wraiths (1: every one, docs/72 section
            // 4's design and as chosen, section 8.11; 0: none).
            public int MothEvery = 1;
            // The Thrall begins no warning while the great bell swings or its wave runs (docs/72 section 2's fallback).
            public bool ThrallWaitsForTheBell;

            public bool PlaysThrall => NewFloorEnemies || NewFloorThrall;
            public bool PlaysHusher => NewFloorEnemies || NewFloorHusher;
            public bool PlaysMoths => NewFloorEnemies || NewFloorMoths;
            public bool PlaysStalker => NewFloorEnemies || NewFloorStalker;
        }

        private static Enemy Tuned(Enemy body, float health, float speed, float reach = 0f) => new Enemy
        {
            Name = body.Name, Health = health > 0f ? health : body.Health, Damage = body.Damage, Interval = body.Interval,
            InitialDelay = body.InitialDelay, Gold = body.Gold, Experience = body.Experience,
            Speed = speed > 0f ? speed : body.Speed, Reach = reach > 0f ? reach : body.Reach
        };

        // A placed floor's rooms and horde with the enemies the levers ask for (NewFloorsPlacedOf): the Choir's elite the
        // Thrall, the Observatory's the Stalker, and its halls' Wraiths moths (with NewFloorMothEscorts the elite post's and the
        // gate's small ones too, with MothEvery the horde's). Nothing without a lever, or on another floor.
        internal static void NewFloorEnemiesOn(FoundryFloor floor, FoundryLevers levers)
        {
            if (levers == null || floor == null)
                return;
            bool choir = floor.Rule == NewFloor.Choir, observatory = floor.Rule == NewFloor.Observatory;
            Enemy elite = choir && levers.PlaysThrall
                ? levers.ThrallHealth > 0f ? Tuned(BellThrall, levers.ThrallHealth, 0f) : BellThrall
                : observatory && levers.PlaysStalker
                    ? levers.StalkerHealth > 0f ? Tuned(LensStalker, levers.StalkerHealth, 0f) : LensStalker
                    : null;
            Enemy moth = observatory && levers.PlaysMoths
                ? levers.MothHealth > 0f || levers.MothSpeed > 0f || levers.MothReach > 0f
                    ? Tuned(VoidMoth, levers.MothHealth, levers.MothSpeed, levers.MothReach)
                    : VoidMoth
                : null;
            if (elite == null && moth == null)
                return;
            var rooms = new Enemy[floor.Rooms.Length][][];
            for (int r = 0; r < rooms.Length; r++)
            {
                if (floor.Rooms[r] == null)
                    continue;
                rooms[r] = new Enemy[floor.Rooms[r].Length][];
                for (int w = 0; w < rooms[r].Length; w++)
                {
                    Enemy[] wave = (Enemy[])floor.Rooms[r][w].Clone();
                    if (elite != null && floor.Kinds[r] == RoomKind.Elite && wave.Length > 0)
                        wave[0] = elite;
                    if (moth != null && (floor.Kinds[r] == RoomKind.Combat || levers.NewFloorMothEscorts))
                        for (int i = 0; i < wave.Length; i++)
                            if (wave[i] == PollenWraith)
                                wave[i] = moth;
                    rooms[r][w] = wave;
                }
            }
            floor.Rooms = rooms;
            if (moth == null)
                return;
            floor.Moth = moth;
            if (levers.MothEvery != 1)
                return;
            var roles = (Enemy[])floor.HordeRoles.Clone();
            for (int i = 0; i < roles.Length; i++)
                if (roles[i] == PollenWraith)
                    roles[i] = moth;
            floor.HordeRoles = roles;
            if (levers.NewFloorAstronomer && !(levers.AstronomerWeaponScale > 0f))
                floor.GateWeaponScale = MothHordeSextantScale;
        }

        internal sealed partial class FoundryFloor
        {
            // docs/72's moth as this floor plays it (null on every other), for a horde where only every n-th small one is one
            // (FoundryLevers.MothEvery).
            public Enemy Moth;
        }

        internal sealed partial class FoundryResult
        {
            // docs/72 section 6's readings, a floor (0 without the enemy). The Thrall: his warnings and rings; a ring's end for
            // the hero - struck, inside as it started, or free of it; the pilot's answer - in, away, neither (its habit let it
            // pass); the rings that struck within a second of the great bell; his maul's landings.
            public int ThrallWarnings;
            public int ThrallRings;
            public int ThrallStruck;
            public int ThrallInside;
            public int ThrallWentIn;
            public int ThrallWentOut;
            public int ThrallIgnored;
            public int ThrallWithTheBell;
            public int ThrallMauls;
            public float ThrallRingTaken;
            // The Stalker: his spots, those that struck, the pilot's ignored; his leap - taken, spent on no ground, its landing's
            // level over the hero's - and his kicks.
            public int StalkerSpots;
            public int StalkerStruck;
            public int StalkerIgnored;
            public int StalkerLeaps;
            public int StalkerLeapsSpent;
            public int StalkerLeapsUp;
            public int StalkerKicks;
            public float StalkerSpotTaken;
            // The Husher: walked in, his hushes, the seconds a pillar was out; how each ended - fell (hushing or not), left by
            // the leash, or stood as the horde was released; the great bell's tolls that skipped a pillar, the hero struck in
            // its hollow shadow, and the first-card pilot's hollow shadows found.
            public int Hushers;
            public int HusherHushes;
            public float HushSeconds;
            public int HusherFell;
            public int HusherFellHushing;
            public int HusherLeft;
            public int HusherWalkedOn;
            public int HushedTolls;
            public int BellStruckHushed;
            public int BellHollowFound;
            // Read on every new floor, with or without the levers: the health the hero lost to the small ones in the Wraith's
            // place (Wraiths or moths, escorts included), to the Grunts and the Hushers of the horde.
            public float TakenFromSmall;
            public int SmallKills;
            public float TakenFromGrunts;
        }

        private sealed partial class Foe
        {
            // docs/72's clocks: null until the body's first step - and for every other enemy.
            public BellThrallClock Thrall;
            public HusherClock Husher;
            public LensStalkerClock Stalker;
        }

        private sealed partial class FoundryRun
        {
            // The Husher who stands (null for none), when the last one was gone on the floor's clock (NaN for none yet); the
            // toll's pillar on the Choir (null off it, or without his lever); the hero's harm named for the ring or the spot.
            private Foe _husher;
            private float _husherGoneAt = float.NaN;
            // The horde's small ones spawned on the floor (FoundryLevers.MothEvery).
            private int _smallSpawned;
            private TollHush _tollHush;
            private string _newFloorHarm;
            // When the great bell and the ring last struck the hero, for the reading of both within a second.
            private float _bellStruckAt = float.NegativeInfinity;
            private float _ringStruckAt = float.NegativeInfinity;
            // The pilot: the ring (its clock's warning) it last decided on, whether it answers it, since when it is warned, the
            // way it took (0 none yet, 1 in, 2 away); the spot likewise; the hollow shadow found this toll.
            private BellThrallClock _ringOf;
            private int _ringDecided;
            private bool _ringAnswers;
            private float _ringWarnedAt;
            private int _ringWay;
            private float _ringAimX, _ringAimY;
            private LensStalkerClock _spotOf;
            private int _spotDecided;
            private bool _spotAnswers;
            private float _spotSince;
            private float _spotAimX, _spotAimY;
            private bool _bellFoundHollow;

            private static bool IsThrall(Foe foe) => foe.Definition.Name == BellThrall.Name;
            private static bool IsStalker(Foe foe) => foe.Definition.Name == LensStalker.Name;
            private static bool IsMoth(Enemy kind) => kind.Name == VoidMoth.Name;

            // BeginNewFloor's hook: a floor's enemies start clean.
            private void BeginNewFloorEnemies()
            {
                _husher = null;
                _husherGoneAt = float.NaN;
                _smallSpawned = 0;
                _tollHush = _newFloor == NewFloor.Choir && _floor.FloorNumber >= PlacedChoirFloor && _levers.PlaysHusher
                    ? new TollHush()
                    : null;
                _ringOf = null;
                _spotOf = null;
                _bellFoundHollow = false;
                _bellStruckAt = _ringStruckAt = float.NegativeInfinity;
            }

            // ---- The spawns -------------------------------------------------------------------------------------------

            // SpawnHordeFoe's hook: the horde's next Grunt as the Husher when he is due (HusherRule.IsDue on the floor's clock,
            // the gate as the boss has walked out of it), its small one a moth by FoundryLevers.MothEvery; the role's own body
            // otherwise.
            private Enemy HordeBody(Enemy definition)
            {
                if (_floor.Moth != null && definition == PollenWraith)
                    return _levers.MothEvery > 0 && _smallSpawned++ % _levers.MothEvery == 0 ? _floor.Moth : definition;
                if (_tollHush == null || definition != Grunt)
                    return definition;
                NoteHusherGone();
                HusherLevers levers = _levers.HusherLevers ?? DefaultHusher;
                if (!HusherRule.IsDue(_ruleClock, _husher != null, _gateBossWave || _gateExitOpen, _husherGoneAt, levers.FirstSeconds,
                        levers.NextSeconds))
                    return definition;
                return new Enemy
                {
                    Name = HusherName, Health = HusherRule.Scaled(Grunt.Health, levers.HealthScale),
                    Damage = HusherRule.Scaled(Grunt.Damage, levers.DamageScale), Interval = Grunt.Interval,
                    InitialDelay = Grunt.InitialDelay, Gold = Grunt.Gold, Experience = Grunt.Experience, Speed = Grunt.Speed,
                    Reach = Grunt.Reach
                };
            }

            private static readonly HusherLevers DefaultHusher = new HusherLevers();

            // Every spawn's hook once the body has its place in its pack: a moth flies, the Husher is the floor's one.
            private void NewFloorSpawned(Foe foe)
            {
                if (IsMoth(foe.Definition) && !_levers.MothWalks)
                    foe.Motion.SetFlying(foe.Slot, true);
                if (_tollHush == null || foe.Definition.Name != HusherName)
                    return;
                _husher = foe;
                _result.Hushers++;
                if (_trace != null)
                    Emit($"husher_spawned x={N(foe.X)} y={N(foe.Y)} clock={N(_ruleClock)}");
            }

            // The Husher fell, was leashed away or left with the horde: his pillar is back, the next one's wait begins.
            private void NoteHusherGone()
            {
                if (_husher == null || (!_husher.Released && _husher.IsAlive))
                    return;
                if (!_husher.IsAlive)
                {
                    _result.HusherFell++;
                    if (_husher.Husher != null && _husher.Husher.IsStopped)
                        _result.HusherFellHushing++;
                }
                else
                    _result.HusherLeft++;
                if (_trace != null)
                    Emit($"husher_gone alive={_husher.IsAlive} clock={N(_ruleClock)}");
                _husher = null;
                _husherGoneAt = _ruleClock;
            }

            // The pillar he has out now, -1 for none (nothing once he has fallen or gone).
            private int HushedNow => _husher != null && !_husher.Released && _husher.IsAlive && _husher.Husher != null
                ? _husher.Husher.HushedPillar
                : -1;

            // ---- The clocks (StepGloam, after the Blooms) ---------------------------------------------------------------

            private void StepNewFloorEnemies()
            {
                if (!NewFloorOn || _run.HasEnded || _choices.IsOpen || _revealHold || !_heroHealth.IsAlive)
                    return;
                NoteHusherGone();
                if (_eliteWave && _wave.Count > 0)
                {
                    Foe leader = _wave[0];
                    if (IsValid(leader) && leader.SpawnFrame != _frame)
                    {
                        if (IsThrall(leader))
                            StepThrall(leader);
                        else if (IsStalker(leader))
                            StepStalker(leader);
                    }
                }
                if (_husher != null && _husher.SpawnFrame != _frame && !_nonCombat && _choirBell != null)
                    StepHusher(_husher);
            }

            private void StepThrall(Foe foe)
            {
                foe.Thrall ??= new BellThrallClock(_levers.ThrallLevers);
                BellThrallClock clock = foe.Thrall;
                bool heldBack = _levers.ThrallWaitsForTheBell && _choirBell != null && (_choirBell.IsWarning || _choirBell.WaveRunning);
                float away = ArenaFloor.FloorDistanceSquared(HeroX, HeroY, foe.X, foe.Y);
                BellThrallClock.Step step = clock.Advance(Step, away, heldBack);
                foe.Motion.SetSpeed(foe.Slot, clock.Speed(foe.Definition.Speed));
                switch (step)
                {
                    case BellThrallClock.Step.Warned:
                        _result.ThrallWarnings++;
                        _ringWarnedAt = _seconds;
                        break;
                    case BellThrallClock.Step.Rang:
                        _result.ThrallRings++;
                        if (clock.WasInside)
                            _result.ThrallInside++;
                        break;
                    case BellThrallClock.Step.Struck:
                    {
                        _result.ThrallStruck++;
                        _ringStruckAt = _seconds;
                        if (_seconds - _bellStruckAt <= 1f)
                            _result.ThrallWithTheBell++;
                        float before = _heroHealth.Current;
                        _newFloorHarm = ThrallRingHarm;
                        _harmIsSlam = false;
                        _hero.ApplyDamage(new DamageContext(BellThrallRule.HeroDamage(_heroHealth.Maximum, clock.Levers.HeroShare), foe));
                        _newFloorHarm = null;
                        _result.ThrallRingTaken += before - _heroHealth.Current;
                        break;
                    }
                }
                if (_trace != null && step != BellThrallClock.Step.None)
                    Emit($"thrall_{step} d={N((float)Math.Sqrt(away))} x={N(HeroX)} y={N(HeroY)} way={_ringWay} answers={_ringAnswers} hp={N(_heroHealth.Current)}");
            }

            private void StepStalker(Foe foe)
            {
                foe.Stalker ??= new LensStalkerClock(_levers.StalkerLevers);
                LensStalkerClock clock = foe.Stalker;
                LensStalkerClock.Step step = clock.Advance(Step, foe.X, foe.Y, HeroX, HeroY, Ground as OpenMap);
                foe.Motion.SetSpeed(foe.Slot, clock.Speed(foe.Definition.Speed));
                if (clock.Leap == LensStalkerLeap.Air)
                {
                    foe.Motion.SetFlying(foe.Slot, true);
                    foe.Motion.Place(foe.Slot, clock.AirX, clock.AirY);
                }
                switch (step)
                {
                    case LensStalkerClock.Step.Focused:
                        _result.StalkerSpots++;
                        _spotSince = _seconds;
                        break;
                    case LensStalkerClock.Step.Struck:
                    {
                        _result.StalkerStruck++;
                        float before = _heroHealth.Current;
                        _newFloorHarm = StalkerSpotHarm;
                        _harmIsSlam = false;
                        _hero.ApplyDamage(new DamageContext(LensStalkerRule.SpotDamage(_heroHealth.Maximum, clock.Levers.SpotShare), foe));
                        _newFloorHarm = null;
                        _result.StalkerSpotTaken += before - _heroHealth.Current;
                        break;
                    }
                    case LensStalkerClock.Step.Crouched:
                        _result.StalkerLeaps++;
                        if (Ground is OpenMap map && map.Level(clock.ToX, clock.ToY) > map.Level(HeroX, HeroY))
                            _result.StalkerLeapsUp++;
                        break;
                    case LensStalkerClock.Step.LeapSpent:
                        _result.StalkerLeapsSpent++;
                        break;
                    case LensStalkerClock.Step.Landed:
                        foe.Motion.SetFlying(foe.Slot, false);
                        foe.Motion.Place(foe.Slot, clock.ToX, clock.ToY);
                        break;
                }
                if (_trace != null && step != LensStalkerClock.Step.None)
                    Emit($"stalker_{step} x={N(foe.X)} y={N(foe.Y)} hero_x={N(HeroX)} hero_y={N(HeroY)} hp={N(_heroHealth.Current)}");
            }

            private void StepHusher(Foe foe)
            {
                foe.Husher ??= new HusherClock(_levers.HusherLevers);
                HusherClock.Step step = foe.Husher.Advance(Step, _choirBell.Hall, foe.X, foe.Y, HeroX, HeroY, _choirBell.Conducted);
                foe.Motion.SetSpeed(foe.Slot, foe.Husher.Speed(foe.Definition.Speed));
                if (step == HusherClock.Step.Hushed)
                    _result.HusherHushes++;
                else if (step == HusherClock.Step.Left)
                    _result.HusherWalkedOn++;
                if (foe.Husher.IsHushing)
                    _result.HushSeconds += Step;
                if (_trace != null && step != HusherClock.Step.None)
                    Emit($"husher_{step} pillar={foe.Husher.Pillar} x={N(foe.X)} y={N(foe.Y)} clock={N(_ruleClock)}");
            }

            // EnemyAttack's hook: the ring, the focus, the leap and the hush hold their weapons (neither ticks nor strikes).
            private static bool NewFloorHolds(Foe foe) =>
                (foe.Thrall != null && foe.Thrall.HoldsWeapon) || (foe.Stalker != null && foe.Stalker.HoldsWeapon) ||
                (foe.Husher != null && foe.Husher.HoldsWeapon);

            // ...and its landings, for the report.
            private void NewFloorStruck(Foe foe)
            {
                if (foe.Thrall != null)
                    _result.ThrallMauls++;
                else if (foe.Stalker != null)
                    _result.StalkerKicks++;
            }

            // HeroDamaged's hook: what the small ones and the Grunts took on a new floor, for the report.
            private void NewFloorTaken(DamageContext context, float taken)
            {
                if (_newFloor == NewFloor.None || !(context.Source is Foe foe))
                    return;
                if (foe.Definition == PollenWraith || IsMoth(foe.Definition))
                    _result.TakenFromSmall += taken;
                else if (foe.Definition == Grunt || foe.Definition.Name == HusherName)
                    _result.TakenFromGrunts += taken;
            }

            // FoeDied's hook: the small ones felled.
            private void NewFloorFell(Foe foe)
            {
                if (_newFloor != NewFloor.None && (foe.Definition == PollenWraith || IsMoth(foe.Definition)))
                    _result.SmallKills++;
            }

            // ---- The great bell (StepBell) ------------------------------------------------------------------------------

            // Right after BellClock.Step: the pillar this toll skips.
            private void ReadHush(bool tolled)
            {
                if (_tollHush == null)
                    return;
                _tollHush.Read(_choirBell, HushedNow);
                if (tolled && _tollHush.Pillar >= 0)
                    _result.HushedTolls++;
            }

            // The pillar that gives no shelter from the toll swinging or running, -1 for none (and always without the lever).
            private int HushedPillar => _tollHush != null && !_choirBell.Conducted ? _tollHush.Pillar : -1;

            // The bell struck the hero: whether in the hollow shadow, and whether within a second of a ring.
            private void BellStruckWithTheHush()
            {
                _bellStruckAt = _seconds;
                if (_seconds - _ringStruckAt <= 1f)
                    _result.ThrallWithTheBell++;
                if (HushedPillar >= 0 && BellRule.ShelteringPillar(_choirBell.Hall, HeroX, HeroY) >= 0)
                    _result.BellStruckHushed++;
            }

            // BellShelterGoal's read of the hush (NineHushOf's habits): the pillar whose shadow the pilot does not count on.
            private int BellAvoids(float x, float y)
            {
                int hushed = HushedPillar;
                if (hushed < 0)
                    return -1;
                switch (NineHushOf(_levers.Cohort))
                {
                    case NineHushRead.Ahead:
                        return hushed;
                    case NineHushRead.OnArrival:
                        if (!_bellFoundHollow && BellRule.ShelteringPillar(_choirBell.Hall, x, y) >= 0 &&
                            BellRule.ShelteringPillar(_choirBell.Hall, x, y, hushed) < 0)
                        {
                            _bellFoundHollow = true;
                            _result.BellHollowFound++;
                        }
                        return _bellFoundHollow ? hushed : -1;
                    default:
                        return -1;
                }
            }

            // Whether a shelter node lies in the shadow of the pillar avoid alone.
            private bool Hollow(float x, float y, int avoid) =>
                avoid >= 0 && _choirBell.Hall.Contains(x, y) && BellRule.ShelteringPillar(_choirBell.Hall, x, y, avoid) < 0;

            // ---- The pilots ---------------------------------------------------------------------------------------------

            private Foe EliteLeader => _eliteWave && _wave.Count > 0 && IsValid(_wave[0]) ? _wave[0] : null;

            // Whether a ring or a spot is on (StepInGoal holds back as from any mark): nothing without the elites.
            private bool EliteMarks()
            {
                Foe leader = EliteLeader;
                return leader != null && ((leader.Thrall != null && leader.Thrall.IsRooted && !leader.Thrall.RingSpent && _ringAnswers) ||
                                          (leader.Stalker != null && leader.Stalker.IsFocusing && _spotAnswers));
            }

            // Out of the Thrall's ring or the Stalker's spot, where the pilot leaves any mark (PilotGoal); false without them.
            private bool NewFloorEnemyGoal(AutopilotCohort cohort, float x, float y, out float gx, out float gy, out float stop)
            {
                gx = x;
                gy = y;
                stop = 0f;
                Foe leader = EliteLeader;
                if (leader == null || !(_habits.BellShare > 0f))
                    return false;
                if (leader.Thrall != null)
                    return RingGoal(cohort, leader, x, y, ref gx, ref gy, ref stop);
                return leader.Stalker != null && SpotGoal(cohort, leader, x, y, ref gx, ref gy);
            }

            // How far inside the inner circle the pilot stands, and how far past the outer one it walks.
            private const float RingInside = .6f;
            private const float RingOutside = .5f;

            private bool RingGoal(AutopilotCohort cohort, Foe foe, float x, float y, ref float gx, ref float gy, ref float stop)
            {
                BellThrallClock clock = foe.Thrall;
                if (!clock.IsRooted)
                    return false;
                if (!ReferenceEquals(_ringOf, clock) || _ringDecided != clock.Rings)
                {
                    _ringOf = clock;
                    _ringDecided = clock.Rings;
                    _ringWay = 0;
                    _ringAnswers = TakesOnNewFloor(_habits.BellShare);
                    if (!_ringAnswers)
                        _result.ThrallIgnored++;
                    _ringAimX = _ringAimY = 0f;
                    if (_ringAnswers && _realism != null && _realism.AimError > 0f)
                        _dice.Disc(_realism.AimError, out _ringAimX, out _ringAimY);
                }
                if (!_ringAnswers || (clock.IsRinging && clock.RingSpent))
                    return false;
                float reaction = (_realism != null ? _realism.MarkReaction : 0f) + _habits.BellDelay;
                if (reaction > 0f && !Perceived(_ringWarnedAt, reaction))
                    return false;
                float inner = clock.Levers.InnerRadius, outer = clock.Levers.OuterRadius;
                float d = (float)Math.Sqrt(ArenaFloor.FloorDistanceSquared(x, y, foe.X, foe.Y));
                if (d > outer + .1f || BellComesFirst(clock, d, x, y))
                    return false;
                float pace = _heroMotion.Speed * _stamina.SpeedFactor;
                float stand = inner - RingInside;
                float inX = d > 1e-4f ? foe.X + (x - foe.X) / d * stand : foe.X + stand;
                float inY = d > 1e-4f ? foe.Y + (y - foe.Y) / d * stand : foe.Y;
                if (_ringWay == 0)
                {
                    bool canIn = clock.IsWarning && Math.Max(0f, d - inner + .1f) <= clock.ToRing * pace &&
                                 (d <= stand || Ground.Segment(x, y, inX, inY, HeroMotion.EdgeMargin));
                    float left = clock.IsWarning ? clock.ToRing + clock.Levers.RingSeconds
                        : clock.Levers.RingSeconds * (1f - clock.RingProgress);
                    bool canOut = outer + .1f - d <= left * pace &&
                                  cohort.EscapeMark(Ground, x, y, foe.X, foe.Y, outer + RingOutside, foe.X, foe.Y, false, out _, out _);
                    bool nearerIn = d - inner <= outer - d;
                    _ringWay = canIn && (nearerIn || !canOut) ? 1 : canOut ? 2 : nearerIn ? 1 : 2;
                    if (_ringWay == 1)
                        _result.ThrallWentIn++;
                    else
                        _result.ThrallWentOut++;
                }
                if (_ringWay == 1)
                {
                    if (d <= stand)
                        return true;
                    gx = inX;
                    gy = inY;
                    // A misplaced step, kept to the size of the circle it aims at.
                    Aim(ref gx, ref gy, _ringAimX * .5f, _ringAimY * .5f);
                    stop = .1f;
                    return true;
                }
                if (!cohort.EscapeMark(Ground, x, y, foe.X, foe.Y, outer + RingOutside, foe.X, foe.Y, false, out gx, out gy))
                    return false;
                Aim(ref gx, ref gy, _ringAimX, _ringAimY);
                return true;
            }

            // Whether the great bell's front would strike the hero where it stands before the ring does: then its shelter
            // comes first.
            private bool BellComesFirst(BellThrallClock clock, float d, float x, float y)
            {
                if (_choirBell == null || _choirBell.Conducted)
                    return false;
                bool warning = _choirBell.IsWarning;
                if (!warning && !(_choirBell.WaveRunning && _heroToll != _choirBell.Tolls))
                    return false;
                BellHall hall = _choirBell.Hall;
                if (!hall.Contains(x, y) || BellRule.ShelteringPillar(hall, x, y, HushedPillar) >= 0)
                    return false;
                float out_ = (float)Math.Sqrt(ArenaFloor.FloorDistanceSquared(x, y, hall.CentreX, hall.CentreY));
                float bell = (warning ? _choirBell.ToToll : 0f) +
                             Math.Max(0f, out_ - Math.Max(0f, _choirBell.Front)) / _bellLevers.WaveSpeed;
                float speed = (clock.Levers.OuterRadius - clock.Levers.InnerRadius) / clock.Levers.RingSeconds;
                float ring = clock.IsWarning
                    ? clock.ToRing + Math.Max(0f, d - clock.Levers.InnerRadius) / speed
                    : Math.Max(0f, d - clock.Front) / speed;
                return bell < ring;
            }

            private bool SpotGoal(AutopilotCohort cohort, Foe foe, float x, float y, ref float gx, ref float gy)
            {
                LensStalkerClock clock = foe.Stalker;
                if (!clock.IsFocusing)
                    return false;
                if (!ReferenceEquals(_spotOf, clock) || _spotDecided != clock.Spots)
                {
                    _spotOf = clock;
                    _spotDecided = clock.Spots;
                    _spotAnswers = TakesOnNewFloor(_habits.BellShare);
                    if (!_spotAnswers)
                        _result.StalkerIgnored++;
                    _spotAimX = _spotAimY = 0f;
                    if (_spotAnswers && _realism != null && _realism.AimError > 0f)
                        _dice.Disc(_realism.AimError, out _spotAimX, out _spotAimY);
                }
                float reaction = (_realism != null ? _realism.MarkReaction : 0f) + _habits.BellDelay;
                if (!_spotAnswers || (reaction > 0f && !Perceived(_spotSince, reaction)))
                    return false;
                // EscapeHazard's step out of a mark: within its radius and .6, to a unit past its edge.
                float radius = clock.Levers.SpotRadius, reach = radius + .6f;
                if (ArenaFloor.FloorDistanceSquared(x, y, clock.SpotX, clock.SpotY) >= reach * reach ||
                    !cohort.EscapeMark(Ground, x, y, clock.SpotX, clock.SpotY, radius + 1f, foe.X, foe.Y, false, out gx, out gy))
                    return false;
                Aim(ref gx, ref gy, _spotAimX, _spotAimY);
                return true;
            }

            // To the Stalker, who stands off: until the loadout's best weapon on him reaches, and up to StalkerClose of him, for
            // every weapon takes the nearest enemy and the horde walks between. Every cohort's, after the kite.
            private const float StalkerClose = 2f;

            private bool StalkerReachGoal(float x, float y, out float gx, out float gy, out float stop)
            {
                gx = x;
                gy = y;
                stop = 0f;
                Foe leader = EliteLeader;
                if (leader == null || leader.Stalker == null)
                    return false;
                stop = Math.Min(StalkerClose, Math.Max(1f, FootworkRule.BestSingleTargetReach(_loadout, false, true) - .4f));
                gx = leader.X;
                gy = leader.Y;
                return true;
            }
        }
    }
}
