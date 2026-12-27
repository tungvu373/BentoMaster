using Bento.Core.Model;
using Bento.Core.Rules;
using Bento.Core.Sessions;
using Bento.Runtime.Rendering;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Zero-text Direct Gesture Tutorial for tutorial levels (TUT_01..TUT_05):
    /// Reads LevelData.Witness to guide the player directly with visual hand gestures:
    /// - When a tray piece needs rotation (e.g., Level 2): pulses a rotate ring + tapping hand on the exact piece in the tray.
    /// - When ready to place: glows the exact target footprint on the Bento board and glides the hand smoothly from tray -> target!
    /// </summary>
    public sealed class TutorialOverlay : MonoBehaviour
    {
        [SerializeField] private GameObject bannerRoot;
        [SerializeField] private TMP_Text hintText;
        [SerializeField] private RectTransform handPointer;
        [SerializeField] private Sprite rotateIconSprite;

        private GameSession _session;
        private BoardView _boardView;
        private TrayView _trayView;
        private Camera _worldCamera;
        private Camera _uiCamera;
        private RectTransform _overlayRect;
        private Image _rotateBadgeImage;
        private RectTransform _rotateBadgeRect;
        private bool _active;
        private bool _paused;
        private bool _reducedMotion;
        private float _animTime;
        private int _lastHighlightedPieceId = -1;
        private int _lastHighlightedRotation = -1;

        public void Configure(GameObject root, TMP_Text text, RectTransform hand, Sprite rotateIcon = null)
        {
            bannerRoot = root;
            hintText = text;
            handPointer = hand;
            if (rotateIcon != null) rotateIconSprite = rotateIcon;
        }

        public void BindSession(GameSession session, BoardView boardView, TrayView trayView, Camera worldCamera, bool reducedMotion)
        {
            _session = session;
            _boardView = boardView;
            _trayView = trayView;
            _worldCamera = worldCamera != null ? worldCamera : Camera.main;
            _reducedMotion = reducedMotion;
            _overlayRect = transform as RectTransform;
            var parentCanvas = GetComponentInParent<Canvas>();
            _uiCamera = parentCanvas != null && parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? parentCanvas.worldCamera : null;
            _animTime = 0f;
            _lastHighlightedPieceId = -1;
            _lastHighlightedRotation = -1;

            // Never show verbose text banner — pure direct visual gestures!
            if (bannerRoot != null) bannerRoot.SetActive(false);

            bool shouldShow = _session != null
                              && _session.Level != null
                              && _session.Level.IsTutorial
                              && _session.Level.Witness != null
                              && _session.Level.Witness.Placements != null
                              && _session.Level.Witness.Placements.Count > 0;

            _active = shouldShow;
            _paused = false;
            if (!_active)
            {
                Hide();
                return;
            }

            gameObject.SetActive(true);
            EnsureRotateBadge();
            if (handPointer != null)
            {
                handPointer.gameObject.SetActive(true);
                handPointer.SetAsLastSibling();
            }
        }

        /// <summary>Backwards-compatible overload (hides old text banner).</summary>
        public void ShowForLevel(LevelData level, bool reducedMotion)
        {
            _reducedMotion = reducedMotion;
            if (bannerRoot != null) bannerRoot.SetActive(false);
            if (level == null || !level.IsTutorial)
                Hide();
        }

        public void SetPaused(bool paused)
        {
            _paused = paused;
            if (_paused)
            {
                if (handPointer != null) handPointer.gameObject.SetActive(false);
                if (_rotateBadgeRect != null) _rotateBadgeRect.gameObject.SetActive(false);
            }
        }

        public void Hide()
        {
            _active = false;
            ClearTargetHighlight();
            if (bannerRoot != null) bannerRoot.SetActive(false);
            if (handPointer != null) handPointer.gameObject.SetActive(false);
            if (_rotateBadgeRect != null) _rotateBadgeRect.gameObject.SetActive(false);
        }

        private void EnsureRotateBadge()
        {
            if (_rotateBadgeRect != null || handPointer == null) return;
            var go = new GameObject("TutorialRotateBadge", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            _rotateBadgeRect = go.GetComponent<RectTransform>();
            _rotateBadgeRect.sizeDelta = new Vector2(88f, 88f);
            _rotateBadgeImage = go.GetComponent<Image>();
            _rotateBadgeImage.sprite = rotateIconSprite;
            _rotateBadgeImage.preserveAspect = true;
            _rotateBadgeImage.color = new Color(1f, 0.92f, 0.55f, 0.95f);
            _rotateBadgeImage.raycastTarget = false;
            go.SetActive(false);
        }

        private void ClearTargetHighlight()
        {
            if (_lastHighlightedPieceId >= 0)
            {
                _boardView?.GhostView?.HideHintHighlight();
                _lastHighlightedPieceId = -1;
                _lastHighlightedRotation = -1;
            }
        }

        private void Update()
        {
            if (!_active || _paused || _session == null || _session.IsWon || _boardView == null || _trayView == null || handPointer == null)
                return;

            // For Level 3..5 (3+ tutorial levels), stop guiding once player places their first piece;
            // for Level 1 & Level 2 (core Drag & Rotate basics), guide every piece seamlessly!
            int maxGuidedPieces = (_session.Level.LevelId == "TUT_01" || _session.Level.LevelId == "TUT_02")
                ? _session.Level.Pieces.Count
                : 1;

            if (_session.PlacedCount >= maxGuidedPieces)
            {
                Hide();
                return;
            }

            // Pause hand visually while player is actively dragging a piece
            if (_session.IsDragging)
            {
                handPointer.gameObject.SetActive(false);
                if (_rotateBadgeRect != null) _rotateBadgeRect.gameObject.SetActive(false);
                return;
            }

            // Find first witness placement whose piece is still in tray AND whose target cells are still free
            // (so alternate valid player placements never make the hand point at an occupied/invalid cell!)
            PiecePlacement? nextTarget = null;
            var witness = _session.Level.Witness.Placements;
            for (int i = 0; i < witness.Count; i++)
            {
                var wp = witness[i];
                if (!_session.IsPiecePlaced(wp.PieceId)
                    && PackingRules.EvaluatePlacement(_session.Level, _session.OccupancyMask, wp.PieceId, wp.Origin, wp.Rotation).IsValid)
                {
                    nextTarget = wp;
                    break;
                }
            }

            if (!nextTarget.HasValue)
            {
                Hide();
                return;
            }

            var target = nextTarget.Value;
            if (!_trayView.TryGetCardRect(target.PieceId, out var cardRect))
            {
                handPointer.gameObject.SetActive(false);
                return;
            }

            if (!_session.Level.TryGetPiece(target.PieceId, out var def))
                return;

            if (_overlayRect == null) _overlayRect = transform as RectTransform;

            // Compute start local position right over the tray card
            Vector2 trayScreen = RectTransformUtility.WorldToScreenPoint(_uiCamera, cardRect.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRect, trayScreen, _uiCamera, out Vector2 startLocal);

            // Check if piece needs rotation in tray first!
            int currentRot = _session.GetTrayRotation(target.PieceId);
            int targetRotCount = def.Shape.DistinctRotationCount;
            bool needsRotate = targetRotCount > 1 && ((currentRot % targetRotCount) != (target.Rotation % targetRotCount));

            _animTime += Time.unscaledDeltaTime;
            handPointer.gameObject.SetActive(true);

            if (needsRotate)
            {
                ClearTargetHighlight();
                // Show crisp Tap-to-Rotate gesture right on the tray piece!
                if (_rotateBadgeRect != null)
                {
                    _rotateBadgeRect.gameObject.SetActive(rotateIconSprite != null);
                    _rotateBadgeRect.anchoredPosition = startLocal + new Vector2(0f, 38f);
                    if (!_reducedMotion)
                        _rotateBadgeRect.localRotation = Quaternion.Euler(0f, 0f, -(_animTime * 110f) % 360f);
                }

                float tapPhase = (_animTime * 1.6f) % 1f;
                float press = tapPhase < 0.35f ? Mathf.Sin((tapPhase / 0.35f) * Mathf.PI) : 0f;
                Vector2 handOffset = new Vector2(22f, -34f + press * 18f);
                handPointer.anchoredPosition = startLocal + handOffset;
                handPointer.localScale = Vector3.one * (1f - press * 0.14f);
            }
            else
            {
                if (_rotateBadgeRect != null) _rotateBadgeRect.gameObject.SetActive(false);

                // Glow target footprint on the board using GhostView's built-in highlight!
                if (_lastHighlightedPieceId != target.PieceId || _lastHighlightedRotation != target.Rotation)
                {
                    _boardView.GhostView?.ShowHintHighlight(_session.Level, target);
                    _lastHighlightedPieceId = target.PieceId;
                    _lastHighlightedRotation = target.Rotation;
                }

                // Compute world center of the target piece placement on the Bento board
                var rot = def.Shape.GetRotation(target.Rotation);
                Vector3 targetLocalGrid = new Vector3(target.Origin.X + rot.Width * 0.5f, target.Origin.Y + rot.Height * 0.5f, 0f);
                Vector3 targetWorld = _boardView.transform.TransformPoint(targetLocalGrid);
                Vector2 targetScreen = _worldCamera != null
                    ? (Vector2)_worldCamera.WorldToScreenPoint(targetWorld)
                    : new Vector2(Screen.width * 0.5f, Screen.height * 0.55f);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRect, targetScreen, _uiCamera, out Vector2 endLocal);

                Vector2 handAnchorBias = new Vector2(20f, -32f);
                if (_reducedMotion)
                {
                    handPointer.anchoredPosition = Vector2.Lerp(startLocal, endLocal, 0.5f) + handAnchorBias;
                    handPointer.localScale = Vector3.one;
                }
                else
                {
                    // Smooth 1.85s cycle: press (0..0.18) -> glide (0.18..0.76) -> hold/release (0.76..1.0)
                    float cycle = (_animTime % 1.85f) / 1.85f;
                    float tGlide = Mathf.Clamp01((cycle - 0.16f) / 0.60f);
                    float smooth = tGlide * tGlide * (3f - 2f * tGlide);
                    Vector2 pos = Vector2.Lerp(startLocal, endLocal, smooth) + handAnchorBias;
                    // Gentle upward arc during drag
                    pos.y += Mathf.Sin(smooth * Mathf.PI) * 36f;

                    float scale = cycle < 0.16f
                        ? Mathf.Lerp(1.04f, 0.88f, cycle / 0.16f)
                        : (cycle < 0.78f ? 0.88f : Mathf.Lerp(0.88f, 1.04f, (cycle - 0.78f) / 0.22f));

                    handPointer.anchoredPosition = pos;
                    handPointer.localScale = Vector3.one * scale;
                }
            }
        }
    }
}
