namespace Cryptforge.Combat
{
    // The Void Moth, the Ashen Observatory's horde's and halls' own (docs/72 section 4): the Pollen Wraith's body with wings. It
    // flies straight at its point round the hero - no pathfinding, no ledge, stair or solid cell stops it
    // (PackMotion.SetFlying) - keeps the pack's spacing, stops over ground a walker could stand on, and skips the horde's leash
    // (nothing cuts it off). Its numbers are the Wraith's but for the reach and the walk. The player does not count on a ledge.
    public static class VoidMothRule
    {
        public const float Health = 15f;
        public const float Damage = .6f;
        public const float AttackSeconds = 1.5f;
        public const int Gold = 0;
        public const int Experience = 1;
        public const float Reach = 1.2f; // (the Wraith's 1.5)
        public const float Speed = 2.4f; // (2.2-2.6; the Wraith's 2.2)
    }
}
