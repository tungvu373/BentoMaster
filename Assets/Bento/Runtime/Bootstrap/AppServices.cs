using Bento.Persistence;
using Bento.Runtime.Feedback;
using Bento.Runtime.Monetization;
using Bento.Runtime.MyBento;
using Bento.Runtime.Progression;
using Bento.Runtime.Rendering;
using Bento.Runtime.UI;
using Bento.Solver;

namespace Bento.Runtime.Bootstrap
{
    /// <summary>
    /// Single container for all app-wide services created ONCE in GameBootstrapper.
    /// Injected explicitly into Menu and Gameplay entry points — zero scattered static Singletons!
    /// </summary>
    public sealed class AppServices
    {
        public PlayerSaveData SaveData { get; }
        public ISaveRepository SaveRepository { get; }
        public LevelCatalog LevelCatalog { get; }
        public ProgressionService Progression { get; }
        public EconomyService Economy { get; }
        public AchievementService Achievements { get; }
        public DailyRewardsService DailyRewards { get; }
        public MyBentoService MyBento { get; }
        public PlaytimeTracker PlaytimeTracker { get; }
        public AdPolicyController AdPolicy { get; }
        public IAdsService Ads { get; }
        public IIapService Iap { get; }
        public AudioService Audio { get; }
        public HapticService Haptics { get; }
        public HintService HintService { get; }
        public SceneNavigator Navigator { get; }
        public MainThreadDispatcher Dispatcher { get; }
        public SplitCurtainLoadingOverlay LoadingOverlay { get; }

        public FoodSkinCatalogConfig FoodSkins { get; }
        public ChapterThemeConfig ChapterThemes { get; }
        public ShopCatalogConfig ShopCatalog { get; }
        public AdUnitConfig AdUnitConfig { get; }
        public BentoDecorCatalogConfig BentoDecorCatalog { get; }

        public AppServices(
            PlayerSaveData saveData,
            ISaveRepository saveRepository,
            LevelCatalog levelCatalog,
            ProgressionService progression,
            EconomyService economy,
            AchievementService achievements,
            DailyRewardsService dailyRewards,
            PlaytimeTracker playtimeTracker,
            AdPolicyController adPolicy,
            IAdsService ads,
            IIapService iap,
            AudioService audio,
            HapticService haptics,
            HintService hintService,
            SceneNavigator navigator,
            MainThreadDispatcher dispatcher,
            SplitCurtainLoadingOverlay loadingOverlay,
            FoodSkinCatalogConfig foodSkins,
            ChapterThemeConfig chapterThemes,
            ShopCatalogConfig shopCatalog,
            AdUnitConfig adUnitConfig,
            MyBentoService myBento = null,
            BentoDecorCatalogConfig bentoDecorCatalog = null)
        {
            SaveData = saveData;
            SaveRepository = saveRepository;
            LevelCatalog = levelCatalog;
            Progression = progression;
            Economy = economy;
            Achievements = achievements;
            DailyRewards = dailyRewards;
            MyBento = myBento;
            PlaytimeTracker = playtimeTracker;
            AdPolicy = adPolicy;
            Ads = ads;
            Iap = iap;
            Audio = audio;
            Haptics = haptics;
            HintService = hintService;
            Navigator = navigator;
            Dispatcher = dispatcher;
            LoadingOverlay = loadingOverlay;
            FoodSkins = foodSkins;
            ChapterThemes = chapterThemes;
            ShopCatalog = shopCatalog;
            AdUnitConfig = adUnitConfig;
            BentoDecorCatalog = bentoDecorCatalog;
        }
    }
}
