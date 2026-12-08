using System.Runtime.CompilerServices;
using Cryptforge.Progression;

namespace Cryptforge.Combat
{
    // The Riftblade's reach (docs/70 section 15, 2026-12-08): the Daggers Nix carries - its starting pair, or a pair a card
    // hands over - reach DaggersReachBonus further than the Daggers' 1.8, so 2.2. The careful hand kites a gate boss just
    // past its reach, and at 1.8 the Daggers reached nothing it kited: Nix fought the bosses with its two shared weapons, its
    // careful fights at the gate band's top edge (65 s) and the climb the roster's hardest. At 2.2 the fights sit at 52-59 s
    // and Nix stays a little harder than the Vanguard in every cohort. Nix's alone, as Quicksilver Stride is: the Daggers in
    // the shared pool of another hero keep their 1.8.
    //
    // A flat modifier on the weapon's Range, so the cards' and gear's percents scale it as any reach. One body, never
    // inlined, for the scene's CombatSetup.StartQuicksilverStride and the foundry simulation's same point.
    public static class RiftbladeReachRule
    {
        public const float DaggersReachBonus = .4f;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void Extend(WeaponRuntime daggers) =>
            daggers.AddModifier(UpgradeStat.Range, new StatModifier(ModifierOperation.Flat, DaggersReachBonus));
    }
}
