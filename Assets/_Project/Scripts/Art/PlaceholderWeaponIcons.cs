using Cryptforge.Combat;

namespace Cryptforge.Art
{
    // PLACEHOLDER ICONS (docs/70 "Built in the scene", 2026-12-07): until the owner paints docs/70 section 9's three icons
    // (Tools/ArtReview/build_upgrade_icons.py then appends them to the set, every existing sprite keeping its id), each of
    // docs/70's shared weapons and its three lines wears an icon the set already holds - the Magma Mortar's for the Gravity
    // Anvil (a falling shell), the Cinder Saw's for Ember Mines (a round iron blade), the Forge Bow's for the Searing Lance (a
    // shaft) - and the matching line's for each line, tinted with the weapon's own light: the Anvil's steel blue, the Mines'
    // straw-amber, the Lance's white-hot straw (docs/70 section 9's palettes; never the telegraphs' red-orange). RunChoiceView
    // (the card) and LoadoutBadgesView (the socket) ask here only for an id the set lacks, so a painted icon replaces the
    // placeholder with no code change, and every other card is as it was. Pure: the views turn the tint into a colour.
    public static class PlaceholderWeaponIcons
    {
        private const string Anvil = GravityAnvilRule.WeaponId;
        private const string Mines = EmberMineRule.WeaponId;
        private const string Lance = SearingLanceRule.WeaponId;

        // Each placeholder id, the id whose icon it borrows, in pairs.
        private static readonly string[] Ids =
        {
            Anvil, "weapon_magma_mortar",
            "line_gravity_anvil_damage", "line_magma_mortar_damage",
            "line_gravity_anvil_area", "line_magma_mortar_area",
            "line_gravity_anvil_attack_speed", "line_magma_mortar_attack_speed",
            Mines, "weapon_cinder_saw",
            "line_ember_mines_damage", "line_cinder_saw_damage",
            "line_ember_mines_area", "line_cinder_saw_area",
            "line_ember_mines_attack_speed", "line_cinder_saw_attack_speed",
            Lance, "weapon_forge_bow",
            "line_searing_lance_damage", "line_forge_bow_damage",
            "line_searing_lance_range", "line_forge_bow_range",
            // The Bow has no attack-speed line: the Lance's borrows the Bow's own icon.
            "line_searing_lance_attack_speed", "weapon_forge_bow"
        };

        public static readonly Rgba AnvilTint = new Rgba(150, 186, 232);
        public static readonly Rgba MinesTint = new Rgba(255, 190, 92);
        public static readonly Rgba LanceTint = new Rgba(255, 236, 170);

        // How many ids wear a placeholder (the three weapons and their nine lines).
        public static int Count => Ids.Length / 2;

        // The placeholder id at index (0 to Count - 1), for the tests.
        public static string IdAt(int index) => Ids[index * 2];

        // Whether id wears a placeholder: the id whose icon it borrows and the tint it wears over it.
        public static bool TryBorrow(string id, out string borrowedId, out Rgba tint)
        {
            borrowedId = null;
            tint = Rgba.White;
            if (string.IsNullOrEmpty(id))
                return false;
            for (int i = 0; i < Ids.Length; i += 2)
            {
                if (Ids[i] != id)
                    continue;
                borrowedId = Ids[i + 1];
                tint = id.Contains("gravity_anvil") ? AnvilTint : id.Contains("ember_mines") ? MinesTint : LanceTint;
                return true;
            }
            return false;
        }
    }
}
