using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;
using Bento.Core.Sessions;
using UnityEngine;

namespace Bento.Runtime.Rendering
{
    /// <summary>
    /// Coordinates board visual objects: BentoBoxBuilder, GhostView, active PieceViews, and on-piece rotate ring.
    /// Converts World coordinates <-> Grid Int2 coordinates cleanly.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        [SerializeField] private BentoBoxBuilder boxBuilder;
        [SerializeField] private GhostView ghostView;
        [SerializeField] private FoodSkinCatalogConfig skinCatalog;
        [SerializeField] private ChapterThemeConfig themeConfig;
        [SerializeField] private Sprite rotateRingSprite;

        private readonly Dictionary<int, PieceView> _pieceViews = new Dictionary<int, PieceView>();
        private GameSession _session;
        private Transform _piecesContainer;
        private SpriteRenderer _rotateRingRenderer;
        private bool _reducedMotion;

        public BentoBoxBuilder BoxBuilder => boxBuilder;
        public GhostView GhostView => ghostView;
        public BoxThemeEntry CurrentTheme { get; private set; }
        public Bounds BoxWorldBounds => boxBuilder != null ? boxBuilder.WorldBounds : new Bounds(transform.position, Vector3.one * 4f);

        public void Configure(
            BentoBoxBuilder box,
            GhostView ghost,
            FoodSkinCatalogConfig skins,
            ChapterThemeConfig themes,
            Sprite rotateRing)
        {
            boxBuilder = box;
            ghostView = ghost;
            skinCatalog = skins;
            themeConfig = themes;
            rotateRingSprite = rotateRing;
        }

        public void SetReducedMotion(bool reducedMotion) => _reducedMotion = reducedMotion;

        public void BindSession(GameSession session, string activeThemeId)
        {
            UnbindSession();
            _session = session;
            if (_session == null) return;

            EnsureContainers();
            ClearPieces();

            var theme = themeConfig != null
                ? (themeConfig.GetTheme(activeThemeId) ?? themeConfig.GetThemeByChapter(session.Level.ChapterId))
                : null;
            CurrentTheme = theme;

            boxBuilder.BuildBox(session.Level, theme);
            ghostView.HidePreview();
            ghostView.HideHintHighlight();
            HideSelectionRing();

            // Create PieceView instances (hidden while in tray, shown when dragging or placed)
            for (int i = 0; i < session.Level.Pieces.Count; i++)
            {
                var def = session.Level.Pieces[i];
                var go = new GameObject($"Piece_{def.PieceId}");
                go.transform.SetParent(_piecesContainer, false);
                var pv = go.AddComponent<PieceView>();
                pv.Initialize(def, skinCatalog);
                go.SetActive(false);
                _pieceViews[def.PieceId] = pv;
            }

            _session.OnPiecePlaced += HandlePiecePlaced;
            _session.OnPieceRemoved += HandlePieceRemoved;
            _session.OnDragUpdated += HandleDragUpdated;
            _session.OnDragEnded += HandleDragEnded;
            _session.OnSessionReset += SyncAllFromSession;

            SyncAllFromSession();
        }

        public BoxThemeEntry ApplyTheme(string themeId)
        {
            if (themeConfig == null || boxBuilder == null) return null;
            var theme = themeConfig.GetTheme(themeId);
            if (theme != null)
            {
                CurrentTheme = theme;
                boxBuilder.ApplyTheme(theme);
            }
            return theme;
        }

        public bool TryGetPieceView(int pieceId, out PieceView view) => _pieceViews.TryGetValue(pieceId, out view);

        public Vector3 GridOriginToLocal(Int2 origin) => new Vector3(origin.X, origin.Y, 0f);
        public Vector3 GridOriginToWorld(Int2 origin) => transform.TransformPoint(new Vector3(origin.X, origin.Y, 0f));

        public Int2 WorldToGridCell(Vector3 worldPos)
        {
            Vector3 local = transform.InverseTransformPoint(worldPos);
            return new Int2(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y));
        }

        /// <summary>
        /// Computes nearest snapped grid origin for a dragged piece whose center is at <paramref name="worldCenter"/>.
        /// </summary>
        public Int2 WorldCenterToSnapOrigin(Vector3 worldCenter, PieceDefinition def, int rotation)
        {
            Vector3 localCenter = transform.InverseTransformPoint(worldCenter);
            var rot = def.Shape.GetRotation(rotation);
            float originX = localCenter.x - rot.Width * 0.5f;
            float originY = localCenter.y - rot.Height * 0.5f;
            return new Int2(Mathf.RoundToInt(originX), Mathf.RoundToInt(originY));
        }

        public bool IsWorldPointNearBoard(Vector3 worldPos, float marginCells = 1.15f)
        {
            if (_session == null) return false;
            Vector3 local = transform.InverseTransformPoint(worldPos);
            return local.x >= -marginCells && local.x <= _session.Level.Width + marginCells
                   && local.y >= -marginCells && local.y <= _session.Level.Height + marginCells;
        }

        /// <summary>
        /// Exact integer-cell hit test (NEVER sprite alpha!). Returns pieceId placed at the tapped grid cell.
        /// </summary>
        public bool TryHitTestPlacedPiece(Vector3 worldPos, out int pieceId)
        {
            pieceId = -1;
            if (_session == null) return false;

            Int2 cell = WorldToGridCell(worldPos);
            if (cell.X < 0 || cell.X >= _session.Level.Width || cell.Y < 0 || cell.Y >= _session.Level.Height)
                return false;

            ulong bit = BitMath.BitAt(cell.X, cell.Y, _session.Level.Width);
            foreach (var kvp in _session.PlacedPieces)
            {
                if ((kvp.Value.BoardMask & bit) != 0UL)
                {
                    pieceId = kvp.Key;
                    return true;
                }
            }
            return false;
        }

        public void ShowSelectionRing(int pieceId)
        {
            if (_rotateRingRenderer == null || _session == null) return;
            if (!_session.TryGetPlacement(pieceId, out var pl) || !_pieceViews.TryGetValue(pieceId, out var pv))
            {
                HideSelectionRing();
                return;
            }

            Vector3 localCenter = GridOriginToLocal(pl.Origin) + pv.GetLocalCenter();
            _rotateRingRenderer.transform.localPosition = localCenter + new Vector3(0f, 0f, -0.05f);
            _rotateRingRenderer.gameObject.SetActive(true);
        }

        public void HideSelectionRing()
        {
            if (_rotateRingRenderer != null)
                _rotateRingRenderer.gameObject.SetActive(false);
        }

        private void EnsureContainers()
        {
            if (_piecesContainer == null)
            {
                var go = new GameObject("PiecesContainer");
                go.transform.SetParent(transform, false);
                _piecesContainer = go.transform;
            }

            if (_rotateRingRenderer == null)
            {
                var ringGo = new GameObject("OnPieceRotateRing");
                ringGo.transform.SetParent(transform, false);
                _rotateRingRenderer = ringGo.AddComponent<SpriteRenderer>();
                _rotateRingRenderer.sprite = rotateRingSprite;
                _rotateRingRenderer.sortingLayerName = "OnPieceUI";
                _rotateRingRenderer.sortingOrder = 5;
                _rotateRingRenderer.color = new Color(1f, 1f, 1f, 0.92f);
                ringGo.transform.localScale = Vector3.one * 0.24f;
                ringGo.SetActive(false);
            }
        }

        private void SyncAllFromSession()
        {
            if (_session == null) return;
            HideSelectionRing();
            ghostView?.HidePreview();
            ghostView?.HideHintHighlight();

            foreach (var kvp in _pieceViews)
            {
                if (_session.TryGetPlacement(kvp.Key, out var pl))
                {
                    kvp.Value.gameObject.SetActive(true);
                    kvp.Value.SetRotationImmediate(pl.Rotation);
                    kvp.Value.SetDraggingState(false, reducedMotion: true);
                    kvp.Value.MoveToLocal(GridOriginToLocal(pl.Origin), animate: false, reducedMotion: true);
                }
                else
                {
                    kvp.Value.gameObject.SetActive(false);
                }
            }
        }

        private void HandlePiecePlaced(PiecePlacement pl)
        {
            if (!_pieceViews.TryGetValue(pl.PieceId, out var pv)) return;
            pv.gameObject.SetActive(true);
            pv.SetRotationImmediate(pl.Rotation);
            pv.SetDraggingState(false, _reducedMotion);
            pv.MoveToLocal(GridOriginToLocal(pl.Origin), animate: true, _reducedMotion);
            pv.PlayPlacePop(_reducedMotion);
            ghostView?.HideHintHighlight();
        }

        private void HandlePieceRemoved(int pieceId)
        {
            if (_pieceViews.TryGetValue(pieceId, out var pv))
                pv.gameObject.SetActive(false);
            HideSelectionRing();
        }

        private void HandleDragUpdated(DragTransaction tx, PlacementPreview? preview)
        {
            ghostView?.ShowPreview(_session.Level, preview);
        }

        private void HandleDragEnded(int pieceId, bool committed)
        {
            ghostView?.HidePreview();
            if (!_session.IsPiecePlaced(pieceId) && _pieceViews.TryGetValue(pieceId, out var pv))
                pv.gameObject.SetActive(false);
        }

        private void ClearPieces()
        {
            foreach (var kvp in _pieceViews)
            {
                if (kvp.Value != null) Destroy(kvp.Value.gameObject);
            }
            _pieceViews.Clear();
        }

        private void UnbindSession()
        {
            if (_session == null) return;
            _session.OnPiecePlaced -= HandlePiecePlaced;
            _session.OnPieceRemoved -= HandlePieceRemoved;
            _session.OnDragUpdated -= HandleDragUpdated;
            _session.OnDragEnded -= HandleDragEnded;
            _session.OnSessionReset -= SyncAllFromSession;
            _session = null;
        }

        private void OnDestroy()
        {
            UnbindSession();
        }
    }
}
