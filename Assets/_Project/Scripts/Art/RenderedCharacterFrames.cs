using System;

namespace Cryptforge.Art
{
    // The facings a pre-rendered character is drawn in (docs/45: Ilya, rendered from one Blender model), counter-clockwise
    // round the compass from the camera. Every set draws the first five, south through north on the east side. A set
    // that draws the west three as well shows every direction as drawn, so its light and its held weapon's hand never
    // change sides; a set with only the five mirrors the east ones for the west (south-west from south-east, west from
    // east, north-west from north-east), which flips both.
    public enum RenderedFacing
    {
        South = 0,
        SouthEast = 1,
        East = 2,
        NorthEast = 3,
        North = 4,
        NorthWest = 5,
        West = 6,
        SouthWest = 7
    }

    // What a pre-rendered character can be doing. The walk is driven by distance, every other motion by time. The walk
    // strike is the walk's legs under the strike's arms: a walking hero keeps its stride while it attacks (the owner,
    // 2026-10-26: attacks froze the Vanguard's legs and it glided). The first seven every set draws; the dash is
    // optional (RenderedCharacterFrames.IsOptional): a hero's dash (HeroDash) - the Vanguard's Shield Rush, docs/57 -
    // played once on its clock while the hero is thrown along; a set without it shows the walk instead, as before. The
    // two skill casts are optional too: the hero's own pose for skill 2 and for skill 3, played once as the cast is for
    // skill 1; a set without one shows what the hero was doing, as before.
    public enum RenderedMotion
    {
        Idle = 0,
        Walk = 1,
        WalkStrike = 2,
        Strike = 3,
        Cast = 4,
        Hit = 5,
        Death = 6,
        Dash = 7,
        Skill2 = 8,
        Skill3 = 9
    }

    // One motion's timing: its frame count, frames a second (unused by the distance-driven walks) and whether it loops.
    public struct RenderedClipTiming
    {
        public int Frames;
        public float FramesPerSecond;
        public bool Loops;

        public RenderedClipTiming(int frames, float framesPerSecond, bool loops)
        {
            Frames = frames;
            FramesPerSecond = framesPerSecond;
            Loops = loops;
        }

        // How long a one-shot plays, in seconds.
        public float Seconds => FramesPerSecond > 0f ? Frames / FramesPerSecond : 0f;
    }

    // Pure frame selection for a pre-rendered character: which of eight floor directions a displacement points in,
    // which rendered facing draws it, and which frame of a clip a distance or a clock shows. No Unity, so the rules are
    // tested in the .NET checks.
    public static class RenderedCharacterFrames
    {
        // The facings every set draws (south through north on the east side), and all of them with the west three.
        public const int EastFacingCount = 5;
        public const int FacingCount = 8;
        // Every motion, and the ones every set must draw (the rest, the dash and the two skill casts, are optional).
        public const int MotionCount = 10;
        public const int RequiredMotionCount = 7;
        public const int SectorCount = 8;
        // Sectors count counter-clockwise from east on the floor: 2 is north (up the screen), 6 south (toward the camera).
        public const int EastSector = 0;
        public const int NorthSector = 2;
        public const int WestSector = 4;
        public const int SouthSector = 6;
        // A displacement must leave its sector by this many degrees before the facing turns, so travel along a
        // sector's edge never flickers between two drawings.
        public const float TurnMargin = 12f;
        // The longest a strike plays, and its share of the weapon's interval below that, so the arms are back before
        // the next attack even with Tempo (as PuppetGait): a 0.5-second staff strikes for its whole clip.
        public const float MaxStrikeSeconds = 0.25f;
        public const float StrikeShareOfInterval = 0.65f;

        private const float DegreesPerSector = 360f / SectorCount;

        // A motion a set may leave out (the dash, a skill's cast): its clips are drawn whole or not at all.
        public static bool IsOptional(RenderedMotion motion) =>
            (int)motion >= RequiredMotionCount && (int)motion < MotionCount;

        // The cast that shows a skill slot's use: slot 1's is the cast every set draws, slots 2 and 3 have their own.
        public static RenderedMotion CastOf(int slot)
        {
            switch (slot)
            {
                case 2: return RenderedMotion.Skill2;
                case 3: return RenderedMotion.Skill3;
                default: return RenderedMotion.Cast;
            }
        }

        // The sector a floor direction points in; a zero displacement has none (-1).
        public static int Sector(float floorX, float floorY)
        {
            if (floorX * floorX + floorY * floorY < 1e-12f)
                return -1;
            float degrees = Degrees(floorX, floorY);
            return (int)Math.Floor((degrees + DegreesPerSector * 0.5f) / DegreesPerSector) % SectorCount;
        }

        // The current sector while the direction stays within its edges plus the margin, otherwise the direction's own.
        public static int KeepSector(int current, float floorX, float floorY, float marginDegrees = TurnMargin)
        {
            int next = Sector(floorX, floorY);
            if (next < 0)
                return current;
            if (current < 0 || current >= SectorCount)
                return next;
            float off = Math.Abs(DeltaDegrees(Degrees(floorX, floorY), current * DegreesPerSector));
            return off <= DegreesPerSector * 0.5f + marginDegrees ? current : next;
        }

        // The rendered facing that draws a sector for a set of the five east facings, and whether it is drawn mirrored
        // (the west half of the compass).
        public static RenderedFacing FacingOf(int sector, out bool mirrored) => FacingOf(sector, false, out mirrored);

        // The rendered facing that draws a sector. A set that draws the west (westDrawn) shows each sector in its own
        // facing, never mirrored; one that does not mirrors the east facing across the north-south line for the west.
        public static RenderedFacing FacingOf(int sector, bool westDrawn, out bool mirrored)
        {
            RenderedFacing facing;
            switch (sector)
            {
                case 0: facing = RenderedFacing.East; break;
                case 1: facing = RenderedFacing.NorthEast; break;
                case 2: facing = RenderedFacing.North; break;
                case 3: facing = RenderedFacing.NorthWest; break;
                case 4: facing = RenderedFacing.West; break;
                case 5: facing = RenderedFacing.SouthWest; break;
                case 7: facing = RenderedFacing.SouthEast; break;
                default: facing = RenderedFacing.South; break;
            }
            mirrored = !westDrawn && IsWest(facing);
            return mirrored ? EastMirrorOf(facing) : facing;
        }

        // The three facings a set of only the five draws by mirroring.
        public static bool IsWest(RenderedFacing facing) =>
            facing == RenderedFacing.NorthWest || facing == RenderedFacing.West || facing == RenderedFacing.SouthWest;

        // The east facing whose mirror image stands in for a west one; every other facing is its own.
        public static RenderedFacing EastMirrorOf(RenderedFacing facing)
        {
            switch (facing)
            {
                case RenderedFacing.NorthWest: return RenderedFacing.NorthEast;
                case RenderedFacing.West: return RenderedFacing.East;
                case RenderedFacing.SouthWest: return RenderedFacing.SouthEast;
                default: return facing;
            }
        }

        // The walk's frame for the distance walked: the nearest of `frames` poses rendered evenly over one stride, the
        // first at the right foot's contact. Distance, never time, so the feet keep pace with the floor at any speed.
        public static int WalkFrame(float distance, float strideLength, int frames)
        {
            if (frames <= 0 || !(strideLength > 0f))
                return 0;
            double phase = distance / strideLength;
            phase -= Math.Floor(phase);
            return (int)Math.Floor(phase * frames + 0.5) % frames;
        }

        // The frame a clock shows: looping clips wrap, one-shots hold their last frame.
        public static int TimedFrame(float elapsed, float framesPerSecond, int frames, bool loops)
        {
            if (frames <= 0 || !(elapsed > 0f) || !(framesPerSecond > 0f))
                return 0;
            int frame = (int)Math.Floor(elapsed * framesPerSecond);
            return loops ? frame % frames : Math.Min(frame, frames - 1);
        }

        // The frame a progress from 0 (start) to 1 (end) shows on a clip of `frames`.
        public static int ProgressFrame(float progress, int frames)
        {
            if (frames <= 0 || !(progress > 0f))
                return 0;
            return Math.Min(frames - 1, (int)Math.Floor(progress * frames));
        }

        // How long a strike plays for a weapon attacking every `interval` seconds.
        public static float StrikeSeconds(float interval)
        {
            float share = interval > 0f ? interval * StrikeShareOfInterval : MaxStrikeSeconds;
            return Math.Min(MaxStrikeSeconds, share);
        }

        private static float Degrees(float x, float y)
        {
            float degrees = (float)(Math.Atan2(y, x) * (180.0 / Math.PI));
            return degrees < 0f ? degrees + 360f : degrees;
        }

        private static float DeltaDegrees(float a, float b)
        {
            float d = (a - b) % 360f;
            if (d > 180f) d -= 360f;
            if (d < -180f) d += 360f;
            return d;
        }
    }

    // Everything a pre-rendered character decides each live tick, pure: the motion it shows, the facing it is drawn in,
    // whether that drawing is mirrored (only ever for a set without the west facings), and the frame.
    // RenderedCharacterAnimator feeds it the floor displacement and the combat events and draws what it says; it
    // allocates nothing after construction.
    //
    // The rules, as VanguardAnimator's and PuppetAnimator's: travel turns the facing (with a margin), a standing strike
    // faces its target while a walking one keeps the travel facing, a strike never stops the legs (the walk strike), a
    // hit flinches only a hero standing idle (a walking or striking hero only flashes), the Vent's cast plays whole,
    // death plays once and holds, and a tick without time changes nothing. A dash (a set that draws it) plays once on its
    // clock over everything but the cast and death, its facing the travel's; the newer of a cast and a dash shows.
    public sealed class RenderedCharacterPlayer
    {
        // Below this a tick's floor travel is standing, as for VanguardAnimator.
        public const float MinimumTravel = 0.0001f;
        // Standing this long ends the stride: the next walk starts again on a contact. Shorter breaks keep the stride,
        // so a one-frame stall in the steering never pops the legs back to the first frame.
        public const float StopGrace = 0.12f;

        private readonly RenderedClipTiming[] _timings;
        private readonly float _strideLength;
        private readonly bool _westDrawn;
        private int _sector = RenderedCharacterFrames.SouthSector;
        private float _distance;
        private float _standing;
        private float _idleTime;
        private float _strikeRemaining;
        private float _strikeDuration;
        private float _castTime = -1f;
        // Which cast is playing: skill 1's, or skill 2's or 3's own.
        private RenderedMotion _cast = RenderedMotion.Cast;
        // The sector the playing cast is held toward (AimCast: a throw at its target); -1 shows the hero's own.
        private int _aim = -1;
        private float _dashTime = -1f;
        private float _hitTime = -1f;
        private float _deathTime = -1f;

        // timings: one per RenderedMotion, in its order - every motion, or the required seven alone (the optional ones
        // then have no frames). strideLength: floor units of one walk cycle (two steps). westDrawn: the set draws all
        // eight facings, so nothing is mirrored; without it the west mirrors the east.
        public RenderedCharacterPlayer(RenderedClipTiming[] timings, float strideLength, bool westDrawn = false)
        {
            if (timings == null || (timings.Length != RenderedCharacterFrames.MotionCount &&
                                    timings.Length != RenderedCharacterFrames.RequiredMotionCount))
                throw new ArgumentException("One timing per rendered motion.", nameof(timings));
            if (!(strideLength > 0f))
                throw new ArgumentOutOfRangeException(nameof(strideLength));
            _timings = new RenderedClipTiming[RenderedCharacterFrames.MotionCount];
            Array.Copy(timings, _timings, timings.Length);
            _strideLength = strideLength;
            _westDrawn = westDrawn;
            Show();
        }

        public RenderedMotion Motion { get; private set; }
        public int Frame { get; private set; }
        public RenderedFacing Facing { get; private set; }
        public bool Mirrored { get; private set; }
        public int Sector => _sector;
        public bool WestDrawn => _westDrawn;
        public bool IsMoving { get; private set; }
        public bool IsStriking => _strikeRemaining > 0f;
        public bool IsCasting => _castTime >= 0f;
        public bool IsDashing => _dashTime >= 0f;
        public bool IsDying => _deathTime >= 0f;
        // Whether the set draws the dash: without it a dash shows the walk.
        public bool DrawsDash => _timings[(int)RenderedMotion.Dash].Frames > 0;
        public float WalkDistance => _distance;

        public RenderedClipTiming Timing(RenderedMotion motion) => _timings[(int)motion];

        // One live tick: dt seconds and this tick's floor displacement (world y already divided by the depth scale).
        public void Step(float dt, float floorDx, float floorDy)
        {
            if (!(dt > 0f))
                return;
            if (IsDying)
            {
                _deathTime += dt;
                Show();
                return;
            }
            float travel = (float)Math.Sqrt(floorDx * floorDx + floorDy * floorDy);
            IsMoving = travel >= MinimumTravel;
            if (IsMoving)
            {
                _standing = 0f;
                _distance = (_distance + travel) % _strideLength;
                _sector = RenderedCharacterFrames.KeepSector(_sector, floorDx, floorDy);
                _idleTime = 0f;
                _hitTime = -1f;
            }
            else
            {
                _standing += dt;
                if (_standing >= StopGrace)
                    _distance = 0f;
            }
            if (_strikeRemaining > 0f)
                _strikeRemaining = Math.Max(0f, _strikeRemaining - dt);
            if (_castTime >= 0f)
            {
                _castTime += dt;
                if (_castTime >= Timing(_cast).Seconds)
                    _castTime = -1f;
            }
            if (_dashTime >= 0f)
            {
                _dashTime += dt;
                if (_dashTime >= Timing(RenderedMotion.Dash).Seconds)
                    _dashTime = -1f;
            }
            if (_hitTime >= 0f)
            {
                _hitTime += dt;
                if (_hitTime >= Timing(RenderedMotion.Hit).Seconds)
                    _hitTime = -1f;
            }
            if (!IsMoving && !IsStriking && !IsCasting && !IsDashing && _hitTime < 0f)
                _idleTime += dt;
            Show();
        }

        // The first weapon struck: the damage has landed, so the strike shows at once, never a delayed windup.
        public void Strike(float seconds)
        {
            if (IsDying)
                return;
            _strikeDuration = _strikeRemaining = Math.Max(seconds, 1e-3f);
            _hitTime = -1f;
            Show();
        }

        // A standing hero turns to what it struck; a walking one keeps its travel facing, so a nearby enemy cannot turn
        // the stride round every swing.
        public void FaceToward(float floorDx, float floorDy)
        {
            if (IsDying || IsMoving)
                return;
            int sector = RenderedCharacterFrames.Sector(floorDx, floorDy);
            if (sector < 0)
                return;
            _sector = sector;
            Show();
        }

        public void Cast() => Cast(1);

        // A skill slot was used: its cast plays once from its first frame, over a dash or an earlier cast. False, and nothing
        // changes, for a set that does not draw that slot's cast or a fallen hero.
        public bool Cast(int slot)
        {
            RenderedMotion cast = RenderedCharacterFrames.CastOf(slot);
            if (IsDying || Timing(cast).Frames <= 0)
                return false;
            _cast = cast;
            _aim = -1;
            _castTime = 0f;
            _dashTime = -1f;
            _hitTime = -1f;
            Show();
            return true;
        }

        // The slot's cast throws along a floor direction (Halo Cast, Piercing Volley): it is held that way until it ends, even
        // while the hero walks another, so the body never throws one way and the line goes the other. A standing hero turns
        // for good, as to what it strikes; a walking one goes on facing its travel after it. Nothing changes for a cast that
        // is not playing or a direction of no length.
        public void AimCast(int slot, float floorDx, float floorDy)
        {
            int sector = RenderedCharacterFrames.Sector(floorDx, floorDy);
            if (IsDying || !IsCasting || _cast != RenderedCharacterFrames.CastOf(slot) || sector < 0)
                return;
            _aim = sector;
            if (!IsMoving)
                _sector = sector;
            Show();
        }

        // The hero's dash began (the Vanguard's Shield Rush): its clip plays once, over the walk the dash's travel would
        // otherwise show. False, and nothing changes, for a set that does not draw it or a fallen hero.
        public bool Dash()
        {
            if (IsDying || !DrawsDash)
                return false;
            _dashTime = 0f;
            _castTime = -1f;
            _hitTime = -1f;
            Show();
            return true;
        }

        // A hit flinches a hero standing idle; walking, striking, casting or dashing it only flashes.
        public void Hit()
        {
            if (IsDying || IsMoving || IsStriking || IsCasting || IsDashing)
                return;
            _hitTime = 0f;
            Show();
        }

        public void Die()
        {
            if (IsDying)
                return;
            _deathTime = 0f;
            _strikeRemaining = 0f;
            _castTime = -1f;
            _dashTime = -1f;
            _hitTime = -1f;
            IsMoving = false;
            Show();
        }

        // Back to standing idle where it faces; a fallen hero stays fallen.
        public void Reset()
        {
            if (IsDying)
                return;
            _distance = _standing = _idleTime = _strikeRemaining = 0f;
            _castTime = _dashTime = _hitTime = -1f;
            IsMoving = false;
            Show();
        }

        private void Show()
        {
            int shown = !IsDying && IsCasting && _aim >= 0 ? _aim : _sector;
            Facing = RenderedCharacterFrames.FacingOf(shown, _westDrawn, out bool mirrored);
            Mirrored = mirrored;
            if (IsDying)
            {
                Motion = RenderedMotion.Death;
                Frame = Timed(RenderedMotion.Death, _deathTime);
            }
            else if (IsCasting)
            {
                Motion = _cast;
                Frame = Timed(_cast, _castTime);
            }
            else if (IsDashing)
            {
                Motion = RenderedMotion.Dash;
                Frame = Timed(RenderedMotion.Dash, _dashTime);
            }
            else if (IsStriking)
            {
                Motion = IsMoving ? RenderedMotion.WalkStrike : RenderedMotion.Strike;
                Frame = IsMoving
                    ? RenderedCharacterFrames.WalkFrame(_distance, _strideLength, Timing(RenderedMotion.WalkStrike).Frames)
                    : RenderedCharacterFrames.ProgressFrame(1f - _strikeRemaining / _strikeDuration,
                        Timing(RenderedMotion.Strike).Frames);
            }
            else if (_hitTime >= 0f)
            {
                Motion = RenderedMotion.Hit;
                Frame = Timed(RenderedMotion.Hit, _hitTime);
            }
            else if (IsMoving)
            {
                Motion = RenderedMotion.Walk;
                Frame = RenderedCharacterFrames.WalkFrame(_distance, _strideLength, Timing(RenderedMotion.Walk).Frames);
            }
            else
            {
                Motion = RenderedMotion.Idle;
                Frame = Timed(RenderedMotion.Idle, _idleTime);
            }
        }

        private int Timed(RenderedMotion motion, float elapsed)
        {
            RenderedClipTiming timing = Timing(motion);
            return RenderedCharacterFrames.TimedFrame(elapsed, timing.FramesPerSecond, timing.Frames, timing.Loops);
        }
    }
}
