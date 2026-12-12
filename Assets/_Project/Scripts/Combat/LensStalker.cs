namespace Cryptforge.Combat
{
    // docs/72 section 5: the Lens Stalker on his prefab - his clock (LensStalkerClock), stepped by NewFloorEnemyService.
    public sealed class LensStalker : ActingEnemy
    {
        public LensStalkerClock Clock { get; } = new LensStalkerClock();

        protected override void Restart() => Clock.Reset();
    }
}
