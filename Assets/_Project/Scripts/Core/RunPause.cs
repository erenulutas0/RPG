using System;

namespace Cryptforge.Core
{
    // The single owner of "is the run frozen?". An open choice, the player's pause and the resume offer each hold the run,
    // and it runs again only when none does. The player cannot pause on top of a choice, which already waits, before the
    // run begins (the map choice: nothing runs yet), or after the end.
    public sealed class RunPause
    {
        private readonly RunState _run;

        public bool IsChoiceOpen { get; private set; }
        public bool IsPlayerPaused { get; private set; }
        // The run has not begun: the map choice is open (CombatSetup.IsChoosingMap) and nothing runs yet. Leaving the app
        // there opened the pause overlay under the map choice's canvas, and the run then began frozen.
        public bool IsAwaitingStart { get; private set; }
        // A resumed climb stands restored under the resume offer (CombatSetup.IsOfferingResume): frozen, so no clock the
        // checkpoint set back (a skill's cooldown, the bar) runs on while the player reads.
        public bool IsHeld { get; private set; }
        public bool IsFrozen => IsChoiceOpen || IsPlayerPaused || IsHeld;
        public bool CanPause => !_run.HasEnded && !IsFrozen && !IsAwaitingStart;
        public event Action Changed;

        public RunPause(RunState run)
        {
            _run = run ?? throw new ArgumentNullException(nameof(run));
            _run.Ended += OnRunEnded;
        }

        public void SetChoiceOpen(bool open)
        {
            if (open == IsChoiceOpen)
                return;

            IsChoiceOpen = open;
            Changed?.Invoke();
        }

        public void SetHeld(bool held)
        {
            if (held == IsHeld)
                return;

            IsHeld = held;
            Changed?.Invoke();
        }

        // Neither freezes nor releases the run: it only says whether the player may pause it yet.
        public void SetAwaitingStart(bool awaiting)
        {
            if (awaiting == IsAwaitingStart)
                return;

            IsAwaitingStart = awaiting;
            Changed?.Invoke();
        }

        public bool TryPause()
        {
            if (!CanPause)
                return false;

            IsPlayerPaused = true;
            Changed?.Invoke();
            return true;
        }

        public bool TryResume()
        {
            if (!IsPlayerPaused)
                return false;

            IsPlayerPaused = false;
            Changed?.Invoke();
            return true;
        }

        private void OnRunEnded()
        {
            if (!IsPlayerPaused)
                return;

            IsPlayerPaused = false;
            Changed?.Invoke();
        }
    }
}
