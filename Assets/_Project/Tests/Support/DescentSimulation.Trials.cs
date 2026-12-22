using System;
using Cryptforge.Progression.Trials;

namespace Cryptforge.Tests
{
    // docs/89's trial of the day in the simulation: the lent hero with the lent weapon and the trial on its run
    // (FoundryHero.Trial), and the first floor under the second's modifier where the kind curses it, as CombatSetup composes
    // a trial run.
    internal static partial class DescentSimulation
    {
        public static FoundryHero TrialHero(TrialKind kind)
        {
            FoundryHero hero = kind.HeroId == TrialCatalogue.Vanguard ? Vanguard()
                : kind.HeroId == TrialCatalogue.Ilya ? CinderArcanist()
                : throw new ArgumentException($"{kind.Id} lends {kind.HeroId}, which the shipped roster has not.", nameof(kind));
            if (kind.WeaponId != null)
                hero.Weapon = kind.WeaponId == DaggersId ? Daggers()
                    : throw new ArgumentException($"{kind.Id} lends {kind.WeaponId}.", nameof(kind));
            hero.Trial = kind;
            return hero;
        }

        public static FoundryFloor TrialFloor(TrialKind kind)
        {
            FoundryFloor floor = FoundryFloorOne();
            if (kind != null && kind.CursesFirstFloor)
            {
                floor.ModifierDamagePercent = floor.Next.ModifierDamagePercent;
                floor.ModifierGoldPercent = floor.Next.ModifierGoldPercent;
            }
            return floor;
        }
    }
}
