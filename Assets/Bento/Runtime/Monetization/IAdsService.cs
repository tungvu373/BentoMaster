using System.Threading;
using Cysharp.Threading.Tasks;

namespace Bento.Runtime.Monetization
{
    public interface IAdsService
    {
        bool IsInitialized { get; }
        bool IsRewardedReady { get; }
        bool IsInterstitialReady { get; }
        bool IsPrivacyOptionsRequired { get; }

        UniTask InitializeAsync(CancellationToken ct = default);
        UniTask<AdResult> ShowRewardedAsync(RewardedAdPlacement placement, CancellationToken ct = default);
        UniTask<AdResult> ShowInterstitialAsync(CancellationToken ct = default);
        UniTask ShowPrivacyOptionsFormAsync(CancellationToken ct = default);
    }
}
