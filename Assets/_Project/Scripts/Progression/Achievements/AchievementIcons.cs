using System;
using System.Collections.Generic;

namespace Cryptforge.Progression.Achievements
{
    // Which of the game's own icons an achievement's badge shows: the id of the skill, weapon, card or relic it is about.
    // Null for the eight about a place or a choice, which have no icon of their own yet (ArtDirection 2026-12-17
    // achievements-ui names their emblems as a later art task): their badge shows the forge's stud.
    public static class AchievementIcons
    {
        private static readonly Dictionary<string, string> Icons = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "ach_vanguard_first_shift", "weapon_sword" },
            { "ach_vanguard_proper_form", "line_sword_damage" },
            { "ach_vanguard_hammer_time", "ability_forge_burst" },
            { "ach_vanguard_hard_as_iron", "upgrade_armor" },
            { "ach_vanguard_hold_the_door", "upgrade_health" },
            { "ach_vanguard_no_easy_debt", "tome_force" },
            { "ach_vanguard_iron_resolve", "ability_iron_resolve" },
            { "ach_vanguard_a_second_door", "relic_second_wind" },
            { "ach_vanguard_the_unbroken_watch", "upgrade_health_evolved" },
            { "ach_ilya_a_spark_of_trouble", "weapon_staff" },
            { "ach_ilya_ash_to_ash", "line_staff_damage" },
            { "ach_ilya_a_little_venting", "ability_crucible_vent" },
            { "ach_ilya_hot_footwork", "upgrade_move_speed" },
            { "ach_ilya_kindling_chain", "line_staff_area" },
            { "ach_ilya_too_hot_to_hold", "ability_flame_sigil" },
            { "ach_ilya_against_the_flame", "evolution_staff" },
            { "ach_ilya_controlled_combustion", "ability_crucible_vent" },
            { "ach_ilya_no_fuel_wasted", "weapon_ember_mines" },
            { "ach_nix_mind_the_gap", "ability_phase_dash" },
            { "ach_nix_bleeding_edge", "weapon_daggers" },
            { "ach_nix_the_clean_escape", "upgrade_move_speed" },
            { "ach_nix_never_there", "line_daggers_attack_speed" },
            { "ach_orr_built_to_stay", "upgrade_health" },
            { "ach_orr_a_proper_shield", "upgrade_armor" },
            { "ach_orr_someone_to_protect", "ability_molten_guard" },
            { "ach_orr_patient_stone", "weapon_gravity_anvil" },
            { "ach_orr_the_whole_weight", "ability_molten_guard" },
            { "ach_tess_lightning_rod", "ability_coil_anchor" },
            { "ach_tess_all_circuits_live", "ability_overclock" },
            { "ach_hot_potato", "weapon_magma_mortar" },
            { "ach_open_for_business", "weapon_gravity_anvil" },
            { "ach_one_more_page", "tome_precision" },
            { "ach_keep_your_receipt", "relic_second_wind" },
            { "ach_dont_blink", "upgrade_move_speed" },
            { "ach_another_tomorrow", "upgrade_stamina" },
            { "ach_double_or_nothing", "upgrade_luck" },
            { "ach_found_not_bought", "relic_counterweight" }
        };

        public static string IconOf(string id) => id != null && Icons.TryGetValue(id, out string icon) ? icon : null;
    }
}
