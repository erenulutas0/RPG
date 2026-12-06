using System;
using Cryptforge.Combat;

namespace Cryptforge.Art
{
    // docs/66 step M1: which new floor a development run plays and on what. development/new-floor.txt
    // (DevelopmentStart.NewFloorSwitch) names it: "choir" or "observatory" - either case, the line trimmed - picks the Choir of
    // Gears (ChoirOfGearsLayout, its rule the bell: FloorHazard.Bell, BellRule) or the Ashen Observatory
    // (AshenObservatoryLayout, its rule the ash tide: FloorHazard.AshTide, AshTideRule); any other text means the Choir. No file,
    // or an empty one, is no new floor. The scene (EncounterController.NewFloor.cs) plays floor 1 of the foundry on the map: its
    // rooms at the map's sites (OpenMapSites, with the floor's hazard), the Warden out of its gate as the stand-in boss. Pure,
    // so the scene and the tests read one rule; each run builds its own map (OpenMap keeps its hero's field, one run's).
    public static class NewFloorStart
    {
        // The keys a run names (run_start's new_floor) and the file's words for them.
        public const string Choir = "choir";
        public const string Observatory = "observatory";
        // The floor any other text names.
        public const string DefaultKey = Choir;

        // The key a switch's first line names, or null for no line (no file, or nothing in it).
        public static string KeyFromSwitch(string line)
        {
            if (line == null)
                return null;
            string text = line.Trim();
            if (text.Length == 0)
                return null;
            return string.Equals(text, Observatory, StringComparison.OrdinalIgnoreCase) ? Observatory : DefaultKey;
        }

        // The layout of a key: the Observatory's for its key, the Choir's for any other.
        public static OpenMapLayout Layout(string key) =>
            string.Equals(key, Observatory, StringComparison.Ordinal) ? AshenObservatoryLayout.Layout : ChoirOfGearsLayout.Layout;

        // The floor's rule at its centre (the sites' hazard): the ash tide on the Observatory, the bell on the Choir.
        public static FloorHazard Hazard(string key) =>
            string.Equals(key, Observatory, StringComparison.Ordinal) ? FloorHazard.AshTide : FloorHazard.Bell;

        // A run's own map, built fresh from its layout.
        public static OpenMap Build(string key) => Layout(key).Build();

        // The floor's sites on a run's map: its markers (E, D1-D4, F, G, Y1-Y2) and its hazard.
        public static OpenMapSites Sites(OpenMap map, string key)
        {
            if (map == null)
                throw new ArgumentNullException(nameof(map));
            return new OpenMapSites(map, Hazard(key));
        }

        // The floor's length a rule reads its last minute against (AshTide: "the caller passes the floor's length", docs/66
        // 7.3): the clock the floor's gate opens at (FloorDefinition.FoundryGateNotBeforeSeconds, floor 1's 210 s), or the floor
        // clock's overrun (HordeClock.TargetSeconds) where the floor's gate holds for no clock.
        public static float FloorLength(float gateNotBeforeSeconds)
        {
            if (float.IsNaN(gateNotBeforeSeconds) || gateNotBeforeSeconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(gateNotBeforeSeconds));
            return gateNotBeforeSeconds > 0f ? gateNotBeforeSeconds : HordeClock.TargetSeconds;
        }
    }
}
