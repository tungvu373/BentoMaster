using System;
using Bento.Runtime.Bootstrap;
using Bento.Runtime.Feedback;
using Bento.Runtime.Monetization;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    public enum MenuTab
    {
        Home = 0,
        Chapters = 1,
        Collection = 2,
        Achievements = 3
    }

    /// <summary>
    /// Composition entry point for Menu.unity:
    /// Hosts 4-tab Bottom Navigation Bar (Home, Chapters + Coming Soon, Collection, Achievements),
    /// Top Wallet HUD (Coins + Hint Refill + Shop + Settings), Outside Daily Gift Box,
    /// Coin Fly VFX Overlay, and Box Unlock Modal.
    /// </summary>
    public sealed class MenuSceneController : MonoBehaviour, ISceneEntryPoint
    {
        private static readonly Color NavActiveBg = new Color(0.99f, 0.84f, 0.46f, 1f);
        private static readonly Color NavIdleBg = new Color(0.97f, 0.92f, 0.82f, 0.92f);

        [Header("Editor Direct-Play Fallback")]
        [SerializeField] private GameBootstrapper fallbackAppRootPrefab;

        [Header("Top HUD & Home CTA")]
        [SerializeField] private TMP_Text coinsText;
        [SerializeField] private RectTransform coinsPillAnchor;
        [SerializeField] private TMP_Text hintsText;
        [SerializeField] private Button hintPillButton;
        [SerializeField] private TMP_Text progressText;
        [SerializeField] private Button playNextButton;
        [SerializeField] private TMP_Text playNextLabel;
        [SerializeField] private Button shopButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private DailyGiftButtonView dailyGiftButton;

        [Header("4-Tab Bottom Navigation")]
        [SerializeField] private GameObject homeTabPanel;
        [SerializeField] private GameObject chaptersTabPanel;
        [SerializeField] private CollectionView collectionView;
        [SerializeField] private AchievementsView achievementsView;
        [SerializeField] private Button navHomeButton;
        [SerializeField] private Button navChaptersButton;
        [SerializeField] private Button navCollectionButton;
        [SerializeField] private Button navAchievementsButton;
        [SerializeField] private GameObject achievementsRedDot;
        [SerializeField] private Sprite navTabActiveSprite;
        [SerializeField] private Sprite navTabIdleSprite;

        [Header("Sub Views & VFX")]
        [SerializeField] private ChapterSelectView chapterSelectView;
        [SerializeField] private ShopPopupView shopPopup;
        [SerializeField] private DailyGiftPopupView dailyGiftPopup;
        [SerializeField] private OutOfHintsPopupView hintRefillPopup;
        [SerializeField] private PauseSettingsView settingsPopup;
        [SerializeField] private CoinFlyVfxOverlay coinFlyVfx;
        [SerializeField] private BoxUnlockPopupView boxUnlockPopup;
        [SerializeField] private MyBentoShowcaseView myBentoShowcase;
        [SerializeField] private GameObject bottomNavBarRoot;

        private AppServices _services;
        private bool _initialized;
        private bool _hintAdBusy;
        private bool _loadingGameplay;
        private MenuTab _activeTab = MenuTab.Home;

        public MenuTab ActiveTab => _activeTab;
        public DailyGiftButtonView DailyGiftButton => dailyGiftButton;
        public DailyGiftPopupView DailyGiftPopup => dailyGiftPopup;
        public OutOfHintsPopupView HintRefillPopup => hintRefillPopup;
        public ShopPopupView ShopPopup => shopPopup;
        public ChapterSelectView ChapterSelectView => chapterSelectView;
        public CollectionView CollectionView => collectionView;
        public AchievementsView AchievementsView => achievementsView;
        public BoxUnlockPopupView BoxUnlockPopup => boxUnlockPopup;
        public MyBentoShowcaseView MyBentoShowcase => myBentoShowcase;

        public void Configure(
            GameBootstrapper appRootPrefab,
            TMP_Text coins,
            TMP_Text hints,
            TMP_Text progress,
            Button playBtn,
            TMP_Text playLbl,
            Button shopBtn,
            Button settingsBtn,
            ChapterSelectView chapterView,
            ShopPopupView shop,
            PauseSettingsView settings,
            DailyGiftButtonView giftBtn = null,
            DailyGiftPopupView giftPop = null,
            Button hintBtn = null,
            OutOfHintsPopupView hintPop = null)
        {
            fallbackAppRootPrefab = appRootPrefab;
            coinsText = coins;
            hintsText = hints;
            progressText = progress;
            playNextButton = playBtn;
            playNextLabel = playLbl;
            shopButton = shopBtn;
            settingsButton = settingsBtn;
            chapterSelectView = chapterView;
            shopPopup = shop;
            settingsPopup = settings;
            if (giftBtn != null) dailyGiftButton = giftBtn;
            if (giftPop != null) dailyGiftPopup = giftPop;
            if (hintBtn != null) hintPillButton = hintBtn;
            if (hintPop != null) hintRefillPopup = hintPop;
        }

        private void Start()
        {
            if (!_initialized)
            {
                var services = GameBootstrapper.EnsureBootstrapped(fallbackAppRootPrefab);
                InitializeScene(services, null);
            }
        }

        private void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;

            // Android Back gesture/key: close topmost modal first, then return to Home tab
            if (PrivacyPolicyModal.IsOpen) { PrivacyPolicyModal.Close(); return; }
            if (boxUnlockPopup != null && boxUnlockPopup.gameObject.activeInHierarchy) { boxUnlockPopup.Hide(); return; }
            if (shopPopup != null && shopPopup.gameObject.activeInHierarchy) { shopPopup.Hide(); return; }
            if (dailyGiftPopup != null && dailyGiftPopup.gameObject.activeInHierarchy) { dailyGiftPopup.Hide(); return; }
            if (hintRefillPopup != null && hintRefillPopup.gameObject.activeInHierarchy) { hintRefillPopup.Hide(); return; }
            if (settingsPopup != null && settingsPopup.gameObject.activeInHierarchy) { settingsPopup.Hide(); return; }
            if (myBentoShowcase != null && myBentoShowcase.IsDecorating) { myBentoShowcase.ConfirmAndExitDecorateMode(celebrate: false); return; }
            if (_activeTab != MenuTab.Home) SelectTab(MenuTab.Home, playSfx: true);
        }

        public void InitializeScene(AppServices services, string payloadLevelId = null)
        {
            if (_initialized || services == null) return;
            _initialized = true;
            _services = services;

            WireButtons();

            _services.Economy.OnWalletChanged += RefreshHeader;
            _services.Economy.OnActiveThemeChanged += HandleThemeChanged;
            _services.Progression.OnProgressionChanged += RefreshAll;
            if (_services.DailyRewards != null)
                _services.DailyRewards.OnDailyRewardsChanged += RefreshDailyGiftBadge;
            if (_services.Achievements != null)
                _services.Achievements.OnAchievementsChanged += RefreshAchievementsBadge;

            shopPopup?.Hide();
            dailyGiftPopup?.Hide();
            hintRefillPopup?.Hide();
            settingsPopup?.Hide();
            boxUnlockPopup?.Hide();

            if (chapterSelectView != null)
                chapterSelectView.Bind(_services.LevelCatalog, _services.Progression, OnLevelSelected, _services.Economy);
            if (collectionView != null)
                collectionView.Bind(_services, OpenShop);
            if (achievementsView != null)
                achievementsView.Bind(_services, coinFlyVfx, GetCoinsAnchor());
            if (myBentoShowcase != null)
            {
                myBentoShowcase.OnDecorateModeChanged += HandleDecorateModeChanged;
                myBentoShowcase.Bind(_services, OpenShop, boxUnlockPopup);
            }

            BentoButtonFeedback.AttachToAllInHierarchy(transform.root);
            RefreshHeader();
            RefreshDailyGiftBadge();
            RefreshAchievementsBadge();
            SelectTab(MenuTab.Home, playSfx: false);
        }

        private RectTransform GetCoinsAnchor()
        {
            if (coinsPillAnchor != null) return coinsPillAnchor;
            if (coinsText != null && coinsText.transform.parent != null)
                return coinsText.transform.parent.GetComponent<RectTransform>();
            return coinsText != null ? coinsText.rectTransform : null;
        }

        private void WireButtons()
        {
            if (playNextButton != null)
            {
                playNextButton.onClick.RemoveAllListeners();
                playNextButton.onClick.AddListener(() =>
                {
                    string nextId = _services.Progression.GetNextRecommendedLevelId();
                    OnLevelSelected(nextId);
                });
                BentoButtonFeedback.Attach(playNextButton);
            }

            if (shopButton != null)
            {
                shopButton.onClick.RemoveAllListeners();
                shopButton.onClick.AddListener(OpenShop);
                BentoButtonFeedback.Attach(shopButton);
            }

            if (settingsButton != null)
            {
                settingsButton.onClick.RemoveAllListeners();
                settingsButton.onClick.AddListener(() =>
                {
                    _services.Audio?.Play(BentoSfx.PopupOpen, pitchJitter: 0.02f);
                    settingsPopup?.Show(_services.SaveData.Settings, showGameplayButtons: false);
                });
                BentoButtonFeedback.Attach(settingsButton);
            }

            if (dailyGiftButton != null)
                dailyGiftButton.OnClicked += OpenDailyGift;

            if (hintPillButton != null)
            {
                hintPillButton.onClick.RemoveAllListeners();
                hintPillButton.onClick.AddListener(OpenHintRefill);
                BentoButtonFeedback.Attach(hintPillButton);
            }

            WireNavButton(navHomeButton, MenuTab.Home);
            WireNavButton(navChaptersButton, MenuTab.Chapters);
            WireNavButton(navCollectionButton, MenuTab.Collection);
            WireNavButton(navAchievementsButton, MenuTab.Achievements);

            if (hintRefillPopup != null)
            {
                hintRefillPopup.OnBuyWithCoinsClicked += () =>
                {
                    if (_services.Economy.TryBuyHintWithCoins())
                    {
                        _services.Audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.02f);
                        RefreshHintRefillPopup();
                    }
                };
                hintRefillPopup.OnBuyPack3WithCoinsClicked += () =>
                {
                    if (_services.Economy.TryBuyHintPack3WithCoins())
                    {
                        _services.Audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.02f);
                        RefreshHintRefillPopup();
                    }
                };
                hintRefillPopup.OnWatchAdClicked += () => HandleMenuHintAdAsync().Forget();
                hintRefillPopup.OnOpenShopClicked += () =>
                {
                    hintRefillPopup.Hide();
                    OpenShop();
                };
            }

            if (settingsPopup != null)
            {
                settingsPopup.OnMusicVolumeChanged += v =>
                {
                    _services.SaveData.Settings.MusicVolume = v;
                    _services.Audio.SetMusicVolume(v);
                };
                settingsPopup.OnSfxVolumeChanged += v =>
                {
                    _services.SaveData.Settings.SfxVolume = v;
                    _services.Audio.SetSfxVolume(v);
                };
                settingsPopup.OnSettingsCommitted += () => _services.Progression.PersistSettings();
                settingsPopup.OnHapticsChanged += on =>
                {
                    _services.SaveData.Settings.HapticsEnabled = on;
                    _services.Haptics.IsEnabled = on;
                    _services.Progression.PersistSettings();
                };
                settingsPopup.OnReducedMotionChanged += on =>
                {
                    _services.SaveData.Settings.ReducedMotion = on;
                    _services.Progression.PersistSettings();
                    RefreshDailyGiftBadge();
                };
                settingsPopup.OnPrivacyOptionsClicked += () => _services.Ads.ShowPrivacyOptionsFormAsync().Forget();
                settingsPopup.OnResumeClicked += () => settingsPopup.Hide();
                settingsPopup.OnDevUnlockToggled += () =>
                {
                    bool next = !_services.SaveData.Settings.DevUnlockAll;
                    _services.Progression.SetDevUnlockAll(next);
                    settingsPopup.UpdateVersionLabel(next);
                };
            }
        }

        private void WireNavButton(Button btn, MenuTab tab)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => SelectTab(tab, playSfx: true));
            BentoButtonFeedback.Attach(btn);
        }

        public void SelectTab(MenuTab tab, bool playSfx = false)
        {
            _activeTab = tab;
            if (homeTabPanel != null) homeTabPanel.SetActive(tab == MenuTab.Home);
            if (chaptersTabPanel != null) chaptersTabPanel.SetActive(tab == MenuTab.Chapters);
            if (collectionView != null) collectionView.gameObject.SetActive(tab == MenuTab.Collection);
            if (achievementsView != null) achievementsView.gameObject.SetActive(tab == MenuTab.Achievements);

            StyleNavButton(navHomeButton, tab == MenuTab.Home, navTabActiveSprite, navTabIdleSprite);
            StyleNavButton(navChaptersButton, tab == MenuTab.Chapters, navTabActiveSprite, navTabIdleSprite);
            StyleNavButton(navCollectionButton, tab == MenuTab.Collection, navTabActiveSprite, navTabIdleSprite);
            StyleNavButton(navAchievementsButton, tab == MenuTab.Achievements, navTabActiveSprite, navTabIdleSprite);

            if (tab == MenuTab.Chapters) chapterSelectView?.Refresh();
            else if (tab == MenuTab.Collection) collectionView?.Refresh();
            else if (tab == MenuTab.Achievements) achievementsView?.Refresh();
            else if (tab == MenuTab.Home)
            {
                RefreshDailyGiftBadge();
                myBentoShowcase?.RefreshFromExternalChange();
            }

            if (playSfx) _services?.Audio?.Play(BentoSfx.UiClick, pitchJitter: 0.05f);
        }

        private static void StyleNavButton(Button btn, bool active, Sprite activeSp, Sprite idleSp)
        {
            if (btn == null) return;
            var face = btn.transform.Find("Face")?.GetComponent<UnityEngine.UI.Image>();
            if (face != null)
            {
                Sprite sp = active ? activeSp : idleSp;
                if (sp != null)
                {
                    face.sprite = sp;
                    face.type = UnityEngine.UI.Image.Type.Sliced;
                    face.pixelsPerUnitMultiplier = 1.8f;
                    face.color = Color.white;
                }
                else
                {
                    face.color = active ? NavActiveBg : NavIdleBg;
                }
            }

            var icon = btn.transform.Find("Face/Icon")?.GetComponent<UnityEngine.UI.Image>()
                       ?? btn.transform.Find("Icon")?.GetComponent<UnityEngine.UI.Image>();
            if (icon != null)
            {
                icon.color = Color.white;
                icon.transform.localScale = active ? Vector3.one * 1.07f : Vector3.one;
            }
            var lbl = btn.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                lbl.color = BentoUiTokens.TextPrimary;
                lbl.fontStyle = FontStyles.Bold;
            }
            var ind = btn.transform.Find("ActiveIndicator");
            if (ind != null) ind.gameObject.SetActive(false);
        }

        public void OpenShop()
        {
            _services?.Audio?.Play(BentoSfx.PopupOpen, pitchJitter: 0.02f);
            shopPopup?.Open(
                _services.Economy,
                _services.Ads,
                _services.Iap,
                _services.AdPolicy,
                _services.ShopCatalog,
                _services.ChapterThemes,
                _services.Audio,
                _services.Haptics,
                boxUnlockPopup,
                coinFlyVfx,
                GetCoinsAnchor(),
                _services.SaveData.Settings.ReducedMotion);
        }

        public void OpenDailyGift()
        {
            _services?.Audio?.Play(BentoSfx.PopupOpen, pitchJitter: 0.02f);
            dailyGiftPopup?.Open(
                _services.DailyRewards,
                _services.Ads,
                _services.AdPolicy,
                _services.Audio,
                coinFlyVfx,
                GetCoinsAnchor(),
                _services.SaveData.Settings.ReducedMotion);
        }

        public void OpenHintRefill()
        {
            _services?.Audio?.Play(BentoSfx.PopupOpen, pitchJitter: 0.02f);
            RefreshHintRefillPopup();
        }

        private void RefreshHintRefillPopup()
        {
            if (hintRefillPopup == null || _services == null) return;
            var now = DateTime.Now;
            hintRefillPopup.ShowHintRefill(
                _services.Economy.Coins,
                _services.Economy.HintBalance,
                _services.Economy.HintCoinCost,
                _services.Economy.HintPack3CoinCost,
                _services.Economy.GetDailyHintAdsUsed(now),
                _services.Economy.MaxDailyHintAds,
                showShopShortcut: false);
        }

        private async UniTaskVoid HandleMenuHintAdAsync()
        {
            if (_hintAdBusy || _services == null) return;
            var now = DateTime.Now;
            if (!_services.Economy.CanWatchHintAd(now))
            {
                RefreshHintRefillPopup();
                return;
            }

            _hintAdBusy = true;
            AdResult res;
            try
            {
                res = await _services.Ads.ShowRewardedAsync(RewardedAdPlacement.ExtraHint);
            }
            finally
            {
                _hintAdBusy = false;
            }

            if (this == null) return;
            if (res.IsRewardEarned)
            {
                _services.AdPolicy.RecordRewardedAdWatched(Time.realtimeSinceStartupAsDouble);
                _services.Economy.TryClaimHintAdReward(DateTime.Now, grantHints: 1);
                _services.Audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.03f);
            }
            RefreshHintRefillPopup();
        }

        private void HandleThemeChanged(string _)
        {
            chapterSelectView?.Refresh();
            collectionView?.Refresh();
            myBentoShowcase?.RefreshFromExternalChange();
            RefreshAchievementsBadge();
            RefreshHeader();
        }

        private void HandleDecorateModeChanged(bool decorating)
        {
            if (progressText != null) progressText.gameObject.SetActive(!decorating);
            if (playNextButton != null) playNextButton.gameObject.SetActive(!decorating);
            if (dailyGiftButton != null) dailyGiftButton.gameObject.SetActive(!decorating);
            if (bottomNavBarRoot != null) bottomNavBarRoot.SetActive(!decorating);
        }

        private void RefreshAll()
        {
            RefreshHeader();
            RefreshDailyGiftBadge();
            RefreshAchievementsBadge();
            chapterSelectView?.Refresh();
            collectionView?.Refresh();
            achievementsView?.Refresh();
            myBentoShowcase?.RefreshFromExternalChange();
        }

        private void RefreshHeader()
        {
            if (_services == null) return;
            if (coinsText != null)
                coinsText.text = _services.Economy.Coins.ToString();
            if (hintsText != null)
                hintsText.text = $"{_services.Economy.HintBalance} +";
            if (progressText != null)
                progressText.text = $"{_services.Progression.CompletedCount}/{_services.LevelCatalog.TotalCount} Cleared  •  {_services.Progression.TotalEarnedStars}/{_services.Progression.MaxPossibleStars} Stars";

            if (playNextLabel != null)
            {
                string nextId = _services.Progression.GetNextRecommendedLevelId();
                string title = _services.LevelCatalog.TryGetLevel(nextId, out var info)
                    ? BentoLoc.GlobalLevelLabel(info.GlobalIndex)
                    : "Level 1";
                playNextLabel.text = _services.Progression.CompletedCount == 0
                    ? $"Play  •  {title}"
                    : $"Continue  •  {title}";
            }

            if (shopButton != null)
            {
                var shopLbl = shopButton.GetComponentInChildren<TMP_Text>(true);
                if (shopLbl != null) shopLbl.gameObject.SetActive(false);
            }
            if (dailyGiftButton != null)
            {
                var giftLbl = dailyGiftButton.GetComponentInChildren<TMP_Text>(true);
                if (giftLbl != null) giftLbl.text = "Daily Gift";
            }
        }

        private void RefreshDailyGiftBadge()
        {
            if (_services == null || dailyGiftButton == null || _services.DailyRewards == null) return;
            int count = _services.DailyRewards.GetClaimableCount(DateTime.Now);
            bool reducedMotion = _services.SaveData != null && _services.SaveData.Settings != null && _services.SaveData.Settings.ReducedMotion;
            dailyGiftButton.SetNotificationState(count, reducedMotion);
        }

        private void RefreshAchievementsBadge()
        {
            if (achievementsRedDot == null || _services?.Achievements == null) return;
            achievementsRedDot.SetActive(_services.Achievements.GetClaimableCount() > 0);
        }

        private void OnLevelSelected(string levelId)
        {
            if (_services == null || _loadingGameplay) return;
            _loadingGameplay = true;
            _services.Audio?.Play(BentoSfx.Pickup);
            _services.Navigator.LoadGameplayAsync(_services, levelId).Forget();
        }

        private void OnDestroy()
        {
            if (dailyGiftButton != null)
                dailyGiftButton.OnClicked -= OpenDailyGift;
            if (myBentoShowcase != null)
                myBentoShowcase.OnDecorateModeChanged -= HandleDecorateModeChanged;
            if (_services != null)
            {
                _services.Economy.OnWalletChanged -= RefreshHeader;
                _services.Economy.OnActiveThemeChanged -= HandleThemeChanged;
                _services.Progression.OnProgressionChanged -= RefreshAll;
                if (_services.DailyRewards != null)
                    _services.DailyRewards.OnDailyRewardsChanged -= RefreshDailyGiftBadge;
                if (_services.Achievements != null)
                    _services.Achievements.OnAchievementsChanged -= RefreshAchievementsBadge;
            }
        }
    }
}
