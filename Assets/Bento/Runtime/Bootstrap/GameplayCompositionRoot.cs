using System;
using System.Threading;
using Bento.Core.Model;
using Bento.Core.Sessions;
using Bento.Runtime.CameraSystem;
using Bento.Runtime.Feedback;
using Bento.Runtime.Input;
using Bento.Runtime.Monetization;
using Bento.Runtime.Progression;
using Bento.Runtime.Rendering;
using Bento.Runtime.UI;
using Bento.Solver;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Bento.Runtime.Bootstrap
{
    /// <summary>
    /// Scene-lifetime Composition Root #2 (Gameplay.unity).
    /// Wires GameSession (SSOT) to 7-Layer Bento Theme rendering (Box Frame, Interior Cell, Blocked Divider,
    /// Bottom Tray, Gameplay Tablecloth BG, Closed Win Lid), DragController, SafeBoardCameraFitter,
    /// HUD, 1-3 Star Rating + Replay Persistence, Hint Refill (50/130 Coins + 5/day Video cap),
    /// Smart Unstuck, Shop, PauseSettings, and AutoSave.
    /// </summary>
    public sealed class GameplayCompositionRoot : MonoBehaviour, ISceneEntryPoint
    {
        [Header("Editor Direct-Play Fallback")]
        [SerializeField] private GameBootstrapper fallbackAppRootPrefab;

        [Header("Scene Subsystems")]
        [SerializeField] private Camera mainCamera;
        [SerializeField] private SafeBoardCameraFitter cameraFitter;
        [SerializeField] private BoardView boardView;
        [SerializeField] private DragController dragController;
        [SerializeField] private CelebrationController celebrationController;
        [SerializeField] private AutoSaveCoordinator autoSaveCoordinator;
        [SerializeField] private SpriteRenderer worldBackgroundRenderer;
        [SerializeField] private Image gameplayBackgroundImage;

        [Header("UI Views")]
        [SerializeField] private HudPresenter hudPresenter;
        [SerializeField] private TrayView trayView;
        [SerializeField] private TutorialOverlay tutorialOverlay;
        [SerializeField] private WinPanelView winPanel;
        [SerializeField] private PauseSettingsView pauseSettings;
        [SerializeField] private ShopPopupView shopPopup;
        [SerializeField] private OutOfHintsPopupView outOfHintsPopup;
        [SerializeField] private CoinFlyVfxOverlay coinFlyVfx;
        [SerializeField] private BoxUnlockPopupView boxUnlockPopup;

        private AppServices _services;
        private GameSession _session;
        private LevelCatalogEntryInfo _currentEntry;
        private BoxThemeEntry _activeTheme;
        private CancellationTokenSource _hintCts;
        private bool _initialized;
        private bool _hintBusy;
        private bool _adBusy;
        private bool _navigating;
        private bool _pendingSmartUnstuck;
        private HintResult _lastDeadEndResult;
        private int _lastWinBaseCoins;
        private int _lastWinStarBonusCoins;
        private bool _lastWinDoubled;
        private bool _interstitialCheckedForCurrentWin;

        public GameSession Session => _session;
        public BoardView BoardView => boardView;
        public DragController DragController => dragController;
        public ShopPopupView ShopPopup => shopPopup;
        public OutOfHintsPopupView OutOfHintsPopup => outOfHintsPopup;
        public CoinFlyVfxOverlay CoinFlyVfx => coinFlyVfx;
        public BoxUnlockPopupView BoxUnlockPopup => boxUnlockPopup;
        public BoxThemeEntry ActiveTheme => _activeTheme;

        public void Configure(
            GameBootstrapper appRootPrefab,
            Camera cam,
            SafeBoardCameraFitter fitter,
            BoardView board,
            DragController drag,
            CelebrationController celebration,
            AutoSaveCoordinator autoSave,
            HudPresenter hud,
            TrayView tray,
            TutorialOverlay tutorial,
            WinPanelView win,
            PauseSettingsView pause,
            ShopPopupView shop,
            OutOfHintsPopupView outOfHints,
            Image gameplayBg = null)
        {
            fallbackAppRootPrefab = appRootPrefab;
            mainCamera = cam;
            cameraFitter = fitter;
            boardView = board;
            dragController = drag;
            celebrationController = celebration;
            autoSaveCoordinator = autoSave;
            hudPresenter = hud;
            trayView = tray;
            tutorialOverlay = tutorial;
            winPanel = win;
            pauseSettings = pause;
            shopPopup = shop;
            outOfHintsPopup = outOfHints;
            if (gameplayBg != null) gameplayBackgroundImage = gameplayBg;
        }

        private void Start()
        {
            if (!_initialized)
            {
                var services = GameBootstrapper.EnsureBootstrapped(fallbackAppRootPrefab);
                // Start() can run before SceneNavigator resumes after LoadSceneAsync; always prefer PendingLevelId!
                string pendingId = services.Navigator != null ? services.Navigator.ConsumePendingLevelId() : null;
                string targetId = !string.IsNullOrEmpty(pendingId) ? pendingId : services.SaveData.LastPlayedLevelId;
                InitializeScene(services, targetId);
            }
        }

        public void InitializeScene(AppServices services, string payloadLevelId = null)
        {
            if (services == null) return;
            if (_initialized)
            {
                if (!string.IsNullOrEmpty(payloadLevelId)
                    && (_currentEntry == null || !string.Equals(_currentEntry.LevelId, payloadLevelId, StringComparison.OrdinalIgnoreCase)))
                {
                    LoadLevel(payloadLevelId, allowRestoreActiveSession: true);
                }
                return;
            }

            _initialized = true;
            _services = services;
            if (_services.Navigator != null) _services.Navigator.ConsumePendingLevelId();

            WireUiEvents();

            _services.Economy.OnWalletChanged += RefreshWalletUi;
            _services.Economy.OnActiveThemeChanged += HandleActiveThemeChanged;

            BentoButtonFeedback.AttachToAllInHierarchy(transform.root);

            string levelId = !string.IsNullOrEmpty(payloadLevelId)
                ? payloadLevelId
                : _services.Progression.GetNextRecommendedLevelId();

            LoadLevel(levelId, allowRestoreActiveSession: true);
        }

        public void LoadLevel(string levelId, bool allowRestoreActiveSession)
        {
            CancelPendingHint();
            _hintBusy = false;
            _adBusy = false;
            _navigating = false;
            _pendingSmartUnstuck = false;
            celebrationController?.ResetVisuals();
            winPanel?.Hide();
            pauseSettings?.Hide();
            shopPopup?.Hide();
            outOfHintsPopup?.Hide();
            boxUnlockPopup?.Hide();
            PrivacyPolicyModal.Close();

            if (!_services.LevelCatalog.TryGetLevel(levelId, out _currentEntry))
                _currentEntry = _services.LevelCatalog.GetFirstLevel();

            if (_currentEntry == null)
            {
                Debug.LogError("[GameplayCompositionRoot] No levels available in LevelCatalog!");
                return;
            }

            if (_session != null)
            {
                _session.OnLevelWon -= HandleLevelWon;
            }

            _session = new GameSession(_currentEntry.LevelData);
            _services.SaveData.LastPlayedLevelId = _currentEntry.LevelId;

            // Restore active saved session only if it matches this exact level and actually has placed pieces
            if (allowRestoreActiveSession
                && _services.SaveData.ActiveSession != null
                && string.Equals(_services.SaveData.ActiveSession.LevelId, _currentEntry.LevelId, StringComparison.OrdinalIgnoreCase)
                && _services.SaveData.ActiveSession.Placements != null
                && _services.SaveData.ActiveSession.Placements.Count > 0)
            {
                var snap = _services.SaveData.ActiveSession.ToSnapshot();
                if (!_session.TryRestoreSnapshot(snap))
                {
                    _services.SaveData.ActiveSession = null;
                }
            }
            else if (!allowRestoreActiveSession
                     || (_services.SaveData.ActiveSession != null
                         && !string.Equals(_services.SaveData.ActiveSession.LevelId, _currentEntry.LevelId, StringComparison.OrdinalIgnoreCase)))
            {
                _services.SaveData.ActiveSession = null;
            }

            _session.OnLevelWon += HandleLevelWon;

            bool reducedMotion = _services.SaveData.Settings.ReducedMotion;
            string effectiveThemeId = ResolveEffectiveThemeIdForCurrentLevel();

            boardView.SetReducedMotion(reducedMotion);
            boardView.BindSession(_session, effectiveThemeId);
            ApplyFullThemeVisuals(effectiveThemeId, rebuildBoard: false);

            cameraFitter.FitBoard(boardView.BoxWorldBounds);

            dragController.Initialize(
                _session,
                boardView,
                mainCamera != null ? mainCamera : Camera.main,
                trayView != null ? trayView.DropZoneRect : null,
                _services.Audio,
                _services.Haptics,
                reducedMotion);

            trayView.BindSession(_session, dragController, _services.Audio, _services.Haptics);
            hudPresenter.BindSession(_session, GetCompactLevelLabel(), GetCurrentChapterBadgeSprite());
            tutorialOverlay?.BindSession(_session, boardView, trayView, mainCamera != null ? mainCamera : Camera.main, reducedMotion);
            autoSaveCoordinator?.Bind(_session, _services.SaveData, _services.SaveRepository);

            RefreshWalletUi();
            RefreshGameplayInputLock();
        }

        private string GetCompactLevelLabel()
        {
            if (_currentEntry == null) return "Level 1";
            return BentoLoc.GlobalLevelLabel(_currentEntry.GlobalIndex);
        }

        private Sprite GetCompletedDishSpriteForCurrentChapter()
        {
            if (_currentEntry == null || _services?.ChapterThemes == null) return null;
            return _services.ChapterThemes.GetCompletedDishSprite(_currentEntry.ChapterId)
                   ?? (_activeTheme != null ? _activeTheme.CompletedDishSprite : null);
        }

        private Sprite GetCurrentChapterBadgeSprite()
        {
            if (_currentEntry == null || _services?.ChapterThemes == null) return null;
            var theme = _services.ChapterThemes.GetTheme(_currentEntry.ThemeId)
                        ?? _services.ChapterThemes.GetThemeByChapter(_currentEntry.ChapterId);
            return theme != null ? theme.ChapterBadgeSprite : null;
        }

        private string ResolveEffectiveThemeIdForCurrentLevel()
        {
            string chapterThemeId = "ch1_hinoki";
            if (_currentEntry != null && _services.ChapterThemes != null)
            {
                var chTheme = _services.ChapterThemes.GetThemeByChapter(_currentEntry.ChapterId);
                if (chTheme != null && !string.IsNullOrEmpty(chTheme.ThemeId))
                    chapterThemeId = chTheme.ThemeId;
            }
            return _services.Economy.GetEffectiveActiveThemeId(chapterThemeId);
        }

        private void ApplyFullThemeVisuals(string themeId, bool rebuildBoard)
        {
            if (_services == null || _services.ChapterThemes == null) return;

            BoxThemeEntry theme = rebuildBoard
                ? (boardView != null ? boardView.ApplyTheme(themeId) : _services.ChapterThemes.GetTheme(themeId))
                : _services.ChapterThemes.GetTheme(themeId);

            if (theme == null) return;
            _activeTheme = theme;

            // Layer 4: Bottom piece tray shelf
            trayView?.ApplyTheme(theme);

            // Layer 5: Gameplay portrait tablecloth background (WorldPaperBg SpriteRenderer + optional UI Image)
            if (worldBackgroundRenderer == null)
            {
                var bgGo = GameObject.Find("WorldPaperBg");
                if (bgGo != null) worldBackgroundRenderer = bgGo.GetComponent<SpriteRenderer>();
            }
            if (worldBackgroundRenderer != null && theme.GameplayBgSprite != null)
            {
                worldBackgroundRenderer.sprite = theme.GameplayBgSprite;
                worldBackgroundRenderer.color = Color.white;
            }
            if (gameplayBackgroundImage == null)
            {
                var bgGo = GameObject.Find("Background");
                if (bgGo != null) gameplayBackgroundImage = bgGo.GetComponent<Image>();
            }
            if (gameplayBackgroundImage != null && theme.GameplayBgSprite != null)
            {
                gameplayBackgroundImage.sprite = theme.GameplayBgSprite;
                gameplayBackgroundImage.color = Color.white;
            }
        }

        private bool IsAnyGameplayModalOpen()
        {
            return PrivacyPolicyModal.IsOpen
                   || (pauseSettings != null && pauseSettings.gameObject.activeInHierarchy)
                   || (shopPopup != null && shopPopup.gameObject.activeInHierarchy)
                   || (outOfHintsPopup != null && outOfHintsPopup.gameObject.activeInHierarchy)
                   || (boxUnlockPopup != null && boxUnlockPopup.gameObject.activeInHierarchy)
                   || (winPanel != null && winPanel.gameObject.activeInHierarchy);
        }

        private void RefreshGameplayInputLock()
        {
            bool modalOpen = IsAnyGameplayModalOpen();
            bool shouldLock = _session == null || _session.IsWon || modalOpen || _navigating;
            dragController?.SetInputLocked(shouldLock);
            tutorialOverlay?.SetPaused(modalOpen || _navigating);
        }

        private void NavigateToMenu()
        {
            if (_navigating || _services == null) return;
            _navigating = true;
            CancelPendingHint();
            celebrationController?.ResetVisuals();
            dragController?.CancelAll();
            pauseSettings?.Hide();
            shopPopup?.Hide();
            outOfHintsPopup?.Hide();
            boxUnlockPopup?.Hide();
            PrivacyPolicyModal.Close();
            RefreshGameplayInputLock();
            autoSaveCoordinator?.FlushNow();
            _services.Navigator.LoadMenuAsync(_services).Forget();
        }

        private void RestartCurrentLevel()
        {
            if (_navigating || _session == null) return;
            CancelPendingHint();
            pauseSettings?.Hide();
            dragController?.CancelAll();
            _session.ResetBoard();
            _services?.Audio?.Play(BentoSfx.Undo);
            tutorialOverlay?.BindSession(_session, boardView, trayView, mainCamera != null ? mainCamera : Camera.main, _services.SaveData.Settings.ReducedMotion);
            RefreshGameplayInputLock();
        }

        private void Update()
        {
            // Never tick the level clock while the player is paused, browsing Shop, refilling Hints, or reading Privacy Policy!
            if (_session != null && !_session.IsWon && !IsAnyGameplayModalOpen())
                _session.TickElapsed(Time.deltaTime);

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                HandleAndroidBack();
        }

        private void HandleAndroidBack()
        {
            if (_navigating) return;
            if (PrivacyPolicyModal.IsOpen) { PrivacyPolicyModal.Close(); RefreshGameplayInputLock(); return; }
            if (boxUnlockPopup != null && boxUnlockPopup.gameObject.activeInHierarchy) { boxUnlockPopup.Hide(); RefreshGameplayInputLock(); return; }
            if (shopPopup != null && shopPopup.gameObject.activeInHierarchy) { shopPopup.Hide(); RefreshGameplayInputLock(); return; }
            if (outOfHintsPopup != null && outOfHintsPopup.gameObject.activeInHierarchy) { outOfHintsPopup.Hide(); RefreshGameplayInputLock(); return; }
            if (pauseSettings != null && pauseSettings.gameObject.activeInHierarchy)
            {
                pauseSettings.Hide();
                RefreshGameplayInputLock();
                return;
            }
            if (winPanel != null && winPanel.gameObject.activeInHierarchy)
            {
                HandleWinMenuClickedAsync().Forget();
                return;
            }
            if (_session != null && !_session.IsWon && pauseSettings != null)
            {
                dragController?.CancelAll();
                _services?.Audio?.Play(BentoSfx.PopupOpen, pitchJitter: 0.02f);
                pauseSettings.Show(_services.SaveData.Settings, showGameplayButtons: true);
                RefreshGameplayInputLock();
            }
        }

        private void WireUiEvents()
        {
            if (hudPresenter != null)
            {
                hudPresenter.OnBackClicked += NavigateToMenu;
                hudPresenter.OnUndoClicked += () =>
                {
                    if (IsAnyGameplayModalOpen() || _navigating) return;
                    dragController?.CancelAll();
                    if (_session != null && _session.Undo())
                    {
                        _services.Audio?.Play(BentoSfx.Undo);
                        _services.Haptics?.PlayLight();
                    }
                };
                hudPresenter.OnRestartClicked += RestartCurrentLevel;
                hudPresenter.OnHintClicked += () => HandleHintRequestedAsync().Forget();
                hudPresenter.OnRotateClicked += () =>
                {
                    if (!IsAnyGameplayModalOpen() && !_navigating)
                        dragController?.RequestRotate();
                };
                hudPresenter.OnPauseClicked += () =>
                {
                    if (_navigating || (_session != null && _session.IsWon)) return;
                    dragController?.CancelAll();
                    _services.Audio?.Play(BentoSfx.PopupOpen, pitchJitter: 0.02f);
                    pauseSettings?.Show(_services.SaveData.Settings, showGameplayButtons: true);
                    RefreshGameplayInputLock();
                };
                hudPresenter.OnShopClicked += OpenShop;
            }

            if (pauseSettings != null)
            {
                pauseSettings.OnMusicVolumeChanged += v =>
                {
                    _services.SaveData.Settings.MusicVolume = v;
                    _services.Audio.SetMusicVolume(v);
                };
                pauseSettings.OnSfxVolumeChanged += v =>
                {
                    _services.SaveData.Settings.SfxVolume = v;
                    _services.Audio.SetSfxVolume(v);
                };
                pauseSettings.OnSettingsCommitted += () => _services.Progression.PersistSettings();
                pauseSettings.OnHapticsChanged += on =>
                {
                    _services.SaveData.Settings.HapticsEnabled = on;
                    _services.Haptics.IsEnabled = on;
                    _services.Progression.PersistSettings();
                };
                pauseSettings.OnReducedMotionChanged += on =>
                {
                    _services.SaveData.Settings.ReducedMotion = on;
                    boardView?.SetReducedMotion(on);
                    dragController?.SetReducedMotion(on);
                    _services.Progression.PersistSettings();
                };
                pauseSettings.OnPrivacyOptionsClicked += () => _services.Ads.ShowPrivacyOptionsFormAsync().Forget();
                pauseSettings.OnResumeClicked += () =>
                {
                    pauseSettings.Hide();
                    RefreshGameplayInputLock();
                };
                pauseSettings.OnRestartClicked += RestartCurrentLevel;
                pauseSettings.OnHomeClicked += NavigateToMenu;
                pauseSettings.OnDevUnlockToggled += () =>
                {
                    bool next = !_services.SaveData.Settings.DevUnlockAll;
                    _services.Progression.SetDevUnlockAll(next);
                    pauseSettings.UpdateVersionLabel(next);
                };
            }

            if (shopPopup != null)
            {
                shopPopup.OnClosed += RefreshGameplayInputLock;
            }

            if (outOfHintsPopup != null)
            {
                outOfHintsPopup.OnClosed += () =>
                {
                    _pendingSmartUnstuck = false;
                    RefreshGameplayInputLock();
                };
                outOfHintsPopup.OnWatchAdClicked += () => HandleOutOfHintsWatchAdAsync().Forget();
                outOfHintsPopup.OnBuyWithCoinsClicked += () =>
                {
                    if (_services.Economy.TryBuyHintWithCoins())
                    {
                        _services.Audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.02f);
                        outOfHintsPopup.Hide();
                        HandleHintRequestedAsync().Forget();
                    }
                };
                outOfHintsPopup.OnBuyPack3WithCoinsClicked += () =>
                {
                    if (_services.Economy.TryBuyHintPack3WithCoins())
                    {
                        _services.Audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.02f);
                        outOfHintsPopup.Hide();
                        HandleHintRequestedAsync().Forget();
                    }
                };
                outOfHintsPopup.OnOpenShopClicked += () =>
                {
                    outOfHintsPopup.Hide();
                    OpenShop();
                };
            }

            if (winPanel != null)
            {
                winPanel.OnDoubleCoinsClicked += () => HandleDoubleCoinsAdAsync().Forget();
                winPanel.OnNextLevelClicked += () => HandleNextLevelClickedAsync().Forget();
                winPanel.OnReplayClicked += () => HandleWinReplayClickedAsync().Forget();
                winPanel.OnMenuClicked += () => HandleWinMenuClickedAsync().Forget();
            }
        }

        private void OpenShop()
        {
            if (_navigating) return;
            dragController?.CancelAll();
            _services.Audio?.Play(BentoSfx.PopupOpen, pitchJitter: 0.02f);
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
                hudPresenter != null ? hudPresenter.CoinsPillAnchor : null,
                _services.SaveData.Settings.ReducedMotion);
            RefreshGameplayInputLock();
        }

        private void HandleActiveThemeChanged(string _)
        {
            string effectiveThemeId = ResolveEffectiveThemeIdForCurrentLevel();
            ApplyFullThemeVisuals(effectiveThemeId, rebuildBoard: true);
            RefreshWalletUi();
        }

        private void RefreshWalletUi()
        {
            if (_services == null || hudPresenter == null) return;
            string compactTrial = _services.Economy.TrialRemainingLevels > 0
                ? $"×{_services.Economy.TrialRemainingLevels}"
                : null;
            hudPresenter.UpdateWallet(
                _services.Economy.Coins,
                _services.Economy.HintBalance,
                compactTrial);
        }

        private void ShowHintRefillPanel()
        {
            if (outOfHintsPopup == null || _services == null) return;
            var now = DateTime.Now;
            outOfHintsPopup.ShowHintRefill(
                _services.Economy.Coins,
                _services.Economy.HintBalance,
                _services.Economy.HintCoinCost,
                _services.Economy.HintPack3CoinCost,
                _services.Economy.GetDailyHintAdsUsed(now),
                _services.Economy.MaxDailyHintAds,
                showShopShortcut: false);
        }

        private async UniTaskVoid HandleHintRequestedAsync()
        {
            if (_hintBusy || _adBusy || _navigating || _session == null || _session.IsWon) return;

            if (_services.Economy.HintBalance <= 0)
            {
                _pendingSmartUnstuck = false;
                dragController?.CancelAll();
                ShowHintRefillPanel();
                RefreshGameplayInputLock();
                return;
            }

            _hintBusy = true;
            hudPresenter?.SetHintBusy(true);
            dragController?.CancelAll();

            CancelPendingHint();
            _hintCts = new CancellationTokenSource();

            HintResult result;
            try
            {
                var snapshot = _session.CaptureCommittedSnapshot();
                result = await _services.HintService.ComputeHintAsync(_session.Level, snapshot, 450, _hintCts.Token).AsUniTask();
            }
            catch (OperationCanceledException)
            {
                result = null;
            }
            finally
            {
                _hintBusy = false;
                if (this != null && hudPresenter != null) hudPresenter.SetHintBusy(false);
            }

            if (this == null || result == null || _session == null || _session.IsWon) return;

            if (result.Kind == HintActionKind.PlacePiece && result.SuggestedPlacement.HasValue)
            {
                if (_services.Economy.TrySpendHint())
                {
                    var pl = result.SuggestedPlacement.Value;
                    _session.TryPlacePieceDirect(pl.PieceId, pl.Origin, pl.Rotation, countAsHint: true);
                    boardView?.GhostView?.ShowHintHighlight(_session.Level, pl);
                    _services.Audio?.Play(BentoSfx.PlacePop);
                    _services.Haptics?.PlayMedium();
                }
            }
            else if (result.Kind == HintActionKind.RemoveSingleDeadEnd && result.PieceIdToRemove.HasValue)
            {
                if (_services.Economy.TrySpendHint())
                {
                    _session.TryRemovePieceDirect(result.PieceIdToRemove.Value);
                    if (result.SuggestedPlacement.HasValue)
                    {
                        var pl = result.SuggestedPlacement.Value;
                        _session.TryPlacePieceDirect(pl.PieceId, pl.Origin, pl.Rotation, countAsHint: true);
                    }
                    _services.Audio?.Play(BentoSfx.PlacePop);
                }
            }
            else if (result.Kind == HintActionKind.ResetConflictingPieces)
            {
                _lastDeadEndResult = result;
                _pendingSmartUnstuck = true;
                outOfHintsPopup?.ShowSmartUnstuck(result.ConflictingPieceIds.Count);
                RefreshGameplayInputLock();
            }
        }

        private async UniTaskVoid HandleOutOfHintsWatchAdAsync()
        {
            if (_services == null || _adBusy || _navigating) return;

            if (!_pendingSmartUnstuck && !_services.Economy.CanWatchHintAd(DateTime.Now))
            {
                ShowHintRefillPanel();
                return;
            }

            bool wasSmartUnstuck = _pendingSmartUnstuck;
            var placement = wasSmartUnstuck ? RewardedAdPlacement.SmartUnstuck : RewardedAdPlacement.ExtraHint;
            _adBusy = true;
            AdResult res;
            try
            {
                res = await _services.Ads.ShowRewardedAsync(placement);
            }
            finally
            {
                _adBusy = false;
            }

            if (this == null || _session == null || _session.IsWon || !res.IsRewardEarned) return;

            _services.AdPolicy.RecordRewardedAdWatched(Time.realtimeSinceStartupAsDouble);
            outOfHintsPopup?.Hide();

            if (wasSmartUnstuck && _lastDeadEndResult != null)
            {
                _pendingSmartUnstuck = false;
                for (int i = 0; i < _lastDeadEndResult.ConflictingPieceIds.Count; i++)
                    _session.TryRemovePieceDirect(_lastDeadEndResult.ConflictingPieceIds[i]);

                if (_lastDeadEndResult.SuggestedPlacement.HasValue)
                {
                    var wp = _lastDeadEndResult.SuggestedPlacement.Value;
                    _session.TryPlacePieceDirect(wp.PieceId, wp.Origin, wp.Rotation, countAsHint: true);
                }
                _services.Audio?.Play(BentoSfx.PlacePop);
                RefreshGameplayInputLock();
            }
            else
            {
                if (_services.Economy.TryClaimHintAdReward(DateTime.Now, grantHints: 1))
                {
                    HandleHintRequestedAsync().Forget();
                }
            }
        }

        private void HandleLevelWon()
        {
            dragController?.SetInputLocked(true);
            tutorialOverlay?.Hide();
            autoSaveCoordinator?.ClearDirty();

            var outcome = _services.Progression.RecordLevelCompletedWithStars(
                _currentEntry.LevelId,
                _session.Level.Pieces.Count,
                _session.MoveCount,
                _session.UndoCount,
                _session.ElapsedSeconds,
                _session.HintUsedCount);

            if (outcome.IsFirstClear)
            {
                _lastWinBaseCoins = _services.ShopCatalog != null ? _services.ShopCatalog.FirstClearBaseCoins : 25;
            }
            else if (_services.Economy.TryClaimDailyReplayCoinBonus(_currentEntry.LevelId, _currentEntry.LevelData.IsTutorial, DateTime.UtcNow))
            {
                _lastWinBaseCoins = _services.ShopCatalog != null ? _services.ShopCatalog.ReplayClearBaseCoins : 10;
            }
            else
            {
                _lastWinBaseCoins = 0; // Block infinite Tutorial / same-level replay coin spam (star-upgrade bonus still applies)
            }

            int perStarBonus = _services.ShopCatalog != null && _services.ShopCatalog.StarUpgradeBonusCoins > 0
                ? _services.ShopCatalog.StarUpgradeBonusCoins
                : 10;
            _lastWinStarBonusCoins = (!outcome.IsFirstClear && outcome.NewlyEarnedStars > 0)
                ? outcome.NewlyEarnedStars * perStarBonus
                : 0;
            _lastWinDoubled = false;
            _interstitialCheckedForCurrentWin = false;

            _services.Economy.AddCoins(_lastWinBaseCoins + _lastWinStarBonusCoins);
            _services.Economy.ConsumeTrialLevelOnWin();

            bool hasNext = _services.LevelCatalog.GetNextLevel(_currentEntry.LevelId) != null;
            bool reducedMotion = _services.SaveData.Settings.ReducedMotion;
            Sprite lidSprite = _activeTheme != null && _activeTheme.BoxLidSprite != null
                ? _activeTheme.BoxLidSprite
                : (_services.ChapterThemes != null ? _services.ChapterThemes.BoxLidSprite : null);
            Sprite dishSprite = GetCompletedDishSpriteForCurrentChapter();
            string dishTitle = BentoLoc.DishName(_currentEntry.ChapterId);
            int totalEarnedCoins = _lastWinBaseCoins + _lastWinStarBonusCoins;

            celebrationController.PlayWinSequenceAsync(
                boardView,
                _services.Audio,
                _services.Haptics,
                reducedMotion,
                () =>
                {
                    winPanel?.Show(
                        GetCompactLevelLabel(),
                        _session.MoveCount,
                        _session.ElapsedSeconds,
                        _lastWinBaseCoins,
                        hasNext,
                        canDoubleCoins: _lastWinBaseCoins > 0 && _services.Ads.IsRewardedReady,
                        earnedStars: outcome.EarnedStars,
                        undoCount: _session.UndoCount,
                        hintsUsed: _session.HintUsedCount,
                        starBonusCoins: _lastWinStarBonusCoins,
                        reducedMotion: reducedMotion,
                        audioService: _services.Audio);
                    coinFlyVfx?.PlayBurstFromRect(
                        winPanel != null ? winPanel.RewardCoinsAnchor : null,
                        hudPresenter != null ? hudPresenter.CoinsPillAnchor : null,
                        totalEarnedCoins,
                        _services.Audio,
                        reducedMotion);
                },
                themeLidSprite: lidSprite,
                completedDishSprite: dishSprite,
                dishTitle: dishTitle).Forget();
        }

        private async UniTaskVoid HandleDoubleCoinsAdAsync()
        {
            if (_adBusy || _navigating || _lastWinDoubled || _lastWinBaseCoins <= 0) return;
            _adBusy = true;
            AdResult res;
            try
            {
                res = await _services.Ads.ShowRewardedAsync(RewardedAdPlacement.DoubleWinCoins);
            }
            finally
            {
                _adBusy = false;
            }

            if (this == null || !res.IsRewardEarned || _lastWinDoubled) return;

            _lastWinDoubled = true;
            _services.AdPolicy.RecordRewardedAdWatched(Time.realtimeSinceStartupAsDouble);
            _services.Economy.AddCoins(_lastWinBaseCoins);
            winPanel?.MarkCoinsDoubled(_lastWinBaseCoins * 2 + _lastWinStarBonusCoins);
            coinFlyVfx?.PlayBurstFromRect(
                winPanel != null ? winPanel.RewardCoinsAnchor : null,
                hudPresenter != null ? hudPresenter.CoinsPillAnchor : null,
                _lastWinBaseCoins,
                _services.Audio,
                _services.SaveData.Settings.ReducedMotion);
        }

        private async UniTask TryShowInterstitialOnWinExitAsync()
        {
            if (_interstitialCheckedForCurrentWin || _services == null || _currentEntry == null) return;
            _interstitialCheckedForCurrentWin = true;

            double now = Time.realtimeSinceStartupAsDouble;
            bool shouldShowInterstitial = _services.AdPolicy.ShouldShowInterstitialAfterWin(
                _services.Economy.HasRemovedAds,
                _currentEntry.LevelData.IsTutorial,
                _services.SaveData.TotalLevelsCompleted,
                now);

            if (!shouldShowInterstitial) return;

            var adRes = await _services.Ads.ShowInterstitialAsync();
            if (this == null) return;
            if (adRes.Outcome == AdShowOutcome.Completed)
                _services.AdPolicy.RecordInterstitialShown(Time.realtimeSinceStartupAsDouble);
        }

        private async UniTaskVoid HandleNextLevelClickedAsync()
        {
            if (_navigating || _adBusy) return;
            _navigating = true;
            try
            {
                await TryShowInterstitialOnWinExitAsync();
                if (this == null) return;

                var next = _services.LevelCatalog.GetNextLevel(_currentEntry.LevelId);
                if (next != null)
                    LoadLevel(next.LevelId, allowRestoreActiveSession: false);
                else
                    await _services.Navigator.LoadMenuAsync(_services);
            }
            finally
            {
                if (this != null) _navigating = false;
            }
        }

        private async UniTaskVoid HandleWinReplayClickedAsync()
        {
            if (_navigating || _adBusy) return;
            _navigating = true;
            try
            {
                await TryShowInterstitialOnWinExitAsync();
                if (this == null) return;
                LoadLevel(_currentEntry.LevelId, allowRestoreActiveSession: false);
            }
            finally
            {
                if (this != null) _navigating = false;
            }
        }

        private async UniTaskVoid HandleWinMenuClickedAsync()
        {
            if (_navigating || _adBusy) return;
            _navigating = true;
            try
            {
                await TryShowInterstitialOnWinExitAsync();
                if (this == null) return;
                await _services.Navigator.LoadMenuAsync(_services);
            }
            finally
            {
                if (this != null) _navigating = false;
            }
        }

        private void CancelPendingHint()
        {
            if (_hintCts != null)
            {
                _hintCts.Cancel();
                _hintCts.Dispose();
                _hintCts = null;
            }
        }

        private void OnDestroy()
        {
            CancelPendingHint();
            if (_session != null)
            {
                _session.OnLevelWon -= HandleLevelWon;
            }
            if (_services != null)
            {
                _services.Economy.OnWalletChanged -= RefreshWalletUi;
                _services.Economy.OnActiveThemeChanged -= HandleActiveThemeChanged;
            }
        }
    }
}
