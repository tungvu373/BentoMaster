using UnityEngine;

namespace Bento.Runtime.CameraSystem
{
    /// <summary>
    /// Dynamically fits the 2D orthographic Camera so the Bento Box WorldBounds sits centered inside
    /// the UI PlayableViewportMark RectTransform across all portrait aspect ratios (16:9, 19.5:9, 20:9, tablets).
    /// Also scales the WorldPaperBg sprite to always fill 100% of the camera view with zero letterboxing.
    /// </summary>
    public sealed class SafeBoardCameraFitter : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private RectTransform playableViewportMark;
        [SerializeField] private SpriteRenderer worldPaperBg;
        [SerializeField] private float fillRatio = 0.88f;
        [SerializeField] private float minOrthoSize = 3.2f;

        private readonly Vector3[] _corners = new Vector3[4];
        private int _lastScreenW;
        private int _lastScreenH;
        private Vector2 _lastViewportSize;
        private Bounds _lastBounds;
        private bool _hasBounds;

        public void Configure(Camera cam, RectTransform viewportMark, SpriteRenderer bg)
        {
            targetCamera = cam;
            playableViewportMark = viewportMark;
            worldPaperBg = bg;
        }

        public void FitBoard(Bounds boardBounds)
        {
            _lastBounds = boardBounds;
            _hasBounds = true;
            ApplyFit();
        }

        private void LateUpdate()
        {
            if (!_hasBounds) return;
            Vector2 vpSize = playableViewportMark != null ? playableViewportMark.rect.size : Vector2.zero;
            if (Screen.width != _lastScreenW || Screen.height != _lastScreenH || vpSize != _lastViewportSize)
            {
                ApplyFit();
            }
        }

        public void ApplyFit()
        {
            if (targetCamera == null || !_hasBounds) return;

            _lastScreenW = Screen.width;
            _lastScreenH = Screen.height;
            if (_lastScreenW <= 0 || _lastScreenH <= 0) return;

            Canvas.ForceUpdateCanvases();
            _lastViewportSize = playableViewportMark != null ? playableViewportMark.rect.size : Vector2.zero;

            // Default normalized viewport rect if mark is missing
            float minX = 0.04f, maxX = 0.96f, minY = 0.28f, maxY = 0.86f;

            if (playableViewportMark != null)
            {
                playableViewportMark.GetWorldCorners(_corners);
                var canvas = playableViewportMark.GetComponentInParent<Canvas>();
                Camera uiCam = (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
                    ? canvas.worldCamera
                    : null;

                Vector2 bl = RectTransformUtility.WorldToScreenPoint(uiCam, _corners[0]);
                Vector2 tr = RectTransformUtility.WorldToScreenPoint(uiCam, _corners[2]);

                float nx0 = Mathf.Clamp01(bl.x / _lastScreenW);
                float ny0 = Mathf.Clamp01(bl.y / _lastScreenH);
                float nx1 = Mathf.Clamp01(tr.x / _lastScreenW);
                float ny1 = Mathf.Clamp01(tr.y / _lastScreenH);

                if (nx1 - nx0 > 0.1f && ny1 - ny0 > 0.1f)
                {
                    minX = nx0;
                    maxX = nx1;
                    minY = ny0;
                    maxY = ny1;
                }
            }

            float usableNormW = Mathf.Max(0.2f, maxX - minX);
            float usableNormH = Mathf.Max(0.2f, maxY - minY);
            float centerNormX = (minX + maxX) * 0.5f;
            float centerNormY = (minY + maxY) * 0.5f;

            float aspect = (float)_lastScreenW / _lastScreenH;
            float boardW = Mathf.Max(1.5f, _lastBounds.size.x);
            float boardH = Mathf.Max(1.5f, _lastBounds.size.y);

            // Height needed so boardH occupies (usableNormH * fillRatio) of total viewport height (2 * orthoSize)
            float orthoByH = boardH / (2f * usableNormH * fillRatio);
            // Width needed so boardW occupies (usableNormW * fillRatio) of total viewport width (2 * orthoSize * aspect)
            float orthoByW = boardW / (2f * aspect * usableNormW * fillRatio);

            float orthoSize = Mathf.Max(minOrthoSize, Mathf.Max(orthoByH, orthoByW));
            targetCamera.orthographic = true;
            targetCamera.orthographicSize = orthoSize;

            // Shift camera so boardBounds.center projects onto (centerNormX, centerNormY)
            float fullWorldH = orthoSize * 2f;
            float fullWorldW = fullWorldH * aspect;
            float offsetX = (0.5f - centerNormX) * fullWorldW;
            float offsetY = (0.5f - centerNormY) * fullWorldH;

            Vector3 camPos = new Vector3(
                _lastBounds.center.x + offsetX,
                _lastBounds.center.y + offsetY,
                -10f);
            targetCamera.transform.position = camPos;

            FitBackground(camPos, fullWorldW, fullWorldH);
        }

        private void FitBackground(Vector3 camPos, float fullWorldW, float fullWorldH)
        {
            if (worldPaperBg == null || worldPaperBg.sprite == null) return;
            worldPaperBg.transform.position = new Vector3(camPos.x, camPos.y, 5f);
            Vector2 spriteSize = worldPaperBg.sprite.bounds.size;
            if (spriteSize.x <= 0.001f || spriteSize.y <= 0.001f) return;

            float scaleX = (fullWorldW * 1.06f) / spriteSize.x;
            float scaleY = (fullWorldH * 1.06f) / spriteSize.y;
            float cover = Mathf.Max(scaleX, scaleY);
            worldPaperBg.transform.localScale = new Vector3(cover, cover, 1f);
        }
    }
}
