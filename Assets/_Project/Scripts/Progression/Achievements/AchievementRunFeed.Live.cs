using System;
using System.Collections.Generic;
using System.Globalization;

namespace Cryptforge.Progression.Achievements
{
    // What is true of a kill, a hit or a slam as it lands: the engine's tags, as one value the live scene makes without
    // allocating.
    [Flags]
    public enum AchievementFacts
    {
        None = 0,
        BySword = 1,
        ByBurn = 2,
        ByVent = 4,
        Elite = 8,
        DuringSigil = 16,
        Bleeding = 32,
        Burning = 64,
        DuringOverclock = 128,
        DuringMoltenGuard = 256,
        HarmRead = 512
    }

    // The moments only the running game can tell (docs/76 section 3.2): the ones neither the telemetry's lines nor the
    // simulation's record holds. AchievementService hands them over as they happen, in one stream with the feed's own.
    public sealed partial class AchievementRunFeed
    {
        // Crowded's tag: eight foes within three floor units (AchievementCrowdWatch).
        public const string EightFoes = "eight";
        // SlamDodged's tag: out of the mark only at the last moment (AchievementSlamDodge).
        public const string LastMoment = "last_moment";
        public const string Burn = "burn";

        private static readonly KeyValuePair<AchievementFacts, string>[] FactTags =
        {
            new KeyValuePair<AchievementFacts, string>(AchievementFacts.BySword, "by_sword"),
            new KeyValuePair<AchievementFacts, string>(AchievementFacts.ByBurn, "by_burn"),
            new KeyValuePair<AchievementFacts, string>(AchievementFacts.ByVent, "by_vent"),
            new KeyValuePair<AchievementFacts, string>(AchievementFacts.Elite, "elite"),
            new KeyValuePair<AchievementFacts, string>(AchievementFacts.DuringSigil, "during_sigil"),
            new KeyValuePair<AchievementFacts, string>(AchievementFacts.Bleeding, "bleeding"),
            new KeyValuePair<AchievementFacts, string>(AchievementFacts.Burning, "burning"),
            new KeyValuePair<AchievementFacts, string>(AchievementFacts.DuringOverclock, "during_overclock"),
            new KeyValuePair<AchievementFacts, string>(AchievementFacts.DuringMoltenGuard, "during_molten_guard"),
            new KeyValuePair<AchievementFacts, string>(AchievementFacts.HarmRead, AchievementCatalogue.HarmRead)
        };

        private static readonly string[] SpreadTag = { "spread" };
        private static readonly string[] EightTag = { EightFoes };
        private static readonly string[] LastMomentTag = { LastMoment };

        // Each combination met so far, its tags once made: a floor's kills repeat a handful.
        private readonly Dictionary<int, string[]> _tags = new Dictionary<int, string[]>();
        // Names of the foes one cast struck: the cast tells how many, not which, and in one cast none is struck twice.
        private readonly List<string> _struckNames = new List<string>();

        // An enemy felled. cast: the use of a skill that felled it, null for none.
        public void Killed(string enemy, AchievementFacts facts, string cast, long gameMs) =>
            WriteLive(AchievementEvents.EnemyKilled, gameMs, enemy, null, cast, 0, Tags(facts));

        // One use of a skill struck this many foes at once.
        public void Struck(string abilityId, int foes, AchievementFacts facts, string cast, long gameMs)
        {
            for (int i = 0; i < foes; i++)
            {
                if (i == _struckNames.Count)
                    _struckNames.Add("struck" + i.ToString(CultureInfo.InvariantCulture));
                WriteLive(AchievementEvents.EnemyHit, gameMs, abilityId, _struckNames[i], cast, 0, Tags(facts));
            }
        }

        // An unlit enemy caught fire from the hero's own hit. enemy names that one body's life, not its kind.
        public void Lit(string enemy, long gameMs) => WriteLive(AchievementEvents.StatusApplied, gameMs, Burn, enemy, null, 0, null);

        // A burning enemy's fall passed its fire to this one; fall names the fall.
        public void Caught(string enemy, string fall, long gameMs) =>
            WriteLive(AchievementEvents.StatusApplied, gameMs, Burn, enemy, fall, 0, SpreadTag);

        // What the hero's armour kept off since the last call, in whole points. abilityId and cast: the guard it stood under.
        public void Mitigated(string abilityId, string cast, long amount, long gameMs) =>
            WriteLive(AchievementEvents.DamageMitigated, gameMs, abilityId, null, cast, amount, null);

        // Seconds in a row with eight foes at the hero's side.
        public void Crowded(long seconds, long gameMs) => WriteLive(AchievementCatalogue.Crowded, gameMs, null, null, null, seconds, EightTag);

        // Out of the pit's band after standing in it through its warning.
        public void DodgedPit(long gameMs) => WriteLive(AchievementCatalogue.PitDodged, gameMs, Pit, null, null, 0, null);

        public void DodgedSlam(string bossId, bool lastMoment, long gameMs) =>
            WriteLive(AchievementCatalogue.SlamDodged, gameMs, bossId, null, null, 0, lastMoment ? LastMomentTag : null);

        // Phase Dash's guard turned the slam away.
        public void TurnedSlam(string bossId, long gameMs) => WriteLive(AchievementCatalogue.SlamTurned, gameMs, bossId, null, null, 0, null);

        public void Slammed(string bossId, AchievementFacts facts, long gameMs) =>
            WriteLive(AchievementCatalogue.SlamHit, gameMs, bossId, null, null, 0, Tags(facts));

        public void FelledBoss(string bossId, AchievementFacts facts, long gameMs) =>
            WriteLive(AchievementEvents.BossKilled, gameMs, bossId, null, null, 0, Tags(facts));

        public void RelicTriggered(string relicId, long gameMs) =>
            WriteLive(AchievementCatalogue.RelicTriggered, gameMs, relicId, null, null, 0, null);

        public void OpenedAnvil(long gameMs) => WriteLive(AchievementCatalogue.AnvilOpened, gameMs, null, null, null, 0, null);

        private string[] Tags(AchievementFacts facts)
        {
            if (facts == AchievementFacts.None)
                return null;
            if (_tags.TryGetValue((int)facts, out string[] tags))
                return tags;
            var list = new List<string>();
            foreach (KeyValuePair<AchievementFacts, string> fact in FactTags)
            {
                if ((facts & fact.Key) != 0)
                    list.Add(fact.Value);
            }
            tags = list.ToArray();
            _tags.Add((int)facts, tags);
            return tags;
        }

        private void WriteLive(string kind, long gameMs, string subject, string target, string group, long value, string[] tags)
        {
            _gameMs = Math.Max(_gameMs, gameMs);
            _sink(new AchievementEvent(kind, RunId, ++_sequence, _gameMs, HeroId, FloorId, subject, target, group, value, tags));
        }
    }
}
