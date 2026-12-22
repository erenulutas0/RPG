using Cryptforge.Art;
using UnityEngine;

namespace Cryptforge.Content
{
    // Where a hero's drawn set is found: Resources/HeroArt/<the hero's id>. The definition does not hold it, because whatever holds
    // a definition would hold every frame of the hero with it, and the choice page, the arena and the unlocks know all six while a
    // run draws one. Whoever draws the hero asks (HeroDefinition.RenderedArt) and keeps it; nothing is kept here, so the next
    // scene lets go of the hero before.
    public sealed class HeroArtReference : ScriptableObject
    {
        public const string Folder = "HeroArt/";

        [SerializeField] private RenderedCharacterArtSet _art;

        public static RenderedCharacterArtSet For(string heroId)
        {
            HeroArtReference reference = string.IsNullOrEmpty(heroId) ? null : Resources.Load<HeroArtReference>(Folder + heroId);
            return reference != null ? reference._art : null;
        }
    }
}
