using System.Collections.Generic;
using Cryptforge.Localisation;

namespace Cryptforge.Progression.Achievements
{
    // The name and the one-line condition of every achievement the live scene can grant (AchievementLive), the English
    // beside its key as everywhere (Loc); the Turkish is docs/83 section 4's draft, for the owner. Only seen behind
    // development/achievements.txt.
    public static class AchievementWords
    {
        private static readonly Dictionary<string, (LocText Name, LocText Description)> Words = new Dictionary<string, (LocText, LocText)>
        {
            // Vanguard
            ["ach_vanguard_first_shift"] = (new LocText("ach_vanguard_first_shift.name", "First Shift"),
                new LocText("ach_vanguard_first_shift.description", "Survive your first minute as Vanguard.")),
            ["ach_vanguard_proper_form"] = (new LocText("ach_vanguard_proper_form.name", "Proper Form"),
                new LocText("ach_vanguard_proper_form.description", "Defeat 20 enemies with Sword without using a skill.")),
            ["ach_vanguard_hammer_time"] = (new LocText("ach_vanguard_hammer_time.name", "Hammer Time"),
                new LocText("ach_vanguard_hammer_time.description", "Hit five enemies with one Forge Burst.")),
            ["ach_vanguard_hard_as_iron"] = (new LocText("ach_vanguard_hard_as_iron.name", "Hard as Iron"),
                new LocText("ach_vanguard_hard_as_iron.description", "Take Iron Skin five times in one run.")),
            ["ach_vanguard_hold_the_door"] = (new LocText("ach_vanguard_hold_the_door.name", "Hold the Door"),
                new LocText("ach_vanguard_hold_the_door.description", "Survive 12 seconds within reach of eight foes.")),
            ["ach_vanguard_no_easy_debt"] = (new LocText("ach_vanguard_no_easy_debt.name", "No Easy Debt"),
                new LocText("ach_vanguard_no_easy_debt.description", "Clear The Foundry without stepping into an altar.")),
            ["ach_vanguard_iron_resolve"] = (new LocText("ach_vanguard_iron_resolve.name", "Iron Resolve"),
                new LocText("ach_vanguard_iron_resolve.description", "Prevent 40 damage during a single Iron Resolve.")),
            ["ach_vanguard_a_second_door"] = (new LocText("ach_vanguard_a_second_door.name", "A Second Door"),
                new LocText("ach_vanguard_a_second_door.description", "Trigger Second Wind, then defeat an elite in the same run.")),
            ["ach_vanguard_the_unbroken_watch"] = (new LocText("ach_vanguard_the_unbroken_watch.name", "The Unbroken Watch"),
                new LocText("ach_vanguard_the_unbroken_watch.description", "Defeat Forge Warden without taking damage from the boss.")),
            // Ilya
            ["ach_ilya_a_spark_of_trouble"] = (new LocText("ach_ilya_a_spark_of_trouble.name", "A Spark of Trouble"),
                new LocText("ach_ilya_a_spark_of_trouble.description", "Apply Burn to 10 different enemies in one run.")),
            ["ach_ilya_ash_to_ash"] = (new LocText("ach_ilya_ash_to_ash.name", "Ash to Ash"),
                new LocText("ach_ilya_ash_to_ash.description", "Defeat three enemies with Burn damage within four seconds.")),
            ["ach_ilya_a_little_venting"] = (new LocText("ach_ilya_a_little_venting.name", "A Little Venting"),
                new LocText("ach_ilya_a_little_venting.description", "Hit five burning foes with one Crucible Vent.")),
            ["ach_ilya_hot_footwork"] = (new LocText("ach_ilya_hot_footwork.name", "Hot Footwork"),
                new LocText("ach_ilya_hot_footwork.description", "Step out of the pit's ring before it erupts, then defeat three enemies with Burn within two seconds.")),
            ["ach_ilya_kindling_chain"] = (new LocText("ach_ilya_kindling_chain.name", "Kindling Chain"),
                new LocText("ach_ilya_kindling_chain.description", "Spread Burn through four enemies from one falling foe.")),
            ["ach_ilya_too_hot_to_hold"] = (new LocText("ach_ilya_too_hot_to_hold.name", "Too Hot to Hold"),
                new LocText("ach_ilya_too_hot_to_hold.description", "Defeat an elite while Flame Sigil is active.")),
            ["ach_ilya_against_the_flame"] = (new LocText("ach_ilya_against_the_flame.name", "Against the Flame"),
                new LocText("ach_ilya_against_the_flame.description", "Defeat Forge Warden with Burn delivering the final blow.")),
            ["ach_ilya_controlled_combustion"] = (new LocText("ach_ilya_controlled_combustion.name", "Controlled Combustion"),
                new LocText("ach_ilya_controlled_combustion.description", "Defeat ten foes with one Crucible Vent.")),
            ["ach_ilya_no_fuel_wasted"] = (new LocText("ach_ilya_no_fuel_wasted.name", "No Fuel Wasted"),
                new LocText("ach_ilya_no_fuel_wasted.description", "Fell five enemies with the pit's eruptions and clear the floor without being burnt by the pit.")),
            // Nix
            ["ach_nix_mind_the_gap"] = (new LocText("ach_nix_mind_the_gap.name", "Mind the Gap"),
                new LocText("ach_nix_mind_the_gap.description", "Avoid a marked Warden slam with Phase Dash.")),
            ["ach_nix_bleeding_edge"] = (new LocText("ach_nix_bleeding_edge.name", "Bleeding Edge"),
                new LocText("ach_nix_bleeding_edge.description", "Defeat five bleeding enemies within six seconds.")),
            ["ach_nix_the_clean_escape"] = (new LocText("ach_nix_the_clean_escape.name", "The Clean Escape"),
                new LocText("ach_nix_the_clean_escape.description", "Extract with less than 25% health after a floor boss.")),
            ["ach_nix_never_there"] = (new LocText("ach_nix_never_there.name", "Never There"),
                new LocText("ach_nix_never_there.description", "Defeat Forge Warden without being hit by any marked slam.")),
            // Orr
            ["ach_orr_built_to_stay"] = (new LocText("ach_orr_built_to_stay.name", "Built to Stay"),
                new LocText("ach_orr_built_to_stay.description", "Survive 90 seconds as Bastion.")),
            ["ach_orr_a_proper_shield"] = (new LocText("ach_orr_a_proper_shield.name", "A Proper Shield"),
                new LocText("ach_orr_a_proper_shield.description", "Prevent 100 damage with your defenses in one run.")),
            ["ach_orr_someone_to_protect"] = (new LocText("ach_orr_someone_to_protect.name", "Someone to Protect"),
                new LocText("ach_orr_someone_to_protect.description", "Prevent 150 damage within one Molten Guard.")),
            ["ach_orr_patient_stone"] = (new LocText("ach_orr_patient_stone.name", "Patient Stone"),
                new LocText("ach_orr_patient_stone.description", "Clear The Foundry without using Molten Guard.")),
            ["ach_orr_the_whole_weight"] = (new LocText("ach_orr_the_whole_weight.name", "The Whole Weight"),
                new LocText("ach_orr_the_whole_weight.description", "Take three Warden slams under Molten Guard, then defeat the Warden.")),
            // Tess
            ["ach_tess_lightning_rod"] = (new LocText("ach_tess_lightning_rod.name", "Lightning Rod"),
                new LocText("ach_tess_lightning_rod.description", "Defeat an elite within five seconds of deploying Coil Anchor.")),
            ["ach_tess_all_circuits_live"] = (new LocText("ach_tess_all_circuits_live.name", "All Circuits Live"),
                new LocText("ach_tess_all_circuits_live.description", "Defeat Forge Warden during Overclock.")),
            // Any hero
            ["ach_first_footstep"] = (new LocText("ach_first_footstep.name", "First Footstep"),
                new LocText("ach_first_footstep.description", "Enter The Foundry.")),
            ["ach_the_furnace_remembers"] = (new LocText("ach_the_furnace_remembers.name", "The Furnace Remembers"),
                new LocText("ach_the_furnace_remembers.description", "Open the Anvil after your first defeat.")),
            ["ach_a_better_bargain"] = (new LocText("ach_a_better_bargain.name", "A Better Bargain"),
                new LocText("ach_a_better_bargain.description", "Step into an altar.")),
            ["ach_hot_potato"] = (new LocText("ach_hot_potato.name", "Hot Potato"),
                new LocText("ach_hot_potato.description", "Defeat five enemies with one eruption of the pit.")),
            ["ach_open_for_business"] = (new LocText("ach_open_for_business.name", "Open for Business"),
                new LocText("ach_open_for_business.description", "Use The Forge during a run.")),
            ["ach_what_could_go_wrong"] = (new LocText("ach_what_could_go_wrong.name", "What Could Go Wrong?"),
                new LocText("ach_what_could_go_wrong.description", "Step into two altars on one floor.")),
            ["ach_no_more_waiting"] = (new LocText("ach_no_more_waiting.name", "No More Waiting"),
                new LocText("ach_no_more_waiting.description", "Defeat Forge Warden for the first time.")),
            ["ach_upward_bound"] = (new LocText("ach_upward_bound.name", "Upward Bound"),
                new LocText("ach_upward_bound.description", "Reach Quicksilver Vaults.")),
            ["ach_one_more_page"] = (new LocText("ach_one_more_page.name", "One More Page"),
                new LocText("ach_one_more_page.description", "Evolve a weapon with a matching tome.")),
            ["ach_keep_your_receipt"] = (new LocText("ach_keep_your_receipt.name", "Keep Your Receipt"),
                new LocText("ach_keep_your_receipt.description", "Extract safely with at least one relic.")),
            ["ach_dont_blink"] = (new LocText("ach_dont_blink.name", "Don't Blink"),
                new LocText("ach_dont_blink.description", "Escape a Warden slam marker at the last moment.")),
            ["ach_a_quiet_bell"] = (new LocText("ach_a_quiet_bell.name", "A Quiet Bell"),
                new LocText("ach_a_quiet_bell.description", "Clear a floor without stepping into an altar.")),
            ["ach_another_tomorrow"] = (new LocText("ach_another_tomorrow.name", "Another Tomorrow"),
                new LocText("ach_another_tomorrow.description", "Survive 45 seconds of the Final Swarm, then walk out.")),
            ["ach_double_or_nothing"] = (new LocText("ach_double_or_nothing.name", "Double or Nothing"),
                new LocText("ach_double_or_nothing.description", "Extract after stepping into three altars in one run.")),
            ["ach_found_not_bought"] = (new LocText("ach_found_not_bought.name", "Found, Not Bought"),
                new LocText("ach_found_not_bought.description", "Defeat a floor boss without opening a chest in that run.")),
            ["ach_the_unpaid_debt"] = (new LocText("ach_the_unpaid_debt.name", "The Unpaid Debt"),
                new LocText("ach_the_unpaid_debt.description", "Extract after clearing the first two floors without stepping into an altar.")),
        };

        public static bool Has(string id) => id != null && Words.ContainsKey(id);

        // An id without words (one the scene cannot grant) names itself.
        public static string Name(string id) => Has(id) ? Words[id].Name.ToString() : id;

        public static string Description(string id) => Has(id) ? Words[id].Description.ToString() : string.Empty;
    }
}
