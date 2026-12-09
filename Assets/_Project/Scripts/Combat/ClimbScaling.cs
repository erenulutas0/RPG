using System;

namespace Cryptforge.Combat
{
    // The climb's difficulty by floor height (docs/05 proposed a geometric curve; owner decision 2026-10-20): every floor
    // above the first multiplies enemy health and damage by Growth, and a boss room on floors from BossFromFloor up adds
    // its own BossGrowth per floor on top. The first two floors equal the tiers they were hand-tuned to (health 1 / 1.4,
    // damage 0.92 / 1.288), so adopting the formula changes no existing balance; floors added above need no hand tuning.
    public static class ClimbScaling
    {
        public const float Growth = 1.4f;
        public const float FirstFloorDamage = 0.92f;
        public const float BossGrowth = 1.15f;
        public const int BossFromFloor = 3;

        public static float Health(int floorNumber) => Power(Growth, Height(floorNumber));

        public static float Damage(int floorNumber) => FirstFloorDamage * Power(Growth, Height(floorNumber));

        // A boss room's extra health multiplier: 1 below BossFromFloor, then BossGrowth per floor from it.
        public static float Boss(int floorNumber)
        {
            int floors = Height(floorNumber) + 2 - BossFromFloor;
            return floors <= 0 ? 1f : Power(BossGrowth, floors);
        }

        // A floor's authored (not climb-scaled) multiplier carried up the climb by more floors: authored x Growth per
        // floor, in one body (docs/71 section 5: the Final Swarm moved from floor 4's height to floor 6's, x1.96 on its
        // authored health and damage, if the lead re-reads it there). Never inlined, so the scene and the simulation
        // reckon the same float.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static float Raised(float authored, int floors)
        {
            if (floors < 0)
                throw new ArgumentOutOfRangeException(nameof(floors));
            return authored * Power(Growth, floors);
        }

        // A floor's health tier when the climb grows by another factor above a floor (docs/71 section 10, B0b: the new
        // floors' tiers): Growth for each floor up to fromFloor, then growth for each floor above it. At growth = Growth it
        // is Health itself to the bit (the same repeated multiplication); growth 1 above floor 4 puts floor 5 at floor 4's
        // tier. Never inlined, so the scene and the simulation reckon the same float.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static float HealthAbove(int floorNumber, int fromFloor, float growth) =>
            GrownAbove(Height(floorNumber), Height(fromFloor), growth);

        // The same for the damage tier: FirstFloorDamage times HealthAbove's product (Damage itself at growth = Growth).
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        public static float DamageAbove(int floorNumber, int fromFloor, float growth) =>
            FirstFloorDamage * GrownAbove(Height(floorNumber), Height(fromFloor), growth);

        private static float GrownAbove(int height, int fromHeight, float growth)
        {
            if (float.IsNaN(growth) || growth <= 0f)
                throw new ArgumentOutOfRangeException(nameof(growth));
            float result = 1f;
            for (int i = 0; i < height; i++)
                result *= i < fromHeight ? Growth : growth;
            return result;
        }

        private static int Height(int floorNumber)
        {
            if (floorNumber < 1)
                throw new ArgumentOutOfRangeException(nameof(floorNumber));
            return floorNumber - 1;
        }

        // Repeated multiplication, as SwarmRule does, so float results match the authored tiers exactly.
        private static float Power(float factor, int times)
        {
            float result = 1f;
            for (int i = 0; i < times; i++)
                result *= factor;
            return result;
        }
    }
}
