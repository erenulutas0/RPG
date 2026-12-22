using Cryptforge.Core;
using Cryptforge.Progression.Trials;

namespace Cryptforge.UI
{
    // The trial of the day on the result (docs/89): one line under the run's numbers, gold where the goal was met with what it
    // paid, quiet where it was not. It is the numbers' label's second line, inside its own box, so nothing on the screen
    // moves for it.
    public sealed partial class RunResultView
    {
        // As shown, without its colour; empty on a run of the player's own.
        public string TrialLine { get; private set; } = string.Empty;

        private void ShowTrial()
        {
            TrialService trials = _setup.Trials;
            if (trials == null || trials.Progress == null)
                return;
            TrialLine = TrialWords.Result(trials.Progress, trials.Earned, trials.Stamps.Count);
            _progressLabel.text += "\n" + AchievementUi.Coloured(TrialLine, trials.Progress.IsMet ? AchievementUi.Gold : AchievementUi.Muted);
        }
    }
}
