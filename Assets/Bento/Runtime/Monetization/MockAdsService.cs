using System;
using System.Threading;
using Bento.Runtime.UI;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.Monetization
{
    /// <summary>
    /// Editor / Prototype Mock Ads Service displaying a crisp 1.5s simulated ad overlay
    /// so Rewarded and Interstitial flows can be tested end-to-end without device billing or live fill.
    /// </summary>
    public sealed class MockAdsService : IAdsService
    {
        private readonly float _durationSeconds;
        private readonly bool _showOverlay;
        private readonly Action<bool> _onAdAudioSuspend;
        private readonly string _privacyPolicyUrl;

        public bool IsInitialized { get; private set; }
        public bool IsRewardedReady => IsInitialized;
        public bool IsInterstitialReady => IsInitialized;
        public bool IsPrivacyOptionsRequired => true;

        public MockAdsService(float durationSeconds = 1.5f, bool showOverlay = true, Action<bool> onAdAudioSuspend = null, string privacyPolicyUrl = "")
        {
            _durationSeconds = Mathf.Clamp(durationSeconds, 0.05f, 5f);
            _showOverlay = showOverlay;
            _onAdAudioSuspend = onAdAudioSuspend;
            _privacyPolicyUrl = privacyPolicyUrl;
        }

        public UniTask InitializeAsync(CancellationToken ct = default)
        {
            IsInitialized = true;
            return UniTask.CompletedTask;
        }

        public async UniTask<AdResult> ShowRewardedAsync(RewardedAdPlacement placement, CancellationToken ct = default)
        {
            if (!IsInitialized)
                return new AdResult(AdShowOutcome.NotReady, "MockAds not initialized.");

            _onAdAudioSuspend?.Invoke(true);
            try
            {
                bool completed = await ShowMockOverlayAsync(
                    $"REWARDED AD (TEST)\n{FormatPlacement(placement)}",
                    allowSkip: true, ct);
                return completed
                    ? new AdResult(AdShowOutcome.Completed, "Mock rewarded completed.")
                    : new AdResult(AdShowOutcome.Cancelled, "Mock rewarded cancelled by user.");
            }
            finally
            {
                _onAdAudioSuspend?.Invoke(false);
            }
        }

        public async UniTask<AdResult> ShowInterstitialAsync(CancellationToken ct = default)
        {
            if (!IsInitialized)
                return new AdResult(AdShowOutcome.NotReady, "MockAds not initialized.");

            _onAdAudioSuspend?.Invoke(true);
            try
            {
                await ShowMockOverlayAsync(
                    "INTERSTITIAL AD (TEST)\nRemove Ads permanently in Shop!",
                    allowSkip: false, ct);
                return new AdResult(AdShowOutcome.Completed, "Mock interstitial shown.");
            }
            finally
            {
                _onAdAudioSuspend?.Invoke(false);
            }
        }

        public UniTask ShowPrivacyOptionsFormAsync(CancellationToken ct = default)
        {
            PrivacyPolicyModal.Show(_privacyPolicyUrl);
            return UniTask.CompletedTask;
        }

        private async UniTask<bool> ShowMockOverlayAsync(string title, bool allowSkip, CancellationToken ct)
        {
            if (!_showOverlay || !Application.isPlaying)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(Mathf.Min(_durationSeconds, 0.05f)), ignoreTimeScale: true, cancellationToken: ct);
                return true;
            }

            var canvasGo = new GameObject("MockAdOverlayCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9999;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            var bgGo = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(canvasGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bgGo.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.05f, 0.90f);

            var cardGo = new GameObject("Card", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(canvasGo.transform, false);
            var cardRt = cardGo.GetComponent<RectTransform>();
            cardRt.sizeDelta = new Vector2(780f, 440f);
            cardGo.GetComponent<Image>().color = new Color(0.98f, 0.94f, 0.86f, 1f);

            var txtGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(cardGo.transform, false);
            var txtRt = txtGo.GetComponent<RectTransform>();
            txtRt.anchorMin = new Vector2(0.08f, 0.48f);
            txtRt.anchorMax = new Vector2(0.92f, 0.88f);
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;
            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            tmp.text = title;
            tmp.fontSize = 36f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.28f, 0.16f, 0.08f, 1f);

            var statusGo = new GameObject("Countdown", typeof(RectTransform), typeof(TextMeshProUGUI));
            statusGo.transform.SetParent(cardGo.transform, false);
            var stRt = statusGo.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.08f, 0.24f);
            stRt.anchorMax = new Vector2(0.92f, 0.45f);
            stRt.offsetMin = Vector2.zero;
            stRt.offsetMax = Vector2.zero;
            var stTmp = statusGo.GetComponent<TextMeshProUGUI>();
            stTmp.fontSize = 30f;
            stTmp.alignment = TextAlignmentOptions.Center;
            stTmp.color = new Color(0.55f, 0.30f, 0.12f, 1f);

            bool cancelled = false;
            if (allowSkip)
            {
                var skipGo = new GameObject("CancelBtn", typeof(RectTransform), typeof(Image), typeof(Button));
                skipGo.transform.SetParent(cardGo.transform, false);
                var skRt = skipGo.GetComponent<RectTransform>();
                skRt.anchorMin = new Vector2(0.32f, 0.06f);
                skRt.anchorMax = new Vector2(0.68f, 0.20f);
                skRt.offsetMin = Vector2.zero;
                skRt.offsetMax = Vector2.zero;
                skipGo.GetComponent<Image>().color = new Color(0.75f, 0.32f, 0.25f, 1f);
                var skLbl = new GameObject("Lbl", typeof(RectTransform), typeof(TextMeshProUGUI));
                skLbl.transform.SetParent(skipGo.transform, false);
                var slRt = skLbl.GetComponent<RectTransform>();
                slRt.anchorMin = Vector2.zero; slRt.anchorMax = Vector2.one;
                slRt.offsetMin = Vector2.zero; slRt.offsetMax = Vector2.zero;
                var slTmp = skLbl.GetComponent<TextMeshProUGUI>();
                slTmp.text = BentoLoc.T("Close (No Reward)", "Đóng (Không thưởng)");
                slTmp.fontSize = 24f;
                slTmp.alignment = TextAlignmentOptions.Center;
                slTmp.color = Color.white;
                skipGo.GetComponent<Button>().onClick.AddListener(() => cancelled = true);
            }

            try
            {
                float elapsed = 0f;
                while (elapsed < _durationSeconds && !cancelled && !ct.IsCancellationRequested)
                {
                    float left = Mathf.Max(0f, _durationSeconds - elapsed);
                    stTmp.text = BentoLoc.T($"Playing test ad... {left:0.0}s", $"Đang phát quảng cáo thử nghiệm... {left:0.0}s");
                    await UniTask.Yield(PlayerLoopTiming.Update, ct);
                    elapsed += Time.unscaledDeltaTime;
                }
                return !cancelled && !ct.IsCancellationRequested;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            finally
            {
                if (canvasGo != null) UnityEngine.Object.Destroy(canvasGo);
            }
        }

        private static string FormatPlacement(RewardedAdPlacement p)
        {
            switch (p)
            {
                case RewardedAdPlacement.ExtraHint: return BentoLoc.T("Get +1 Free Hint", "Nhận +1 Gợi Ý Miễn Phí");
                case RewardedAdPlacement.DoubleWinCoins: return BentoLoc.T("Double Win Coins (x2)", "Nhận x2 Xu Thưởng Thắng Màn");
                case RewardedAdPlacement.DailyFreeGift: return BentoLoc.T("Double Daily Gift Reward", "Nhân Đôi Hộp Quà Hằng Ngày");
                case RewardedAdPlacement.ThemeTrial3Levels: return BentoLoc.T("3-Level Free Box Theme Trial", "Dùng Thử Khay Gỗ 3 Màn Miễn Phí");
                case RewardedAdPlacement.SmartUnstuck: return BentoLoc.T("Free Smart Unstuck", "Gỡ Rối Thông Minh Miễn Phí");
                default: return p.ToString();
            }
        }
    }
}
