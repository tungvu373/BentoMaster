using System;
using System.Collections.Generic;
using System.Threading;
using Bento.Runtime.UI;
using Cysharp.Threading.Tasks;

namespace Bento.Runtime.Monetization
{
    /// <summary>
    /// Instant mock IAP service for Unity Editor testing & automated unit/PlayMode tests.
    /// Grants entitlements cleanly via EconomyService and supports Restore Purchases.
    /// </summary>
    public sealed class MockIapService : IIapService
    {
        private readonly ShopCatalogConfig _catalog;
        private readonly EconomyService _economy;
        private readonly HashSet<string> _mockOwnedNonConsumables = new HashSet<string>();

        public bool IsInitialized { get; private set; }
        public event Action<IapPurchaseResult> OnPurchaseCompleted;

        public MockIapService(ShopCatalogConfig catalog, EconomyService economy)
        {
            _catalog = catalog;
            _economy = economy;
        }

        public UniTask InitializeAsync(CancellationToken ct = default)
        {
            IsInitialized = true;
            if (_economy != null)
            {
                if (_economy.HasRemovedAds) _mockOwnedNonConsumables.Add(ShopSkuIds.RemoveAds);
                if (_economy.StarterBundlePurchased) _mockOwnedNonConsumables.Add(ShopSkuIds.StarterBundle);
            }
            return UniTask.CompletedTask;
        }

        public string GetLocalizedPrice(string productId, string fallback)
        {
            var item = _catalog != null ? _catalog.GetItem(productId) : null;
            string rawFallback = item != null && !string.IsNullOrEmpty(item.FallbackPriceLabel) ? item.FallbackPriceLabel : fallback;
            return BentoLoc.IapFallbackPrice(productId, rawFallback);
        }

        public UniTask<IapPurchaseResult> PurchaseAsync(string productId, CancellationToken ct = default)
        {
            if (!IsInitialized)
                return UniTask.FromResult(new IapPurchaseResult(false, productId, message: "MockIAP not initialized."));

            string txId = $"mock_tx_{productId}_{Guid.NewGuid():N}";
            var item = _catalog != null ? _catalog.GetItem(productId) : null;
            if (item != null && item.Kind == IapProductKind.NonConsumable)
                _mockOwnedNonConsumables.Add(productId);

            _economy?.ApplyIapEntitlement(productId, txId, isRestore: false);

            var res = new IapPurchaseResult(true, productId, txId, BentoLoc.T("Purchase successful (Mock)!", "Mua thành công (Mock)!"));
            OnPurchaseCompleted?.Invoke(res);
            return UniTask.FromResult(res);
        }

        public UniTask<bool> RestorePurchasesAsync(CancellationToken ct = default)
        {
            if (_economy != null)
            {
                foreach (var sku in _mockOwnedNonConsumables)
                    _economy.ApplyIapEntitlement(sku, "", isRestore: true);
            }
            return UniTask.FromResult(true);
        }
    }
}
