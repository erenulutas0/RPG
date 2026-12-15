using System;
using System.IO;
using Cryptforge.Monetisation;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/80 (task 34): what the review of the game's code found, each with the test that failed before its fix.
    public sealed class CodeReviewTests
    {
        private string _folder;

        [SetUp]
        public void MakeFolder()
        {
            _folder = Path.Combine(Path.GetTempPath(), "cryptforge-review-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(_folder))
                Directory.Delete(_folder, true);
        }

        // 34a, finding 1: an older build over a newer one's entitlements.json read it as "owning nothing" and its first save
        // moved the newer file to .bak (the second deleted it). As the reward ledger does: a newer build's cache is kept as it
        // is, nothing is written this session.
        [Test]
        public void ANewerBuildsEntitlementCacheIsKeptWhole()
        {
            string path = Path.Combine(_folder, EntitlementCache.FileName);
            const string newer = "{\"saveVersion\":2,\"revision\":7,\"ownedProductIds\":[\"skip_ads\"],\"futureField\":1}";
            File.WriteAllText(path, newer);
            var cache = new EntitlementCache(_folder);
            EntitlementCacheData data = cache.Load();
            Assert.That(cache.IsReadOnly, Is.True);
            data.Grant("skip_ads");
            cache.Save(data);
            cache.Save(data);
            Assert.That(File.ReadAllText(path), Is.EqualTo(newer), "the newer build's file is untouched");
            Assert.That(File.Exists(path + ".bak"), Is.False);
            Assert.That(cache.LastLoadProblems, Has.Some.Contains("newer build"));
        }
    }
}
