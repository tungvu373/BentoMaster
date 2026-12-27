using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Dedicated Hint Refill & Smart Unstuck Panel:
    /// - Opened in Gameplay whenever tapping Hint at 0 hints, AND from Menu when tapping the Hint counter pill.
    /// - Offers:
    ///   1) Exchange 50 Coins -> +1 Hint
    ///   2) Exchange 130 Coins -> +3 Hints (Save 20 Coins!)
    ///   3) Watch Rewarded Video -> +1 Hint (strictly capped at 5 times/day, showing live X/5 counter)
    /// - Also supports Smart Unstuck mode when the board is dead-ended.
    /// </summary>
    public sealed class OutOfHintsPopupView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text bodyText;
        [SerializeField] private TMP_Text coinsBalanceText;
        [SerializeField] private TMP_Text hintsBalanceText;
        [SerializeField] private GameObject balanceStripRoot;
        [SerializeField] private Button watchAdButton;
        [SerializeField] private TMP_Text watchAdButtonLabel;
        [SerializeField] private Button buyWithCoinsButton;
        [SerializeField] private TMP_Text buyWithCoinsLabel;
        [SerializeField] private Button buyPack3Button;
        [SerializeField] private TMP_Text buyPack3Label;
        [SerializeField] private Button openShopButton;
        [SerializeField] private Button closeButton;

        public event Action OnWatchAdClicked;
        public event Action OnBuyWithCoinsClicked;
        public event Action OnBuyPack3WithCoinsClicked;
        public event Action OnOpenShopClicked;
        public event Action OnClosed;

        public void Configure(
            TMP_Text title,
            TMP_Text body,
            Button watchAd,
            TMP_Text watchAdLbl,
            Button buyCoins,
            TMP_Text buyCoinsLbl,
            Button openShop,
            Button close,
            Button buyPack3 = null,
            TMP_Text buyPack3Lbl = null)
        {
            titleText = title;
            bodyText = body;
            watchAdButton = watchAd;
            watchAdButtonLabel = watchAdLbl;
            buyWithCoinsButton = buyCoins;
            buyWithCoinsLabel = buyCoinsLbl;
            buyPack3Button = buyPack3;
            buyPack3Label = buyPack3Lbl;
            openShopButton = openShop;
            closeButton = close;
            WireButtons();
        }

        private void Awake() => WireButtons();

        private void WireButtons()
        {
            BindBtn(watchAdButton, () => OnWatchAdClicked?.Invoke());
            BindBtn(buyWithCoinsButton, () => OnBuyWithCoinsClicked?.Invoke());
            BindBtn(buyPack3Button, () => OnBuyPack3WithCoinsClicked?.Invoke());
            BindBtn(openShopButton, () => OnOpenShopClicked?.Invoke());
            BindBtn(closeButton, Hide);
        }

        private static void BindBtn(Button btn, Action handler)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => handler());
            BentoButtonFeedback.Attach(btn);
        }

        /// <summary>Backwards-compatible overload.</summary>
        public void ShowOutOfHints(int currentCoins, int hintCoinCost)
        {
            ShowHintRefill(currentCoins, currentHints: 0, singleCost: hintCoinCost, pack3Cost: 130, dailyAdsUsed: 0, maxDailyAds: 5, showShopShortcut: true);
        }

        public void ShowHintRefill(
            int currentCoins,
            int currentHints,
            int singleCost,
            int pack3Cost,
            int dailyAdsUsed,
            int maxDailyAds,
            bool showShopShortcut = false)
        {
            gameObject.SetActive(true);
            int remainingAds = Mathf.Max(0, maxDailyAds - dailyAdsUsed);
            bool canWatchAd = remainingAds > 0;

            // Icon-first Hint Refill: pure icon + numbers, zero long paragraphs!
            if (balanceStripRoot != null) balanceStripRoot.SetActive(true);
            if (coinsBalanceText != null) coinsBalanceText.text = currentCoins.ToString();
            if (hintsBalanceText != null) hintsBalanceText.text = currentHints.ToString();

            if (titleText != null)
                titleText.gameObject.SetActive(balanceStripRoot == null);
            if (bodyText != null)
                bodyText.gameObject.SetActive(balanceStripRoot == null);

            if (balanceStripRoot == null)
            {
                if (titleText != null) titleText.text = currentHints <= 0 ? "0" : currentHints.ToString();
                if (bodyText != null) bodyText.text = $"{currentCoins}   •   {currentHints}";
            }

            SetButtonRowVisible(buyWithCoinsButton, true);
            if (buyWithCoinsButton != null)
                buyWithCoinsButton.interactable = currentCoins >= singleCost;
            if (buyWithCoinsLabel != null)
            {
                buyWithCoinsLabel.textWrappingMode = TextWrappingModes.NoWrap;
                buyWithCoinsLabel.text = $"{singleCost}  →  +1";
            }

            SetButtonRowVisible(buyPack3Button, true);
            if (buyPack3Button != null)
                buyPack3Button.interactable = currentCoins >= pack3Cost;
            if (buyPack3Label != null)
            {
                buyPack3Label.textWrappingMode = TextWrappingModes.NoWrap;
                buyPack3Label.text = $"{pack3Cost}  →  +3";
            }

            SetButtonRowVisible(watchAdButton, true);
            if (watchAdButton != null)
                watchAdButton.interactable = canWatchAd;
            if (watchAdButtonLabel != null)
            {
                watchAdButtonLabel.textWrappingMode = TextWrappingModes.NoWrap;
                watchAdButtonLabel.text = $"+1   ({dailyAdsUsed}/{maxDailyAds})";
            }

            if (openShopButton != null)
                openShopButton.gameObject.SetActive(showShopShortcut);
        }

        public void ShowSmartUnstuck(int conflictCount)
        {
            gameObject.SetActive(true);
            if (balanceStripRoot != null) balanceStripRoot.SetActive(false);
            if (titleText != null)
            {
                titleText.gameObject.SetActive(true);
                titleText.enableAutoSizing = true;
                titleText.fontSizeMin = 24f;
                titleText.fontSizeMax = 36f;
                titleText.text = $"×{conflictCount}";
            }
            if (bodyText != null) bodyText.gameObject.SetActive(false);
            SetButtonRowVisible(watchAdButton, true);
            if (watchAdButton != null)
                watchAdButton.interactable = true;
            if (watchAdButtonLabel != null)
            {
                watchAdButtonLabel.textWrappingMode = TextWrappingModes.NoWrap;
                watchAdButtonLabel.text = "→  +1";
            }
            SetButtonRowVisible(buyWithCoinsButton, false);
            SetButtonRowVisible(buyPack3Button, false);
            if (openShopButton != null) openShopButton.gameObject.SetActive(false);
        }

        private static void SetButtonRowVisible(Button btn, bool visible)
        {
            if (btn == null) return;
            btn.gameObject.SetActive(visible);
            var parent = btn.transform.parent;
            if (parent != null && parent.childCount == 1)
                parent.gameObject.SetActive(visible);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            OnClosed?.Invoke();
        }
    }
}
