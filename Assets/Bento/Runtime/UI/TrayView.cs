using System.Collections.Generic;
using Bento.Core.Model;
using Bento.Core.Sessions;
using Bento.Runtime.Feedback;
using Bento.Runtime.Input;
using Bento.Runtime.Rendering;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    public sealed class TrayView : MonoBehaviour
    {
        private static readonly Color TransparentHitboxColor = new Color(1f, 1f, 1f, 0f);

        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform contentRoot;
        [SerializeField] private Sprite cardBackgroundSprite;
        [SerializeField] private FoodSkinCatalogConfig skinCatalog;
        [SerializeField] private Image trayBackgroundImage;

        private readonly Dictionary<int, TrayPieceCardView> _cards = new Dictionary<int, TrayPieceCardView>();
        private readonly Dictionary<int, CanvasGroup> _cardGroups = new Dictionary<int, CanvasGroup>();
        private GameSession _session;
        private DragController _dragController;
        private AudioService _audioService;
        private HapticService _hapticService;

        public RectTransform DropZoneRect => scrollRect != null ? scrollRect.GetComponent<RectTransform>() : GetComponent<RectTransform>();

        public bool TryGetCardRect(int pieceId, out RectTransform cardRect)
        {
            if (_cards.TryGetValue(pieceId, out var card) && card != null && card.gameObject.activeInHierarchy)
            {
                cardRect = card.transform as RectTransform;
                return cardRect != null;
            }
            cardRect = null;
            return false;
        }

        public void Configure(ScrollRect scroll, RectTransform content, Sprite cardBg, FoodSkinCatalogConfig skins, Image trayBgImg = null)
        {
            scrollRect = scroll;
            contentRoot = content;
            cardBackgroundSprite = cardBg;
            skinCatalog = skins;
            if (trayBgImg != null) trayBackgroundImage = trayBgImg;
        }

        public void ApplyTheme(BoxThemeEntry theme)
        {
            if (theme == null || theme.TrayPanelSprite == null) return;
            if (trayBackgroundImage == null)
                trayBackgroundImage = GetComponent<Image>();
            if (trayBackgroundImage == null && scrollRect != null)
                trayBackgroundImage = scrollRect.GetComponent<Image>();
            if (trayBackgroundImage == null) return;

            trayBackgroundImage.sprite = theme.TrayPanelSprite;
            trayBackgroundImage.type = Image.Type.Sliced;
            trayBackgroundImage.color = Color.white;
        }

        public void BindSession(GameSession session, DragController dragController, AudioService audio, HapticService haptics)
        {
            UnbindSession();
            _session = session;
            _dragController = dragController;
            _audioService = audio;
            _hapticService = haptics;
            if (_session == null || contentRoot == null) return;

            ClearCards();

            for (int i = 0; i < _session.Level.Pieces.Count; i++)
            {
                var def = _session.Level.Pieces[i];

                // Transparent hit-box slot so the food piece rests directly on the wooden tray (no white square box!)
                var cardGo = new GameObject($"TrayCard_{def.PieceId}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement), typeof(CanvasGroup));
                cardGo.transform.SetParent(contentRoot, false);

                var le = cardGo.GetComponent<LayoutElement>();
                le.preferredWidth = 172f;
                le.preferredHeight = 172f;
                le.minWidth = 156f;
                le.minHeight = 156f;

                var hitImg = cardGo.GetComponent<UnityEngine.UI.Image>();
                hitImg.color = TransparentHitboxColor;
                hitImg.raycastTarget = true;

                var card = cardGo.AddComponent<TrayPieceCardView>();
                card.Initialize(def, skinCatalog, scrollRect, _dragController, HandleCardTapped);

                _cards[def.PieceId] = card;
                _cardGroups[def.PieceId] = cardGo.GetComponent<CanvasGroup>();
            }

            _session.OnPiecePlaced += HandlePiecePlaced;
            _session.OnPieceRemoved += HandlePieceRemoved;
            _session.OnTrayPieceRotated += HandleTrayPieceRotated;
            _session.OnDragStarted += HandleDragStarted;
            _session.OnDragEnded += HandleDragEnded;
            _session.OnSessionReset += SyncVisibility;

            SyncVisibility();

            if (scrollRect != null)
            {
                Canvas.ForceUpdateCanvases();
                scrollRect.horizontalNormalizedPosition = 0f;
            }
        }

        private void HandleCardTapped(int pieceId)
        {
            if (_session == null || _session.IsWon || _session.IsDragging) return;
            if (_session.TryRotateTrayPiece(pieceId, 1))
            {
                _audioService?.Play(BentoSfx.Rotate);
                _hapticService?.PlayLight();
            }
        }

        private void HandlePiecePlaced(PiecePlacement pl)
        {
            if (_cards.TryGetValue(pl.PieceId, out var card))
                card.gameObject.SetActive(false);
            ResetCardGroup(pl.PieceId);
        }

        private void HandlePieceRemoved(int pieceId)
        {
            if (_cards.TryGetValue(pieceId, out var card))
            {
                card.gameObject.SetActive(true);
                ResetCardGroup(pieceId);
                card.RebuildPreview(_session.GetTrayRotation(pieceId), animate: false);
            }
        }

        private void HandleTrayPieceRotated(int pieceId, int newRot)
        {
            if (_cards.TryGetValue(pieceId, out var card))
                card.RebuildPreview(newRot, animate: true);
        }

        private void HandleDragStarted(DragTransaction tx)
        {
            // CRITICAL: Keep card GameObject ACTIVE during drag (fade via CanvasGroup) so UI pointer events stay healthy!
            if (tx.Source == DragSource.Tray && _cardGroups.TryGetValue(tx.PieceId, out var cg))
            {
                cg.alpha = 0.28f;
                cg.blocksRaycasts = false;
            }
        }

        private void HandleDragEnded(int pieceId, bool committed)
        {
            if (_session == null) return;
            bool placed = _session.IsPiecePlaced(pieceId);
            if (_cards.TryGetValue(pieceId, out var card))
            {
                card.gameObject.SetActive(!placed);
                ResetCardGroup(pieceId);
                if (!placed)
                    card.RebuildPreview(_session.GetTrayRotation(pieceId), animate: false);
            }
        }

        private void ResetCardGroup(int pieceId)
        {
            if (_cardGroups.TryGetValue(pieceId, out var cg))
            {
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
            }
        }

        private void SyncVisibility()
        {
            if (_session == null) return;
            foreach (var kvp in _cards)
            {
                bool placed = _session.IsPiecePlaced(kvp.Key);
                kvp.Value.gameObject.SetActive(!placed);
                ResetCardGroup(kvp.Key);
                if (!placed)
                    kvp.Value.RebuildPreview(_session.GetTrayRotation(kvp.Key), animate: false);
            }
        }

        private void ClearCards()
        {
            foreach (var kvp in _cards)
            {
                if (kvp.Value != null) Destroy(kvp.Value.gameObject);
            }
            _cards.Clear();
            _cardGroups.Clear();
        }

        private void UnbindSession()
        {
            if (_session == null) return;
            _session.OnPiecePlaced -= HandlePiecePlaced;
            _session.OnPieceRemoved -= HandlePieceRemoved;
            _session.OnTrayPieceRotated -= HandleTrayPieceRotated;
            _session.OnDragStarted -= HandleDragStarted;
            _session.OnDragEnded -= HandleDragEnded;
            _session.OnSessionReset -= SyncVisibility;
            _session = null;
        }

        private void OnDestroy()
        {
            UnbindSession();
        }
    }
}
