namespace Cryptforge.Combat
{
    // Appended, never renumbered: a WeaponDefinition serializes its behaviour by number.
    public enum WeaponBehavior
    {
        // Strikes the target only.
        DirectHit,
        // Also strikes the nearest other enemy within the splash radius of the target, for a fraction of the damage.
        Cleave,
        // Also strikes every other enemy within the splash radius of the target, for a fraction of the damage.
        Area,
        // Strikes every enemy within the splash radius of the wielder itself, for a fraction of the damage, whenever one
        // stands inside that circle: an aura (docs/63's Cinder Saw). The circle is drawn round the attacker, as a pulse's
        // is, not round what it struck; the strike's target is the nearest enemy inside it (WeaponRuntime.TargetReach).
        Aura,
        // Strikes the target, and every other enemy within the splash radius of the line from the wielder through the
        // target out to the weapon's reach, for a fraction of the damage: a lance (docs/70's Searing Lance). The line is
        // gathered by the caller through SearingLanceRule's bodies; the strike itself lands as an area strike does.
        Pierce,
        // Strikes nothing itself: a ready attack lays a mine round the wielder (EmberMineRule, EmberMineField), and a mine
        // an enemy steps on bursts onto every enemy within the splash radius of it for a fraction of the damage (docs/70's
        // Ember Mines; WeaponRuntime.TryLay and Blast).
        Mines
    }
}
