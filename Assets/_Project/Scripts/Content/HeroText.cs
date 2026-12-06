using System;
using System.Collections.Generic;
using Cryptforge.Localisation;

namespace Cryptforge.Content
{
    // A hero's words in the language the game speaks (docs/60). HeroDefinition keeps its English fields as they are; its
    // keys are <id>.name, <id>.subtitle, <id>.role and <id>.unlock_hint (ContentKeys), each with the hero's own English as
    // the fallback. The views read a hero's words through here, never its fields.
    public static class HeroText
    {
        // Each hero's name key, made once: the HUD asks for the name with every change of the hero's health, and the key
        // was a new string every time. One a hero id - a handful.
        private static readonly Dictionary<string, string> NameKeys = new Dictionary<string, string>(StringComparer.Ordinal);

        public static string Name(HeroDefinition hero) =>
            hero == null ? string.Empty : Loc.Text(NameKey(hero.Id), hero.DisplayName);

        // ContentKeys.Key(id, ContentKeys.Name): null for an empty id.
        private static string NameKey(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            if (!NameKeys.TryGetValue(id, out string key))
                NameKeys.Add(id, key = ContentKeys.Key(id, ContentKeys.Name));
            return key;
        }

        public static string Subtitle(HeroDefinition hero) =>
            hero == null ? string.Empty : Loc.Text(ContentKeys.Key(hero.Id, "subtitle"), hero.Subtitle);

        public static string Role(HeroDefinition hero) =>
            hero == null ? string.Empty : Loc.Text(ContentKeys.Key(hero.Id, "role"), hero.Role);

        public static string UnlockHint(HeroDefinition hero) =>
            hero == null ? string.Empty : Loc.Text(ContentKeys.Key(hero.Id, "unlock_hint"), hero.UnlockHint);

        // The hint as the views show it (CombatSetup.UnlockHint): under the weapon roster (docs/63 section 6; roster is
        // DevelopmentStart.WeaponRoster, on for every foundry run since docs/63 section 15) a hero's own weapon is never
        // another hero's card, so a hero unlocked by carrying its own weapon through The Foundry - Ilya and her Staff - is
        // unlocked by the clear alone (HeroUnlock.UnlocksOnFoundryClear), and the hint says only that - the Riftblade's
        // Quicksilver Vaults' clear (docs/46, behind development/nix.txt) as Ilya's Foundry's. Where the roster is off
        // (development/weapon-roster.txt "off", the legacy hall), the hero's own hint as ever.
        public static string UnlockHint(HeroDefinition hero, bool roster) =>
            roster && hero != null && hero.UnlockWeapon != null && hero.UnlockWeapon == hero.StartingWeapon
                ? hero.UnlockFloor >= 2
                    ? Loc.Text("hero.unlock_vaults_clear", "Clear the Quicksilver Vaults")
                    : Loc.Text("hero.unlock_foundry_clear", "Clear The Foundry")
                : UnlockHint(hero);
    }
}
