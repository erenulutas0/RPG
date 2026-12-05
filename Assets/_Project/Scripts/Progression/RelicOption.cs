using System;
using Cryptforge.Localisation;

namespace Cryptforge.Progression
{
    // CounterStrike: Amount is the fraction of the hero's weapon damage dealt back for every hit the hero survives.
    // SecondWind: Amount is the fraction of maximum health restored once per run when health falls to Threshold or less.
    // The description format receives Amount and Threshold as whole percentages.
    //
    // Its name and description are read in the language the game speaks when they are shown (docs/60): Loc.Text over
    // "<id>.name" and "<id>.description", falling back to the English it was given, as RelicDefinition reads them. The
    // scene makes its options once, as it loads: words copied then kept a mid-run switch (the pause's toggle) off the
    // forge's relic cards, the HUD's relic line and the result's hint until the next load, and the forge, shown before
    // that load, mixed two languages (the review of 2026-12-05).
    public sealed class RelicOption
    {
        private readonly string _displayName;
        private readonly string _descriptionFormat;
        private readonly string _nameKey;
        private readonly string _descriptionKey;

        public string Id { get; }
        public string DisplayName => Loc.Text(_nameKey, _displayName);
        public string DescriptionFormat => Loc.Text(_descriptionKey, _descriptionFormat);
        public RelicEffect Effect { get; }
        public float Amount { get; }
        public float Threshold { get; }
        public int Price { get; }

        // Its numbers in the language the game speaks (Loc.Numbers): "30%" in English, "%30" as the Turkish text writes it.
        public string Description => string.Format(Loc.Numbers, DescriptionFormat, Amount * 100f, Threshold * 100f);

        // displayName and descriptionFormat are the English, as the asset authors them (RelicDefinition.CreateOption).
        public RelicOption(string id, string displayName, string descriptionFormat, RelicEffect effect, float amount,
            float threshold, int price)
        {
            if (string.IsNullOrEmpty(id))
                throw new ArgumentException("Relic id is required.", nameof(id));
            if (price < 0)
                throw new ArgumentOutOfRangeException(nameof(price));
            switch (effect)
            {
                case RelicEffect.CounterStrike:
                    if (!(amount > 0f) || float.IsInfinity(amount))
                        throw new ArgumentOutOfRangeException(nameof(amount), "Counter damage must be a positive fraction.");
                    break;
                case RelicEffect.SecondWind:
                    if (!(amount > 0f && amount <= 1f))
                        throw new ArgumentOutOfRangeException(nameof(amount), "Second Wind heals a fraction in (0, 1].");
                    if (!(threshold > 0f && threshold < 1f))
                        throw new ArgumentOutOfRangeException(nameof(threshold), "Second Wind triggers below a fraction in (0, 1).");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(effect));
            }

            Id = id;
            _displayName = displayName ?? string.Empty;
            _descriptionFormat = descriptionFormat ?? string.Empty;
            _nameKey = ContentKeys.Key(id, ContentKeys.Name);
            _descriptionKey = ContentKeys.Key(id, ContentKeys.Description);
            Effect = effect;
            Amount = amount;
            Threshold = threshold;
            Price = price;
        }
    }
}
