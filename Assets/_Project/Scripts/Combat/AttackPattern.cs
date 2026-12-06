using System;

namespace Cryptforge.Combat
{
    // How an attack lands beyond its base damage: the splash of its behavior and its critical rhythm.
    // The default value is a plain direct hit that never crits.
    public readonly struct AttackPattern
    {
        public WeaponBehavior Behavior { get; }
        // How far from the target splash reaches, and the fraction of the attack's damage it deals; zero for DirectHit. For
        // an Aura the circle is round the wielder instead of the target (StrikesRoundWielder); for Pierce it is the half-width
        // of the line through the target (StrikesAlongLine); for Mines the burst round a mine (LaysMines).
        public float SplashRadius { get; }
        public float SplashFraction { get; }
        // Every CritEvery-th attack is critical and multiplies its damage, splash included. Zero never crits and keeps the
        // multiplier at zero. A fixed rhythm instead of a chance keeps fights readable and simulations exact.
        public int CritEvery { get; }
        public float CritMultiplier { get; }

        public AttackPattern(WeaponBehavior behavior, float splashRadius = 0f, float splashFraction = 0f, int critEvery = 0,
            float critMultiplier = 0f)
        {
            switch (behavior)
            {
                case WeaponBehavior.DirectHit:
                    if (splashRadius != 0f || splashFraction != 0f)
                        throw new ArgumentException("A direct-hit weapon has no splash.");
                    break;
                case WeaponBehavior.Cleave:
                case WeaponBehavior.Area:
                case WeaponBehavior.Aura:
                case WeaponBehavior.Pierce:
                case WeaponBehavior.Mines:
                    if (float.IsNaN(splashRadius) || float.IsInfinity(splashRadius) || splashRadius <= 0f)
                        throw new ArgumentOutOfRangeException(nameof(splashRadius));
                    if (!(splashFraction > 0f && splashFraction <= 1f))
                        throw new ArgumentOutOfRangeException(nameof(splashFraction), "Splash deals a fraction in (0, 1].");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(behavior));
            }

            if (critEvery < 0)
                throw new ArgumentOutOfRangeException(nameof(critEvery));
            bool validMultiplier = critEvery == 0
                ? critMultiplier == 0f
                : critMultiplier > 1f && !float.IsInfinity(critMultiplier);
            if (!validMultiplier)
                throw new ArgumentOutOfRangeException(nameof(critMultiplier), "Crits multiply damage by more than 1; no crits keep 0.");

            Behavior = behavior;
            SplashRadius = splashRadius;
            SplashFraction = splashFraction;
            CritEvery = critEvery;
            CritMultiplier = critMultiplier;
        }

        // attackNumber counts from 1 for the first attack.
        public bool IsCritical(int attackNumber) => CritEvery > 0 && attackNumber % CritEvery == 0;

        // Whether the splash circle is drawn round the wielder rather than round the target: an aura's (docs/63's Cinder
        // Saw). The scene's AttackController and both simulations gather the splash round the attacker when it is.
        public bool StrikesRoundWielder => Behavior == WeaponBehavior.Aura;

        // Whether the splash is a line from the wielder through the target rather than a circle: a lance's (docs/70's Searing
        // Lance). The simulation gathers it through SearingLanceRule's bodies, as the scene will.
        public bool StrikesAlongLine => Behavior == WeaponBehavior.Pierce;

        // Whether a ready attack lays a mine rather than striking (docs/70's Ember Mines): the mine's burst is the weapon's
        // landing (WeaponRuntime.TryLay, Blast; EmberMineRule).
        public bool LaysMines => Behavior == WeaponBehavior.Mines;

        // Whether the weapon holds a crowd: it strikes every enemy in a circle (an Area, an Aura, or a mine's burst, docs/70),
        // rather than one target (DirectHit), one neighbour (Cleave) or a line (Pierce). docs/63's crowd-weapon guarantee
        // reads it (UpgradeService). The Mines were appended with docs/70, so every weapon before them reads as it did.
        public bool HoldsACrowd =>
            Behavior == WeaponBehavior.Area || Behavior == WeaponBehavior.Aura || Behavior == WeaponBehavior.Mines;
    }
}
