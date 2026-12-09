using Cryptforge.Localisation;

namespace Cryptforge.Progression
{
    // Which map starts the map choice (MapChoiceView, docs/53) offers: a deeper map opens once the player has reached it
    // in a real run - the Quicksilver Vaults once floor 1 is cleared, the Gloam Gardens once floor 2 is
    // (PlayerProfile.DeepestFloorCleared). The Foundry is always open; anything that is not a start never is.
    // Development starts (start-floor.txt, a test's RunStartRequest) do not ask: only the panel and StartOnMap do.
    public static class MapUnlock
    {
        // The English; the words shown are Hint's, in the language the game speaks.
        public const string HintFormat = "Clear floor {0} to unlock";

        public static bool IsOpen(int floorNumber, int deepestFloorCleared) => IsOpen(floorNumber, deepestFloorCleared, false);

        // The same with the new floors placed (docs/71 M3: the Choir of Gears a start once floor 3 is cleared, the Ashen
        // Observatory once floor 4 is) or not.
        public static bool IsOpen(int floorNumber, int deepestFloorCleared, bool floorsPlaced) =>
            DescentStart.IsStart(floorNumber, floorsPlaced) &&
            (floorNumber == DescentStart.FirstFloor || deepestFloorCleared >= floorNumber - 1);

        // How a locked map is opened: "Clear floor 1 to unlock" for the Vaults, in the language the game speaks (Loc).
        public static string Hint(int floorNumber) =>
            Loc.Format("map.unlock_hint", "Clear floor {0} to unlock", floorNumber - 1);
    }
}
