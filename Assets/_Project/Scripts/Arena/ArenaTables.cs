using System;

namespace Cryptforge.Arena
{
    // docs/73 task 51: the table the phone's local arena fights under, behind one switch, as the server takes its table from
    // Server:Rules (ServerRules.Named). Off is today's arena: ArenaRules.Current itself, version 2, so every call draws,
    // fights and saves as it did. On is the six heroes' table, ArenaRules.SixHeroes (version 3, docs/74): the ladders' and
    // the open offers' rivals are drawn from all six heroes, a player's build may take any of them (ArenaProfileBuild under
    // these rules), and a fight logs and credits docs/74's effects (ArenaText has their words). The shared weapons' table
    // (version 4) is research and has no name here.
    //
    // The scene passes the table wherever the arena reads one (docs/74 section 12): ArenaSaveStore.Load, ArenaLadder's
    // Opponents, Fight, OpenOffers and FightOffer, ArenaProfileBuild, and the screen's own choices. A save carried across
    // the switch is brought to the table by ArenaLadder.Restamp, which the store calls: its generated rivals are drawn again
    // in their places.
    public static class ArenaTables
    {
        public const string CurrentName = "current";
        public const string SixHeroesName = "six";

        // The local arena's table: the switch off is ArenaRules.Current, the very object every default reads.
        public static ArenaRules Local(bool sixHeroes) => sixHeroes ? ArenaRules.SixHeroes : ArenaRules.Current;

        // By the server's names, so a switch may say the same word as Server:Rules: "current" (or nothing) and "six", in
        // any case and with spaces around; null for any other name, "shared" included.
        public static ArenaRules Named(string name)
        {
            string key = (name ?? CurrentName).Trim().ToLowerInvariant();
            if (key.Length == 0 || string.Equals(key, CurrentName, StringComparison.Ordinal))
                return ArenaRules.Current;
            return string.Equals(key, SixHeroesName, StringComparison.Ordinal) ? ArenaRules.SixHeroes : null;
        }
    }
}
