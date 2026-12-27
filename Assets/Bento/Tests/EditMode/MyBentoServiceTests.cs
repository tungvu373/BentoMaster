using System;
using System.Collections.Generic;
using System.IO;
using Bento.Persistence;
using Bento.Runtime.Monetization;
using Bento.Runtime.MyBento;
using Bento.Runtime.Progression;
using Bento.Runtime.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace Bento.Tests.EditMode
{
    public sealed class MyBentoServiceTests
    {
        private string _tempDir;
        private string _saveFile;
        private BentoDecorCatalogConfig _catalog;
        private ChapterThemeConfig _themes;
        private ShopCatalogConfig _shopCatalog;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "BentoMyBentoTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
            _saveFile = Path.Combine(_tempDir, "save.json");

            _catalog = ScriptableObject.CreateInstance<BentoDecorCatalogConfig>();
            _catalog.Items = new List<BentoDecorItemDef>
            {
                new BentoDecorItemDef { ItemId = "food_onigiri", DisplayName = "Onigiri", Category = BentoDecorCategory.Food, UnlockType = BentoDecorUnlockType.Starter, AllowRimPlacement = false },
                new BentoDecorItemDef { ItemId = "decor_sakura", DisplayName = "Sakura", Category = BentoDecorCategory.Decor, UnlockType = BentoDecorUnlockType.Starter, AllowRimPlacement = true },
                new BentoDecorItemDef { ItemId = "food_tomato", DisplayName = "Tomato", Category = BentoDecorCategory.Food, UnlockType = BentoDecorUnlockType.LevelMilestone, RequiredCompletedLevels = 3, AllowRimPlacement = false },
                new BentoDecorItemDef { ItemId = "food_ikura", DisplayName = "Ikura", Category = BentoDecorCategory.Food, UnlockType = BentoDecorUnlockType.Coins, CoinPrice = 80, AllowRimPlacement = false },
                new BentoDecorItemDef { ItemId = "decor_mizuhiki_bow", DisplayName = "Bow", Category = BentoDecorCategory.Decor, UnlockType = BentoDecorUnlockType.Coins, CoinPrice = 120, AllowRimPlacement = true }
            };
            _catalog.StarterLayout = new List<BentoStarterSlot>
            {
                new BentoStarterSlot { ItemId = "food_onigiri", NormX = -0.2f, NormY = 0.1f, RotationDeg = -5f, Scale = 1.05f, SortOrder = 0 },
                new BentoStarterSlot { ItemId = "decor_sakura", NormX = 0.42f, NormY = -0.42f, RotationDeg = 12f, Scale = 0.95f, SortOrder = 1 }
            };

            _themes = ScriptableObject.CreateInstance<ChapterThemeConfig>();
            _themes.Themes = new List<BoxThemeEntry>
            {
                new BoxThemeEntry { ThemeId = "ch1_hinoki", DisplayName = "Hinoki", DefaultUnlocked = true, CoinPrice = 0 },
                new BoxThemeEntry { ThemeId = "ch2_sakura", DisplayName = "Sakura", DefaultUnlocked = false, CoinPrice = 150 }
            };

            _shopCatalog = ScriptableObject.CreateInstance<ShopCatalogConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_catalog != null) UnityEngine.Object.DestroyImmediate(_catalog);
            if (_themes != null) UnityEngine.Object.DestroyImmediate(_themes);
            if (_shopCatalog != null) UnityEngine.Object.DestroyImmediate(_shopCatalog);
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }

        private (AtomicJsonSaveRepository repo, PlayerSaveData save, EconomyService eco, ProgressionService prog, MyBentoService svc) CreateStack(int completedLevels = 0, int coins = 200)
        {
            var repo = new AtomicJsonSaveRepository(_saveFile);
            var load = repo.Load();
            var save = load.Data;
            if (load.Source == SaveLoadSource.FreshDefault)
            {
                save.Wallet.Coins = coins;
                for (int i = 0; i < completedLevels; i++)
                {
                    string id = $"LVL_{i + 1}";
                    save.CompletedLevels[id] = new LevelCompletionRecord { LevelId = id, BestStars = 3, BestMoves = 2 };
                }
                save.TotalLevelsCompleted = completedLevels;
                repo.Save(save);
            }

            var lvlCatalog = new LevelCatalog(null);
            var prog = new ProgressionService(save, lvlCatalog, repo);
            var eco = new EconomyService(save, repo, _shopCatalog, _themes);
            var svc = new MyBentoService(save, repo, _catalog, prog, eco, _themes);
            return (repo, save, eco, prog, svc);
        }

        [Test]
        public void StarterLayout_InitializesOnce_AndPersistsCustomEditsAcrossFullDiskReload()
        {
            var stack1 = CreateStack(completedLevels: 0, coins: 200);
            Assert.IsTrue(stack1.save.MyBento.InitializedStarter);
            Assert.AreEqual(2, stack1.svc.GetLayoutSnapshot().Count);
            Assert.AreEqual(0, stack1.svc.GetUnseenUnlockCount());

            // Player customizes layout with duplicates, rotation, flip, scale, and rim placement
            var custom = new List<MyBentoItemPlacement>
            {
                new MyBentoItemPlacement { ItemId = "food_onigiri", NormX = 0.15f, NormY = -0.22f, RotationDeg = 30f, Scale = 1.25f, FlipX = true, SortOrder = 0 },
                new MyBentoItemPlacement { ItemId = "food_onigiri", NormX = -0.25f, NormY = 0.18f, RotationDeg = -15f, Scale = 0.85f, FlipX = false, SortOrder = 1 },
                new MyBentoItemPlacement { ItemId = "decor_sakura", NormX = 0.48f, NormY = 0.46f, RotationDeg = 45f, Scale = 1.1f, FlipX = false, SortOrder = 2 }
            };
            Assert.IsTrue(stack1.svc.SaveLayout("ch1_hinoki", custom));

            // Full restart: brand-new repository and service loading strictly from disk!
            var stack2 = CreateStack();
            var reloaded = stack2.svc.GetLayoutSnapshot();
            Assert.AreEqual(3, reloaded.Count);
            Assert.AreEqual("food_onigiri", reloaded[0].ItemId);
            Assert.AreEqual(0.15f, reloaded[0].NormX, 0.001f);
            Assert.AreEqual(-0.22f, reloaded[0].NormY, 0.001f);
            Assert.AreEqual(30f, reloaded[0].RotationDeg, 0.001f);
            Assert.AreEqual(1.25f, reloaded[0].Scale, 0.001f);
            Assert.IsTrue(reloaded[0].FlipX);
            Assert.AreEqual(0.48f, reloaded[2].NormX, 0.001f);
        }

        [Test]
        public void CorruptPrimarySave_RecoversPreviousMyBentoEditsFromBackup()
        {
            var stack1 = CreateStack(completedLevels: 0, coins: 200);
            Assert.IsTrue(stack1.svc.SaveLayout("ch1_hinoki", new List<MyBentoItemPlacement>
            {
                new MyBentoItemPlacement { ItemId = "food_onigiri", NormX = 0.12f, NormY = 0.14f, RotationDeg = 15f, Scale = 1.1f }
            }));
            // Second edit triggers File.Replace updating .bak with the first edit!
            Assert.IsTrue(stack1.svc.SaveLayout("ch1_hinoki", new List<MyBentoItemPlacement>
            {
                new MyBentoItemPlacement { ItemId = "decor_sakura", NormX = -0.4f, NormY = 0.4f, RotationDeg = -30f, Scale = 1.0f }
            }));

            // Corrupt primary file abruptly (simulated power loss)
            File.WriteAllText(_saveFile, "{CORRUPTED_JSON");

            var repo2 = new AtomicJsonSaveRepository(_saveFile);
            var loaded = repo2.Load();
            Assert.AreEqual(SaveLoadSource.BackupRecovered, loaded.Source);
            Assert.AreEqual(1, loaded.Data.MyBento.Items.Count);
            Assert.AreEqual("food_onigiri", loaded.Data.MyBento.Items[0].ItemId);
        }

        [Test]
        public void SaveLayout_EnforcesMax20Cap_ClampsInteriorVsRimAndScale_AndSanitizesNaN()
        {
            var stack = CreateStack(completedLevels: 0, coins: 200);
            var bloated = new List<MyBentoItemPlacement>();
            for (int i = 0; i < 28; i++)
            {
                bloated.Add(new MyBentoItemPlacement
                {
                    ItemId = i % 2 == 0 ? "food_onigiri" : "decor_sakura",
                    NormX = i == 0 ? float.NaN : 9.9f,
                    NormY = -9.9f,
                    Scale = i == 0 ? 50f : 0.1f,
                    RotationDeg = 405f
                });
            }

            Assert.IsTrue(stack.svc.SaveLayout("ch1_hinoki", bloated));
            var saved = stack.svc.GetLayoutSnapshot();
            Assert.AreEqual(MyBentoService.MaxPlacedItems, saved.Count);
            Assert.AreEqual(0f, saved[0].NormX, 0.001f); // NaN sanitized
            Assert.AreEqual(MyBentoService.MaxScale, saved[0].Scale, 0.001f);
            Assert.AreEqual(MyBentoService.RimClamp, saved[1].NormX, 0.001f); // Rim decor clamped to RimClamp
            Assert.AreEqual(-MyBentoService.InteriorClamp, saved[2].NormY, 0.001f); // Interior food clamped tighter
            Assert.AreEqual(MyBentoService.MinScale, saved[1].Scale, 0.001f);
            Assert.AreEqual(45f, saved[0].RotationDeg, 0.001f);
        }

        [Test]
        public void MilestoneAndCoinUnlocks_GatePlacement_DeductAtomically_AndDriveRedDot()
        {
            var stack = CreateStack(completedLevels: 3, coins: 100);

            // Milestone item (3 levels) is unlocked and surfaces as 1 unseen notification!
            Assert.IsTrue(stack.svc.IsItemUnlocked("food_tomato"));
            Assert.IsFalse(stack.svc.IsItemUnlocked("food_ikura"));
            Assert.AreEqual(1, stack.svc.GetUnseenUnlockCount());

            stack.svc.MarkAllUnlocksSeen();
            Assert.AreEqual(0, stack.svc.GetUnseenUnlockCount());

            // Cannot afford 120-coin bow with 100 coins
            Assert.IsFalse(stack.svc.TryBuyDecorItem("decor_mizuhiki_bow"));
            Assert.AreEqual(100, stack.eco.Coins);

            // Can afford 80-coin ikura -> atomic coin deduct + ownership persisted
            Assert.IsTrue(stack.svc.TryBuyDecorItem("food_ikura"));
            Assert.AreEqual(20, stack.eco.Coins);
            Assert.IsTrue(stack.svc.IsItemUnlocked("food_ikura"));

            // Reload from disk verifies both remaining coins & owned decor survived!
            var reloaded = CreateStack();
            Assert.AreEqual(20, reloaded.eco.Coins);
            Assert.IsTrue(reloaded.svc.IsItemUnlocked("food_ikura"));
            Assert.AreEqual(0, reloaded.svc.GetUnseenUnlockCount());
        }

        [Test]
        public void BoxTheme_IndependentOfAutoChapterTheme_AndValidatesShopOwnership()
        {
            var stack = CreateStack(completedLevels: 0, coins: 300);
            Assert.AreEqual("", stack.eco.EquippedThemeId); // Shop is on Auto Chapter Theme

            // Unowned ch2_sakura is rejected
            stack.svc.SaveLayout("ch2_sakura", stack.svc.GetLayoutSnapshot());
            Assert.AreEqual("ch1_hinoki", stack.svc.GetEffectiveBoxThemeId());

            // Buy ch2_sakura in Shop -> triggers unseen Red Dot on My Bento!
            Assert.IsTrue(stack.eco.TryBuyThemeWithCoins("ch2_sakura", 150));
            Assert.AreEqual(1, stack.svc.GetUnseenUnlockCount());

            // Player sets My Bento box to ch2_sakura while Gameplay stays Auto Chapter Theme
            Assert.IsTrue(stack.svc.SaveLayout("ch2_sakura", stack.svc.GetLayoutSnapshot()));
            Assert.AreEqual("ch2_sakura", stack.svc.GetEffectiveBoxThemeId());

            // Reload from disk confirms independent box choice persists
            var reloaded = CreateStack();
            Assert.AreEqual("ch2_sakura", reloaded.svc.GetEffectiveBoxThemeId());
        }
    }
}
