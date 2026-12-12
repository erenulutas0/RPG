namespace Cryptforge.Combat
{
    // docs/72 section 2: the Bell Thrall on his prefab - his clock (BellThrallClock), stepped by NewFloorEnemyService.
    public sealed class BellThrall : ActingEnemy
    {
        public BellThrallClock Clock { get; } = new BellThrallClock();

        protected override void Restart() => Clock.Reset();
    }
}
