using Cryptforge.Core;

namespace Cryptforge.Progression
{
    // docs/75 section 10: the stat sheet's sums and the guard's armour at the gate, set back as they stood. Changed is raised
    // once, so the binding (HeroStatsBinding) pushes the sheet into the health, the walk and the bar; their own restores come
    // after this one and set what the binding cannot (the health held, the bar held, where the hero stands).
    public sealed partial class HeroStats
    {
        internal ClimbStateData.HeroStatsData CaptureClimb() => new ClimbStateData.HeroStatsData
        {
            maxHealth = _maxHealth.CaptureClimb(),
            armor = _armor.CaptureClimb(),
            moveSpeed = _moveSpeed.CaptureClimb(),
            staminaBar = _staminaBar.CaptureClimb(),
            luck = _luck.CaptureClimb(),
            difficulty = _difficulty.CaptureClimb(),
            guardBits = ClimbBits.Of(_guard)
        };

        internal void RestoreClimb(ClimbStateData.HeroStatsData data)
        {
            _maxHealth.RestoreClimb(data.maxHealth);
            _armor.RestoreClimb(data.armor);
            _moveSpeed.RestoreClimb(data.moveSpeed);
            _staminaBar.RestoreClimb(data.staminaBar);
            _luck.RestoreClimb(data.luck);
            _difficulty.RestoreClimb(data.difficulty);
            _guard = ClimbBits.Float(data.guardBits);
            Changed?.Invoke();
        }
    }
}
