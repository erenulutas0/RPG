namespace Cryptforge.Combat
{
    // docs/72 section 3: the Husher on his prefab - his clock (HusherClock), stepped by NewFloorEnemyService. While he hushes,
    // his pillar's shadow is out for the great bell (BellService, TollHush).
    public sealed class Husher : ActingEnemy
    {
        public HusherClock Clock { get; } = new HusherClock();

        // The pillar whose shadow he holds out now, -1 for none: never once he has fallen or left the floor.
        public int HushedPillar => IsActing && isActiveAndEnabled && Body.IsAlive ? Clock.HushedPillar : -1;

        protected override void Restart() => Clock.Reset();
    }
}
