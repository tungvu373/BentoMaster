using UnityEngine;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Keeps mobile-portrait UI inside a centered max-width column (default 1080px at 1080x1920 Expand Canvas)
    /// so HUD, Menu, and Popups NEVER squash, stretch, or overlap when viewed on wide tablets or 16:9 Editor Game View!
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class ResponsivePortraitContainer : MonoBehaviour
    {
        [SerializeField] private float maxWidth = 1080f;

        private RectTransform _rt;
        private RectTransform _parentRt;
        private float _lastParentW = -1f;
        private float _lastParentH = -1f;

        public void SetMaxWidth(float width)
        {
            maxWidth = Mathf.Max(320f, width);
            ApplyConstraint();
        }

        private void OnEnable()
        {
            Cache();
            ApplyConstraint();
        }

        private void OnRectTransformDimensionsChange()
        {
            ApplyConstraint();
        }

        private void LateUpdate()
        {
            Cache();
            if (_parentRt == null) return;
            var r = _parentRt.rect;
            if (!Mathf.Approximately(r.width, _lastParentW) || !Mathf.Approximately(r.height, _lastParentH))
            {
                ApplyConstraint();
            }
        }

        private void Cache()
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            if (_parentRt == null && transform.parent != null)
                _parentRt = transform.parent as RectTransform;
        }

        public void ApplyConstraint()
        {
            Cache();
            if (_rt == null || _parentRt == null) return;

            float pw = _parentRt.rect.width;
            float ph = _parentRt.rect.height;
            if (pw <= 1f || ph <= 1f) return;

            _lastParentW = pw;
            _lastParentH = ph;

            float targetW = Mathf.Min(pw, maxWidth);
            _rt.anchorMin = new Vector2(0.5f, 0f);
            _rt.anchorMax = new Vector2(0.5f, 1f);
            _rt.pivot = new Vector2(0.5f, 0.5f);
            _rt.anchoredPosition = Vector2.zero;
            _rt.sizeDelta = new Vector2(targetW, 0f);
        }
    }
}
