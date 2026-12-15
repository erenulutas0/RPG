using Cryptforge.Progression;
using Cryptforge.Save;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 39, Save/: the rules a mutant survived in the files Tools/CombatChecks compiles, each stated as a test.
    public sealed class MutantsSaveTests
    {
        // ProfileMigration.cs:22: a version 1 profile walks every step - version 2's heroes too, not only the ones after.
        [Test]
        public void AVersionOneProfileTakesEveryStep()
        {
            var data = new ProfileSaveData { saveVersion = 1, unlockedHeroIds = new[] { "hero_stale" }, selectedHeroId = "hero_stale" };
            ProfileSaveData upgraded = ProfileMigration.Upgrade(data);
            Assert.That(upgraded.unlockedHeroIds, Is.Empty, "version 2's step: only the heroes open from the start");
            Assert.That(upgraded.selectedHeroId, Is.Empty);
        }

        // ProfileMigration.cs:43-45: a profile from before gear starts on Forged, with no pending reroll of any line.
        [Test]
        public void AProfileFromBeforeGearStartsOnForgedWithNoReroll()
        {
            ProfileSaveData upgraded = ProfileMigration.Upgrade(new ProfileSaveData { saveVersion = 3, selectedTier = 2 });
            Assert.That(upgraded.selectedTier, Is.EqualTo((int)DifficultyTier.Forged));
            Assert.That(upgraded.pendingRerollLines, Is.Empty, "no line at all, not one empty one");
            Assert.That(upgraded.pendingRerollKey, Is.Empty);
        }

        // ProfileMigration.cs:60: Forged's depth record is the version 4 profile's own, never more - 0 stays 0, below 0 is 0.
        [Test]
        public void ForgedsDepthRecordIsTheProfilesOwn()
        {
            foreach ((int deepest, int record) in new[] { (0, 0), (-3, 0), (2, 2) })
            {
                ProfileSaveData upgraded = ProfileMigration.Upgrade(new ProfileSaveData { saveVersion = 4, deepestFloorCleared = deepest });
                Assert.That(upgraded.tierProgress[(int)DifficultyTier.Forged].deepestFloorCleared, Is.EqualTo(record), $"deepest {deepest}");
                Assert.That(upgraded.tierProgress[(int)DifficultyTier.Tempered].deepestFloorCleared, Is.Zero);
            }
        }
    }
}
