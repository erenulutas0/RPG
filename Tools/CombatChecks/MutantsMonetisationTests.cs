using Cryptforge.Monetisation;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/73 task 55, Monetisation/: the rules a mutant survived in the files Tools/CombatChecks compiles, each stated as a
    // test.
    public sealed class MutantsMonetisationTests
    {
        // AdCounters.cs:25: the show rate is the shows over the matches - two matches and one show are half, not twice.
        [Test]
        public void TheShowRateIsTheShowsOverTheMatches()
        {
            var counters = new AdCounters();
            counters.RecordMatch();
            counters.RecordMatch();
            counters.RecordShow(RewardedVideoResult.Completed);
            Assert.That(counters.ShowRate, Is.EqualTo(0.5));
        }

        // EntitlementCache.cs:48: the store's list is a change when any product differs, the first included - one owned
        // product swapped for another is a change, as many as before.
        [Test]
        public void AProductSwappedForAnotherIsAChange()
        {
            var data = new EntitlementCacheData();
            data.Grant("product_a");
            Assert.That(data.ReplaceWith(new[] { "product_b" }), Is.True);
            Assert.That(data.OwnedProductIds, Is.EqualTo(new[] { "product_b" }));
            Assert.That(data.ReplaceWith(new[] { "product_b" }), Is.False, "the same list again");
        }

        // EntitlementService.cs:157: a purchase the store did not complete (cancelled, failed, pending) grants nothing and
        // raises no Changed - the offer's view has nothing new to read.
        [Test]
        public void APurchaseNotCompletedRaisesNoChange()
        {
            foreach (StorePurchaseResult result in new[] { StorePurchaseResult.Cancelled, StorePurchaseResult.Failed, StorePurchaseResult.Pending })
            {
                var store = new FakeStoreEntitlements { PurchaseByDefault = result };
                var service = new EntitlementService(store, null);
                int changes = 0;
                service.Changed += () => changes++;
                service.Purchase(StoreProducts.SkipRewardVideos);
                Assert.That((service.OwnsSkip, changes), Is.EqualTo((false, 0)), result.ToString());
            }
            var bought = new EntitlementService(new FakeStoreEntitlements(), null);
            int boughtChanges = 0;
            bought.Changed += () => boughtChanges++;
            bought.Purchase(StoreProducts.SkipRewardVideos);
            Assert.That((bought.OwnsSkip, boughtChanges), Is.EqualTo((true, 1)), "a completed purchase");
        }

        // FakeStoreEntitlements.cs:67: the offline store holds a product once - owned again, the first one owned included,
        // it is the same purchase with its acknowledgement as last set, and the store's answer lists it once.
        [Test]
        public void TheFakeStoreHoldsAProductOnce()
        {
            var store = new FakeStoreEntitlements();
            store.SetOwned("product_a", false);
            store.SetOwned("product_a", true);
            Assert.That(store.IsAcknowledged("product_a"), Is.True);
            StoreQueryResult answer = null;
            store.QueryOwned(r => answer = r);
            Assert.That(answer.Owned.Count, Is.EqualTo(1));
        }

        // EntitlementCache.cs:159: a cache that names no version is not one this build knows - it reads as none, as an
        // unreadable one does, and the store's answer decides.
        [Test]
        public void ACacheWithoutItsVersionIsNotRead()
        {
            Assert.That(EntitlementCache.Read("{\"revision\": 3, \"ownedProductIds\": [\"skip_reward_videos\"]}"), Is.Null);
            Assert.That(EntitlementCache.Read("{\"saveVersion\": 1, \"revision\": 3, \"ownedProductIds\": [\"skip_reward_videos\"]}")
                .OwnedProductIds, Is.EqualTo(new[] { "skip_reward_videos" }));
        }

        // RewardOfferCoordinator.cs:183: a run that banked no gold opens its result screen's offer as any run does - NoGold,
        // never thrown; only a negative amount is refused.
        [Test]
        public void ARunWithNoGoldOpensItsOfferAsNoGold()
        {
            var ledger = new RewardLedger();
            ledger.RecordCompletedRun("run_1");
            var offer = new RewardOfferCoordinator(new RewardOfferContext
            {
                Video = new FakeRewardedVideo(), Consent = new FakeAdConsent(true), OwnsSkip = () => false, Ledger = ledger
            });
            Assert.That(offer.Open("run_2", 0, () => true, gold => { }), Is.EqualTo(RewardOfferState.NoGold));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => offer.Open("run_3", -1, () => true, gold => { }));
        }

        // RewardOfferCoordinator.cs:272 and :277: a closed screen forgets its run (no id, no gold, no bonus), and the launch
        // keeps the newest 32 runs it closed - the oldest goes first, so the second-oldest, opened again, is still over.
        [Test]
        public void AClosedScreenKeepsTheNewestRunsAndForgetsItsOwn()
        {
            var ledger = new RewardLedger();
            var offer = new RewardOfferCoordinator(new RewardOfferContext
            {
                Video = new FakeRewardedVideo(), Consent = new FakeAdConsent(true), OwnsSkip = () => false, Ledger = ledger
            });
            for (int run = 1; run <= 33; run++)
            {
                offer.Open("run_" + run, 100, () => true, gold => { });
                offer.Close();
            }
            Assert.That((offer.RunId, offer.RunGold, offer.BonusGold), Is.EqualTo(((string)null, 0, 0)));
            Assert.That(ledger.CompletedRuns, Is.EqualTo(33));
            Assert.That(offer.Open("run_2", 100, () => true, gold => { }), Is.EqualTo(RewardOfferState.Resolved));
            Assert.That(ledger.CompletedRuns, Is.EqualTo(33), "the second-oldest is not counted again");
        }
    }
}
