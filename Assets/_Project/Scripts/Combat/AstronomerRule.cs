using System;
using System.Runtime.CompilerServices;
using Cryptforge.Art;

namespace Cryptforge.Combat
{
    // The Starved Astronomer, the Ashen Observatory's gate boss (docs/71 section 3; docs/44 section 1.8: the astronomer who
    // proved the Engine's ash was darkening the sky and wrote zero where tomorrow should have been). He owns the light and
    // the floor's ash (AshTideRule). His fight keeps the house's shape (docs/64: one clock, one mark, a feet rule, a 50 %
    // phase) with a beam of his own:
    // - THE LENS SWEEP (LensSweep): a beam from his lens, BeamReach long and BeamWidth wide, turns round him like a clock
    //   hand, a turn every TurnSeconds of turning time (TurnSecondsPhaseTwo below half his health), a pale wedge of
    //   WedgeDegrees ahead of it (its telegraph, always on screen); it starts pointing away from the hero. A walker in the
    //   lit beam (RegentRule.InLane from him through the beam's unit point, BeamUnit) is struck for BeamShare of its maximum
    //   (at the floor's blow scale), once a pass: struck again only after the beam has travelled PassTenths since.
    // - THE LENS HAS FOUND YOU (the sun spot): the Warden's clock (WardenSlamClock tuned to SpotEvery / SpotEveryPhaseTwo /
    //   SpotTelegraph), a circle of SpotRadius at the hero's spot as it is marked, landing for SpotShare (MyrrRule.InSnare).
    // - THE FOCUS (the rule of the two): while the spot's telegraph runs the beam is dark and still (the lens holds one
    //   light at a time), and it resumes where it stopped once the spot has burnt: two of his attacks never land together,
    //   and the dark beam is the window a hero crosses it through.
    // - THE REVERSAL (phase two): after each full turn the beam stands still for FlareSeconds (the lens's ring flares), then
    //   turns back the other way.
    // - THE STARVING TIDE (phase two, once; the owner's answer of 2026-12-10: the permanent squeeze, his line "Then let it
    //   be dark."): at half his health he calls the floor's ash (CalledTide): CallWarningSeconds of warning (the floor's
    //   dashed line jumps to CallLineY and turns ember), then the ash rises from wherever the floor's front stands at
    //   CallRiseUnitsPerSecond to CallLineY over the whole hall's width, and holds there until he falls; then it ebbs at
    //   CallEbbUnitsPerSecond. It slows as the floor's ash does while it rises and drains (the floor's DrainPerSecond) only
    //   once it holds: it pushes, and its bite is bounded (AshenObservatoryValidator's T2-called).
    // - HIS FEET (the Regent's lesson, built in from the start): his sextant is held from the spot's mark until
    //   RecoverySeconds after it burns, never for a hero within FeetReach of him as the mark goes down (MyrrRule.HoldsHook).
    // - docs/71 A1b (2026-12-10), so the frame-perfect hero meets no beam it cannot dodge and no two of his landings in a
    //   second: the light RESTS before it burns (DwellSeconds - a walker crosses the beam, at his feet or cornered against a
    //   wall, it does not stand in it), the beam is STOPPED BY SOLID CELLS (Occluded: OpenMap.SolidBetween, section 6's
    //   risk 5), and his landings are SPACED (SpacingSeconds: the beam waits for his sextant; his sextant for the beam and,
    //   at his feet too, for the spot's blow - SextantHeld).
    //
    // docs/71 step A1 (2026-12-10): the rule and the simulation only (DescentSimulation.Astronomer.cs, behind
    // FoundryLevers.NewFloorAstronomer); the scene (A2's AstronomerService, LensSweepView, the called line in AshTideView) is
    // not built. The numbers are docs/71 section 3.4's starting values with their sweeps; the health share is the
    // simulation's fit (docs/71 section 12). Pure, no UnityEngine.
    //
    // Parity (docs/71 3.6): the beam's direction is never computed in the frame. The angle is an integer of tenths of a
    // degree; it steps by StepTenths ((int)((float)(rate * dt) + .5f) with its remainder carried), and BeamUnit reads a
    // table of TurnTenths unit vectors that one never-inlined body builds once from a Taylor series in plain double
    // arithmetic (no Math.Cos / Sin, whose last bit a runtime may choose), pinned by its checksum (UnitTableChecksum) in
    // CombatChecks and in EditMode. Every product the scene and the simulation share is one never-inlined body; every float
    // product is cast to float before it is used or rounded.
    public static class AstronomerRule
    {
        // ---- The lens sweep (the beam) -----------------------------------------------------------------------------------

        // The beam's reach from his lens and its width (the lane's half-width is half of it). At 6.0 the tip moves 2.7 units a
        // second at 14 s a turn and 3.4 at 11 s - under the dry hero's 3.5, so a dry hero can always stay ahead of it, and
        // over the slowed hero's 2.1 past 4.7 units (3.7 in phase two): the ash makes it bite (docs/71 3.3).
        public const float BeamReach = 6f; // (5-7)
        public const float BeamWidth = 1.4f; // (1.0-1.6)
        // One turn of the beam, seconds of turning time (the focus's pauses and the flare come on top), and in phase two.
        public const float TurnSeconds = 14f; // (11-18)
        public const float TurnSecondsPhaseTwo = 11f; // (9-14)
        // The pale wedge ahead of the beam, degrees: about 1.0 s ahead at 14 s a turn (1.07 s at 35 degrees and 11 s).
        public const float WedgeDegrees = 25f; // (20-40)
        public const float WedgeDegreesPhaseTwo = 35f; // (20-40)
        // The struck walker's loss, a share of its maximum (at the floor's blow scale).
        public const float BeamShare = .12f; // (0.08-0.15)
        // Phase two: the beam stands still this long at the end of each full turn (the lens's ring flares), then turns back.
        public const float FlareSeconds = 1f; // (0.8-1.2)
        // A walker the beam struck is struck again only once the beam has travelled this far since (tenths of a degree, any
        // direction): once a pass - half a turn, so a beam that reverses just past a walker does not strike it twice in its
        // swing back, and a walker standing in the beam while it is dark meets one strike, not two.
        public const int PassTenths = 1800; // (900-3600)
        // docs/71 A1b: the beam is stopped by solid cells (OpenMap.SolidBetween from his lens to the walker: the dome, the
        // telescopes, the stairs' posts, the walls) - a walker in a solid cell's shadow is not struck (section 6's risk 5).
        // Off: the beam passes through walls (A1 as built).
        public const bool Occluded = true;
        // docs/71 A1b: the beam strikes a walker once it has stood in the lit lane this many seconds without a break (its
        // pass not spent): the light must rest on it. A walker crosses the beam back against its turn (its 1.4 at the hero's
        // 3.5 a second and the lane's own turning) or steps out of it at his feet (0.7 to its side, 0.2 s) in less, so a
        // walker the beam has cornered against a wall or caught at his feet always has a way out; one that stands in it, or
        // walks along it, is struck. 0: struck the frame the lane reaches it (A1 as built). Swept 0.3-0.5 (docs/71 12.11).
        public const float DwellSeconds = .4f; // (0-0.8)
        // docs/71 A1b: two of his landings never come within this many seconds of each other: the beam does not strike a
        // walker his sextant struck this recently, and his sextant is held this long after the beam struck and through the
        // spot's landing and through its blow on a walker in its ring, at his feet too (Spaced, SextantHeld; the spot and the
        // beam never meet, LensSweep.Burnt and the focus). 0: no spacing (A1 as built).
        public const float SpacingSeconds = 1f; // (0-1.5)

        // ---- The sun spot ("The lens has found you.") -------------------------------------------------------------------

        // The Warden's clock and Myrr's telegraph, a circle a little under her snare's ring plus margin.
        public const float SpotEvery = WardenRule.SlamEvery;
        public const float SpotEveryPhaseTwo = WardenRule.SlamEveryEnraged;
        public const float SpotTelegraph = MyrrRule.Telegraph; // 1.2 (1.0-1.4)
        public const float SpotRadius = 1.6f; // (1.4-2.0)
        public const float SpotShare = .1f; // (0.08-0.14)

        // ---- The Starving Tide (phase two) -------------------------------------------------------------------------------

        // The warning: the floor's dashed line jumps to the called line and turns ember, the lens tilts down to the basin.
        public const float CallWarningSeconds = 3f; // (2-4)
        // The called ash's rise: under the hero's 2.96 northward on the worst diagonal to a stairway, so a hero set off by the
        // rise is never caught (docs/71 3.3).
        public const float CallRiseUnitsPerSecond = 2.5f; // (2-3)
        // The called line (floor y): the middle terrace's top, a unit under the north break (AshenObservatoryLayout's 36).
        public const float CallLineY = 35f; // (31-35)
        // After his fall the called ash ebbs at the floor's pace.
        public const float CallEbbUnitsPerSecond = AshTideRule.EbbUnitsPerSecond; // 4 (2-8)

        // ---- His feet and his sextant ----------------------------------------------------------------------------------

        public const float FeetReach = RegentRule.FeetReach;
        public const float RecoverySeconds = WardenRule.RecoverySeconds;
        public const float PhaseTwoAt = WardenRule.PhaseTwoAt;

        // ---- The beam's table -----------------------------------------------------------------------------------------

        // Tenths of a degree in a turn, and in a quarter.
        public const int TurnTenths = 3600;
        public const int QuarterTenths = 900;
        // The table's FNV-1a checksum over its floats' bits (BeamUnit's x, y for tenths 0..3599 in order): pinned in
        // CombatChecks and in EditMode, so a runtime that built another table fails its build.
        public const uint UnitTableChecksum = 0x4c787dc5u;

        private const double TenthRadians = Math.PI / 1800.0;
        private static readonly float[] UnitTable = BuildUnitTable();

        // The beam's unit vector at an angle of tenths of a degree (counter-clockwise from the floor's +x), wrapped to a turn.
        public static float BeamUnitX(int tenths) => UnitTable[2 * Wrap(tenths)];
        public static float BeamUnitY(int tenths) => UnitTable[2 * Wrap(tenths) + 1];

        // An angle of tenths of a degree in [0, TurnTenths).
        public static int Wrap(int tenths)
        {
            int t = tenths % TurnTenths;
            return t < 0 ? t + TurnTenths : t;
        }

        // The table's checksum (UnitTableChecksum when the runtime built the table every other built).
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static uint TableChecksum()
        {
            uint hash = 2166136261u;
            for (int i = 0; i < UnitTable.Length; i++)
            {
                uint bits = unchecked((uint)BitConverter.SingleToInt32Bits(UnitTable[i]));
                for (int b = 0; b < 4; b++)
                {
                    hash ^= (bits >> (8 * b)) & 0xffu;
                    hash = unchecked(hash * 16777619u);
                }
            }
            return hash;
        }

        // The table: for each tenth of a degree the unit vector (cos, sin), from the first octant's series by the quadrants'
        // and the octants' symmetries (so 0, 90, 180 and 270 degrees are exact). One body, never inlined, built once.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static float[] BuildUnitTable()
        {
            var table = new float[TurnTenths * 2];
            for (int i = 0; i < TurnTenths; i++)
            {
                int quadrant = i / QuarterTenths, within = i % QuarterTenths;
                double c, s;
                if (within <= QuarterTenths / 2)
                    Series(within, out c, out s);
                else
                {
                    Series(QuarterTenths - within, out double cc, out double ss);
                    c = ss;
                    s = cc;
                }
                double x, y;
                switch (quadrant)
                {
                    case 0: x = c; y = s; break;
                    case 1: x = -s; y = c; break;
                    case 2: x = -c; y = -s; break;
                    default: x = s; y = -c; break;
                }
                table[2 * i] = (float)x;
                table[2 * i + 1] = (float)y;
            }
            return table;
        }

        // The cosine and sine of tenths of a degree in [0, 45 degrees], by their Taylor series in Horner's form to the 23rd
        // power (the first omitted term under 1e-24), each operation its own statement in doubles: every runtime that keeps
        // IEEE doubles computes the same bits.
        private static void Series(int tenths, out double cos, out double sin)
        {
            double a = tenths * TenthRadians;
            double a2 = a * a;
            double hc = 1.0, hs = 1.0;
            for (int k = 11; k >= 1; k--)
            {
                double dc = (2.0 * k - 1.0) * (2.0 * k);
                double ds = (2.0 * k) * (2.0 * k + 1.0);
                double tc = a2 / dc;
                tc = tc * hc;
                hc = 1.0 - tc;
                double ts = a2 / ds;
                ts = ts * hs;
                hs = 1.0 - ts;
            }
            cos = hc;
            sin = a * hs;
        }

        // ---- The bodies --------------------------------------------------------------------------------------------------

        // The angle (tenths) whose unit vector points most nearly along (dx, dy): the table's greatest dot product, ties to
        // the lower angle; (0, 0) reads the floor's front (0, -1), as RegentRule.InLane does. No trigonometry: the scene and
        // the simulation aim the beam alike (it starts pointing away from the hero). One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int BearingTenths(float dx, float dy)
        {
            if (float.IsNaN(dx) || float.IsNaN(dy) || float.IsInfinity(dx) || float.IsInfinity(dy))
                throw new ArgumentOutOfRangeException(nameof(dx));
            if (dx == 0f && dy == 0f)
                return 3 * QuarterTenths;
            int best = 0;
            float most = float.NegativeInfinity;
            for (int i = 0; i < TurnTenths; i++)
            {
                float d = (float)((float)(UnitTable[2 * i] * dx) + (float)(UnitTable[2 * i + 1] * dy));
                if (d > most)
                {
                    most = d;
                    best = i;
                }
            }
            return best;
        }

        // The beam's turning rate, tenths of a degree a second, for a turn of turnSeconds.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float TurnRate(float turnSeconds)
        {
            if (!(turnSeconds > 0f) || float.IsInfinity(turnSeconds))
                throw new ArgumentOutOfRangeException(nameof(turnSeconds));
            return (float)(TurnTenths / turnSeconds);
        }

        // One frame's step of the beam, whole tenths: rate x dt and the remainder carried from the frame before, rounded
        // ((int)((float)(...) + .5f)); the new remainder is carried in carry (in [-0.5, 0.5)). One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int StepTenths(float rate, float deltaTime, ref float carry)
        {
            if (float.IsNaN(rate) || float.IsInfinity(rate) || rate < 0f)
                throw new ArgumentOutOfRangeException(nameof(rate));
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            float want = (float)((float)(rate * deltaTime) + carry);
            int whole = (int)(float)(want + .5f);
            carry = (float)(want - whole);
            return whole;
        }

        // A wedge's width in whole tenths of a degree.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int WedgeTenths(float degrees) => (int)(float)((float)(degrees * 10f) + .5f);

        // Whether (px, py) stands in the beam from (bossX, bossY) at tenths, reach long and halfWidth either side: the Regent's
        // lane (RegentRule.InLane, square at both ends) from him through his beam's unit point - from his lens (from 0), or
        // with from above 0 from that far out along it (research: the beam lit on the floor past his feet). One body, never
        // inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool InBeam(float px, float py, float bossX, float bossY, int tenths, float reach, float halfWidth,
            float from = 0f)
        {
            float ux = BeamUnitX(tenths), uy = BeamUnitY(tenths);
            if (!(from > 0f))
                return RegentRule.InLane(px, py, bossX, bossY, (float)(bossX + ux), (float)(bossY + uy), reach, halfWidth);
            float ax = (float)(bossX + (float)(ux * from)), ay = (float)(bossY + (float)(uy * from));
            return RegentRule.InLane(px, py, ax, ay, (float)(ax + ux), (float)(ay + uy), (float)(reach - from), halfWidth);
        }

        // Whether the beam's light from his lens at (bossX, bossY) to (px, py) is stopped by a solid cell of the map (docs/71
        // A1b): the walker stands in its shadow. False without a map. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Shaded(OpenMap map, float px, float py, float bossX, float bossY) =>
            map != null && map.SolidBetween(bossX, bossY, px, py);

        // Whether one of his landings is too soon after another (docs/71 A1b): sinceOther seconds since the other landed (the
        // beam for his sextant, his sextant for the beam), within spacing of it; never with spacing 0. One body, never
        // inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool Spaced(float sinceOther, float spacing) =>
            spacing > 0f && !float.IsNaN(sinceOther) && sinceOther <= spacing;

        // His sextant held (docs/71 A1b): the spot's hold (MyrrRule.HoldsHook: from the mark until the recovery after the burn,
        // never for a hero at his feet as the mark went down); and, his feet or not, within spacing of the beam's landing
        // (sinceBeam, seconds since it struck the walker), of the spot's landing (sinceSpot, seconds since it burnt the
        // walker), and of the spot's blow on a walker standing in its ring (inSpot, spotDueIn: WardenSlamClock.BlowDueIn) -
        // so neither the beam nor the spot lands within spacing of his sextant. Infinity for none. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool SextantHeld(bool spotHolds, bool free, float sinceBeam, bool inSpot, float spotDueIn,
            float sinceSpot, float spacing) =>
            MyrrRule.HoldsHook(spotHolds, free) || Spaced(sinceBeam, spacing) || (inSpot && Spaced(spotDueIn, spacing)) ||
            Spaced(sinceSpot, spacing);

        // The sun spot's damage: share at the floor's blow scale (WardenRule.BlowShare) of the hero's maximum
        // (MyrrRule.SnareDamage). One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float SpotDamage(float maximumHealth, float share, float blowScale) =>
            MyrrRule.SnareDamage(maximumHealth, WardenRule.BlowShare(share, blowScale));

        // The beam's damage: share at the floor's blow scale of the hero's maximum. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float BeamDamage(float maximumHealth, float share, float blowScale) =>
            MyrrRule.SnareDamage(maximumHealth, WardenRule.BlowShare(share, blowScale));
    }

    // The Astronomer's levers (docs/71 A1): every number of AstronomerRule, the defaults as the rule has them; the simulation
    // sweeps them (FoundryLevers.AstronomerLevers), the scene will play the defaults.
    public sealed class AstronomerLevers
    {
        public float BeamReach = AstronomerRule.BeamReach;
        public float BeamWidth = AstronomerRule.BeamWidth;
        public float TurnSeconds = AstronomerRule.TurnSeconds;
        public float TurnSecondsPhaseTwo = AstronomerRule.TurnSecondsPhaseTwo;
        public float WedgeDegrees = AstronomerRule.WedgeDegrees;
        public float WedgeDegreesPhaseTwo = AstronomerRule.WedgeDegreesPhaseTwo;
        public float BeamShare = AstronomerRule.BeamShare;
        public float FlareSeconds = AstronomerRule.FlareSeconds;
        // Phase two's reversal at each full turn (off: the beam keeps turning one way, faster).
        public bool Reverses = true;
        public int PassTenths = AstronomerRule.PassTenths;
        // docs/71 A1b: the beam stopped by solid cells (off: through walls, A1 as built), and his landings' spacing (0: none).
        public bool Occluded = AstronomerRule.Occluded;
        public float SpacingSeconds = AstronomerRule.SpacingSeconds;
        public float DwellSeconds = AstronomerRule.DwellSeconds;
        // Research (docs/71 section 12): the beam lit on the floor only from this far out along it (0: from his lens, as
        // docs/71 3.3 has it); 1.5, his feet, leaves a hero at his feet to his sextant alone.
        public float BeamFrom;
        public float SpotEvery = AstronomerRule.SpotEvery;
        public float SpotEveryPhaseTwo = AstronomerRule.SpotEveryPhaseTwo;
        public float SpotTelegraph = AstronomerRule.SpotTelegraph;
        public float SpotRadius = AstronomerRule.SpotRadius;
        public float SpotShare = AstronomerRule.SpotShare;
        // Phase two's called tide (off: no squeeze, the floor's own tides alone - research).
        public bool Calls = true;
        public float CallWarningSeconds = AstronomerRule.CallWarningSeconds;
        public float CallRiseUnitsPerSecond = AstronomerRule.CallRiseUnitsPerSecond;
        public float CallLineY = AstronomerRule.CallLineY;
        public float CallEbbUnitsPerSecond = AstronomerRule.CallEbbUnitsPerSecond;
        // Research: the called ash drains while it rises too (docs/71 3.3's "85 % with a draining rise"); off, on its hold.
        public bool DrainsWhileRising;
        public float FeetReach = AstronomerRule.FeetReach;

        public AstronomerLevers Copy() => (AstronomerLevers)MemberwiseClone();

        public float HalfWidth => (float)(BeamWidth * .5f);

        // Throws on levers no fight can keep: a length, a time or a speed that is not positive, a wedge outside [0, 180), a
        // share outside [0, 1], a pass outside a turn, a spot whose beat is shorter than its telegraph.
        public void Check()
        {
            Positive(BeamReach, nameof(BeamReach));
            Positive(BeamWidth, nameof(BeamWidth));
            Positive(TurnSeconds, nameof(TurnSeconds));
            Positive(TurnSecondsPhaseTwo, nameof(TurnSecondsPhaseTwo));
            Positive(FlareSeconds, nameof(FlareSeconds));
            Positive(SpotTelegraph, nameof(SpotTelegraph));
            Positive(SpotRadius, nameof(SpotRadius));
            Positive(CallRiseUnitsPerSecond, nameof(CallRiseUnitsPerSecond));
            Positive(CallEbbUnitsPerSecond, nameof(CallEbbUnitsPerSecond));
            if (!(WedgeDegrees >= 0f && WedgeDegrees < 180f) || !(WedgeDegreesPhaseTwo >= 0f && WedgeDegreesPhaseTwo < 180f))
                throw new ArgumentOutOfRangeException(nameof(WedgeDegrees), "A wedge is in [0, 180) degrees.");
            Share(BeamShare, nameof(BeamShare));
            Share(SpotShare, nameof(SpotShare));
            if (PassTenths < 1 || PassTenths > AstronomerRule.TurnTenths)
                throw new ArgumentOutOfRangeException(nameof(PassTenths), "A pass is at most a turn.");
            if (!(BeamFrom >= 0f && BeamFrom < BeamReach))
                throw new ArgumentOutOfRangeException(nameof(BeamFrom), "The beam is lit from his lens to short of its reach.");
            if (!(SpotEvery >= SpotTelegraph) || float.IsInfinity(SpotEvery) || !(SpotEveryPhaseTwo >= SpotTelegraph) ||
                float.IsInfinity(SpotEveryPhaseTwo))
                throw new ArgumentOutOfRangeException(nameof(SpotEvery), "The spot's beat holds its telegraph.");
            if (!(CallWarningSeconds >= 0f) || float.IsInfinity(CallWarningSeconds))
                throw new ArgumentOutOfRangeException(nameof(CallWarningSeconds));
            if (float.IsNaN(CallLineY) || float.IsInfinity(CallLineY))
                throw new ArgumentOutOfRangeException(nameof(CallLineY));
            if (!(FeetReach >= 0f) || float.IsInfinity(FeetReach))
                throw new ArgumentOutOfRangeException(nameof(FeetReach));
            if (!(SpacingSeconds >= 0f) || float.IsInfinity(SpacingSeconds))
                throw new ArgumentOutOfRangeException(nameof(SpacingSeconds));
            if (!(DwellSeconds >= 0f) || float.IsInfinity(DwellSeconds))
                throw new ArgumentOutOfRangeException(nameof(DwellSeconds));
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

    // The lens sweep (docs/71 3.3): the beam's angle as an integer of tenths of a degree, its direction (+1 counter-clockwise
    // on the floor, -1 clockwise), dark and still while the lens focuses a sun spot, and in phase two its reversal at each
    // full turn after a flare. Stepped by the scene (A2's AstronomerService) and the simulation alike, one frame at a time,
    // and frozen by the reveal (neither steps it then). Each walker keeps its own memory of its last strike (an int the caller
    // holds, NoStrike before the first), as BellClock.Strikes' walkers keep their last toll.
    public sealed class LensSweep
    {
        public enum Step : byte
        {
            None,
            // A full turn done in phase two: the beam stands, the lens's ring flares.
            Flare,
            // The flare done: the beam turns back the other way.
            Reversed
        }

        // A walker's memory before the beam has struck it.
        public const int NoStrike = int.MinValue;

        private readonly AstronomerLevers _levers;
        private float _carry;
        private float _flareLeft;
        private int _sinceReversal;

        public LensSweep(AstronomerLevers levers = null)
        {
            _levers = (levers ?? new AstronomerLevers()).Copy();
            _levers.Check();
            Direction = 1;
        }

        public AstronomerLevers Levers => _levers;
        // The beam's angle, tenths of a degree in [0, 3600), counter-clockwise from the floor's +x.
        public int Tenths { get; private set; }
        // +1 counter-clockwise, -1 clockwise.
        public int Direction { get; private set; }
        // The direction the beam turns next: through a flare, the reversed one.
        public int NextDirection => Flaring ? -Direction : Direction;
        // Tenths travelled since the fight began, any direction: the walkers' memories count from it.
        public int Travelled { get; private set; }
        public bool PhaseTwo { get; private set; }
        // The lens focuses a sun spot: the beam is dark and still.
        public bool Focusing { get; private set; }
        // Phase two's flare at a full turn: the beam is lit and still.
        public bool Flaring { get; private set; }
        // 0 as the flare begins, 1 as the beam turns back; 0 with no flare.
        public float FlareProgress => Flaring ? Math.Min(1f, 1f - _flareLeft / _levers.FlareSeconds) : 0f;
        // Seconds of the flare left (0 with none).
        public float FlareSecondsLeft => Flaring ? _flareLeft : 0f;
        public int Reversals { get; private set; }
        // The beam strikes (it is lit): everywhere but in the focus.
        public bool Lit => !Focusing;
        public float Reach => _levers.BeamReach;
        public float HalfWidth => _levers.HalfWidth;
        // The pale wedge ahead of the beam (tenths), the phase's.
        public int WedgeTenths => AstronomerRule.WedgeTenths(PhaseTwo ? _levers.WedgeDegreesPhaseTwo : _levers.WedgeDegrees);
        // The turning rate (tenths a second), the phase's.
        public float Rate => AstronomerRule.TurnRate(PhaseTwo ? _levers.TurnSecondsPhaseTwo : _levers.TurnSeconds);
        public float UnitX => AstronomerRule.BeamUnitX(Tenths);
        public float UnitY => AstronomerRule.BeamUnitY(Tenths);

        // The fight begins: the beam aimed at tenths (away from the hero), turning counter-clockwise, phase one.
        public void Start(int tenths)
        {
            Tenths = AstronomerRule.Wrap(tenths);
            Direction = 1;
            Travelled = 0;
            PhaseTwo = false;
            Focusing = false;
            Flaring = false;
            Reversals = 0;
            _carry = 0f;
            _flareLeft = 0f;
            _sinceReversal = 0;
        }

        // One frame of the fight: phaseTwo below half his health (kept once crossed), focusing while a sun spot's telegraph
        // runs (the beam dark and still, the flare's clock waiting too). What happened on it.
        public Step Advance(float deltaTime, bool phaseTwo, bool focusing)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (phaseTwo && !PhaseTwo)
            {
                // The first reversal comes a full turn after phase two begins.
                PhaseTwo = true;
                _sinceReversal = 0;
            }
            Focusing = focusing;
            if (focusing)
                return Step.None;
            if (Flaring)
            {
                _flareLeft = (float)(_flareLeft - deltaTime);
                if (_flareLeft > 0f)
                    return Step.None;
                Flaring = false;
                _flareLeft = 0f;
                Direction = -Direction;
                Reversals++;
                _sinceReversal = 0;
                _carry = 0f;
                return Step.Reversed;
            }
            int step = AstronomerRule.StepTenths(Rate, deltaTime, ref _carry);
            Step happened = Step.None;
            if (PhaseTwo && _levers.Reverses && step >= AstronomerRule.TurnTenths - _sinceReversal)
            {
                // The turn completes on this frame: the beam stops at its end and flares.
                step = AstronomerRule.TurnTenths - _sinceReversal;
                Flaring = true;
                _flareLeft = _levers.FlareSeconds;
                _carry = 0f;
                happened = Step.Flare;
            }
            Tenths = AstronomerRule.Wrap(Tenths + Direction * step);
            Travelled += step;
            _sinceReversal += step;
            return happened;
        }

        // Whether (x, y) stands in the beam from (bossX, bossY) as it points now, lit or not.
        public bool InBeam(float x, float y, float bossX, float bossY) =>
            AstronomerRule.InBeam(x, y, bossX, bossY, Tenths, _levers.BeamReach, _levers.HalfWidth, _levers.BeamFrom);
        // Research: how far out along the beam it is lit (0 from his lens).
        public float From => _levers.BeamFrom;

        // Whether (x, y) stands in the shadow of a solid cell of map from his lens (docs/71 A1b; never with Occluded off or
        // without a map).
        public bool Shaded(OpenMap map, float x, float y, float bossX, float bossY) =>
            _levers.Occluded && AstronomerRule.Shaded(map, x, y, bossX, bossY);

        // Whether the lit beam strikes a walker at (x, y) on this frame of deltaTime - once a pass: memory is the walker's
        // (NoStrike before the first strike), set to the beam's travel as it strikes; struck again only PassTenths of travel
        // later. dwell is the walker's seconds in the light this pass (0 to begin with): it grows by deltaTime each frame the
        // walker stands in the lit lane, out of a solid cell's shadow on map (Occluded), its pass not spent, and goes back
        // to 0 the frame it does not; the beam strikes once it reaches DwellSeconds (docs/71 A1b) - but not within
        // SpacingSeconds of his sextant's landing on the walker (sinceSextant, seconds; infinity for none): it strikes once
        // the spacing is past if the walker is still in the light. One body.
        public bool Strikes(ref int memory, ref float dwell, float deltaTime, float x, float y, float bossX, float bossY,
            OpenMap map = null, float sinceSextant = float.PositiveInfinity)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (!Lit || !InBeam(x, y, bossX, bossY) || (memory != NoStrike && Travelled - memory < _levers.PassTenths) ||
                Shaded(map, x, y, bossX, bossY))
            {
                dwell = 0f;
                return false;
            }
            dwell = (float)(dwell + deltaTime);
            if (dwell < _levers.DwellSeconds || AstronomerRule.Spaced(sinceSextant, _levers.SpacingSeconds))
                return false;
            memory = Travelled;
            dwell = 0f;
            return true;
        }

        // Strikes for a walker the light has already rested on (its dwell full): struck now if it stands in the lit lane, its
        // pass not spent (the tests' and the validator's read of the lane).
        public bool Strikes(ref int memory, float x, float y, float bossX, float bossY)
        {
            float dwell = _levers.DwellSeconds;
            return Strikes(ref memory, ref dwell, 0f, x, y, bossX, bossY);
        }

        // The rule of the two (docs/71 3.3, "the lens holds one light at a time"): a walker the sun spot burnt has had this
        // pass's light - the beam strikes it again only PassTenths of travel later, so the spot and the beam never land on one
        // walker together (the beam relights the frame the spot burns).
        public void Burnt(ref int memory) => memory = Travelled;
    }

    // Where the called tide stands on the floor's clock.
    public enum CalledTidePhase
    {
        // Not called, or ebbed away after his fall.
        Quiet = 0,
        // Called: the line jumps to CallLineY and turns ember; no ash moves yet.
        Warning = 1,
        // The called front walks north to its line (it slows; it drains only on DrainsWhileRising).
        Rising = 2,
        // The called front stands at its line (it slows and drains) until his fall.
        Holding = 3,
        // After his fall the called front walks back south.
        Ebbing = 4
    }

    // The Starving Tide (docs/71 3.3, the owner's permanent squeeze): the floor's ash (AshTide) called up to a line at half
    // the Astronomer's health and held there until his fall. Every answer is a function of the floor's clock and length the
    // caller passes, the call's and the release's clocks recorded (Call, Release), so the scene and the simulation ask the
    // same question and get the same answer. The ash with the call is the floor's front or the called one, whichever lies
    // farther north (FrontY); a point in it slows (InAsh) and drains while the called front holds - or in the floor's own ash,
    // always (Drains). One AshExposure pays both, the floor's tick.
    public sealed class CalledTide
    {
        private float _calledAt = float.NaN;
        private float _releasedAt = float.NaN;

        public CalledTide(AshTide floor, AstronomerLevers levers = null)
        {
            Floor = floor ?? throw new ArgumentNullException(nameof(floor));
            AstronomerLevers l = (levers ?? new AstronomerLevers()).Copy();
            l.Check();
            if (!(l.CallLineY > floor.BasinSouthY))
                throw new ArgumentOutOfRangeException(nameof(levers), "The called line lies north of the basin's south wall.");
            LineY = l.CallLineY;
            WarningSeconds = l.CallWarningSeconds;
            RiseUnitsPerSecond = l.CallRiseUnitsPerSecond;
            EbbUnitsPerSecond = l.CallEbbUnitsPerSecond;
            DrainsWhileRising = l.DrainsWhileRising;
        }

        public AshTide Floor { get; }
        public float LineY { get; }
        public float WarningSeconds { get; }
        public float RiseUnitsPerSecond { get; }
        public float EbbUnitsPerSecond { get; }
        public bool DrainsWhileRising { get; }
        public bool Called => !float.IsNaN(_calledAt);
        public bool Released => !float.IsNaN(_releasedAt);
        // The floor's clock at the call (NaN before), at his fall (NaN before), and as the called front sets out.
        public float CalledAt => _calledAt;
        public float ReleasedAt => _releasedAt;
        public float RiseAt => (float)(_calledAt + WarningSeconds);

        // He calls the tide at the floor's clock (once).
        public void Call(float floorSeconds)
        {
            if (float.IsNaN(floorSeconds) || float.IsInfinity(floorSeconds) || floorSeconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(floorSeconds));
            if (Called)
                throw new InvalidOperationException("The tide is called once.");
            _calledAt = floorSeconds;
        }

        // He falls at the floor's clock: the called ash ebbs from where it stands (nothing before the call; once).
        public void Release(float floorSeconds)
        {
            if (float.IsNaN(floorSeconds) || float.IsInfinity(floorSeconds))
                throw new ArgumentOutOfRangeException(nameof(floorSeconds));
            if (!Called || Released)
                return;
            _releasedAt = Math.Max(floorSeconds, _calledAt);
        }

        // The called front alone (floor y): the basin's south wall before its rise; from the floor's front where it stands
        // as the rise sets out, north at RiseUnitsPerSecond to the line, held there; after his fall walking back south at
        // EbbUnitsPerSecond from where it stood. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public float CalledFrontY(float floorSeconds, float floorLengthSeconds)
        {
            if (!Called)
                return Floor.BasinSouthY;
            if (Released && floorSeconds >= _releasedAt)
            {
                float stood = Raised(_releasedAt, floorLengthSeconds);
                float ebbed = (float)(EbbUnitsPerSecond * (float)(floorSeconds - _releasedAt));
                return Math.Max(Floor.BasinSouthY, (float)(stood - ebbed));
            }
            return Raised(floorSeconds, floorLengthSeconds);
        }

        private float Raised(float floorSeconds, float floorLengthSeconds)
        {
            float riseAt = RiseAt;
            if (floorSeconds < riseAt)
                return Floor.BasinSouthY;
            float from = Floor.FrontY(riseAt, floorLengthSeconds);
            return Math.Min(LineY, (float)(from + (float)(RiseUnitsPerSecond * (float)(floorSeconds - riseAt))));
        }

        // The ash's north edge with the call: the floor's front or the called one, whichever lies farther north. One body,
        // never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public float FrontY(float floorSeconds, float floorLengthSeconds) =>
            Math.Max(Floor.FrontY(floorSeconds, floorLengthSeconds), CalledFrontY(floorSeconds, floorLengthSeconds));

        // Whether the floor point (x, y) is in the ash, the call's included (it slows there): the hall's full width south of
        // FrontY, or the floor's own rule for the passage below the basin. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool InAsh(float floorSeconds, float floorLengthSeconds, float x, float y)
        {
            if (float.IsNaN(x) || float.IsNaN(y))
                throw new ArgumentOutOfRangeException(nameof(y));
            if (y >= Floor.BasinSouthY)
                return y < FrontY(floorSeconds, floorLengthSeconds);
            return Floor.InAsh(floorSeconds, floorLengthSeconds, x, y);
        }

        // Whether the called front stands at its line now (before his fall).
        public bool Holds(float floorSeconds, float floorLengthSeconds) =>
            Called && !(Released && floorSeconds >= _releasedAt) && floorSeconds >= RiseAt &&
            CalledFrontY(floorSeconds, floorLengthSeconds) >= LineY;

        // Whether the point (x, y) drains: in the floor's own ash always; in the called ash only while it holds (or, with
        // DrainsWhileRising, from its rise), never after his fall. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool Drains(float floorSeconds, float floorLengthSeconds, float x, float y)
        {
            if (Floor.InAsh(floorSeconds, floorLengthSeconds, x, y))
                return true;
            if (!Called || !(y >= Floor.BasinSouthY) || !(y < CalledFrontY(floorSeconds, floorLengthSeconds)))
                return false;
            if (Released && floorSeconds >= _releasedAt)
                return false;
            return DrainsWhileRising ? floorSeconds >= RiseAt : Holds(floorSeconds, floorLengthSeconds);
        }

        // Whether the point is in the called ash but not the floor's own (the call's part of the floor).
        public bool InCalledAshOnly(float floorSeconds, float floorLengthSeconds, float x, float y) =>
            Called && y >= Floor.BasinSouthY && y < CalledFrontY(floorSeconds, floorLengthSeconds) &&
            !Floor.InAsh(floorSeconds, floorLengthSeconds, x, y);

        public CalledTidePhase Phase(float floorSeconds, float floorLengthSeconds)
        {
            if (!Called || floorSeconds < _calledAt)
                return CalledTidePhase.Quiet;
            if (Released && floorSeconds >= _releasedAt)
                return CalledFrontY(floorSeconds, floorLengthSeconds) > Floor.BasinSouthY ? CalledTidePhase.Ebbing : CalledTidePhase.Quiet;
            if (floorSeconds < RiseAt)
                return CalledTidePhase.Warning;
            return Holds(floorSeconds, floorLengthSeconds) ? CalledTidePhase.Holding : CalledTidePhase.Rising;
        }
    }
}
