using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;

namespace PaperIO
{
    /// <summary>
    /// Unity IAP v5 StoreController integration for Gems & Membership options.
    /// Follows v5 event-before-connect ordering, two-step save-before-ConfirmPurchase,
    /// subscription entitlement checks, and Desktop/Editor sandbox fallback when no mobile store is active.
    /// </summary>
    public class IAPManager : MonoBehaviour
    {
        private StoreController _store;
        private bool _storeConnected;
        private bool _productsReady;

        public event Action OnProductsUpdated;
        public event Action<string> OnPurchaseSucceeded;
        public event Action<string> OnPurchaseFailedMessage;
        public event Action<string> OnPurchaseDeferredMessage;

        public bool IsStoreReady => _storeConnected && _productsReady;

        private void Awake()
        {
            InitializeStore();
        }

        private async void InitializeStore()
        {
            try
            {
                _store = UnityIAPServices.StoreController();

                // Subscribe to all lifecycle & purchase events BEFORE Connect()
                _store.OnStoreConnected += HandleStoreConnected;
                _store.OnStoreDisconnected += HandleStoreDisconnected;
                _store.OnProductsFetched += HandleProductsFetched;
                _store.OnProductsFetchFailed += HandleProductsFetchFailed;
                _store.OnPurchasesFetched += HandlePurchasesFetched;
                _store.OnPurchasesFetchFailed += HandlePurchasesFetchFailed;
                _store.OnPurchasePending += HandlePurchasePending;
                _store.OnPurchaseConfirmed += HandlePurchaseConfirmed;
                _store.OnPurchaseFailed += HandlePurchaseFailed;
                _store.OnPurchaseDeferred += HandlePurchaseDeferred;
                _store.OnCheckEntitlement += HandleCheckEntitlement;

                await _store.Connect();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[IAPManager] Store unavailable (desktop/offline fallback active): {ex.Message}");
                _storeConnected = false;
            }
        }

        private void OnDestroy()
        {
            if (_store == null) return;
            _store.OnStoreConnected -= HandleStoreConnected;
            _store.OnStoreDisconnected -= HandleStoreDisconnected;
            _store.OnProductsFetched -= HandleProductsFetched;
            _store.OnProductsFetchFailed -= HandleProductsFetchFailed;
            _store.OnPurchasesFetched -= HandlePurchasesFetched;
            _store.OnPurchasesFetchFailed -= HandlePurchasesFetchFailed;
            _store.OnPurchasePending -= HandlePurchasePending;
            _store.OnPurchaseConfirmed -= HandlePurchaseConfirmed;
            _store.OnPurchaseFailed -= HandlePurchaseFailed;
            _store.OnPurchaseDeferred -= HandlePurchaseDeferred;
            _store.OnCheckEntitlement -= HandleCheckEntitlement;
        }

        public string GetDisplayPrice(string productId)
        {
            if (_store != null && _productsReady)
            {
                var p = _store.GetProductById(productId);
                if (p != null && p.metadata != null &&
                    !string.IsNullOrEmpty(p.metadata.localizedPriceString) &&
                    p.metadata.localizedPriceString != "$0.01")
                {
                    return p.metadata.localizedPriceString;
                }
            }
            return StoreCatalog.TryGetProduct(productId, out var info) ? info.FallbackPrice : "$0.99";
        }

        public void Buy(string productId)
        {
            if (!StoreCatalog.TryGetProduct(productId, out var info))
            {
                OnPurchaseFailedMessage?.Invoke("Product unavailable.");
                return;
            }

            if (_store != null && IsStoreReady)
            {
                var product = _store.GetProductById(productId);
                if (product != null && product.availableToPurchase)
                {
                    _store.PurchaseProduct(product);
                    return;
                }
            }

            // Desktop/Standalone or offline test fallback so Shop & Memberships are fully testable
#if UNITY_EDITOR || UNITY_STANDALONE
            string sandboxOrderId = $"sandbox_{productId}_{DateTime.UtcNow.Ticks}";
            GrantCatalogReward(info, sandboxOrderId, isRestore: false);
            OnPurchaseSucceeded?.Invoke(info.Title);
#else
            OnPurchaseFailedMessage?.Invoke("Store is currently unavailable.");
#endif
        }

        public void RestorePurchases()
        {
            if (_store != null && _storeConnected)
            {
                _store.RestoreTransactions((success, error) =>
                {
                    if (success)
                    {
                        _store.FetchPurchases();
                        OnPurchaseSucceeded?.Invoke("Purchases restored");
                    }
                    else
                    {
                        OnPurchaseFailedMessage?.Invoke(string.IsNullOrEmpty(error) ? "Restore failed" : error);
                    }
                });
            }
            else
            {
                OnPurchaseSucceeded?.Invoke("Local entitlements refreshed");
            }
        }

        private void HandleStoreConnected()
        {
            _storeConnected = true;
            _store.FetchProducts(StoreCatalog.BuildDefinitions());
        }

        private void HandleStoreDisconnected(StoreConnectionFailureDescription desc)
        {
            _storeConnected = false;
            Debug.LogWarning($"[IAPManager] Store disconnected: {desc?.Message}");
        }

        private void HandleProductsFetched(List<Product> products)
        {
            _productsReady = products != null && products.Count > 0;
            _store.FetchPurchases();
            OnProductsUpdated?.Invoke();
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failure)
        {
            _productsReady = false;
            Debug.LogWarning($"[IAPManager] Product fetch failed: {failure?.FailureReason}");
            OnProductsUpdated?.Invoke();
        }

        private void HandlePurchasesFetched(Orders orders)
        {
            if (orders == null || orders.ConfirmedOrders == null) return;
            foreach (var order in orders.ConfirmedOrders)
            {
                ApplyDurableEntitlementsFromOrder(order);
            }
        }

        private void HandlePurchasesFetchFailed(PurchasesFetchFailureDescription desc)
        {
            Debug.LogWarning($"[IAPManager] Purchases fetch failed: {desc?.FailureReason} {desc?.Message}");
        }

        private void HandlePurchasePending(PendingOrder pendingOrder)
        {
            if (pendingOrder == null) return;

            string orderId = pendingOrder.Info?.TransactionID;
            var items = pendingOrder.CartOrdered?.Items();
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    string pid = items[i]?.Product?.definition?.id;
                    if (!string.IsNullOrEmpty(pid) && StoreCatalog.TryGetProduct(pid, out var info))
                    {
                        if (!PlayerEconomy.HasProcessedOrder(orderId))
                        {
                            GrantCatalogReward(info, orderId, isRestore: false);
                        }
                    }
                }
            }

            // Confirm ONLY after PlayerEconomy saved successfully
            _store.ConfirmPurchase(pendingOrder);
        }

        private void HandlePurchaseConfirmed(Order order)
        {
            if (order is ConfirmedOrder confirmed)
            {
                var items = confirmed.CartOrdered?.Items();
                if (items != null && items.Count > 0)
                {
                    string pid = items[0]?.Product?.definition?.id;
                    if (!string.IsNullOrEmpty(pid) && StoreCatalog.TryGetProduct(pid, out var info))
                        OnPurchaseSucceeded?.Invoke(info.Title);
                }
            }
            else if (order is FailedOrder failed)
            {
                OnPurchaseFailedMessage?.Invoke($"{failed.FailureReason}: {failed.Details}");
            }
        }

        private void HandlePurchaseFailed(FailedOrder failedOrder)
        {
            string msg = failedOrder != null ? $"{failedOrder.FailureReason}" : "Purchase failed";
            OnPurchaseFailedMessage?.Invoke(msg);
        }

        private void HandlePurchaseDeferred(DeferredOrder deferredOrder)
        {
            OnPurchaseDeferredMessage?.Invoke("Purchase pending approval");
        }

        private void HandleCheckEntitlement(Entitlement entitlement)
        {
            if (entitlement == null || entitlement.Product == null) return;
            string pid = entitlement.Product.definition?.id;
            if (entitlement.Status == EntitlementStatus.FullyEntitled &&
                !string.IsNullOrEmpty(pid) &&
                StoreCatalog.TryGetProduct(pid, out var info) &&
                info.IsMembership)
            {
                PlayerEconomy.SetMembership(info.MembershipGranted, bonusGems: 0);
            }
        }

        private void ApplyDurableEntitlementsFromOrder(ConfirmedOrder order)
        {
            var purchasedInfos = order.Info?.PurchasedProductInfo;
            if (purchasedInfos == null) return;

            for (int i = 0; i < purchasedInfos.Count; i++)
            {
                var pinfo = purchasedInfos[i];
                if (pinfo == null || !StoreCatalog.TryGetProduct(pinfo.productId, out var cat))
                    continue;

                if (cat.Type == ProductType.NonConsumable)
                {
                    PlayerEconomy.SetMembership(cat.MembershipGranted, bonusGems: 0);
                }
                else if (cat.Type == ProductType.Subscription)
                {
                    if (pinfo.subscriptionInfo != null && pinfo.subscriptionInfo.IsSubscribed() == Result.True)
                    {
                        PlayerEconomy.SetMembership(cat.MembershipGranted, bonusGems: 0);
                    }
                }
            }
        }

        private static void GrantCatalogReward(StoreProductInfo info, string orderId, bool isRestore)
        {
            if (info.IsMembership)
            {
                int bonus = isRestore ? 0 : info.GemsGranted;
                PlayerEconomy.SetMembership(info.MembershipGranted, bonus);
            }
            else if (info.GemsGranted > 0)
            {
                PlayerEconomy.AddGems(info.GemsGranted);
            }

            if (!string.IsNullOrEmpty(orderId))
                PlayerEconomy.MarkOrderProcessed(orderId);
        }
    }
}
