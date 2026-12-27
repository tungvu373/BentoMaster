using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;
using UnityEngine;

namespace Bento.Runtime.Rendering
{
    /// <summary>
    /// Builds the procedural Bento Box frame (using 9-sliced authentic chapter wood theme sprites),
    /// warm cream interior grid cells, and wooden blocked-cell dividers for any board size 2x2..8x8.
    /// Board world space places cell (x, y) centered at (x + 0.5, y + 0.5) relative to BoardOrigin.
    /// </summary>
    public sealed class BentoBoxBuilder : MonoBehaviour
    {
        [SerializeField] private float frameRimThickness = 0.34f;
        [SerializeField] private string backgroundLayer = "BoardBackground";
        [SerializeField] private string frameLayer = "BoxFrame";

        private readonly List<GameObject> _spawned = new List<GameObject>();
        private SpriteRenderer _frameRenderer;
        private SpriteRenderer _shadowRenderer;
        private LevelData _currentLevel;
        private BoxThemeEntry _currentTheme;

        public Bounds WorldBounds { get; private set; }

        public void BuildBox(LevelData level, BoxThemeEntry theme)
        {
            Clear();
            _currentLevel = level;
            _currentTheme = theme;
            if (level == null) return;

            int w = level.Width;
            int h = level.Height;
            Vector3 center = new Vector3(w * 0.5f, h * 0.5f, 0f);

            // 1. Soft drop shadow underneath Bento Box
            var shadowGo = new GameObject("BoxShadow");
            shadowGo.transform.SetParent(transform, false);
            shadowGo.transform.localPosition = center + new Vector3(0.08f, -0.14f, 0.05f);
            _shadowRenderer = shadowGo.AddComponent<SpriteRenderer>();
            if (theme != null && theme.FrameSprite9Slice != null)
            {
                _shadowRenderer.sprite = theme.FrameSprite9Slice;
                _shadowRenderer.drawMode = SpriteDrawMode.Sliced;
                _shadowRenderer.size = new Vector2(w + frameRimThickness * 2.15f, h + frameRimThickness * 2.15f);
            }
            _shadowRenderer.color = new Color(0.16f, 0.09f, 0.04f, 0.24f);
            _shadowRenderer.sortingLayerName = backgroundLayer;
            _shadowRenderer.sortingOrder = 0;
            _spawned.Add(shadowGo);

            // 2. Interior cell tiles & blocked dividers
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool isBlocked = (level.BlockedMask & BitMath.BitAt(x, y, w)) != 0UL;
                    var cellGo = new GameObject(isBlocked ? $"Blocked_{x}_{y}" : $"Cell_{x}_{y}");
                    cellGo.transform.SetParent(transform, false);
                    cellGo.transform.localPosition = new Vector3(x + 0.5f, y + 0.5f, 0f);

                    var sr = cellGo.AddComponent<SpriteRenderer>();
                    if (isBlocked)
                    {
                        sr.sprite = theme != null ? theme.BlockedCellSprite : null;
                        sr.color = Color.white;
                        sr.sortingLayerName = frameLayer;
                        sr.sortingOrder = 5;
                        cellGo.transform.localScale = Vector3.one * 0.96f;
                    }
                    else
                    {
                        sr.sprite = theme != null ? theme.InteriorCellSprite : null;
                        sr.color = theme != null ? theme.InteriorTint : new Color(0.98f, 0.94f, 0.86f, 1f);
                        sr.sortingLayerName = backgroundLayer;
                        sr.sortingOrder = 2;
                        cellGo.transform.localScale = Vector3.one * 0.985f;
                    }
                    _spawned.Add(cellGo);
                }
            }

            // 3. Outer 9-sliced wooden bento frame wrapping exact [0..w] x [0..h]
            var frameGo = new GameObject("WoodenFrame");
            frameGo.transform.SetParent(transform, false);
            frameGo.transform.localPosition = center + new Vector3(0f, 0f, -0.02f);
            _frameRenderer = frameGo.AddComponent<SpriteRenderer>();
            if (theme != null && theme.FrameSprite9Slice != null)
            {
                _frameRenderer.sprite = theme.FrameSprite9Slice;
                _frameRenderer.drawMode = SpriteDrawMode.Sliced;
                _frameRenderer.size = new Vector2(w + frameRimThickness * 2f, h + frameRimThickness * 2f);
            }
            _frameRenderer.color = Color.white;
            _frameRenderer.sortingLayerName = frameLayer;
            _frameRenderer.sortingOrder = 10;
            _spawned.Add(frameGo);

            Vector3 worldCenter = transform.TransformPoint(center);
            Vector3 totalSize = new Vector3(w + frameRimThickness * 2.3f, h + frameRimThickness * 2.3f, 0.5f);
            WorldBounds = new Bounds(worldCenter, totalSize);
        }

        public void ApplyTheme(BoxThemeEntry theme)
        {
            if (_currentLevel != null && theme != null)
                BuildBox(_currentLevel, theme);
        }

        public void Clear()
        {
            for (int i = 0; i < _spawned.Count; i++)
            {
                if (_spawned[i] != null) Destroy(_spawned[i]);
            }
            _spawned.Clear();
            _frameRenderer = null;
            _shadowRenderer = null;
        }
    }
}
