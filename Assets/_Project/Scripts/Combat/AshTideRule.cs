using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // docs/66 step O1: the Ashen Observatory's floor rule, the ash tide (docs/66 section 2; the report
    // docs/research/2026-12-06_yeni_haritalar_arastirma_TR.md, sections 3.2, 7 and 8; the owner's drawing
    // docs/research/images/2026-12-06_kul_gozlemevi_plan.webp, whose dashed line lies on the basin with the ash below it).
    //
    // The tide. Every CycleSeconds, from FirstTideSeconds on the floor's clock, ash floods the hall's basin (the south
    // terrace, AshenObservatoryLayout) from its south wall: its front walks north at RiseUnitsPerSecond to the tide's stop
    // line, holds there until FloodSeconds after it set out, then ebbs back to the wall at EbbUnitsPerSecond. A tide's stop
    // line is TideReach north of the wall - 8 of the basin's 11, the drawing's dashed line - so a dry strip stays below the
    // retaining wall; a tide that sets out inside the floor's last minute (LastMinuteSeconds before the floor's length the
    // caller passes) stops BandDepth into the middle terrace instead, over the whole basin and its stairways. A tide's line
    // is fixed when it sets out, so the line the next tide will stop at is known for the whole dry spell before it: the
    // floor's dashed mark (AshTideReading.StopY). WarningSeconds before a rise the reading says so (the drawing's swelling
    // edge).
    //
    // The hero in the ash loses DrainPerSecond of its maximum health a second, paid in ticks of DrainTickSeconds of
    // exposure (AshExposure), and walks at HeroPaceShare of its pace. It pushes; it does not kill outright: from the
    // farthest cell of the farthest reach the walk out at the slowed pace costs under half the hero's health
    // (AshenObservatoryValidator's rule T2).
    //
    // Enemies (docs/66's question, answered as proposed): not hurt and not slowed - EnemyPaceShare 1, EnemyDrainPerSecond
    // 0 - so the ash is the hero's hazard alone and the crowd walks through it at its own pace. Hurting them would pay a
    // hero for luring the horde into the basin from the dry strip (docs/65 B5's standing farmer, again); slowing them
    // would make the basin a refuge rather than a push. Both stay levers for the simulation (M2) to sweep.
    //
    // Every number is a named constant with its sweep beside it, in parentheses; a number docs/66 does not give says so and
    // is a starting value for M2. AshTideLevers carries each one, so the simulation sweeps them without touching the rule;
    // the scene plays the defaults. "Is this point in the ash now" is one body, never inlined (AshTide.InAsh, through
    // AshTide.FrontY); every float product is cast to float before it is used, as Unity's Mono reckons floats wider than
    // .NET and IL2CPP (docs/66 section 4). Pure: no UnityEngine; Tools/CombatChecks compiles it. Nothing in the game reads it
    // until docs/66 M1.
    //
    // docs/66 M2 swept the cycle, the drain, the slow and the band in the foundry simulation's floor 1 on the Observatory
    // (seeds 1-200, against the shipped court; docs/66 section 8) and kept O1's numbers: the route climbs out of the basin
    // before the first tide, so the ash meets the hero mostly under the last minute's band in the Warden's fight; no step of
    // the sweeps inside the validator's T2 (the worst escape at most half the hero's health) moved the clumsy cohort's climb
    // by more than its noise, and a shorter cycle cost the careful pilot more than the clumsy one.
    public static class AshTideRule
    {
        // ---- The cycle -------------------------------------------------------------------------------------------------

        // The first tide sets out this far into the floor: one cycle of dry floor, the first wave fought and the basin
        // left (not in docs/66).
        public const float FirstTideSeconds = 40f; // (20-60)
        // From one tide's rise to the next's (docs/66: about 40). M2: 30 and 35 left the careful pilot 10-16 points of
        // floor 1's clears under the court's (40: 2-5); 55 eased the clumsy one by 8 more.
        public const float CycleSeconds = 40f; // (30-55)
        // From a tide's rise to its ebb: the rise and the hold (docs/66: 15).
        public const float FloodSeconds = 15f; // (10-20)
        // The front's walk north while it rises, about the slowed hero's (3.5 x 0.6 = 2.1): a hero who walks out as it
        // rises stays at its edge (not in docs/66; a normal tide rises in 4 s, the last minute's in 7.5).
        public const float RiseUnitsPerSecond = 2f; // (1.5-3)
        // The front's walk back south when it ebbs (not in docs/66; 2 s for a normal tide).
        public const float EbbUnitsPerSecond = 4f; // (2-8)
        // The warning before a rise (the report's "the ash's edge swells 2 s before the rise").
        public const float WarningSeconds = 2f; // (1-3)

        // ---- The line --------------------------------------------------------------------------------------------------

        // A tide's stop line, north of the basin's south wall: the drawing's dashed line, about two thirds up the basin's
        // 11 (not in docs/66; 11 floods the whole basin).
        public const float TideReach = 8f; // (6-11)
        // The last minute's tides stop this far into the middle terrace (docs/66: the southern band, about 4). M2: 6 moves
        // nothing measurable and breaks T2 (the last minute's worst escape 50.3 % of the hero's health).
        public const float BandDepth = 4f; // (3-6)
        // How long the floor's last minute is (docs/66: a minute).
        public const float LastMinuteSeconds = 60f; // (45-90)

        // ---- The hero in the ash -----------------------------------------------------------------------------------------

        // Of the hero's maximum health a second (docs/66: 6 %). M2: T2 caps it at 0.067 at the 0.6 pace (the last minute's
        // worst escape, 7.43 s); 0.075 and 0.09 would bring the clumsy cohort's climb 2 and 4 points nearer the court's.
        public const float DrainPerSecond = .06f; // (0.04-0.09)
        // The drain is paid in whole ticks of this much exposure, as a burn's (BurnRule.TickSeconds; not in docs/66).
        public const float DrainTickSeconds = BurnRule.TickSeconds; // 0.5 (0.25-1)
        // The hero's walk in the ash, a share of its pace (docs/66: 60 %). M2: 0.5 breaks T2; 0.7-0.75 with the drain T2
        // then allows (0.075-0.08) reads as 0.6 and 0.06.
        public const float HeroPaceShare = .6f; // (0.5-0.75)

        // ---- Enemies (the proposal above) --------------------------------------------------------------------------------

        public const float EnemyPaceShare = 1f; // (0.6-1)
        public const float EnemyDrainPerSecond = 0f; // (0-0.06)
        // Whether the entry passage below the basin floods with the basin (not in docs/66): off, the passage stays dry -
        // a corridor whose only way out is through the ash, a trap more than a refuge; the simulation may test it on.
        public const bool FloodsEntry = false;

        // What one tick of the drain takes from a walker of this maximum health. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float TickDamage(float maximumHealth, float drainPerSecond, float tickSeconds)
        {
            if (float.IsNaN(maximumHealth) || float.IsInfinity(maximumHealth) || maximumHealth < 0f)
                throw new ArgumentOutOfRangeException(nameof(maximumHealth));
            if (float.IsNaN(drainPerSecond) || float.IsInfinity(drainPerSecond) || drainPerSecond < 0f)
                throw new ArgumentOutOfRangeException(nameof(drainPerSecond));
            if (!(tickSeconds > 0f) || float.IsInfinity(tickSeconds))
                throw new ArgumentOutOfRangeException(nameof(tickSeconds));
            return (float)(maximumHealth * (float)(drainPerSecond * tickSeconds));
        }

        // A walker's pace in the ash or out of it: its pace times the share in the ash. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float Pace(float pace, float share, bool inAsh)
        {
            if (float.IsNaN(pace) || float.IsInfinity(pace) || pace < 0f)
                throw new ArgumentOutOfRangeException(nameof(pace));
            if (!(share > 0f && share <= 1f))
                throw new ArgumentOutOfRangeException(nameof(share));
            return inAsh ? (float)(pace * share) : pace;
        }
    }

    // Every number of the ash tide, the scene's at AshTideRule's defaults; the simulation's research sets them. Checked
    // when a tide is made (AshTide).
    public sealed class AshTideLevers
    {
        public float FirstTideSeconds = AshTideRule.FirstTideSeconds;
        public float CycleSeconds = AshTideRule.CycleSeconds;
        public float FloodSeconds = AshTideRule.FloodSeconds;
        public float RiseUnitsPerSecond = AshTideRule.RiseUnitsPerSecond;
        public float EbbUnitsPerSecond = AshTideRule.EbbUnitsPerSecond;
        public float WarningSeconds = AshTideRule.WarningSeconds;
        public float TideReach = AshTideRule.TideReach;
        public float BandDepth = AshTideRule.BandDepth;
        public float LastMinuteSeconds = AshTideRule.LastMinuteSeconds;
        public float DrainPerSecond = AshTideRule.DrainPerSecond;
        public float DrainTickSeconds = AshTideRule.DrainTickSeconds;
        public float HeroPaceShare = AshTideRule.HeroPaceShare;
        public float EnemyPaceShare = AshTideRule.EnemyPaceShare;
        public float EnemyDrainPerSecond = AshTideRule.EnemyDrainPerSecond;
        public bool FloodsEntry = AshTideRule.FloodsEntry;

        public AshTideLevers Copy() => (AshTideLevers)MemberwiseClone();

        // Throws on a lever no tide can play: a time, a speed or a reach that is not positive, a share outside (0, 1], a
        // drain below zero, a warning or a flood that does not fit the cycle.
        public void Check()
        {
            NotNegative(FirstTideSeconds, nameof(FirstTideSeconds));
            Positive(CycleSeconds, nameof(CycleSeconds));
            Positive(FloodSeconds, nameof(FloodSeconds));
            Positive(RiseUnitsPerSecond, nameof(RiseUnitsPerSecond));
            Positive(EbbUnitsPerSecond, nameof(EbbUnitsPerSecond));
            NotNegative(WarningSeconds, nameof(WarningSeconds));
            Positive(TideReach, nameof(TideReach));
            Positive(BandDepth, nameof(BandDepth));
            NotNegative(LastMinuteSeconds, nameof(LastMinuteSeconds));
            NotNegative(DrainPerSecond, nameof(DrainPerSecond));
            Positive(DrainTickSeconds, nameof(DrainTickSeconds));
            NotNegative(EnemyDrainPerSecond, nameof(EnemyDrainPerSecond));
            if (!(HeroPaceShare > 0f && HeroPaceShare <= 1f))
                throw new ArgumentOutOfRangeException(nameof(HeroPaceShare), "A pace share is in (0, 1].");
            if (!(EnemyPaceShare > 0f && EnemyPaceShare <= 1f))
                throw new ArgumentOutOfRangeException(nameof(EnemyPaceShare), "A pace share is in (0, 1].");
            if (FloodSeconds + WarningSeconds >= CycleSeconds)
                throw new ArgumentOutOfRangeException(nameof(FloodSeconds), "The flood and the warning fit inside the cycle.");
        }

        private static void Positive(float value, string name)
        {
            if (!(value > 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name);
        }

        private static void NotNegative(float value, string name)
        {
            if (!(value >= 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name);
        }
    }

    // Where a tide stands on the floor's clock.
    public enum AshTidePhase
    {
        // No ash on the floor; the next tide sets out later.
        Dry = 0,
        // No ash yet; the next tide sets out within the warning.
        Warning = 1,
        // The front walks north toward its stop line.
        Rising = 2,
        // The front stands at its stop line.
        Holding = 3,
        // The front walks back south to the wall.
        Ebbing = 4
    }

    // The tide at one moment of the floor's clock (AshTide.Read): what the floor shows.
    public readonly struct AshTideReading
    {
        public readonly AshTidePhase Phase;
        // The tide on the floor, or the next one when none is (0 the floor's first).
        public readonly int Tide;
        // The ash's north edge (floor y): everything in the basin south of it is in the ash; the basin's south wall when
        // the floor is dry.
        public readonly float FrontY;
        // Where that tide stops (floor y): the floor's dashed mark, known from the end of the tide before it.
        public readonly float StopY;
        // Whether that tide is one of the last minute's, reaching into the middle terrace.
        public readonly bool ReachesBand;
        // Seconds until that tide sets out; 0 once it has.
        public readonly float SecondsToRise;
        // Whether the floor's clock is in its last minute.
        public readonly bool LastMinute;

        public AshTideReading(AshTidePhase phase, int tide, float frontY, float stopY, bool reachesBand, float secondsToRise, bool lastMinute)
        {
            Phase = phase;
            Tide = tide;
            FrontY = frontY;
            StopY = stopY;
            ReachesBand = reachesBand;
            SecondsToRise = secondsToRise;
            LastMinute = lastMinute;
        }

        public bool AshOnFloor => Phase == AshTidePhase.Rising || Phase == AshTidePhase.Holding || Phase == AshTidePhase.Ebbing;
    }

    // One floor's ash tide: the levers and the basin's two lines (floor y: its south wall, where the tide sets out, and the
    // first break, the middle terrace's south edge, where the last minute's band begins). Immutable; every answer is a
    // function of the floor's clock and the floor's length the caller passes, so the scene and the simulation ask the same
    // question and get the same answer whatever they asked before. A floor's length of infinity has no last minute.
    public sealed class AshTide
    {
        private readonly AshTideLevers _levers;

        public AshTide(AshTideLevers levers, float basinSouthY, float breakY)
        {
            if (levers == null)
                throw new ArgumentNullException(nameof(levers));
            levers.Check();
            if (float.IsNaN(basinSouthY) || float.IsInfinity(basinSouthY))
                throw new ArgumentOutOfRangeException(nameof(basinSouthY));
            if (!(breakY > basinSouthY) || float.IsInfinity(breakY))
                throw new ArgumentOutOfRangeException(nameof(breakY), "The break lies north of the basin's south wall.");
            if (basinSouthY + levers.TideReach > breakY)
                throw new ArgumentOutOfRangeException(nameof(levers), "A tide's reach stays inside the basin.");
            _levers = levers.Copy();
            BasinSouthY = basinSouthY;
            BreakY = breakY;
            NormalStopY = (float)(basinSouthY + levers.TideReach);
            BandStopY = (float)(breakY + levers.BandDepth);
            // The farthest tide rises inside its flood and ebbs before the next one's warning.
            float reach = (float)(BandStopY - basinSouthY);
            if ((float)(levers.RiseUnitsPerSecond * levers.FloodSeconds) < reach)
                throw new ArgumentOutOfRangeException(nameof(levers), "The last minute's tide rises to its line inside the flood.");
            if ((float)(levers.EbbUnitsPerSecond * (float)(levers.CycleSeconds - levers.FloodSeconds - levers.WarningSeconds)) < reach)
                throw new ArgumentOutOfRangeException(nameof(levers), "The last minute's tide ebbs before the next one's warning.");
        }

        // A copy: the tide's own cannot change.
        public AshTideLevers Levers => _levers.Copy();
        public float BasinSouthY { get; }
        public float BreakY { get; }
        // A tide's stop line, and the last minute's.
        public float NormalStopY { get; }
        public float BandStopY { get; }
        // The farthest any tide reaches.
        public float FarthestY => BandStopY;
        public float HeroPaceShare => _levers.HeroPaceShare;
        public float EnemyPaceShare => _levers.EnemyPaceShare;
        public float DrainPerSecond => _levers.DrainPerSecond;
        public float DrainTickSeconds => _levers.DrainTickSeconds;
        public float EnemyDrainPerSecond => _levers.EnemyDrainPerSecond;
        public bool FloodsEntry => _levers.FloodsEntry;

        // The floor's clock when tide k (0 the first) sets out.
        public float TideStart(int tide)
        {
            if (tide < 0)
                throw new ArgumentOutOfRangeException(nameof(tide));
            return (float)(_levers.FirstTideSeconds + (float)(tide * _levers.CycleSeconds));
        }

        // Whether tide k is one of the last minute's: it sets out inside the floor's last minute.
        public bool ReachesBand(int tide, float floorLengthSeconds)
        {
            CheckLength(floorLengthSeconds);
            return TideStart(tide) >= (float)(floorLengthSeconds - _levers.LastMinuteSeconds);
        }

        // Where tide k stops (floor y).
        public float StopY(int tide, float floorLengthSeconds) => ReachesBand(tide, floorLengthSeconds) ? BandStopY : NormalStopY;

        // Whether the floor's clock is in its last minute.
        public bool LastMinute(float floorSeconds, float floorLengthSeconds)
        {
            CheckClock(floorSeconds);
            CheckLength(floorLengthSeconds);
            return floorSeconds >= (float)(floorLengthSeconds - _levers.LastMinuteSeconds);
        }

        // The tide that has set out last by the clock: -1 before the first.
        public int TideAt(float floorSeconds)
        {
            CheckClock(floorSeconds);
            if (floorSeconds < _levers.FirstTideSeconds)
                return -1;
            int tide = (int)Math.Floor((float)((float)(floorSeconds - _levers.FirstTideSeconds) / _levers.CycleSeconds));
            // The quotient's last bit, settled against the starts themselves.
            while (tide > 0 && TideStart(tide) > floorSeconds)
                tide--;
            while (TideStart(tide + 1) <= floorSeconds)
                tide++;
            return tide;
        }

        // The ash's north edge on the floor's clock (floor y); the basin's south wall when the floor is dry. One body, never
        // inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public float FrontY(float floorSeconds, float floorLengthSeconds)
        {
            int tide = TideAt(floorSeconds);
            if (tide < 0)
                return BasinSouthY;
            float stop = StopY(tide, floorLengthSeconds);
            float since = (float)(floorSeconds - TideStart(tide));
            if (since < _levers.FloodSeconds)
                return Math.Min(stop, (float)(BasinSouthY + (float)(_levers.RiseUnitsPerSecond * since)));
            float ebbed = (float)(_levers.EbbUnitsPerSecond * (float)(since - _levers.FloodSeconds));
            return Math.Max(BasinSouthY, (float)(stop - ebbed));
        }

        // Whether the floor point (x, y) is in the ash on the floor's clock: in the basin south of the front, or in the
        // entry passage below the basin while any ash is on the floor when the passage floods (FloodsEntry). The tide is
        // the hall's full width, so x does not decide it. The scene's and the simulation's one body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool InAsh(float floorSeconds, float floorLengthSeconds, float x, float y)
        {
            if (float.IsNaN(x) || float.IsNaN(y))
                throw new ArgumentOutOfRangeException(nameof(y));
            float front = FrontY(floorSeconds, floorLengthSeconds);
            if (y >= BasinSouthY)
                return y < front;
            return _levers.FloodsEntry && front > BasinSouthY;
        }

        // The tide as the floor shows it on the clock.
        public AshTideReading Read(float floorSeconds, float floorLengthSeconds)
        {
            int last = TideAt(floorSeconds);
            bool lastMinute = LastMinute(floorSeconds, floorLengthSeconds);
            if (last >= 0)
            {
                float front = FrontY(floorSeconds, floorLengthSeconds);
                float since = (float)(floorSeconds - TideStart(last));
                float stop = StopY(last, floorLengthSeconds);
                if (since < _levers.FloodSeconds)
                    return new AshTideReading(front < stop ? AshTidePhase.Rising : AshTidePhase.Holding, last, front, stop,
                        ReachesBand(last, floorLengthSeconds), 0f, lastMinute);
                if (front > BasinSouthY)
                    return new AshTideReading(AshTidePhase.Ebbing, last, front, stop, ReachesBand(last, floorLengthSeconds), 0f, lastMinute);
            }
            int next = last + 1;
            float wait = (float)(TideStart(next) - floorSeconds);
            return new AshTideReading(wait <= _levers.WarningSeconds ? AshTidePhase.Warning : AshTidePhase.Dry, next, BasinSouthY,
                StopY(next, floorLengthSeconds), ReachesBand(next, floorLengthSeconds), wait, lastMinute);
        }

        // A hero's pace on the clock at (x, y): its pace, slowed in the ash.
        public float HeroPace(float pace, bool inAsh) => AshTideRule.Pace(pace, _levers.HeroPaceShare, inAsh);
        public float EnemyPace(float pace, bool inAsh) => AshTideRule.Pace(pace, _levers.EnemyPaceShare, inAsh);
        // What one tick of the drain takes from a hero of this maximum health.
        public float HeroTickDamage(float maximumHealth) =>
            AshTideRule.TickDamage(maximumHealth, _levers.DrainPerSecond, _levers.DrainTickSeconds);

        private static void CheckClock(float floorSeconds)
        {
            if (float.IsNaN(floorSeconds) || float.IsInfinity(floorSeconds) || floorSeconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(floorSeconds));
        }

        private static void CheckLength(float floorLengthSeconds)
        {
            if (float.IsNaN(floorLengthSeconds) || floorLengthSeconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(floorLengthSeconds), "A floor's length is positive; infinity has no last minute.");
        }
    }

    // One walker's exposure to the ash: the seconds it has stood in it and the drain's ticks they owe. Exposure adds up
    // across dips - stepping out keeps the part of a tick already stood - so the drain is DrainPerSecond a second of
    // exposure however a walker comes and goes. Plain state; the scene's hero and the simulation's step it on combat time
    // and deal AshTide.HeroTickDamage a tick.
    public sealed class AshExposure
    {
        // A tick's last bit of a float (BurnState's slack).
        private const float TickSlack = 1e-4f;
        private float _clock;

        public AshExposure(float tickSeconds = AshTideRule.DrainTickSeconds)
        {
            if (!(tickSeconds > 0f) || float.IsInfinity(tickSeconds))
                throw new ArgumentOutOfRangeException(nameof(tickSeconds));
            TickSeconds = tickSeconds;
        }

        public float TickSeconds { get; }
        // Seconds stood in the ash, all told.
        public float Seconds { get; private set; }
        // The ticks paid, all told.
        public int Ticks { get; private set; }
        // How far the next tick has filled (0-1): the view's.
        public float TickShare => _clock / TickSeconds;

        // One step of deltaTime, in the ash or not: the ticks it pays.
        public int Step(bool inAsh, float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (!inAsh || deltaTime == 0f)
                return 0;
            Seconds += deltaTime;
            _clock += deltaTime;
            int due = 0;
            while (_clock >= TickSeconds - TickSlack)
            {
                _clock -= TickSeconds;
                due++;
            }
            if (_clock < 0f)
                _clock = 0f;
            Ticks += due;
            return due;
        }
    }
}
