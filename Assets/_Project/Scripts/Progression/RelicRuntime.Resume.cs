using System;
using Cryptforge.Core;

namespace Cryptforge.Progression
{
    // docs/75 section 10: the relic at the gate - whether its second wind is spent, the game's only second chance, and its
    // triggers - set back into the run's copy of the same relic, checked by id.
    public sealed partial class RelicRuntime
    {
        internal ClimbStateData.RelicData CaptureClimb() => new ClimbStateData.RelicData
        {
            held = true, relicId = Relic.Id, secondWindSpent = _secondWindSpent, triggers = Triggers
        };

        internal void RestoreClimb(ClimbStateData.RelicData data)
        {
            if (!data.held || data.relicId != Relic.Id)
                throw new InvalidOperationException($"The checkpoint's relic is {data.relicId}, the run's {Relic.Id}.");
            _secondWindSpent = data.secondWindSpent;
            Triggers = data.triggers;
        }
    }
}
