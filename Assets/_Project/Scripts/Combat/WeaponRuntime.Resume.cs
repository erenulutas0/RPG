using Cryptforge.Core;

namespace Cryptforge.Combat
{
    // docs/75 section 10: a held weapon's state at the gate and set back - each stat's sums, the clock, the shares, the seed,
    // the crit stream's index (AttacksMade), the counters and the last strike's facts. The stride and the mark it carries are
    // the run's own objects, handed to it afresh by whoever builds the run (CombatSetup, the simulation); the felled list is
    // a strike's scratch, empty between strikes. StatsChanged is raised once, as a card's would be.
    public sealed partial class WeaponRuntime
    {
        internal void CaptureClimb(ClimbStateData.WeaponData data)
        {
            data.damage = _damage.CaptureClimb();
            data.attackSpeed = _attackSpeed.CaptureClimb();
            data.range = _range.CaptureClimb();
            data.critChance = _critChance.CaptureClimb();
            data.pulseDamage = _pulseDamage.CaptureClimb();
            data.critSplash = _critSplash.CaptureClimb();
            data.killBurst = _killBurst.CaptureClimb();
            data.area = _area.CaptureClimb();
            data.cooldownBits = ClimbBits.Of(_cooldown);
            data.gateBossShareBits = ClimbBits.Of(_gateBossShare);
            data.eliteShareBits = ClimbBits.Of(_eliteShare);
            data.seed = Seed;
            data.attacksMade = AttacksMade;
            data.pulsesFired = PulsesFired;
            data.splintersFired = SplintersFired;
            data.killBurstsFired = KillBurstsFired;
            data.minesLaid = MinesLaid;
            data.minesBurst = MinesBurst;
            data.lastStrikeCritical = LastStrikeCritical;
            data.lastStrikePrimed = LastStrikePrimed;
            data.lastLandingBits = ClimbBits.Of(LastLanding);
        }

        internal void RestoreClimb(ClimbStateData.WeaponData data)
        {
            _damage.RestoreClimb(data.damage);
            _attackSpeed.RestoreClimb(data.attackSpeed);
            _range.RestoreClimb(data.range);
            _critChance.RestoreClimb(data.critChance);
            _pulseDamage.RestoreClimb(data.pulseDamage);
            _critSplash.RestoreClimb(data.critSplash);
            _killBurst.RestoreClimb(data.killBurst);
            _area.RestoreClimb(data.area);
            _cooldown = ClimbBits.Float(data.cooldownBits);
            GateBossShare = ClimbBits.Float(data.gateBossShareBits);
            EliteShare = ClimbBits.Float(data.eliteShareBits);
            Seed = data.seed;
            AttacksMade = data.attacksMade;
            PulsesFired = data.pulsesFired;
            SplintersFired = data.splintersFired;
            KillBurstsFired = data.killBurstsFired;
            MinesLaid = data.minesLaid;
            MinesBurst = data.minesBurst;
            LastStrikeCritical = data.lastStrikeCritical;
            LastStrikePrimed = data.lastStrikePrimed;
            LastLanding = ClimbBits.Float(data.lastLandingBits);
            StatsChanged?.Invoke();
        }
    }
}
