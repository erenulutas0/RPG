using System;
using System.Runtime.CompilerServices;
using Cryptforge.Combat;

namespace Cryptforge.Progression.Trials
{
    // docs/89: a trial on its run, once, as the run begins and right after the gear (GearStats.Apply) - the one body the scene
    // (CombatSetup) and the Descent simulation both call at the same moment, so a trial measured is the trial played. The
    // hero's lines go on the stat sheet, a weapon's on every weapon the loadout holds or will hold.
    public static class TrialTwist
    {
        // Returns how many lines it applied; nothing at all for no trial.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static int Apply(TrialKind kind, HeroStats hero, WeaponLoadout loadout, WeaponRuntime weapon = null)
        {
            if (kind == null)
                return 0;
            if (hero == null)
                throw new ArgumentNullException(nameof(hero));
            int applied = 0;
            for (int i = 0; i < kind.Lines.Count; i++)
            {
                TrialLine line = kind.Lines[i];
                if (HeroStats.Owns(line.Stat))
                    hero.AddModifier(line.Stat, line.Modifier);
                else if (loadout != null)
                    loadout.AddGlobal(line.Stat, line.Modifier);
                else if (weapon != null)
                    weapon.AddModifier(line.Stat, line.Modifier);
                else
                    continue;
                applied++;
            }
            return applied;
        }
    }
}
