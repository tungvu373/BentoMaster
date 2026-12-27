using System;
using System.Collections.Generic;
using Bento.Persistence;
using Bento.Runtime.Bootstrap;
using Bento.Runtime.Feedback;
using Bento.Runtime.MyBento;
using Bento.Runtime.Rendering;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    public enum StudioDrawerTab
    {
        Box = 0,
        Food = 1,
        Decor = 2
    }

    /// <summary>
    /// Interactive "My Bento" Home Showcase + Inline Freeform Bento Decorate Studio.
    /// - Idle Mode: Renders the player's customized Bento box right in the center of Home,
    ///   bounces playfully with sparkles on tap, and surfaces a Brush button + Red Dot for new unlocks.
    /// - Decorate Mode: Smoothly enlarges the box, opens a 3-tab wooden Studio Drawer (Box/Food/Decor)
    ///   and floating icon toolbar (Rotate, Flip, Size, Bring Front, Delete) with Undo + instant auto-save
    ///   after every edit so player creations can NEVER be lost on unexpected app exit.
    /// </summary>
    public sealed class MyBentoShowcaseView : MonoBehaviour
    {
        private const float IdleBoxSize = 368f;
        private const float EditBoxSize = 446f;
        private const int MaxUndoSteps = 25;
        private static readonly float[] ScaleCycleSteps = { 1.0f, 1.18f, 1.35f, 0.78f };

        private static readonly Color TextDark = new Color(0.24f, 0.14f, 0.07f, 1f);
        private static readonly Color TextMuted = new Color(0.46f, 0.31f, 0.19f, 1f);
        private static readonly Color EquippedTint = new Color(0.89f, 0.97f, 0.85f, 1f);
        private static readonly Color ConfirmBuyTint = new Color(1.0f, 0.91f, 0.62f, 1f);
        private static readonly Color LockedTint = new Color(0.92f, 0.88f, 0.80f, 0.92f);

        [Header("Showcase Box Hierarchy")]
        [SerializeField] private RectTransform boxStageRoot;
        [SerializeField] private RectTransform idleBoxAnchor;
        [SerializeField] private RectTransform studioBoxAnchor;
        [SerializeField] private Image boxShadowImage;
        [SerializeField] private RectTransform interiorMaskRect;
        [SerializeField] private Image boxInteriorImage;
        [SerializeField] private RectTransform foodLayer;
        [SerializeField] private Image boxWoodFrameImage;
        [SerializeField] private RectTransform rimDecorLayer;
        [SerializeField] private RectTransform sparkleLayer;
        [SerializeField] private Button idleTapBackdropButton;
        [SerializeField] private Button editBrushButton;
        [SerializeField] private GameObject editRedDot;

        [Header("Studio Mode Overlay")]
        [SerializeField] private GameObject studioOverlayRoot;
        [SerializeField] private Button undoButton;
        [SerializeField] private Button resetStarterButton;
        [SerializeField] private Button clearAllButton;
        [SerializeField] private TMP_Text itemCountText;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button doneButton;

        [Header("Floating Selected Item Toolbar")]
        [SerializeField] private GameObject selectedToolbarGroup;
        [SerializeField] private TMP_Text helperToastText;
        [SerializeField] private Button rotateLeftButton;
        [SerializeField] private Button rotateRightButton;
        [SerializeField] private Button flipHButton;
        [SerializeField] private Button scaleCycleButton;
        [SerializeField] private Button layerUpButton;
        [SerializeField] private Button deleteItemButton;

        [Header("Bottom 3-Tab Wooden Drawer")]
        [SerializeField] private Button tabBoxButton;
        [SerializeField] private Button tabFoodButton;
        [SerializeField] private Button tabDecorButton;
        [SerializeField] private RectTransform drawerGridContainer;
        [SerializeField] private ScrollRect drawerScrollRect;

        [Header("Visual Assets")]
        [SerializeField] private Sprite navTabActiveSprite;
        [SerializeField] private Sprite navTabIdleSprite;
        [SerializeField] private Sprite sparkleSprite;
        [SerializeField] private Sprite coinIconSprite;
        [SerializeField] private Sprite lockIconSprite;
        [SerializeField] private TMP_FontAsset uiFont;
        [SerializeField] private TMP_FontAsset bodyFont;

        private AppServices _services;
        private Action _onOpenShopRequested;
        private BoxUnlockPopupView _unlockPopup;
        private bool _isDecorating;
        private bool _dirtyDuringDrag;
        private StudioDrawerTab _activeDrawerTab = StudioDrawerTab.Food;

        // Current working draft (auto-saved immediately on every edit!)
        private string _draftBoxThemeId = "ch1_hinoki";
        private List<MyBentoItemPlacement> _draftItems = new List<MyBentoItemPlacement>();

        // Snapshot taken when entering Decorate Mode (for explicit Cancel/Revert)
        private string _preSessionBoxThemeId = "ch1_hinoki";
        private List<MyBentoItemPlacement> _preSessionItems = new List<MyBentoItemPlacement>();

        private readonly List<(string themeId, List<MyBentoItemPlacement> items)> _undoStack = new List<(string, List<MyBentoItemPlacement>)>();
        private readonly List<MyBentoPlacedItemView> _spawnedViews = new List<MyBentoPlacedItemView>();
        private MyBentoPlacedItemView _selectedView;
        private string _pendingBuyConfirmId;
        private int _spawnJitterCounter;
        private Vector2 _idleBoxAnchoredPos;
        private bool _capturedIdlePos;

        public bool IsDecorating => _isDecorating;
        public StudioDrawerTab ActiveDrawerTab => _activeDrawerTab;
        public int PlacedItemCount => _draftItems.Count;

        public event Action<bool> OnDecorateModeChanged;

        public void Configure(
            RectTransform stageRoot,
            RectTransform idleAnchor,
            RectTransform studioAnchor,
            Image shadowImg,
            RectTransform interiorMask,
            Image interiorImg,
            RectTransform foodParent,
            Image frameImg,
            RectTransform rimParent,
            RectTransform sparkles,
            Button idleTapBtn,
            Button brushBtn,
            GameObject redDot,
            GameObject studioRoot,
            Button undoBtn,
            Button resetBtn,
            Button clearBtn,
            TMP_Text countLbl,
            Button cancelBtn,
            Button doneBtn,
            GameObject selectedBar,
            TMP_Text toastLbl,
            Button rotLBtn,
            Button rotRBtn,
            Button flipBtn,
            Button scaleBtn,
            Button layerBtn,
            Button delBtn,
            Button boxTabBtn,
            Button foodTabBtn,
            Button decorTabBtn,
            RectTransform gridRoot,
            ScrollRect scroll,
            Sprite tabActive,
            Sprite tabIdle,
            Sprite sparkle,
            Sprite coinIcon,
            Sprite lockIcon,
            TMP_FontAsset mainFont,
            TMP_FontAsset secondaryFont)
        {
            boxStageRoot = stageRoot;
            idleBoxAnchor = idleAnchor;
            studioBoxAnchor = studioAnchor;
            boxShadowImage = shadowImg;
            interiorMaskRect = interiorMask;
            boxInteriorImage = interiorImg;
            foodLayer = foodParent;
            boxWoodFrameImage = frameImg;
            rimDecorLayer = rimParent;
            sparkleLayer = sparkles;
            idleTapBackdropButton = idleTapBtn;
            editBrushButton = brushBtn;
            editRedDot = redDot;

            studioOverlayRoot = studioRoot;
            undoButton = undoBtn;
            resetStarterButton = resetBtn;
            clearAllButton = clearBtn;
            itemCountText = countLbl;
            cancelButton = cancelBtn;
            doneButton = doneBtn;

            selectedToolbarGroup = selectedBar;
            helperToastText = toastLbl;
            rotateLeftButton = rotLBtn;
            rotateRightButton = rotRBtn;
            flipHButton = flipBtn;
            scaleCycleButton = scaleBtn;
            layerUpButton = layerBtn;
            deleteItemButton = delBtn;

            tabBoxButton = boxTabBtn;
            tabFoodButton = foodTabBtn;
            tabDecorButton = decorTabBtn;
            drawerGridContainer = gridRoot;
            drawerScrollRect = scroll;

            navTabActiveSprite = tabActive;
            navTabIdleSprite = tabIdle;
            sparkleSprite = sparkle;
            coinIconSprite = coinIcon;
            lockIconSprite = lockIcon;
            uiFont = mainFont;
            bodyFont = secondaryFont != null ? secondaryFont : mainFont;
        }

        public void Bind(AppServices services, Action onOpenShopRequested, BoxUnlockPopupView unlockPopup = null)
        {
            _services = services;
            _onOpenShopRequested = onOpenShopRequested;
            _unlockPopup = unlockPopup;

            if (!_capturedIdlePos && boxStageRoot != null)
            {
                _idleBoxAnchoredPos = boxStageRoot.anchoredPosition;
                _capturedIdlePos = true;
            }

            WireButtons();

            if (studioOverlayRoot != null)
                studioOverlayRoot.SetActive(false);
            _isDecorating = false;

            ReloadFromService();
            PositionBoxForMode(decorating: false, immediate: true);
            RefreshRedDot();
        }

        public void RefreshFromExternalChange()
        {
            if (_services?.MyBento == null) return;
            if (_isDecorating)
            {
                _draftBoxThemeId = _services.MyBento.GetEffectiveBoxThemeId();
                ApplyBoxThemeVisuals(_draftBoxThemeId);
                RebuildDrawerGrid();
            }
            else
            {
                ReloadFromService();
            }
            RefreshRedDot();
        }

        public void RefreshRedDot()
        {
            if (editRedDot == null || _services?.MyBento == null) return;
            editRedDot.SetActive(!_isDecorating && _services.MyBento.GetUnseenUnlockCount() > 0);
        }

        public void EnterDecorateMode()
        {
            if (_isDecorating || _services?.MyBento == null) return;

            _isDecorating = true;
            _dirtyDuringDrag = false;
            _pendingBuyConfirmId = null;
            _undoStack.Clear();

            // Load fresh authoritative state & store pre-session snapshot for explicit Cancel revert
            _draftBoxThemeId = _services.MyBento.GetEffectiveBoxThemeId();
            _draftItems = _services.MyBento.GetLayoutSnapshot();
            _preSessionBoxThemeId = _draftBoxThemeId;
            _preSessionItems = CloneList(_draftItems);

            // Opening Decorate Mode acknowledges new unlocks so Red Dot clears cleanly
            _services.MyBento.MarkAllUnlocksSeen();
            RefreshRedDot();

            if (editBrushButton != null) editBrushButton.gameObject.SetActive(false);
            if (studioOverlayRoot != null) studioOverlayRoot.SetActive(true);

            OnDecorateModeChanged?.Invoke(true);
            ApplyBoxThemeVisuals(_draftBoxThemeId);
            PositionBoxForMode(decorating: true);
            RebuildPlacedViews();
            SetSelectedView(null);
            SelectDrawerTab(StudioDrawerTab.Food, playSfx: false);
            UpdateStudioHeaderState();
            SetHelperMessage("Tap an item to move or edit  •  Tap below to add");

            _services.Audio?.Play(BentoSfx.PopupOpen, pitchJitter: 0.02f);
        }

        /// <summary>
        /// Saves and closes Decorate Mode (used by Done button AND Android Back so player edits are NEVER lost).
        /// </summary>
        public void ConfirmAndExitDecorateMode(bool celebrate = true)
        {
            if (!_isDecorating) return;

            FlushAutoSave();
            _isDecorating = false;
            _dirtyDuringDrag = false;
            _pendingBuyConfirmId = null;
            SetSelectedView(null);

            if (studioOverlayRoot != null) studioOverlayRoot.SetActive(false);
            if (editBrushButton != null) editBrushButton.gameObject.SetActive(true);

            PositionBoxForMode(decorating: false);
            ReloadFromService();
            RefreshRedDot();
            OnDecorateModeChanged?.Invoke(false);

            if (celebrate)
            {
                _services?.Audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.02f);
                TriggerIdleJoyBounce();
            }
            else
            {
                _services?.Audio?.Play(BentoSfx.UiClick, pitchJitter: 0.03f);
            }
        }

        /// <summary>
        /// Explicitly discards edits made during the current Decorate session back to the pre-session snapshot.
        /// </summary>
        public void CancelAndRevertDecorateMode()
        {
            if (!_isDecorating) return;

            _draftBoxThemeId = _preSessionBoxThemeId;
            _draftItems = CloneList(_preSessionItems);
            _services?.MyBento?.SaveLayout(_draftBoxThemeId, _draftItems);

            _isDecorating = false;
            _dirtyDuringDrag = false;
            _pendingBuyConfirmId = null;
            SetSelectedView(null);

            if (studioOverlayRoot != null) studioOverlayRoot.SetActive(false);
            if (editBrushButton != null) editBrushButton.gameObject.SetActive(true);

            PositionBoxForMode(decorating: false);
            ReloadFromService();
            RefreshRedDot();
            OnDecorateModeChanged?.Invoke(false);
            _services?.Audio?.Play(BentoSfx.UiClick, pitchJitter: 0.03f);
        }

        public void SelectDrawerTab(StudioDrawerTab tab, bool playSfx = true)
        {
            _activeDrawerTab = tab;
            _pendingBuyConfirmId = null;

            StyleDrawerTab(tabBoxButton, tab == StudioDrawerTab.Box);
            StyleDrawerTab(tabFoodButton, tab == StudioDrawerTab.Food);
            StyleDrawerTab(tabDecorButton, tab == StudioDrawerTab.Decor);

            RebuildDrawerGrid();
            if (drawerScrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                drawerScrollRect.verticalNormalizedPosition = 1f;
            }

            if (playSfx) _services?.Audio?.Play(BentoSfx.UiClick, pitchJitter: 0.04f);
        }

        private void WireButtons()
        {
            BindBtn(editBrushButton, EnterDecorateMode);
            BindBtn(idleTapBackdropButton, HandleBackdropTapped);
            BindBtn(undoButton, HandleUndoClicked);
            BindBtn(resetStarterButton, HandleResetStarterClicked);
            BindBtn(clearAllButton, HandleClearAllClicked);
            BindBtn(cancelButton, CancelAndRevertDecorateMode);
            BindBtn(doneButton, () => ConfirmAndExitDecorateMode(celebrate: true));

            BindBtn(rotateLeftButton, () => ModifySelectedItem(p => p.RotationDeg += 15f));
            BindBtn(rotateRightButton, () => ModifySelectedItem(p => p.RotationDeg -= 15f));
            BindBtn(flipHButton, () => ModifySelectedItem(p => p.FlipX = !p.FlipX));
            BindBtn(scaleCycleButton, HandleCycleScaleSelected);
            BindBtn(layerUpButton, HandleBringSelectedForward);
            BindBtn(deleteItemButton, HandleDeleteSelected);

            BindBtn(tabBoxButton, () => SelectDrawerTab(StudioDrawerTab.Box));
            BindBtn(tabFoodButton, () => SelectDrawerTab(StudioDrawerTab.Food));
            BindBtn(tabDecorButton, () => SelectDrawerTab(StudioDrawerTab.Decor));
        }

        private static void BindBtn(Button btn, Action onClick)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => onClick?.Invoke());
            BentoButtonFeedback.Attach(btn);
        }

        private void HandleBackdropTapped()
        {
            if (_isDecorating)
            {
                SetSelectedView(null);
            }
            else
            {
                TriggerIdleJoyBounce();
            }
        }

        public void TriggerIdleJoyBounce()
        {
            if (_services == null) return;
            bool reduced = _services.SaveData?.Settings != null && _services.SaveData.Settings.ReducedMotion;
            _services.Audio?.Play(BentoSfx.PlacePop, pitchJitter: 0.06f);
            _services.Haptics?.PlayLight();

            if (!reduced && boxStageRoot != null)
            {
                Tween.StopAll(boxStageRoot);
                Sequence.Create()
                    .Chain(Tween.Scale(boxStageRoot, Vector3.one * 1.045f, 0.11f, Ease.OutQuad))
                    .Chain(Tween.Scale(boxStageRoot, Vector3.one, 0.18f, Ease.OutBack));
            }

            for (int i = 0; i < _spawnedViews.Count; i++)
            {
                _spawnedViews[i]?.PlayBounce(i * 0.025f, reduced);
            }

            SpawnSparkleBurst(reduced);
        }

        private void SpawnSparkleBurst(bool reducedMotion)
        {
            if (reducedMotion || sparkleLayer == null || sparkleSprite == null) return;
            for (int i = 0; i < 6; i++)
            {
                var go = new GameObject("Sparkle", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(sparkleLayer, false);
                var rt = go.GetComponent<RectTransform>();
                float angle = (i / 6f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
                float startR = UnityEngine.Random.Range(95f, 155f);
                float endR = startR + UnityEngine.Random.Range(42f, 75f);
                Vector2 startPos = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * startR;
                Vector2 endPos = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * endR;

                rt.sizeDelta = new Vector2(36f, 36f);
                rt.anchoredPosition = startPos;
                rt.localScale = Vector3.zero;

                var img = go.GetComponent<Image>();
                img.sprite = sparkleSprite;
                img.preserveAspect = true;
                img.color = new Color(1f, 0.92f, 0.45f, 1f);
                img.raycastTarget = false;

                Sequence.Create()
                    .Group(Tween.UIAnchoredPosition(rt, endPos, 0.55f, Ease.OutCubic))
                    .Group(Tween.Scale(rt, Vector3.one * UnityEngine.Random.Range(0.75f, 1.15f), 0.22f, Ease.OutBack))
                    .Chain(Tween.Alpha(img, 0f, 0.25f, Ease.InQuad))
                    .OnComplete(() => { if (go != null) Destroy(go); }, warnIfTargetDestroyed: false);
            }
        }

        private void ReloadFromService()
        {
            if (_services?.MyBento == null) return;
            _draftBoxThemeId = _services.MyBento.GetEffectiveBoxThemeId();
            _draftItems = _services.MyBento.GetLayoutSnapshot();
            ApplyBoxThemeVisuals(_draftBoxThemeId);
            RebuildPlacedViews();
        }

        private void PositionBoxForMode(bool decorating, bool immediate = false)
        {
            if (boxStageRoot == null) return;
            float size = decorating ? EditBoxSize : IdleBoxSize;
            Vector2 targetPos = ResolveAnchorPosInBoxParent(decorating ? studioBoxAnchor : idleBoxAnchor,
                decorating ? new Vector2(0f, 300f) : _idleBoxAnchoredPos);

            bool reduced = immediate || (_services?.SaveData?.Settings != null && _services.SaveData.Settings.ReducedMotion);
            Tween.StopAll(boxStageRoot);
            boxStageRoot.localScale = Vector3.one;

            if (reduced || !Application.isPlaying)
            {
                boxStageRoot.sizeDelta = new Vector2(size, size);
                boxStageRoot.anchoredPosition = targetPos;
                RefreshAllItemTransforms();
            }
            else
            {
                boxStageRoot.sizeDelta = new Vector2(size, size);
                Tween.UIAnchoredPosition(boxStageRoot, targetPos, 0.22f, Ease.OutCubic);
                RefreshAllItemTransforms();
            }
        }

        private Vector2 ResolveAnchorPosInBoxParent(RectTransform anchor, Vector2 fallback)
        {
            if (anchor == null || boxStageRoot == null || boxStageRoot.parent == null)
                return fallback;
            var parentRt = boxStageRoot.parent as RectTransform;
            if (parentRt == null) return fallback;
            Canvas.ForceUpdateCanvases();
            Vector3 worldPos = anchor.TransformPoint(anchor.rect.center);
            Vector3 localPos = parentRt.InverseTransformPoint(worldPos);
            return new Vector2(localPos.x, localPos.y);
        }

        private void ApplyBoxThemeVisuals(string themeId)
        {
            var theme = _services?.ChapterThemes != null ? _services.ChapterThemes.GetTheme(themeId) : null;
            if (theme == null) return;

            if (boxWoodFrameImage != null && theme.FrameSprite9Slice != null)
            {
                boxWoodFrameImage.sprite = theme.FrameSprite9Slice;
                boxWoodFrameImage.type = Image.Type.Sliced;
                boxWoodFrameImage.pixelsPerUnitMultiplier = 1.0f;
                boxWoodFrameImage.color = Color.white;
            }

            if (boxInteriorImage != null)
            {
                if (theme.InteriorCellSprite != null)
                {
                    boxInteriorImage.sprite = theme.InteriorCellSprite;
                    boxInteriorImage.type = Image.Type.Sliced;
                    boxInteriorImage.pixelsPerUnitMultiplier = 1.8f;
                }
                boxInteriorImage.color = theme.InteriorTint;
            }
        }

        private void RebuildPlacedViews()
        {
            ClearSpawnedViews();
            if (_services?.BentoDecorCatalog == null || foodLayer == null || rimDecorLayer == null) return;

            _draftItems.Sort((a, b) => a.SortOrder.CompareTo(b.SortOrder));
            for (int i = 0; i < _draftItems.Count; i++)
            {
                var p = _draftItems[i];
                p.SortOrder = i;
                var def = _services.BentoDecorCatalog.GetItem(p.ItemId);
                if (def == null) continue;

                Transform parent = def.AllowRimPlacement ? rimDecorLayer : foodLayer;
                var go = new GameObject($"Item_{p.ItemId}_{i}", typeof(RectTransform), typeof(MyBentoPlacedItemView));
                go.transform.SetParent(parent, false);
                var view = go.GetComponent<MyBentoPlacedItemView>();
                view.Initialize(boxStageRoot, p, def, IdleBoxSize, navTabActiveSprite, _isDecorating);
                view.OnSelected += HandleItemSelected;
                view.OnDragStarted += HandleItemDragStarted;
                view.OnDragEnded += HandleItemDragEnded;
                view.OnIdleBoxTapped += TriggerIdleJoyBounce;
                _spawnedViews.Add(view);
            }
        }

        private void ClearSpawnedViews()
        {
            for (int i = 0; i < _spawnedViews.Count; i++)
            {
                if (_spawnedViews[i] != null)
                    Destroy(_spawnedViews[i].gameObject);
            }
            _spawnedViews.Clear();
            _selectedView = null;
        }

        private void RefreshAllItemTransforms()
        {
            for (int i = 0; i < _spawnedViews.Count; i++)
                _spawnedViews[i]?.ApplyVisualTransform();
        }

        private void HandleItemSelected(MyBentoPlacedItemView view)
        {
            SetSelectedView(view);
        }

        private void HandleItemDragStarted(MyBentoPlacedItemView view)
        {
            PushUndoSnapshot();
            _dirtyDuringDrag = true;
            _services?.Audio?.Play(BentoSfx.Pickup, pitchJitter: 0.05f);
        }

        private void HandleItemDragEnded(MyBentoPlacedItemView view)
        {
            _dirtyDuringDrag = false;
            FlushAutoSave();
            _services?.Audio?.Play(BentoSfx.PlacePop, pitchJitter: 0.05f);
            _services?.Haptics?.PlayLight();
        }

        private void SetSelectedView(MyBentoPlacedItemView view)
        {
            _selectedView = view;
            for (int i = 0; i < _spawnedViews.Count; i++)
                _spawnedViews[i]?.SetSelected(_spawnedViews[i] == view);

            bool hasSelection = _isDecorating && _selectedView != null;
            if (selectedToolbarGroup != null) selectedToolbarGroup.SetActive(hasSelection);
            if (helperToastText != null)
            {
                var toastRoot = helperToastText.transform.parent != null && helperToastText.transform.parent.name == "HelperToastPill"
                    ? helperToastText.transform.parent.gameObject
                    : helperToastText.gameObject;
                toastRoot.SetActive(_isDecorating && !hasSelection);
            }
        }

        private void ModifySelectedItem(Action<MyBentoItemPlacement> mutator)
        {
            if (!_isDecorating || _selectedView?.Data == null) return;
            PushUndoSnapshot();
            mutator(_selectedView.Data);
            _selectedView.ApplyVisualTransform();
            FlushAutoSave();
            _services?.Audio?.Play(BentoSfx.UiClick, pitchJitter: 0.06f);
            _services?.Haptics?.PlayLight();
        }

        private void HandleCycleScaleSelected()
        {
            if (!_isDecorating || _selectedView?.Data == null) return;
            PushUndoSnapshot();
            float cur = _selectedView.Data.Scale;
            int nearest = 0;
            float bestDiff = float.MaxValue;
            for (int i = 0; i < ScaleCycleSteps.Length; i++)
            {
                float d = Mathf.Abs(cur - ScaleCycleSteps[i]);
                if (d < bestDiff) { bestDiff = d; nearest = i; }
            }
            _selectedView.Data.Scale = ScaleCycleSteps[(nearest + 1) % ScaleCycleSteps.Length];
            _selectedView.ApplyVisualTransform();
            FlushAutoSave();
            _services?.Audio?.Play(BentoSfx.UiClick, pitchJitter: 0.07f);
        }

        private void HandleBringSelectedForward()
        {
            if (!_isDecorating || _selectedView?.Data == null) return;
            PushUndoSnapshot();

            var data = _selectedView.Data;
            _draftItems.Remove(data);
            _draftItems.Add(data);
            for (int i = 0; i < _draftItems.Count; i++)
                _draftItems[i].SortOrder = i;

            _selectedView.transform.SetAsLastSibling();
            FlushAutoSave();
            _services?.Audio?.Play(BentoSfx.Pickup, pitchJitter: 0.05f);
        }

        private void HandleDeleteSelected()
        {
            if (!_isDecorating || _selectedView?.Data == null) return;
            PushUndoSnapshot();

            var data = _selectedView.Data;
            _draftItems.Remove(data);
            _spawnedViews.Remove(_selectedView);
            Destroy(_selectedView.gameObject);
            SetSelectedView(null);
            FlushAutoSave();
            UpdateStudioHeaderState();
            _services?.Audio?.Play(BentoSfx.Undo, pitchJitter: 0.04f);
        }

        private void HandleUndoClicked()
        {
            if (!_isDecorating || _undoStack.Count == 0) return;
            var prev = _undoStack[_undoStack.Count - 1];
            _undoStack.RemoveAt(_undoStack.Count - 1);

            _draftBoxThemeId = prev.themeId;
            _draftItems = prev.items;
            ApplyBoxThemeVisuals(_draftBoxThemeId);
            RebuildPlacedViews();
            SetSelectedView(null);
            FlushAutoSave();
            UpdateStudioHeaderState();
            if (_activeDrawerTab == StudioDrawerTab.Box) RebuildDrawerGrid();
            _services?.Audio?.Play(BentoSfx.Undo, pitchJitter: 0.03f);
        }

        private void HandleResetStarterClicked()
        {
            if (!_isDecorating || _services?.MyBento == null) return;
            PushUndoSnapshot();
            _draftItems = _services.MyBento.GetStarterLayoutCopy();
            RebuildPlacedViews();
            SetSelectedView(null);
            FlushAutoSave();
            UpdateStudioHeaderState();
            SetHelperMessage("Restored starter Bento layout");
            _services?.Audio?.Play(BentoSfx.PopupOpen, pitchJitter: 0.03f);
        }

        private void HandleClearAllClicked()
        {
            if (!_isDecorating || _draftItems.Count == 0) return;
            PushUndoSnapshot();
            _draftItems.Clear();
            RebuildPlacedViews();
            SetSelectedView(null);
            FlushAutoSave();
            UpdateStudioHeaderState();
            SetHelperMessage("Box cleared  •  Tap items below to decorate");
            _services?.Audio?.Play(BentoSfx.Undo, pitchJitter: 0.03f);
        }

        private void SpawnItemFromDrawer(BentoDecorItemDef def)
        {
            if (def == null || _services?.MyBento == null) return;
            if (_draftItems.Count >= MyBentoService.MaxPlacedItems)
            {
                SetSelectedView(null);
                SetHelperMessage($"Box is full ({MyBentoService.MaxPlacedItems}/{MyBentoService.MaxPlacedItems})  •  Delete an item first");
                _services.Audio?.Play(BentoSfx.Blocked, pitchJitter: 0.03f);
                return;
            }

            PushUndoSnapshot();
            // Gentle spiral spawn offset so multiple taps don't hide directly underneath one another
            float angle = (_spawnJitterCounter++ % 8) * (Mathf.PI * 0.25f);
            float radius = (_spawnJitterCounter == 1) ? 0f : 0.10f;
            float limit = def.AllowRimPlacement ? MyBentoService.RimClamp : MyBentoService.InteriorClamp;

            var placement = new MyBentoItemPlacement
            {
                ItemId = def.ItemId,
                NormX = def.AllowRimPlacement ? Mathf.Clamp(Mathf.Cos(angle) * 0.40f, -limit, limit) : Mathf.Clamp(Mathf.Cos(angle) * radius, -limit, limit),
                NormY = def.AllowRimPlacement ? Mathf.Clamp(Mathf.Sin(angle) * 0.40f, -limit, limit) : Mathf.Clamp(Mathf.Sin(angle) * radius, -limit, limit),
                RotationDeg = 0f,
                Scale = 1f,
                FlipX = false,
                SortOrder = _draftItems.Count
            };

            _draftItems.Add(placement);

            Transform parent = def.AllowRimPlacement ? rimDecorLayer : foodLayer;
            var go = new GameObject($"Item_{def.ItemId}_{_draftItems.Count}", typeof(RectTransform), typeof(MyBentoPlacedItemView));
            go.transform.SetParent(parent, false);
            var view = go.GetComponent<MyBentoPlacedItemView>();
            view.Initialize(boxStageRoot, placement, def, IdleBoxSize, navTabActiveSprite, interactive: true);
            view.OnSelected += HandleItemSelected;
            view.OnDragStarted += HandleItemDragStarted;
            view.OnDragEnded += HandleItemDragEnded;
            view.OnIdleBoxTapped += TriggerIdleJoyBounce;
            _spawnedViews.Add(view);

            bool reduced = _services.SaveData?.Settings != null && _services.SaveData.Settings.ReducedMotion;
            view.PlayBounce(0f, reduced);

            SetSelectedView(view);
            FlushAutoSave();
            UpdateStudioHeaderState();
            _services.Audio?.Play(BentoSfx.Pickup, pitchJitter: 0.05f);
            _services.Haptics?.PlayLight();
        }

        private void RebuildDrawerGrid()
        {
            if (drawerGridContainer == null || _services == null) return;
            for (int i = drawerGridContainer.childCount - 1; i >= 0; i--)
                Destroy(drawerGridContainer.GetChild(i).gameObject);

            if (_activeDrawerTab == StudioDrawerTab.Box)
            {
                BuildBoxCards();
            }
            else
            {
                var cat = _activeDrawerTab == StudioDrawerTab.Food ? BentoDecorCategory.Food : BentoDecorCategory.Decor;
                BuildDecorCards(cat);
            }
        }

        private void BuildBoxCards()
        {
            var themes = _services.ChapterThemes?.Themes;
            if (themes == null) return;

            for (int i = 0; i < themes.Count; i++)
            {
                var theme = themes[i];
                if (theme == null) continue;
                bool owned = _services.MyBento.IsBoxThemeOwned(theme.ThemeId);
                bool active = string.Equals(_draftBoxThemeId, theme.ThemeId, StringComparison.OrdinalIgnoreCase);
                bool confirming = string.Equals(_pendingBuyConfirmId, "box:" + theme.ThemeId, StringComparison.OrdinalIgnoreCase);

                string shortName = ShortThemeName(theme.ThemeId, theme.DisplayName);
                string badge = active ? "Equipped" : (owned ? shortName : (confirming ? $"Buy {theme.CoinPrice}?" : $"{theme.CoinPrice}"));
                Color cardTint = active ? EquippedTint : (confirming ? ConfirmBuyTint : (owned ? Color.white : LockedTint));

                CreateDrawerCard(
                    theme.DisplayName,
                    theme.ShopPreviewSprite != null ? theme.ShopPreviewSprite : theme.FrameSprite9Slice,
                    badge,
                    showCoinIcon: !owned,
                    showLockIcon: false,
                    dimArt: !owned,
                    cardTint: cardTint,
                    onClick: () => HandleBoxCardClicked(theme));
            }
        }

        private void HandleBoxCardClicked(BoxThemeEntry theme)
        {
            if (theme == null || _services?.MyBento == null) return;
            if (_services.MyBento.IsBoxThemeOwned(theme.ThemeId))
            {
                _pendingBuyConfirmId = null;
                if (!string.Equals(_draftBoxThemeId, theme.ThemeId, StringComparison.OrdinalIgnoreCase))
                {
                    PushUndoSnapshot();
                    _draftBoxThemeId = theme.ThemeId;
                    ApplyBoxThemeVisuals(_draftBoxThemeId);
                    FlushAutoSave();
                    UpdateStudioHeaderState();
                    _services.Audio?.Play(BentoSfx.PlacePop, pitchJitter: 0.04f);
                }
                RebuildDrawerGrid();
                return;
            }

            // Locked Shop box -> 2-tap inline buy if affordable, otherwise offer Shop shortcut
            string confirmKey = "box:" + theme.ThemeId;
            if (_services.Economy.Coins < theme.CoinPrice)
            {
                SetSelectedView(null);
                SetHelperMessage($"Need {theme.CoinPrice} Coins  •  Visit Shop or play levels");
                _services.Audio?.Play(BentoSfx.Blocked, pitchJitter: 0.02f);
                return;
            }

            if (!string.Equals(_pendingBuyConfirmId, confirmKey, StringComparison.OrdinalIgnoreCase))
            {
                _pendingBuyConfirmId = confirmKey;
                SetSelectedView(null);
                SetHelperMessage($"Tap again to unlock {theme.DisplayName} for {theme.CoinPrice} Coins");
                RebuildDrawerGrid();
                _services.Audio?.Play(BentoSfx.UiClick, pitchJitter: 0.04f);
                return;
            }

            _pendingBuyConfirmId = null;
            if (_services.Economy.TryBuyThemeWithCoins(theme.ThemeId, theme.CoinPrice))
            {
                PushUndoSnapshot();
                _draftBoxThemeId = theme.ThemeId;
                _services.MyBento.MarkAllUnlocksSeen();
                ApplyBoxThemeVisuals(_draftBoxThemeId);
                FlushAutoSave();
                UpdateStudioHeaderState();
                RebuildDrawerGrid();
                _services.Audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.02f);
                SetSelectedView(null);
                SetHelperMessage($"Unlocked {theme.DisplayName}!");
                bool reduced = _services.SaveData?.Settings != null && _services.SaveData.Settings.ReducedMotion;
                _unlockPopup?.Show(theme, _services.Audio, _services.Haptics, reduced);
            }
        }

        private void BuildDecorCards(BentoDecorCategory category)
        {
            var catalog = _services.BentoDecorCatalog;
            if (catalog == null) return;
            var items = catalog.GetByCategory(category);

            for (int i = 0; i < items.Count; i++)
            {
                var def = items[i];
                bool unlocked = _services.MyBento.IsItemUnlocked(def);
                bool confirming = string.Equals(_pendingBuyConfirmId, def.ItemId, StringComparison.OrdinalIgnoreCase);

                string badge = "";
                bool showCoin = false;
                bool showLock = false;
                Color tint = Color.white;

                if (!unlocked)
                {
                    if (def.UnlockType == BentoDecorUnlockType.LevelMilestone)
                    {
                        badge = $"Clear {def.RequiredCompletedLevels}";
                        showLock = true;
                        tint = LockedTint;
                    }
                    else
                    {
                        badge = confirming ? $"Buy {def.CoinPrice}?" : $"{def.CoinPrice}";
                        showCoin = true;
                        tint = confirming ? ConfirmBuyTint : LockedTint;
                    }
                }

                CreateDrawerCard(
                    def.DisplayName,
                    def.Sprite,
                    badge,
                    showCoinIcon: showCoin,
                    showLockIcon: showLock,
                    dimArt: !unlocked && def.UnlockType == BentoDecorUnlockType.LevelMilestone,
                    cardTint: tint,
                    onClick: () => HandleDecorCardClicked(def));
            }
        }

        private void HandleDecorCardClicked(BentoDecorItemDef def)
        {
            if (def == null || _services?.MyBento == null) return;
            if (_services.MyBento.IsItemUnlocked(def))
            {
                _pendingBuyConfirmId = null;
                SpawnItemFromDrawer(def);
                return;
            }

            if (def.UnlockType == BentoDecorUnlockType.LevelMilestone)
            {
                _pendingBuyConfirmId = null;
                int have = _services.Progression != null ? _services.Progression.CompletedCount : 0;
                SetSelectedView(null);
                SetHelperMessage($"Clear {def.RequiredCompletedLevels} levels to unlock ({have}/{def.RequiredCompletedLevels})");
                _services.Audio?.Play(BentoSfx.Blocked, pitchJitter: 0.03f);
                return;
            }

            if (_services.Economy.Coins < def.CoinPrice)
            {
                _pendingBuyConfirmId = null;
                SetSelectedView(null);
                SetHelperMessage($"Need {def.CoinPrice} Coins to unlock {def.DisplayName}");
                _services.Audio?.Play(BentoSfx.Blocked, pitchJitter: 0.03f);
                return;
            }

            if (!string.Equals(_pendingBuyConfirmId, def.ItemId, StringComparison.OrdinalIgnoreCase))
            {
                _pendingBuyConfirmId = def.ItemId;
                SetSelectedView(null);
                SetHelperMessage($"Tap again to unlock {def.DisplayName} for {def.CoinPrice} Coins");
                RebuildDrawerGrid();
                _services.Audio?.Play(BentoSfx.UiClick, pitchJitter: 0.04f);
                return;
            }

            _pendingBuyConfirmId = null;
            if (_services.MyBento.TryBuyDecorItem(def.ItemId))
            {
                _services.Audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.02f);
                RebuildDrawerGrid();
                SpawnItemFromDrawer(def);
                bool reduced = _services.SaveData?.Settings != null && _services.SaveData.Settings.ReducedMotion;
                string heading = def.Category == BentoDecorCategory.Food ? "NEW FOOD UNLOCKED!" : "NEW DECOR UNLOCKED!";
                string sub = def.Category == BentoDecorCategory.Food
                    ? "Added to your Bento Menu & ready to plate!"
                    : "Added to your Bento Decor & ready to style!";
                _unlockPopup?.ShowItem(def.Sprite, def.DisplayName, heading, sub, _services.Audio, _services.Haptics, reduced);
            }
        }

        private void CreateDrawerCard(
            string title,
            Sprite artSprite,
            string badgeText,
            bool showCoinIcon,
            bool showLockIcon,
            bool dimArt,
            Color cardTint,
            Action onClick)
        {
            var cardGo = new GameObject($"Card_{title}", typeof(RectTransform), typeof(Image), typeof(Button));
            cardGo.transform.SetParent(drawerGridContainer, false);

            var bg = cardGo.GetComponent<Image>();
            bg.sprite = navTabIdleSprite;
            bg.type = navTabIdleSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 2.0f;
            bg.color = cardTint;

            var btn = cardGo.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            BentoButtonFeedback.Attach(btn);

            // Centered item artwork
            var artGo = new GameObject("Art", typeof(RectTransform), typeof(Image));
            artGo.transform.SetParent(cardGo.transform, false);
            var artRt = artGo.GetComponent<RectTransform>();
            artRt.anchorMin = new Vector2(0.14f, 0.30f);
            artRt.anchorMax = new Vector2(0.86f, 0.90f);
            artRt.offsetMin = Vector2.zero;
            artRt.offsetMax = Vector2.zero;
            var artImg = artGo.GetComponent<Image>();
            artImg.sprite = artSprite;
            artImg.preserveAspect = true;
            artImg.color = dimArt ? new Color(0.75f, 0.72f, 0.68f, 0.52f) : Color.white;
            artImg.raycastTarget = false;

            // Lock overlay icon in top-right if milestone-locked
            if (showLockIcon && lockIconSprite != null)
            {
                var lkGo = new GameObject("Lock", typeof(RectTransform), typeof(Image));
                lkGo.transform.SetParent(cardGo.transform, false);
                var lrt = lkGo.GetComponent<RectTransform>();
                lrt.anchorMin = new Vector2(1f, 1f);
                lrt.anchorMax = new Vector2(1f, 1f);
                lrt.pivot = new Vector2(1f, 1f);
                lrt.anchoredPosition = new Vector2(-10f, -10f);
                lrt.sizeDelta = new Vector2(34f, 34f);
                var limg = lkGo.GetComponent<Image>();
                limg.sprite = lockIconSprite;
                limg.preserveAspect = true;
                limg.raycastTarget = false;
            }

            // Bottom label or price pill
            if (!string.IsNullOrEmpty(badgeText))
            {
                var rowGo = new GameObject("BadgeRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                rowGo.transform.SetParent(cardGo.transform, false);
                var rrt = rowGo.GetComponent<RectTransform>();
                rrt.anchorMin = new Vector2(0.06f, 0.05f);
                rrt.anchorMax = new Vector2(0.94f, 0.28f);
                rrt.offsetMin = Vector2.zero;
                rrt.offsetMax = Vector2.zero;

                var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.spacing = 5f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                if (showCoinIcon && coinIconSprite != null)
                {
                    var cGo = new GameObject("Coin", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                    cGo.transform.SetParent(rowGo.transform, false);
                    var le = cGo.GetComponent<LayoutElement>();
                    le.preferredWidth = 26f;
                    le.preferredHeight = 26f;
                    var crt = cGo.GetComponent<RectTransform>();
                    crt.sizeDelta = new Vector2(26f, 26f);
                    var cimg = cGo.GetComponent<Image>();
                    cimg.sprite = coinIconSprite;
                    cimg.preserveAspect = true;
                    cimg.raycastTarget = false;
                }

                var tGo = new GameObject("Badge", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
                tGo.transform.SetParent(rowGo.transform, false);
                var trt = tGo.GetComponent<RectTransform>();
                trt.sizeDelta = new Vector2(140f, 32f);
                var tle = tGo.GetComponent<LayoutElement>();
                tle.preferredWidth = -1f;
                tle.preferredHeight = 32f;
                var tmp = tGo.GetComponent<TextMeshProUGUI>();
                tmp.font = uiFont != null ? uiFont : bodyFont;
                tmp.text = badgeText;
                tmp.fontSize = 21f;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 15f;
                tmp.fontSizeMax = 21f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = TextDark;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;
            }
            else
            {
                var tGo = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
                tGo.transform.SetParent(cardGo.transform, false);
                var trt = tGo.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.06f, 0.05f);
                trt.anchorMax = new Vector2(0.94f, 0.28f);
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
                var tmp = tGo.GetComponent<TextMeshProUGUI>();
                tmp.font = bodyFont != null ? bodyFont : uiFont;
                tmp.text = title;
                tmp.fontSize = 19f;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 13f;
                tmp.fontSizeMax = 19f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = TextMuted;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.raycastTarget = false;
            }
        }

        private void StyleDrawerTab(Button btn, bool active)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null)
            {
                Sprite sp = active ? navTabActiveSprite : navTabIdleSprite;
                if (sp != null)
                {
                    img.sprite = sp;
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = 1.8f;
                }
                img.color = Color.white;
            }
            var lbl = btn.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                lbl.color = TextDark;
                lbl.fontStyle = FontStyles.Bold;
            }
        }

        private void UpdateStudioHeaderState()
        {
            if (itemCountText != null)
                itemCountText.text = $"{_draftItems.Count}/{MyBentoService.MaxPlacedItems}";
            if (undoButton != null)
                undoButton.interactable = _undoStack.Count > 0;
            if (clearAllButton != null)
                clearAllButton.interactable = _draftItems.Count > 0;
        }

        private void SetHelperMessage(string msg)
        {
            if (helperToastText != null)
                helperToastText.text = msg ?? "";
        }

        private void PushUndoSnapshot()
        {
            _undoStack.Add((_draftBoxThemeId, CloneList(_draftItems)));
            if (_undoStack.Count > MaxUndoSteps)
                _undoStack.RemoveAt(0);
            UpdateStudioHeaderState();
        }

        private void FlushAutoSave()
        {
            if (_services?.MyBento == null) return;
            _services.MyBento.SaveLayout(_draftBoxThemeId, _draftItems);
        }

        private static string ShortThemeName(string themeId, string fallback)
        {
            switch ((themeId ?? "").ToLowerInvariant())
            {
                case "ch1_hinoki": return "Hinoki";
                case "ch2_sakura": return "Sakura";
                case "ch3_bamboo": return "Bamboo";
                case "ch4_lacquer": return "Lacquer";
                case "ch5_matcha": return "Matcha";
                case "ch6_kintsugi": return "Kintsugi";
                default: return string.IsNullOrEmpty(fallback) ? "Box" : fallback;
            }
        }

        private static List<MyBentoItemPlacement> CloneList(List<MyBentoItemPlacement> src)
        {
            var copy = new List<MyBentoItemPlacement>(src != null ? src.Count : 0);
            if (src != null)
            {
                for (int i = 0; i < src.Count; i++)
                {
                    if (src[i] != null) copy.Add(src[i].Clone());
                }
            }
            return copy;
        }

        // Crash / background safety hooks: if OS suspends app mid-drag or mid-session, persist immediately!
        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && _isDecorating)
                FlushAutoSave();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && _isDecorating)
                FlushAutoSave();
        }

        private void OnDisable()
        {
            if (_isDecorating && _dirtyDuringDrag)
            {
                _dirtyDuringDrag = false;
                FlushAutoSave();
            }
        }
    }
}
