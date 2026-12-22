namespace Cryptforge.Core
{
    // The moment after a screen shows, or the player comes back to the app, in which its buttons take no press, so a tap meant
    // for what stood there before answers nothing. Pure; the caller passes its unscaled clock and frame.
    public sealed class PressDelay
    {
        // As the map choice's (MapChoiceView.InputDelay).
        public const float Seconds = .35f;

        private float _enabledAt = float.PositiveInfinity;
        private int _heldFrame;

        // No press from now on until the delay has run from the first frame after this one. This frame's clock may not be the
        // player's yet: the loading frame that builds the screen outlasts the delay, and the clock jumps on a return to the app.
        public void Hold(int frame)
        {
            _enabledAt = float.PositiveInfinity;
            _heldFrame = frame;
        }

        // Every frame while a screen shows, on unscaled time.
        public void Tick(float now, int frame)
        {
            if (float.IsPositiveInfinity(_enabledAt) && frame > _heldFrame)
                _enabledAt = now + Seconds;
        }

        public bool IsOver(float now) => now >= _enabledAt;
    }
}
