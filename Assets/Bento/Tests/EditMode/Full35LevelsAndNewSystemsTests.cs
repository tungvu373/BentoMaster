using System;
using System.Collections.Generic;
using System.IO;
using Bento.Core.Rules;
using Bento.Generation;
using Bento.Persistence;
using Bento.Runtime.Monetization;
using Bento.Runtime.Progression;
using Bento.Runtime.Rendering;
using Bento.Solver;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Bento.Tests.EditMode
{
    public sealed class Full35LevelsAndNewSystemsTests
    {
        private string _tempDir;
        private AtomicJsonSaveRepository _repo;
        private PlayerSaveData _save;
        private ShopCatalogConfig _shopCatalog;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "BentoV2Tests_" + Guid.NewGuid().ToString("N"));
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
        public void Full35Levels_CatalogCountDistribution_DualSolverCertification_AndZeroDuplicates()
        {
            var catalogAsset = AssetDatabase.LoadAssetAtPath<LevelCatalogConfig>("Assets/Bento/Content/Configs/LevelCatalogConfig.asset");
            Assert.NotNull(catalogAsset, "LevelCatalogConfig.asset must exist");
            Assert.GreaterOrEqual(catalogAsset.Chapters.Count, 5, "Must have at least 5 playable chapters (+ Coming Soon)");

            int[] expectedCounts = { 5, 8, 8, 7, 7 };
            var seenSignatures = new HashSet<string>();
            var algX = new BitmaskAlgorithmXSolver();
            var dlx = new DancingLinksSolver();
            var opts = new SolverOptions { SolutionLimit = 2, NodeLimit = 300000, TimeBudgetMs = 2000, EnableSymmetryBreaking = true };

            int total = 0;
            int playableIdx = 0;
            int comingSoonCount = 0;
            int uniqueInCh3Ch4 = 0;
            for (int c = 0; c < catalogAsset.Chapters.Count; c++)
            {
                var ch = catalogAsset.Chapters[c];
                if (ch.IsComingSoon)
                {
                    comingSoonCount++;
                    continue;
                }
                Assert.AreEqual(expectedCounts[playableIdx], ch.LevelJsonAssets.Count, $"Chapter {ch.ChapterId} must have {expectedCounts[playableIdx]} levels");
                playableIdx++;
                bool mustBeUnique = ch.ChapterId == "ch3_bamboo" || ch.ChapterId == "ch4_lacquer";

                for (int i = 0; i < ch.LevelJsonAssets.Count; i++)
                {
                    var ta = ch.LevelJsonAssets[i];
                    Assert.NotNull(ta, $"Null TextAsset at {ch.ChapterId}[{i}]");
                    var level = LevelJsonCodec.FromJson(ta.text);
                    var val = LevelValidator.Validate(level, requireWitness: true);
                    Assert.IsTrue(val.IsValid, $"{level.LevelId} invalid: {string.Join("; ", val.Errors)}");

                    string sig = CanonicalSignature.ComputeLevelMultisetSignature(level.Width, level.Height, level.BlockedMask, level.Pieces);
                    Assert.IsTrue(seenSignatures.Add(sig), $"Duplicate canonical signature found at {level.LevelId}");

                    var rAlgX = algX.Solve(level, opts);
                    var rDlx = dlx.Solve(level, opts);
                    Assert.AreNotEqual(SolveStatus.NoSolution, rAlgX.Status, $"{level.LevelId} unsolvable");
                    Assert.AreEqual(rAlgX.Status, rDlx.Status, $"Solver status mismatch on {level.LevelId}");
                    Assert.AreEqual(rAlgX.SolutionsFound, rDlx.SolutionsFound, $"Solver count mismatch on {level.LevelId}");

                    if (mustBeUnique)
                    {
                        Assert.AreEqual(SolveStatus.Unique, rAlgX.Status, $"{level.LevelId} must be Unique!");
                        uniqueInCh3Ch4++;
                    }
                    total++;
                }
            }

            Assert.AreEqual(35, total, "Must certify all 35 levels");
            Assert.AreEqual(14, uniqueInCh3Ch4, "All 14 Bamboo + Master levels must be Unique");
            Assert.GreaterOrEqual(comingSoonCount, 2, "Must have at least 2 locked Coming Soon chapters");
            var runtimeCatalog = new LevelCatalog(catalogAsset);
            Assert.AreEqual(35, runtimeCatalog.TotalCount, "Coming Soon chapters must not alter playable TotalCount=35");
        }

        [Test]
        public void ChapterThemes_All6ThemesHaveComplete7VisualLayers()
        {
            var themeCfg = AssetDatabase.LoadAssetAtPath<ChapterThemeConfig>("Assets/Bento/Content/Configs/ChapterThemeConfig.asset");
            Assert.NotNull(themeCfg);
            Assert.AreEqual(6, themeCfg.Themes.Count, "Must have 6 complete Bento Box themes");

            for (int i = 0; i < themeCfg.Themes.Count; i++)
            {
                var t = themeCfg.Themes[i];
                Assert.NotNull(t.FrameSprite9Slice, $"{t.ThemeId} missing FrameSprite9Slice");
                Assert.NotNull(t.InteriorCellSprite, $"{t.ThemeId} missing InteriorCellSprite");
                Assert.NotNull(t.BlockedCellSprite, $"{t.ThemeId} missing BlockedCellSprite");
                Assert.NotNull(t.TrayPanelSprite, $"{t.ThemeId} missing TrayPanelSprite");
                Assert.NotNull(t.GameplayBgSprite, $"{t.ThemeId} missing GameplayBgSprite");
                Assert.NotNull(t.BoxLidSprite, $"{t.ThemeId} missing BoxLidSprite");
                Assert.NotNull(t.ShopPreviewSprite, $"{t.ThemeId} missing ShopPreviewSprite");
                Assert.NotNull(t.ChapterBadgeSprite, $"{t.ThemeId} missing ChapterBadgeSprite");
            }
        }

        [Test]
        public void StarRatingEvaluator_BalancedRules_AndUndoPenalty()
        {
            // Small board (3 pieces): 3* maxExtra = 1, 2* maxExtra = 3
            Assert.AreEqual(3, StarRatingEvaluator.EvaluateStars(pieceCount: 3, moveCount: 3, undoCount: 0, hintsUsed: 0));
            Assert.AreEqual(3, StarRatingEvaluator.EvaluateStars(pieceCount: 3, moveCount: 4, undoCount: 0, hintsUsed: 0));
            Assert.AreEqual(2, StarRatingEvaluator.EvaluateStars(pieceCount: 3, moveCount: 4, undoCount: 1, hintsUsed: 0)); // Undo counts!
            Assert.AreEqual(2, StarRatingEvaluator.EvaluateStars(pieceCount: 3, moveCount: 3, undoCount: 0, hintsUsed: 1)); // 1 hint caps at 2*
            Assert.AreEqual(1, StarRatingEvaluator.EvaluateStars(pieceCount: 3, moveCount: 3, undoCount: 0, hintsUsed: 2)); // 2 hints -> 1*

            // Large board (8 pieces): 3* maxExtra = floor(2.0)=2, 2* maxExtra = ceil(6.4)=7
            Assert.AreEqual(3, StarRatingEvaluator.EvaluateStars(pieceCount: 8, moveCount: 10, undoCount: 0, hintsUsed: 0));
            Assert.AreEqual(2, StarRatingEvaluator.EvaluateStars(pieceCount: 8, moveCount: 11, undoCount: 0, hintsUsed: 0));
            Assert.AreEqual(2, StarRatingEvaluator.EvaluateStars(pieceCount: 8, moveCount: 13, undoCount: 2, hintsUsed: 1));
            Assert.AreEqual(1, StarRatingEvaluator.EvaluateStars(pieceCount: 8, moveCount: 16, undoCount: 2, hintsUsed: 0));
        }

        [Test]
        public void Progression_ReplayKeepsBestStars_NeverDowngrades()
        {
            var catalogAsset = AssetDatabase.LoadAssetAtPath<LevelCatalogConfig>("Assets/Bento/Content/Configs/LevelCatalogConfig.asset");
            var catalog = new LevelCatalog(catalogAsset);
            var prog = new ProgressionService(_save, catalog, _repo);

            // First clear with 2 hints -> 1 star
            var first = prog.RecordLevelCompletedWithStars("TUT_01", pieceCount: 2, moves: 2, undos: 0, timeSeconds: 10f, hintsUsed: 2);
            Assert.IsTrue(first.IsFirstClear);
            Assert.AreEqual(1, first.EarnedStars);
            Assert.AreEqual(1, prog.GetLevelStars("TUT_01"));

            // Replay cleanly -> 3 stars! NewlyEarnedStars = 2
            var replayBetter = prog.RecordLevelCompletedWithStars("TUT_01", pieceCount: 2, moves: 2, undos: 0, timeSeconds: 5f, hintsUsed: 0);
            Assert.IsFalse(replayBetter.IsFirstClear);
            Assert.AreEqual(3, replayBetter.EarnedStars);
            Assert.AreEqual(2, replayBetter.NewlyEarnedStars);
            Assert.AreEqual(3, prog.GetLevelStars("TUT_01"));

            // Replay sloppily -> 1 star, MUST still keep BestStars == 3!
            var replayWorse = prog.RecordLevelCompletedWithStars("TUT_01", pieceCount: 2, moves: 8, undos: 4, timeSeconds: 30f, hintsUsed: 2);
            Assert.AreEqual(1, replayWorse.EarnedStars);
            Assert.AreEqual(0, replayWorse.NewlyEarnedStars);
            Assert.AreEqual(3, prog.GetLevelStars("TUT_01"));
            Assert.AreEqual(105, prog.MaxPossibleStars);
        }

        [Test]
        public void DailyRewards_7DayStreak_PlaytimeMilestones_AndReset()
        {
            var econ = new EconomyService(_save, _repo, _shopCatalog, null);
            var daily = new DailyRewardsService(_save, _repo, econ);
            var day1 = new DateTime(2026, 12, 8, 9, 0, 0);

            // Day 1 check-in is claimable immediately -> red dot active!
            Assert.IsTrue(daily.HasAnyClaimableReward(day1));
            Assert.AreEqual(1, daily.GetClaimableCount(day1));

            int coinsBefore = econ.Coins;
            Assert.IsTrue(daily.TryClaimTodayCheckIn(day1, out var d1));
            Assert.AreEqual(25, d1.Coins);
            Assert.AreEqual(coinsBefore + 25, econ.Coins);
            Assert.IsFalse(daily.TryClaimTodayCheckIn(day1.AddHours(1), out _)); // already claimed today
            Assert.IsFalse(daily.HasAnyClaimableReward(day1.AddHours(1)));

            // Play 185 seconds (> 3 min) -> unlocks Milestone 0!
            Assert.IsTrue(daily.AddPlaySeconds(185f, day1.AddMinutes(5)));
            Assert.IsTrue(daily.HasAnyClaimableReward(day1.AddMinutes(5)));
            Assert.IsTrue(daily.CanClaimPlaytimeMilestone(0, day1.AddMinutes(5)));
            Assert.IsFalse(daily.CanClaimPlaytimeMilestone(1, day1.AddMinutes(5)));

            Assert.IsTrue(daily.TryClaimPlaytimeMilestone(0, day1.AddMinutes(5), out var m0));
            Assert.AreEqual(25, m0.Coins);
            Assert.IsTrue(daily.TryDoubleClaimedPlaytimeMilestone(0, day1.AddMinutes(6), out _)); // Optional Ad x2!
            Assert.IsFalse(daily.TryDoubleClaimedPlaytimeMilestone(0, day1.AddMinutes(6), out _)); // Cannot double twice!

            // Play to 20+ minutes total -> unlocks Milestones 1 & 2!
            daily.AddPlaySeconds(1050f, day1.AddMinutes(25));
            Assert.IsTrue(daily.CanClaimPlaytimeMilestone(1, day1.AddMinutes(25)));
            Assert.IsTrue(daily.CanClaimPlaytimeMilestone(2, day1.AddMinutes(25)));
            Assert.IsTrue(daily.TryClaimPlaytimeMilestone(1, day1.AddMinutes(25), out _));
            Assert.IsTrue(daily.TryClaimPlaytimeMilestone(2, day1.AddMinutes(25), out _, doubledImmediately: true));
            Assert.IsFalse(daily.HasAnyClaimableReward(day1.AddMinutes(26)));

            // Next day resets playtime & unlocks Day 2!
            var day2 = day1.AddDays(1);
            Assert.IsTrue(daily.CanClaimTodayCheckIn(day2));
            Assert.AreEqual(0f, daily.GetTodayPlaySeconds(day2), 0.01f);
            Assert.IsFalse(daily.IsPlaytimeMilestoneClaimed(0, day2));
        }

        [Test]
        public void Economy_Hint5PerDayAdCap_Pack3Exchange_AndThemePrecedence()
        {
            var econ = new EconomyService(_save, _repo, _shopCatalog, null);
            var day1 = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

            // 1. Default Auto Chapter Theme mode!
            Assert.IsTrue(econ.IsAutoChapterTheme);
            Assert.AreEqual("ch2_sakura", econ.GetEffectiveActiveThemeId("ch2_sakura"));
            Assert.AreEqual("ch3_bamboo", econ.GetEffectiveActiveThemeId("ch3_bamboo"));

            // Buy & equip Matcha VIP -> overrides chapter auto theme globally!
            econ.AddCoins(1000);
            Assert.IsTrue(econ.TryBuyThemeWithCoins("ch5_matcha", 550));
            Assert.IsFalse(econ.IsAutoChapterTheme);
            Assert.AreEqual("ch5_matcha", econ.GetEffectiveActiveThemeId("ch2_sakura"));

            // Trial overrides equipped theme temporarily!
            Assert.IsTrue(econ.ActivateThemeTrial("ch6_kintsugi", 3));
            Assert.AreEqual("ch6_kintsugi", econ.GetEffectiveActiveThemeId("ch2_sakura"));

            // Reset back to Auto Chapter Theme!
            econ.SetAutoChapterTheme();
            Assert.IsTrue(econ.IsAutoChapterTheme);
            Assert.AreEqual("ch4_lacquer", econ.GetEffectiveActiveThemeId("ch4_lacquer"));

            // 2. Coin Pack 3 Hints (130 Xu -> +3 Hints)
            int hints0 = econ.HintBalance;
            int coins0 = econ.Coins;
            Assert.IsTrue(econ.TryBuyHintPack3WithCoins());
            Assert.AreEqual(coins0 - 130, econ.Coins);
            Assert.AreEqual(hints0 + 3, econ.HintBalance);

            // 3. Strict 5/5 Daily Hint Rewarded Video Cap
            for (int i = 0; i < 5; i++)
            {
                Assert.IsTrue(econ.CanWatchHintAd(day1.AddMinutes(i)));
                Assert.IsTrue(econ.TryClaimHintAdReward(day1.AddMinutes(i)));
            }
            Assert.AreEqual(5, econ.GetDailyHintAdsUsed(day1.AddHours(1)));
            Assert.IsFalse(econ.CanWatchHintAd(day1.AddHours(1)));
            Assert.IsFalse(econ.TryClaimHintAdReward(day1.AddHours(1))); // 6th blocked!

            // Next UTC day resets cleanly to 0/5!
            var day2 = day1.AddDays(1);
            Assert.IsTrue(econ.CanWatchHintAd(day2));
            Assert.AreEqual(0, econ.GetDailyHintAdsUsed(day2));
        }

        [Test]
        public void Full35Levels_DifficultyCurve_RampsSmoothlyAcrossAll5Chapters()
        {
            var catalogAsset = AssetDatabase.LoadAssetAtPath<LevelCatalogConfig>("Assets/Bento/Content/Configs/LevelCatalogConfig.asset");
            var eval = new DifficultyEvaluator();
            var chapterAvg = new List<double>();

            for (int c = 0; c < catalogAsset.Chapters.Count; c++)
            {
                var ch = catalogAsset.Chapters[c];
                if (ch.IsComingSoon || ch.LevelJsonAssets.Count == 0) continue;
                double sum = 0;
                for (int i = 0; i < ch.LevelJsonAssets.Count; i++)
                {
                    var lvl = LevelJsonCodec.FromJson(ch.LevelJsonAssets[i].text);
                    var rep = eval.Evaluate(lvl, timeBudgetMs: 1500);
                    sum += rep.DifficultyScore;
                }
                chapterAvg.Add(sum / ch.LevelJsonAssets.Count);
            }

            // Average calibrated difficulty must strictly rise from Tutorial -> Hinoki -> Sakura -> Bamboo -> Master
            Assert.AreEqual(5, chapterAvg.Count);
            Assert.Less(chapterAvg[0], chapterAvg[1], "Ch1 Hinoki must be harder than Tutorial");
            Assert.Less(chapterAvg[1], chapterAvg[2], "Ch2 Sakura must be harder than Ch1 Hinoki");
            Assert.Less(chapterAvg[2], chapterAvg[3], "Ch3 Bamboo must be harder than Ch2 Sakura");
            Assert.Less(chapterAvg[3], chapterAvg[4], "Ch4 Master must be harder than Ch3 Bamboo");
        }

        [Test]
        public void EnglishOnly_GlobalLevelNumbering_AndSettingsDoNotRebuildMenu()
        {
            Assert.AreEqual("en", Bento.Runtime.UI.BentoLoc.CurrentLanguage);
            Assert.IsFalse(Bento.Runtime.UI.BentoLoc.IsVietnamese);
            Assert.AreEqual("en", Bento.Runtime.UI.BentoLoc.ToggleLanguage());
            Assert.AreEqual("Level 1", Bento.Runtime.UI.BentoLoc.GlobalLevelLabel(0));
            Assert.AreEqual("Level 35", Bento.Runtime.UI.BentoLoc.GlobalLevelLabel(34));

            var catalogAsset = AssetDatabase.LoadAssetAtPath<LevelCatalogConfig>("Assets/Bento/Content/Configs/LevelCatalogConfig.asset");
            var catalog = new LevelCatalog(catalogAsset);
            var prog = new ProgressionService(_save, catalog, _repo);
            int progressionEventCount = 0;
            prog.OnProgressionChanged += () => progressionEventCount++;

            _save.Settings.SfxVolume = 0.42f;
            _save.Settings.MusicVolume = 0.35f;
            prog.PersistSettings();

            Assert.AreEqual(0, progressionEventCount, "PersistSettings MUST NOT fire OnProgressionChanged (prevents Menu level tile flicker on slider drag!)");
            var reloaded = _repo.Load();
            Assert.AreEqual(0.42f, reloaded.Data.Settings.SfxVolume, 0.001f);
            Assert.AreEqual(0.35f, reloaded.Data.Settings.MusicVolume, 0.001f);
        }

        [Test]
        public void Achievements_ProgressClaim_AndNoDuplicateClaim()
        {
            var catalogAsset = AssetDatabase.LoadAssetAtPath<LevelCatalogConfig>("Assets/Bento/Content/Configs/LevelCatalogConfig.asset");
            var themeCfg = AssetDatabase.LoadAssetAtPath<ChapterThemeConfig>("Assets/Bento/Content/Configs/ChapterThemeConfig.asset");
            var catalog = new LevelCatalog(catalogAsset);
            var prog = new ProgressionService(_save, catalog, _repo);
            var econ = new EconomyService(_save, _repo, _shopCatalog, themeCfg);
            var ach = new AchievementService(_save, _repo, prog, econ);

            Assert.AreEqual(0, ach.GetClaimableCount());
            prog.RecordLevelCompletedWithStars("TUT_01", 2, 2, 0, 5f, 0);
            Assert.AreEqual(1, ach.GetClaimableCount());

            int beforeCoins = econ.Coins;
            Assert.IsTrue(ach.TryClaim("first_bento", out int reward));
            Assert.AreEqual(30, reward);
            Assert.AreEqual(beforeCoins + 30, econ.Coins);
            Assert.AreEqual(0, ach.GetClaimableCount());
            Assert.IsFalse(ach.TryClaim("first_bento", out _), "Cannot claim the same achievement twice");

            var reloaded = _repo.Load();
            Assert.Contains("first_bento", reloaded.Data.ClaimedAchievementIds);
        }

        [Test]
        public void AudioLibrary_HasBgmAndAll12SfxClips()
        {
            var lib = AssetDatabase.LoadAssetAtPath<Bento.Runtime.Feedback.AudioLibraryConfig>("Assets/Bento/Content/Configs/AudioLibraryConfig.asset");
            Assert.NotNull(lib, "AudioLibraryConfig.asset must exist");
            Assert.NotNull(lib.BgmMain, "BgmMain must be assigned");
            Assert.NotNull(lib.SfxPickup);
            Assert.NotNull(lib.SfxPlacePop);
            Assert.NotNull(lib.SfxRotate);
            Assert.NotNull(lib.SfxBlocked);
            Assert.NotNull(lib.SfxUndo);
            Assert.NotNull(lib.SfxWin);
            Assert.NotNull(lib.SfxUiClick);
            Assert.NotNull(lib.SfxPopupOpen);
            Assert.NotNull(lib.SfxCoinTick);
            Assert.NotNull(lib.SfxPurchaseSuccess);
            Assert.NotNull(lib.SfxBoxUnlock);
            Assert.NotNull(lib.SfxStarPop);
        }

        [Test]
        public void ChPlayCompliance_AndroidBuildSettings_AndAdAudioSuspension()
        {
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            Assert.IsTrue(EditorUserBuildSettings.buildAppBundle, "Google Play requires Android App Bundle (.aab)");
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(android), "Google Play requires IL2CPP");
            Assert.IsTrue((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) != 0, "Google Play requires 64-bit ARM64");
            Assert.GreaterOrEqual((int)PlayerSettings.Android.minSdkVersion, 24);
            Assert.AreEqual(UIOrientation.Portrait, PlayerSettings.defaultInterfaceOrientation);

            var shopCfg = AssetDatabase.LoadAssetAtPath<ShopCatalogConfig>("Assets/Bento/Content/Configs/ShopCatalogConfig.asset");
            Assert.NotNull(shopCfg);
            foreach (var it in shopCfg.IapItems)
                Assert.IsFalse(it.FallbackPriceLabel.Contains("đ"), $"IAP price must be English USD fallback, got '{it.FallbackPriceLabel}'");

            var go = new GameObject("TempAudioTest");
            try
            {
                var audio = go.AddComponent<Bento.Runtime.Feedback.AudioService>();
                var lib = AssetDatabase.LoadAssetAtPath<Bento.Runtime.Feedback.AudioLibraryConfig>("Assets/Bento/Content/Configs/AudioLibraryConfig.asset");
                audio.Initialize(lib, 0.8f, 0.6f);
                Assert.IsFalse(audio.IsAdSuspended);
                audio.SetAdAudioSuspended(true);
                Assert.IsTrue(audio.IsAdSuspended);
                audio.SetAdAudioSuspended(false);
                Assert.IsFalse(audio.IsAdSuspended);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
