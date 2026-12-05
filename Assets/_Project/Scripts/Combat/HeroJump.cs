using System;
using System.Runtime.CompilerServices;
using Cryptforge.Art;

namespace Cryptforge.Combat
{
    // Where a jump was pressed from (the jump's and jump_refused's "from").
    public enum JumpSource
    {
        DoubleTap = 0,
        // development/jump-button.txt's button (JumpButtonView).
        Button = 1
    }

    // Why a press did not jump (jump_refused's reason): no charge waits (a press then is dropped, never queued), the hero is
    // already in the air (this jump, or a pad's leap), the Outworks phase is not running (a hall, the forge, a boss room: the
    // dungeon never jumps), or a Shield Rush is travelling.
    public enum JumpRefusal
    {
        None = 0,
        Cooldown = 1,
        Airborne = 2,
        NotOutworks = 3,
        Rush = 4
    }

    // docs/62 section 13's jump as the walk step carries it (HeroMovementInput's order, as HeroLeap's pad arc is). A press
    // either refuses (Refused: nothing changes) or launches (Launched): along the walk's remembered heading JumpRule.Range
    // over JumpRule.FlightSeconds, or - with no heading remembered - a hop where the hero stands. Its ground track is the
    // hero's place (HeroMotion.Carry): the shadow, the camera and every rule keep it, so a strike, a pit's spill or any marked
    // area lands on the hero where its shadow stands, mid-air or not (the owner's answer 5B: no guard, no landing grace -
    // unlike a pad's leap, whose AirborneGuard is the pad's alone). The arc passes over whatever lies under it: the channel's
    // lava, a brazier, a corner of the pit.
    //   It lands only on ground (FoundryMap.Contains at the hero's margin). An aim that would land off it - in the lava, the
    // pit, off the court's rim, on a work island - stops at the last point on the same side the straight walk reaches
    // (FoundryMap.Segment), marks the edge (EdgeX, EdgeY) for a short dust, and spends no charge: no jump carries the hero
    // across a wall or a wide pit. While it flies, the stick turns its heading by at most JumpRule.SteerDegrees off the
    // launch's, and only where the landing it would make still stands on the ground.
    //   One charge (JumpRule.Charges), coming back JumpRule.RechargeSeconds after the landing that spent it (Tick, on scaled
    // time as the skills' cooldowns run).
    //   On docs/65's open map (step B4a) the same press, arc, charge and steer land by the map instead (the overloads that
    // take an IFloorMap): a landing is IFloorMap.CanLand from the take-off - down a lip's one-way drop, over lava or a gap
    // within the arc, never up a level and never through a wall - and an aim that cannot land stops at the last point the
    // straight walk reaches where it could, as on the court. WouldLand is the pilots' query with no side effect (docs/65
    // B5). The Descent simulation flies the jump on the open map only (DescentSimulation.OpenMap.cs), through these same
    // bodies; P0a's court never jumps there, and its calls (a channel flag, no map) are the probe's as they were.
    public sealed class HeroJump
    {
        private const float Slack = 1e-4f;
        // An edge stop's last point on the near side is found to 1/2^16 of the jump's length.
        private const int EdgeSearchSteps = 16;

        // The ground track now, where it lands, the launch's heading and the heading now, its speed and the length still
        // to fly, the seconds flown, and whether this jump spent a charge.
        private float _x;
        private float _y;
        private float _toX;
        private float _toY;
        private float _launchX;
        private float _launchY;
        private float _headingX;
        private float _headingY;
        private float _speed;
        private float _left;
        private float _elapsed;
        private bool _spends;

        public HeroJump() : this(JumpRule.Charges, JumpRule.RechargeSeconds)
        {
        }

        public HeroJump(int charges, float rechargeSeconds)
        {
            if (charges < 1)
                throw new ArgumentOutOfRangeException(nameof(charges));
            if (!(rechargeSeconds > 0f) || float.IsInfinity(rechargeSeconds))
                throw new ArgumentOutOfRangeException(nameof(rechargeSeconds));
            Charges = charges;
            ChargesLeft = charges;
            RechargeSeconds = rechargeSeconds;
        }

        public int Charges { get; }
        public float RechargeSeconds { get; }
        public int ChargesLeft { get; private set; }
        // Seconds until the next charge comes back; 0 while every charge is home (or the spending jump has not landed yet).
        public float RechargeLeft { get; private set; }
        // How far the next jump is from ready, for the button's ring: 1 while a charge waits.
        public float ReadyShare => ChargesLeft > 0 ? 1f : RechargeLeft > 0f ? 1f - RechargeLeft / RechargeSeconds : 0f;
        public bool IsAirborne { get; private set; }
        // The last launch's way: along the walk's remembered heading (true), or a hop where the hero stood (false).
        public bool Moving { get; private set; }
        // The last launch's aim was off the ground: it stops at the near side's edge and spent no charge.
        public bool IsEdgeStop { get; private set; }
        public JumpSource Source { get; private set; }
        // Where the last jump took off, where it lands, and the edge an edge stop showed (where its dust goes).
        public float FromX { get; private set; }
        public float FromY { get; private set; }
        public float LandingX => _toX;
        public float LandingY => _toY;
        public float EdgeX { get; private set; }
        public float EdgeY { get; private set; }
        // The heading now (of unit length; 0 for a hop).
        public float HeadingX => _headingX;
        public float HeadingY => _headingY;
        // How far along the flight, 0 to 1, and the body's height above its shadow there.
        public float Progress => IsAirborne ? Math.Min(1f, _elapsed / JumpRule.FlightSeconds) : 0f;
        public float Lift => IsAirborne ? JumpRule.ArcLift(Progress) : 0f;
        public int Jumps { get; private set; }
        public int EdgeStops { get; private set; }
        public int Refusals { get; private set; }
        public JumpRefusal LastRefusal { get; private set; }

        // A press refused (where from, and why); a jump launched (read its way, its source and its landing off the jump); a
        // jump landed.
        public event Action<JumpSource, JumpRefusal> Refused;
        public event Action Launched;
        public event Action Landed;

        // Why a press now would not jump, or None: the phase not running first (the dungeon never jumps), then a jump or a
        // pad's leap in the air, then a Shield Rush travelling, then no charge.
        public JumpRefusal RefusalFor(bool inOutworks, bool otherAirborne, bool dashing)
        {
            if (!inOutworks)
                return JumpRefusal.NotOutworks;
            if (IsAirborne || otherAirborne)
                return JumpRefusal.Airborne;
            if (dashing)
                return JumpRefusal.Rush;
            return ChargesLeft <= 0 ? JumpRefusal.Cooldown : JumpRefusal.None;
        }

        // A press from source with the hero's feet at (x, y): refused (RefusalFor; Refused raised) or launched (Launched
        // raised). moving: the walk's heading (headingX, headingY) is remembered (JumpRule.WalkMemorySeconds), and the jump
        // goes JumpRule.Range that way; otherwise it hops where it stands. channel: whether the Outworks channel is open
        // (FoundryMap.OutworksChannelOpen), which the landing and the edge stop read.
        public JumpRefusal TryLaunch(JumpSource source, bool inOutworks, bool otherAirborne, bool dashing, float x, float y,
            bool moving, float headingX, float headingY, bool channel) =>
            Launch(source, inOutworks, otherAirborne, dashing, x, y, moving, headingX, headingY, new Ground(null, channel));

        // The same press on a floor with a map of its own that lands the jump (docs/65 B4a's open map): jumpFloor says the
        // floor jumps now (the open phase runs); map answers every landing (IFloorMap.CanLand) and the edge stop's walk.
        public JumpRefusal TryLaunch(JumpSource source, bool jumpFloor, bool otherAirborne, bool dashing, float x, float y,
            bool moving, float headingX, float headingY, IFloorMap map) =>
            Launch(source, jumpFloor, otherAirborne, dashing, x, y, moving, headingX, headingY,
                new Ground(map ?? throw new ArgumentNullException(nameof(map)), false));

        // docs/65 B5's query for the pilots, with no side effect: whether a moving jump from (x, y) along the heading lands
        // on the map (IFloorMap.CanLand at JumpRule.Range), and where - the very point a launch there would aim at. False for
        // a heading of no length (a hop).
        public static bool WouldLand(IFloorMap map, float x, float y, float headingX, float headingY, out float landingX,
            out float landingY)
        {
            if (map == null)
                throw new ArgumentNullException(nameof(map));
            landingX = x;
            landingY = y;
            if (!Heading(headingX, headingY, out float hx, out float hy))
                return false;
            landingX = x + hx * JumpRule.Range;
            landingY = y + hy * JumpRule.Range;
            return new Ground(map, false).Lands(x, y, landingX, landingY);
        }

        // The heading of unit length a launch flies (0, 0 and false for one too short to name a way). One body for Launch
        // and WouldLand, so the pilots' query aims where the launch does.
        private static bool Heading(float headingX, float headingY, out float hx, out float hy)
        {
            float length = (float)Math.Sqrt(headingX * headingX + headingY * headingY);
            bool moving = length > 1e-5f;
            hx = moving ? headingX / length : 0f;
            hy = moving ? headingY / length : 0f;
            return moving;
        }

        private JumpRefusal Launch(JumpSource source, bool inOutworks, bool otherAirborne, bool dashing, float x, float y,
            bool moving, float headingX, float headingY, Ground ground)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y))
                throw new ArgumentOutOfRangeException(nameof(x));
            if (float.IsNaN(headingX) || float.IsInfinity(headingX) || float.IsNaN(headingY) || float.IsInfinity(headingY))
                throw new ArgumentOutOfRangeException(nameof(headingX));
            JumpRefusal refusal = RefusalFor(inOutworks, otherAirborne, dashing);
            if (refusal != JumpRefusal.None)
            {
                Refusals++;
                LastRefusal = refusal;
                Refused?.Invoke(source, refusal);
                return refusal;
            }

            moving &= Heading(headingX, headingY, out float hx, out float hy);
            // A hop stands still whatever the stick says: no heading.
            if (!moving)
            {
                hx = 0f;
                hy = 0f;
            }
            float distance = moving ? JumpRule.Range : 0f;
            float tx = x + hx * distance, ty = y + hy * distance;
            bool edge = moving && !ground.Lands(x, y, tx, ty);
            EdgeX = x;
            EdgeY = y;
            if (edge)
            {
                float reach = NearSide(x, y, hx * distance, hy * distance, ground, out float blocked);
                // The edge stands the hero's margin beyond where its clearance first met it.
                EdgeX = x + hx * (distance * blocked + HeroMotion.EdgeMargin);
                EdgeY = y + hy * (distance * blocked + HeroMotion.EdgeMargin);
                distance *= reach;
                tx = x + hx * distance;
                ty = y + hy * distance;
            }

            Source = source;
            Moving = moving;
            IsEdgeStop = edge;
            FromX = _x = x;
            FromY = _y = y;
            _toX = tx;
            _toY = ty;
            _launchX = _headingX = hx;
            _launchY = _headingY = hy;
            _speed = distance / JumpRule.FlightSeconds;
            _left = distance;
            _elapsed = 0f;
            _spends = !edge;
            if (_spends)
                ChargesLeft--;
            IsAirborne = true;
            Jumps++;
            if (edge)
                EdgeStops++;
            Launched?.Invoke();
            return JumpRefusal.None;
        }

        // The share of the aim (dx, dy) from (x, y) the straight walk reaches on the ground, and the share at which it is first
        // blocked: a binary search, the walk's reach shrinking only as the aim does.
        private static float NearSide(float x, float y, float dx, float dy, Ground ground, out float blocked)
        {
            float reach = 0f;
            blocked = 1f;
            for (int i = 0; i < EdgeSearchSteps; i++)
            {
                float middle = (reach + blocked) * .5f;
                if (ground.Reaches(x, y, x + dx * middle, y + dy * middle))
                    reach = middle;
                else
                    blocked = middle;
            }
            return reach;
        }

        // What a jump lands on: the court - FoundryMap's ground with the Outworks channel open or shut, the probe's - or a
        // floor's own map (IFloorMap), the open map's. A value, so a launch and a step allocate nothing.
        private readonly struct Ground
        {
            private readonly IFloorMap _map;
            private readonly bool _channel;

            internal Ground(IFloorMap map, bool channel)
            {
                _map = map;
                _channel = channel;
            }

            // Whether a jump from (fromX, fromY) lands at (toX, toY): the map's CanLand, or the court's ground at the hero's
            // margin.
            internal bool Lands(float fromX, float fromY, float toX, float toY) => _map != null
                ? _map.CanLand(fromX, fromY, toX, toY)
                : FoundryMap.Contains(toX, toY, HeroMotion.EdgeMargin, _channel);

            // Whether the straight walk from (x, y) reaches (tx, ty) - and, on a map, could land there too, so an edge stop
            // never carries the hero up a ramp it could not jump up.
            internal bool Reaches(float x, float y, float tx, float ty) => _map != null
                ? _map.Segment(x, y, tx, ty, HeroMotion.EdgeMargin) && _map.CanLand(x, y, tx, ty)
                : FoundryMap.Segment(x, y, tx, ty, HeroMotion.EdgeMargin, _channel);
        }

        // One walk step of an airborne hero: its ground track at the step's end carried onto motion, the stick's steer (floor
        // units, HeroMovementInput.Steer) turning a jump that goes somewhere by at most JumpRule.SteerDegrees off its launch's
        // heading where its landing stays on the ground. The step that ends the flight puts the hero on its landing, ends the
        // jump and starts the recharge of the charge it spent. True when the hero's place moved. One body, never inlined.
        public bool Move(HeroMotion motion, float steerX, float steerY, float deltaTime, bool channel) =>
            Step(motion, steerX, steerY, deltaTime, new Ground(null, channel));

        // The same step on a floor whose map lands the jump (docs/65 B4a's open map): the steer turns the heading only where
        // the map still lands it from the take-off (IFloorMap.CanLand).
        public bool Move(HeroMotion motion, float steerX, float steerY, float deltaTime, IFloorMap map) =>
            Step(motion, steerX, steerY, deltaTime, new Ground(map ?? throw new ArgumentNullException(nameof(map)), false));

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool Step(HeroMotion motion, float steerX, float steerY, float deltaTime, Ground ground)
        {
            if (motion == null)
                throw new ArgumentNullException(nameof(motion));
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (!IsAirborne)
                return false;
            _elapsed += deltaTime;
            if (Moving && !IsEdgeStop && _left > 0f && steerX * steerX + steerY * steerY >= .05f * .05f)
            {
                JumpRule.Steered(_launchX, _launchY, steerX, steerY, out float hx, out float hy);
                if (hx != _headingX || hy != _headingY)
                {
                    float lx = _x + hx * _left, ly = _y + hy * _left;
                    if (ground.Lands(FromX, FromY, lx, ly))
                    {
                        _headingX = hx;
                        _headingY = hy;
                        _toX = lx;
                        _toY = ly;
                    }
                }
            }
            if (_elapsed >= JumpRule.FlightSeconds - Slack)
            {
                bool moved = motion.X != _toX || motion.Y != _toY;
                Touchdown(motion);
                return moved;
            }
            float stride = Math.Min(_left, _speed * deltaTime);
            if (!(stride > 0f))
                return false;
            _x += _headingX * stride;
            _y += _headingY * stride;
            _left -= stride;
            motion.Carry(_x, _y);
            return true;
        }

        // Ends a jump at once on its landing: the phase ended under it, or the stick was switched off mid-air.
        public void Land(HeroMotion motion)
        {
            if (motion == null)
                throw new ArgumentNullException(nameof(motion));
            if (IsAirborne)
                Touchdown(motion);
        }

        // The recharge's clock, on scaled seconds (a choice or the pause holds it, as it holds the skills' cooldowns): a
        // charge comes back RechargeSeconds after the landing that spent it, one at a time.
        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (ChargesLeft >= Charges || !(RechargeLeft > 0f))
                return;
            RechargeLeft -= deltaTime;
            if (RechargeLeft > Slack)
                return;
            ChargesLeft++;
            RechargeLeft = ChargesLeft < Charges ? RechargeSeconds : 0f;
        }

        private void Touchdown(HeroMotion motion)
        {
            motion.Carry(_toX, _toY);
            _x = _toX;
            _y = _toY;
            _left = 0f;
            _elapsed = 0f;
            IsAirborne = false;
            if (_spends && !(RechargeLeft > 0f))
                RechargeLeft = RechargeSeconds;
            Landed?.Invoke();
        }
    }
}
