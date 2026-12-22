using Cryptforge.Save;

namespace Cryptforge.Core
{
    // What the resume offer shows: nothing, a kept climb to go on with, the question before that climb is ended, or why a
    // climb that was kept cannot go on.
    public enum ResumeScreen
    {
        None = 0,
        Offer = 1,
        Confirm = 2,
        Notice = 3
    }

    // Why a kept climb cannot go on, as the player is told it (docs/83 section 2).
    public enum ResumeReason
    {
        None = 0,
        AnotherBuild = 1,
        NewerFormat = 2,
        Damaged = 3,
        // Everything else: the checkpoint reads, but this build and profile cannot take the climb back, or its restore threw.
        Changed = 4
    }

    // The three buttons. Primary is the big one, in the same place on every screen.
    public enum ResumeButton
    {
        Primary = 0,
        NewRun = 1,
        EndClimb = 2
    }

    // What a press asks of the scene.
    public enum ResumeStep
    {
        None = 0,
        // The kept climb goes on.
        GoOn = 1,
        // The kept climb is ended and a fresh run is offered.
        EndClimb = 2,
        // The notice was read: a fresh run is offered. There is no climb to end.
        NewRun = 3
    }

    // The resume offer's rules (docs/75 section 15, option A of the design): which screen a start shows, and what a press or
    // the back button does on it. Pure, so Tools/CombatChecks tests it; ResumeOfferView draws it and CombatSetup carries out
    // the step a press returns.
    //   - A climb is never ended by one tap: New run only opens the question, and End climb stands elsewhere on the screen.
    //   - A double tap is safe: every change of screen begins the input delay again, one press is answered once, and Resume
    //     keeps its place on the question, so the second tap of a double tap there goes on with the climb.
    //   - The back button closes the question and does nothing else: it never ends a climb, starts one or leaves the offer.
    public sealed class ResumeOffer
    {
        // Seconds the buttons take no press after a screen shows, as the map choice's (MapChoiceView.InputDelay).
        public const float InputDelay = .35f;

        private float _enabledAt = float.PositiveInfinity;
        private int _heldFrame;

        public ResumeScreen Screen { get; private set; }
        public ResumeReason Reason { get; private set; }
        // A step was returned: nothing answers any more, and the screen stands until the scene closes it.
        public bool IsAnswered { get; private set; }
        public bool IsOpen => Screen != ResumeScreen.None;

        // The offer for a start. asks: this start asks the player anything at all (where the map choice would open); without
        // it a climb goes on at once and a refusal is only logged. resumable: this build and profile take the climb back.
        // climbOver: the profile's ledger says the climb's run ended or another began since, so its checkpoint is a leftover
        // (its deletion failed, or waits for a save to land). The player left that climb and is told nothing.
        public static ResumeOffer For(bool asks, CheckpointRead read, bool resumable, bool climbOver)
        {
            var offer = new ResumeOffer();
            // Refused: its restore failed earlier in this session and was told then; only the file is still there.
            if (!asks || read == CheckpointRead.None || read == CheckpointRead.Refused)
                return offer;
            if (read == CheckpointRead.Resumed && resumable)
                offer.Screen = ResumeScreen.Offer;
            else if (!climbOver)
            {
                offer.Screen = ResumeScreen.Notice;
                offer.Reason = ReasonFor(read);
            }
            return offer;
        }

        // The reason a refused checkpoint is told with. One that reads (Resumed) was refused by what it holds.
        public static ResumeReason ReasonFor(CheckpointRead read) => read switch
        {
            CheckpointRead.None => ResumeReason.None,
            CheckpointRead.AnotherBuild => ResumeReason.AnotherBuild,
            CheckpointRead.NewerFormat => ResumeReason.NewerFormat,
            CheckpointRead.Damaged => ResumeReason.Damaged,
            _ => ResumeReason.Changed
        };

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
                _enabledAt = now + InputDelay;
        }

        public bool TakesPresses(float now) => IsOpen && !IsAnswered && now >= _enabledAt;

        public ResumeStep Press(ResumeButton button, float now, int frame)
        {
            if (!TakesPresses(now))
                return ResumeStep.None;
            switch (Screen)
            {
                case ResumeScreen.Offer when button == ResumeButton.NewRun:
                    Screen = ResumeScreen.Confirm;
                    Hold(frame);
                    return ResumeStep.None;
                case ResumeScreen.Offer when button == ResumeButton.Primary:
                case ResumeScreen.Confirm when button == ResumeButton.Primary:
                    return Answer(ResumeStep.GoOn);
                case ResumeScreen.Confirm when button == ResumeButton.EndClimb:
                    return Answer(ResumeStep.EndClimb);
                case ResumeScreen.Notice when button == ResumeButton.Primary:
                    return Answer(ResumeStep.NewRun);
                default:
                    return ResumeStep.None;
            }
        }

        // The back button; true when it closed the question. It waits for no delay: it is not a stray tap on the screen, and
        // closing the question gives nothing away.
        public bool Back(int frame)
        {
            if (IsAnswered || Screen != ResumeScreen.Confirm)
                return false;
            Screen = ResumeScreen.Offer;
            Hold(frame);
            return true;
        }

        // The restore threw, before the offer opened or as the player chose to go on: the notice takes its place.
        public void Fail(int frame)
        {
            Screen = ResumeScreen.Notice;
            Reason = ResumeReason.Changed;
            IsAnswered = false;
            Hold(frame);
        }

        private ResumeStep Answer(ResumeStep step)
        {
            IsAnswered = true;
            return step;
        }
    }
}
