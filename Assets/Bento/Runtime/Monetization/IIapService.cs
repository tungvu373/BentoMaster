using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Bento.Runtime.Monetization
{
    public interface IIapService
    {
        bool IsInitialized { get; }
        event Action<IapPurchaseResult> OnPurchaseCompleted;

        UniTask InitializeAsync(CancellationToken ct = default);
        string GetLocalizedPrice(string productId, string fallback);
        UniTask<IapPurchaseResult> PurchaseAsync(string productId, CancellationToken ct = default);
        UniTask<bool> RestorePurchasesAsync(CancellationToken ct = default);
    }
}
