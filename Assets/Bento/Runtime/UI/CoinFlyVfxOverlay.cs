using System;
using System.Collections.Generic;
using Bento.Runtime.Feedback;
using Cysharp.Threading.Tasks;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Reusable celebratory Coin Fly VFX overlay (works on both Menu and Gameplay canvases):
    /// Spawns golden coin sprites from any source screen position, arcs them smoothly into the wallet pill,
    /// bounces the wallet pill on each impact, and plays ascending CoinTick chimes.
    /// Respects ReducedMotion (shows crisp +N pop without flying particles).
    /// </summary>
    public sealed class CoinFlyVfxOverlay : MonoBehaviour
    {
        [SerializeField] private Sprite coinSprite;
        [SerializeField] private TMP_FontAsset popupFont;

        private RectTransform _rootRect;
        private Sequence _bounceSeq;
        private readonly List<Sequence> _activeSeqs = new List<Sequence>();

        public void Configure(Sprite coin, TMP_FontAsset font = null)
        {
            if (coin != null) coinSprite = coin;
            if (font != null) popupFont = font;
        }

        private void Awake()
        {
            _rootRect = transform as RectTransform;
            EnsureNestedCanvas();
        }

        private void EnsureNestedCanvas()
        {
            // Nested Canvas (overrideSorting=false) isolates flying coins from rebuilding MenuCanvas/GameplayCanvas
            if (GetComponent<Canvas>() == null) gameObject.AddComponent<Canvas>();
        }

        public void PlayBurstFromRect(
            RectTransform sourceRect,
            RectTransform targetWalletPill,
            int coinsAdded,
            AudioService audio,
            bool reducedMotion)
        {
            Vector2 srcScreen = sourceRect != null
                ? RectTransformUtility.WorldToScreenPoint(null, sourceRect.position)
                : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            PlayBurst(srcScreen, targetWalletPill, coinsAdded, audio, reducedMotion);
        }

        public void PlayBurst(
            Vector2 sourceScreenPos,
            RectTransform targetWalletPill,
            int coinsAdded,
            AudioService audio,
            bool reducedMotion)
        {
            if (coinsAdded <= 0) return;
            PlayBurstAsync(sourceScreenPos, targetWalletPill, coinsAdded, audio, reducedMotion).Forget();
        }

        private async UniTaskVoid PlayBurstAsync(
            Vector2 sourceScreenPos,
            RectTransform targetWalletPill,
            int coinsAdded,
            AudioService audio,
            bool reducedMotion)
        {
            if (_rootRect == null) _rootRect = transform as RectTransform;
            if (_rootRect == null) return;
            EnsureNestedCanvas();
            transform.SetAsLastSibling();

            var rootCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
            Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rootRect, sourceScreenPos, uiCam, out Vector2 startLocal);

            Vector2 targetScreen = targetWalletPill != null
                ? RectTransformUtility.WorldToScreenPoint(uiCam, targetWalletPill.position)
                : new Vector2(Screen.width * 0.25f, Screen.height * 0.94f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rootRect, targetScreen, uiCam, out Vector2 endLocal);

            SpawnFloatingAmountLabel(startLocal, coinsAdded);

            if (reducedMotion || coinSprite == null)
            {
                audio?.PlayWithPitch(BentoSfx.CoinTick, 1.05f);
                BounceTarget(targetWalletPill);
                return;
            }

            int count = Mathf.Clamp(coinsAdded / 10 + 4, 5, 10);
            for (int i = 0; i < count; i++)
            {
                int idx = i;
                LaunchSingleCoinAsync(startLocal, endLocal, idx, count, targetWalletPill, audio).Forget();
                await UniTask.Delay(TimeSpan.FromSeconds(0.042f), ignoreTimeScale: true);
                if (this == null || !gameObject) return;
            }
        }

        private async UniTaskVoid LaunchSingleCoinAsync(
            Vector2 startLocal,
            Vector2 endLocal,
            int index,
            int total,
            RectTransform targetWalletPill,
            AudioService audio)
        {
            var go = new GameObject($"FlyCoin_{index}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rootRect, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(54f, 54f);
            rt.anchoredPosition = startLocal;
            rt.localScale = Vector3.one * 0.4f;

            var img = go.GetComponent<Image>();
            img.sprite = coinSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;

            float angle = (index / (float)Mathf.Max(1, total)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
            float radius = UnityEngine.Random.Range(55f, 115f);
            Vector2 scatterPos = startLocal + new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);

            var flySeq = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.UIAnchoredPosition(rt, scatterPos, 0.18f, Ease.OutBack, useUnscaledTime: true))
                .Group(Tween.Scale(rt, Vector3.one * 1.05f, 0.16f, Ease.OutBack, useUnscaledTime: true))
                .Chain(Tween.UIAnchoredPosition(rt, endLocal, 0.40f, Ease.InCubic, useUnscaledTime: true))
                .Group(Tween.Scale(rt, Vector3.one * 0.72f, 0.40f, Ease.InQuad, useUnscaledTime: true));
            TrackSequence(flySeq);
            await flySeq;

            if (go != null) Destroy(go);
            if (this == null) return;

            float pitch = 0.94f + (index / (float)Mathf.Max(1, total - 1)) * 0.28f;
            audio?.PlayWithPitch(BentoSfx.CoinTick, pitch, 0.85f);
            BounceTarget(targetWalletPill);
        }

        private void SpawnFloatingAmountLabel(Vector2 localPos, int coinsAdded)
        {
            var go = new GameObject("CoinGainPop", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(_rootRect, false);
            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(220f, 64f);
            rt.anchoredPosition = localPos + new Vector2(0f, 24f);

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (popupFont != null) tmp.font = popupFont;
            tmp.text = $"+{coinsAdded}";
            tmp.fontSize = 36f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.95f, 0.56f, 0.12f, 1f);
            tmp.raycastTarget = false;

            var popSeq = Sequence.Create(useUnscaledTime: true)
                .Group(Tween.UIAnchoredPosition(rt, localPos + new Vector2(0f, 118f), 0.72f, Ease.OutCubic, useUnscaledTime: true))
                .ChainDelay(0.10f)
                .Group(Tween.Alpha(tmp, 0f, 0.30f, Ease.InQuad, useUnscaledTime: true))
                .OnComplete(() => { if (go != null) Destroy(go); }, warnIfTargetDestroyed: false);
            TrackSequence(popSeq);
        }

        private void TrackSequence(Sequence seq)
        {
            for (int i = _activeSeqs.Count - 1; i >= 0; i--)
                if (!_activeSeqs[i].isAlive) _activeSeqs.RemoveAt(i);
            _activeSeqs.Add(seq);
        }

        private void OnDestroy()
        {
            if (_bounceSeq.isAlive) _bounceSeq.Stop();
            for (int i = 0; i < _activeSeqs.Count; i++)
                if (_activeSeqs[i].isAlive) _activeSeqs[i].Stop();
            _activeSeqs.Clear();
        }

        private void BounceTarget(RectTransform target)
        {
            if (target == null) return;
            if (_bounceSeq.isAlive) _bounceSeq.Stop();
            target.localScale = Vector3.one;
            _bounceSeq = Sequence.Create(useUnscaledTime: true)
                .Chain(Tween.Scale(target, Vector3.one * 1.12f, 0.07f, Ease.OutQuad, useUnscaledTime: true))
                .Chain(Tween.Scale(target, Vector3.one, 0.11f, Ease.OutBack, useUnscaledTime: true));
        }
    }
}
