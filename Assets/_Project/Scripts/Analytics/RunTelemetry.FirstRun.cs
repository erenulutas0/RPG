using Cryptforge.Core;

namespace Cryptforge.Analytics
{
    // The new player's guidance (development/first-run.txt, docs/10 Onboarding): one line for each hint shown and one for each
    // learned, each at most once a profile (FirstRunRecord), so a closed test can tell whether a hint helps - how many learn
    // the thing alone, how many after the hint, how long into the run. The hint, the hero's ability or the step it named and
    // the times only: nothing about the person.
    public sealed partial class RunTelemetry
    {
        // Heard through the result screen too (its pointer), so not held to a run still recording; the line then carries no
        // run id, as the Anvil's do, and lifetime_run says which run it followed.
        public void ReportFirstRunHint(FirstRunMark mark)
        {
            if (_disposed || !_begun)
                return;
            string ability = FirstRunRecord.AbilityOf(mark.Key);
            TelemetryFields fields = new TelemetryFields().Add("hint", ability != null ? "skill" : mark.Key);
            if (ability != null)
                fields.Add("ability_id", ability);
            if (mark.Step != null)
                fields.Add("step", mark.Step);
            // On a hint learned: false where the player found it alone, before the hint was ever needed.
            if (mark.Learned)
                fields.Add("was_shown", mark.WasShown);
            fields.Add("active_sec", _runTime.Active);
            LifetimeTelemetry.AddCount(fields, LifetimeTelemetry.LifetimeRunKey, _lifetimeRun);
            _session.Emit(mark.Learned ? "hint_learned" : "hint_shown", fields);
        }
    }
}
