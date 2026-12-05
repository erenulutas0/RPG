using System;

namespace Cryptforge.Combat
{
    // docs/62 section 13: the jump's double tap on the floating stick's field (the owner's answer 4A), told apart from the
    // walk's own touches by JumpRule's numbers. A tap is a press released within JumpRule.TapSeconds that never strays more
    // than JumpRule.TapSlopDp from where it landed; the second must press within JumpRule.GapSeconds of the first's release
    // and JumpRule.PressReachDp of the first's press, then hold still through JumpRule.StabilitySeconds - the jump launches
    // once at that window's end, or at a release within it. Held on, the second press is the stick (HeroMovementInput's, which
    // took it as it landed), and its release launches nothing more.
    //   Anything else drops what is pending: a drag past the slop (a walk), a second finger down at once (two thumbs, or two
    // quick sticks set apart), a press on the HUD (a skill's button), and the caller's Cancel - a card choice, the pause, the
    // scene going. A press refused by the jump itself (no charge waiting) is not kept for later: the recogniser only says when
    // a double tap has been read.
    //   Pure: the caller hands it every touch with the frame's unscaled time in seconds and its place in dp (JumpRule.
    // PixelsPerDp), calls Tick once a frame before the frame's touches, and launches the jump when Tick or a release says so.
    public sealed class DoubleTapRecognizer
    {
        public enum Stage
        {
            // Nothing pending.
            Idle = 0,
            // A press that may be the first tap.
            FirstDown = 1,
            // The first tap read; waiting for the second press.
            FirstUp = 2,
            // The second press, in its stability window.
            SecondDown = 3
        }

        // The mouse in the Editor, as a finger.
        public const int MouseFinger = -1;
        private const int NoFinger = int.MinValue;
        private const int MaxFingers = 10;
        private const float Slack = 1e-4f;

        // Every finger down now, the HUD's among them: a sequence reads only while its own finger is the one down.
        private readonly int[] _down = new int[MaxFingers];
        private int _downCount;
        // The press being read: its finger, its time and place, and the farthest it has strayed from that place.
        private int _finger = NoFinger;
        private float _pressAt;
        private float _pressX;
        private float _pressY;
        private float _travel;
        // The first tap: when it lifted and where it had pressed.
        private float _firstUpAt;
        private float _firstX;
        private float _firstY;

        public Stage State { get; private set; }
        public bool IsPending => State != Stage.Idle;
        public int FingersDown => _downCount;
        // Double taps read to their launch, and sequences a drag, a second finger, the HUD or Cancel dropped.
        public int Recognised { get; private set; }
        public int Dropped { get; private set; }

        // A finger pressed at (x, y), in dp; overUi: on the HUD (a skill's button), where the stick never goes.
        public void Press(int finger, float seconds, float x, float y, bool overUi)
        {
            Check(seconds, x, y);
            Add(finger);
            if (overUi || _downCount > 1)
            {
                Drop();
                return;
            }
            Expire(seconds);
            if (State == Stage.FirstUp && Distance(x, y, _firstX, _firstY) <= JumpRule.PressReachDp)
                Begin(Stage.SecondDown, finger, seconds, x, y);
            else
                Begin(Stage.FirstDown, finger, seconds, x, y);
        }

        // A finger down moved to (x, y), or stood there.
        public void Move(int finger, float seconds, float x, float y)
        {
            Check(seconds, x, y);
            if (finger != _finger || (State != Stage.FirstDown && State != Stage.SecondDown))
                return;
            Stray(x, y);
            if (_travel > JumpRule.TapSlopDp)
                Drop();
        }

        // A finger lifted at (x, y): true when it was the second press lifting still within its slop - launch now (a release
        // before the window's end; Tick launches one held through it).
        public bool Release(int finger, float seconds, float x, float y)
        {
            Check(seconds, x, y);
            Remove(finger);
            if (finger != _finger || (State != Stage.FirstDown && State != Stage.SecondDown))
                return false;
            Stray(x, y);
            if (State == Stage.FirstDown)
            {
                if (_travel <= JumpRule.TapSlopDp && seconds - _pressAt <= JumpRule.TapSeconds + Slack)
                {
                    State = Stage.FirstUp;
                    _firstUpAt = seconds;
                    _firstX = _pressX;
                    _firstY = _pressY;
                }
                else
                    State = Stage.Idle;
                return false;
            }
            if (_travel > JumpRule.TapSlopDp)
            {
                Drop();
                return false;
            }
            State = Stage.Idle;
            Recognised++;
            return true;
        }

        // A touch the system cancelled: its finger is gone, and it was no tap.
        public void Lift(int finger)
        {
            Remove(finger);
            if (finger == _finger && (State == Stage.FirstDown || State == Stage.SecondDown))
                Drop();
        }

        // Once a frame, before its touches: a press held too long for a tap and a gap too long for a second are let go, and
        // true when the second press has held still through its window - launch now; its finger walks on as the stick.
        public bool Tick(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            Expire(seconds);
            if (State != Stage.SecondDown || seconds - _pressAt < JumpRule.StabilitySeconds - Slack)
                return false;
            State = Stage.Idle;
            Recognised++;
            return true;
        }

        // Whatever is pending is dropped (a HUD press, a choice, the pause); the fingers down stay counted.
        public void Cancel() => Drop();

        // Everything forgotten, the fingers down too: the stick was switched off, and they may lift unseen.
        public void Forget()
        {
            State = Stage.Idle;
            _finger = NoFinger;
            _downCount = 0;
        }

        private void Expire(float seconds)
        {
            if (State == Stage.FirstDown && seconds - _pressAt > JumpRule.TapSeconds + Slack)
                State = Stage.Idle;
            else if (State == Stage.FirstUp && seconds - _firstUpAt > JumpRule.GapSeconds + Slack)
                State = Stage.Idle;
        }

        private void Begin(Stage stage, int finger, float seconds, float x, float y)
        {
            State = stage;
            _finger = finger;
            _pressAt = seconds;
            _pressX = x;
            _pressY = y;
            _travel = 0f;
        }

        private void Drop()
        {
            if (State == Stage.Idle)
                return;
            State = Stage.Idle;
            Dropped++;
        }

        private void Stray(float x, float y) => _travel = Math.Max(_travel, Distance(x, y, _pressX, _pressY));

        private void Add(int finger)
        {
            for (int i = 0; i < _downCount; i++)
            {
                if (_down[i] == finger)
                    return;
            }
            if (_downCount < MaxFingers)
                _down[_downCount++] = finger;
        }

        private void Remove(int finger)
        {
            for (int i = 0; i < _downCount; i++)
            {
                if (_down[i] != finger)
                    continue;
                _down[i] = _down[--_downCount];
                return;
            }
        }

        private static float Distance(float x, float y, float tx, float ty)
        {
            float dx = tx - x;
            float dy = ty - y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private static void Check(float seconds, float x, float y)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds))
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
                throw new ArgumentOutOfRangeException(nameof(x));
        }
    }
}
