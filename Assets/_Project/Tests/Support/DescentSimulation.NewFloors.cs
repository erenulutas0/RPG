using System;
using System.Collections.Generic;
using Cryptforge.Art;
using Cryptforge.Combat;
using Cryptforge.Core;
using Cryptforge.Progression;

namespace Cryptforge.Tests
{
    // docs/66 step M2: the two new floors in the foundry simulation - floor 1 of the foundry played on the Choir of Gears
    // (ChoirOfGearsLayout) or the Ashen Observatory (AshenObservatoryLayout) with its rule, behind a research lever
    // (FoundryLevers.NewFloor, off by default, as development/new-floor.txt is in the scene, M1). Floor 1 plays M0's way
    // (docs/66 section 5): its rooms at the layout's sites (FoundryFloor.Layout, OpenMapSites) - the first hall at E, the
    // halls round D1..D4, the Forge at F, the Warden out of G and the gate left from G's landing - on floor 1's shipped
    // rooms, horde, gate hold and Warden; floors 2 and later are the shipped court's, as ever. Nothing here runs without the
    // lever, so every shipped number stays what it was.
    //
    // The rule, wired into the frame where the court's pit runs (after the altars), through the rules' one non-inlined
    // bodies, as the scene's services will call them:
    // - the Choir's bell (BellRule): a BellClock on the floor's clock (below) from the floor's first frame; each frame the
    //   wave runs, the hero and every enemy read the front once a toll (BellClock.Strikes, BellRule.Reach): struck in the open
    //   hall, safe in a pillar's shadow or outside the hall (the chapels, the gate's alcove, the entry passage); the struck
    //   pay BellRule.Pay of their maximum - the hero HeroShare, an enemy EnemyShare, the gate boss BossShare. An enemy the
    //   bell first sees mid-wave starts with that toll read (BellClock's rule).
    // - the Observatory's ash tide (AshTideRule): AshTide on the floor's clock and the floor's length - the gate's opening,
    //   FoundryLevers.GateNotBeforeSeconds (floor 1's 3:30), so the last minute is the gate's last minute - passed in; the
    //   hero's exposure (AshExposure) pays AshTide.HeroTickDamage a tick, its walk is AshTide.HeroPace in the ash, and the
    //   horde's ring skips a spot in the ash (the mouths are all dry). Enemies walk it unhurt and unslowed (AshTideRule's
    //   EnemyPaceShare 1 and EnemyDrainPerSecond 0; other values are refused here, not built).
    // The floor's clock: the floor's active seconds with nothing held - it stops while a choice is open and while the boss's
    // reveal holds the fight, as the pit's clock does - from the floor's first frame (the lead's call: the bell's clock from
    // the floor's start).
    //
    // The pilots react as players would (NewFloorHabits, a habit a cohort): on the Choir, when the bell swings, the
    // careful and standing pilots head for the nearest shelter they can reach before the front - a pillar's shadow, or out
    // of the hall by a door - and stand in a shadow until the front has passed them; the first-card pilot usually does (3
    // tolls in 4), the clumsy pilot late and half the time, the auto-farmer never. On the Observatory, the pilot leaves the
    // ash for dry ground, and leaves the basin as a tide swells and rises; the clumsy pilot only once it has stood in the
    // ash a while, the auto-farmer never. A realistic pilot (PilotRealism) answers a reaction after the swing or the ash,
    // and not while it looks away. The draws are on dice of their own (NewFloorPurpose), so nothing else a run draws moves.
    //
    // The horde's leash on these maps (docs/65 3.4, OpenMapNav.StepLeash, the open phase's one body): a horde enemy past
    // OpenMapNav.LeashUnits of walk from the hero for OpenMapNav.LeashSeconds retires and the director fills its place
    // round the hero (FoundryLevers.NewFloorLeash, on with the floor). The room chest stands at ChestRule.SpotFor's ring as on
    // the court (M1 adds a chest spot to the sites): on the Choir that ring lies on the bell's dais, out of reach - a known
    // difference until M1's spot lands.
    internal static partial class DescentSimulation
    {
        // FoundryResult.Killer of a blow by the floor's rule (the hero's lost health is FoundryResult.TakenFromHazards).
        public const string BellHarm = "bell";
        public const string AshHarm = "ash";
        // The pilots' habit dice on the new floors, a purpose of their own (the open map's are 4163 and 4164).
        public const int NewFloorPurpose = 4165;

        // Which new floor floor 1 plays (FoundryLevers.NewFloor).
        internal enum NewFloor
        {
            None = 0,
            Choir = 1,
            Observatory = 2
        }

        // A cohort's habits on the new floors (docs/66 M2's brief): the share of the bell's tolls it answers and how late
        // (seconds on top of a realistic pilot's reaction); whether it leaves the ash, whether it leaves the basin as a tide
        // swells, and how long it stands in the ash before it leaves.
        internal readonly struct NewFloorHabits
        {
            public readonly float BellShare;
            public readonly float BellDelay;
            public readonly bool LeavesAsh;
            public readonly bool AvoidsRise;
            public readonly float AshDelay;

            public NewFloorHabits(float bellShare, float bellDelay, bool leavesAsh, bool avoidsRise, float ashDelay)
            {
                BellShare = bellShare;
                BellDelay = bellDelay;
                LeavesAsh = leavesAsh;
                AvoidsRise = avoidsRise;
                AshDelay = ashDelay;
            }

            // The clumsy pilot: half the tolls, half a second late; it walks out of the ash a second after it stood in it
            // and never reads a swell.
            public const float ClumsyBellShare = .5f;
            public const float ClumsyBellDelay = .5f;
            public const float ClumsyAshDelay = 1f;
            // The first-card pilot: three tolls in four.
            public const float FirstCardBellShare = .75f;

            public static NewFloorHabits Of(AutopilotCohort cohort)
            {
                // The auto-farmer has no dodge (no shelter, no escape): it never answers the bell or the ash.
                if (cohort == null || !cohort.Shelters)
                    return new NewFloorHabits(0f, 0f, false, false, 0f);
                switch (cohort.Name)
                {
                    case "first-card":
                        return new NewFloorHabits(FirstCardBellShare, 0f, true, true, 0f);
                    case "clumsy":
                        return new NewFloorHabits(ClumsyBellShare, ClumsyBellDelay, true, false, ClumsyAshDelay);
                    default:
                        // careful and standing, and any cohort with the careful pilot's dodge.
                        return new NewFloorHabits(1f, 0f, true, true, 0f);
                }
            }
        }

        internal sealed partial class FoundryLevers
        {
            // docs/66 M2: floor 1 on a new floor's map with its rule. Off by default; NewFloorLevers sets the rest.
            public NewFloor NewFloor;
            // The rules' numbers (null: BellRule's and AshTideRule's defaults, the scene's): the research's lever sets.
            public BellLevers NewFloorBell;
            public AshTideLevers NewFloorAsh;
            // The horde's leash on the new floor's map (docs/65 3.4); on with the floor.
            public bool NewFloorLeash = true;
            // Research only: the floor's rule played (on with the floor); off, the map and its sites alone - no bell, no ash -
            // to read what the map does apart from its rule.
            public bool NewFloorRule = true;
        }

        // The shipped levers with floor 1 on a new floor: the floor's map and sites and its rule at these numbers (null: the
        // rule's defaults). Floors 2-3 read their own assets' knobs as always (LaterFloorLevers).
        internal static FoundryLevers NewFloorLevers(FoundryLevers shipped, NewFloor floor, string name = null,
            BellLevers bell = null, AshTideLevers ash = null)
        {
            if (floor == NewFloor.None)
                throw new ArgumentException("A new floor names its map.", nameof(floor));
            FoundryLevers levers = (shipped ?? new FoundryLevers()).Copy(name ?? KeyOf(floor));
            levers.NewFloor = floor;
            levers.NewFloorBell = (bell ?? new BellLevers()).Copy();
            levers.NewFloorBell.Check();
            levers.NewFloorAsh = (ash ?? new AshTideLevers()).Copy();
            levers.NewFloorAsh.Check();
            return levers;
        }

        internal static string KeyOf(NewFloor floor) =>
            floor == NewFloor.Choir ? ChoirOfGearsLayout.Key : floor == NewFloor.Observatory ? "observatory" : "court";

        // The layout a new floor plays (FoundryFloor.Layout).
        internal static OpenMapLayout LayoutOf(NewFloor floor) =>
            floor == NewFloor.Choir ? ChoirOfGearsLayout.Layout
            : floor == NewFloor.Observatory ? AshenObservatoryLayout.Layout
            : null;

        // Floor 1 as the run's levers name its map: the shipped floor itself without the lever (the same object), else a
        // copy on the new floor's layout - its rooms, horde, gate and Warden floor 1's, its next floor the shipped floor 2.
        internal static FoundryFloor NewFloorOf(FoundryFloor floor, FoundryLevers levers)
        {
            if (levers == null || levers.NewFloor == NewFloor.None || floor == null || floor.FloorNumber != 1 ||
                floor.Layout != null)
                return floor;
            FoundryFloor shaped = floor.Reshaped(floor.Rooms, floor.Kinds);
            shaped.Layout = LayoutOf(levers.NewFloor);
            shaped.Rule = levers.NewFloor;
            // docs/71 N1: Choirmaster Nine at its gate where the levers ask for him (DescentSimulation.Nine.cs).
            NineAtFloorOne(shaped, levers);
            // docs/71 A1: the Starved Astronomer at its gate where the levers ask for him (DescentSimulation.Astronomer.cs).
            AstronomerAtFloorOne(shaped, levers);
            return shaped;
        }

        internal sealed partial class FoundryResult
        {
            // docs/66 M2's readings (null, 0 or -1 off the new floors). The floor played ("choir", "observatory").
            public string NewFloorKey;
            // The bell: the tolls rung while the hero lived; the hero's readings of the fronts - struck, in a pillar's
            // shadow, outside the hall; the health the bell took from it; the tolls the pilot answered (it headed for a
            // shelter), found no shelter it could reach before the front, or let pass by its habit's dice; the enemies the
            // bell struck and felled, and its strikes on the gate boss.
            public int BellTolls;
            // docs/80 d1: the floor's rule clock and horde clock at its first toll (-1 without one).
            public float FirstTollRuleSeconds = -1f;
            public float FirstTollHordeSeconds = -1f;
            // docs/80 h1: the most the rule's clock has stood behind the horde's on the floor, in seconds.
            public float RuleClockBehind;
            public int BellStruck;
            public int BellSheltered;
            public int BellOutside;
            public float BellTaken;
            public int BellAnswered;
            public int BellUnreachable;
            public int BellIgnored;
            public int BellEnemiesStruck;
            public int BellKills;
            public int BellBossStruck;
            // The ash: the tides that set out while the hero lived (the last minute's among them); the seconds the hero
            // stood in the ash, the drain's ticks and the health they took; the seconds the pilot spent leaving it.
            public int AshTides;
            public int AshBandTides;
            public float AshSeconds;
            public int AshTicks;
            public float AshTaken;
            public float AshLeaveSeconds;
        }

        private sealed partial class Foe
        {
            // The bell's toll whose front last read this enemy (BellClock.Strikes), and whether the bell has seen it yet - it
            // starts with the toll on the floor then.
            public int BellToll;
            public bool BellSeen;
        }

        private sealed partial class FoundryRun
        {
            private NewFloor _newFloor;
            private NewFloorHabits _habits;
            private RunRandom _newFloorDice;
            // The floor's clock (above) and, on the Choir, the bell and the hero's toll memory; the shelter nodes - the
            // lattice's nodes deep in a pillar's shadow or out of the hall - and their distances from the bell; the toll the
            // pilot last decided on, whether it answers it, when its warning began, and the node it walks to.
            private float _ruleClock;
            // The horde's clock as the rule last read it (docs/80 h1).
            private float _ruleHordeClock;
            private BellClock _choirBell;
            private BellLevers _bellLevers;
            private int _heroToll;
            private int[] _shelterNodes;
            private float[] _shelterRadius;
            private int _bellDecidedFor = -1;
            private bool _bellAnswers;
            private int _bellWarnedFor = -1;
            private float _bellWarnAt;
            private int _bellTarget = -1;
            // On the Observatory: the tide, the floor's length its last minute counts back from, the hero's exposure, when
            // the hero last stepped into the ash (NaN while dry) and the last tide counted.
            private AshTide _ash;
            private float _ashLength;
            private AshExposure _ashExposure;
            private float _ashWarning;
            private float _ashSince = float.NaN;
            private int _ashTideCounted = -1;

            // The new floor's rule and pilot on a floor that plays one, once its map is in play: M2's floor 1
            // (FoundryLevers.NewFloor), B0's floors 4 and 5 (FoundryFloor.Rule, DescentSimulation.NewFloorsPlaced.cs). Called
            // as the run's first floor begins and after each Descend; a floor that plays no new floor's rule returns at once,
            // so nothing changes without a lever - on the court, or on M2's floors below its floor 1.
            private void BeginNewFloor()
            {
                NewFloor rule = RuleOf(_floor);
                if (rule == NewFloor.None || !(Ground is OpenMap map))
                    return;
                // A new floor after another starts clean: its own clock, rule and pilot memory (at their first values on
                // the run's first floor).
                _choirBell = null;
                _bellLevers = null;
                _heroToll = 0;
                _shelterNodes = null;
                _shelterRadius = null;
                _bellDecidedFor = -1;
                _bellAnswers = false;
                _bellWarnedFor = -1;
                _bellWarnAt = 0f;
                _bellTarget = -1;
                _ash = null;
                _ashLength = 0f;
                _ashExposure = null;
                _ashWarning = 0f;
                _ashSince = float.NaN;
                _ashTideCounted = -1;
                // docs/71 N1: no Nine on a floor yet (DescentSimulation.Nine.cs).
                _nineTollFrom = -1;
                _nineTollTo = int.MaxValue;
                _nineWaveHush = -1;
                _nineWaveLive = false;
                // docs/71 A1: no called tide on a floor yet (DescentSimulation.Astronomer.cs).
                _called = null;
                _newFloor = rule;
                // docs/72: no Husher, no ring and no spot on a floor yet (DescentSimulation.NewFloorEnemies.cs).
                BeginNewFloorEnemies();
                _habits = NewFloorHabits.Of(_levers.Cohort);
                // The habit dice a floor (floor 1's stream 0, as M2 drew it).
                _newFloorDice = RunRandom.Stream(_run.Seed, NewFloorPurpose, _floor.FloorNumber - 1);
                _result.NewFloorKey = KeyOf(_newFloor);
                _ruleClock = 0f;
                _ruleHordeClock = 0f;
                if (!_levers.NewFloorRule)
                {
                    // The map alone (research): the leash still runs, no rule and no rule's habit.
                }
                else if (_newFloor == NewFloor.Choir)
                {
                    _bellLevers = (_levers.NewFloorBell ?? new BellLevers()).Copy();
                    _choirBell = new BellClock(ChoirOfGearsLayout.Hall(map, _bellLevers.ShadowHalfWidth), _bellLevers);
                    Shelters(map, _choirBell.Hall);
                }
                else
                {
                    AshTideLevers ash = _levers.NewFloorAsh ?? new AshTideLevers();
                    if (ash.EnemyPaceShare != 1f || ash.EnemyDrainPerSecond != 0f || ash.FloodsEntry)
                        throw new NotSupportedException("The simulation plays the ash on the hero alone, the passage dry (docs/66 7.3).");
                    _ash = new AshTide(ash, AshenObservatoryLayout.BasinSouthY, AshenObservatoryLayout.FirstBreakY);
                    _ashLength = _levers.GateNotBeforeSeconds > 0f ? _levers.GateNotBeforeSeconds : float.PositiveInfinity;
                    _ashExposure = new AshExposure(_ash.DrainTickSeconds);
                    _ashWarning = ash.WarningSeconds;
                }
                if (_trace != null)
                    Emit($"new_floor {_result.NewFloorKey} x={N(HeroX)} y={N(HeroY)}");
            }

            private bool NewFloorOn => _newFloor != NewFloor.None && RuleOf(_floor) == _newFloor;

            // The new floor's rule a floor plays: its own (FoundryFloor.Rule: M2's floor 1, B0's floors 4 and 5), or on the
            // run's floor 1 the run's lever (M2's, as it read before the placement); None on the court.
            private NewFloor RuleOf(FoundryFloor floor) =>
                floor.Rule != NewFloor.None ? floor.Rule : floor.FloorNumber == 1 ? _levers.NewFloor : NewFloor.None;

            // How deep in a shadow (and out of the hall) a shelter node lies, and how far out of the hall the pilot plays on
            // as if the bell did not ring (a chapel's floor, the alcove's, the passage's).
            private const float ShadowDeep = .3f;
            private const float OutsideDeep = .6f;
            private const float PlaysOnOutside = 1.5f;

            // The shelter nodes on the Choir: every lattice node the hero stands on whose point and four points round it all
            // lie in one pillar's shadow inside the hall (0.3 round), or all outside the hall (0.6 round: a chapel's door, the
            // alcove, the passage).
            private void Shelters(OpenMap map, BellHall hall)
            {
                var nodes = new List<int>();
                var radius = new List<float>();
                for (int node = 0; node < map.NodeCount; node++)
                {
                    if (!map.Clear(node))
                        continue;
                    float x = map.NodeX(node), y = map.NodeY(node);
                    if (!map.Contains(x, y, HeroMotion.EdgeMargin))
                        continue;
                    if (!Around(hall, x, y, ShadowDeep, true) && !Around(hall, x, y, OutsideDeep, false))
                        continue;
                    nodes.Add(node);
                    float dx = x - hall.CentreX, dy = y - hall.CentreY;
                    radius.Add((float)Math.Sqrt(dx * dx + dy * dy));
                }
                _shelterNodes = nodes.ToArray();
                _shelterRadius = radius.ToArray();
            }

            // Whether the point and four points deep round it all lie in a pillar's shadow inside the hall (shadow), or all
            // outside the hall.
            private static bool Around(BellHall hall, float x, float y, float deep, bool shadow)
            {
                for (int k = 0; k < 5; k++)
                {
                    float px = x + (k == 1 ? deep : k == 2 ? -deep : 0f);
                    float py = y + (k == 3 ? deep : k == 4 ? -deep : 0f);
                    bool inside = hall.Contains(px, py);
                    if (shadow ? !inside || hall.Shadow(px, py) < 0 : inside)
                        return false;
                }
                return true;
            }

            // A cohort's share decided on the new floor's dice: always at 1 and never at 0, without a draw.
            private bool TakesOnNewFloor(float share) => share >= 1f || (share > 0f && Unit(_newFloorDice) < share);

            // ---- The frame --------------------------------------------------------------------------------------------

            // The rule's step, where the pit's runs (after the altars): the floor's clock, then the bell's front or the ash.
            private void StepNewFloor()
            {
                if (_newFloor == NewFloor.None)
                    return;
                if (!NewFloorOn)
                {
                    // On the court below a new floor the court plays its own: the rule ends with the floor.
                    _newFloor = NewFloor.None;
                    _choirBell = null;
                    _ash = null;
                    return;
                }
                if (_run.HasEnded || !_heroHealth.IsAlive)
                    return;
                // docs/80 h1: whether the horde's clock stepped this frame - it has where a choice, the reveal or the Forge
                // opened later in it.
                bool hordeStepped = _horde != null && _horde.Seconds != _ruleHordeClock;
                if (hordeStepped)
                    _ruleHordeClock = _horde.Seconds;
                if (_levers.RuleClockFollowsHorde && _levers.RuleClockToTheFrame)
                {
                    if (!hordeStepped)
                        return;
                }
                // docs/80 d1: with the lever, only on the frames the horde's clock stepped (Encounter's TickHorde, earlier in
                // the frame): a horde, no Forge, no descent, no walk out of the gate.
                else if (_choices.IsOpen || _revealHold || !RuleSteps)
                    return;
                _ruleClock += Step;
                if (hordeStepped)
                    _result.RuleClockBehind = Math.Max(_result.RuleClockBehind, _horde.Seconds - _ruleClock);
                if (_choirBell != null)
                    StepBell();
                else if (_ash != null)
                    StepAsh();
            }

            private void StepBell()
            {
                bool warning = _choirBell.IsWarning;
                bool tolled = _choirBell.Step(Step);
                // docs/72's Husher: the pillar this toll skips (nothing without his lever).
                ReadHush(tolled);
                if (tolled)
                {
                    _result.BellTolls++;
                    if (_result.BellTolls == 1)
                    {
                        _result.FirstTollRuleSeconds = _ruleClock;
                        _result.FirstTollHordeSeconds = _horde != null ? _horde.Seconds : -1f;
                    }
                    if (_trace != null)
                        Emit($"bell_toll toll={_choirBell.Tolls} hp={N(_heroHealth.Current)} x={N(HeroX)} y={N(HeroY)}");
                }
                // The swing's first frame, for the pilot's reaction.
                if (_choirBell.IsWarning && !warning && _bellWarnedFor != _choirBell.Tolls + 1)
                {
                    _bellWarnedFor = _choirBell.Tolls + 1;
                    _bellWarnAt = _seconds;
                }
                // An enemy the bell has not seen yet starts with the toll on the floor (BellClock: a walker that appears
                // mid-wave starts with lastToll = Tolls), so the next toll's front reads it.
                for (int i = 0; i < TargetCount; i++)
                {
                    Foe foe = TargetAt(i);
                    if (foe.BellSeen || !IsValid(foe))
                        continue;
                    foe.BellSeen = true;
                    foe.BellToll = _choirBell.Tolls;
                }
                // docs/71 N1: as Nine's wave ends, phase two's hush; his waves read by his rule (DescentSimulation.Nine.cs).
                NineWaveEnds();
                if (!_choirBell.WaveRunning)
                    return;
                if (NineWave)
                {
                    NineReads();
                    return;
                }
                // The hero first, then every enemy, as the pit's spill reads them.
                int before = _heroToll;
                int hushed = HushedPillar;
                if (_choirBell.Strikes(ref _heroToll, HeroX, HeroY, hushed))
                {
                    _result.BellStruck++;
                    BellStruckWithTheHush();
                    float lost = _heroHealth.Current;
                    _hazardHarm = BellHarm;
                    _harmIsSlam = false;
                    _hero.ApplyDamage(new DamageContext(BellRule.Pay(_heroHealth.Maximum, _bellLevers.HeroShare)));
                    _hazardHarm = null;
                    _result.BellTaken += lost - _heroHealth.Current;
                    if (_trace != null)
                        Emit($"bell_struck toll={_choirBell.Tolls} hp={N(_heroHealth.Current)} x={N(HeroX)} y={N(HeroY)}");
                }
                else if (_heroToll != before)
                {
                    if (_choirBell.Hall.Contains(HeroX, HeroY))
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
                    if (!_choirBell.Strikes(ref foe.BellToll, foe.X, foe.Y, hushed))
                        continue;
                    bool boss = ReferenceEquals(foe, gate);
                    _result.BellEnemiesStruck++;
                    if (boss)
                        _result.BellBossStruck++;
                    _source = DamageSource.Pit;
                    foe.ApplyDamage(new DamageContext(BellRule.Pay(foe.Health.Maximum,
                        boss ? _bellLevers.BossShare : _bellLevers.EnemyShare)));
                    if (!foe.IsAlive)
                        _result.BellKills++;
                }
            }

            private void StepAsh()
            {
                int tide = _ash.TideAt(_ruleClock);
                if (tide > _ashTideCounted)
                {
                    _ashTideCounted = tide;
                    _result.AshTides++;
                    if (_ash.ReachesBand(tide, _ashLength))
                        _result.AshBandTides++;
                    if (_trace != null)
                        Emit($"ash_tide tide={tide} band={_ash.ReachesBand(tide, _ashLength)} x={N(HeroX)} y={N(HeroY)}");
                }
                // docs/71 A1: with the Astronomer's call the called ash drains too, once it holds (the floor's alone without it).
                bool inAsh = AshDrainsAt(HeroX, HeroY);
                int ticks = _ashExposure.Step(inAsh, Step);
                if (inAsh)
                    _result.AshSeconds += Step;
                for (int t = 0; t < ticks && _heroHealth.IsAlive; t++)
                {
                    _result.AshTicks++;
                    float lost = _heroHealth.Current;
                    string harm = AshHarmAt(HeroX, HeroY);
                    _hazardHarm = harm;
                    _harmIsSlam = false;
                    _hero.ApplyDamage(new DamageContext(_ash.HeroTickDamage(_heroHealth.Maximum)));
                    _hazardHarm = null;
                    _result.AshTaken += lost - _heroHealth.Current;
                    CalledAshPaid(harm, lost - _heroHealth.Current);
                }
            }

            // The hero's walk step on the floor (HeroMovementInput): slowed in the ash (AshTide.HeroPace on the step), the
            // step itself everywhere else and without the lever.
            private float NewFloorPace(float step)
            {
                if (_ash == null || !NewFloorOn)
                    return step;
                return _ash.HeroPace(step, InAshNow(HeroX, HeroY));
            }

            // EncounterController's horde ring on the Observatory: no spawn on a spot in the ash. False without the lever.
            private bool NewFloorRefusesSpot(float x, float y) =>
                _ash != null && NewFloorOn && InAshNow(x, y);

            // The horde's leash on the new floor's map (docs/65 3.4), the open phase's body (LeashHorde).
            private void StepFloorLeash()
            {
                if (!NewFloorOn || !_levers.NewFloorLeash || _hordeMotion == null || InOpenPhase || !(Ground is OpenMap map))
                    return;
                LeashHorde(map.Nav);
            }

            // docs/80 d1: whether the rule steps this frame - with FoundryLevers.RuleClockFollowsHorde (on by default, docs/73
            // task 49) only when the horde's clock does (a horde, no Forge, no descent, no walk out of the gate); without it
            // always. A still rule is a silent one: its frozen swing sends the pilot to no shelter, as the scene's player walks
            // on past a bell that does not ring.
            private bool RuleSteps => !_levers.RuleClockFollowsHorde || !(_horde == null || _nonCombat || _descending || _gateExitOpen);

            // ---- The pilot --------------------------------------------------------------------------------------------

            // The new floor's shelter, where the court's pilot shelters from the pit's spill: the bell's or the ash's. False,
            // and nothing touched, without the lever.
            private bool NewFloorShelterGoal(AutopilotCohort cohort, float x, float y, out float gx, out float gy, out float stop)
            {
                gx = x;
                gy = y;
                stop = PilotArrived;
                if (!NewFloorOn || !RuleSteps)
                    return false;
                if (_choirBell != null)
                    return NineConducts()
                        ? NineShelterGoal(x, y, ref gx, ref gy, ref stop)
                        : BellShelterGoal(x, y, ref gx, ref gy, ref stop);
                // docs/71 A1: the Astronomer's beam first (its walk keeps to dry floor), then his call, then the floor's ash
                // (each of his false without him).
                if (_ash != null)
                    return AstronomerBeamGoal(x, y, ref gx, ref gy, ref stop) || AstronomerCallGoal(x, y, ref gx, ref gy, ref stop) ||
                           AshShelterGoal(x, y, ref gx, ref gy, ref stop);
                return false;
            }

            // On the Choir: from the swing until the front has passed the hero, the nearest shelter the hero reaches before
            // the front; in a shadow already, it holds still; out of the hall already, it plays on.
            private bool BellShelterGoal(float x, float y, ref float gx, ref float gy, ref float stop)
            {
                int toll = _choirBell.IsWarning ? _choirBell.Tolls + 1
                    : _choirBell.WaveRunning && _heroToll != _choirBell.Tolls ? _choirBell.Tolls
                    : -1;
                if (toll < 0)
                {
                    _bellTarget = -1;
                    return false;
                }
                if (_bellDecidedFor != toll)
                {
                    _bellDecidedFor = toll;
                    _bellTarget = -1;
                    _bellFoundHollow = false;
                    _bellAnswers = TakesOnNewFloor(_habits.BellShare);
                    if (!_bellAnswers)
                        _result.BellIgnored++;
                }
                if (!_bellAnswers)
                    return false;
                // The swing seen: a realistic pilot a reaction after it (and the habit's lateness), never while it looks
                // away (Pilot returns before this).
                float onset = _bellWarnedFor == toll ? _bellWarnAt : _seconds;
                float reaction = (_realism != null ? _realism.GlowReaction : 0f) + _habits.BellDelay;
                if (reaction > 0f && !Perceived(onset, reaction))
                    return false;
                BellHall hall = _choirBell.Hall;
                // Well inside a chapel, the alcove or the passage the wave never comes: it plays on. In a shadow, or out of
                // the hall by its wall, it holds still until the front has passed.
                if (Around(hall, x, y, PlaysOnOutside, false))
                    return false;
                // docs/72's Husher: the pillar the pilot does not count on (-1 without his lever).
                int avoid = BellAvoids(x, y);
                if (!hall.Contains(x, y) || (hall.Shadow(x, y) >= 0 && !Hollow(x, y, avoid)))
                {
                    stop = 0f;
                    return true;
                }
                if (_bellTarget >= 0 && avoid >= 0 &&
                    Hollow(((OpenMap)Ground).NodeX(_bellTarget), ((OpenMap)Ground).NodeY(_bellTarget), avoid))
                    _bellTarget = -1;
                if (_bellTarget == -1)
                {
                    _bellTarget = NearestShelter(x, y, avoid);
                    if (_bellTarget < 0)
                    {
                        _bellTarget = -2;
                        _result.BellUnreachable++;
                        if (_trace != null)
                            Emit($"bell_no_shelter toll={toll} x={N(x)} y={N(y)}");
                        return false;
                    }
                    _result.BellAnswered++;
                    if (_trace != null)
                        Emit($"bell_shelter toll={toll} x={N(x)} y={N(y)} to_x={N(((OpenMap)Ground).NodeX(_bellTarget))} to_y={N(((OpenMap)Ground).NodeY(_bellTarget))}");
                }
                if (_bellTarget < 0)
                    return false;
                var map = (OpenMap)Ground;
                gx = map.NodeX(_bellTarget);
                gy = map.NodeY(_bellTarget);
                stop = .1f;
                return true;
            }

            // The shelter node the hero walks to soonest among those it reaches before the front (the walk by the hero's
            // field at its pace against the swing's seconds left and the front's run to the node); -1 for none.
            private int NearestShelter(float x, float y, int avoid)
            {
                var map = (OpenMap)Ground;
                OpenMapNav nav = map.Nav;
                nav.TrackHero(x, y);
                OpenMapField field = nav.HeroField;
                float pace = _heroMotion.Speed * _stamina.SpeedFactor;
                if (!(pace > 0f))
                    return -1;
                float toToll = _choirBell.IsWarning ? _choirBell.ToToll : 0f;
                float front = _choirBell.WaveRunning ? _choirBell.Front : 0f;
                float speed = _bellLevers.WaveSpeed;
                int best = -1;
                float bestWalk = float.PositiveInfinity;
                for (int i = 0; i < _shelterNodes.Length; i++)
                {
                    int cost = field[_shelterNodes[i]];
                    if (cost == OpenMapField.Unreached)
                        continue;
                    float walk = cost / (float)OpenMapField.Unit / pace;
                    if (walk >= bestWalk)
                        continue;
                    float available = toToll + Math.Max(0f, _shelterRadius[i] - front) / speed;
                    if (walk > available)
                        continue;
                    if (avoid >= 0 && Hollow(map.NodeX(_shelterNodes[i]), map.NodeY(_shelterNodes[i]), avoid))
                        continue;
                    best = _shelterNodes[i];
                    bestWalk = walk;
                }
                return best;
            }

            // On the Observatory: out of the ash to dry ground, and out of the basin while a tide swells or rises toward the
            // hero - the line the tide stops at, a unit beyond it, by the stairway nearest the hero where the line lies
            // past the basin.
            private bool AshShelterGoal(float x, float y, ref float gx, ref float gy, ref float stop)
            {
                if (!_habits.LeavesAsh)
                    return false;
                bool inAsh = _ash.InAsh(_ruleClock, _ashLength, x, y);
                if (!inAsh)
                    _ashSince = float.NaN;
                else if (float.IsNaN(_ashSince))
                    _ashSince = _seconds;
                AshTideReading tide = _ash.Read(_ruleClock, _ashLength);
                bool leave;
                if (inAsh)
                {
                    float reaction = (_realism != null ? _realism.GlowReaction : 0f) + _habits.AshDelay;
                    leave = reaction <= 0f || Perceived(_ashSince, reaction);
                }
                else
                {
                    bool swelling = tide.Phase == AshTidePhase.Warning || tide.Phase == AshTidePhase.Rising;
                    leave = _habits.AvoidsRise && swelling && y >= _ash.BasinSouthY && y < tide.StopY + AshMargin;
                    if (leave && _realism != null && tide.Phase == AshTidePhase.Warning)
                    {
                        float warned = _seconds - Math.Max(0f, _ashWarning - tide.SecondsToRise);
                        leave = Perceived(warned, _realism.GlowReaction);
                    }
                }
                if (!leave)
                    return false;
                DryGoal(x, y, tide.StopY, out gx, out gy);
                stop = .2f;
                _result.AshLeaveSeconds += Step;
                return true;
            }

            // How far past the tide's line the pilot stands.
            private const float AshMargin = 1f;

            private void DryGoal(float x, float y, float stopY, out float gx, out float gy)
            {
                float breakY = _ash.BreakY;
                float targetY = stopY + AshMargin;
                float half = AshenObservatoryLayout.Columns / 2f - 1f;
                gx = Math.Max(-half, Math.Min(half, x));
                if (y < breakY && targetY > breakY - HeroMotion.EdgeMargin)
                {
                    // The line lies past the basin: up the nearest stairway.
                    float best = float.PositiveInfinity;
                    foreach (float west in AshenObservatoryLayout.StairWestX)
                    {
                        float centre = west + AshenObservatoryLayout.StairWidth / 2f;
                        float d = Math.Abs(centre - x);
                        if (d < best)
                        {
                            best = d;
                            gx = centre;
                        }
                    }
                }
                else if (y < breakY)
                    targetY = Math.Min(targetY, breakY - HeroMotion.EdgeMargin - .1f);
                gy = targetY;
            }
        }
    }
}
