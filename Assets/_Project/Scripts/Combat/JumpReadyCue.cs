using System;

namespace Cryptforge.Combat
{
    // docs/65 B4a's ready cue for docs/62 section 13's jump (the owner's S23 session of 2026-12-05: 25 presses refused, 21 of
    // them in the cooldown): a small glow under the hero's feet, lit while a charge waits and the hero stands on a floor that
    // jumps, dark while the charge recharges or the hero flies. When the charge comes back it swells once - from
    // JumpRule.ReadyFlashScale times its size at full alpha down to its own size at JumpRule.ReadyAlpha over
    // JumpRule.ReadyFlashSeconds - so the moment reads without a glance at the button; a hop or an edge stop, which spends
    // nothing, relights it without a swell. No text. Pure: JumpReadyView draws what this says, for the double tap and the
    // button alike, the court's probe and the open map alike.
    public sealed class JumpReadyCue
    {
        private int _charges = -1;
        private float _flash = float.PositiveInfinity;

        // Lit this frame; its alpha (0 when dark) and its size against its own (1 at rest).
        public bool IsLit { get; private set; }
        public float Alpha { get; private set; }
        public float Scale { get; private set; } = 1f;
        // Whether the swell of a charge come back is running, and how many swells there have been.
        public bool IsSwelling => !float.IsPositiveInfinity(_flash);
        public int Swells { get; private set; }

        // One frame: chargesLeft and airborne the jump's (HeroJump.ChargesLeft, IsAirborne), shown whether the jump may be
        // pressed here and now (its floor in play, the run live), deltaTime in unscaled seconds (a choice opening on the
        // moment does not hold the swell).
        public void Step(int chargesLeft, bool airborne, bool shown, float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime));
            if (chargesLeft < 0)
                throw new ArgumentOutOfRangeException(nameof(chargesLeft));
            // A charge come back: the count rose since the last frame (not the first frame's full charge).
            if (_charges >= 0 && chargesLeft > _charges)
            {
                _flash = 0f;
                Swells++;
            }
            else if (IsSwelling)
            {
                _flash += deltaTime;
                if (_flash >= JumpRule.ReadyFlashSeconds)
                    _flash = float.PositiveInfinity;
            }
            _charges = chargesLeft;
            IsLit = shown && chargesLeft > 0 && !airborne;
            if (!IsLit)
            {
                Alpha = 0f;
                Scale = 1f;
                return;
            }
            if (IsSwelling)
            {
                float t = _flash / JumpRule.ReadyFlashSeconds;
                Alpha = 1f + (JumpRule.ReadyAlpha - 1f) * t;
                Scale = JumpRule.ReadyFlashScale + (1f - JumpRule.ReadyFlashScale) * t;
                return;
            }
            Alpha = JumpRule.ReadyAlpha;
            Scale = 1f;
        }
    }
}
