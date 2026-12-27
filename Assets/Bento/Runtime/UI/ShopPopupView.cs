using System;
using Bento.Runtime.Feedback;
using Bento.Runtime.Monetization;
using Bento.Runtime.Rendering;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Focused, appetizing Bento Shop Popup:
    /// 1) 6 Crafted Bento Box Collections — each displaying a large visual preview thumbnail (ShopPreviewSprite),
    ///    material subtitle, full 7-layer theme swap on equip, 3-Level Free Trial via Rewarded Ad,
    ///    plus an "Auto Chapter Theme" toggle.
    /// 2) 4 CH Play-compliant IAP Bundles + Restore Purchases.
    /// (Daily Gift is now pinned outside on Menu; Coin->Hint exchange lives inside the Hint Refill panel!)
    /// </summary>
    public sealed class ShopPopupView : MonoBehaviour
    {
        private static readonly Color TextDarkBrown = new Color(0.24f, 0.14f, 0.07f, 1f);
        private static readonly Color TextSecondary = new Color(0.45f, 0.30f, 0.18f, 1f);
        private static readonly Color SectionHeaderColor = new Color(0.55f, 0.27f, 0.10f, 1f);
        private static readonly Color CardBorderColor = new Color(0.76f, 0.62f, 0.45f, 1f);
        private static readonly Color CardEquippedBorder = new Color(0.42f, 0.66f, 0.26f, 1f);
        private static readonly Color CardFillColor = new Color(0.98f, 0.94f, 0.86f, 1f);
        private static readonly Color PreviewFrameBg = new Color(1f, 0.98f, 0.94f, 1f);

        [SerializeField] private TMP_Text walletSummaryText;
        [SerializeField] private TMP_Text statusToastText;
        [SerializeField] private RectTransform contentContainer;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button restoreButton;
        [SerializeField] private Sprite cardBgSprite;
        [SerializeField] private Sprite primaryBtnSprite;
        [SerializeField] private Sprite secondaryBtnSprite;
        [SerializeField] private TMP_FontAsset uiFont;
        [SerializeField] private TMP_FontAsset bodyFont;

        private EconomyService _economy;
        private IAdsService _ads;
        private IIapService _iap;
        private AdPolicyController _adPolicy;
        private ShopCatalogConfig _shopCatalog;
        private ChapterThemeConfig _themeConfig;
        private AudioService _audio;
        private HapticService _haptics;
        private BoxUnlockPopupView _unlockPopup;
        private CoinFlyVfxOverlay _coinFlyVfx;
        private RectTransform _coinTargetAnchor;
        private bool _reducedMotion;
        private bool _busy;

        public event Action OnClosed;

        public void Configure(
            TMP_Text walletSummary,
            TMP_Text toast,
            RectTransform container,
            Button closeBtn,
            Button restoreBtn,
            Sprite cardBg,
            Sprite primaryBtn,
            Sprite secondaryBtn,
            TMP_FontAsset font = null,
            TMP_FontAsset bodyFnt = null)
        {
            walletSummaryText = walletSummary;
            statusToastText = toast;
            contentContainer = container;
            closeButton = closeBtn;
            restoreButton = restoreBtn;
            cardBgSprite = cardBg;
            primaryBtnSprite = primaryBtn;
            secondaryBtnSprite = secondaryBtn;
            uiFont = font;
            bodyFont = bodyFnt != null ? bodyFnt : font;
            WireStaticButtons();
        }

        private void Awake() => WireStaticButtons();

        private void WireStaticButtons()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Hide);
                BentoButtonFeedback.Attach(closeButton);
            }
            if (restoreButton != null)
            {
                restoreButton.onClick.RemoveAllListeners();
                restoreButton.onClick.AddListener(() => HandleRestoreClicked().Forget());
                BentoButtonFeedback.Attach(restoreButton);
            }
        }

        public void Open(
            EconomyService economy,
            IAdsService ads,
            IIapService iap,
            AdPolicyController adPolicy,
            ShopCatalogConfig shopCatalog,
            ChapterThemeConfig themeConfig,
            AudioService audio = null,
            HapticService haptics = null,
            BoxUnlockPopupView unlockPopup = null,
            CoinFlyVfxOverlay coinFlyVfx = null,
            RectTransform coinTargetAnchor = null,
            bool reducedMotion = false)
        {
            _economy = economy;
            _ads = ads;
            _iap = iap;
            _adPolicy = adPolicy;
            _shopCatalog = shopCatalog;
            _themeConfig = themeConfig;
            _audio = audio;
            _haptics = haptics;
            _unlockPopup = unlockPopup;
            _coinFlyVfx = coinFlyVfx;
            _coinTargetAnchor = coinTargetAnchor;
            _reducedMotion = reducedMotion;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            SetToast("");
            RebuildShopItems();

            var sr = contentContainer != null ? contentContainer.GetComponentInParent<ScrollRect>() : null;
            if (sr != null)
            {
                Canvas.ForceUpdateCanvases();
                sr.verticalNormalizedPosition = 1f;
            }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            OnClosed?.Invoke();
        }

        public void RebuildShopItems()
        {
            if (_economy == null || contentContainer == null) return;

            var shopTitle = transform.Find("ModalPortraitFrame/ShopCard/Inner/HeaderBar/HeaderTitle")?.GetComponent<TMP_Text>();
            if (shopTitle != null) shopTitle.text = BentoLoc.T("BENTO SHOP", "CỬA HÀNG BENTO");
            if (restoreButton != null)
            {
                var rLbl = restoreButton.GetComponentInChildren<TMP_Text>(true);
                if (rLbl != null) rLbl.text = BentoLoc.T("Restore Purchases", "Khôi phục gói đã mua");
            }

            if (walletSummaryText != null)
                walletSummaryText.text = BentoLoc.T(
                    $"Coins: {_economy.Coins}   •   Hints: {_economy.HintBalance}" + (_economy.HasRemovedAds ? "   •   No Ads VIP" : ""),
                    $"Xu: {_economy.Coins}   •   Gợi ý: {_economy.HintBalance}" + (_economy.HasRemovedAds ? "   •   VIP Không QC" : ""));

            for (int i = contentContainer.childCount - 1; i >= 0; i--)
                Destroy(contentContainer.GetChild(i).gameObject);

            // Section 1: 6 Bento Wooden/Ceramic/Lacquer Box Collections with Visual Previews!
            AddSectionHeader(BentoLoc.T("BENTO BOXES (FULL THEME)", "BỘ KHAY BENTO (TRỌN BỘ)"));
            BuildAutoChapterModeCard();

            if (_themeConfig != null)
            {
                for (int i = 0; i < _themeConfig.Themes.Count; i++)
                    BuildThemeCard(_themeConfig.Themes[i]);
            }

            // Section 2: IAP Bundles
            AddSectionHeader(BentoLoc.T("BUNDLES & NO ADS", "GÓI ƯU ĐÃI & KHÔNG QC"));
            if (_shopCatalog != null)
            {
                for (int i = 0; i < _shopCatalog.IapItems.Count; i++)
                    BuildIapCard(_shopCatalog.IapItems[i]);
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(contentContainer);
        }

        private void BuildAutoChapterModeCard()
        {
            bool isAuto = _economy.IsAutoChapterTheme;
            AddActionRow(
                BentoLoc.T("Auto Chapter Box", "Khay Theo Chương"),
                isAuto
                    ? BentoLoc.T("Active — switches Bento box per chapter", "Đang bật — mỗi chương tự đổi hộp riêng")
                    : BentoLoc.T("Tap to match each chapter's signature box", "Chạm để tự đổi hộp theo từng chương"),
                isAuto ? BentoLoc.T("Active", "Đang bật") : BentoLoc.T("Use Auto", "Bật tự động"),
                !isAuto,
                secondaryBtnSprite,
                () =>
                {
                    _economy.SetAutoChapterTheme();
                    SetToast(BentoLoc.T("Auto Chapter Box mode enabled!", "Đã bật chế độ tự động đổi khay theo từng chương!"));
                    RebuildShopItems();
                },
                borderColorOverride: isAuto ? CardEquippedBorder : (Color?)null,
                isPrimaryBtn: false);
        }

        private void BuildThemeCard(BoxThemeEntry theme)
        {
            if (theme == null) return;
            bool owned = _economy.IsThemeOwned(theme.ThemeId);
            bool explicitlyEquipped = !string.IsNullOrEmpty(_economy.EquippedThemeId)
                                      && string.Equals(_economy.EquippedThemeId, theme.ThemeId, StringComparison.OrdinalIgnoreCase);
            bool isTrialing = string.Equals(_economy.ActiveTrialThemeId, theme.ThemeId, StringComparison.OrdinalIgnoreCase);
            bool activeNow = explicitlyEquipped || isTrialing;

            float cardHeight = owned ? 168f : 196f;
            var cardFace = CreateCardContainer(cardHeight, activeNow ? CardEquippedBorder : CardBorderColor);

            // Left: Large crisp Bento Box illustration centered cleanly inside card
            Sprite thumb = theme.ShopPreviewSprite != null
                ? theme.ShopPreviewSprite
                : (theme.BoxLidSprite != null ? theme.BoxLidSprite : theme.FrameSprite9Slice);
            if (thumb != null)
            {
                var iconGo = new GameObject("PreviewSprite", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                iconGo.transform.SetParent(cardFace.transform, false);
                var irt = iconGo.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0.03f, 0.10f);
                irt.anchorMax = new Vector2(0.24f, 0.90f);
                irt.offsetMin = Vector2.zero; irt.offsetMax = Vector2.zero;
                var iimg = iconGo.GetComponent<UnityEngine.UI.Image>();
                iimg.sprite = thumb;
                iimg.preserveAspect = true;
                iimg.raycastTarget = false;
            }

            // Middle: Title + Material Subtitle + Status
            string themeName = BentoLoc.ThemeName(theme.ThemeId, theme.DisplayName);
            string subtitle = BentoLoc.ThemeSubtitle(theme.ThemeId,
                !string.IsNullOrEmpty(theme.MaterialSubtitle)
                    ? theme.MaterialSubtitle
                    : BentoLoc.T("Full swap: box frame, dividers, tray, tablecloth & lid", "Đổi trọn bộ khay, vách ngăn, khay đáy, khăn bàn & nắp hộp"));
            string desc = owned
                ? (explicitlyEquipped
                    ? BentoLoc.T($"Equipped • {subtitle}", $"Đang dùng • {subtitle}")
                    : BentoLoc.T($"Owned • {subtitle}", $"Đã sở hữu • {subtitle}"))
                : (isTrialing
                    ? BentoLoc.T($"Trial ({_economy.TrialRemainingLevels} left) • {subtitle}", $"Dùng thử (còn {_economy.TrialRemainingLevels} màn) • {subtitle}")
                    : subtitle);

            AddTextBlock(
                cardFace.transform,
                themeName + (isTrialing ? BentoLoc.T($" (Trial: {_economy.TrialRemainingLevels})", $" (Thử: {_economy.TrialRemainingLevels})") : ""),
                desc,
                leftAnchor: 0.26f,
                rightAnchor: 0.64f);

            // Right: Action button(s)
            if (owned)
            {
                AddActionButton(
                    cardFace.transform,
                    explicitlyEquipped ? BentoLoc.T("Equipped", "Đang dùng") : BentoLoc.T("Equip", "Trang bị"),
                    new Vector2(0.66f, 0.22f),
                    new Vector2(0.98f, 0.78f),
                    !explicitlyEquipped,
                    explicitlyEquipped ? secondaryBtnSprite : primaryBtnSprite,
                    ppuMult: 2.0f,
                    () =>
                    {
                        _economy.EquipTheme(theme.ThemeId);
                        SetToast(BentoLoc.T($"Equipped {themeName} full set!", $"Đã trang bị trọn bộ {themeName}!"));
                        RebuildShopItems();
                    },
                    isPrimary: !explicitlyEquipped);
            }
            else
            {
                AddActionButton(
                    cardFace.transform,
                    BentoLoc.T($"Buy {theme.CoinPrice}", $"Mua {theme.CoinPrice} Xu"),
                    new Vector2(0.66f, 0.53f),
                    new Vector2(0.98f, 0.91f),
                    _economy.Coins >= theme.CoinPrice,
                    primaryBtnSprite,
                    ppuMult: 2.1f,
                    () =>
                    {
                        if (_economy.TryBuyThemeWithCoins(theme.ThemeId, theme.CoinPrice))
                        {
                            _audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0f);
                            SetToast($"Unlocked & equipped {themeName}!");
                            RebuildShopItems();
                            _unlockPopup?.Show(theme, _audio, _haptics, _reducedMotion);
                        }
                    });

                AddActionButton(
                    cardFace.transform,
                    isTrialing
                        ? BentoLoc.T($"Trial ({_economy.TrialRemainingLevels})", $"Đang thử ({_economy.TrialRemainingLevels})")
                        : BentoLoc.T("Ad Try 3 Lvls", "QC Thử 3 màn"),
                    new Vector2(0.66f, 0.09f),
                    new Vector2(0.98f, 0.47f),
                    !_busy,
                    secondaryBtnSprite,
                    ppuMult: 2.4f,
                    () => HandleThemeTrialClicked(theme).Forget(),
                    isPrimary: false);
            }
        }

        private void BuildIapCard(ShopIapItemConfig item)
        {
            bool alreadyOwned = (item.ProductId == ShopSkuIds.RemoveAds && _economy.HasRemovedAds)
                                || (item.IsStarterBundle && _economy.StarterBundlePurchased);
            string price = _iap != null
                ? _iap.GetLocalizedPrice(item.ProductId, BentoLoc.IapFallbackPrice(item.ProductId, item.FallbackPriceLabel))
                : BentoLoc.IapFallbackPrice(item.ProductId, item.FallbackPriceLabel);
            string baseTitle = BentoLoc.IapTitle(item.ProductId, item.DisplayTitle);
            string badge = BentoLoc.IapBadge(item.ProductId, item.HighlightBadge);
            string title = string.IsNullOrEmpty(badge) ? baseTitle : $"{baseTitle} ({badge})";
            string desc = BentoLoc.IapDesc(item.ProductId, item.Description);

            AddActionRow(
                title,
                desc,
                alreadyOwned ? BentoLoc.T("Owned", "Đã sở hữu") : price,
                !alreadyOwned && !_busy,
                primaryBtnSprite,
                () => HandleIapPurchaseClicked(item).Forget());
        }

        private async UniTaskVoid HandleThemeTrialClicked(BoxThemeEntry theme)
        {
            if (_busy || _ads == null || _economy == null) return;
            _busy = true;
            AdResult res;
            try
            {
                res = await _ads.ShowRewardedAsync(RewardedAdPlacement.ThemeTrial3Levels);
            }
            finally
            {
                _busy = false;
            }

            if (this == null) return;
            string themeName = BentoLoc.ThemeName(theme.ThemeId, theme.DisplayName);
            if (res.IsRewardEarned)
            {
                _adPolicy?.RecordRewardedAdWatched(Time.realtimeSinceStartupAsDouble);
                int levels = _shopCatalog != null ? _shopCatalog.ThemeTrialLevelsCount : 3;
                _economy.ActivateThemeTrial(theme.ThemeId, levels);
                SetToast(BentoLoc.T($"Trying {themeName} for {levels} levels!", $"Đang dùng thử trọn bộ {themeName} trong {levels} màn!"));
            }
            else
            {
                SetToast(BentoLoc.T("Trial ad was not completed.", "Chưa hoàn thành xem quảng cáo dùng thử."));
            }
            RebuildShopItems();
        }

        private async UniTaskVoid HandleIapPurchaseClicked(ShopIapItemConfig item)
        {
            if (_busy || _iap == null) return;
            _busy = true;
            string itemTitle = BentoLoc.IapTitle(item.ProductId, item.DisplayTitle);
            SetToast(BentoLoc.T($"Connecting purchase for {itemTitle}...", $"Đang kết nối giao dịch {itemTitle}..."));
            IapPurchaseResult res;
            try
            {
                res = await _iap.PurchaseAsync(item.ProductId);
            }
            finally
            {
                _busy = false;
            }

            if (this == null) return;
            SetToast(res.Success ? $"Success! Received {itemTitle}." : res.Message);
            if (res.Success)
            {
                _audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0f);
                if (item.GrantCoins > 0)
                    _coinFlyVfx?.PlayBurst(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), _coinTargetAnchor, item.GrantCoins, _audio, _reducedMotion);
            }
            RebuildShopItems();
        }

        private async UniTaskVoid HandleRestoreClicked()
        {
            if (_busy || _iap == null) return;
            _busy = true;
            SetToast(BentoLoc.T("Restoring previous purchases...", "Đang khôi phục các gói đã mua..."));
            bool ok;
            try
            {
                ok = await _iap.RestorePurchasesAsync();
            }
            finally
            {
                _busy = false;
            }

            if (this == null) return;
            SetToast(ok
                ? BentoLoc.T("Purchases synced successfully!", "Đã đồng bộ lại các gói đã mua!")
                : BentoLoc.T("Could not restore right now.", "Không thể khôi phục lúc này."));
            RebuildShopItems();
        }

        private void SetToast(string msg)
        {
            if (statusToastText != null) statusToastText.text = msg ?? "";
        }

        private void AddSectionHeader(string text)
        {
            var go = new GameObject("Header", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(contentContainer, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 46f;
            le.minHeight = 46f;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (uiFont != null) tmp.font = uiFont;
            tmp.text = text;
            tmp.fontSize = 22f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = SectionHeaderColor;
            tmp.alignment = TextAlignmentOptions.BottomLeft;
            tmp.raycastTarget = false;
        }

        private void AddActionRow(string title, string desc, string btnLabel, bool interactable, Sprite btnSprite, Action onClick, Color? borderColorOverride = null, bool isPrimaryBtn = true)
        {
            var cardFace = CreateCardContainer(136f, borderColorOverride ?? CardBorderColor);
            AddTextBlock(cardFace.transform, title, desc, leftAnchor: 0.03f, rightAnchor: 0.62f);
            AddActionButton(cardFace.transform, btnLabel, new Vector2(0.65f, 0.20f), new Vector2(0.98f, 0.80f), interactable, btnSprite, ppuMult: 1.9f, onClick, isPrimary: isPrimaryBtn);
        }

        private GameObject CreateCardContainer(float height, Color borderColor)
        {
            if (cardBgSprite != null)
            {
                bool isEquipped = borderColor == CardEquippedBorder;
                var card = new GameObject("ShopCard", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement));
                card.transform.SetParent(contentContainer, false);
                var cle = card.GetComponent<LayoutElement>();
                cle.preferredHeight = height;
                cle.minHeight = height;
                var cImg = card.GetComponent<UnityEngine.UI.Image>();
                cImg.sprite = cardBgSprite;
                cImg.type = UnityEngine.UI.Image.Type.Sliced;
                cImg.pixelsPerUnitMultiplier = 2.0f;
                cImg.color = isEquipped ? new Color(0.90f, 0.97f, 0.86f, 1f) : Color.white;
                cImg.raycastTarget = false;
                return card;
            }

            var outer = new GameObject("ShopCard", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement));
            outer.transform.SetParent(contentContainer, false);
            var le = outer.GetComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            var borderImg = outer.GetComponent<UnityEngine.UI.Image>();
            borderImg.color = borderColor;
            borderImg.raycastTarget = false;

            var inner = new GameObject("Face", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            inner.transform.SetParent(outer.transform, false);
            var irt = inner.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(4f, 4f);
            irt.offsetMax = new Vector2(-4f, -4f);
            var fillImg = inner.GetComponent<UnityEngine.UI.Image>();
            fillImg.color = CardFillColor;
            fillImg.raycastTarget = false;
            return inner;
        }

        private void AddTextBlock(Transform parent, string title, string desc, float leftAnchor, float rightAnchor)
        {
            var tGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            tGo.transform.SetParent(parent, false);
            var trt = tGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(leftAnchor, 0.54f);
            trt.anchorMax = new Vector2(rightAnchor, 0.94f);
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            var tTmp = tGo.GetComponent<TextMeshProUGUI>();
            if (uiFont != null) tTmp.font = uiFont;
            tTmp.text = title;
            tTmp.fontSize = 23f;
            tTmp.enableAutoSizing = true;
            tTmp.fontSizeMin = 16f;
            tTmp.fontSizeMax = 24f;
            tTmp.fontStyle = FontStyles.Bold;
            tTmp.color = TextDarkBrown;
            tTmp.alignment = TextAlignmentOptions.MidlineLeft;
            tTmp.overflowMode = TextOverflowModes.Truncate;
            tTmp.raycastTarget = false;

            var dGo = new GameObject("Desc", typeof(RectTransform), typeof(TextMeshProUGUI));
            dGo.transform.SetParent(parent, false);
            var drt = dGo.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(leftAnchor, 0.06f);
            drt.anchorMax = new Vector2(rightAnchor, 0.54f);
            drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
            var dTmp = dGo.GetComponent<TextMeshProUGUI>();
            if (bodyFont != null) dTmp.font = bodyFont;
            else if (uiFont != null) dTmp.font = uiFont;
            dTmp.text = desc;
            dTmp.fontSize = 18f;
            dTmp.enableAutoSizing = true;
            dTmp.fontSizeMin = 13f;
            dTmp.fontSizeMax = 18f;
            dTmp.color = TextSecondary;
            dTmp.alignment = TextAlignmentOptions.TopLeft;
            dTmp.overflowMode = TextOverflowModes.Truncate;
            dTmp.raycastTarget = false;
        }

        private void AddActionButton(Transform parent, string label, Vector2 minAnchor, Vector2 maxAnchor, bool interactable, Sprite sprite, float ppuMult, Action onClick, bool isPrimary = true)
        {
            var go = new GameObject("ActionBtn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = minAnchor;
            rt.anchorMax = maxAnchor;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = sprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.pixelsPerUnitMultiplier = ppuMult;
            img.color = interactable ? Color.white : new Color(0.76f, 0.72f, 0.67f, 0.90f);

            var btn = go.GetComponent<Button>();
            btn.interactable = interactable;
            BentoButtonFeedback.Attach(btn);
            btn.onClick.AddListener(() => onClick?.Invoke());

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(go.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(14f, 9f); lrt.offsetMax = new Vector2(-14f, -5f);
            var tmp = lblGo.GetComponent<TextMeshProUGUI>();
            if (uiFont != null) tmp.font = uiFont;
            tmp.text = label;
            tmp.fontSize = 20f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 14f;
            tmp.fontSizeMax = 21f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = TextDarkBrown;
            tmp.raycastTarget = false;
        }
    }
}
