using System.Collections.Generic;
using Cryptforge.Analytics;
using Cryptforge.Localisation;
using Cryptforge.Monetisation;
using Cryptforge.Save;
using UnityEngine;

namespace Cryptforge.Core
{
    // "Delete my data" (docs/59 section 9), the Unity side of SavedData.Erase: what a launch holds in memory over the files is
    // let go of first - telemetry holds its file open, and Windows deletes no open file - then the files go, then the
    // preferences. The caller loads the scene again (CombatSetup.RestartRun), which finds what a first launch finds.
    public static class DataEraser
    {
        // The names of the files that could not be deleted; the player is told and may ask again. The preferences go only with
        // the last file, so a failure leaves the game in the language the player is reading.
        public static List<string> Erase()
        {
            // Monetisation holds telemetry's session.
            MonetisationRuntime.Forget();
            TelemetryRuntime.Forget();
            UnsavedProfile.Clear();
            RunStartRequest.Clear();
            List<string> left = SavedData.Erase(ProfileLocation.Resolve());
            if (left.Count > 0)
            {
                Debug.LogWarning("Delete my data: still there: " + string.Join(", ", left));
                return left;
            }
            foreach (string key in SavedData.PreferenceKeys)
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            Loc.SetLanguage(LocalisationRuntime.StartLanguage());
            return left;
        }
    }
}
