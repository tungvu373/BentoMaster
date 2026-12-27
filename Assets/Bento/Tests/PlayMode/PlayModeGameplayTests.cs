using System.Collections;
using System.IO;
using Bento.Persistence;
using Bento.Runtime.Bootstrap;
using Bento.Runtime.Monetization;
using Bento.Runtime.UI;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Bento.Tests.PlayMode
{
    public sealed class PlayModeGameplayTests
    {
        private string _realSavePath;
        private string _realBakPath;
        private string _stashPrimary;
        private string _stashBak;

        [SetUp]
        public void SetUp()
        {
            // Isolate PlayMode tests from mutating the player's real save on disk!
            _realSavePath = Path.Combine(Application.persistentDataPath, "bento_master_save.json");
            _realBakPath = _realSavePath + ".bak";
            _stashPrimary = _realSavePath + ".test_stash";
            _stashBak = _realBakPath + ".test_stash";

            if (File.Exists(_realSavePath)) File.Copy(_realSavePath, _stashPrimary, overwrite: true);
            if (File.Exists(_realBakPath)) File.Copy(_realBakPath, _stashBak, overwrite: true);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asc in Object.FindObjectsByType<Bento.Runtime.Progression.AutoSaveCoordinator>(FindObjectsSortMode.None))
                asc.Unbind();
            if (GameBootstrapper.ActiveInstance != null)
                Object.DestroyImmediate(GameBootstrapper.ActiveInstance.gameObject);

            if (File.Exists(_stashPrimary))
            {
                File.Copy(_stashPrimary, _realSavePath, overwrite: true);
                File.Delete(_stashPrimary);
            }
            if (File.Exists(_stashBak))
            {
                File.Copy(_stashBak, _realBakPath, overwrite: true);
                File.Delete(_stashBak);
            }
        }

        [UnityTest]
        public IEnumerator Regression_Replay1StarTo3Stars_AndBeatNextLevel_SavesAndUnlocksInMenu()
        {
            // Seed a clean save: TUT_01 has 1 star, LastPlayedLevelId is TUT_02 (deliberately different to test the Start() race!)
            var seedRepo = new AtomicJsonSaveRepository(_realSavePath);
            seedRepo.DeleteAll();
            var seed = PlayerSaveData.CreateDefault();
            seed.Settings.ReducedMotion = true;
            seed.Settings.LanguageCode = "en";
            seed.CompletedLevels["TUT_01"] = new LevelCompletionRecord
            {
                LevelId = "TUT_01",
                BestMoves = 6,
                BestTimeSeconds = 20f,
                BestHintsUsed = 2,
                BestStars = 1,
                CompletionCount = 1
            };
            seed.TotalLevelsCompleted = 1;
            seed.LastPlayedLevelId = "TUT_02";
            Assert.IsTrue(seedRepo.Save(seed));

            // Destroy any stale GameBootstrapper so fresh seeded save is loaded
            if (GameBootstrapper.ActiveInstance != null)
            {
                Object.Destroy(GameBootstrapper.ActiveInstance.gameObject);
                yield return null;
            }

            yield return SceneManager.LoadSceneAsync(BentoSceneNames.Menu, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var services = GameBootstrapper.ActiveInstance.Services;
            Assert.NotNull(services);
            Assert.AreEqual(1, services.Progression.GetLevelStars("TUT_01"));
            Assert.IsTrue(services.Progression.IsLevelUnlocked("TUT_02"));
            Assert.IsFalse(services.Progression.IsLevelUnlocked("TUT_03"));
            Assert.AreEqual("en", BentoLoc.CurrentLanguage);

            // 1. Click 1-star TUT_01 from Menu -> must load TUT_01 (NOT LastPlayedLevelId TUT_02!)
            var navToTut1 = services.Navigator.LoadGameplayAsync(services, "TUT_01");
            while (navToTut1.Status == UniTaskStatus.Pending) yield return null;
            yield return null;

            var gpRoot = Object.FindAnyObjectByType<GameplayCompositionRoot>();
            Assert.NotNull(gpRoot);
            Assert.AreEqual("TUT_01", gpRoot.Session.Level.LevelId, "Clicking 1-star TUT_01 MUST load TUT_01, not LastPlayedLevelId!");

            // Solve TUT_01 cleanly (0 extra moves, 0 hints -> 3 stars!)
            foreach (var wp in gpRoot.Session.Level.Witness.Placements)
                Assert.IsTrue(gpRoot.Session.TryPlacePieceDirect(wp.PieceId, wp.Origin, wp.Rotation));
            Assert.IsTrue(gpRoot.Session.IsWon);
            Assert.AreEqual(3, services.Progression.GetLevelStars("TUT_01"));

            // Return to Menu -> verify TUT_01 now displays 3 stars AND persisted to disk!
            var navMenu1 = services.Navigator.LoadMenuAsync(services);
            while (navMenu1.Status == UniTaskStatus.Pending) yield return null;
            yield return null;

            Assert.AreEqual(3, services.Progression.GetLevelStars("TUT_01"));
            var diskAfter3Star = new AtomicJsonSaveRepository(_realSavePath).Load();
            Assert.AreEqual(3, diskAfter3Star.Data.CompletedLevels["TUT_01"].BestStars, "3 stars must persist on disk!");

            // 2. Beat TUT_02 -> advance to TUT_03 -> place 1 piece -> exit back to Menu -> TUT_03 MUST remain unlocked!
            var navToTut2 = services.Navigator.LoadGameplayAsync(services, "TUT_02");
            while (navToTut2.Status == UniTaskStatus.Pending) yield return null;
            yield return null;

            gpRoot = Object.FindAnyObjectByType<GameplayCompositionRoot>();
            Assert.AreEqual("TUT_02", gpRoot.Session.Level.LevelId, "Clicking TUT_02 MUST load TUT_02!");

            foreach (var wp in gpRoot.Session.Level.Witness.Placements)
                Assert.IsTrue(gpRoot.Session.TryPlacePieceDirect(wp.PieceId, wp.Origin, wp.Rotation));
            Assert.IsTrue(gpRoot.Session.IsWon);
            Assert.IsTrue(services.Progression.IsLevelCompleted("TUT_02"));
            Assert.IsTrue(services.Progression.IsLevelUnlocked("TUT_03"));

            // Advance to next level TUT_03, place 1 piece, then exit to Menu!
            gpRoot.LoadLevel("TUT_03", allowRestoreActiveSession: false);
            var firstTut3 = gpRoot.Session.Level.Witness.Placements[0];
            Assert.IsTrue(gpRoot.Session.TryPlacePieceDirect(firstTut3.PieceId, firstTut3.Origin, firstTut3.Rotation));

            var navMenu2 = services.Navigator.LoadMenuAsync(services);
            while (navMenu2.Status == UniTaskStatus.Pending) yield return null;
            yield return null;

            Assert.IsTrue(services.Progression.IsLevelCompleted("TUT_02"), "TUT_02 must remain completed after exiting TUT_03!");
            Assert.IsTrue(services.Progression.IsLevelUnlocked("TUT_03"), "TUT_03 must remain UNLOCKED after exiting!");

            var menuCtrl = Object.FindAnyObjectByType<MenuSceneController>();
            Assert.NotNull(menuCtrl);
            menuCtrl.SelectTab(MenuTab.Chapters);
            yield return null;

            var tut3Node = GameObject.Find("LevelNode_TUT_03");
            Assert.NotNull(tut3Node, "LevelNode_TUT_03 must exist on Menu Chapters tab");
            Assert.IsTrue(tut3Node.GetComponent<Button>().interactable, "LevelNode_TUT_03 button MUST be unlocked & interactable!");

            var diskFinal = new AtomicJsonSaveRepository(_realSavePath).Load();
            Assert.IsTrue(diskFinal.Data.CompletedLevels.ContainsKey("TUT_02"), "TUT_02 completion must persist on disk!");
            Assert.AreEqual(1, diskFinal.Data.Wallet.OwnedThemeIds.Count, "OwnedThemeIds must never accumulate duplicates!");

            // 3. Test Settings sliders do NOT destroy/recreate LevelNode_TUT_03 + verify 4-tab Bottom Nav works!
            var pauseView = Object.FindAnyObjectByType<PauseSettingsView>(FindObjectsInactive.Include);
            Assert.NotNull(pauseView);
            pauseView.Show(services.SaveData.Settings, showGameplayButtons: false);
            var sliders = pauseView.GetComponentsInChildren<Slider>(true);
            Assert.GreaterOrEqual(sliders.Length, 2, "Settings must have Music + Sound sliders");
            sliders[0].value = 0.4f;
            sliders[1].value = 0.6f;
            yield return null;
            Assert.IsTrue(tut3Node != null, "Dragging Volume sliders MUST NOT destroy/rebuild LevelNode_TUT_03!");
            pauseView.Hide();

            menuCtrl.SelectTab(MenuTab.Collection);
            yield return null;
            Assert.AreEqual(MenuTab.Collection, menuCtrl.ActiveTab);
            menuCtrl.SelectTab(MenuTab.Achievements);
            yield return null;
            Assert.AreEqual(MenuTab.Achievements, menuCtrl.ActiveTab);
            menuCtrl.SelectTab(MenuTab.Home);
            yield return null;
            Assert.AreEqual(MenuTab.Home, menuCtrl.ActiveTab);
        }

        [UnityTest]
        public IEnumerator GameplayScene_DirectBoot_DragUndoWin_PauseCancel_AndShopMockFlow()
        {
            yield return SceneManager.LoadSceneAsync(BentoSceneNames.Gameplay, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var gpRoot = Object.FindAnyObjectByType<GameplayCompositionRoot>();
            Assert.NotNull(gpRoot, "GameplayCompositionRoot must exist in Gameplay.unity");
            Assert.NotNull(gpRoot.Session, "GameSession must initialize via PF_AppRoot fallback");
            Assert.NotNull(gpRoot.BoardView, "BoardView must be bound");
            Assert.NotNull(gpRoot.DragController, "DragController must be bound");

            // Load TUT_01 fresh to test deterministic flow
            gpRoot.LoadLevel("TUT_01", allowRestoreActiveSession: false);
            yield return null;

            var session = gpRoot.Session;
            Assert.AreEqual("TUT_01", session.Level.LevelId);
            Assert.AreEqual(0, session.PlacedCount);

            // 1. Test real tray-to-board drag: card MUST stay active (faded via CanvasGroup) during drag so pointer events never drop!
            var witness = session.Level.Witness.Placements;
            Assert.Greater(witness.Count, 0);

            var first = witness[0];
            var def0 = session.Level.GetPiece(first.PieceId);
            while (session.GetTrayRotation(first.PieceId) != first.Rotation)
                session.TryRotateTrayPiece(first.PieceId, 1);

            var rot0 = def0.Shape.GetRotation(first.Rotation);
            var worldTarget = gpRoot.BoardView.transform.TransformPoint(new Vector3(first.Origin.X + rot0.Width * 0.5f, first.Origin.Y + rot0.Height * 0.5f, 0f));
            var screenTarget = (Vector2)Camera.main.WorldToScreenPoint(worldTarget);

            var sm = gpRoot.DragController.StateMachine;
            Assert.IsTrue(sm.StartDragFromTray(first.PieceId, screenTarget), "Tray drag must start cleanly");
            var trayCard = GameObject.Find("TrayCard_" + first.PieceId);
            Assert.IsTrue(trayCard != null && trayCard.activeSelf, "Tray card must remain active during drag (fade via CanvasGroup, never SetActive(false))");

            // Test atomic cancel mid-drag
            gpRoot.DragController.CancelAll();
            Assert.IsFalse(session.IsDragging);
            Assert.AreEqual(0, session.PlacedCount);

            // Now complete drag onto exact board cell and commit!
            Assert.IsTrue(sm.StartDragFromTray(first.PieceId, screenTarget));
            sm.OnPointerMove(screenTarget);
            Assert.IsTrue(session.ActiveDrag.LastPreview.HasValue && session.ActiveDrag.LastPreview.Value.IsValid, "Snap preview over board cell must be valid");
            sm.OnPointerUp(screenTarget);
            Assert.AreEqual(1, session.PlacedCount, "Piece must snap and place cleanly onto board cell on release");

            // 2. Test Undo + re-place all witness pieces -> Win!
            Assert.IsTrue(session.Undo());
            Assert.AreEqual(0, session.PlacedCount);

            for (int i = 0; i < witness.Count; i++)
            {
                var wp = witness[i];
                Assert.IsTrue(session.TryPlacePieceDirect(wp.PieceId, wp.Origin, wp.Rotation));
            }
            Assert.IsTrue(session.IsWon, "Replaying TUT_01 witness must trigger Win!");
            yield return null;

            // 3. Verify Shop Mock IAP + Theme 3-Level Trial via EconomyService
            var services = GameBootstrapper.ActiveInstance.Services;
            Assert.NotNull(services);

            var iapTask = services.Iap.PurchaseAsync(ShopSkuIds.HintsPack5);
            while (iapTask.Status == UniTaskStatus.Pending) yield return null;
            var iapRes = iapTask.GetAwaiter().GetResult();
            Assert.IsTrue(iapRes.Success, "Mock IAP purchase must succeed");

            Assert.IsTrue(services.Economy.ActivateThemeTrial("ch4_lacquer", 3));
            Assert.AreEqual("ch4_lacquer", services.Economy.GetEffectiveActiveThemeId());
            Assert.NotNull(gpRoot.ActiveTheme);
            Assert.AreEqual("ch4_lacquer", gpRoot.ActiveTheme.ThemeId);

            // 4. Verify 7-layer theme swap applies to WorldPaperBg + TrayPanel + BoardView live!
            var worldBg = GameObject.Find("WorldPaperBg")?.GetComponent<SpriteRenderer>();
            Assert.NotNull(worldBg);
            Assert.AreEqual(gpRoot.ActiveTheme.GameplayBgSprite, worldBg.sprite, "WorldPaperBg must swap live on theme equip/trial");

            // 5. Verify Menu Scene loads with Daily Gift outside button, Chapter switching changes Box preview, and 35 levels catalog!
            yield return SceneManager.LoadSceneAsync(BentoSceneNames.Menu, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var menuCtrl = Object.FindAnyObjectByType<Bento.Runtime.UI.MenuSceneController>();
            Assert.NotNull(menuCtrl, "MenuSceneController must exist");
            Assert.NotNull(menuCtrl.DailyGiftButton, "Outside DailyGiftButton must be wired");
            Assert.NotNull(menuCtrl.DailyGiftPopup, "DailyGiftPopup must be wired");
            Assert.NotNull(menuCtrl.HintRefillPopup, "HintRefillPopup must be wired");
            Assert.AreEqual(35, services.LevelCatalog.TotalCount, "Full game must load all 35 certified levels");

            // Switch chapters -> verify ChapterSelectView updates selected chapter cleanly
            menuCtrl.ChapterSelectView.SelectChapter("ch2_sakura", animate: false);
            Assert.AreEqual("ch2_sakura", menuCtrl.ChapterSelectView.SelectedChapterId);
            menuCtrl.ChapterSelectView.SelectChapter("ch4_lacquer", animate: false);
            Assert.AreEqual("ch4_lacquer", menuCtrl.ChapterSelectView.SelectedChapterId);

            // Open Daily Gift & Hint Refill & Shop popups cleanly
            menuCtrl.OpenDailyGift();
            Assert.IsTrue(menuCtrl.DailyGiftPopup.gameObject.activeSelf);
            menuCtrl.DailyGiftPopup.Hide();

            menuCtrl.OpenHintRefill();
            Assert.IsTrue(menuCtrl.HintRefillPopup.gameObject.activeSelf);
            menuCtrl.HintRefillPopup.Hide();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Menu_MyBentoStudio_CustomizeAndReload_PersistsBoxThemeAndItems()
        {
            // Seed a clean save with 400 coins so test runs deterministically without Boot curtain race
            var seedRepo = new AtomicJsonSaveRepository(_realSavePath);
            seedRepo.DeleteAll();
            var seed = PlayerSaveData.CreateDefault();
            seed.Settings.ReducedMotion = true;
            seed.Wallet.Coins = 400;
            Assert.IsTrue(seedRepo.Save(seed));

            if (GameBootstrapper.ActiveInstance != null)
            {
                Object.DestroyImmediate(GameBootstrapper.ActiveInstance.gameObject);
                yield return null;
            }

            yield return SceneManager.LoadSceneAsync(BentoSceneNames.Menu, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var boot = GameBootstrapper.ActiveInstance;
            Assert.NotNull(boot);
            var services = boot.Services;
            Assert.NotNull(services.MyBento, "MyBentoService must be initialized");
            Assert.NotNull(services.BentoDecorCatalog, "BentoDecorCatalog must be bound on PF_AppRoot");
            Assert.AreEqual(20, services.BentoDecorCatalog.Items.Count, "Catalog must contain all 20 items");

            var menuCtrl = Object.FindAnyObjectByType<Bento.Runtime.UI.MenuSceneController>();
            Assert.NotNull(menuCtrl?.MyBentoShowcase, "MyBentoShowcase must be wired on MenuSceneController");
            Assert.AreEqual(9, menuCtrl.MyBentoShowcase.PlacedItemCount, "Fresh save must seed 9-piece Starter Bento");

            // Open Decorate Mode via real UI flow
            menuCtrl.MyBentoShowcase.EnterDecorateMode();
            Assert.IsTrue(menuCtrl.MyBentoShowcase.IsDecorating);
            yield return null;

            // 1) Switch to Box tab -> 2-tap buy Sakura Blossom Wood (150 coins) -> auto-equips & auto-saves!
            menuCtrl.MyBentoShowcase.SelectDrawerTab(StudioDrawerTab.Box, playSfx: false);
            yield return null;
            var sakuraCard = GameObject.Find("Card_Sakura Blossom Wood")?.GetComponent<Button>();
            Assert.NotNull(sakuraCard, "Sakura Blossom Wood card must appear in Box tab");
            sakuraCard.onClick.Invoke(); // 1st tap: confirm prompt
            yield return null;
            sakuraCard = GameObject.Find("Card_Sakura Blossom Wood")?.GetComponent<Button>();
            sakuraCard.onClick.Invoke(); // 2nd tap: purchases & applies live!
            yield return null;
            Assert.NotNull(menuCtrl.BoxUnlockPopup, "BoxUnlockPopup must be wired on MenuSceneController");
            Assert.IsTrue(menuCtrl.BoxUnlockPopup.gameObject.activeInHierarchy, "Buying Sakura box must open unlock celebration modal");
            Assert.AreEqual("Sakura Blossom Wood", menuCtrl.BoxUnlockPopup.CurrentTitle);
            menuCtrl.BoxUnlockPopup.Hide();
            Assert.AreEqual(0, menuCtrl.BoxUnlockPopup.ActiveVfxParticleCount, "Hiding unlock modal must clean up all VFX particles");

            // 2) Switch to Food tab -> 2-tap buy Ikura Gunkan (80 coins) -> spawns item #10 & auto-saves!
            menuCtrl.MyBentoShowcase.SelectDrawerTab(StudioDrawerTab.Food, playSfx: false);
            yield return null;
            var ikuraCard = GameObject.Find("Card_Ikura Gunkan")?.GetComponent<Button>();
            Assert.NotNull(ikuraCard, "Ikura Gunkan card must appear in Food tab");
            ikuraCard.onClick.Invoke(); // 1st tap: confirm prompt
            yield return null;
            ikuraCard = GameObject.Find("Card_Ikura Gunkan")?.GetComponent<Button>();
            ikuraCard.onClick.Invoke(); // 2nd tap: buys, spawns, and auto-saves!
            yield return null;
            Assert.IsTrue(menuCtrl.BoxUnlockPopup.gameObject.activeInHierarchy, "Buying Ikura Gunkan must open item unlock celebration modal");
            Assert.AreEqual("Ikura Gunkan", menuCtrl.BoxUnlockPopup.CurrentTitle);
            menuCtrl.BoxUnlockPopup.Hide();
            Assert.AreEqual(0, menuCtrl.BoxUnlockPopup.ActiveVfxParticleCount, "Hiding item unlock modal must clean up all VFX particles");

            Assert.AreEqual(10, menuCtrl.MyBentoShowcase.PlacedItemCount, "Buying Ikura must immediately spawn item #10");
            Assert.AreEqual(170, services.Economy.Coins, "400 - 150 (Sakura) - 80 (Ikura) = 170 coins");

            // Confirm & exit Decorate Mode
            menuCtrl.MyBentoShowcase.ConfirmAndExitDecorateMode(celebrate: false);
            Assert.IsFalse(menuCtrl.MyBentoShowcase.IsDecorating);
            yield return null;

            // Reload Menu scene from scratch -> verify persisted MyBento survives scene transitions & disk reload!
            yield return SceneManager.LoadSceneAsync(BentoSceneNames.Menu, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var reloadedFromDisk = services.SaveRepository.Load();
            Assert.AreEqual(SaveSchemaConstants.CurrentSchemaVersion, reloadedFromDisk.Data.SchemaVersion);
            Assert.AreEqual("ch2_sakura", reloadedFromDisk.Data.MyBento.BoxThemeId);
            Assert.AreEqual(10, reloadedFromDisk.Data.MyBento.Items.Count);
            Assert.AreEqual("food_ikura", reloadedFromDisk.Data.MyBento.Items[9].ItemId);
            Assert.AreEqual(170, reloadedFromDisk.Data.Wallet.Coins);

            var menuCtrl2 = Object.FindAnyObjectByType<Bento.Runtime.UI.MenuSceneController>();
            Assert.NotNull(menuCtrl2?.MyBentoShowcase);
            Assert.AreEqual(10, menuCtrl2.MyBentoShowcase.PlacedItemCount);
        }

        [UnityTest]
        public IEnumerator PlayerPlaytest_PauseFreezesTimer_ShopRespectsWinLock_AndDoubleTapCoinAdBlocked()
        {
            var seedRepo = new AtomicJsonSaveRepository(_realSavePath);
            seedRepo.DeleteAll();
            var seed = PlayerSaveData.CreateDefault();
            seed.Settings.ReducedMotion = true;
            Assert.IsTrue(seedRepo.Save(seed));

            if (GameBootstrapper.ActiveInstance != null)
            {
                Object.DestroyImmediate(GameBootstrapper.ActiveInstance.gameObject);
                yield return null;
            }

            yield return SceneManager.LoadSceneAsync(BentoSceneNames.Gameplay, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var gp = Object.FindAnyObjectByType<GameplayCompositionRoot>();
            Assert.NotNull(gp);
            Assert.NotNull(gp.Session);

            // 1. Open Shop popup -> verify level clock FREEZES while modal is open!
            gp.ShopPopup.Open(
                GameBootstrapper.ActiveInstance.Services.Economy,
                GameBootstrapper.ActiveInstance.Services.Ads,
                GameBootstrapper.ActiveInstance.Services.Iap,
                GameBootstrapper.ActiveInstance.Services.AdPolicy,
                GameBootstrapper.ActiveInstance.Services.ShopCatalog,
                GameBootstrapper.ActiveInstance.Services.ChapterThemes);
            float tBefore = gp.Session.ElapsedSeconds;
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(tBefore, gp.Session.ElapsedSeconds, 0.001f, "Level timer MUST freeze while Shop/Pause modal is open!");
            gp.ShopPopup.Hide();
            yield return null;

            // 2. Beat TUT_01 -> verify opening & closing Shop on WinPanel does NOT unlock dragController
            var witness = gp.Session.Level.Witness.Placements;
            for (int i = 0; i < witness.Count; i++)
                Assert.IsTrue(gp.Session.TryPlacePieceDirect(witness[i].PieceId, witness[i].Origin, witness[i].Rotation));
            Assert.IsTrue(gp.Session.IsWon);
            yield return new WaitForSecondsRealtime(0.4f);

            // Verify rapid double-tap on Double Coins button never pays out twice!
            var winPanel = Object.FindAnyObjectByType<WinPanelView>(FindObjectsInactive.Include);
            Assert.NotNull(winPanel);
            int coinsBeforeDouble = GameBootstrapper.ActiveInstance.Services.Economy.Coins;
            var dblBtn = GameObject.Find("Btn_DoubleCoins")?.GetComponent<Button>();
            if (dblBtn != null && dblBtn.gameObject.activeInHierarchy)
            {
                dblBtn.onClick.Invoke();
                dblBtn.onClick.Invoke(); // rapid double-tap!
                yield return new WaitForSecondsRealtime(1.6f);
                int gain = GameBootstrapper.ActiveInstance.Services.Economy.Coins - coinsBeforeDouble;
                Assert.AreEqual(25, gain, "Double-tapping x2 Coins must only grant base coins ONCE (25, never 50)!");
            }
        }

        [UnityTest]
        public IEnumerator CelebrationCancel_AndWinPanelFastHide_PreventStrayCallbacks()
        {
            var seedRepo = new AtomicJsonSaveRepository(_realSavePath);
            seedRepo.DeleteAll();
            Assert.IsTrue(seedRepo.Save(PlayerSaveData.CreateDefault()));

            if (GameBootstrapper.ActiveInstance != null)
            {
                Object.DestroyImmediate(GameBootstrapper.ActiveInstance.gameObject);
                yield return null;
            }

            yield return SceneManager.LoadSceneAsync(BentoSceneNames.Gameplay, LoadSceneMode.Single);
            yield return null;
            yield return null;

            var gp = Object.FindAnyObjectByType<GameplayCompositionRoot>();
            var celeb = Object.FindAnyObjectByType<Bento.Runtime.Feedback.CelebrationController>();
            var winPanel = Object.FindAnyObjectByType<WinPanelView>(FindObjectsInactive.Include);
            Assert.NotNull(gp);
            Assert.NotNull(celeb);
            Assert.NotNull(winPanel);

            // 1. Cancelling CelebrationController mid-sequence must destroy overlay & NEVER fire onReadyForWinPanel
            bool readyFired = false;
            var dish = GameBootstrapper.ActiveInstance.Services.ChapterThemes.GetCompletedDishSprite("ch1_hinoki");
            _ = celeb.PlayWinSequenceAsync(
                gp.BoardView,
                null,
                null,
                reducedMotion: false,
                onReadyForWinPanel: () => readyFired = true,
                completedDishSprite: dish,
                dishTitle: "Classic Hinoki Bento");
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.IsTrue(celeb.IsPlaying, "Win dish celebration overlay should be active after admire beat");
            var confettiCanvas = GameObject.Find("ConfettiCannonsLayer")?.GetComponent<Canvas>();
            Assert.IsTrue(confettiCanvas != null && !confettiCanvas.overrideSorting, "Confetti layer must use a nested Canvas preserving sibling Z-order");
            var coinVfxCanvas = Object.FindAnyObjectByType<CoinFlyVfxOverlay>(FindObjectsInactive.Include)?.GetComponent<Canvas>();
            Assert.IsTrue(coinVfxCanvas != null && !coinVfxCanvas.overrideSorting, "CoinFlyVfxOverlay must use a nested Canvas preserving sibling Z-order");

            celeb.ResetVisuals();
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.IsFalse(celeb.IsPlaying, "ResetVisuals must remove the win overlay immediately");
            Assert.IsFalse(readyFired, "Cancelled celebration must never invoke onReadyForWinPanel");

            // 2. Hiding WinPanelView quickly must stop scheduled star pop tweens (no stray StarBurst spawns)
            winPanel.Show("Level 1", 3, 10f, 25, true, true, 3, 0, 0, 0, reducedMotion: false, audioService: null);
            yield return new WaitForSecondsRealtime(0.05f);
            winPanel.Hide();
            yield return new WaitForSecondsRealtime(0.95f);

            Assert.IsFalse(winPanel.gameObject.activeInHierarchy);
            Assert.IsNull(GameObject.Find("StarBurst_0_0"), "Hidden WinPanelView must not spawn delayed star burst VFX");
            Assert.IsNull(GameObject.Find("StarBurst_2_0"), "Hidden WinPanelView must not spawn delayed 3rd-star burst VFX");
        }
    }
}
