using System;
using System.Collections.Generic;
using System.IO;
using Cryptforge.Analytics;

namespace Cryptforge.Monetisation
{
    // The skip's entitlement (docs/58 3.3) over the store and the cache. It starts from the cache, so the skip works offline
    // from the first frame; Refresh (on start) asks the store, and a store that answers is the truth: the cache becomes its
    // list (a refund or another account takes the skip away) and every completed purchase not yet acknowledged is
    // acknowledged. A store that cannot answer leaves the cache as it was. Purchase grants on Purchased and AlreadyOwned,
    // acknowledges a new purchase, and writes store_purchase. A Pending purchase grants nothing: the next Refresh that sees
    // it completed grants it, and writes store_purchase for it then - purchased_late, its purchase never acknowledged - as
    // for any product the store's answer grants that the cache did not hold (restored: bought before a reinstall or on
    // another phone). Restoring a purchase (Refresh) is apart from restoring a save: neither touches the other.
    // A query answered while a purchase is open leaves the product being bought to the purchase's own answer: a real
    // store's account owns it as soon as the payment goes through, before that answer reaches the game, and the query
    // logged it purchased_late ahead of the purchase's purchased - one purchase twice. The purchase writes, logs and
    // acknowledges it (OnPurchased); one that never answers (the app killed with the sheet up) is still not in the cache,
    // and the next launch's query logs it purchased_late.
    //
    // The purchase sheet is a screen the game opens over itself: the play session's clock is told it is up from the
    // purchase's opening to the store's answer (SessionClock.ExternalOpened), so the trip to it is not a new session.
    public sealed class EntitlementService
    {
        private readonly IStoreEntitlements _store;
        private readonly EntitlementCache _cache;
        private readonly IAnalytics _analytics;
        private readonly Func<DateTime> _utcNow;
        private readonly SessionClock _sessions;
        private readonly EntitlementCacheData _data;
        private bool _purchasing;
        // The product the open purchase is buying; null while none is open.
        private string _purchasingProductId;
        // Products a purchase granted while a query was out: the query's list was taken before them, so it must not take
        // them away (a skip bought while Play Billing was still connecting).
        private readonly List<string> _grantedDuringQuery = new List<string>();

        // Fires when what is owned changes.
        public event Action Changed;

        public EntitlementCacheData Data => _data;
        public bool IsRefreshing { get; private set; }
        public bool IsPurchasing => _purchasing;
        // Whether the last finished query had an answer; null before one finishes.
        public bool? LastRefreshSucceeded { get; private set; }
        public int AcknowledgeFailures { get; private set; }
        // The type and message of the last cache write that failed; null after a success.
        public string LastPersistError { get; private set; }

        // cache null: nothing is written (a test, or a capture). analytics null: no telemetry. utcNow: DateTime.UtcNow.
        // sessions null: no play session is told of the purchase sheet.
        public EntitlementService(IStoreEntitlements store, EntitlementCache cache, IAnalytics analytics = null,
            Func<DateTime> utcNow = null, SessionClock sessions = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _cache = cache;
            _analytics = analytics;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            _sessions = sessions;
            _data = cache != null ? cache.Load() : new EntitlementCacheData();
        }

        public bool Owns(string productId) => _data.Owns(productId);

        public bool OwnsSkip => _data.Owns(StoreProducts.SkipRewardVideos);

        public void Refresh(Action onDone = null)
        {
            if (IsRefreshing)
            {
                onDone?.Invoke();
                return;
            }
            IsRefreshing = true;
            _grantedDuringQuery.Clear();
            _store.QueryOwned(result => OnQueried(result, onDone));
        }

        // Opens the store's purchase for productId; onDone with the store's answer. A second call while one is open is
        // refused as Failed without reaching the store.
        public void Purchase(string productId, Action<StorePurchaseResult> onDone = null)
        {
            if (string.IsNullOrEmpty(productId))
                throw new ArgumentException("A product id is required.", nameof(productId));
            if (_purchasing)
            {
                onDone?.Invoke(StorePurchaseResult.Failed);
                return;
            }
            _purchasing = true;
            _purchasingProductId = productId;
            // The purchase sheet takes the screen until the store answers (OnPurchased closes it).
            _sessions?.ExternalOpened();
            _store.Purchase(productId, result => OnPurchased(productId, result, onDone));
        }

        private void OnQueried(StoreQueryResult result, Action onDone)
        {
            if (!IsRefreshing)
                return;
            IsRefreshing = false;
            LastRefreshSucceeded = result != null && result.Succeeded;
            var grantedDuringQuery = new List<string>(_grantedDuringQuery);
            _grantedDuringQuery.Clear();
            if (LastRefreshSucceeded == true)
            {
                // The product a purchase still has open is the purchase's to settle (OnPurchased): the answer neither logs,
                // grants, takes nor acknowledges it, and the cache keeps it as it was.
                string bought = _purchasing ? _purchasingProductId : null;
                var ids = new List<string>(result.Owned.Count);
                // What the answer grants that the cache did not hold (a purchase granted while the query was out is held
                // already, and its own store_purchase was written).
                var newlyOwned = new List<OwnedProduct>();
                foreach (OwnedProduct product in result.Owned)
                {
                    if (string.Equals(product.ProductId, bought, StringComparison.Ordinal))
                        continue;
                    if (!_data.Owns(product.ProductId) && !ids.Contains(product.ProductId))
                        newlyOwned.Add(product);
                    if (!ids.Contains(product.ProductId))
                        ids.Add(product.ProductId);
                }
                if (bought != null && _data.Owns(bought) && !ids.Contains(bought))
                    ids.Add(bought);
                foreach (string granted in grantedDuringQuery)
                {
                    if (!ids.Contains(granted))
                        ids.Add(granted);
                }
                bool changed = _data.ReplaceWith(ids);
                _data.ConfirmedUtc = Now();
                Persist();
                // Written, then logged, then acknowledged, as a purchase is (OnPurchased): acknowledged or not as the store
                // answered, before this acknowledges it.
                foreach (OwnedProduct product in newlyOwned)
                    _analytics?.Emit(MonetisationTelemetry.StorePurchaseEvent,
                        MonetisationTelemetry.StoreGrant(product.ProductId, product.Acknowledged));
                foreach (OwnedProduct product in result.Owned)
                {
                    if (!product.Acknowledged && !string.Equals(product.ProductId, bought, StringComparison.Ordinal))
                        Acknowledge(product.ProductId);
                }
                if (changed)
                    Changed?.Invoke();
            }
            onDone?.Invoke();
        }

        private void OnPurchased(string productId, StorePurchaseResult result, Action<StorePurchaseResult> onDone)
        {
            if (!_purchasing)
                return;
            _purchasing = false;
            _purchasingProductId = null;
            _sessions?.ExternalClosed();
            bool granted = false;
            if (result == StorePurchaseResult.Purchased || result == StorePurchaseResult.AlreadyOwned)
            {
                granted = _data.Grant(productId);
                if (IsRefreshing && !_grantedDuringQuery.Contains(productId))
                    _grantedDuringQuery.Add(productId);
                _data.ConfirmedUtc = Now();
                Persist();
            }
            _analytics?.Emit(MonetisationTelemetry.StorePurchaseEvent, MonetisationTelemetry.StorePurchase(productId, result));
            // Acknowledged once granted and written: a crash before it is mended by the next start's Refresh.
            if (result == StorePurchaseResult.Purchased)
                Acknowledge(productId);
            if (granted)
                Changed?.Invoke();
            onDone?.Invoke(result);
        }

        private void Acknowledge(string productId)
        {
            _store.Acknowledge(productId, done =>
            {
                if (!done)
                    AcknowledgeFailures++;
            });
        }

        private DateTime Now()
        {
            DateTime now = _utcNow();
            DateTime utc = now.Kind == DateTimeKind.Local ? now.ToUniversalTime() : now;
            // To the second, as the file keeps it.
            return new DateTime(utc.Ticks - utc.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
        }

        private void Persist()
        {
            if (_cache == null)
                return;
            try
            {
                _cache.Save(_data);
                LastPersistError = null;
            }
            catch (IOException exception)
            {
                LastPersistError = exception.GetType().Name + ": " + exception.Message;
            }
            catch (UnauthorizedAccessException exception)
            {
                LastPersistError = exception.GetType().Name + ": " + exception.Message;
            }
        }
    }
}
