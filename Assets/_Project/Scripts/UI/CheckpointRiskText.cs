using Cryptforge.Localisation;
using Cryptforge.Progression;

namespace Cryptforge.UI
{
    // The stop's risk line under each card's own words (development/first-run.txt): both cards already say the gold carried
    // so far is safe, which is true of both (RunState.SecureGold at Climb), so the line says the one thing that differs -
    // what is still at risk, in the HUD readout's word. The half is EconomyConfig.AtRiskGoldLoss as authored
    // (CheckpointRiskTests holds the words to it).
    public static class CheckpointRiskText
    {
        public const int Size = 26;

        public static string Line(CheckpointKind kind) => kind == CheckpointKind.Extract
            ? Loc.Text("first_run.risk_extract", "At risk: nothing")
            : Loc.Text("first_run.risk_climb", "At risk: what you earn from here (half if you fall)");

        // The card's description with its risk line under it, in the colour given.
        public static string Under(string description, CheckpointKind kind, string colourHex) =>
            description + "\n<size=" + Size + "><color=#" + colourHex + ">" + Line(kind) + "</color></size>";
    }
}
