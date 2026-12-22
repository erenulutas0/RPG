using Cryptforge.Art;
using Cryptforge.Content;
using Cryptforge.Core;
using UnityEngine;

namespace Cryptforge.UI
{
    // The painted busts by their definition's id (docs/90), read from Resources when a screen first shows one: a boss's only on
    // its own floor. A hero's own is its definition's portrait; only its faces on the result are looked up here. Null for an
    // enemy or a mood no bust was painted for.
    public static class BustArt
    {
        public static Sprite Boss(string id, bool enraged)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            Sprite hot = enraged ? Resources.Load<Sprite>(BustLayout.Boss(id, true)) : null;
            return hot != null ? hot : Resources.Load<Sprite>(BustLayout.Boss(id, false));
        }

        // How the hero looks as the run ends; its plain portrait where that face was not painted.
        public static Sprite OnResult(HeroDefinition hero, bool won)
        {
            if (hero == null)
                return null;
            Sprite mood = Resources.Load<Sprite>(BustLayout.Mood(hero.Id, won));
            return mood != null ? mood : hero.Portrait;
        }

        public static Sprite Glow => Resources.Load<Sprite>(BustLayout.Glow);

        // The boss behind a killer that is one of its own hazards (CombatSetup.LastHurtByHazard); null for a floor's rule.
        public static string BossOfHazard(string killerId)
        {
            switch (killerId)
            {
                case BellService.NineKillerId: return BossBark.NineId;
                case AshTideService.CalledKillerId:
                case WardenSlamService.BeamKillerId: return BossBark.AstronomerId;
                default: return null;
            }
        }

        // The light behind a bust: a boss's own colour, or a hero's (ArenaHeroCard.RoleColour).
        public static Color Light(string id)
        {
            switch (id)
            {
                case BossBark.WardenId: return new Color32(255, 106, 36, 255);
                case BossBark.RegentId: return new Color32(134, 114, 255, 255);
                case BossBark.MyrrId: return new Color32(224, 82, 196, 255);
                case BossBark.NineId: return new Color32(240, 162, 50, 255);
                case BossBark.AstronomerId: return new Color32(90, 108, 240, 255);
                default: return ArenaHeroCard.RoleColour(id);
            }
        }
    }
}
