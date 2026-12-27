using System;
using Bento.Persistence;
using Bento.Runtime.Rendering;
using Bento.Runtime.UI;

namespace Bento.Runtime.Monetization
{
    public sealed class EconomyService
    {
        public static readonly DailyGiftTierInfo[] DailyGiftTiers =
        {
            new DailyGiftTierInfo(0, 30, 0, "Tier 1: +30 Coins"),
            new DailyGiftTierInfo(1, 40, 0, "Tier 2: +40 Coins"),
            new DailyGiftTierInfo(2, 50, 1, "Tier 3: +1 Hint & 50 Coins")
        };

        private readonly PlayerSaveData _save;
        private readonly ISaveRepository _repo;
        private readonly ShopCatalogConfig _shopCatalog;
        private readonly ChapterThemeConfig _themeConfig;

        // Per-session XOR shadow values detect direct RAM tampering (e.g. GameGuardian editing Wallet.Coins or HasRemovedAds)
        private readonly int _sessionSalt;
        private int _shadowCoins;
        private int _shadowHints;
        private int _shadowNoAds;

        public WalletSaveData Wallet => _save.Wallet;
        public int Coins { get { EnforceWalletIntegrity(); return Wallet.Coins; } }
        public int HintBalance { get { EnforceWalletIntegrity(); return Wallet.HintBalance; } }
        public bool HasRemovedAds { get { EnforceWalletIntegrity(); return Wallet.HasRemovedAds; } }
        public bool StarterBundlePurchased => Wallet.StarterBundlePurchased;
        public string EquippedThemeId => Wallet.EquippedThemeId ?? "";
        public bool IsAutoChapterTheme => string.IsNullOrEmpty(Wallet.EquippedThemeId) && Wallet.TrialRemainingLevels <= 0;
        public string ActiveTrialThemeId => Wallet.TrialRemainingLevels > 0 ? Wallet.TrialThemeId : "";
        public int TrialRemainingLevels => Wallet.TrialRemainingLevels;
        public int MaxDailyHintAds => _shopCatalog != null && _shopCatalog.MaxDailyHintAds > 0 ? _shopCatalog.MaxDailyHintAds : 5;
        public int HintCoinCost => _shopCatalog != null ? _shopCatalog.HintCoinCost : 50;
        public int HintPack3CoinCost => _shopCatalog != null && _shopCatalog.HintPack3CoinCost > 0 ? _shopCatalog.HintPack3CoinCost : 130;

        public event Action OnWalletChanged;
        public event Action<string> OnActiveThemeChanged;

        public EconomyService(PlayerSaveData save, ISaveRepository repo, ShopCatalogConfig shopCatalog, ChapterThemeConfig themeConfig)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _repo = repo ?? throw new ArgumentNullException(nameof(repo));
            _shopCatalog = shopCatalog;
            _themeConfig = themeConfig;
            _sessionSalt = Guid.NewGuid().GetHashCode() ^ 0x5B3791C3;
            SyncShadowFromWallet();
        }

        private void SyncShadowFromWallet()
        {
            Wallet.Coins = Math.Max(0, Wallet.Coins);
            Wallet.HintBalance = Math.Max(0, Wallet.HintBalance);
            _shadowCoins = Wallet.Coins ^ _sessionSalt;
            _shadowHints = Wallet.HintBalance ^ _sessionSalt;
            _shadowNoAds = (Wallet.HasRemovedAds ? 1 : 0) ^ _sessionSalt;
        }

        private void EnforceWalletIntegrity()
        {
            int expectedCoins = _shadowCoins ^ _sessionSalt;
            int expectedHints = _shadowHints ^ _sessionSalt;
            bool expectedNoAds = (_shadowNoAds ^ _sessionSalt) != 0;
            if (Wallet.Coins != expectedCoins) Wallet.Coins = expectedCoins;
            if (Wallet.HintBalance != expectedHints) Wallet.HintBalance = expectedHints;
            if (Wallet.HasRemovedAds != expectedNoAds) Wallet.HasRemovedAds = expectedNoAds;
        }

        /// <summary>
        /// Resolves active Bento theme with clear priority:
        /// 1) Active 3-Level Trial theme
        /// 2) Explicitly equipped Shop theme
        /// 3) Auto Chapter Theme (chapterThemeId fallback, default "ch1_hinoki")
        /// </summary>
        public string GetEffectiveActiveThemeId(string chapterThemeId = "ch1_hinoki")
        {
            if (Wallet.TrialRemainingLevels > 0 && !string.IsNullOrEmpty(Wallet.TrialThemeId))
                return Wallet.TrialThemeId;
            if (!string.IsNullOrEmpty(Wallet.EquippedThemeId))
                return Wallet.EquippedThemeId;
            return string.IsNullOrEmpty(chapterThemeId) ? "ch1_hinoki" : chapterThemeId;
        }

        public string GetTrialBannerText()
        {
            if (Wallet.TrialRemainingLevels <= 0 || string.IsNullOrEmpty(Wallet.TrialThemeId))
                return null;
            string fallback = _themeConfig != null ? (_themeConfig.GetTheme(Wallet.TrialThemeId)?.DisplayName ?? Wallet.TrialThemeId) : Wallet.TrialThemeId;
            string name = BentoLoc.ThemeName(Wallet.TrialThemeId, fallback);
            int left = Wallet.TrialRemainingLevels;
            return BentoLoc.T(
                $"Trial {name}: {left} {(left == 1 ? "level" : "levels")} left",
                $"Dùng thử {name}: còn {left} màn");
        }

        public void AddCoins(int amount)
        {
            if (amount <= 0) return;
            EnforceWalletIntegrity();
            long next = (long)Wallet.Coins + amount;
            Wallet.Coins = next > 9999999 ? 9999999 : (int)next;
            SyncShadowFromWallet();
            PersistAndNotify();
        }

        public bool TrySpendCoins(int amount)
        {
            if (amount <= 0) return false;
            EnforceWalletIntegrity();
            if (Wallet.Coins < amount) return false;
            Wallet.Coins -= amount;
            SyncShadowFromWallet();
            PersistAndNotify();
            return true;
        }

        public void AddHints(int amount)
        {
            if (amount <= 0) return;
            EnforceWalletIntegrity();
            long next = (long)Wallet.HintBalance + amount;
            Wallet.HintBalance = next > 9999 ? 9999 : (int)next;
            SyncShadowFromWallet();
            PersistAndNotify();
        }

        public bool TrySpendHint()
        {
            EnforceWalletIntegrity();
            if (Wallet.HintBalance <= 0) return false;
            Wallet.HintBalance--;
            SyncShadowFromWallet();
            PersistAndNotify();
            return true;
        }

        public bool TryBuyHintWithCoins()
        {
            return TryBuyHintsWithCoins(1, HintCoinCost);
        }

        public bool TryBuyHintPack3WithCoins()
        {
            return TryBuyHintsWithCoins(3, HintPack3CoinCost);
        }

        public bool TryBuyHintsWithCoins(int hintCount, int coinCost)
        {
            if (hintCount <= 0 || coinCost < 0) return false;
            EnforceWalletIntegrity();
            if (Wallet.Coins < coinCost) return false;
            Wallet.Coins -= coinCost;
            long nextHints = (long)Wallet.HintBalance + hintCount;
            Wallet.HintBalance = nextHints > 9999 ? 9999 : (int)nextHints;
            SyncShadowFromWallet();
            PersistAndNotify();
            return true;
        }

        // --- Daily 5/5 Hint Rewarded Video Cap ---

        public int GetDailyHintAdsUsed(DateTime utcNow)
        {
            EnsureHintAdDateCurrent(utcNow);
            return Wallet.DailyHintAdCount;
        }

        public int GetDailyHintAdsRemaining(DateTime utcNow)
        {
            EnsureHintAdDateCurrent(utcNow);
            return Math.Max(0, MaxDailyHintAds - Wallet.DailyHintAdCount);
        }

        public bool CanWatchHintAd(DateTime utcNow)
        {
            return GetDailyHintAdsRemaining(utcNow) > 0;
        }

        public bool TryClaimHintAdReward(DateTime utcNow, int grantHints = 1)
        {
            EnforceWalletIntegrity();
            EnsureHintAdDateCurrent(utcNow);
            if (Wallet.DailyHintAdCount >= MaxDailyHintAds) return false;

            Wallet.DailyHintAdCount++;
            long nextHints = (long)Wallet.HintBalance + Math.Max(1, grantHints);
            Wallet.HintBalance = nextHints > 9999 ? 9999 : (int)nextHints;
            SyncShadowFromWallet();
            PersistAndNotify();
            return true;
        }

        // --- 6 Bento Box Theme Ownership, Equip, Auto-Chapter & 3-Level Trial ---

        public bool IsThemeOwned(string themeId)
        {
            if (string.IsNullOrEmpty(themeId)) return false;
            if (Wallet.OwnedThemeIds == null) return false;
            for (int i = 0; i < Wallet.OwnedThemeIds.Count; i++)
            {
                if (string.Equals(Wallet.OwnedThemeIds[i], themeId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool TryBuyThemeWithCoins(string themeId, int coinPrice)
        {
            if (string.IsNullOrEmpty(themeId) || coinPrice < 0) return false;
            if (IsThemeOwned(themeId)) return EquipTheme(themeId);
            EnforceWalletIntegrity();
            if (Wallet.Coins < coinPrice) return false;

            Wallet.Coins -= coinPrice;
            Wallet.OwnedThemeIds.Add(themeId);
            Wallet.EquippedThemeId = themeId;

            if (string.Equals(Wallet.TrialThemeId, themeId, StringComparison.OrdinalIgnoreCase))
            {
                Wallet.TrialThemeId = "";
                Wallet.TrialRemainingLevels = 0;
            }

            SyncShadowFromWallet();
            PersistAndNotify();
            OnActiveThemeChanged?.Invoke(GetEffectiveActiveThemeId());
            return true;
        }

        public bool EquipTheme(string themeId)
        {
            if (!IsThemeOwned(themeId)) return false;
            Wallet.EquippedThemeId = themeId;
            Wallet.TrialThemeId = "";
            Wallet.TrialRemainingLevels = 0;
            PersistAndNotify();
            OnActiveThemeChanged?.Invoke(GetEffectiveActiveThemeId());
            return true;
        }

        public void SetAutoChapterTheme()
        {
            Wallet.EquippedThemeId = "";
            Wallet.TrialThemeId = "";
            Wallet.TrialRemainingLevels = 0;
            PersistAndNotify();
            OnActiveThemeChanged?.Invoke("");
        }

        public bool ActivateThemeTrial(string themeId, int levelsCount = 3)
        {
            if (string.IsNullOrEmpty(themeId) || levelsCount <= 0) return false;
            if (IsThemeOwned(themeId)) return EquipTheme(themeId);

            Wallet.TrialThemeId = themeId;
            Wallet.TrialRemainingLevels = levelsCount;
            PersistAndNotify();
            OnActiveThemeChanged?.Invoke(GetEffectiveActiveThemeId());
            return true;
        }

        public void ConsumeTrialLevelOnWin()
        {
            if (Wallet.TrialRemainingLevels <= 0) return;
            Wallet.TrialRemainingLevels--;
            if (Wallet.TrialRemainingLevels <= 0)
            {
                Wallet.TrialRemainingLevels = 0;
                Wallet.TrialThemeId = "";
                OnActiveThemeChanged?.Invoke(GetEffectiveActiveThemeId());
            }
            PersistAndNotify();
        }

        // --- Legacy 3-Tier Daily Gift Chest (kept for backwards test compatibility) ---
        public int GetDailyClaimsUsed(DateTime utcNow)
        {
            EnsureDailyDateCurrent(utcNow);
            return Wallet.DailyFreeAdCount;
        }

        public bool CanClaimDailyGift(DateTime utcNow)
        {
            EnsureDailyDateCurrent(utcNow);
            return Wallet.DailyFreeAdCount < DailyGiftTiers.Length;
        }

        public DailyGiftTierInfo? GetNextDailyGiftTier(DateTime utcNow)
        {
            EnsureDailyDateCurrent(utcNow);
            if (Wallet.DailyFreeAdCount >= DailyGiftTiers.Length) return null;
            return DailyGiftTiers[Wallet.DailyFreeAdCount];
        }

        public bool ClaimDailyGiftReward(DateTime utcNow, out DailyGiftTierInfo claimedTier)
        {
            EnforceWalletIntegrity();
            EnsureDailyDateCurrent(utcNow);
            if (Wallet.DailyFreeAdCount >= DailyGiftTiers.Length)
            {
                claimedTier = default;
                return false;
            }

            claimedTier = DailyGiftTiers[Wallet.DailyFreeAdCount];
            Wallet.DailyFreeAdCount++;
            Wallet.LastFreeAdUtcTicks = utcNow.Ticks;
            Wallet.Coins += claimedTier.Coins;
            Wallet.HintBalance += claimedTier.Hints;
            SyncShadowFromWallet();
            PersistAndNotify();
            return true;
        }

        /// <summary>
        /// Prevents infinite coin farming by spamming Replay on the same level (e.g. 2-second Level 1):
        /// Tutorial replays pay 0 base coins; non-tutorial levels pay ReplayClearBaseCoins at most once per UTC day.
        /// (Star upgrade bonuses still reward improving 1* -> 3*!)
        /// </summary>
        public bool TryClaimDailyReplayCoinBonus(string levelId, bool isTutorial, DateTime utcNow)
        {
            if (string.IsNullOrEmpty(levelId) || isTutorial) return false;
            string today = utcNow.ToString("yyyy-MM-dd");
            if (Wallet.DailyReplayRewardedLevelIds == null)
                Wallet.DailyReplayRewardedLevelIds = new System.Collections.Generic.List<string>();

            if (string.IsNullOrEmpty(Wallet.DailyReplayRewardDateUtc))
            {
                Wallet.DailyReplayRewardDateUtc = today;
            }
            else if (string.CompareOrdinal(today, Wallet.DailyReplayRewardDateUtc) > 0)
            {
                Wallet.DailyReplayRewardDateUtc = today;
                Wallet.DailyReplayRewardedLevelIds.Clear();
            }

            for (int i = 0; i < Wallet.DailyReplayRewardedLevelIds.Count; i++)
            {
                if (string.Equals(Wallet.DailyReplayRewardedLevelIds[i], levelId, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            Wallet.DailyReplayRewardedLevelIds.Add(levelId);
            return true;
        }

        /// <summary>
        /// Idempotently grants an IAP product by SKU + transactionId.
        /// Safe to invoke on purchase AND on Restore Purchases / pending order redelivery.
        /// </summary>
        public bool ApplyIapEntitlement(string productId, string transactionId, bool isRestore = false)
        {
            if (string.IsNullOrEmpty(productId)) return false;
            if (!isRestore && string.IsNullOrEmpty(transactionId)) return false;
            EnforceWalletIntegrity();

            if (!string.IsNullOrEmpty(transactionId) && Wallet.ProcessedTransactionIds.Contains(transactionId))
                return false;

            var item = _shopCatalog != null ? _shopCatalog.GetItem(productId) : null;
            bool grantsRemoveAds = item != null ? item.GrantsRemoveAds : (productId == ShopSkuIds.RemoveAds || productId == ShopSkuIds.StarterBundle);
            bool isStarter = item != null ? item.IsStarterBundle : (productId == ShopSkuIds.StarterBundle);
            int grantCoins = item != null ? item.GrantCoins : (productId == ShopSkuIds.StarterBundle ? 300 : productId == ShopSkuIds.HintsPack5 ? 50 : productId == ShopSkuIds.HintsPack20 ? 250 : 0);
            int grantHints = item != null ? item.GrantHints : (productId == ShopSkuIds.StarterBundle ? 10 : productId == ShopSkuIds.HintsPack5 ? 5 : productId == ShopSkuIds.HintsPack20 ? 20 : 0);

            if (grantsRemoveAds)
                Wallet.HasRemovedAds = true;

            if (isStarter)
            {
                if (!Wallet.StarterBundlePurchased)
                {
                    Wallet.StarterBundlePurchased = true;
                    if (!isRestore)
                    {
                        Wallet.Coins += grantCoins;
                        Wallet.HintBalance += grantHints;
                    }
                }
            }
            else if (!isRestore)
            {
                Wallet.Coins += grantCoins;
                Wallet.HintBalance += grantHints;
            }

            if (!string.IsNullOrEmpty(transactionId))
                Wallet.ProcessedTransactionIds.Add(transactionId);

            SyncShadowFromWallet();
            PersistAndNotify();
            return true;
        }

        private void EnsureDailyDateCurrent(DateTime utcNow)
        {
            string today = utcNow.ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(Wallet.DailyFreeAdDateUtc))
            {
                Wallet.DailyFreeAdDateUtc = today;
                return;
            }
            // Monotonic check: rolling device clock backward NEVER resets daily claim caps
            if (string.CompareOrdinal(today, Wallet.DailyFreeAdDateUtc) > 0)
            {
                Wallet.DailyFreeAdDateUtc = today;
                Wallet.DailyFreeAdCount = 0;
            }
        }

        private void EnsureHintAdDateCurrent(DateTime utcNow)
        {
            string today = utcNow.ToString("yyyy-MM-dd");
            if (string.IsNullOrEmpty(Wallet.DailyHintAdDateUtc))
            {
                Wallet.DailyHintAdDateUtc = today;
                return;
            }
            // Monotonic check: rolling device clock backward NEVER resets the 5/5 hint ad cap
            if (string.CompareOrdinal(today, Wallet.DailyHintAdDateUtc) > 0)
            {
                Wallet.DailyHintAdDateUtc = today;
                Wallet.DailyHintAdCount = 0;
            }
        }

        private void PersistAndNotify()
        {
            EnforceWalletIntegrity();
            _repo.Save(_save);
            OnWalletChanged?.Invoke();
        }
    }
}
