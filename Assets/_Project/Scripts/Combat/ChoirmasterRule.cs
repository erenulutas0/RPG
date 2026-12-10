using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // Choirmaster Nine, the Choir of Gears' gate boss (docs/71 section 2; docs/44 section 1.8: nine witnesses of the same night
    // melted into one organ of bronze and walnut). He conducts the floor's bell (BellRule): from his reveal to his fall the
    // bell's own clock stands (BellClock.Conduct) and it tolls on his count instead (BellClock.Ring). His fight keeps the
    // house's shape (docs/64: one clock, one mark, a feet rule, a 50 % phase) on a count of his own (NineCount):
    // - THE COUNT: a beat every BeatSeconds (BeatSecondsPhaseTwo below half his health), CountBeats a count; the count
    //   restarts at each toll.
    // - THE DOWNBEAT (beats 2 and 4, DownbeatBeats): the Warden's circle at the hero's spot as it is marked (DownbeatRadius,
    //   MyrrRule.InSnare), landing DownbeatTelegraph later for DownbeatShare of the hero's maximum (WardenRule.BlowShare at
    //   the floor's blow scale). A downbeat that would land inside the breath is not marked: no two of his attacks overlap.
    // - THE BREATH (beats 7-8): BreathSeconds before the toll (BreathSecondsPhaseTwo in phase two, never under the floor's
    //   BellRule.WarningSeconds); he stands with both arms raised, the dais glows - the floor's swing.
    // - THE TOLL ("On the ninth beat - kneel."): the floor's wave from the bell (BellRule.Reach on the floor's hall), read
    //   by TollReach: a walker outside the hall is struck once the front passes the octagon's corner (the chapels give no
    //   shelter while he conducts, docs/71 2.2), and in phase two the hushed pillar's shadow shelters nothing. The hero pays
    //   TollShare (at the floor's blow scale), every other enemy TollOnEnemies of its own maximum, Nine TollOnNine of his.
    // - THE HUSH (phase two): as each toll's wave ends, the pillar whose shadow is nearest the hero (HushedPillar) is hushed
    //   for the next toll (Hush pillars a toll; 0 turns it off).
    // - HIS FEET (the Regent's lesson, built in from the start; docs/71 N1b's reach): his baton is held from each downbeat's mark to
    //   RecoverySeconds after its blow and from the breath to RecoverySeconds after the toll (NineCount.HoldsBatonFor),
    //   never for a hero within FeetReach of him as the mark or the breath begins (MyrrRule.HoldsHook, AtHerFeet).
    //
    // docs/71 step N1 (2026-12-09): the rule and the simulation only (DescentSimulation.Nine.cs, behind
    // FoundryLevers.NewFloorBoss); the scene (N2's NineService, BellService's conductor mode) is not built. The numbers are
    // docs/71 section 2.4's starting values; the health share is the simulation's fit (docs/71 section 11). Pure, no
    // UnityEngine; every product the scene and the simulation will share is one body that is never inlined.
    public static class ChoirmasterRule
    {
        // ---- The count -------------------------------------------------------------------------------------------------

        public const float BeatSeconds = 1.25f; // (1.0-1.5)
        public const float BeatSecondsPhaseTwo = 1f; // (0.85-1.25)
        public const int CountBeats = 9;
        // The beats whose start marks a downbeat (2 and 4: t 2.5 s and 5.0 s after a toll, 2.0 / 4.0 s in phase two).
        public static readonly int[] DownbeatBeats = { 2, 4 };
        public const float PhaseTwoAt = WardenRule.PhaseTwoAt;

        // ---- The downbeat --------------------------------------------------------------------------------------------

        // The Warden's telegraph and a circle a little under the Warden's 2.2.
        public const float DownbeatTelegraph = WardenRule.Telegraph; // (0.9-1.2)
        public const float DownbeatRadius = 2f; // (1.6-2.2)
        public const float DownbeatShare = .1f; // (0.06-0.14)

        // ---- The breath and the toll ---------------------------------------------------------------------------------

        // Two beats (beats 7-8) in phase one, never under the floor's fitted swing (BellRule.WarningSeconds, 2.0). In phase
        // two docs/71's fallback, 2.5 s rather than the shorter count's two beats (2.0): the validator's R4-hush found 30
        // hall cells a hushed pillar with no other shadow in the 2.0 s race (above its 20), 7 in the 2.5 s race, and the
        // simulation's careful pilot found no un-hushed shadow in reach 0.14 times a fight at 2.0 s against 0.005 at 2.5 s
        // (docs/71 section 11).
        public const float BreathSeconds = 2.5f;
        public const float BreathSecondsPhaseTwo = 2.5f; // (2.0-2.5)
        // The toll's pay: the hero's (the floor's 7 % as a hazard; his attack here), Nine's own and every other enemy's (the
        // floor's). On Nine docs/71 2.4 started from the floor's boss chip (BellRule.BossShare, 0.05) with its rule "if
        // over 3.5 tolls strike him a fight, the 0.05 comes down": about 4.5 of 5 do (he walks to the sheltered hero and
        // stands in the open lane), so 0.03 - about 13 % of his health a fight, docs/71's "~12 %" (section 11).
        public const float TollShare = .14f; // (0.07-0.20)
        public const float TollOnNine = .03f; // (0-0.08)
        public const float TollOnEnemies = BellRule.EnemyShare;
        // The pillars he hushes a toll in phase two (1; 0 turns the hush off).
        public const int Hush = 1; // (0-1)

        // ---- His feet and his baton ----------------------------------------------------------------------------------

        // His feet (docs/71 N1b, 2026-12-10): 1.8, a tenth past his baton's 1.7 (the Regent's 1.5 lies inside it). He walks up
        // to a hero who stands and stops 1.6 from it, so at the Regent's 1.5 the standing hero was never at his feet and his
        // baton, held through 81 % of his phase-one count and 94 % of phase two's, struck it 2.3 times a fight against about
        // ten of the stand-in's hammer: the standing cohort's whole easing. At 1.8 a hero inside his reach as the mark or the
        // breath begins is struck through it; the careful and first-card pilots kite him at 2.0 (FootworkRule.ThreatReach)
        // and keep their hold (at 2.0 the first-card pilot paid for it).
        public const float FeetReach = 1.8f; // (1.5-2.0)
        public const float RecoverySeconds = WardenRule.RecoverySeconds;

        // ---- The bodies ---------------------------------------------------------------------------------------------

        // What a front at front units from the bell does to a walker at (x, y) in his fight: BellRule.Reach on the hall,
        // then - Outside (a chapel, the gate's alcove, the entry passage) is Struck once the front has passed the octagon's
        // corner (front at EndRadius, the wave's last frame), as is a point beyond the corner (Ahead there for the floor);
        // a shadow of the hushed pillar is Struck unless another pillar's shadow holds the point too (BellRule.
        // ShelteringPillar). With outsideShelters (the floor's way, a research lever) Outside stays Outside. Ahead stays
        // Ahead before the corner. One body for the scene and the simulation, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static BellReach TollReach(BellHall hall, float front, float x, float y, int hushed, bool outsideShelters)
        {
            BellReach reach = BellRule.Reach(hall, front, x, y);
            bool passed = front >= hall.EndRadius;
            switch (reach)
            {
                case BellReach.Ahead:
                    return passed ? outsideShelters ? BellReach.Outside : BellReach.Struck : BellReach.Ahead;
                case BellReach.Outside:
                    return outsideShelters ? BellReach.Outside : passed ? BellReach.Struck : BellReach.Ahead;
                case BellReach.Sheltered:
                    return hushed >= 0 && BellRule.ShelteringPillar(hall, x, y, hushed) < 0 ? BellReach.Struck : BellReach.Sheltered;
                default:
                    return reach;
            }
        }

        // The pillar he hushes for a hero at (x, y) as a toll's wave ends: the pillar whose shadow strip lies nearest the
        // point (0 inside it), ties to the lower index; -1 for a hall without pillars. One body, never inlined, in doubles.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int HushedPillar(BellHall hall, float x, float y)
        {
            if (hall == null)
                throw new ArgumentNullException(nameof(hall));
            if (float.IsNaN(x) || float.IsNaN(y))
                throw new ArgumentOutOfRangeException(nameof(x));
            double dx = x - (double)hall.CentreX, dy = y - (double)hall.CentreY;
            int best = -1;
            double nearest = double.PositiveInfinity;
            for (int k = 0; k < hall.PillarCount; k++)
            {
                double d = hall.StripDistanceSquared(k, dx, dy);
                if (d < nearest)
                {
                    nearest = d;
                    best = k;
                }
            }
            return best;
        }

        // The downbeat's damage: share at the floor's blow scale (WardenRule.BlowShare) of the hero's maximum
        // (MyrrRule.SnareDamage). One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float DownbeatDamage(float maximumHealth, float share, float blowScale) =>
            MyrrRule.SnareDamage(maximumHealth, WardenRule.BlowShare(share, blowScale));

        // The toll's pay on the hero: share at the floor's blow scale (WardenRule.BlowShare), BellRule.Pay of its maximum.
        // One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float TollDamage(float maximumHealth, float share, float blowScale) =>
            BellRule.Pay(maximumHealth, WardenRule.BlowShare(share, blowScale));
    }

    // Nine's levers (docs/71 N1): every number of ChoirmasterRule, the defaults as the rule has them; the simulation sweeps
    // them (FoundryLevers.NineLevers), the scene will play the defaults.
    public sealed class ChoirmasterLevers
    {
        public float BeatSeconds = ChoirmasterRule.BeatSeconds;
        public float BeatSecondsPhaseTwo = ChoirmasterRule.BeatSecondsPhaseTwo;
        public float DownbeatTelegraph = ChoirmasterRule.DownbeatTelegraph;
        public float DownbeatRadius = ChoirmasterRule.DownbeatRadius;
        public float DownbeatShare = ChoirmasterRule.DownbeatShare;
        // The downbeats a count (the first n of ChoirmasterRule.DownbeatBeats; 0-2).
        public int Downbeats = 2;
        public float BreathSeconds = ChoirmasterRule.BreathSeconds;
        public float BreathSecondsPhaseTwo = ChoirmasterRule.BreathSecondsPhaseTwo;
        public float TollShare = ChoirmasterRule.TollShare;
        public float TollOnNine = ChoirmasterRule.TollOnNine;
        public float TollOnEnemies = ChoirmasterRule.TollOnEnemies;
        public int Hush = ChoirmasterRule.Hush;
        public float FeetReach = ChoirmasterRule.FeetReach;
        // The seconds his baton stays held after each downbeat lands and after each toll (NineCount.HoldsBatonFor).
        public float BatonRecovery = ChoirmasterRule.RecoverySeconds;
        // What holds his baton: 2 each downbeat and each breath (the rule's), 1 the breath only, 0 nothing.
        public int BatonHold = 2;
        // docs/71 section 8's question 2, the alternative: the chapels (out of the hall) shelter in his fight as on the floor.
        public bool OutsideShelters;

        public ChoirmasterLevers Copy() => (ChoirmasterLevers)MemberwiseClone();

        // Throws on levers no count can keep: a beat or a telegraph that is not positive, a breath under the floor's swing or
        // not inside its count, a downbeat that cannot land before the breath, a share outside [0, 1], a hush past one.
        public void Check()
        {
            Positive(BeatSeconds, nameof(BeatSeconds));
            Positive(BeatSecondsPhaseTwo, nameof(BeatSecondsPhaseTwo));
            Positive(DownbeatTelegraph, nameof(DownbeatTelegraph));
            Positive(DownbeatRadius, nameof(DownbeatRadius));
            if (!(BreathSeconds >= BellRule.WarningSeconds) || !(BreathSecondsPhaseTwo >= BellRule.WarningSeconds))
                throw new ArgumentOutOfRangeException(nameof(BreathSeconds), "The breath is at least the floor's swing.");
            if (Downbeats < 0 || Downbeats > ChoirmasterRule.DownbeatBeats.Length)
                throw new ArgumentOutOfRangeException(nameof(Downbeats));
            for (int phase = 0; phase < 2; phase++)
            {
                float beat = phase == 0 ? BeatSeconds : BeatSecondsPhaseTwo;
                float breath = phase == 0 ? BreathSeconds : BreathSecondsPhaseTwo;
                float breathAt = ChoirmasterRule.CountBeats * beat - breath;
                if (!(breathAt > 0f))
                    throw new ArgumentOutOfRangeException(nameof(BreathSeconds), "The breath falls inside the count.");
                if (Downbeats > 0 && !(ChoirmasterRule.DownbeatBeats[Downbeats - 1] * beat + DownbeatTelegraph <= breathAt))
                    throw new ArgumentOutOfRangeException(nameof(DownbeatTelegraph), "Every downbeat lands before the breath.");
            }
            Share(DownbeatShare, nameof(DownbeatShare));
            Share(TollShare, nameof(TollShare));
            Share(TollOnNine, nameof(TollOnNine));
            Share(TollOnEnemies, nameof(TollOnEnemies));
            if (Hush < 0 || Hush > 1)
                throw new ArgumentOutOfRangeException(nameof(Hush), "At most one pillar a toll is built (docs/71 2.4's 2 is read only).");
            if (!(FeetReach >= 0f) || float.IsInfinity(FeetReach))
                throw new ArgumentOutOfRangeException(nameof(FeetReach));
            if (!(BatonRecovery >= 0f) || float.IsInfinity(BatonRecovery))
                throw new ArgumentOutOfRangeException(nameof(BatonRecovery));
            if (BatonHold < 0 || BatonHold > 2)
                throw new ArgumentOutOfRangeException(nameof(BatonHold));
        }

        private static void Positive(float value, string name)
        {
            if (!(value > 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Positive and finite.");
        }

        private static void Share(float value, string name)
        {
            if (!(value >= 0f && value <= 1f))
                throw new ArgumentOutOfRangeException(name, "A share is in [0, 1].");
        }
    }

    // Nine's count (docs/71 2.3): his clock, as WardenSlamClock is the Warden's - one frame at a time, what happened on it.
    // Seconds run from the count's start (the fight's start, then each toll). The downbeats are marked at their beats and
    // land a telegraph after the mark (fixed as it goes down); the breath begins BreathSeconds before the count's last beat
    // and the toll comes a whole breath after it began (fixed as it begins). Below half his health the beat quickens from
    // the frame it is crossed: a downbeat not yet marked is marked at its faster beat if it still lands before the breath
    // (else not that count), a breath not yet begun begins at the faster count's. The hush (phase two) is the pillar the
    // caller chose as the last wave ended (Hush), read by the next toll. Stepped by the scene (N2's NineService) and the
    // simulation alike, and frozen by the reveal (neither steps it then).
    public sealed class NineCount
    {
        public enum Step : byte
        {
            None,
            // A downbeat's ring goes down at the hero's spot.
            Marked,
            // The downbeat lands on its ring.
            Landed,
            // The breath begins: the toll is a breath away.
            Breath,
            // The toll: the caller rings the bell (BellClock.Ring).
            Toll
        }

        private readonly ChoirmasterLevers _levers;
        private int _downbeats;
        private float _landAt;
        private float _markAt;
        private float _breathAt;
        private float _tollAt;
        private bool _blown;
        private float _blowAt;

        public NineCount(ChoirmasterLevers levers = null)
        {
            _levers = (levers ?? new ChoirmasterLevers()).Copy();
            _levers.Check();
        }

        public ChoirmasterLevers Levers => _levers;
        // Seconds into the current count.
        public float Seconds { get; private set; }
        // The tolls rung so far (0 before the first).
        public int Tolls { get; private set; }
        public bool PhaseTwo { get; private set; }
        // A downbeat's ring is down (from its mark to its landing).
        public bool IsMarked { get; private set; }
        // 0 at the mark, 1 at the landing; 0 with no ring down.
        public float TelegraphProgress { get; private set; }
        public float Telegraph => _levers.DownbeatTelegraph;
        // The breath runs (from its start to the toll).
        public bool IsBreathing { get; private set; }
        // The beat this count keeps.
        public float Beat => PhaseTwo ? _levers.BeatSecondsPhaseTwo : _levers.BeatSeconds;
        // The pillar the next toll's hush silences (-1 for none).
        public int Hushed { get; private set; } = -1;

        // Seconds to the toll: a whole breath once it began, else the count's last beat.
        public float ToToll => IsBreathing ? _tollAt - Seconds : ChoirmasterRule.CountBeats * Beat - Seconds;
        // How far through the breath: 0 before it, 1 at the toll.
        public float BreathProgress => IsBreathing ? Math.Min(1f, (Seconds - _breathAt) / (_tollAt - _breathAt)) : 0f;
        // The lights lit on his chest and the dais's ring: the beat the count is on (1-9).
        public int BeatsLit => Math.Min(ChoirmasterRule.CountBeats, 1 + (int)(Seconds / Beat));

        // Whether his baton is held now: from a downbeat's mark to recovery after its landing, and from the breath to
        // recovery after the toll (ChoirmasterLevers.BatonHold drops the first, or both; research). Free before the first mark.
        public bool HoldsBatonFor(float recoverySeconds) =>
            (_levers.BatonHold >= 2 && (IsMarked || (_blown && Seconds - _blowAt < recoverySeconds))) ||
            (_levers.BatonHold >= 1 && (IsBreathing || (Tolls > 0 && Seconds < recoverySeconds)));

        // The pillar the next toll's hush silences (-1 lifts it).
        public void Hush(int pillar) => Hushed = pillar;

        public void Reset()
        {
            Seconds = 0f;
            Tolls = 0;
            PhaseTwo = false;
            IsMarked = false;
            IsBreathing = false;
            TelegraphProgress = 0f;
            Hushed = -1;
            _downbeats = 0;
            _blown = false;
        }

        // One frame of the fight; what happened on it (at most one thing a frame).
        public Step Advance(float deltaTime, bool phaseTwo)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            Seconds += deltaTime;
            if (phaseTwo)
                PhaseTwo = true;
            if (IsMarked)
            {
                TelegraphProgress = Math.Min(1f, (Seconds - _markAt) / _levers.DownbeatTelegraph);
                if (Seconds < _landAt)
                    return Step.None;
                IsMarked = false;
                TelegraphProgress = 0f;
                _blown = true;
                _blowAt = Seconds;
                return Step.Landed;
            }
            if (IsBreathing)
            {
                if (Seconds < _tollAt)
                    return Step.None;
                IsBreathing = false;
                Seconds -= _tollAt;
                Tolls++;
                _downbeats = 0;
                _blown = false;
                return Step.Toll;
            }
            float beat = Beat;
            float breath = PhaseTwo ? _levers.BreathSecondsPhaseTwo : _levers.BreathSeconds;
            float breathAt = ChoirmasterRule.CountBeats * beat - breath;
            while (_downbeats < _levers.Downbeats)
            {
                float markAt = ChoirmasterRule.DownbeatBeats[_downbeats] * beat;
                if (Seconds < markAt)
                    break;
                _downbeats++;
                if (Seconds + _levers.DownbeatTelegraph > breathAt)
                    continue;
                IsMarked = true;
                TelegraphProgress = 0f;
                _markAt = Seconds;
                _landAt = Seconds + _levers.DownbeatTelegraph;
                return Step.Marked;
            }
            if (Seconds < breathAt)
                return Step.None;
            IsBreathing = true;
            _breathAt = Seconds;
            _tollAt = Seconds + breath;
            return Step.Breath;
        }
    }
}
