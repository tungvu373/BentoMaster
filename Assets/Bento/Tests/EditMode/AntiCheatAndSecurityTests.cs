using System;
using System.IO;
using System.Text;
using Bento.Persistence;
using Bento.Runtime.Monetization;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;

namespace Bento.Tests.EditMode
{
    public sealed class AntiCheatAndSecurityTests
    {
        private string _tempDir;
        private string _saveFile;
        private ShopCatalogConfig _shopCatalog;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "BentoAntiCheatTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _saveFile = Path.Combine(_tempDir, "bento_save.json");
            _shopCatalog = ScriptableObject.CreateInstance<ShopCatalogConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_shopCatalog != null) UnityEngine.Object.DestroyImmediate(_shopCatalog);
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, recursive: true);
        }

        [Test]
        public void SaveFile_IsEncryptedOnDisk_AndBlocksBitFlipOrForgedPlainJson()
        {
            var repo = new AtomicJsonSaveRepository(_saveFile, requireEncrypted: true);

            // Save #1 -> primary
            var s1 = PlayerSaveData.CreateDefault();
            s1.Wallet.Coins = 120;
            Assert.IsTrue(repo.Save(s1));

            // Save #2 -> s1 moves to .bak, s2 is primary
            var s2 = PlayerSaveData.CreateDefault();
            s2.Wallet.Coins = 250;
            s2.Wallet.HasRemovedAds = false;
            Assert.IsTrue(repo.Save(s2));

            string rawDisk = File.ReadAllText(_saveFile, Encoding.UTF8);
            Assert.IsTrue(rawDisk.StartsWith("BMENC1:", StringComparison.Ordinal), "Save on disk must be AES+HMAC encrypted");
            Assert.IsFalse(rawDisk.Contains("Coins"), "Encrypted save must not expose plain-text field names");
            Assert.IsFalse(rawDisk.Contains("HasRemovedAds"), "Encrypted save must not expose HasRemovedAds in plain text");
            Assert.IsFalse(rawDisk.Contains("TUT_01"), "Encrypted save must not expose level IDs in plain text");

            // Attack 1: Flip 1 character inside encrypted ciphertext -> HMAC must reject & recover from .bak (120 coins)
            char[] chars = rawDisk.ToCharArray();
            int mid = chars.Length / 2;
            chars[mid] = chars[mid] == 'A' ? 'B' : 'A';
            File.WriteAllText(_saveFile, new string(chars), Encoding.UTF8);

            var recovered = repo.Load();
            Assert.AreEqual(SaveLoadSource.BackupRecovered, recovered.Source);
            Assert.AreEqual(120, recovered.Data.Wallet.Coins);

            // Attack 2: Delete .bak and drop a forged plain-text JSON with valid SHA-256 giving 999,999 coins + RemoveAds!
            File.Delete(repo.BackupPath);
            var hacked = PlayerSaveData.CreateDefault();
            hacked.Wallet.Coins = 999999;
            hacked.Wallet.HasRemovedAds = true;
            string payload = JsonConvert.SerializeObject(hacked);
            var forgedEnvelope = new SaveEnvelope
            {
                SchemaVersion = SaveSchemaConstants.CurrentSchemaVersion,
                ChecksumSha256 = SaveChecksum.ComputeSha256Hex(payload),
                PayloadJson = payload
            };
            File.WriteAllText(_saveFile, JsonConvert.SerializeObject(forgedEnvelope), Encoding.UTF8);

            var forgedResult = repo.Load();
            Assert.AreEqual(SaveLoadSource.FreshDefault, forgedResult.Source, "Forged plain-text save MUST be rejected on device!");
            Assert.AreEqual(50, forgedResult.Data.Wallet.Coins);
            Assert.IsFalse(forgedResult.Data.Wallet.HasRemovedAds);
        }

        [Test]
        public void RamTamper_EditingCoinsHintsOrHasRemovedAdsDirectly_IsDetectedAndReverted()
        {
            var repo = new AtomicJsonSaveRepository(_saveFile, requireEncrypted: true);
            var save = PlayerSaveData.CreateDefault();
            var econ = new EconomyService(save, repo, _shopCatalog, null);

            Assert.AreEqual(50, econ.Coins);
            Assert.AreEqual(3, econ.HintBalance);
            Assert.IsFalse(econ.HasRemovedAds);

            // Simulate GameGuardian / memory scanner patching RAM fields directly
            save.Wallet.Coins = 999999;
            save.Wallet.HintBalance = 888;
            save.Wallet.HasRemovedAds = true;

            // Shadow XOR guard must immediately revert all 3 tampered fields
            Assert.AreEqual(50, econ.Coins, "Tampered RAM Coins must revert to authentic shadow balance");
            Assert.AreEqual(3, econ.HintBalance, "Tampered RAM Hints must revert to authentic shadow balance");
            Assert.IsFalse(econ.HasRemovedAds, "Tampered RAM HasRemovedAds must revert to false");
            Assert.IsFalse(econ.TryBuyThemeWithCoins("ch6_kintsugi", 600), "Cannot buy expensive box with tampered RAM coins");

            // Even after a legitimate AddCoins triggers disk save, tampered values must NOT persist
            econ.AddCoins(10);
            var reloaded = repo.Load();
            Assert.AreEqual(60, reloaded.Data.Wallet.Coins);
            Assert.IsFalse(reloaded.Data.Wallet.HasRemovedAds);
        }

        [Test]
        public void ClockRollback_CannotRefarmDailyCheckIn_Playtime_OrHintAds()
        {
            var repo = new AtomicJsonSaveRepository(_saveFile, requireEncrypted: true);
            var save = PlayerSaveData.CreateDefault();
            var econ = new EconomyService(save, repo, _shopCatalog, null);
            var daily = new DailyRewardsService(save, repo, econ);

            var today = new DateTime(2026, 12, 10, 12, 0, 0, DateTimeKind.Utc);
            var yesterday = today.AddDays(-1);
            var tomorrow = today.AddDays(1);

            // Claim Day 1 check-in, 3m playtime reward, and all 5 hint ads on 2026-12-10
            Assert.IsTrue(daily.TryClaimTodayCheckIn(today, out _));
            daily.AddPlaySeconds(200f, today);
            Assert.IsTrue(daily.TryClaimPlaytimeMilestone(0, today, out _));
            for (int i = 0; i < 5; i++)
                Assert.IsTrue(econ.TryClaimHintAdReward(today.AddMinutes(i)));

            // Cheat attempt: roll device clock back to yesterday -> ALL 3 must remain BLOCKED!
            Assert.IsFalse(daily.CanClaimTodayCheckIn(yesterday), "Clock rollback must NOT unlock Daily Check-In");
            Assert.IsFalse(daily.TryClaimTodayCheckIn(yesterday, out _));
            Assert.IsTrue(daily.IsPlaytimeMilestoneClaimed(0, yesterday), "Clock rollback must NOT reset playtime milestones");
            Assert.IsFalse(daily.CanClaimPlaytimeMilestone(0, yesterday));
            Assert.IsFalse(econ.CanWatchHintAd(yesterday), "Clock rollback must NOT reset 5/5 hint ad cap");
            Assert.IsFalse(econ.TryClaimHintAdReward(yesterday));

            // Legitimate next day -> unlocks cleanly
            Assert.IsTrue(daily.CanClaimTodayCheckIn(tomorrow));
            Assert.IsFalse(daily.IsPlaytimeMilestoneClaimed(0, tomorrow));
            Assert.IsTrue(econ.CanWatchHintAd(tomorrow));
        }

        [Test]
        public void Economy_BlocksNegativePrice_Overflow_AndEmptyTransactionIap()
        {
            var repo = new AtomicJsonSaveRepository(_saveFile, requireEncrypted: true);
            var save = PlayerSaveData.CreateDefault();
            var econ = new EconomyService(save, repo, _shopCatalog, null);

            Assert.IsFalse(econ.TryBuyThemeWithCoins("ch2_sakura", -500), "Negative coin price must be rejected");
            Assert.IsFalse(econ.ApplyIapEntitlement(ShopSkuIds.RemoveAds, "", isRestore: false), "Non-restore IAP without transactionId must be rejected");
            Assert.IsFalse(econ.HasRemovedAds);

            econ.AddCoins(int.MaxValue);
            Assert.Greater(econ.Coins, 0, "AddCoins(int.MaxValue) must never overflow into negative coins");
            Assert.LessOrEqual(econ.Coins, 9999999);
        }

        [Test]
        public void InterstitialAdPolicy_SurvivesForceCloseAppRestart()
        {
            var repo = new AtomicJsonSaveRepository(_saveFile, requireEncrypted: true);
            var save = PlayerSaveData.CreateDefault();

            // Session 1: win 2 non-tutorial levels (counter reaches 2/3), then player force-closes app!
            var policy1 = new AdPolicyController(minWinsBeforeInterstitial: 5, levelsPerInterstitial: 3, cooldownSeconds: 180.0);
            policy1.BindPersistence(save, repo, currentSessionSeconds: 100.0);
            Assert.IsFalse(policy1.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 6, nowSeconds: 110.0));
            Assert.IsFalse(policy1.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 7, nowSeconds: 150.0));
            Assert.AreEqual(2, policy1.WinsSinceLastInterstitial);

            // Session 2: fresh app boot from encrypted save on disk -> 3rd win MUST trigger interstitial!
            var reloaded = repo.Load().Data;
            var policy2 = new AdPolicyController(minWinsBeforeInterstitial: 5, levelsPerInterstitial: 3, cooldownSeconds: 180.0);
            policy2.BindPersistence(reloaded, repo, currentSessionSeconds: 10.0);
            Assert.AreEqual(2, policy2.WinsSinceLastInterstitial, "Force-close must NOT reset interstitial win counter");
            Assert.IsTrue(policy2.ShouldShowInterstitialAfterWin(false, false, totalLevelsCompleted: 8, nowSeconds: 20.0));
        }

        [Test]
        public void ReplayCoinFarm_BlocksTutorialSpam_AndLimitsNonTutorialReplayToOncePerDay()
        {
            var repo = new AtomicJsonSaveRepository(_saveFile, requireEncrypted: true);
            var save = PlayerSaveData.CreateDefault();
            var econ = new EconomyService(save, repo, _shopCatalog, null);

            var day1 = new DateTime(2026, 12, 10, 10, 0, 0, DateTimeKind.Utc);
            var yesterday = day1.AddDays(-1);
            var day2 = day1.AddDays(1);

            // Tutorial level replay NEVER grants spam base coins
            Assert.IsFalse(econ.TryClaimDailyReplayCoinBonus("TUT_01", isTutorial: true, day1));

            // Non-tutorial replay pays once per UTC day per level
            Assert.IsTrue(econ.TryClaimDailyReplayCoinBonus("CH1_01", isTutorial: false, day1));
            Assert.IsFalse(econ.TryClaimDailyReplayCoinBonus("CH1_01", isTutorial: false, day1.AddMinutes(2)), "2nd replay same day must pay 0");
            Assert.IsFalse(econ.TryClaimDailyReplayCoinBonus("CH1_01", isTutorial: false, yesterday), "Clock rollback must NOT reset daily replay cap");

            // Different level on same day is allowed, and CH1_01 unlocks again next day
            Assert.IsTrue(econ.TryClaimDailyReplayCoinBonus("CH1_02", isTutorial: false, day1.AddMinutes(3)));
            Assert.IsTrue(econ.TryClaimDailyReplayCoinBonus("CH1_01", isTutorial: false, day2));
        }
    }
}
