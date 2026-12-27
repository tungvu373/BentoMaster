using System;
using System.Threading;
using Bento.Runtime.Feedback;
using Cysharp.Threading.Tasks;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Signature Bento Master loading transition:
    /// 1) Top & Bottom halves of a single split Bento artwork glide in from top & bottom and snap seamlessly together.
    /// 2) After the two halves fuse, a smooth slide progress bar fills 0% -> 100% while the target scene loads.
    /// 3) Progress bar fades out and the two halves split apart (up & down) to reveal the loaded scene.
    /// Runs on unscaled time and respects ReducedMotion.
    /// </summary>
    public sealed class SplitCurtainLoadingOverlay : MonoBehaviour
    {
        private static readonly Color BgFallback = new Color(0.96f, 0.91f, 0.82f, 1f);
        private static readonly Color SeamTrimColor = new Color(0.42f, 0.24f, 0.11f, 0.85f);
        private static readonly Color BarBorderColor = new Color(0.38f, 0.21f, 0.09f, 1f);
        private static readonly Color BarTrackColor = new Color(0.95f, 0.89f, 0.78f, 1f);
        private static readonly Color BarFillColor = new Color(0.94f, 0.50f, 0.38f, 1f);
        private static readonly Color TextDarkBrown = new Color(0.24f, 0.14f, 0.07f, 1f);

        private Canvas _canvas;
        private RectTransform _canvasRect;
        private RectTransform _topShutter;
        private RectTransform _bottomShutter;
        private UnityEngine.UI.Image _topSeamLine;
        private UnityEngine.UI.Image _bottomSeamLine;
        private CanvasGroup _loadingBarGroup;
        private RectTransform _barFillRect;
        private RectTransform _barRiderRect;
        private TMP_Text _statusText;
        private TMP_Text _percentText;

        private bool _built;
        private float _currentProgress;
        private bool _lastReducedMotion;

        public bool IsVisible => _canvas != null && _canvas.gameObject.activeSelf;

        public void Initialize(Sprite backgroundSprite, Sprite emblemSprite, TMP_FontAsset font, Sprite barRiderSprite = null)
        {
            if (_built) return;
            _built = true;
            BuildOverlayHierarchy(backgroundSprite, emblemSprite, font, barRiderSprite);
            SetOpenImmediate();
        }

        public async UniTask RunTransitionAsync(
            string statusMessage,
            Func<Action<float>, UniTask> loadWorkAsync,
            AudioService audioService,
            HapticService hapticService,
            bool reducedMotion,
            CancellationToken ct = default)
        {
            if (!_built) return;
            _lastReducedMotion = reducedMotion;

            // Phase 1: Close top & bottom split halves together!
            await CloseSplitCurtainsAsync(audioService, hapticService, reducedMotion, ct);

            // Phase 2: Reveal & run slide loading bar AFTER the two halves have fused!
            await ShowLoadingBarAsync(statusMessage, reducedMotion, ct);

            float targetProgress = 0.05f;
            bool workDone = false;

            UniTask workTask = RunLoadWorkWrapperAsync(loadWorkAsync, p =>
            {
                targetProgress = Mathf.Clamp01(p);
            }, () => workDone = true);

            float minSlideSeconds = reducedMotion ? 0.25f : 0.62f;
            float elapsed = 0f;
            _currentProgress = 0f;

            while (!workDone || _currentProgress < 0.995f || elapsed < minSlideSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                float timeCap = Mathf.Clamp01(elapsed / Mathf.Max(0.05f, minSlideSeconds));
                float desired = workDone ? Mathf.Min(1f, timeCap) : Mathf.Min(targetProgress * 0.9f + 0.08f, timeCap * 0.88f);
                _currentProgress = Mathf.MoveTowards(_currentProgress, desired, Time.unscaledDeltaTime * 2.4f);
                ApplyProgressVisual(_currentProgress);
                await UniTask.Yield(PlayerLoopTiming.Update, ct);
            }

            await workTask;
            ApplyProgressVisual(1f);
            await UniTask.Delay(TimeSpan.FromSeconds(reducedMotion ? 0.06f : 0.14f), ignoreTimeScale: true, cancellationToken: ct);

            // Phase 3: Hide loading bar & split halves apart to reveal new scene!
            await HideLoadingBarAsync(reducedMotion, ct);
            await OpenSplitCurtainsAsync(reducedMotion, ct);
        }

        public async UniTask CloseSplitCurtainsAsync(AudioService audio, HapticService haptics, bool reducedMotion, CancellationToken ct = default)
        {
            if (!_built) return;
            _canvas.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();

            float halfH = GetShutterTravelDistance();
            _topShutter.anchoredPosition = new Vector2(0f, halfH);
            _bottomShutter.anchoredPosition = new Vector2(0f, -halfH);
            SetSeamAlpha(0.9f);
            _loadingBarGroup.alpha = 0f;
            _loadingBarGroup.gameObject.SetActive(false);

            float dur = reducedMotion ? 0.18f : 0.42f;
            var tTop = Tween.UIAnchoredPositionY(_topShutter, 0f, dur, Ease.OutCubic, useUnscaledTime: true);
            var tBot = Tween.UIAnchoredPositionY(_bottomShutter, 0f, dur, Ease.OutCubic, useUnscaledTime: true);
            await UniTask.WhenAll(tTop.ToYieldInstruction().ToUniTask(cancellationToken: ct), tBot.ToYieldInstruction().ToUniTask(cancellationToken: ct));

            // Tactile clack as the two halves fuse into one whole Bento image!
            audio?.Play(BentoSfx.PlacePop, pitchJitter: 0.02f);
            haptics?.PlayLight();

            // Fade seam line cleanly so the split image becomes 100% seamless
            if (!reducedMotion)
            {
                await Tween.Custom(0.9f, 0f, 0.14f, v => SetSeamAlpha(v), useUnscaledTime: true).ToYieldInstruction().ToUniTask(cancellationToken: ct);
            }
            else
            {
                SetSeamAlpha(0f);
            }
        }

        public async UniTask OpenSplitCurtainsAsync(bool reducedMotion, CancellationToken ct = default)
        {
            if (!_built) return;
            Canvas.ForceUpdateCanvases();
            float halfH = GetShutterTravelDistance();

            SetSeamAlpha(0.75f);
            float dur = reducedMotion ? 0.16f : 0.38f;
            var tTop = Tween.UIAnchoredPositionY(_topShutter, halfH, dur, Ease.InCubic, useUnscaledTime: true);
            var tBot = Tween.UIAnchoredPositionY(_bottomShutter, -halfH, dur, Ease.InCubic, useUnscaledTime: true);
            await UniTask.WhenAll(tTop.ToYieldInstruction().ToUniTask(cancellationToken: ct), tBot.ToYieldInstruction().ToUniTask(cancellationToken: ct));

            SetOpenImmediate();
        }

        private async UniTask ShowLoadingBarAsync(string statusMessage, bool reducedMotion, CancellationToken ct)
        {
            if (this == null || _loadingBarGroup == null) return;
            if (_statusText != null)
                _statusText.text = string.IsNullOrWhiteSpace(statusMessage) ? BentoLoc.T("Preparing Bento Box...", "Đang chuẩn bị khay Bento...") : statusMessage;
            ApplyProgressVisual(0f);
            _loadingBarGroup.gameObject.SetActive(true);
            _loadingBarGroup.alpha = 0f;

            if (reducedMotion)
            {
                _loadingBarGroup.alpha = 1f;
            }
            else
            {
                await Tween.Alpha(_loadingBarGroup, 1f, 0.16f, Ease.OutQuad, useUnscaledTime: true).ToYieldInstruction().ToUniTask(cancellationToken: ct);
            }
        }

        private async UniTask HideLoadingBarAsync(bool reducedMotion, CancellationToken ct)
        {
            if (this == null || _loadingBarGroup == null || !_loadingBarGroup.gameObject.activeSelf) return;
            if (!reducedMotion)
            {
                await Tween.Alpha(_loadingBarGroup, 0f, 0.12f, Ease.InQuad, useUnscaledTime: true).ToYieldInstruction().ToUniTask(cancellationToken: ct);
                if (this == null || _loadingBarGroup == null) return;
            }
            _loadingBarGroup.alpha = 0f;
            _loadingBarGroup.gameObject.SetActive(false);
        }

        private static async UniTask RunLoadWorkWrapperAsync(Func<Action<float>, UniTask> work, Action<float> reportProgress, Action onDone)
        {
            try
            {
                if (work != null)
                    await work(reportProgress);
            }
            finally
            {
                reportProgress?.Invoke(1f);
                onDone?.Invoke();
            }
        }

        public void ApplyProgressVisual(float p)
        {
            p = Mathf.Clamp01(p);
            if (_barFillRect != null)
            {
                _barFillRect.anchorMin = new Vector2(0f, 0f);
                _barFillRect.anchorMax = new Vector2(Mathf.Max(0.02f, p), 1f);
                _barFillRect.offsetMin = Vector2.zero;
                _barFillRect.offsetMax = Vector2.zero;
            }
            if (_barRiderRect != null)
            {
                float x = Mathf.Clamp(p, 0.02f, 0.98f);
                _barRiderRect.anchorMin = new Vector2(x, 0.5f);
                _barRiderRect.anchorMax = new Vector2(x, 0.5f);

                if (_lastReducedMotion)
                {
                    _barRiderRect.anchoredPosition = new Vector2(0f, 10f);
                    _barRiderRect.localRotation = Quaternion.identity;
                    _barRiderRect.localScale = Vector3.one;
                }
                else
                {
                    float phase = p * Mathf.PI * 6f;
                    float hop = Mathf.Abs(Mathf.Sin(phase));
                    float tilt = Mathf.Sin(phase) * 11f;
                    float stretch = 1f + hop * 0.06f;
                    float squash = 1f - hop * 0.04f;
                    _barRiderRect.anchoredPosition = new Vector2(0f, 8f + hop * 14f);
                    _barRiderRect.localRotation = Quaternion.Euler(0f, 0f, tilt);
                    _barRiderRect.localScale = new Vector3(squash, stretch, 1f);
                }
            }
            if (_percentText != null)
            {
                _percentText.text = $"{Mathf.RoundToInt(p * 100f)}%";
            }
        }

        private void SetSeamAlpha(float a)
        {
            var c = new Color(SeamTrimColor.r, SeamTrimColor.g, SeamTrimColor.b, a);
            if (_topSeamLine != null) _topSeamLine.color = c;
            if (_bottomSeamLine != null) _bottomSeamLine.color = c;
        }

        private float GetShutterTravelDistance()
        {
            float h = _canvasRect != null && _canvasRect.rect.height > 100f ? _canvasRect.rect.height : 1920f;
            return h * 0.54f;
        }

        private void SetOpenImmediate()
        {
            if (_canvas == null) return;
            float halfH = GetShutterTravelDistance();
            if (_topShutter != null) _topShutter.anchoredPosition = new Vector2(0f, halfH);
            if (_bottomShutter != null) _bottomShutter.anchoredPosition = new Vector2(0f, -halfH);
            if (_loadingBarGroup != null)
            {
                _loadingBarGroup.alpha = 0f;
                _loadingBarGroup.gameObject.SetActive(false);
            }
            _canvas.gameObject.SetActive(false);
        }

        private void BuildOverlayHierarchy(Sprite bgSprite, Sprite emblemSprite, TMP_FontAsset font, Sprite barRiderSprite)
        {
            var canvasGo = new GameObject("SplitCurtainLoadingCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 5000;
            _canvasRect = canvasGo.GetComponent<RectTransform>();

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            // 1. TOP SHUTTER — clips exact top 50% of the full-screen Bento artwork
            _topShutter = CreateShutterHalf(
                canvasGo.transform,
                "TopShutter",
                anchorMin: new Vector2(0f, 0.5f),
                anchorMax: new Vector2(1f, 1f),
                pivot: new Vector2(0.5f, 0f),
                fullArtAnchorMin: new Vector2(0f, -1f),
                fullArtAnchorMax: new Vector2(1f, 1f),
                bgSprite, emblemSprite,
                seamAtBottom: true,
                out _topSeamLine);

            // 2. BOTTOM SHUTTER — clips exact bottom 50% of the full-screen Bento artwork
            _bottomShutter = CreateShutterHalf(
                canvasGo.transform,
                "BottomShutter",
                anchorMin: new Vector2(0f, 0f),
                anchorMax: new Vector2(1f, 0.5f),
                pivot: new Vector2(0.5f, 1f),
                fullArtAnchorMin: new Vector2(0f, 0f),
                fullArtAnchorMax: new Vector2(1f, 2f),
                bgSprite, emblemSprite,
                seamAtBottom: false,
                out _bottomSeamLine);

            // 3. SLIDE LOADING BAR GROUP (centered inside PortraitFrame below the fused Bento emblem!)
            var barRoot = new GameObject("LoadingBarGroup", typeof(RectTransform), typeof(CanvasGroup));
            barRoot.transform.SetParent(canvasGo.transform, false);
            var barRt = barRoot.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 0.23f);
            barRt.anchorMax = new Vector2(0.5f, 0.23f);
            barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.sizeDelta = new Vector2(760f, 184f);
            _loadingBarGroup = barRoot.GetComponent<CanvasGroup>();
            _loadingBarGroup.blocksRaycasts = false;

            // Status caption cleanly above the hopping mascot head
            var statusGo = new GameObject("StatusText", typeof(RectTransform), typeof(TextMeshProUGUI));
            statusGo.transform.SetParent(barRoot.transform, false);
            var stRt = statusGo.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 0.72f); stRt.anchorMax = new Vector2(0.82f, 1f);
            stRt.offsetMin = Vector2.zero; stRt.offsetMax = Vector2.zero;
            _statusText = statusGo.GetComponent<TextMeshProUGUI>();
            if (font != null) _statusText.font = font;
            _statusText.text = BentoLoc.T("Preparing Bento Box...", "Đang chuẩn bị khay Bento...");
            _statusText.fontSize = 28f;
            _statusText.fontStyle = FontStyles.Bold;
            _statusText.color = TextDarkBrown;
            _statusText.alignment = TextAlignmentOptions.MidlineLeft;
            _statusText.raycastTarget = false;

            // Percentage label right-aligned
            var pctGo = new GameObject("PercentText", typeof(RectTransform), typeof(TextMeshProUGUI));
            pctGo.transform.SetParent(barRoot.transform, false);
            var pctRt = pctGo.GetComponent<RectTransform>();
            pctRt.anchorMin = new Vector2(0.82f, 0.72f); pctRt.anchorMax = new Vector2(1f, 1f);
            pctRt.offsetMin = Vector2.zero; pctRt.offsetMax = Vector2.zero;
            _percentText = pctGo.GetComponent<TextMeshProUGUI>();
            if (font != null) _percentText.font = font;
            _percentText.text = "0%";
            _percentText.fontSize = 28f;
            _percentText.fontStyle = FontStyles.Bold;
            _percentText.color = new Color(0.66f, 0.28f, 0.14f, 1f);
            _percentText.alignment = TextAlignmentOptions.MidlineRight;
            _percentText.raycastTarget = false;

            // Outer wooden bar border
            var frameGo = new GameObject("BarFrame", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            frameGo.transform.SetParent(barRoot.transform, false);
            var frRt = frameGo.GetComponent<RectTransform>();
            frRt.anchorMin = new Vector2(0f, 0.12f); frRt.anchorMax = new Vector2(1f, 0.44f);
            frRt.offsetMin = Vector2.zero; frRt.offsetMax = Vector2.zero;
            var frImg = frameGo.GetComponent<UnityEngine.UI.Image>();
            frImg.color = BarBorderColor;
            frImg.raycastTarget = false;

            // Inner track
            var trackGo = new GameObject("Track", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(RectMask2D));
            trackGo.transform.SetParent(frameGo.transform, false);
            var trRt = trackGo.GetComponent<RectTransform>();
            trRt.anchorMin = Vector2.zero; trRt.anchorMax = Vector2.one;
            trRt.offsetMin = new Vector2(6f, 6f); trRt.offsetMax = new Vector2(-6f, -6f);
            var trImg = trackGo.GetComponent<UnityEngine.UI.Image>();
            trImg.color = BarTrackColor;
            trImg.raycastTarget = false;

            // Fill bar + subtle warm top gloss (replaces the old harsh white rectangle!)
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fillGo.transform.SetParent(trackGo.transform, false);
            _barFillRect = fillGo.GetComponent<RectTransform>();
            _barFillRect.anchorMin = new Vector2(0f, 0f);
            _barFillRect.anchorMax = new Vector2(0.02f, 1f);
            _barFillRect.offsetMin = Vector2.zero; _barFillRect.offsetMax = Vector2.zero;
            var flImg = fillGo.GetComponent<UnityEngine.UI.Image>();
            flImg.color = BarFillColor;
            flImg.raycastTarget = false;

            var glossGo = new GameObject("TopGloss", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            glossGo.transform.SetParent(fillGo.transform, false);
            var glRt = glossGo.GetComponent<RectTransform>();
            glRt.anchorMin = new Vector2(0f, 0.62f);
            glRt.anchorMax = new Vector2(1f, 0.90f);
            glRt.offsetMin = Vector2.zero; glRt.offsetMax = Vector2.zero;
            var glImg = glossGo.GetComponent<UnityEngine.UI.Image>();
            glImg.color = new Color(1f, 0.95f, 0.86f, 0.28f);
            glImg.raycastTarget = false;

            // Playful Kawaii Onigiri mascot riding right at the leading head of the progress bar!
            if (barRiderSprite != null)
            {
                var riderGo = new GameObject("BarRiderMascot", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                riderGo.transform.SetParent(frameGo.transform, false);
                _barRiderRect = riderGo.GetComponent<RectTransform>();
                _barRiderRect.anchorMin = new Vector2(0.02f, 0.5f);
                _barRiderRect.anchorMax = new Vector2(0.02f, 0.5f);
                _barRiderRect.pivot = new Vector2(0.5f, 0.35f);
                _barRiderRect.sizeDelta = new Vector2(88f, 88f);
                _barRiderRect.anchoredPosition = new Vector2(0f, 10f);
                var rImg = riderGo.GetComponent<UnityEngine.UI.Image>();
                rImg.sprite = barRiderSprite;
                rImg.preserveAspect = true;
                rImg.raycastTarget = false;
            }
        }

        private static RectTransform CreateShutterHalf(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 fullArtAnchorMin,
            Vector2 fullArtAnchorMax,
            Sprite bgSprite,
            Sprite emblemSprite,
            bool seamAtBottom,
            out UnityEngine.UI.Image seamLine)
        {
            var shutterGo = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(RectMask2D));
            shutterGo.transform.SetParent(parent, false);
            var mask = shutterGo.GetComponent<RectMask2D>();
            mask.padding = new Vector4(0f, -1f, 0f, -1f); // 1px overlap eliminates sub-pixel hairline when fused
            var sRt = shutterGo.GetComponent<RectTransform>();
            sRt.anchorMin = anchorMin;
            sRt.anchorMax = anchorMax;
            sRt.pivot = pivot;
            sRt.offsetMin = Vector2.zero;
            sRt.offsetMax = Vector2.zero;

            // Base raycast blocker so player can't click through during transition
            var baseImg = shutterGo.GetComponent<UnityEngine.UI.Image>();
            baseImg.color = BgFallback;
            baseImg.raycastTarget = true;

            // Full-screen artwork container anchored at exact 200% height so top & bottom halves align pixel-perfectly!
            var fullArtGo = new GameObject("FullArtwork", typeof(RectTransform));
            fullArtGo.transform.SetParent(shutterGo.transform, false);
            var faRt = fullArtGo.GetComponent<RectTransform>();
            faRt.anchorMin = fullArtAnchorMin;
            faRt.anchorMax = fullArtAnchorMax;
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            // Full-bleed Washi Bento background
            var bgGo = new GameObject("BgImage", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            bgGo.transform.SetParent(fullArtGo.transform, false);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.GetComponent<UnityEngine.UI.Image>();
            bgImg.sprite = bgSprite;
            bgImg.color = bgSprite != null ? Color.white : BgFallback;
            bgImg.raycastTarget = false;
            if (bgSprite != null)
            {
                var arf = bgGo.AddComponent<AspectRatioFitter>();
                arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                arf.aspectRatio = bgSprite.rect.width / Mathf.Max(1f, bgSprite.rect.height);
            }

            // Centered Bento Emblem — split cleanly right through its horizontal midpoint (y = 0.50)!
            var embGo = new GameObject("SplitEmblem", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            embGo.transform.SetParent(fullArtGo.transform, false);
            var eRt = embGo.GetComponent<RectTransform>();
            eRt.anchorMin = new Vector2(0.5f, 0.5f);
            eRt.anchorMax = new Vector2(0.5f, 0.5f);
            eRt.pivot = new Vector2(0.5f, 0.5f);
            eRt.sizeDelta = new Vector2(560f, 560f);
            eRt.anchoredPosition = Vector2.zero;
            var eImg = embGo.GetComponent<UnityEngine.UI.Image>();
            eImg.sprite = emblemSprite;
            eImg.preserveAspect = true;
            eImg.color = emblemSprite != null ? Color.white : new Color(0.85f, 0.65f, 0.45f, 1f);
            eImg.raycastTarget = false;

            // Crisp wooden cut-seam trim along the split edge (fades out once halves fuse!)
            var seamGo = new GameObject("SeamTrim", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            seamGo.transform.SetParent(shutterGo.transform, false);
            var seamRt = seamGo.GetComponent<RectTransform>();
            if (seamAtBottom)
            {
                seamRt.anchorMin = new Vector2(0f, 0f); seamRt.anchorMax = new Vector2(1f, 0f);
                seamRt.pivot = new Vector2(0.5f, 0f);
            }
            else
            {
                seamRt.anchorMin = new Vector2(0f, 1f); seamRt.anchorMax = new Vector2(1f, 1f);
                seamRt.pivot = new Vector2(0.5f, 1f);
            }
            seamRt.sizeDelta = new Vector2(0f, 6f);
            seamRt.anchoredPosition = Vector2.zero;
            seamLine = seamGo.GetComponent<UnityEngine.UI.Image>();
            seamLine.color = SeamTrimColor;
            seamLine.raycastTarget = false;

            return sRt;
        }
    }
}
