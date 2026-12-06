using System;
using System.Runtime.CompilerServices;

namespace Cryptforge.Combat
{
    // The Searing Lance (docs/70): a shared weapon of the weapon roster - the single-target and elite weapon the crowd heroes
    // (Ilya's Staff, the Voltwright's Magma Mortar, the Bastion's Cinder Saw) find in the pool once the Forge Bow is the
    // Beaconkeeper's own. A red-hot lance thrust at the nearest enemy within Reach for the full blow; it runs on through the
    // line behind - every other enemy within LineHalfWidth of the line from the hero through its target, out to the lance's
    // reach - for PierceFraction (WeaponBehavior.Pierce: the strike lands as an area strike does; only the shape the caller
    // gathers differs, LineEnd and OnLine). On an elite it lands EliteShare (EliteRule.EliteShareOf, as the Daggers' x2 is),
    // so it reaches the Captain through its pack and finishes it. It holds no crowd (AttackPattern.HoldsACrowd), so the
    // crowd-weapon guarantee never hands it to a hero that has none.
    //
    // Research behind FoundryLevers.SharedWeapons until the scene plays it (docs/70 section 8); every number is the asset's
    // (Data/Weapons/Weapon_SearingLance.asset), each beside its sweep.
    public static class SearingLanceRule
    {
        public const string WeaponId = "weapon_searing_lance";

        // The thrust (docs/70 probed 40 / 48 - the harder thrust moved no single-target hero's climb): a heavy single blow,
        // the Forge Bow's 25 every 1.2 s made slower and harder.
        public const float Damage = 40f;
        public const float Interval = 1.6f;
        // Its reach, and so the line's length; the line's half-width (the weapon's SplashRadius) and what the line behind
        // takes.
        public const float Reach = 4f;
        public const float LineHalfWidth = .6f;
        public const float PierceFraction = .5f;
        // What its landings on an elite are multiplied by: EliteRule.EliteShareOf reads it.
        public const float EliteShare = 1.5f;

        // The far end of the lance's line: from the wielder through the target, length units from the wielder (the
        // target itself when it stands on the wielder). One body, never inlined: a square root and a product the scene and
        // the simulation must take alike.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void LineEnd(float fromX, float fromY, float throughX, float throughY, float length, out float endX,
            out float endY)
        {
            if (float.IsNaN(length) || length < 0f)
                throw new ArgumentOutOfRangeException(nameof(length));
            float dx = throughX - fromX;
            float dy = throughY - fromY;
            float span = (float)Math.Sqrt(dx * dx + dy * dy);
            if (span <= 0f)
            {
                endX = throughX;
                endY = throughY;
                return;
            }
            float scale = length / span;
            endX = fromX + dx * scale;
            endY = fromY + dy * scale;
        }

        // Whether an enemy at x, y stands on the lance's line from the wielder to its far end: within halfWidth of the
        // segment (SkillRule.OnPath's capsule, the Shield Rush's and the skills' lines).
        public static bool OnLine(float x, float y, float fromX, float fromY, float endX, float endY, float halfWidth) =>
            SkillRule.OnPath(x, y, fromX, fromY, endX, endY, halfWidth);
    }
}
