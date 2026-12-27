using System;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Outside Menu HUD Daily Gift button:
    /// - Displays the Furoshiki Bento gift box artwork
    /// - Shows a crisp 1:1 circular crimson notification dot whenever any 7-day or playtime reward is ready
    /// - Plays a gentle periodic wiggle/tilt animation while claimable (respects ReducedMotion)
    /// </summary>
    public sealed class DailyGiftButtonView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private RectTransform iconTransform;
        [SerializeField] private GameObject redDotObject;
        [SerializeField] private TMP_Text badgeCountText;

        private bool _hasClaimable;
        private bool _reducedMotion;
        private float _wiggleTimer;
        private Sequence _wiggleSeq;

        public Button Button => button;
        public event Action OnClicked;

        public void Configure(Button btn, RectTransform iconRt, GameObject redDotGo, TMP_Text badgeTxt = null)
        {
            button = btn;
            iconTransform = iconRt;
            redDotObject = redDotGo;
            badgeCountText = badgeTxt;
            WireButton();
        }

        private void Awake()
        {
            WireButton();
        }

        private void WireButton()
        {
            if (button == null) button = GetComponent<Button>();
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => OnClicked?.Invoke());
                BentoButtonFeedback.Attach(button);
            }
        }

        public void SetNotificationState(int claimableCount, bool reducedMotion)
        {
            _hasClaimable = claimableCount > 0;
            _reducedMotion = reducedMotion;

            if (redDotObject != null)
                redDotObject.SetActive(_hasClaimable);

            if (badgeCountText != null)
            {
                badgeCountText.gameObject.SetActive(false); // Clean pure red circle per user preference
            }

            if (!_hasClaimable || _reducedMotion)
            {
                StopWiggleAndReset();
            }
            else
            {
                _wiggleTimer = 0.6f; // Trigger first friendly wiggle soon after appearing
            }
        }

        private void Update()
        {
            if (!_hasClaimable || _reducedMotion || iconTransform == null) return;
            if (_wiggleSeq.isAlive) return;

            _wiggleTimer -= Time.unscaledDeltaTime;
            if (_wiggleTimer <= 0f)
            {
                _wiggleTimer = 4.5f;
                PlayGentleWiggle();
            }
        }

        private void PlayGentleWiggle()
        {
            StopWiggleAndReset();
            if (iconTransform == null) return;

            _wiggleSeq = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.Scale(iconTransform, Vector3.one * 1.05f, 0.14f, Ease.OutQuad, useUnscaledTime: true))
                .Group(Tween.LocalRotation(iconTransform, Quaternion.Euler(0f, 0f, 6f), 0.12f, Ease.InOutSine, useUnscaledTime: true))
                .Chain(Tween.LocalRotation(iconTransform, Quaternion.Euler(0f, 0f, -6f), 0.14f, Ease.InOutSine, useUnscaledTime: true))
                .Chain(Tween.LocalRotation(iconTransform, Quaternion.Euler(0f, 0f, 4f), 0.11f, Ease.InOutSine, useUnscaledTime: true))
                .Chain(Tween.LocalRotation(iconTransform, Quaternion.identity, 0.10f, Ease.OutQuad, useUnscaledTime: true))
                .Group(Tween.Scale(iconTransform, Vector3.one, 0.14f, Ease.OutBack, useUnscaledTime: true));
        }

        private void StopWiggleAndReset()
        {
            if (_wiggleSeq.isAlive) _wiggleSeq.Stop();
            if (iconTransform != null)
            {
                iconTransform.localRotation = Quaternion.identity;
                iconTransform.localScale = Vector3.one;
            }
        }

        private void OnDisable()
        {
            StopWiggleAndReset();
        }
    }
}
