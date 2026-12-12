using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // The Husher, the Choir of Gears' horde's own (docs/72 section 3): now and then the horde's next Grunt walks in as one - one
    // at a time, the first FirstSeconds into the floor's clock, the next NextSeconds after the last fell or left, never at the
    // gate (Choirmaster Nine hushes his own pillar). With the hero within HeroRange and a pillar's face within PillarRange of
    // him he stops and puts that pillar's shadow out, HushSeconds standing there; to the great bell it then gives no shelter
    // while he lives and stays - BellRule.ShelteringPillar with the pillar skipped, Nine's path. The shadow comes back when he
    // falls or leaves, or when he walks on: the hero past LeaveRange. A pillar put out after the great bell began to swing
    // counts only from the next toll (TollHush): a hero already standing in its shadow is never betrayed. The player kills
    // him, or takes another pillar.
    //
    // Pure, no UnityEngine; the scene's NewFloorEnemyService and the foundry simulation (DescentSimulation.NewFloorEnemies.cs)
    // step the same HusherClock and TollHush.
    public static class HusherRule
    {
        // When he is due (the floor's clock, the bell's: held while a choice is open or a reveal holds).
        public const float FirstSeconds = 30f; // (20-60)
        public const float NextSeconds = 20f; // (15-30)
        // He stops with the hero within this of him...
        public const float HeroRange = 9f;
        // ...and a pillar's face within this; he walks on once the hero is past LeaveRange.
        public const float PillarRange = 3.5f; // (2.5-5)
        public const float LeaveRange = 12f;
        // The hush rises (hush-0) this long, then the shadow is out (hush-1).
        public const float HushSeconds = .8f;
        // His body against the Grunt's whose place he takes.
        public const float HealthScale = 1f; // (0.6-1.5)
        public const float DamageScale = .5f;
        // Half a pillar's side: the Choir's are three cells square (ChoirOfGearsLayout.PillarSide), their faces on the axes.
        public const float PillarHalfSide = 1.5f;

        // Whether the horde's next Grunt walks in as the Husher: none stands, the gate is not open, the floor's clock is past
        // the first's time, and past NextSeconds since the last one fell or left (lastGoneAt on the same clock; NaN with none
        // yet). Read at the spawn.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool IsDue(float floorSeconds, bool oneStands, bool atGate, float lastGoneAt,
            float firstSeconds = FirstSeconds, float nextSeconds = NextSeconds)
        {
            if (float.IsNaN(floorSeconds))
                throw new ArgumentOutOfRangeException(nameof(floorSeconds));
            if (oneStands || atGate || floorSeconds < firstSeconds)
                return false;
            return float.IsNaN(lastGoneAt) || (float)(floorSeconds - lastGoneAt) >= nextSeconds;
        }

        // The squared distance from a floor point to a pillar's face (0 on it or inside): a square of PillarHalfSide on the
        // map's axes round the pillar's centre. In doubles, one body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static double FaceDistanceSquared(BellHall hall, int pillar, float x, float y)
        {
            double dx = Math.Max(0.0, Math.Abs(x - (double)hall.PillarX(pillar)) - PillarHalfSide);
            double dy = Math.Max(0.0, Math.Abs(y - (double)hall.PillarY(pillar)) - PillarHalfSide);
            return dx * dx + dy * dy;
        }

        // The pillar he would put out where he stands: the one whose face is nearest, ties to the lower index, if it lies
        // within range (its edge included); -1 for none.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int PillarNear(BellHall hall, float x, float y, float range = PillarRange)
        {
            if (hall == null)
                throw new ArgumentNullException(nameof(hall));
            if (float.IsNaN(x) || float.IsNaN(y))
                throw new ArgumentOutOfRangeException(nameof(x));
            int best = -1;
            double nearest = double.PositiveInfinity;
            for (int k = 0; k < hall.PillarCount; k++)
            {
                double d = FaceDistanceSquared(hall, k, x, y);
                if (d >= nearest)
                    continue;
                nearest = d;
                best = k;
            }
            return nearest <= (double)range * range ? best : -1;
        }

        // Whether the hero at a squared distance is within range of him, its edge included.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Within(float distanceSquared, float range) => distanceSquared <= (float)(range * range);

        // His health or damage from the Grunt's whose place he takes.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float Scaled(float value, float scale) => (float)(value * scale);
    }

    // The Husher's numbers, the rule's by default; the simulation sweeps them, the scene plays the defaults.
    public sealed class HusherLevers
    {
        public float FirstSeconds = HusherRule.FirstSeconds;
        public float NextSeconds = HusherRule.NextSeconds;
        public float HeroRange = HusherRule.HeroRange;
        public float PillarRange = HusherRule.PillarRange;
        public float LeaveRange = HusherRule.LeaveRange;
        public float HushSeconds = HusherRule.HushSeconds;
        public float HealthScale = HusherRule.HealthScale;
        public float DamageScale = HusherRule.DamageScale;

        public HusherLevers Copy() => (HusherLevers)MemberwiseClone();

        public void Check()
        {
            NotNegative(FirstSeconds, nameof(FirstSeconds));
            NotNegative(NextSeconds, nameof(NextSeconds));
            NotNegative(HeroRange, nameof(HeroRange));
            NotNegative(PillarRange, nameof(PillarRange));
            NotNegative(HushSeconds, nameof(HushSeconds));
            NotNegative(DamageScale, nameof(DamageScale));
            if (!(LeaveRange >= HeroRange) || float.IsInfinity(LeaveRange))
                throw new ArgumentOutOfRangeException(nameof(LeaveRange), "He walks on past where he stops.");
            if (!(HealthScale > 0f) || float.IsInfinity(HealthScale))
                throw new ArgumentOutOfRangeException(nameof(HealthScale));
        }

        private static void NotNegative(float value, string name)
        {
            if (!(value >= 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name);
        }
    }

    // One Husher's clock, stepped once a running frame from the frame after he walked in, never while the encounter holds, with
    // where he and the hero stand on that frame. He falls or leaves: the caller drops the clock, and with it his pillar.
    public sealed class HusherClock
    {
        public enum Step : byte
        {
            None,
            // He has stopped by Pillar: the hush rises.
            Stopped,
            // The pillar's shadow is out.
            Hushed,
            // He walks on: the shadow, if it was out, is back.
            Left
        }

        private readonly HusherLevers _levers;
        private float _into;

        public HusherClock(HusherLevers levers = null)
        {
            _levers = (levers ?? new HusherLevers()).Copy();
            _levers.Check();
        }

        public HusherLevers Levers => _levers;
        // The pillar he stands by, from his stop until he walks on (hush-0 and hush-1 are drawn at it); -1 walking.
        public int Pillar { get; private set; } = -1;
        // He stands by his pillar, his weapon held.
        public bool IsStopped => Pillar >= 0;
        // The hush rises (hush-0), and its progress: 0 as he stops, 1 as the shadow goes out and while it is out.
        public bool IsRising => IsStopped && !IsHushing;
        public float HushProgress =>
            !IsStopped ? 0f : IsHushing || !(_levers.HushSeconds > 0f) ? 1f : Math.Min(1f, (float)(_into / _levers.HushSeconds));
        // The shadow is out (hush-1), and whose: what TollHush.Read takes each frame, -1 for none.
        public bool IsHushing { get; private set; }
        public int HushedPillar => IsHushing ? Pillar : -1;
        public bool IsRooted => IsStopped;
        public bool HoldsWeapon => IsStopped;

        // His walking speed now, from his own.
        public float Speed(float speed) => IsStopped ? 0f : speed;

        public void Reset()
        {
            Pillar = -1;
            IsHushing = false;
            _into = 0f;
        }

        // One running frame: he at (x, y), the hero at (heroX, heroY). quiet: he stops by no pillar and lets his own go (the
        // bell is Choirmaster Nine's, BellClock.Conducted).
        public Step Advance(float deltaTime, BellHall hall, float x, float y, float heroX, float heroY, bool quiet = false)
        {
            if (hall == null)
                throw new ArgumentNullException(nameof(hall));
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(heroX) || float.IsNaN(heroY))
                throw new ArgumentOutOfRangeException(nameof(x));
            float away = ArenaFloor.FloorDistanceSquared(heroX, heroY, x, y);
            if (IsStopped)
            {
                if (quiet || !HusherRule.Within(away, _levers.LeaveRange))
                {
                    Reset();
                    return Step.Left;
                }
                if (IsHushing)
                    return Step.None;
                _into += deltaTime;
                if (_into < _levers.HushSeconds)
                    return Step.None;
                IsHushing = true;
                return Step.Hushed;
            }
            if (quiet || !HusherRule.Within(away, _levers.HeroRange))
                return Step.None;
            int pillar = HusherRule.PillarNear(hall, x, y, _levers.PillarRange);
            if (pillar < 0)
                return Step.None;
            Pillar = pillar;
            _into = 0f;
            return Step.Stopped;
        }
    }

    // Which pillar gives no shelter from the great bell's next or running toll. It is the Husher's while the bell hangs still;
    // as the bell begins to swing the pillar out then is the toll's, and one put out later counts only from the next toll. A
    // shadow that comes back (he falls, or walks on) is back at once, for this toll too. One a floor, read once a frame right
    // after BellClock.Step, before the front is asked about anybody (BellClock.Strikes with Pillar).
    public sealed class TollHush
    {
        private bool _tolling;

        // The pillar whose shadow shelters nobody from this toll (what the wave skips, what a pilot or the lit shadows read
        // while the bell swings or its wave runs; between tolls, the one out now); -1 for none.
        public int Pillar { get; private set; } = -1;

        public void Reset()
        {
            _tolling = false;
            Pillar = -1;
        }

        public int Read(BellClock bell, int hushedPillar)
        {
            if (bell == null)
                throw new ArgumentNullException(nameof(bell));
            bool tolling = bell.IsWarning || bell.WaveRunning;
            if (!tolling || !_tolling)
                Pillar = hushedPillar;
            else if (Pillar != hushedPillar)
                Pillar = -1;
            _tolling = tolling;
            return Pillar;
        }
    }
}
