using System;
using System.IO;
using Bento.Persistence;
using Bento.Runtime.Monetization;
using NUnit.Framework;
using UnityEngine;

namespace Bento.Tests.EditMode
{
    public sealed class MonetizationAndAdPolicyTests
    {
        private string _tempDir;
        private AtomicJsonSaveRepository _repo;
        private PlayerSaveData _save;
        private ShopCatalogConfig _shopCatalog;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "BentoMonetizationTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _repo = new AtomicJsonSaveRepository(Path.Combine(_tempDir, "save.json"));
            _save = PlayerSaveData.CreateDefault();
            _shopCatalog = ScriptableObject.CreateInstance<ShopCatalogConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_shopCatalog != null) UnityEngine.Object.DestroyImmediate(_shopCatalog);
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        [Test]
        public void AdPolicy_EnforcesAll6FairChPlayRules()
        {
            var policy = new AdPolicyController(minWinsBeforeInterstitial: 5, levelsPerInterstitial: 3, cooldownSeconds: 180.0);

            // 1. Tutorials NEVER trigger interstitial
            for (int i = 0; i < 6; i++)
                Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(false, wasTutorialLevel: true, totalLevelsCompleted: 10, nowSeconds: 1000.0 + i * 200));

            // 2. Below 5 total wins NEVER triggers
            Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 4, nowSeconds: 2000.0));

            // 3. Needs 3 non-tutorial wins at >= 5 total wins
            Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 5, nowSeconds: 2000.0));
            Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 6, nowSeconds: 2050.0));
            Assert.IsTrue(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 7, nowSeconds: 2100.0));
            policy.RecordInterstitialShown(2100.0);

            // 4. Cooldown < 180s blocks even after 3 wins
            Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 8, nowSeconds: 2120.0));
            Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 9, nowSeconds: 2140.0));
            Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 10, nowSeconds: 2200.0)); // only 100s elapsed
            Assert.IsTrue(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 11, nowSeconds: 2281.0)); // >= 180s elapsed!
            policy.RecordInterstitialShown(2281.0);

            // 5. Watching Rewarded Ad resets both win counter and cooldown!
            Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 12, nowSeconds: 2500.0));
            Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 13, nowSeconds: 2550.0));
            policy.RecordRewardedAdWatched(2560.0);
            Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 14, nowSeconds: 2570.0)); // reset!

            // 6. RemoveAds permanently blocks
            Assert.IsFalse(policy.ShouldShowInterstitialAfterWin(hasRemovedAds: true, false, totalLevelsCompleted: 99, nowSeconds: 99999.0));
        }

        [Test]
        public void Economy_DailyGift3Tiers_ResetsNextUtcDay()
        {
            var econ = new EconomyService(_save, _repo, _shopCatalog, null);
            int startCoins = econ.Coins;
            int startHints = econ.HintBalance;
            var day1 = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

            Assert.IsTrue(econ.ClaimDailyGiftReward(day1, out var t1));
            Assert.AreEqual(30, t1.Coins);
            Assert.AreEqual(0, t1.Hints);

            Assert.IsTrue(econ.ClaimDailyGiftReward(day1.AddMinutes(5), out var t2));
            Assert.AreEqual(40, t2.Coins);

            Assert.IsTrue(econ.ClaimDailyGiftReward(day1.AddMinutes(10), out var t3));
            Assert.AreEqual(50, t3.Coins);
            Assert.AreEqual(1, t3.Hints);

            // 4th attempt on same day must fail
            Assert.IsFalse(econ.CanClaimDailyGift(day1.AddHours(2)));
            Assert.IsFalse(econ.ClaimDailyGiftReward(day1.AddHours(2), out _));

            Assert.AreEqual(startCoins + 120, econ.Coins);
            Assert.AreEqual(startHints + 1, econ.HintBalance);

            // Next UTC day resets cleanly!
            var day2 = day1.AddDays(1);
            Assert.IsTrue(econ.CanClaimDailyGift(day2));
            Assert.AreEqual(0, econ.GetDailyClaimsUsed(day2));
        }

        [Test]
        public void Economy_ThemeTrial3Levels_RevertsCleanlyAfter3Wins()
        {
            var econ = new EconomyService(_save, _repo, _shopCatalog, null);
            Assert.AreEqual("ch1_hinoki", econ.GetEffectiveActiveThemeId());

            Assert.IsTrue(econ.ActivateThemeTrial("ch4_lacquer", 3));
            Assert.AreEqual("ch4_lacquer", econ.GetEffectiveActiveThemeId());
            Assert.AreEqual(3, econ.TrialRemainingLevels);

            econ.ConsumeTrialLevelOnWin();
            Assert.AreEqual("ch4_lacquer", econ.GetEffectiveActiveThemeId());
            Assert.AreEqual(2, econ.TrialRemainingLevels);

            econ.ConsumeTrialLevelOnWin();
            Assert.AreEqual(1, econ.TrialRemainingLevels);

            econ.ConsumeTrialLevelOnWin();
            Assert.AreEqual(0, econ.TrialRemainingLevels);
            Assert.AreEqual("ch1_hinoki", econ.GetEffectiveActiveThemeId());
        }

        [Test]
        public void Economy_IapGrantIsIdempotent_AndCoinHintExchangeWorks()
        {
            var econ = new EconomyService(_save, _repo, _shopCatalog, null);

            // Default starter wallet has 50 coins -> buy 1 hint
            Assert.IsTrue(econ.TryBuyHintWithCoins());
            Assert.AreEqual(0, econ.Coins);
            Assert.AreEqual(4, econ.HintBalance);
            Assert.IsFalse(econ.TryBuyHintWithCoins()); // now 0 coins

            // Grant StarterBundle with txId "tx_001"
            Assert.IsTrue(econ.ApplyIapEntitlement(ShopSkuIds.StarterBundle, "tx_001", isRestore: false));
            Assert.IsTrue(econ.HasRemovedAds);
            Assert.IsTrue(econ.StarterBundlePurchased);
            Assert.AreEqual(300, econ.Coins);
            Assert.AreEqual(14, econ.HintBalance);

            // Duplicate delivery of same txId MUST be ignored (no double grant!)
            Assert.IsFalse(econ.ApplyIapEntitlement(ShopSkuIds.StarterBundle, "tx_001", isRestore: false));
            Assert.AreEqual(300, econ.Coins);
            Assert.AreEqual(14, econ.HintBalance);
        }
    }
}
