using System.IO;
using Bento.Persistence;
using Bento.Runtime.Feedback;
using Bento.Runtime.Monetization;
using Bento.Runtime.MyBento;
using Bento.Runtime.Progression;
using Bento.Runtime.Rendering;
using Bento.Runtime.UI;
using Bento.Solver;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bento.Runtime.Bootstrap
{
    /// <summary>
    /// App-lifetime Composition Root #1. Lives once across scenes via DontDestroyOnLoad.
    /// Creates AppServices cleanly, initializes Save, Catalog, Economy, Ads, and IAP,
    /// then navigates from Boot -> Menu (or initializes current scene directly during Editor Direct-Play!).
    /// </summary>
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [Header("Core Config Assets")]
        [SerializeField] private LevelCatalogConfig levelCatalogConfig;
        [SerializeField] private FoodSkinCatalogConfig foodSkinCatalogConfig;
        [SerializeField] private ChapterThemeConfig chapterThemeConfig;
        [SerializeField] private AudioLibraryConfig audioLibraryConfig;
        [SerializeField] private ShopCatalogConfig shopCatalogConfig;
        [SerializeField] private AdUnitConfig adUnitConfig;
        [SerializeField] private BentoDecorCatalogConfig bentoDecorCatalogConfig;

        [Header("Split Loading Curtain Art")]
        [SerializeField] private Sprite loadingBgSprite;
        [SerializeField] private Sprite loadingEmblemSprite;
        [SerializeField] private Sprite loadingRiderSprite;
        [SerializeField] private TMP_FontAsset loadingFont;

        [Header("Boot Options")]
        [SerializeField] private bool autoNavigateFromBoot = true;

        private static GameBootstrapper _activeInstance;
        public AppServices Services { get; private set; }
        public bool IsBooted { get; private set; }

        public static GameBootstrapper ActiveInstance => _activeInstance;

        public void ConfigureAssets(
            LevelCatalogConfig levels,
            FoodSkinCatalogConfig skins,
            ChapterThemeConfig themes,
            AudioLibraryConfig audio,
            ShopCatalogConfig shop,
            AdUnitConfig ads)
        {
            levelCatalogConfig = levels;
            foodSkinCatalogConfig = skins;
            chapterThemeConfig = themes;
            audioLibraryConfig = audio;
            shopCatalogConfig = shop;
            adUnitConfig = ads;
        }

        public void ConfigureLoadingVisuals(Sprite bg, Sprite emblem, TMP_FontAsset font, Sprite rider = null)
        {
            loadingBgSprite = bg;
            loadingEmblemSprite = emblem;
            loadingFont = font;
            if (rider != null) loadingRiderSprite = rider;
        }

        private void Awake()
        {
            if (_activeInstance != null && _activeInstance != this)
            {
                Destroy(gameObject);
                return;
            }

            _activeInstance = this;
            DontDestroyOnLoad(gameObject);
#if UNITY_ANDROID || UNITY_IOS
            QualitySettings.vSyncCount = 0; // Keep 90/120Hz phones locked to cool 60 FPS
#endif
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;

            BuildServices();
        }

        private void Start()
        {
            BootAsync().Forget();
        }

        public void BuildServices(string overrideSavePath = null, bool forceMockServices = false)
        {
            if (Services != null) return;

            string savePath = string.IsNullOrEmpty(overrideSavePath)
                ? Path.Combine(Application.persistentDataPath, "bento_master_save.json")
                : overrideSavePath;

            var repo = new AtomicJsonSaveRepository(savePath, SaveMigrationPipeline.CreateDefault(), requireEncrypted: !Application.isEditor)
            {
                OnSaveFailed = err => Debug.LogError($"[GameBootstrapper] Save failed: {err}")
            };
            var loadResult = repo.Load();
            var saveData = loadResult.Data;
            BentoLoc.SetLanguage(saveData.Settings != null ? saveData.Settings.LanguageCode : BentoLoc.English);
            Debug.Log($"[GameBootstrapper] Save loaded ({loadResult.Source}, lang={BentoLoc.CurrentLanguage}): {loadResult.DiagnosticMessage}");

            var catalog = new LevelCatalog(levelCatalogConfig);
            var progression = new ProgressionService(saveData, catalog, repo);
            var economy = new EconomyService(saveData, repo, shopCatalogConfig, chapterThemeConfig);
            var achievements = new AchievementService(saveData, repo, progression, economy);
            var dailyRewards = new DailyRewardsService(saveData, repo, economy);
            var myBento = new MyBentoService(saveData, repo, bentoDecorCatalogConfig, progression, economy, chapterThemeConfig);

            var playtimeTracker = GetComponent<PlaytimeTracker>();
            if (playtimeTracker == null) playtimeTracker = gameObject.AddComponent<PlaytimeTracker>();
            playtimeTracker.Initialize(dailyRewards);

            var adPolicy = adUnitConfig != null
                ? new AdPolicyController(adUnitConfig.MinWinsBeforeInterstitial, adUnitConfig.LevelsPerInterstitial, adUnitConfig.InterstitialCooldownSeconds)
                : new AdPolicyController();
            adPolicy.BindPersistence(saveData, repo, Time.realtimeSinceStartupAsDouble);

            var audioService = GetComponent<AudioService>();
            if (audioService == null) audioService = gameObject.AddComponent<AudioService>();
            audioService.Initialize(audioLibraryConfig, saveData.Settings.SfxVolume, saveData.Settings.MusicVolume);

            bool useMocks = forceMockServices
                            || adUnitConfig == null
                            || adUnitConfig.ForceMockOnDevice
                            || (Application.isEditor && adUnitConfig.UseMockInEditor);

            string privacyUrl = adUnitConfig != null ? adUnitConfig.PrivacyPolicyUrl : "";
            IAdsService adsService = useMocks
                ? (IAdsService)new MockAdsService(adUnitConfig != null ? adUnitConfig.MockAdDurationSeconds : 1.2f, showOverlay: true, onAdAudioSuspend: audioService.SetAdAudioSuspended, privacyPolicyUrl: privacyUrl)
                : new AdMobAdsService(adUnitConfig, onAdAudioSuspend: audioService.SetAdAudioSuspended);

            IIapService iapService = useMocks
                ? (IIapService)new MockIapService(shopCatalogConfig, economy)
                : new UnityIapService(shopCatalogConfig, economy);

            var haptics = new HapticService(saveData.Settings.HapticsEnabled);
            var dispatcher = GetComponent<MainThreadDispatcher>();
            if (dispatcher == null) dispatcher = gameObject.AddComponent<MainThreadDispatcher>();

            var loadingOverlay = GetComponent<SplitCurtainLoadingOverlay>();
            if (loadingOverlay == null) loadingOverlay = gameObject.AddComponent<SplitCurtainLoadingOverlay>();
            loadingOverlay.Initialize(loadingBgSprite, loadingEmblemSprite, loadingFont, loadingRiderSprite);

            var hintService = new HintService(new BitmaskAlgorithmXSolver());
            var navigator = new SceneNavigator();

            Services = new AppServices(
                saveData, repo, catalog, progression, economy, achievements, dailyRewards, playtimeTracker, adPolicy,
                adsService, iapService, audioService, haptics, hintService,
                navigator, dispatcher, loadingOverlay, foodSkinCatalogConfig, chapterThemeConfig,
                shopCatalogConfig, adUnitConfig, myBento, bentoDecorCatalogConfig);
        }

        private async UniTaskVoid BootAsync()
        {
            if (Services == null) BuildServices();

            // Initialize Ads & IAP asynchronously (non-blocking fail-safe)
            await UniTask.WhenAll(
                Services.Ads.InitializeAsync(),
                Services.Iap.InitializeAsync());

            IsBooted = true;

            string activeScene = SceneManager.GetActiveScene().name;
            if (autoNavigateFromBoot && activeScene == BentoSceneNames.Boot)
            {
                await Services.Navigator.LoadMenuAsync(Services);
            }
            else if (activeScene != BentoSceneNames.Boot)
            {
                SceneNavigator.InitializeSceneEntryPoint(Services, Services.Navigator.PendingLevelId);
            }
        }

        /// <summary>
        /// Editor Direct-Play fallback helper: ensures AppServices exists even if developer hits Play
        /// directly inside Menu.unity or Gameplay.unity without passing through Boot.unity!
        /// </summary>
        public static AppServices EnsureBootstrapped(GameBootstrapper fallbackPrefab)
        {
            if (_activeInstance != null && _activeInstance.Services != null)
                return _activeInstance.Services;

            if (fallbackPrefab != null)
            {
                var inst = Instantiate(fallbackPrefab);
                inst.autoNavigateFromBoot = false;
                if (inst.Services == null) inst.BuildServices();
                return inst.Services;
            }

            Debug.LogWarning("[GameBootstrapper] No active instance or PF_AppRoot prefab found; creating minimal runtime bootstrapper.");
            var go = new GameObject("AppRoot_Fallback");
            var boot = go.AddComponent<GameBootstrapper>();
            boot.autoNavigateFromBoot = false;
            boot.BuildServices();
            return boot.Services;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (!pauseStatus && Services?.Ads is AdMobAdsService admob)
                admob.EnsureAdsReadyOnReconnect();
        }

        private void OnDestroy()
        {
            if (_activeInstance == this) _activeInstance = null;
        }
    }
}
