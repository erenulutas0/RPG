using System.Collections.Generic;

namespace Cryptforge.Progression.Achievements
{
    // docs/76 (task 28): docs/44's achievements that can work in the game as it is - as written, or with the changed
    // condition docs/76 section 2 gives - as data. The 18 that cannot work (Serel is not in the game; no interactable lore
    // objects; no Sever) are not here. Each reads the event kinds of AchievementEvents and the tags below; docs/76 section 3
    // says which game event each comes from (most exist as telemetry already; a few need a new signal).
    public static class AchievementCatalogue
    {
        public const string Vanguard = "hero_vanguard";
        public const string Ilya = "hero_cinder_arcanist";
        public const string Nix = "hero_riftblade";
        public const string Orr = "hero_bastion";
        public const string Tess = "hero_voltwright";

        public const string Foundry = "floor_ember_halls";
        public const string Vaults = "floor_quicksilver_vaults";
        public const string Warden = "enemy_forge_warden";

        // Event kinds beyond AchievementEvents' common ones.
        public const string SlamTurned = "slam_turned";
        public const string SlamHit = "slam_hit";
        public const string SlamDodged = "slam_dodged";
        public const string Crowded = "crowded";
        public const string Unharmed = "distance_unharmed";
        public const string RelicTriggered = "relic_triggered";
        public const string UpgradeSelected = "upgrade_selected";
        public const string AnvilOpened = "anvil_opened";
        public const string HazardEscaped = "hazard_escaped";
        public const string PitDodged = "pit_dodged";

        // A boss kill's tag (docs/73 task 50): its source read the gate boss's blows on the hero through the fight (player_damaged
        // with "boss", slam_hit), so "no harm from it" can be judged. The record and, since boss_end carries boss_harm and
        // boss_slam_hits (docs/76 section 3.1), the telemetry set it; a source that cannot read them (a log older than those
        // keys, a hall arena's boss) leaves it off, and the two harm-free kills are never granted from it rather than granted to
        // everyone.
        public const string HarmRead = "harm_read";

        private const AchievementTier E = AchievementTier.Easy;
        private const AchievementTier M = AchievementTier.Medium;
        private const AchievementTier H = AchievementTier.Hard;
        private const AchievementTier S = AchievementTier.Secret;

        private static EventFilter On(string kind, string subject = null, params string[] tags) =>
            new EventFilter { Kind = kind, Subject = subject, AllTags = tags };

        private static CounterSpec C(string name, EventFilter filter, CounterScope scope, Aggregation aggregation = Aggregation.Count, long windowMs = 0) =>
            new CounterSpec { Name = name, Filter = filter, Scope = scope, Aggregation = aggregation, WindowMs = windowMs };

        private static Check AtLeast(string counter, long n) => new Check { Counter = counter, Comparison = Comparison.AtLeast, Threshold = n };

        private static Check None(string counter) => new Check { Counter = counter, Comparison = Comparison.Exactly, Threshold = 0 };

        private static AchievementDefinition A(string id, string hero, EventFilter trigger, CounterSpec[] counters = null, params Check[] checks) =>
            new AchievementDefinition
            {
                Id = id, HeroId = hero, Trigger = trigger, Counters = counters ?? new CounterSpec[0], Checks = checks
            };

        // A counter of the trigger's own value at its largest, in the run: "the value reached N".
        private static AchievementDefinition Reaches(string id, string hero, EventFilter trigger, long n, CounterScope scope = CounterScope.Run) =>
            A(id, hero, trigger, new[] { C("v", trigger, scope, Aggregation.Max) }, AtLeast("v", n));

        // docs/44's tier letter of each (its "Zorluk" column): E easy, M medium, H hard, S secret. docs/76's changed conditions
        // keep docs/44's letter.
        private static readonly Dictionary<string, AchievementTier> Tiers = new Dictionary<string, AchievementTier>
        {
                // Vanguard
                ["ach_vanguard_first_shift"] = E,
                ["ach_vanguard_proper_form"] = E,
                ["ach_vanguard_hammer_time"] = E,
                ["ach_vanguard_hard_as_iron"] = M,
                ["ach_vanguard_hold_the_door"] = M,
                ["ach_vanguard_no_easy_debt"] = M,
                ["ach_vanguard_iron_resolve"] = M,
                ["ach_vanguard_a_second_door"] = H,
                ["ach_vanguard_the_unbroken_watch"] = H,
                // Ilya
                ["ach_ilya_a_spark_of_trouble"] = E,
                ["ach_ilya_ash_to_ash"] = E,
                ["ach_ilya_a_little_venting"] = E,
                ["ach_ilya_hot_footwork"] = M,
                ["ach_ilya_kindling_chain"] = M,
                ["ach_ilya_too_hot_to_hold"] = M,
                ["ach_ilya_against_the_flame"] = M,
                ["ach_ilya_controlled_combustion"] = H,
                ["ach_ilya_no_fuel_wasted"] = H,
                // Nix
                ["ach_nix_keep_moving"] = E,
                ["ach_nix_first_cut"] = E,
                ["ach_nix_mind_the_gap"] = E,
                ["ach_nix_quick_delivery"] = M,
                ["ach_nix_bleeding_edge"] = M,
                ["ach_nix_pinpoint"] = M,
                ["ach_nix_the_clean_escape"] = M,
                ["ach_nix_never_there"] = H,
                // Orr
                ["ach_orr_built_to_stay"] = E,
                ["ach_orr_a_proper_shield"] = E,
                ["ach_orr_not_a_doorstop"] = E,
                ["ach_orr_ground_rules"] = M,
                ["ach_orr_a_wall_with_feelings"] = M,
                ["ach_orr_reflected_heat"] = M,
                ["ach_orr_someone_to_protect"] = M,
                ["ach_orr_patient_stone"] = H,
                ["ach_orr_the_whole_weight"] = H,
                // Tess
                ["ach_tess_jump_start"] = E,
                ["ach_tess_a_closed_circuit"] = E,
                ["ach_tess_over_my_head"] = E,
                ["ach_tess_anchor_point"] = M,
                ["ach_tess_no_loose_ends"] = M,
                ["ach_tess_lightning_rod"] = M,
                ["ach_tess_not_in_the_manual"] = H,
                ["ach_tess_all_circuits_live"] = M,
                ["ach_tess_grounded"] = H,
                // Any hero
                ["ach_first_footstep"] = E,
                ["ach_the_furnace_remembers"] = E,
                ["ach_a_better_bargain"] = E,
                ["ach_hot_potato"] = E,
                ["ach_open_for_business"] = E,
                ["ach_what_could_go_wrong"] = M,
                ["ach_no_more_waiting"] = E,
                ["ach_upward_bound"] = E,
                ["ach_one_more_page"] = M,
                ["ach_keep_your_receipt"] = M,
                ["ach_dont_blink"] = M,
                ["ach_a_quiet_bell"] = M,
                ["ach_another_tomorrow"] = M,
                ["ach_double_or_nothing"] = H,
                ["ach_found_not_bought"] = H,
                ["ach_the_unpaid_debt"] = S,
        };

        // docs/44's tier of an achievement in this catalogue; Unset for an id it does not hold.
        public static AchievementTier TierOf(string id) =>
            id != null && Tiers.TryGetValue(id, out AchievementTier tier) ? tier : AchievementTier.Unset;

        public static List<AchievementDefinition> All()
        {
            var all = new List<AchievementDefinition>
            {
                // ---- Vanguard ----
                Reaches("ach_vanguard_first_shift", Vanguard, On(AchievementEvents.Survived), 60),
                A("ach_vanguard_proper_form", Vanguard, On(AchievementEvents.EnemyKilled, null, "by_sword"),
                    new[] { C("kills", On(AchievementEvents.EnemyKilled, null, "by_sword"), CounterScope.Run), C("casts", On(AchievementEvents.AbilityCast), CounterScope.Run) },
                    AtLeast("kills", 20), None("casts")),
                A("ach_vanguard_hammer_time", Vanguard, On(AchievementEvents.EnemyHit, "ability_forge_burst"),
                    new[] { C("struck", On(AchievementEvents.EnemyHit, "ability_forge_burst"), CounterScope.Group, Aggregation.Distinct) }, AtLeast("struck", 5)),
                // Changed: no armour stacks; the Iron Skin card at its five stacks.
                Reaches("ach_vanguard_hard_as_iron", Vanguard, On(UpgradeSelected, "upgrade_armor"), 5),
                // Changed: 3 floor units, 8 foes, 12 s (the scene counts the seconds).
                Reaches("ach_vanguard_hold_the_door", Vanguard, On(Crowded, null, "eight"), 12),
                A("ach_vanguard_no_easy_debt", Vanguard, On(AchievementEvents.FloorCompleted, Foundry),
                    new[] { C("altars", On(AchievementEvents.AltarTaken), CounterScope.Floor) }, None("altars")),
                // Changed: 40 prevented in one Iron Resolve (120 is more than a Vanguard's health takes in 4 s).
                A("ach_vanguard_iron_resolve", Vanguard, On(AchievementEvents.DamageMitigated, "ability_iron_resolve"),
                    new[] { C("kept", On(AchievementEvents.DamageMitigated, "ability_iron_resolve"), CounterScope.Group, Aggregation.Sum) }, AtLeast("kept", 40)),
                A("ach_vanguard_a_second_door", Vanguard, On(AchievementEvents.EnemyKilled, null, "elite"),
                    new[] { C("wind", On(RelicTriggered, "relic_second_wind"), CounterScope.Run) }, AtLeast("wind", 1)),
                A("ach_vanguard_the_unbroken_watch", Vanguard, On(AchievementEvents.BossKilled, Warden, HarmRead),
                    new[] { C("hurt", On(AchievementEvents.PlayerDamaged, null, "boss"), CounterScope.Floor) }, None("hurt")),

                // ---- Ilya ----
                A("ach_ilya_a_spark_of_trouble", Ilya, On(AchievementEvents.StatusApplied, "burn"),
                    new[] { C("lit", On(AchievementEvents.StatusApplied, "burn"), CounterScope.Run, Aggregation.Distinct) }, AtLeast("lit", 10)),
                A("ach_ilya_ash_to_ash", Ilya, On(AchievementEvents.EnemyKilled, null, "by_burn"),
                    new[] { C("kills", On(AchievementEvents.EnemyKilled, null, "by_burn"), CounterScope.Run, Aggregation.Count, 4000) }, AtLeast("kills", 3)),
                A("ach_ilya_a_little_venting", Ilya, On(AchievementEvents.EnemyHit, "ability_crucible_vent", "burning"),
                    new[] { C("struck", On(AchievementEvents.EnemyHit, "ability_crucible_vent", "burning"), CounterScope.Group, Aggregation.Distinct) }, AtLeast("struck", 5)),
                // Changed: out of the pit's band before it spills (the pit is the lava), then three burn kills in 2 s.
                A("ach_ilya_hot_footwork", Ilya, On(AchievementEvents.EnemyKilled, null, "by_burn"),
                    new[]
                    {
                        C("dodged", On(PitDodged), CounterScope.Run, Aggregation.Count, 2000),
                        C("kills", On(AchievementEvents.EnemyKilled, null, "by_burn"), CounterScope.Run, Aggregation.Count, 2000)
                    }, AtLeast("dodged", 1), AtLeast("kills", 3)),
                A("ach_ilya_kindling_chain", Ilya, On(AchievementEvents.StatusApplied, "burn", "spread"),
                    new[] { C("caught", On(AchievementEvents.StatusApplied, "burn", "spread"), CounterScope.Group, Aggregation.Distinct) }, AtLeast("caught", 4)),
                A("ach_ilya_too_hot_to_hold", Ilya, On(AchievementEvents.EnemyKilled, null, "elite", "during_sigil")),
                A("ach_ilya_against_the_flame", Ilya, On(AchievementEvents.BossKilled, Warden, "by_burn")),
                // Changed: burn spreads one generation, so a chain of ten cannot happen; one Crucible Vent fells ten.
                A("ach_ilya_controlled_combustion", Ilya, On(AchievementEvents.EnemyKilled, null, "by_vent"),
                    new[] { C("felled", On(AchievementEvents.EnemyKilled, null, "by_vent"), CounterScope.Group) }, AtLeast("felled", 10)),
                A("ach_ilya_no_fuel_wasted", Ilya, On(AchievementEvents.FloorCompleted),
                    new[]
                    {
                        C("pit_kills", On(AchievementEvents.HazardResolved, "pit"), CounterScope.Floor, Aggregation.Sum),
                        C("burnt", On(AchievementEvents.PlayerDamaged, "pit"), CounterScope.Floor)
                    }, AtLeast("pit_kills", 5), None("burnt")),

                // ---- Nix (a development hero) ----
                // Changed: 150 floor units.
                Reaches("ach_nix_keep_moving", Nix, On(Unharmed), 150),
                A("ach_nix_first_cut", Nix, On(AchievementEvents.StatusApplied, "bleed", "primed")),
                A("ach_nix_mind_the_gap", Nix, On(SlamTurned, Warden)),
                // Changed: spawn to kill in 3 s (there is no "seeing").
                A("ach_nix_quick_delivery", Nix, On(AchievementEvents.EnemyKilled, "enemy_runner", "within_3s")),
                A("ach_nix_bleeding_edge", Nix, On(AchievementEvents.EnemyKilled, null, "bleeding"),
                    new[] { C("kills", On(AchievementEvents.EnemyKilled, null, "bleeding"), CounterScope.Run, Aggregation.Count, 6000) }, AtLeast("kills", 5)),
                A("ach_nix_pinpoint", Nix, On(AchievementEvents.EnemyHit, null, "crit", "elite"),
                    new[] { C("crits", On(AchievementEvents.EnemyHit, null, "crit", "elite"), CounterScope.Group) }, AtLeast("crits", 10)),
                A("ach_nix_the_clean_escape", Nix, On(AchievementEvents.ExtractCompleted, "gate", "under_quarter")),
                A("ach_nix_never_there", Nix, On(AchievementEvents.BossKilled, Warden, HarmRead),
                    new[] { C("slammed", On(SlamHit, Warden), CounterScope.Floor) }, None("slammed")),

                // ---- Orr (a development hero) ----
                Reaches("ach_orr_built_to_stay", Orr, On(AchievementEvents.Survived), 90),
                A("ach_orr_a_proper_shield", Orr, On(AchievementEvents.DamageMitigated),
                    new[] { C("kept", On(AchievementEvents.DamageMitigated), CounterScope.Run, Aggregation.Sum) }, AtLeast("kept", 100)),
                // Changed: retaliation is Retort's flare (and the Counterweight relic).
                A("ach_orr_not_a_doorstop", Orr, On(AchievementEvents.EnemyKilled, null, "by_retort"),
                    new[] { C("kills", On(AchievementEvents.EnemyKilled, null, "by_retort"), CounterScope.Run) }, AtLeast("kills", 5)),
                // Changed: no enemy casts; daze a Grunt Captain with Groundbreak.
                A("ach_orr_ground_rules", Orr, On(AchievementEvents.StatusApplied, "daze", "captain", "by_groundbreak")),
                // Changed: armour never stops all damage; ten foes for 8 s losing under a tenth of maximum health.
                Reaches("ach_orr_a_wall_with_feelings", Orr, On(Crowded, null, "ten", "light_loss"), 8),
                A("ach_orr_reflected_heat", Orr, On(AchievementEvents.EnemyKilled, null, "elite", "by_retort")),
                // Changed: Molten Guard is armour, not a shield: 150 prevented within one Guard.
                A("ach_orr_someone_to_protect", Orr, On(AchievementEvents.DamageMitigated, "ability_molten_guard"),
                    new[] { C("kept", On(AchievementEvents.DamageMitigated, "ability_molten_guard"), CounterScope.Group, Aggregation.Sum) }, AtLeast("kept", 150)),
                // Changed: Orr has no dash; clear The Foundry without Molten Guard.
                A("ach_orr_patient_stone", Orr, On(AchievementEvents.FloorCompleted, Foundry),
                    new[] { C("guards", On(AchievementEvents.AbilityCast, "ability_molten_guard"), CounterScope.Floor) }, None("guards")),
                // Changed: no block; take three Warden slams under Molten Guard and fell the Warden.
                A("ach_orr_the_whole_weight", Orr, On(AchievementEvents.BossKilled, Warden),
                    new[] { C("held", On(SlamHit, Warden, "during_molten_guard"), CounterScope.Floor) }, AtLeast("held", 3)),

                // ---- Tess (a development hero) ----
                // Changed: "shock" is an arc's (or the anchor's) hit.
                A("ach_tess_jump_start", Tess, On(AchievementEvents.EnemyHit, null, "arc"),
                    new[] { C("struck", On(AchievementEvents.EnemyHit, null, "arc"), CounterScope.Run, Aggregation.Distinct) }, AtLeast("struck", 5)),
                A("ach_tess_a_closed_circuit", Tess, On(AchievementEvents.EnemyHit, null, "arc"),
                    new[] { C("struck", On(AchievementEvents.EnemyHit, null, "arc"), CounterScope.Group, Aggregation.Distinct) }, AtLeast("struck", 4)),
                A("ach_tess_over_my_head", Tess, On(AchievementEvents.EnemyHit, null, "during_overclock"),
                    new[] { C("hits", On(AchievementEvents.EnemyHit, null, "during_overclock"), CounterScope.Group) }, AtLeast("hits", 20)),
                // Changed: the anchor does not chain; one Coil Anchor strikes three foes.
                A("ach_tess_anchor_point", Tess, On(AchievementEvents.EnemyHit, "ability_coil_anchor"),
                    new[] { C("struck", On(AchievementEvents.EnemyHit, "ability_coil_anchor"), CounterScope.Group, Aggregation.Distinct) }, AtLeast("struck", 3)),
                // Changed: Conductive is not a status; six kills by arcs.
                A("ach_tess_no_loose_ends", Tess, On(AchievementEvents.EnemyKilled, null, "by_arc"),
                    new[] { C("kills", On(AchievementEvents.EnemyKilled, null, "by_arc"), CounterScope.Run) }, AtLeast("kills", 6)),
                A("ach_tess_lightning_rod", Tess, On(AchievementEvents.EnemyKilled, null, "elite"),
                    new[] { C("anchors", On(AchievementEvents.AbilityCast, "ability_coil_anchor"), CounterScope.Run, Aggregation.Count, 5000) }, AtLeast("anchors", 1)),
                // Changed: no bounce items; one shell's blast and arcs strike eight.
                A("ach_tess_not_in_the_manual", Tess, On(AchievementEvents.EnemyHit, null, "shell"),
                    new[] { C("struck", On(AchievementEvents.EnemyHit, null, "shell"), CounterScope.Group, Aggregation.Distinct) }, AtLeast("struck", 8)),
                A("ach_tess_all_circuits_live", Tess, On(AchievementEvents.BossKilled, Warden, "during_overclock")),
                // Changed: no charged hazard; any floor hazard escaped (the pit, the bell, the lens) and none taken.
                A("ach_tess_grounded", Tess, On(AchievementEvents.FloorCompleted),
                    new[]
                    {
                        C("escaped", On(HazardEscaped), CounterScope.Floor),
                        C("hurt", On(AchievementEvents.PlayerDamaged, null, "hazard"), CounterScope.Floor)
                    }, AtLeast("escaped", 1), None("hurt")),

                // ---- Any hero ----
                A("ach_first_footstep", null, On(AchievementEvents.FloorEntered, Foundry)),
                // Changed: no hub; open the Anvil after the first death.
                A("ach_the_furnace_remembers", null, On(AnvilOpened),
                    new[] { C("deaths", On(AchievementEvents.RunEnded, "death"), CounterScope.Lifetime) }, AtLeast("deaths", 1)),
                A("ach_a_better_bargain", null, On(AchievementEvents.AltarTaken)),
                A("ach_hot_potato", null, On(AchievementEvents.HazardResolved, "pit"),
                    new[] { C("kills", On(AchievementEvents.HazardResolved, "pit"), CounterScope.Group, Aggregation.Max) }, AtLeast("kills", 5)),
                A("ach_open_for_business", null, On(AchievementEvents.ForgeUsed)),
                A("ach_what_could_go_wrong", null, On(AchievementEvents.AltarTaken),
                    new[] { C("altars", On(AchievementEvents.AltarTaken), CounterScope.Floor) }, AtLeast("altars", 2)),
                A("ach_no_more_waiting", null, On(AchievementEvents.BossKilled, Warden)),
                A("ach_upward_bound", null, On(AchievementEvents.FloorEntered, Vaults)),
                A("ach_one_more_page", null, On(AchievementEvents.WeaponEvolved)),
                // Changed: one relic slot; extract with a relic equipped.
                A("ach_keep_your_receipt", null, On(AchievementEvents.ExtractCompleted, "gate", "relic")),
                A("ach_dont_blink", null, On(SlamDodged, Warden, "last_moment")),
                A("ach_a_quiet_bell", null, On(AchievementEvents.FloorCompleted),
                    new[] { C("altars", On(AchievementEvents.AltarTaken), CounterScope.Floor) }, None("altars")),
                // Changed: "extract" is walking out of the Final Swarm; 45 s in it.
                Reaches("ach_another_tomorrow", null, On(AchievementEvents.ExtractCompleted, "swarm"), 45),
                A("ach_double_or_nothing", null, On(AchievementEvents.ExtractCompleted, "gate"),
                    new[] { C("altars", On(AchievementEvents.AltarTaken), CounterScope.Run) }, AtLeast("altars", 3)),
                A("ach_found_not_bought", null, On(AchievementEvents.BossKilled),
                    new[] { C("chests", On(AchievementEvents.ChestOpened), CounterScope.Run) }, None("chests")),
                A("ach_the_unpaid_debt", null, On(AchievementEvents.ExtractCompleted, "gate"),
                    new[]
                    {
                        C("altars", On(AchievementEvents.AltarTaken), CounterScope.Run),
                        C("floors", On(AchievementEvents.FloorCompleted), CounterScope.Run)
                    }, None("altars"), AtLeast("floors", 2)),
            };
            foreach (AchievementDefinition d in all)
            {
                d.Hidden = false;
                d.Tier = TierOf(d.Id);
            }
            return all;
        }
    }
}
