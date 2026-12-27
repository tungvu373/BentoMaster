using System;
using System.Threading;
using Bento.Runtime.UI;
using Cysharp.Threading.Tasks;
using GoogleMobileAds.Api;
using UnityEngine;

namespace Bento.Runtime.Monetization
{
    /// <summary>
    /// Real Google Mobile Ads (v11.7.0) adapter using UMP Consent + Test/Configured Ad Unit IDs.
    /// Automatically pauses game audio during full-screen ads and preloads next ads after dismissal.
    /// </summary>
    public sealed class AdMobAdsService : IAdsService
    {
        private readonly AdUnitConfig _config;
        private readonly Action<bool> _onAdAudioSuspend;
        private readonly AdConsentManager _consent = new AdConsentManager();

        private RewardedAd _rewardedAd;
        private InterstitialAd _interstitialAd;
        private bool _loadingRewarded;
        private bool _loadingInterstitial;
        private bool _initializing;
        private bool _consentReady;

        public bool IsInitialized { get; private set; }
        public bool IsRewardedReady => _rewardedAd != null && _rewardedAd.CanShowAd();
        public bool IsInterstitialReady => _interstitialAd != null && _interstitialAd.CanShowAd();
        public bool IsPrivacyOptionsRequired => _consent.IsPrivacyOptionsRequired;

        public AdMobAdsService(AdUnitConfig config, Action<bool> onAdAudioSuspend = null)
        {
            _config = config;
            _onAdAudioSuspend = onAdAudioSuspend;
        }

        public async UniTask InitializeAsync(CancellationToken ct = default)
        {
            if (_initializing) return;
            _initializing = true;
            try
            {
#pragma warning disable CS0618
                MobileAds.RaiseAdEventsOnUnityMainThread = true;
#pragma warning restore CS0618

                _consentReady = await _consent.RequestConsentAsync(ct);
                if (!_consentReady)
                {
                    Debug.Log("[AdMobAdsService] Consent did not allow ad requests yet.");
                }

                if (!IsInitialized)
                {
                    var initDone = new UniTaskCompletionSource();
                    MobileAds.Initialize(_ =>
                    {
                        IsInitialized = true;
                        initDone.TrySetResult();
                    });
                    await initDone.Task;
                }

                if (_consentReady)
                {
                    PreloadRewarded();
                    PreloadInterstitial();
                }
            }
            finally
            {
                _initializing = false;
            }
        }

        /// <summary>
        /// Recovers ad preloading if the player launched offline (Airplane Mode) and later reconnected to Wi-Fi/4G.
        /// </summary>
        public void EnsureAdsReadyOnReconnect()
        {
            if (Application.internetReachability == NetworkReachability.NotReachable) return;
            if (!IsInitialized || !_consentReady)
            {
                InitializeAsync().Forget();
                return;
            }
            if (!IsRewardedReady) PreloadRewarded();
            if (!IsInterstitialReady) PreloadInterstitial();
        }

        public UniTask<AdResult> ShowRewardedAsync(RewardedAdPlacement placement, CancellationToken ct = default)
        {
            if (!IsRewardedReady)
            {
                EnsureAdsReadyOnReconnect();
                return UniTask.FromResult(new AdResult(AdShowOutcome.NotReady, "Ad is not ready yet. Please try again shortly."));
            }

            var utcs = new UniTaskCompletionSource<AdResult>();
            bool rewardEarned = false;
            var ad = _rewardedAd;
            _rewardedAd = null;
            _onAdAudioSuspend?.Invoke(true);

            ad.OnAdFullScreenContentClosed += () =>
            {
                _onAdAudioSuspend?.Invoke(false);
                ad.Destroy();
                PreloadRewarded();
                utcs.TrySetResult(rewardEarned
                    ? new AdResult(AdShowOutcome.Completed, "Reward earned.")
                    : new AdResult(AdShowOutcome.Cancelled, "Ad closed before reward."));
            };

            ad.OnAdFullScreenContentFailed += err =>
            {
                _onAdAudioSuspend?.Invoke(false);
                ad.Destroy();
                PreloadRewarded();
                utcs.TrySetResult(new AdResult(AdShowOutcome.Failed, err != null ? err.GetMessage() : "Show failed."));
            };

            ad.Show(_ => { rewardEarned = true; });
            return utcs.Task;
        }

        public UniTask<AdResult> ShowInterstitialAsync(CancellationToken ct = default)
        {
            if (!IsInterstitialReady)
            {
                EnsureAdsReadyOnReconnect();
                return UniTask.FromResult(new AdResult(AdShowOutcome.NotReady, "Interstitial not ready."));
            }

            var utcs = new UniTaskCompletionSource<AdResult>();
            var ad = _interstitialAd;
            _interstitialAd = null;
            _onAdAudioSuspend?.Invoke(true);

            ad.OnAdFullScreenContentClosed += () =>
            {
                _onAdAudioSuspend?.Invoke(false);
                ad.Destroy();
                PreloadInterstitial();
                utcs.TrySetResult(new AdResult(AdShowOutcome.Completed, "Interstitial closed."));
            };

            ad.OnAdFullScreenContentFailed += err =>
            {
                _onAdAudioSuspend?.Invoke(false);
                ad.Destroy();
                PreloadInterstitial();
                utcs.TrySetResult(new AdResult(AdShowOutcome.Failed, err != null ? err.GetMessage() : "Interstitial failed."));
            };

            ad.Show();
            return utcs.Task;
        }

        public async UniTask ShowPrivacyOptionsFormAsync(CancellationToken ct = default)
        {
            if (_consent.IsPrivacyOptionsRequired)
            {
                await _consent.ShowPrivacyOptionsAsync(ct);
            }
            else
            {
                PrivacyPolicyModal.Show(_config != null ? _config.PrivacyPolicyUrl : "");
            }
        }

        private void PreloadRewarded()
        {
            if (_loadingRewarded || _config == null || string.IsNullOrEmpty(_config.AndroidRewardedId)) return;
            _loadingRewarded = true;
            RewardedAd.Load(_config.AndroidRewardedId, new AdRequest(), (ad, err) =>
            {
                _loadingRewarded = false;
                if (err != null || ad == null)
                {
                    Debug.LogWarning($"[AdMobAdsService] Rewarded load failed: {err?.GetMessage()}");
                    return;
                }
                _rewardedAd?.Destroy();
                _rewardedAd = ad;
            });
        }

        private void PreloadInterstitial()
        {
            if (_loadingInterstitial || _config == null || string.IsNullOrEmpty(_config.AndroidInterstitialId)) return;
            _loadingInterstitial = true;
            InterstitialAd.Load(_config.AndroidInterstitialId, new AdRequest(), (ad, err) =>
            {
                _loadingInterstitial = false;
                if (err != null || ad == null)
                {
                    Debug.LogWarning($"[AdMobAdsService] Interstitial load failed: {err?.GetMessage()}");
                    return;
                }
                _interstitialAd?.Destroy();
                _interstitialAd = ad;
            });
        }
    }
}
