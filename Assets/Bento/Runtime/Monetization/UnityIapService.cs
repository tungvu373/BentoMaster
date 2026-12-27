using System;
using System.Collections.Generic;
using System.Threading;
using Bento.Runtime.UI;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;

namespace Bento.Runtime.Monetization
{
    /// <summary>
    /// Real Google Play Billing v8 adapter built strictly on Unity IAP v5.1.2 StoreController API:
    /// - Subscribes ALL events BEFORE calling Connect()
    /// - Fetches products then fetches existing purchases
    /// - Grants content idempotently in OnPurchasePending then calls ConfirmPurchase(pendingOrder)
    /// - Pattern-matches ConfirmedOrder vs FailedOrder in OnPurchaseConfirmed
    /// - Uses zero legacy v4 APIs.
    /// </summary>
    public sealed class UnityIapService : IIapService
    {
        private readonly ShopCatalogConfig _catalog;
        private readonly EconomyService _economy;

        private StoreController _store;
        private UniTaskCompletionSource<IapPurchaseResult> _activePurchaseTcs;
        private string _activePurchaseProductId;

        public bool IsInitialized { get; private set; }
        public event Action<IapPurchaseResult> OnPurchaseCompleted;

        public UnityIapService(ShopCatalogConfig catalog, EconomyService economy)
        {
            _catalog = catalog;
            _economy = economy;
        }

        public async UniTask InitializeAsync(CancellationToken ct = default)
        {
            if (IsInitialized) return;

            _store = UnityIAPServices.StoreController();

            // Subscribe ALL events BEFORE Connect() per Unity IAP v5 contract
            _store.OnStoreDisconnected += HandleStoreDisconnected;
            _store.OnProductsFetched += HandleProductsFetched;
            _store.OnProductsFetchFailed += HandleProductsFetchFailed;
            _store.OnPurchasesFetched += HandlePurchasesFetched;
            _store.OnPurchasesFetchFailed += HandlePurchasesFetchFailed;
            _store.OnPurchasePending += HandlePurchasePending;
            _store.OnPurchaseConfirmed += HandlePurchaseConfirmed;
            _store.OnPurchaseFailed += HandlePurchaseFailed;
            _store.OnPurchaseDeferred += HandlePurchaseDeferred;

            try
            {
                await _store.Connect();
                var defs = BuildProductDefinitions();
                _store.FetchProducts(defs);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UnityIapService] Connect failed: {ex.Message}");
            }
        }

        public string GetLocalizedPrice(string productId, string fallback)
        {
            if (_store != null)
            {
                var prod = _store.GetProductById(productId);
                if (prod != null && prod.metadata != null && !string.IsNullOrEmpty(prod.metadata.localizedPriceString))
                    return prod.metadata.localizedPriceString;
            }
            return BentoLoc.IapFallbackPrice(productId, fallback);
        }

        public UniTask<IapPurchaseResult> PurchaseAsync(string productId, CancellationToken ct = default)
        {
            if (_store == null || !IsInitialized)
                return UniTask.FromResult(new IapPurchaseResult(false, productId, message: BentoLoc.T("Google Play Store is not ready.", "Cửa hàng Google Play chưa sẵn sàng.")));

            var product = _store.GetProductById(productId);
            if (product == null)
                return UniTask.FromResult(new IapPurchaseResult(false, productId, message: BentoLoc.T("Product not found.", "Không tìm thấy gói sản phẩm.")));

            if (_activePurchaseTcs != null)
                return UniTask.FromResult(new IapPurchaseResult(false, productId, message: BentoLoc.T("A purchase is already in progress.", "Đang có giao dịch khác đang xử lý.")));

            _activePurchaseProductId = productId;
            _activePurchaseTcs = new UniTaskCompletionSource<IapPurchaseResult>();
            _store.PurchaseProduct(product);
            return _activePurchaseTcs.Task;
        }

        public UniTask<bool> RestorePurchasesAsync(CancellationToken ct = default)
        {
            if (_store == null || !IsInitialized)
                return UniTask.FromResult(false);

            var utcs = new UniTaskCompletionSource<bool>();
            _store.RestoreTransactions((success, err) =>
            {
                if (!success && !string.IsNullOrEmpty(err))
                    Debug.LogWarning($"[UnityIapService] RestoreTransactions error: {err}");
                _store.FetchPurchases();
                utcs.TrySetResult(success);
            });
            return utcs.Task;
        }

        private List<ProductDefinition> BuildProductDefinitions()
        {
            var list = new List<ProductDefinition>();
            if (_catalog != null && _catalog.IapItems != null)
            {
                for (int i = 0; i < _catalog.IapItems.Count; i++)
                {
                    var item = _catalog.IapItems[i];
                    var pType = item.Kind == IapProductKind.NonConsumable ? ProductType.NonConsumable : ProductType.Consumable;
                    list.Add(new ProductDefinition(item.ProductId, pType));
                }
            }
            return list;
        }

        private void HandleStoreDisconnected(StoreConnectionFailureDescription failure)
        {
            Debug.LogWarning($"[UnityIapService] Store disconnected: {failure?.Message}");
            IsInitialized = false;
        }

        private void HandleProductsFetched(List<Product> products)
        {
            IsInitialized = true;
            _store?.FetchPurchases();
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failure)
        {
            Debug.LogWarning($"[UnityIapService] Products fetch failed: {failure?.FailureReason}");
        }

        private void HandlePurchasesFetched(Orders orders)
        {
            if (orders == null || _economy == null) return;
            foreach (var confirmed in orders.ConfirmedOrders)
            {
                GrantOrderItems(confirmed, isRestore: true);
            }
        }

        private void HandlePurchasesFetchFailed(PurchasesFetchFailureDescription failure)
        {
            Debug.LogWarning($"[UnityIapService] Purchases fetch failed: {failure?.FailureReason} {failure?.Message}");
        }

        private void HandlePurchasePending(PendingOrder pendingOrder)
        {
            if (pendingOrder == null) return;

            // Grant content idempotently BEFORE confirming purchase
            GrantOrderItems(pendingOrder, isRestore: false);
            _store?.ConfirmPurchase(pendingOrder);
        }

        private void HandlePurchaseConfirmed(Order order)
        {
            if (order is ConfirmedOrder confirmed)
            {
                string pid = ExtractFirstProductId(confirmed) ?? _activePurchaseProductId ?? "";
                string txId = confirmed.Info?.TransactionID ?? "";
                var res = new IapPurchaseResult(true, pid, txId, BentoLoc.T("Purchase successful!", "Mua thành công!"));
                OnPurchaseCompleted?.Invoke(res);
                _activePurchaseTcs?.TrySetResult(res);
                _activePurchaseTcs = null;
            }
            else if (order is FailedOrder failed)
            {
                string pid = ExtractFirstProductId(failed) ?? _activePurchaseProductId ?? "";
                var res = new IapPurchaseResult(false, pid, message: BentoLoc.T($"Purchase confirmation failed: {failed.FailureReason}", $"Xác nhận giao dịch thất bại: {failed.FailureReason}"));
                OnPurchaseCompleted?.Invoke(res);
                _activePurchaseTcs?.TrySetResult(res);
                _activePurchaseTcs = null;
            }
        }

        private void HandlePurchaseFailed(FailedOrder failedOrder)
        {
            string pid = ExtractFirstProductId(failedOrder) ?? _activePurchaseProductId ?? "";
            bool cancelled = failedOrder != null && failedOrder.FailureReason == PurchaseFailureReason.UserCancelled;
            var res = new IapPurchaseResult(false, pid, message: failedOrder?.Details ?? BentoLoc.T("Purchase failed.", "Giao dịch thất bại."), cancelled: cancelled);
            OnPurchaseCompleted?.Invoke(res);
            _activePurchaseTcs?.TrySetResult(res);
            _activePurchaseTcs = null;
        }

        private void HandlePurchaseDeferred(DeferredOrder deferredOrder)
        {
            string pid = ExtractFirstProductId(deferredOrder) ?? _activePurchaseProductId ?? "";
            var res = new IapPurchaseResult(false, pid, message: BentoLoc.T("Purchase pending approval.", "Giao dịch đang chờ duyệt."), isPending: true);
            OnPurchaseCompleted?.Invoke(res);
            _activePurchaseTcs?.TrySetResult(res);
            _activePurchaseTcs = null;
        }

        private void GrantOrderItems(Order order, bool isRestore)
        {
            if (order?.CartOrdered == null || _economy == null) return;
            string txId = order.Info?.TransactionID ?? "";
            foreach (var cartItem in order.CartOrdered.Items())
            {
                string pid = cartItem?.Product?.definition?.id;
                if (!string.IsNullOrEmpty(pid))
                    _economy.ApplyIapEntitlement(pid, txId, isRestore);
            }
        }

        private static string ExtractFirstProductId(Order order)
        {
            if (order?.CartOrdered == null) return null;
            foreach (var item in order.CartOrdered.Items())
            {
                if (item?.Product?.definition != null)
                    return item.Product.definition.id;
            }
            return null;
        }
    }
}
