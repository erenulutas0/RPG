using System;
using System.Collections.Generic;

namespace Cryptforge.Progression.Achievements
{
    // Hold the Door: seconds in a row with eight foes within three floor units (docs/76 section 2). The scene counts the
    // foes a few times a second (Period), and a count below eight starts the seconds over.
    public sealed class AchievementCrowdWatch
    {
        public const int Foes = 8;
        public const float Reach = 3f;
        public const float Period = .25f;

        private float _seconds;
        private long _told;

        // seconds passed since the last count, and the foes near now; the whole seconds held if they grew, 0 otherwise.
        public long Step(float seconds, int foes)
        {
            if (foes < Foes)
            {
                _seconds = 0f;
                _told = 0;
                return 0;
            }
            _seconds += Math.Max(0f, seconds);
            // A hair of tolerance: forty quarter seconds of float steps are ten seconds.
            long whole = (long)(_seconds + .001f);
            if (whole <= _told)
                return 0;
            _told = whole;
            return whole;
        }
    }

    // Hot Footwork's first half: the hero stood in the pit's band while the rim glowed, and was out of it at the spill.
    public sealed class AchievementPitDodge
    {
        private bool _stood;

        public void Step(bool warning, bool inBand)
        {
            if (!warning)
                _stood = false;
            else if (inBand)
                _stood = true;
        }

        // The pit spilled; whether it was dodged.
        public bool Spill(bool heroBurnt)
        {
            bool dodged = _stood && !heroBurnt;
            _stood = false;
            return dodged;
        }
    }

    // Don't Blink: out of the Warden's mark only within the last moment before the hammer lands.
    public sealed class AchievementSlamDodge
    {
        // docs/44: out within the last .3 s, unhurt. The mark itself stands 1.1 s (WardenRule.Telegraph).
        public const float Window = .3f;

        private float _sinceInside = float.PositiveInfinity;

        public void Marked() => _sinceInside = float.PositiveInfinity;

        public void Step(float seconds, bool inside) => _sinceInside = inside ? 0f : _sinceInside + Math.Max(0f, seconds);

        // The slam missed the hero; whether it stood inside until the last moment.
        public bool Missed() => _sinceInside <= Window;
    }

    // Health the armour kept off, in the whole points the engine counts: the remainder waits for the next blow, so a hundred
    // blows of .4 are 40 and not 0. A new cast starts with none of the last one's remainder.
    public sealed class AchievementKeptPoints
    {
        private string _cast;
        private float _rest;

        public long Add(string cast, float amount)
        {
            if (!string.Equals(cast, _cast, StringComparison.Ordinal))
            {
                _cast = cast;
                _rest = 0f;
            }
            if (!(amount > 0f))
                return 0;
            _rest += amount;
            long whole = (long)_rest;
            _rest -= whole;
            return whole;
        }
    }

    // What the live scene can grant (docs/76 section 3.2). An achievement whose moment nothing in the scene tells yet is not
    // shown at all: a row nobody can earn is a promise the game does not keep. All of the shipped heroes' and the general
    // ones are told; the rest are the development heroes'.
    public static class AchievementLive
    {
        private static readonly HashSet<string> Untold = new HashSet<string>(StringComparer.Ordinal)
        {
            // The unharmed distance, a wound's prime, a spawn's age, a crit's skill use.
            "ach_nix_keep_moving", "ach_nix_first_cut", "ach_nix_quick_delivery", "ach_nix_pinpoint",
            // The retort's kills, a daze's source, a crowd's share of health.
            "ach_orr_not_a_doorstop", "ach_orr_ground_rules", "ach_orr_a_wall_with_feelings", "ach_orr_reflected_heat",
            // Each arc's, shell's and coil's foes, and the floor's other hazards.
            "ach_tess_jump_start", "ach_tess_a_closed_circuit", "ach_tess_over_my_head", "ach_tess_anchor_point",
            "ach_tess_no_loose_ends", "ach_tess_not_in_the_manual", "ach_tess_grounded"
        };

        public static bool IsTold(string id) => id != null && !Untold.Contains(id);

        public static IReadOnlyCollection<string> UntoldIds => Untold;

        // Every achievement the scene can grant, whoever plays: what the running game's engine is built with.
        public static List<AchievementDefinition> All()
        {
            List<AchievementDefinition> all = AchievementCatalogue.All();
            all.RemoveAll(d => !IsTold(d.Id));
            return all;
        }

        // The catalogue's achievements the scene can grant to one of these heroes, or to any.
        public static List<AchievementDefinition> For(ICollection<string> heroIds)
        {
            List<AchievementDefinition> all = All();
            all.RemoveAll(d => d.HeroId != null && (heroIds == null || !heroIds.Contains(d.HeroId)));
            return all;
        }
    }
}
