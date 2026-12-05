using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // docs/62 section 13, the double-tap jump probe (2026-12-05): the owner's answers 4A (a double tap on the floating stick's
    // field) and 5B (the jump passes terrain; strikes and marked areas still land where the hero's shadow stands), with
    // docs/research/2026-12-05_acik_harita_tasarim_temelleri_TR.md section B's numbers - every one a named starting value to
    // tune on the S23, its sweep range beside it. Only the Outworks phase jumps (EncounterController.Jump, behind
    // development/outworks.txt): never a hall, the forge or a boss room, never a release build, never the Descent
    // simulation. Pure: DoubleTapRecognizer reads the taps, HeroJump flies the arc.
    public static class JumpRule
    {
        // ---- The double tap (section B's input table) ---------------------------------------------------------------------

        // A tap: released within TapSeconds of its press, never straying more than TapSlopDp from where it pressed - a drag
        // past that, even one that comes back, is no tap; so the release of a walking drag never is one.
        public const float TapSeconds = .13f; // (0.10-0.16)
        public const float TapSlopDp = 8f; // (6-12)
        // The second press: within GapSeconds of the first tap's release, within PressReachDp of the first tap's press -
        // two quick sticks set apart on the screen do not jump.
        public const float GapSeconds = .2f; // (0.16-0.25)
        public const float PressReachDp = 32f; // (24-40)
        // The second press holds still (TapSlopDp) for StabilitySeconds, and the jump launches once at the window's end - or
        // at a valid short release within it. Held on, the same finger is the stick; its release launches nothing more.
        public const float StabilitySeconds = .035f; // (0.020-0.050)
        // The walk's heading is remembered this long after the stick last steered: a double tap within it jumps that way, a
        // later one hops where the hero stands.
        public const float WalkMemorySeconds = .45f; // (0.35-0.60)

        // ---- Density-independent pixels ----------------------------------------------------------------------------------

        // A dp is a pixel at Android's baseline density. A screen that reports no density (Screen.dpi 0: the Editor in batch
        // mode, the odd phone) is read as FallbackDpi, Android's xhdpi: the S23 reports about 425, and a slop read too tight
        // on a dense screen loses taps, while one read loose only lets a slightly longer touch count as one.
        public const float BaselineDpi = 160f;
        public const float FallbackDpi = 320f;

        // Screen pixels per dp on a screen of dpi.
        public static float PixelsPerDp(float dpi) =>
            (dpi > 0f && !float.IsInfinity(dpi) ? dpi : FallbackDpi) / BaselineDpi;

        // ---- The arc (section B's "Yay ve risk") -------------------------------------------------------------------------

        // A jump flies FlightSeconds, Range units along the floor (Range / FlightSeconds = 4.36 units a second against the
        // foundry walk's 3.5), its body peaking PeakHeight world units above its shadow, which keeps the ground; the stick may
        // turn its heading by at most SteerDegrees off the launch's while it flies.
        public const float FlightSeconds = .55f; // (0.45-0.65)
        public const float Range = 2.4f; // (2.0-2.8)
        public const float PeakHeight = .8f; // (0.6-1.0)
        public const float SteerDegrees = 25f; // (15-35)
        // One charge, coming back RechargeSeconds after the landing; a press while none waits is dropped, never queued. The
        // recharge was 3.0 until the owner's S23 session of 2026-12-05 (13 jumps, 25 presses refused, 21 of them in the
        // cooldown): 2.5, the sweep's low end (docs/65 B4a).
        public const int Charges = 1; // (1-2)
        public const float RechargeSeconds = 2.5f; // (2.5-4.0)

        // ---- The button (section B's accessibility) ----------------------------------------------------------------------

        // development/jump-button.txt's button: about this many dp across, at the bottom right beside the skills.
        public const float ButtonDp = 52f; // (48-60)

        // ---- The marks ---------------------------------------------------------------------------------------------------

        // The dust a landing raises, and the dust that shows the edge a jump stopped at, last this long.
        public const float DustSeconds = .35f;

        // ---- The ready cue (docs/65 B4a, the owner's S23 session) --------------------------------------------------------

        // A small glow under the hero's feet lights when the charge is back - for the double tap as for the button, no
        // text - with a short swell as it comes back (ReadyFlashSeconds, from ReadyFlashScale times its size and full
        // alpha), then holds at ReadyAlpha while the jump stays ready; dark while the charge recharges or the hero flies.
        public const float ReadyAlpha = .42f;
        public const float ReadyFlashSeconds = .35f;
        public const float ReadyFlashScale = 1.7f;
        // Its radius on the floor, floor units (the hero's contact shadow is about 0.45).
        public const float ReadyRadius = .5f;

        // How high above its shadow the body flies at progress (0 at the take-off, 1 at the landing): a parabola peaking at
        // PeakHeight halfway. One body, never inlined.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static float ArcLift(float progress)
        {
            float t = progress < 0f ? 0f : progress > 1f ? 1f : progress;
            return 4f * PeakHeight * t * (1f - t);
        }

        // The launch's heading (hx, hy, of unit length) turned toward the stick's steer (sx, sy) by at most SteerDegrees, of
        // unit length. A steer within the stick's dead band (HeroMotion's 0.05), or one straight back with nothing to either
        // side, turns nothing; any other turns toward its side, by its angle up to the limit.
        public static void Steered(float hx, float hy, float sx, float sy, out float x, out float y)
        {
            x = hx;
            y = hy;
            float length = (float)Math.Sqrt(sx * sx + sy * sy);
            if (!(length >= .05f))
                return;
            float dot = (hx * sx + hy * sy) / length;
            float cross = (hx * sy - hy * sx) / length;
            if (cross == 0f && dot <= 0f)
                return;
            float angle = (float)Math.Atan2(cross, dot);
            float limit = SteerDegrees * (float)Math.PI / 180f;
            if (angle > limit)
                angle = limit;
            else if (angle < -limit)
                angle = -limit;
            float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);
            x = hx * cos - hy * sin;
            y = hx * sin + hy * cos;
        }
    }
}
