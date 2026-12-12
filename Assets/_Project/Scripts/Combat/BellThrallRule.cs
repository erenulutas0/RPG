using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // The Bell Thrall, the Choir of Gears' elite at the Clapper Post (docs/72 section 2), in the Cinder Bloom's place on floor
    // 4: he walks to the hero and mauls, and on his own clock he rings - a hero within StartRange, the bell drawn back for
    // WarningSeconds, then a ring of sound running from InnerRadius to OuterRadius round him in RingSeconds. From the first of
    // the warning to the ring's end he is rooted and his maul is held. At the ring's start a hero within the inner radius is
    // read as inside and that ring never touches him; any other is struck on the first step on which the front has reached him
    // (HeroShare of his maximum, once a ring), or goes free when the ring ends short of him. The player steps in close, or
    // stays far out. Pillars do not stop it.
    //
    // Pure, no UnityEngine; the scene's NewFloorEnemyService and the foundry simulation (DescentSimulation.NewFloorEnemies.cs)
    // step the same BellThrallClock, and every float product is one body that is never inlined (docs/21's lesson).
    public static class BellThrallRule
    {
        // Seconds from his walking in to the first warning.
        public const float FirstSeconds = 2.5f; // (2-4)
        // From one ring's warning to the next's.
        public const float PeriodSeconds = 5f; // (4-7)
        public const float WarningSeconds = 1f; // (1.0-1.3)
        // The ring: from, to, in.
        public const float InnerRadius = 1.5f;
        public const float OuterRadius = 5f; // (4-5.5)
        public const float RingSeconds = .8f;
        // The struck hero's loss, a share of his maximum health, once a ring.
        public const float HeroShare = .12f; // (0.07-0.12)
        // He begins a warning only with the hero within this.
        public const float StartRange = 7f;

        // The front's distance from him, into seconds after the ring's start: inner at 0, outer at seconds and past it.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float Front(float into, float inner, float outer, float seconds)
        {
            if (into <= 0f)
                return inner;
            if (into >= seconds)
                return outer;
            float share = (float)(into / seconds);
            return (float)(inner + (float)((float)(outer - inner) * share));
        }

        // Whether a hero at a squared distance stands within a radius of him, its edge included: inside as the ring starts
        // (InnerRadius), near enough for a warning (StartRange), or reached by the front.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Within(float distanceSquared, float radius) => distanceSquared <= (float)(radius * radius);

        // The struck hero's loss: share of his maximum health.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float HeroDamage(float maximumHealth, float share) => (float)(maximumHealth * share);
    }

    // The Thrall's numbers, the rule's by default; the simulation sweeps them, the scene plays the defaults.
    public sealed class BellThrallLevers
    {
        public float FirstSeconds = BellThrallRule.FirstSeconds;
        public float PeriodSeconds = BellThrallRule.PeriodSeconds;
        public float WarningSeconds = BellThrallRule.WarningSeconds;
        public float InnerRadius = BellThrallRule.InnerRadius;
        public float OuterRadius = BellThrallRule.OuterRadius;
        public float RingSeconds = BellThrallRule.RingSeconds;
        public float HeroShare = BellThrallRule.HeroShare;
        public float StartRange = BellThrallRule.StartRange;

        public BellThrallLevers Copy() => (BellThrallLevers)MemberwiseClone();

        // Throws on levers no ring can keep: a time or a radius that is not positive, a ring that does not run outward, a
        // period that does not hold its warning and its ring, a share outside [0, 1].
        public void Check()
        {
            if (!(FirstSeconds >= 0f) || float.IsInfinity(FirstSeconds))
                throw new ArgumentOutOfRangeException(nameof(FirstSeconds));
            Positive(WarningSeconds, nameof(WarningSeconds));
            Positive(RingSeconds, nameof(RingSeconds));
            Positive(StartRange, nameof(StartRange));
            if (!(InnerRadius >= 0f) || !(OuterRadius > InnerRadius) || float.IsInfinity(OuterRadius))
                throw new ArgumentOutOfRangeException(nameof(OuterRadius), "The ring runs outward.");
            if (!(PeriodSeconds >= (float)(WarningSeconds + RingSeconds)) || float.IsInfinity(PeriodSeconds))
                throw new ArgumentOutOfRangeException(nameof(PeriodSeconds), "The period holds its warning and its ring.");
            if (!(HeroShare >= 0f && HeroShare <= 1f))
                throw new ArgumentOutOfRangeException(nameof(HeroShare), "A share is in [0, 1].");
        }

        private static void Positive(float value, string name)
        {
            if (!(value > 0f) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Positive and finite.");
        }
    }

    // One Thrall's clock. Its caller steps it once a running frame from the frame after he walked in (the Bloom's way), never
    // while the encounter holds, with the hero's squared distance from him (ArenaFloor.FloorDistanceSquared) as both stand on
    // that frame; what happened on it is the answer. He falls: the ring and the warning go with him (the caller drops them).
    public sealed class BellThrallClock
    {
        public enum Step : byte
        {
            None,
            // The bell is drawn back: the warning's two circles.
            Warned,
            // The ring leaves him: the front at the inner radius, the hero read as inside or not.
            Rang,
            // The front has reached the hero: the caller pays BellThrallRule.HeroDamage(maximum, Levers.HeroShare).
            Struck,
            // The ring has reached its outer radius without striking on this step: it is gone on the next.
            Ended
        }

        private enum Phase : byte
        {
            Waiting,
            Warning,
            Ringing
        }

        private readonly BellThrallLevers _levers;
        private Phase _phase;
        private float _toNext;
        private float _into;
        private bool _ringDone;

        public BellThrallClock(BellThrallLevers levers = null)
        {
            _levers = (levers ?? new BellThrallLevers()).Copy();
            _levers.Check();
            Reset();
        }

        public BellThrallLevers Levers => _levers;
        // The bell is drawn back (ring-0); 0 as it begins, 1 as the ring leaves.
        public bool IsWarning => _phase == Phase.Warning;
        public float WarningProgress => IsWarning ? Math.Min(1f, (float)(_into / _levers.WarningSeconds)) : 0f;
        // The ring runs (ring-1), its last frame at the outer radius included.
        public bool IsRinging => _phase == Phase.Ringing;
        // The front's distance from him now, -1 with no ring running.
        public float Front => IsRinging
            ? BellThrallRule.Front(_into, _levers.InnerRadius, _levers.OuterRadius, _levers.RingSeconds)
            : -1f;
        // 0 as the ring starts, 1 as it ends; 0 with none.
        public float RingProgress => IsRinging ? Math.Min(1f, (float)(_into / _levers.RingSeconds)) : 0f;
        // Through the warning and the ring he neither walks nor mauls.
        public bool IsRooted => _phase != Phase.Waiting;
        public bool HoldsWeapon => IsRooted;
        // This ring has nothing more to do with the hero: he was inside as it started, or it struck him.
        public bool RingSpent { get; private set; }
        // ...because he was inside as it started.
        public bool WasInside { get; private set; }
        // The warnings begun so far.
        public int Rings { get; private set; }
        // Seconds to the warning's end, infinity with none: what a pilot races.
        public float ToRing => IsWarning ? Math.Max(0f, _levers.WarningSeconds - _into) : float.PositiveInfinity;

        // His walking speed now, from his own (EncounterController.SetWalkShare with 1, PackMotion.SetSpeed with his walk).
        public float Speed(float speed) => IsRooted ? 0f : speed;

        // A body back on the floor: its first ring FirstSeconds away.
        public void Reset()
        {
            _phase = Phase.Waiting;
            _toNext = _levers.FirstSeconds;
            _into = 0f;
            _ringDone = false;
            RingSpent = false;
            WasInside = false;
            Rings = 0;
        }

        // One running frame. heldBack: he begins no warning on it (the great bell swings, docs/72 section 2); a warning or a
        // ring already begun runs on.
        public Step Advance(float deltaTime, float heroDistanceSquared, bool heldBack = false)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (float.IsNaN(heroDistanceSquared) || heroDistanceSquared < 0f)
                throw new ArgumentOutOfRangeException(nameof(heroDistanceSquared));
            _toNext -= deltaTime;
            switch (_phase)
            {
                case Phase.Warning:
                    _into += deltaTime;
                    if (_into < _levers.WarningSeconds)
                        return Step.None;
                    _phase = Phase.Ringing;
                    _into = 0f;
                    _ringDone = false;
                    WasInside = BellThrallRule.Within(heroDistanceSquared, _levers.InnerRadius);
                    RingSpent = WasInside;
                    return Step.Rang;
                case Phase.Ringing:
                    if (_ringDone)
                    {
                        _phase = Phase.Waiting;
                        _into = 0f;
                        RingSpent = false;
                        WasInside = false;
                        break;
                    }
                    _into += deltaTime;
                    _ringDone = _into >= _levers.RingSeconds;
                    if (!RingSpent && BellThrallRule.Within(heroDistanceSquared, Front))
                    {
                        RingSpent = true;
                        return Step.Struck;
                    }
                    return _ringDone ? Step.Ended : Step.None;
            }
            if (_toNext > 0f || heldBack || !BellThrallRule.Within(heroDistanceSquared, _levers.StartRange))
                return Step.None;
            _phase = Phase.Warning;
            _into = 0f;
            _toNext = _levers.PeriodSeconds;
            Rings++;
            return Step.Warned;
        }
    }
}
