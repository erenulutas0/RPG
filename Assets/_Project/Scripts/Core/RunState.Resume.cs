using System;

namespace Cryptforge.Core
{
    // docs/75 section 10: the run's six numbers at the gate and set back. Silent: no event is raised (a pending-upgrades event
    // would draw an offer and move the offers' stream), so whoever shows them reads them afresh after a resume.
    public sealed partial class RunState
    {
        internal void CaptureClimb(ClimbStateData state)
        {
            state.experience = Experience;
            state.level = Level;
            state.bonusUpgrades = BonusUpgrades;
            state.upgradesApplied = UpgradesApplied;
            state.gold = Gold;
            state.securedGold = SecuredGold;
        }

        internal void RestoreClimb(ClimbStateData state)
        {
            if (state.experience < 0 || state.level < 0 || state.bonusUpgrades < 0 || state.upgradesApplied < 0 ||
                state.gold < 0 || state.securedGold < 0 || state.securedGold > state.gold)
                throw new ArgumentOutOfRangeException(nameof(state));
            if (HasEnded)
                throw new InvalidOperationException("An ended run is not resumed.");
            Experience = state.experience;
            Level = state.level;
            BonusUpgrades = state.bonusUpgrades;
            UpgradesApplied = state.upgradesApplied;
            Gold = state.gold;
            SecuredGold = state.securedGold;
        }
    }
}
