using System;
using System.IO;
using System.Text;
using Bento.Persistence;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Bento.Tests.EditMode
{
    public sealed class PersistenceTests
    {
        private string _tempDir;
        private string _saveFile;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "BentoMasterTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _saveFile = Path.Combine(_tempDir, "bento_save.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, recursive: true);
        }

        [Test]
        public void AtomicRepo_SaveAndLoadRoundtrip_PreservesAllFields()
        {
            var repo = new AtomicJsonSaveRepository(_saveFile);
            var save = PlayerSaveData.CreateDefault();
            save.Settings.SfxVolume = 0.42f;
            save.Settings.ReducedMotion = true;
            save.Wallet.Coins = 340;
            save.Wallet.HintBalance = 7;
            save.Wallet.HasRemovedAds = true;
            save.Wallet.OwnedThemeIds.Add("ch2_sakura");
            save.Wallet.EquippedThemeId = "ch2_sakura";
            save.CompletedLevels["TUT_01"] = new LevelCompletionRecord
            {
                LevelId = "TUT_01",
                BestMoves = 2,
                BestTimeSeconds = 8.5f,
                CompletionCount = 1
            };
            save.TotalLevelsCompleted = 1;

            Assert.IsTrue(repo.Save(save));
            Assert.IsTrue(File.Exists(_saveFile));

            var loaded = repo.Load();
            Assert.AreEqual(SaveLoadSource.Primary, loaded.Source);
            Assert.IsFalse(loaded.WasMigrated);
            Assert.AreEqual(0.42f, loaded.Data.Settings.SfxVolume, 0.001f);
            Assert.IsTrue(loaded.Data.Settings.ReducedMotion);
            Assert.AreEqual(340, loaded.Data.Wallet.Coins);
            Assert.AreEqual(7, loaded.Data.Wallet.HintBalance);
            Assert.IsTrue(loaded.Data.Wallet.HasRemovedAds);
            Assert.Contains("ch2_sakura", loaded.Data.Wallet.OwnedThemeIds);
            Assert.IsTrue(loaded.Data.CompletedLevels.ContainsKey("TUT_01"));
        }

        [Test]
        public void AtomicRepo_CorruptPrimary_RecoversFromBackup()
        {
            var repo = new AtomicJsonSaveRepository(_saveFile);

            // Save #1 -> primary
            var s1 = PlayerSaveData.CreateDefault();
            s1.Wallet.Coins = 123;
            Assert.IsTrue(repo.Save(s1));

            // Save #2 -> s1 moves to .bak, s2 is primary
            var s2 = PlayerSaveData.CreateDefault();
            s2.Wallet.Coins = 999;
            Assert.IsTrue(repo.Save(s2));
            Assert.IsTrue(File.Exists(repo.BackupPath));

            // Corrupt primary file deliberately
            File.WriteAllText(_saveFile, "{\"SchemaVersion\":2,\"ChecksumSha256\":\"deadbeef\",\"PayloadJson\":\"{CORRUPT}\"}", Encoding.UTF8);

            var recovered = repo.Load();
            Assert.AreEqual(SaveLoadSource.BackupRecovered, recovered.Source);
            Assert.AreEqual(123, recovered.Data.Wallet.Coins);
        }

        [Test]
        public void AtomicRepo_CorruptPrimaryAndNoBackup_ReturnsFreshDefault()
        {
            File.WriteAllText(_saveFile, "NOT_JSON_AT_ALL", Encoding.UTF8);
            var repo = new AtomicJsonSaveRepository(_saveFile);
            var res = repo.Load();

            Assert.AreEqual(SaveLoadSource.FreshDefault, res.Source);
            Assert.AreEqual(50, res.Data.Wallet.Coins);
            Assert.AreEqual(3, res.Data.Wallet.HintBalance);
        }

        [Test]
        public void MigrationPipeline_V1Save_UpgradesCleanlyToV2WithWallet()
        {
            // Construct authentic Schema v1 payload (pre-monetization, no Wallet property)
            string v1Payload = JsonConvert.SerializeObject(new
            {
                SchemaVersion = 1,
                Settings = new { SfxVolume = 0.7f, HapticsEnabled = false, ReducedMotion = true },
                CompletedLevels = new
                {
                    TUT_01 = new { LevelId = "TUT_01", BestMoves = 3, BestTimeSeconds = 11.2f, CompletionCount = 1 },
                    TUT_02 = new { LevelId = "TUT_02", BestMoves = 4, BestTimeSeconds = 15.0f, CompletionCount = 1 }
                },
                LastPlayedLevelId = "TUT_03"
            });

            var envelope = new SaveEnvelope
            {
                SchemaVersion = 1,
                ChecksumSha256 = SaveChecksum.ComputeSha256Hex(v1Payload),
                PayloadJson = v1Payload
            };

            File.WriteAllText(_saveFile, JsonConvert.SerializeObject(envelope), Encoding.UTF8);

            var repo = new AtomicJsonSaveRepository(_saveFile);
            var res = repo.Load();

            Assert.AreEqual(SaveLoadSource.Primary, res.Source);
            Assert.IsTrue(res.WasMigrated);
            Assert.AreEqual(1, res.OriginalVersion);
            Assert.AreEqual(SaveSchemaConstants.CurrentSchemaVersion, res.Data.SchemaVersion);
            Assert.AreEqual(0.7f, res.Data.Settings.SfxVolume, 0.001f);
            Assert.IsFalse(res.Data.Settings.HapticsEnabled);
            Assert.IsTrue(res.Data.Settings.ReducedMotion);
            Assert.AreEqual(2, res.Data.CompletedLevels.Count);
            Assert.AreEqual(3, res.Data.CompletedLevels["TUT_01"].BestStars);
            Assert.AreEqual(2, res.Data.TotalLevelsCompleted);
            Assert.NotNull(res.Data.Wallet);
            Assert.NotNull(res.Data.DailyRewards);
            Assert.AreEqual(50, res.Data.Wallet.Coins);
            Assert.AreEqual(3, res.Data.Wallet.HintBalance);
            Assert.Contains("ch1_hinoki", res.Data.Wallet.OwnedThemeIds);
        }

        [Test]
        public void MigrationPipeline_V2Save_UpgradesCleanlyToV3_PreservesShopThemeAndBackfillsStars()
        {
            string v2Payload = JsonConvert.SerializeObject(new
            {
                SchemaVersion = 2,
                Settings = new { SfxVolume = 0.8f },
                CompletedLevels = new
                {
                    TUT_01 = new { LevelId = "TUT_01", BestMoves = 2, BestHintsUsed = 0, CompletionCount = 1 },
                    TUT_02 = new { LevelId = "TUT_02", BestMoves = 5, BestHintsUsed = 1, CompletionCount = 1 },
                    TUT_03 = new { LevelId = "TUT_03", BestMoves = 9, BestHintsUsed = 3, CompletionCount = 1 }
                },
                Wallet = new
                {
                    Coins = 220,
                    HintBalance = 5,
                    OwnedThemeIds = new[] { "ch1_hinoki", "ch2_sakura" },
                    EquippedThemeId = "ch2_sakura"
                },
                TotalLevelsCompleted = 3,
                LastPlayedLevelId = "TUT_04"
            });

            var envelope = new SaveEnvelope
            {
                SchemaVersion = 2,
                ChecksumSha256 = SaveChecksum.ComputeSha256Hex(v2Payload),
                PayloadJson = v2Payload
            };
            File.WriteAllText(_saveFile, JsonConvert.SerializeObject(envelope), Encoding.UTF8);

            var repo = new AtomicJsonSaveRepository(_saveFile);
            var res = repo.Load();

            Assert.IsTrue(res.WasMigrated);
            Assert.AreEqual(2, res.OriginalVersion);
            Assert.AreEqual(SaveSchemaConstants.CurrentSchemaVersion, res.Data.SchemaVersion);
            Assert.AreEqual(3, res.Data.CompletedLevels["TUT_01"].BestStars);
            Assert.AreEqual(2, res.Data.CompletedLevels["TUT_02"].BestStars);
            Assert.AreEqual(1, res.Data.CompletedLevels["TUT_03"].BestStars);
            Assert.AreEqual("ch2_sakura", res.Data.Wallet.EquippedThemeId);
            Assert.NotNull(res.Data.DailyRewards);
            Assert.NotNull(res.Data.ClaimedAchievementIds);
            Assert.AreEqual(0, res.Data.Wallet.DailyHintAdCount);
        }

        [Test]
        public void MigrationPipeline_V3Save_UpgradesCleanlyToV4_NormalizesEnglishAndAddsAchievements()
        {
            string v3Payload = JsonConvert.SerializeObject(new
            {
                SchemaVersion = 3,
                Settings = new { SfxVolume = 0.7f, HapticsEnabled = true, LanguageCode = "vi" },
                CompletedLevels = new
                {
                    TUT_01 = new { LevelId = "TUT_01", BestMoves = 2, BestStars = 3 }
                },
                Wallet = new { Coins = 450, HintBalance = 6, OwnedThemeIds = new[] { "ch1_hinoki" } },
                TotalLevelsCompleted = 1,
                LastPlayedLevelId = "TUT_02"
            });

            var envelope = new SaveEnvelope
            {
                SchemaVersion = 3,
                ChecksumSha256 = SaveChecksum.ComputeSha256Hex(v3Payload),
                PayloadJson = v3Payload
            };
            File.WriteAllText(_saveFile, JsonConvert.SerializeObject(envelope), Encoding.UTF8);

            var repo = new AtomicJsonSaveRepository(_saveFile);
            var res = repo.Load();

            Assert.IsTrue(res.WasMigrated);
            Assert.AreEqual(3, res.OriginalVersion);
            Assert.AreEqual(SaveSchemaConstants.CurrentSchemaVersion, res.Data.SchemaVersion);
            Assert.AreEqual("en", res.Data.Settings.LanguageCode);
            Assert.AreEqual(450, res.Data.Wallet.Coins);
            Assert.AreEqual(3, res.Data.CompletedLevels["TUT_01"].BestStars);
            Assert.NotNull(res.Data.ClaimedAchievementIds);
            Assert.AreEqual(0, res.Data.ClaimedAchievementIds.Count);
            Assert.NotNull(res.Data.MyBento);
            Assert.AreEqual("ch1_hinoki", res.Data.MyBento.BoxThemeId);
        }

        [Test]
        public void MigrationPipeline_V4Save_UpgradesLosslesslyToV5_AndPreservesEquippedBox()
        {
            string v4Payload = JsonConvert.SerializeObject(new
            {
                SchemaVersion = 4,
                Settings = new { SfxVolume = 0.8f, MusicVolume = 0.5f, HapticsEnabled = true, LanguageCode = "en" },
                CompletedLevels = new
                {
                    TUT_01 = new { LevelId = "TUT_01", BestMoves = 2, BestStars = 3 },
                    CH1_01 = new { LevelId = "CH1_01", BestMoves = 5, BestStars = 2 }
                },
                Wallet = new
                {
                    Coins = 620,
                    HintBalance = 4,
                    OwnedThemeIds = new[] { "ch1_hinoki", "ch2_sakura" },
                    EquippedThemeId = "ch2_sakura"
                },
                ClaimedAchievementIds = new[] { "ach_first_clear" },
                TotalLevelsCompleted = 2,
                LastPlayedLevelId = "CH1_02"
            });

            var envelope = new SaveEnvelope
            {
                SchemaVersion = 4,
                ChecksumSha256 = SaveChecksum.ComputeSha256Hex(v4Payload),
                PayloadJson = v4Payload
            };
            File.WriteAllText(_saveFile, JsonConvert.SerializeObject(envelope), Encoding.UTF8);

            var repo = new AtomicJsonSaveRepository(_saveFile);
            var res = repo.Load();

            Assert.IsTrue(res.WasMigrated);
            Assert.AreEqual(4, res.OriginalVersion);
            Assert.AreEqual(5, res.Data.SchemaVersion);
            Assert.AreEqual(620, res.Data.Wallet.Coins);
            Assert.AreEqual(3, res.Data.CompletedLevels["TUT_01"].BestStars);
            Assert.AreEqual(2, res.Data.CompletedLevels["CH1_01"].BestStars);
            Assert.AreEqual(1, res.Data.ClaimedAchievementIds.Count);
            Assert.NotNull(res.Data.MyBento);
            Assert.AreEqual("ch2_sakura", res.Data.MyBento.BoxThemeId);
            Assert.IsFalse(res.Data.MyBento.InitializedStarter);
        }

        [Test]
        public void AtomicRepo_RepeatedLoadSave_NeverDuplicatesOwnedThemes_AndDefaultsEnglish()
        {
            var repo = new AtomicJsonSaveRepository(_saveFile);
            var save = PlayerSaveData.CreateDefault();
            // Simulate legacy bloated duplicate list from old Auto deserialization
            save.Wallet.OwnedThemeIds = new System.Collections.Generic.List<string>
            {
                "ch1_hinoki", "ch1_hinoki", "ch1_hinoki", "ch2_sakura", "ch2_sakura"
            };
            save.Settings.LanguageCode = "";
            Assert.IsTrue(repo.Save(save));

            for (int cycle = 0; cycle < 5; cycle++)
            {
                var loaded = repo.Load();
                Assert.AreEqual(SaveLoadSource.Primary, loaded.Source);
                Assert.AreEqual(2, loaded.Data.Wallet.OwnedThemeIds.Count, $"OwnedThemeIds grew on cycle {cycle}!");
                Assert.AreEqual("ch1_hinoki", loaded.Data.Wallet.OwnedThemeIds[0]);
                Assert.AreEqual("ch2_sakura", loaded.Data.Wallet.OwnedThemeIds[1]);
                Assert.AreEqual("en", loaded.Data.Settings.LanguageCode);
                Assert.NotNull(loaded.Data.DailyRewards);
                Assert.IsTrue(repo.Save(loaded.Data));
            }
        }
    }
}
