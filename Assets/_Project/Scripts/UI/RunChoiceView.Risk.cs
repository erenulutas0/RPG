using Cryptforge.Core;
using Cryptforge.Progression;
using UnityEngine;

namespace Cryptforge.UI
{
    // The stop's two cards say what each leaves at risk (CheckpointRiskText), for every player while
    // development/first-run.txt is on. The line stands in the description's own label, whose recess the painter fits to it: the
    // name moves up into the band the level-up's kind line uses, which a stop's card leaves empty, and the description takes
    // the room to the card's foot. Every other prompt lays its cards out as before.
    public sealed partial class RunChoiceView
    {
        // On the scene's 252-unit card, from its top.
        private const float RiskNameTop = 26f;
        private const float RiskNameHeight = 64f;
        private const float RiskTextTop = 96f;
        private const float RiskTextFoot = 18f;
        private static readonly Color SafeColour = new Color(.62f, .86f, .62f, 1f);
        private static readonly Color RiskColour = new Color(1f, .62f, .32f, 1f);
        private bool _showsRisk;

        // Before the cards are laid out for a prompt: a stop's rects never stay for the prompt after it.
        private void ForgetRisk()
        {
            if (_showsRisk)
                _laidOutFor = -1;
            _showsRisk = false;
        }

        // After a card's words are set and before it is painted.
        private void ShowRisk(ChoicePrompt prompt, int slot)
        {
            CheckpointOffer offer = _setup.Checkpoint != null ? _setup.Checkpoint.CurrentOffer : null;
            if (_setup.FirstRun == null || prompt.Kind != ChoiceKind.Checkpoint || offer == null || slot >= offer.Choices.Count)
                return;
            _showsRisk = true;
            CheckpointKind kind = offer.Choices[slot].Kind;
            _descriptionLabels[slot].text = CheckpointRiskText.Under(prompt.Cards[slot].Description, kind,
                ColorUtility.ToHtmlStringRGB(kind == CheckpointKind.Extract ? SafeColour : RiskColour));
            if (!_canRestack)
                return;
            CardLayout layout = _authoredLayouts[slot];
            layout.NamePosition.y = -RiskNameTop;
            layout.NameSize.y = RiskNameHeight;
            layout.DescriptionPosition.y = -RiskTextTop;
            layout.DescriptionSize.y = layout.Size.y - RiskTextTop - RiskTextFoot;
            Apply(slot, layout);
        }
    }
}
