using System;
using System.Runtime.CompilerServices;
using Cryptforge.Art;

namespace Cryptforge.Combat
{
    // The Lens Stalker, the Ashen Observatory's elite at the Telescope Post (docs/72 section 5), in the Cinder Bloom's place on
    // floor 5. He walks toward the hero until within StandRange, stands, and walks on past WalkRange. Every SpotEvery seconds,
    // with the hero within SpotRange, he burns the hero's spot: a circle of SpotRadius where the hero stands, burning
    // SpotWarning later for SpotShare of its maximum health if it still stands inside - the Astronomer's sun spot in small.
    // Once, the first time the hero stands within LeapRange of him and he is not focusing, he leaps away: CrouchSeconds
    // crouched, FlightSeconds in the air to LeapTarget's point; his next spot waits AfterLeapSeconds once he lands. Focusing,
    // crouched or in the air he is rooted and his kick is held; in the air he can be struck as ever. The player keeps moving,
    // and climbs to him.
    //
    // Pure, no UnityEngine; the scene's NewFloorEnemyService and the foundry simulation (DescentSimulation.NewFloorEnemies.cs)
    // step the same LensStalkerClock, and every float product is one body that is never inlined (docs/21's lesson).
    public static class LensStalkerRule
    {
        public const float StandRange = 7f; // (6-8)
        public const float WalkRange = 9f;
        public const float SpotEvery = 4.5f; // (4-6)
        public const float FirstSpotSeconds = 2f;
        public const float SpotRange = 11f;
        public const float SpotRadius = 1.2f;
        public const float SpotWarning = 1f; // (1.0-1.2)
        public const float SpotShare = .1f; // (0.07-0.12)
        public const float LeapRange = 3f;
        public const float CrouchSeconds = .35f;
        public const float FlightSeconds = .45f;
        public const float LeapDistance = 6f; // (5-7)
        public const int LeapBearings = 16;
        public const float AfterLeapSeconds = 1.5f;

        // Whether the hero at a squared distance is within range, its edge included.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Within(float distanceSquared, float range) => distanceSquared <= (float)(range * range);

        // Whether (x, y) stands in a spot of radius centred at (spotX, spotY), its edge included.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool InSpot(float x, float y, float spotX, float spotY, float radius) =>
            ArenaFloor.FloorDistanceSquared(x, y, spotX, spotY) <= (float)(radius * radius);

        // The burnt hero's loss: share of its maximum health.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float SpotDamage(float maximumHealth, float share) => (float)(maximumHealth * share);

        // A point of the flight, share of the way along the straight line; at 1 the landing itself, bit for bit.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float Along(float from, float to, float share)
        {
            if (share <= 0f)
                return from;
            if (share >= 1f)
                return to;
            return (float)(from + (float)((float)(to - from) * share));
        }

        // The bearing-th of the LeapBearings points distance from the hero, counter-clockwise from the floor's +x
        // (AstronomerRule's table: no trigonometry).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void LeapPoint(float heroX, float heroY, float distance, int bearing, out float x, out float y)
        {
            int tenths = bearing * (AstronomerRule.TurnTenths / LeapBearings);
            x = (float)(heroX + (float)(AstronomerRule.BeamUnitX(tenths) * distance));
            y = (float)(heroY + (float)(AstronomerRule.BeamUnitY(tenths) * distance));
        }

        // Where he leaps to from the hero at (heroX, heroY): of LeapPoint's points, one he can stand on (OpenMap.Contains
        // with the pack's margin) that is not cut off from the hero, on the highest level, then farthest from the hero by its
        // walk (OpenMapNav's field: in a straight line all sixteen lie at the one distance), then the lowest bearing. The
        // bearing, or -1 for none. With no map the floor is open ground: the first point.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int LeapTarget(OpenMap map, float heroX, float heroY, float distance, out float x, out float y)
        {
            if (float.IsNaN(heroX) || float.IsNaN(heroY) || float.IsInfinity(heroX) || float.IsInfinity(heroY))
                throw new ArgumentOutOfRangeException(nameof(heroX));
            x = y = 0f;
            if (map == null)
            {
                LeapPoint(heroX, heroY, distance, 0, out x, out y);
                return 0;
            }
            int best = -1, farthest = 0;
            float highest = 0f;
            for (int k = 0; k < LeapBearings; k++)
            {
                LeapPoint(heroX, heroY, distance, k, out float px, out float py);
                if (!map.Contains(px, py, HeroMotion.EdgeMargin))
                    continue;
                int walk = map.Nav.PathCost(px, py, heroX, heroY);
                if (walk == OpenMapField.Unreached)
                    continue;
                float level = map.Level(px, py);
                if (best >= 0 && !(level > highest || (level == highest && walk > farthest)))
                    continue;
                best = k;
                highest = level;
                farthest = walk;
                x = px;
                y = py;
            }
            return best;
        }
    }

    // The Stalker's numbers, the rule's by default; the simulation sweeps them, the scene plays the defaults.
    public sealed class LensStalkerLevers
    {
        public float StandRange = LensStalkerRule.StandRange;
        public float WalkRange = LensStalkerRule.WalkRange;
        public float SpotEvery = LensStalkerRule.SpotEvery;
        public float FirstSpotSeconds = LensStalkerRule.FirstSpotSeconds;
        public float SpotRange = LensStalkerRule.SpotRange;
        public float SpotRadius = LensStalkerRule.SpotRadius;
        public float SpotWarning = LensStalkerRule.SpotWarning;
        public float SpotShare = LensStalkerRule.SpotShare;
        public float LeapRange = LensStalkerRule.LeapRange;
        public float CrouchSeconds = LensStalkerRule.CrouchSeconds;
        public float FlightSeconds = LensStalkerRule.FlightSeconds;
        public float LeapDistance = LensStalkerRule.LeapDistance;
        public float AfterLeapSeconds = LensStalkerRule.AfterLeapSeconds;
        // Research: the leap itself (off, he never leaps).
        public bool Leaps = true;

        public LensStalkerLevers Copy() => (LensStalkerLevers)MemberwiseClone();

        public void Check()
        {
            Positive(StandRange, nameof(StandRange));
            if (!(WalkRange >= StandRange) || float.IsInfinity(WalkRange))
                throw new ArgumentOutOfRangeException(nameof(WalkRange), "He walks on past where he stands.");
            Positive(SpotWarning, nameof(SpotWarning));
            if (!(SpotEvery >= SpotWarning) || float.IsInfinity(SpotEvery))
                throw new ArgumentOutOfRangeException(nameof(SpotEvery), "The spot's beat holds its warning.");
            NotNegative(FirstSpotSeconds, nameof(FirstSpotSeconds));
            Positive(SpotRange, nameof(SpotRange));
            Positive(SpotRadius, nameof(SpotRadius));
            if (!(SpotShare >= 0f && SpotShare <= 1f))
                throw new ArgumentOutOfRangeException(nameof(SpotShare), "A share is in [0, 1].");
            NotNegative(LeapRange, nameof(LeapRange));
            NotNegative(CrouchSeconds, nameof(CrouchSeconds));
            Positive(FlightSeconds, nameof(FlightSeconds));
            Positive(LeapDistance, nameof(LeapDistance));
            NotNegative(AfterLeapSeconds, nameof(AfterLeapSeconds));
        }

        private static void Positive(float value, string name)
        {
            if (!(value > 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Positive and finite.");
        }

        private static void NotNegative(float value, string name)
        {
            if (!(value >= 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name);
        }
    }

    public enum LensStalkerLeap : byte
    {
        // On his feet (before the leap, after it, or with it spent).
        None,
        // Crouched (leap-0).
        Crouch,
        // In the air (leap-1).
        Air
    }

    // One Stalker's clock, stepped once a running frame from the frame after he walked in, never while the encounter holds,
    // with where he and the hero stand on that frame. Through the flight the caller flies his body to (AirX, AirY):
    // PackMotion.SetFlying(i, true) on TookOff, Place(i, AirX, AirY) each frame, and on Landed SetFlying(i, false) and
    // Place(i, ToX, ToY). He falls: a spot still filling goes with him (the caller drops it).
    public sealed class LensStalkerClock
    {
        public enum Step : byte
        {
            None,
            // A spot goes down at (SpotX, SpotY).
            Focused,
            // The spot burnt and the hero was out of it.
            Burnt,
            // The spot burnt with the hero in it: the caller pays LensStalkerRule.SpotDamage(maximum, Levers.SpotShare).
            Struck,
            // He crouches for the leap to (ToX, ToY).
            Crouched,
            // He is in the air.
            TookOff,
            // He stands at (ToX, ToY).
            Landed,
            // The hero reached him and no point would hold him: he stays, the leap is spent.
            LeapSpent
        }

        private readonly LensStalkerLevers _levers;
        private float _toSpot;
        private float _into;

        public LensStalkerClock(LensStalkerLevers levers = null)
        {
            _levers = (levers ?? new LensStalkerLevers()).Copy();
            _levers.Check();
            Reset();
        }

        public LensStalkerLevers Levers => _levers;
        // He stands off: the hero came within StandRange and is not past WalkRange.
        public bool IsStanding { get; private set; }
        // A spot is filling, where, for how long, and how far: 0 as it goes down, 1 as it burns.
        public bool IsFocusing { get; private set; }
        public float SpotX { get; private set; }
        public float SpotY { get; private set; }
        public float SpotAge { get; private set; }
        public float SpotProgress => IsFocusing ? Math.Min(1f, (float)(SpotAge / _levers.SpotWarning)) : 0f;
        // Seconds until the spot burns, infinity with none down.
        public float SpotLandsIn => IsFocusing ? Math.Max(0f, _levers.SpotWarning - SpotAge) : float.PositiveInfinity;
        public int Spots { get; private set; }
        // The leap: its phase, how far through it (0-1 within the phase), from, to, and where the flight has him now.
        public LensStalkerLeap Leap { get; private set; }
        public float LeapProgress => Leap == LensStalkerLeap.None ? 0f
            : Leap == LensStalkerLeap.Crouch
                ? _levers.CrouchSeconds > 0f ? Math.Min(1f, (float)(_into / _levers.CrouchSeconds)) : 1f
                : Math.Min(1f, (float)(_into / _levers.FlightSeconds));
        public bool HasLeapt { get; private set; }
        public float FromX { get; private set; }
        public float FromY { get; private set; }
        public float ToX { get; private set; }
        public float ToY { get; private set; }
        public float AirX => LensStalkerRule.Along(FromX, ToX, Leap == LensStalkerLeap.Air ? LeapProgress : 0f);
        public float AirY => LensStalkerRule.Along(FromY, ToY, Leap == LensStalkerLeap.Air ? LeapProgress : 0f);
        // Focusing, crouched or in the air he neither walks nor kicks.
        public bool IsRooted => IsFocusing || Leap != LensStalkerLeap.None;
        public bool HoldsWeapon => IsRooted;

        // His walking speed now, from his own: none while rooted or standing off.
        public float Speed(float speed) => IsRooted || IsStanding ? 0f : speed;

        public void Reset()
        {
            _toSpot = _levers.FirstSpotSeconds;
            _into = 0f;
            IsStanding = false;
            IsFocusing = false;
            SpotX = SpotY = SpotAge = 0f;
            Spots = 0;
            Leap = LensStalkerLeap.None;
            HasLeapt = false;
            FromX = FromY = ToX = ToY = 0f;
        }

        // One running frame: he at (x, y), the hero at (heroX, heroY), on map (null: open ground). What happened on it, at most
        // one thing.
        public Step Advance(float deltaTime, float x, float y, float heroX, float heroY, OpenMap map)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(heroX) || float.IsNaN(heroY))
                throw new ArgumentOutOfRangeException(nameof(x));
            _toSpot -= deltaTime;
            if (Leap == LensStalkerLeap.Crouch)
            {
                _into += deltaTime;
                if (_into < _levers.CrouchSeconds)
                    return Step.None;
                Leap = LensStalkerLeap.Air;
                _into = 0f;
                return Step.TookOff;
            }
            if (Leap == LensStalkerLeap.Air)
            {
                _into += deltaTime;
                if (_into < _levers.FlightSeconds)
                    return Step.None;
                Leap = LensStalkerLeap.None;
                _into = 0f;
                IsStanding = false;
                _toSpot = Math.Max(_toSpot, _levers.AfterLeapSeconds);
                return Step.Landed;
            }
            if (IsFocusing)
            {
                SpotAge += deltaTime;
                if (SpotAge < _levers.SpotWarning)
                    return Step.None;
                IsFocusing = false;
                return LensStalkerRule.InSpot(heroX, heroY, SpotX, SpotY, _levers.SpotRadius) ? Step.Struck : Step.Burnt;
            }
            float away = ArenaFloor.FloorDistanceSquared(heroX, heroY, x, y);
            IsStanding = LensStalkerRule.Within(away, IsStanding ? _levers.WalkRange : _levers.StandRange);
            if (_levers.Leaps && !HasLeapt && LensStalkerRule.Within(away, _levers.LeapRange))
            {
                HasLeapt = true;
                if (LensStalkerRule.LeapTarget(map, heroX, heroY, _levers.LeapDistance, out float toX, out float toY) < 0)
                    return Step.LeapSpent;
                FromX = x;
                FromY = y;
                ToX = toX;
                ToY = toY;
                Leap = LensStalkerLeap.Crouch;
                _into = 0f;
                return Step.Crouched;
            }
            if (_toSpot > 0f || !LensStalkerRule.Within(away, _levers.SpotRange))
                return Step.None;
            IsFocusing = true;
            SpotX = heroX;
            SpotY = heroY;
            SpotAge = 0f;
            Spots++;
            _toSpot = _levers.SpotEvery;
            return Step.Focused;
        }
    }
}
