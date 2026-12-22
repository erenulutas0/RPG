namespace Cryptforge.Core
{
    public enum SettingsScreen
    {
        Closed = 0,
        Page = 1,
        Credits = 2,
        // The question before the player's data is deleted.
        Question = 3,
        // A file could not be deleted; the game stands on data that is half gone, so the only ways on are again or a reload.
        Failed = 4
    }

    public enum SettingsButton
    {
        Back = 0,
        Credits = 1,
        // Opens the question, no more.
        Delete = 2,
        // The question's yes, and Failed's "try again": in the middle of the screen, never where Delete stood.
        Confirm = 3,
        // The question's no, and Failed's way out: where Delete stood.
        Keep = 4
    }

    // What a press asks of the view.
    public enum SettingsStep
    {
        None = 0,
        Close = 1,
        Erase = 2,
        Reload = 3
    }

    // The settings page's rules (docs/59 section 9): which screen stands, and what a press or the phone's back button does on
    // it. Pure, so Tools/CombatChecks tests it; SettingsView draws it and carries the step out.
    //   - Nothing is deleted by one press, nor by a double tap: Delete only opens the question, the yes stands elsewhere on the
    //     screen, the no stands where Delete was, and every change of screen begins the input delay again.
    //   - Deleting is closed during a run: the run in play would have no profile under it.
    public sealed class SettingsFlow
    {
        private readonly PressDelay _delay = new PressDelay();
        // The deletion ran and the scene is about to load: nothing answers any more.
        private bool _isDone;

        public SettingsScreen Screen { get; private set; }
        public bool CanDelete { get; private set; }

        public void Open(bool canDelete, int frame)
        {
            CanDelete = canDelete;
            _isDone = false;
            Show(SettingsScreen.Page, frame);
        }

        public void Hold(int frame) => _delay.Hold(frame);

        public void Tick(float now, int frame) => _delay.Tick(now, frame);

        public bool TakesPresses(float now) => Screen != SettingsScreen.Closed && !_isDone && _delay.IsOver(now);

        public SettingsStep Press(SettingsButton button, float now, int frame)
        {
            if (!TakesPresses(now))
                return SettingsStep.None;
            switch (button)
            {
                case SettingsButton.Back:
                    return Back(frame);
                case SettingsButton.Credits when Screen == SettingsScreen.Page:
                    Show(SettingsScreen.Credits, frame);
                    return SettingsStep.None;
                case SettingsButton.Delete when Screen == SettingsScreen.Page && CanDelete:
                    Show(SettingsScreen.Question, frame);
                    return SettingsStep.None;
                case SettingsButton.Confirm when Screen == SettingsScreen.Question || Screen == SettingsScreen.Failed:
                    return SettingsStep.Erase;
                case SettingsButton.Keep when Screen == SettingsScreen.Question || Screen == SettingsScreen.Failed:
                    return Back(frame);
                default:
                    return SettingsStep.None;
            }
        }

        // The phone's back button, one screen back. It waits for no delay: it is no stray tap, and it never deletes.
        public SettingsStep Back(int frame)
        {
            if (_isDone)
                return SettingsStep.None;
            switch (Screen)
            {
                case SettingsScreen.Page:
                    Screen = SettingsScreen.Closed;
                    return SettingsStep.Close;
                case SettingsScreen.Credits:
                case SettingsScreen.Question:
                    Show(SettingsScreen.Page, frame);
                    return SettingsStep.None;
                case SettingsScreen.Failed:
                    _isDone = true;
                    return SettingsStep.Reload;
                default:
                    return SettingsStep.None;
            }
        }

        // The deletion ran: with everything gone the scene loads again, otherwise the player is told.
        public SettingsStep Erased(bool all, int frame)
        {
            if (all)
            {
                _isDone = true;
                return SettingsStep.Reload;
            }
            Show(SettingsScreen.Failed, frame);
            return SettingsStep.None;
        }

        private void Show(SettingsScreen screen, int frame)
        {
            Screen = screen;
            Hold(frame);
        }
    }
}
