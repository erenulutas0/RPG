using Cryptforge.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Cryptforge.Tests
{
    // A line of the pause screen's detailed readout as the pause shows it. RunHud keeps its enemy, relic and gold lines
    // while the panel is hidden and writes them as the pause opens (RunHud.WriteDetails), so a test that reads one without
    // pausing - or where the run cannot pause, a choice open or the run over - has them written first, as the pause would.
    internal static class PauseReadout
    {
        internal static string Line(string name)
        {
            Write();
            return GameObject.Find(name).GetComponent<Text>().text;
        }

        // The readout's kept lines written to their labels, as the pause writes them as it opens.
        internal static void Write()
        {
            RunHud hud = Object.FindFirstObjectByType<RunHud>();
            if (hud != null)
                hud.WriteDetails();
        }
    }
}
