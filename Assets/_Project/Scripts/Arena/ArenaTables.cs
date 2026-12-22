using System;

namespace Cryptforge.Arena
{
    // The table the phone's local arena fights under, as the server takes its table from Server:Rules (ServerRules.Named).
    // Every player's is ArenaRules.FirstRelease (version 6, docs/74 section 15; docs/95 decisions 17, 21, 24): the ladders'
    // and the open offers' rivals are drawn from all six heroes, a player's build may take any of them it has unlocked
    // (ArenaProfileBuild under these rules), and a fight logs and credits docs/74's effects (ArenaText has their words).
    // "off" in development/arena-six.txt (DevelopmentStart.ArenaSixHeroes) is the arena before it: ArenaRules.Current itself,
    // version 2, so every call draws, fights and saves as it did. The shared weapons' table (version 4) is research and has
    // no name here.
    //
    // The scene passes the table wherever the arena reads one (docs/74 section 12): ArenaSaveStore.Load, ArenaLadder's
    // Opponents, Fight, OpenOffers and FightOffer, ArenaProfileBuild, and the screen's own choices. A save carried across
    // the switch is brought to the table by ArenaLadder.Restamp, which the store calls: its generated rivals are drawn again
    // in their places.
    public static class ArenaTables
    {
        public const string CurrentName = "current";
        public const string SixHeroesName = "six";
        public const string FirstReleaseName = "release";

        // The local arena's table: off is ArenaRules.Current, the very object every default reads.
        public static ArenaRules Local(bool sixHeroes) => sixHeroes ? ArenaRules.FirstRelease : ArenaRules.Current;

        // By the server's names, so a switch may say the same word as Server:Rules: "current" (or nothing), "six" and
        // "release", in any case and with spaces around; null for any other name, "shared" included.
        public static ArenaRules Named(string name)
        {
            string key = (name ?? CurrentName).Trim().ToLowerInvariant();
            if (key.Length == 0 || string.Equals(key, CurrentName, StringComparison.Ordinal))
                return ArenaRules.Current;
            if (string.Equals(key, FirstReleaseName, StringComparison.Ordinal))
                return ArenaRules.FirstRelease;
            return string.Equals(key, SixHeroesName, StringComparison.Ordinal) ? ArenaRules.SixHeroes : null;
        }
    }
}
