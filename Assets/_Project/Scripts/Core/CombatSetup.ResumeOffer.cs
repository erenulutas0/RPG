using Cryptforge.Progression;
using Cryptforge.Save;
using Cryptforge.UI;
using UnityEngine;

namespace Cryptforge.Core
{
    // The resume offer's part of the scene (docs/75 section 15, development/resume.txt): the player is asked before a kept
    // climb goes on, and told why one cannot. It opens where the map choice would (DevelopmentStart.OffersMapChoice); a start
    // a development file decides (the scene tests, the autopilot) resumes at once and logs a refusal, as before the offer.
    //
    // The scene is built as the resume builds it, whatever the answer: the climb is restored in Awake and stands frozen under
    // the offer (RunPause.SetHeld), its telemetry and its first wave not begun. Resume lets go of it, with no second load.
    // Ending the climb loads the scene again, which finds no checkpoint and starts as any fresh run does.
    public sealed partial class CombatSetup
    {
        private ResumeOffer _resumeOffer;
        private ResumeOfferView _resumeOfferView;

        // The restored climb waits for the player's answer.
        public bool IsOfferingResume { get; private set; }

        // The offer's own view, for tests and captures; null when nothing was asked or told.
        internal ResumeOfferView ResumeOfferView => _resumeOfferView;

        // LoadClimb found a checkpoint, and it can be resumed or not. One the profile's ledger refuses is a leftover: the climb
        // ended, or the player began another since.
        private void NoteClimbFound(CheckpointRead read, RunCheckpoint checkpoint, ClimbStateData state, bool resumable)
        {
            bool over = checkpoint != null && state != null &&
                        ClimbResumeRule.LedgerProblem(Profile.Gear, _profileStore.RevisionInHand, checkpoint.Seed, state) != null;
            _resumeOffer = ResumeOffer.For(DevelopmentStart.OffersMapChoice(), read, resumable, over);
        }

        // Before anything of the run begins (Awake), and again when the climb failed as it was let go.
        private void HoldForTheResumeOffer()
        {
            IsOfferingResume = IsResumedClimb && _resumeOffer != null && _resumeOffer.IsOpen;
            if (!IsOfferingResume)
                return;
            Pause.SetAwaitingStart(true);
            Pause.SetHeld(true);
            LetScreenSleep();
        }

        // The offer over the restored climb, or the notice over the map choice. A restore that threw has its notice here too:
        // the half-restored scene stays frozen under it until the player has read it, and is then loaded again.
        private void OpenResumeOffer()
        {
            if (_resumeOffer == null || !_resumeOffer.IsOpen)
                return;
            if (_resumeFailed)
                _resumeOffer.Fail(Time.frameCount);
            _resumeOfferView = gameObject.AddComponent<ResumeOfferView>();
            _resumeOfferView.Initialize(this, _resumeOffer);
        }

        // The step a press on the offer returned (ResumeOfferView).
        internal void AnswerResumeOffer(ResumeStep step)
        {
            switch (step)
            {
                case ResumeStep.GoOn:
                    ResumeTheClimb();
                    break;
                case ResumeStep.EndClimb:
                    EndTheKeptClimb();
                    break;
                case ResumeStep.NewRun when IsResumedClimb:
                    // Its restore threw: this scene is no run to start from.
                    RestartRun();
                    break;
                case ResumeStep.NewRun:
                    _resumeOfferView.Close();
                    if (TryGetComponent(out MapChoiceView maps))
                        maps.HoldInput();
                    break;
            }
        }

        private void ResumeTheClimb()
        {
            // The run's telemetry goes on first (BeginRun), still frozen: counters no run can hold fail the resume here.
            BeginRun();
            if (_resumeFailed)
            {
                HoldForTheResumeOffer();
                _resumeOffer.Fail(Time.frameCount);
                _resumeOfferView.Refresh();
                return;
            }
            IsOfferingResume = false;
            _resumeOfferView.Close();
            if (_hero.TryGetComponent(out HeroMovementInput movement))
                movement.Release();
            // An offer the gate left open has stood under this one longer than its own delay.
            var choices = FindFirstObjectByType<RunChoiceView>(FindObjectsInactive.Include);
            if (choices != null)
                choices.HoldInput();
            Pause.SetHeld(false);
            GoOnWithTheClimb();
        }

        // The climb's run is ended in the profile's ledger as any run's end marks it, and saved, before the checkpoint goes: a
        // checkpoint whose deletion fails is then refused as an ended climb's instead of being offered again. What the gates
        // banked stays. The scene loads again and starts as every fresh run does (no checkpoint; RunBank begins the new
        // climb's ledger).
        private void EndTheKeptClimb()
        {
            Profile.Gear.EndClimb(Run.Seed);
            SaveProfile();
            _climb.Clear();
            RestartRun();
        }
    }
}
