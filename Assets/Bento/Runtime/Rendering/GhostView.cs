using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;
using UnityEngine;

namespace Bento.Runtime.Rendering
{
    /// <summary>
    /// Renders snap ghost preview cells on the board:
    /// - Valid: soft warm green (alpha ~0.46 so food and board stay super legible)
    /// - Invalid: crisp soft red/coral warning cell
    /// </summary>
    public sealed class GhostView : MonoBehaviour
    {
        [SerializeField] private Sprite validCellSprite;
        [SerializeField] private Sprite invalidCellSprite;
        [SerializeField] private Color validColor = new Color(0.55f, 0.92f, 0.58f, 0.52f);
        [SerializeField] private Color invalidColor = new Color(0.95f, 0.36f, 0.32f, 0.62f);
        [SerializeField] private Color hintColor = new Color(1.0f, 0.85f, 0.25f, 0.72f);

        private readonly List<SpriteRenderer> _pool = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _hintPool = new List<SpriteRenderer>();

        public void ConfigureSprites(Sprite validSprite, Sprite invalidSprite)
        {
            validCellSprite = validSprite;
            invalidCellSprite = invalidSprite;
        }

        public void ShowPreview(LevelData level, PlacementPreview? preview)
        {
            if (level == null || !preview.HasValue || !level.TryGetPiece(preview.Value.PieceId, out var piece))
            {
                HidePreview();
                return;
            }

            var p = preview.Value;
            var rot = piece.Shape.GetRotation(p.Rotation);
            int needed = rot.Cells.Count;
            EnsurePool(_pool, needed, "GhostCell", 5);

            for (int i = 0; i < _pool.Count; i++)
            {
                if (i < needed)
                {
                    var cell = rot.Cells[i];
                    int gx = p.Origin.X + cell.X;
                    int gy = p.Origin.Y + cell.Y;
                    bool inBounds = gx >= 0 && gx < level.Width && gy >= 0 && gy < level.Height;

                    var sr = _pool[i];
                    sr.gameObject.SetActive(inBounds);
                    if (inBounds)
                    {
                        sr.transform.localPosition = new Vector3(gx + 0.5f, gy + 0.5f, -0.01f);
                        sr.sprite = p.IsValid ? validCellSprite : invalidCellSprite;
                        sr.color = p.IsValid ? validColor : invalidColor;
                    }
                }
                else
                {
                    _pool[i].gameObject.SetActive(false);
                }
            }
        }

        public void HidePreview()
        {
            for (int i = 0; i < _pool.Count; i++)
                _pool[i].gameObject.SetActive(false);
        }

        public void ShowHintHighlight(LevelData level, PiecePlacement placement)
        {
            if (level == null || !level.TryGetPiece(placement.PieceId, out var piece)) return;
            var rot = piece.Shape.GetRotation(placement.Rotation);
            EnsurePool(_hintPool, rot.Cells.Count, "HintCell", 8);

            for (int i = 0; i < _hintPool.Count; i++)
            {
                if (i < rot.Cells.Count)
                {
                    var c = rot.Cells[i];
                    var sr = _hintPool[i];
                    sr.gameObject.SetActive(true);
                    sr.transform.localPosition = new Vector3(placement.Origin.X + c.X + 0.5f, placement.Origin.Y + c.Y + 0.5f, -0.015f);
                    sr.sprite = validCellSprite;
                    sr.color = hintColor;
                }
                else
                {
                    _hintPool[i].gameObject.SetActive(false);
                }
            }
        }

        public void HideHintHighlight()
        {
            for (int i = 0; i < _hintPool.Count; i++)
                _hintPool[i].gameObject.SetActive(false);
        }

        private void EnsurePool(List<SpriteRenderer> list, int needed, string prefix, int order)
        {
            while (list.Count < needed)
            {
                var go = new GameObject($"{prefix}_{list.Count}");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingLayerName = "GhostPreview";
                sr.sortingOrder = order;
                go.transform.localScale = Vector3.one * 0.95f;
                go.SetActive(false);
                list.Add(sr);
            }
        }
    }
}
