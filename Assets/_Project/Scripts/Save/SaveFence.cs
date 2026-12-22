using System;
using System.Collections.Generic;

namespace Cryptforge.Save
{
    // What keeps "Delete my data" deleted (SavedData.Erase). The scene that asked for it still holds the old profile and its
    // stores, and any of them may save once more before it goes: a pause, the achievements as the app leaves, telemetry's
    // buffered lines as the recorder is destroyed. A store takes its folder's number as it is made (Of) and writes nothing
    // once the number has moved on (Passed); the next scene's stores are made after the deletion and write as ever.
    // A folder's own number, so a test's folder never stops another's. A deliberate exception to the no-static-state rule,
    // like UnsavedProfile: the stores it stops live in several scenes and in none. Locked: a store may be made off the main
    // thread.
    public static class SaveFence
    {
        private static readonly Dictionary<string, int> Raised = new Dictionary<string, int>(StringComparer.Ordinal);

        public static int Of(string directory)
        {
            lock (Raised)
                return Raised.TryGetValue(directory, out int number) ? number : 0;
        }

        // The folder was emptied since the store that took this number was made: what the store holds is of the old game.
        public static bool Passed(string directory, int number) => Of(directory) != number;

        public static void Raise(string directory)
        {
            lock (Raised)
                Raised[directory] = Of(directory) + 1;
        }
    }
}
