using System;
using System.Collections.Generic;
using Bento.Core.Model;
using Bento.Runtime.Input;
using Bento.Runtime.Rendering;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Renders an exact polyomino shape preview centered inside a Bottom Tray card
    /// using the piece's real food texture and crisp #5A3924 outline.
    /// </summary>
    public sealed class TrayPieceCardView : MonoBehaviour
    {
        private static readonly Color OutlineBrown = new Color(90f / 255f, 57f / 255f, 36f / 255f, 1f);
        private static readonly Color SoftShadowColor = new Color(0.16f, 0.08f, 0.03f, 0.28f);

        private RectTransform _previewContainer;
        private TrayDragRouter _router;
        private PieceDefinition _definition;
        private Texture2D _foodTexture;
        private Color _fallbackColor = Color.white;
        private readonly List<GameObject> _previewCells = new List<GameObject>();

        public int PieceId => _definition != null ? _definition.PieceId : -1;

        public void Initialize(
            PieceDefinition definition,
            FoodSkinCatalogConfig skinCatalog,
            ScrollRect parentScroll,
            DragController dragController,
            Action<int> onCardTapped)
        {
            _definition = definition;
            var entry = skinCatalog != null ? skinCatalog.GetEntry(definition.Skin) : null;
            _foodTexture = entry != null ? entry.PreviewTexture : null;
            _fallbackColor = entry != null ? entry.FallbackTint : Color.white;

            EnsureVisualRoot();

            _router = GetComponent<TrayDragRouter>();
            if (_router == null) _router = gameObject.AddComponent<TrayDragRouter>();
            _router.Bind(definition.PieceId, parentScroll, dragController, onCardTapped);

            RebuildPreview(definition.InitialTrayRotation, animate: false);
        }

        private void EnsureVisualRoot()
        {
            if (_previewContainer != null) return;
            var go = new GameObject("PreviewContainer", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            _previewContainer = go.GetComponent<RectTransform>();
            _previewContainer.anchorMin = Vector2.zero;
            _previewContainer.anchorMax = Vector2.one;
            _previewContainer.offsetMin = new Vector2(18f, 18f);
            _previewContainer.offsetMax = new Vector2(-18f, -18f);
        }

        public void RebuildPreview(int rotationSteps, bool animate)
        {
            if (_definition == null || _previewContainer == null) return;

            for (int i = 0; i < _previewCells.Count; i++)
            {
                if (_previewCells[i] != null) Destroy(_previewCells[i]);
            }
            _previewCells.Clear();

            var rot = _definition.Shape.GetRotation(rotationSteps);
            float areaSize = 142f;
            float cellPx = Mathf.Min(areaSize / Mathf.Max(rot.Width, rot.Height), 46f);
            float totalW = rot.Width * cellPx;
            float totalH = rot.Height * cellPx;

            // Pass 0: Soft drop shadow so the food piece rests naturally on the wooden tray
            for (int i = 0; i < rot.Cells.Count; i++)
            {
                var c = rot.Cells[i];
                var sh = new GameObject($"Shd_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                sh.transform.SetParent(_previewContainer, false);
                var rt = sh.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(cellPx + 7f, cellPx + 7f);
                rt.anchoredPosition = new Vector2(
                    (c.X + 0.5f) * cellPx - totalW * 0.5f + 4f,
                    (c.Y + 0.5f) * cellPx - totalH * 0.5f - 6f);
                var img = sh.GetComponent<UnityEngine.UI.Image>();
                img.color = SoftShadowColor;
                img.raycastTarget = false;
                _previewCells.Add(sh);
            }

            // Pass 1: Brown outline backing squares
            for (int i = 0; i < rot.Cells.Count; i++)
            {
                var c = rot.Cells[i];
                var bg = new GameObject($"Out_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                bg.transform.SetParent(_previewContainer, false);
                var rt = bg.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(cellPx + 7f, cellPx + 7f);
                rt.anchoredPosition = new Vector2(
                    (c.X + 0.5f) * cellPx - totalW * 0.5f,
                    (c.Y + 0.5f) * cellPx - totalH * 0.5f);
                var img = bg.GetComponent<UnityEngine.UI.Image>();
                img.color = OutlineBrown;
                img.raycastTarget = false;
                _previewCells.Add(bg);
            }

            // Pass 2: Food texture fill squares
            for (int i = 0; i < rot.Cells.Count; i++)
            {
                var c = rot.Cells[i];
                var fg = new GameObject($"Cell_{i}", typeof(RectTransform), typeof(RawImage));
                fg.transform.SetParent(_previewContainer, false);
                var rt = fg.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(cellPx - 1f, cellPx - 1f);
                rt.anchoredPosition = new Vector2(
                    (c.X + 0.5f) * cellPx - totalW * 0.5f,
                    (c.Y + 0.5f) * cellPx - totalH * 0.5f);
                var raw = fg.GetComponent<RawImage>();
                raw.texture = _foodTexture;
                raw.color = _foodTexture != null ? Color.white : _fallbackColor;
                raw.uvRect = new Rect(c.X * 0.45f, c.Y * 0.45f, 0.45f, 0.45f);
                raw.raycastTarget = false;
                _previewCells.Add(fg);
            }

            if (animate && gameObject.activeInHierarchy)
            {
                _previewContainer.localScale = Vector3.one * 0.88f;
                Tween.Scale(_previewContainer, Vector3.one, 0.14f, Ease.OutBack);
            }
        }
    }
}
