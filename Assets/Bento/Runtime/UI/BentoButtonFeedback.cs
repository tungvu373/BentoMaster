using Bento.Runtime.Bootstrap;
using Bento.Runtime.Feedback;
using PrimeTween;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Unified cozy button press feedback across the entire game:
    /// - PointerDown: smooth Fade (1.0 -> 0.82) + subtle Scale press (1.0 -> 0.94) in 0.08s
    /// - PointerUp / PointerExit: smooth Alpha restore + soft OutBack bounce (0.14s)
    /// - PointerClick: soft tactile wood tap SFX
    /// Automatically respects ReducedMotion (keeps crisp Fade, skips Scale punch).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BentoButtonFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        [SerializeField] private float pressedAlpha = 0.82f;
        [SerializeField] private float pressedScale = 0.94f;
        [SerializeField] private float pressDuration = 0.08f;
        [SerializeField] private float releaseDuration = 0.14f;
        [SerializeField] private bool playClickSfx = true;

        private Selectable _selectable;
        private CanvasGroup _canvasGroup;
        private Vector3 _baseScale = Vector3.one;
        private bool _baseScaleCaptured;
        private bool _isPressed;
        private Tween _scaleTween;
        private Tween _alphaTween;

        public static BentoButtonFeedback Attach(Button button, bool playSfx = true)
        {
            if (button == null) return null;
            var fb = button.GetComponent<BentoButtonFeedback>();
            if (fb == null) fb = button.gameObject.AddComponent<BentoButtonFeedback>();
            fb.playClickSfx = playSfx;
            return fb;
        }

        public static void AttachToAllInHierarchy(Transform root)
        {
            if (root == null) return;
            var buttons = root.GetComponentsInChildren<Button>(includeInactive: true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] != null) Attach(buttons[i]);
            }
        }

        private void Awake()
        {
            _selectable = GetComponent<Selectable>();
            _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null)
                _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            CaptureBaseScale();
        }

        private void OnEnable()
        {
            CaptureBaseScale();
            _isPressed = false;
            StopTweens();
            transform.localScale = _baseScale;
            if (_canvasGroup != null) _canvasGroup.alpha = 1f;
        }

        private void OnDisable()
        {
            StopTweens();
            _isPressed = false;
            if (_baseScaleCaptured) transform.localScale = _baseScale;
            if (_canvasGroup != null) _canvasGroup.alpha = 1f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractable()) return;
            CaptureBaseScale();
            _isPressed = true;
            StopTweens();

            bool reducedMotion = IsReducedMotionEnabled();
            if (_canvasGroup != null)
                _alphaTween = Tween.Alpha(_canvasGroup, pressedAlpha, pressDuration, Ease.OutQuad, useUnscaledTime: true);

            if (!reducedMotion)
                _scaleTween = Tween.Scale(transform, _baseScale * pressedScale, pressDuration, Ease.OutQuad, useUnscaledTime: true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_isPressed) return;
            RestoreVisuals();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (!_isPressed) return;
            RestoreVisuals();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!playClickSfx || !IsInteractable()) return;
            var services = GameBootstrapper.ActiveInstance != null ? GameBootstrapper.ActiveInstance.Services : null;
            services?.Audio?.Play(BentoSfx.UiClick, pitchJitter: 0.06f);
        }

        private void RestoreVisuals()
        {
            _isPressed = false;
            StopTweens();
            bool reducedMotion = IsReducedMotionEnabled();

            if (_canvasGroup != null)
                _alphaTween = Tween.Alpha(_canvasGroup, 1f, releaseDuration, Ease.OutQuad, useUnscaledTime: true);

            if (!reducedMotion)
                _scaleTween = Tween.Scale(transform, _baseScale, releaseDuration, Ease.OutBack, useUnscaledTime: true);
            else
                transform.localScale = _baseScale;
        }

        private void CaptureBaseScale()
        {
            if (!_baseScaleCaptured)
            {
                _baseScale = transform.localScale.sqrMagnitude > 0.0001f ? transform.localScale : Vector3.one;
                _baseScaleCaptured = true;
            }
        }

        private bool IsInteractable()
        {
            return _selectable == null || _selectable.IsInteractable();
        }

        private static bool IsReducedMotionEnabled()
        {
            var services = GameBootstrapper.ActiveInstance != null ? GameBootstrapper.ActiveInstance.Services : null;
            return services != null && services.SaveData != null && services.SaveData.Settings != null && services.SaveData.Settings.ReducedMotion;
        }

        private void StopTweens()
        {
            if (_scaleTween.isAlive) _scaleTween.Stop();
            if (_alphaTween.isAlive) _alphaTween.Stop();
        }

        private void OnDestroy()
        {
            StopTweens();
        }
    }
}
