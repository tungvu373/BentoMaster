using System;
using System.Collections.Generic;
using System.Threading;
using Bento.Runtime.Rendering;
using Cysharp.Threading.Tasks;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.Feedback
{
    /// <summary>
    /// Handles the Bento Master Win Celebration and provides shared celebratory VFX helpers
    /// (procedural sunburst/halo/confetti sprites, festive banner builder, radial starburst, and confetti physics)
    /// reused by BoxUnlockPopupView so Win and Unlock effects stay 100% consistent.
    /// </summary>
    public sealed class CelebrationController : MonoBehaviour
    {
        internal static readonly Color TextCream = new Color(1f, 0.98f, 0.90f, 1f);
        internal static readonly Color TextDarkBrown = new Color(0.27f, 0.14f, 0.06f, 1f);
        internal static readonly Color BannerOutlineBrown = new Color(0.36f, 0.17f, 0.07f, 1f);

        private static readonly Color[] ConfettiPalette =
        {
            new Color(1.00f, 0.48f, 0.42f, 1f), // Warm coral
            new Color(1.00f, 0.82f, 0.28f, 1f), // Sunny gold
            new Color(1.00f, 0.67f, 0.77f, 1f), // Sakura pink
            new Color(0.58f, 0.82f, 0.43f, 1f), // Matcha mint
            new Color(1.00f, 0.66f, 0.29f, 1f), // Tangerine
            new Color(1.00f, 0.95f, 0.76f, 1f), // Warm cream
        };

        // Cached procedural sprites (created once, zero per-win texture allocation)
        private static Sprite _cachedRadialGlow;
        private static Sprite _cachedSunburst;
        private static Sprite _cachedRing;
        private static Sprite _cachedConfettiPill;

        [SerializeField] private Sprite ribbonSprite;
        [SerializeField] private Sprite sparkleSprite;
        [SerializeField] private Sprite[] celebrationSprites;
        [SerializeField] private Sprite starSprite;
        [SerializeField] private Sprite bannerBgSprite;
        [SerializeField] private Sprite subtitleBgSprite;
        [SerializeField] private Sprite defaultBoxLidSprite;
        [SerializeField] private Sprite defaultCompletedDishSprite;
        [SerializeField] private TMP_FontAsset bannerFont;

        private GameObject _overlayCanvasGo;
        private CancellationTokenSource _cts;

        public bool IsPlaying => _overlayCanvasGo != null;

        public void SetCelebrationSprites(Sprite[] particles)
        {
            celebrationSprites = particles;
        }

        public void Configure(
            Sprite ribbon,
            Sprite sparkle,
            Sprite defaultLid = null,
            Sprite defaultDish = null,
            TMP_FontAsset font = null,
            Sprite star = null,
            Sprite bannerBg = null,
            Sprite subtitleBg = null)
        {
            ribbonSprite = ribbon;
            sparkleSprite = sparkle;
            if (defaultLid != null) defaultBoxLidSprite = defaultLid;
            if (defaultDish != null) defaultCompletedDishSprite = defaultDish;
            if (font != null) bannerFont = font;
            if (star != null) starSprite = star;
            if (bannerBg != null) bannerBgSprite = bannerBg;
            if (subtitleBg != null) subtitleBgSprite = subtitleBg;
        }

        public void ResetVisuals()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            _cts = null;
            if (_overlayCanvasGo != null)
            {
                Destroy(_overlayCanvasGo);
                _overlayCanvasGo = null;
            }
        }

        public async UniTask PlayWinSequenceAsync(
            BoardView boardView,
            AudioService audioService,
            HapticService hapticService,
            bool reducedMotion,
            Action onReadyForWinPanel,
            Sprite themeLidSprite = null,
            Sprite completedDishSprite = null,
            string dishTitle = null)
        {
            ResetVisuals();
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;

            try
            {
                // 1. Short admire beat + joyful victory chime & haptic
                audioService?.Play(BentoSfx.Win, pitchJitter: 0f);
                hapticService?.PlayHeavy();

                await UniTask.Delay(TimeSpan.FromSeconds(reducedMotion ? 0.15f : 0.28f), ignoreTimeScale: true, cancellationToken: ct);

                // 2. Celebratory Completed Bento Dish Showcase with sunburst, hand-drawn banner & confetti cannons
                Sprite dishToUse = completedDishSprite != null
                    ? completedDishSprite
                    : (defaultCompletedDishSprite != null ? defaultCompletedDishSprite : (themeLidSprite != null ? themeLidSprite : defaultBoxLidSprite));

                if (dishToUse != null)
                {
                    await PlayCompletedBentoDishRevealAsync(dishToUse, dishTitle, audioService, reducedMotion, ct);
                }

                await UniTask.Delay(TimeSpan.FromSeconds(reducedMotion ? 0.25f : 1.65f), ignoreTimeScale: true, cancellationToken: ct);

                // 3. Smooth fade out right as WinPanel opens
                if (_overlayCanvasGo != null)
                {
                    var cg = _overlayCanvasGo.GetComponent<CanvasGroup>();
                    if (cg != null && !reducedMotion)
                    {
                        await Tween.Alpha(cg, 0f, 0.24f, Ease.OutQuad, useUnscaledTime: true);
                        ct.ThrowIfCancellationRequested();
                    }
                    if (_overlayCanvasGo != null)
                    {
                        Destroy(_overlayCanvasGo);
                        _overlayCanvasGo = null;
                    }
                }

                ct.ThrowIfCancellationRequested();
                onReadyForWinPanel?.Invoke();
            }
            catch (OperationCanceledException)
            {
                // Clean cancel on replay / scene switch
            }
        }

        private async UniTask PlayCompletedBentoDishRevealAsync(
            Sprite dishSprite,
            string dishTitle,
            AudioService audioService,
            bool reducedMotion,
            CancellationToken ct)
        {
            // Host directly on GameplayCanvas so 1080x1920 CanvasScaler & Overlay rendering apply immediately on frame 1
            var hostCanvas = GameObject.Find("GameplayCanvas")?.transform;
            if (hostCanvas != null)
            {
                _overlayCanvasGo = new GameObject("BentoWinDishShowcase", typeof(RectTransform), typeof(CanvasGroup));
                _overlayCanvasGo.transform.SetParent(hostCanvas, false);
                StretchFull(_overlayCanvasGo.GetComponent<RectTransform>());
                _overlayCanvasGo.transform.SetAsLastSibling();
            }
            else
            {
                _overlayCanvasGo = new GameObject("BentoWinDishShowcase", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
                var canvas = _overlayCanvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 180;
                var scaler = _overlayCanvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080f, 1920f);
                scaler.matchWidthOrHeight = 0.5f;
            }

            var cg = _overlayCanvasGo.GetComponent<CanvasGroup>();
            cg.blocksRaycasts = true; // Block stray HUD taps during the 2s reveal; Android Back still cancels cleanly
            cg.alpha = 0f;

            var driver = _overlayCanvasGo.AddComponent<CelebrationVfxDriver>();
            driver.Animate = !reducedMotion;

            // 1. Cozy deep warm scrim
            var scrimImg = CreateUiImage("Scrim", _overlayCanvasGo.transform, null, new Color(0.14f, 0.06f, 0.03f, 0.74f));
            scrimImg.raycastTarget = true;
            StretchFull(scrimImg.rectTransform);

            // 2. Radiant Golden Halo & Counter-Rotating Sunburst Rays behind the Bento Dish
            var haloImg = CreateUiImage("GoldenHaloGlow", _overlayCanvasGo.transform, GetRadialGlowSprite(), new Color(1f, 0.84f, 0.36f, 0.86f));
            CenterAt(haloImg.rectTransform, 0.5f, 0.50f, 1020f, 1020f);
            driver.HaloRect = haloImg.rectTransform;

            var raysBack = CreateUiImage("SunburstBack", _overlayCanvasGo.transform, GetSunburstSprite(), new Color(1f, 0.90f, 0.48f, 0.56f));
            CenterAt(raysBack.rectTransform, 0.5f, 0.50f, 1280f, 1280f);
            driver.SunburstBack = raysBack.rectTransform;

            var raysFront = CreateUiImage("SunburstFront", _overlayCanvasGo.transform, GetSunburstSprite(), new Color(1f, 0.97f, 0.76f, 0.36f));
            CenterAt(raysFront.rectTransform, 0.5f, 0.50f, 980f, 980f);
            raysFront.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 15f);
            driver.SunburstFront = raysFront.rectTransform;

            // 3. Expanding celebratory golden shockwave ring
            var ringImg = CreateUiImage("ShockwaveRing", _overlayCanvasGo.transform, GetRingSprite(), new Color(1f, 0.92f, 0.52f, 0.92f));
            CenterAt(ringImg.rectTransform, 0.5f, 0.50f, 580f, 580f);
            ringImg.gameObject.SetActive(!reducedMotion);

            // 4. Completed Illustrated Bento Dish centerpiece
            var dishImg = CreateUiImage("CompletedBentoDish", _overlayCanvasGo.transform, dishSprite, Color.white);
            var drt = dishImg.rectTransform;
            CenterAt(drt, 0.5f, 0.50f, 550f, 550f);
            dishImg.preserveAspect = true;
            driver.DishRect = drt;

            // 5. Confetti & Sakura Cannon layer (nested Canvas isolates vertex rebuilds from parent GameplayCanvas while preserving sibling Z-order)
            var confettiLayerGo = new GameObject("ConfettiCannonsLayer", typeof(RectTransform), typeof(Canvas));
            confettiLayerGo.transform.SetParent(_overlayCanvasGo.transform, false);
            var confettiLayerRt = confettiLayerGo.GetComponent<RectTransform>();
            StretchFull(confettiLayerRt);
            if (!reducedMotion)
                SpawnConfettiCannons(confettiLayerRt, driver, celebrationSprites, starSprite, sparkleSprite, seedSalt: 0x5B37);

            // 6. Hand-drawn festive "LEVEL CLEAR!" ribbon banner above the Bento Dish
            var bannerRt = BuildFestiveBanner(
                _overlayCanvasGo.transform,
                "LevelClearBanner",
                "LEVEL CLEAR!",
                anchorY: 0.745f,
                width: 600f,
                height: 128f,
                bannerBgSprite,
                ribbonSprite,
                starSprite,
                celebrationSprites,
                sparkleSprite,
                bannerFont,
                out var leftStarRt,
                out var rightStarRt,
                out var bowRt,
                out _);

            // 7. Warm wooden/cream dish name plaque below the Bento Dish
            RectTransform subtitleRt = null;
            if (!string.IsNullOrEmpty(dishTitle))
                subtitleRt = BuildDishPlaque(_overlayCanvasGo.transform, dishTitle);

            // 8. Foreground Starburst Fireworks IN FRONT OF the Bento Dish rim (nested Canvas isolates twinkle updates)
            var vfxLayerGo = new GameObject("SparkleBurstFront", typeof(RectTransform), typeof(Canvas));
            vfxLayerGo.transform.SetParent(_overlayCanvasGo.transform, false);
            var vfxLayerRt = vfxLayerGo.GetComponent<RectTransform>();
            StretchFull(vfxLayerRt);

            var burstStars = SpawnRadialStarburst(
                vfxLayerRt,
                driver,
                celebrationSprites,
                starSprite,
                sparkleSprite,
                anchorY: 0.50f,
                radiusScale: 1.0f,
                reducedMotion: reducedMotion);

            if (reducedMotion)
            {
                cg.alpha = 1f;
                drt.localScale = Vector3.one;
                bannerRt.localScale = Vector3.one;
                if (subtitleRt != null) subtitleRt.localScale = Vector3.one;
                return;
            }

            // 9. Choreographed juicy celebration animation!
            drt.localScale = Vector3.one * 0.22f;
            bannerRt.localScale = Vector3.one * 0.28f;
            if (subtitleRt != null) subtitleRt.localScale = Vector3.one * 0.5f;
            raysBack.rectTransform.localScale = Vector3.one * 0.35f;
            raysFront.rectTransform.localScale = Vector3.one * 0.35f;
            haloImg.rectTransform.localScale = Vector3.one * 0.40f;
            ringImg.rectTransform.localScale = Vector3.one * 0.32f;

            _ = Tween.Alpha(cg, 1f, 0.18f, Ease.OutQuad, useUnscaledTime: true);
            _ = Tween.Scale(haloImg.rectTransform, Vector3.one, 0.45f, Ease.OutBack, useUnscaledTime: true);
            _ = Tween.Scale(raysBack.rectTransform, Vector3.one, 0.50f, Ease.OutBack, useUnscaledTime: true);
            _ = Tween.Scale(raysFront.rectTransform, Vector3.one, 0.54f, Ease.OutBack, startDelay: 0.04f, useUnscaledTime: true);

            _ = Tween.Scale(ringImg.rectTransform, Vector3.one * 1.65f, 0.62f, Ease.OutCubic, startDelay: 0.05f, useUnscaledTime: true);
            _ = Tween.Alpha(ringImg, 0f, 0.55f, Ease.OutQuad, startDelay: 0.12f, useUnscaledTime: true);

            _ = Sequence.Create(useUnscaledTime: true)
                .Chain(Tween.LocalRotation(drt, Quaternion.Euler(0f, 0f, -6f), 0.14f, Ease.OutQuad, useUnscaledTime: true))
                .Chain(Tween.LocalRotation(drt, Quaternion.Euler(0f, 0f, 4.5f), 0.16f, Ease.InOutSine, useUnscaledTime: true))
                .Chain(Tween.LocalRotation(drt, Quaternion.Euler(0f, 0f, -1.8f), 0.14f, Ease.InOutSine, useUnscaledTime: true))
                .Chain(Tween.LocalRotation(drt, Quaternion.identity, 0.14f, Ease.OutQuad, useUnscaledTime: true));

            _ = Tween.Scale(bannerRt, Vector3.one, 0.40f, Ease.OutBack, startDelay: 0.07f, useUnscaledTime: true);
            if (leftStarRt != null)
            {
                leftStarRt.localScale = Vector3.zero;
                _ = Tween.Scale(leftStarRt, Vector3.one, 0.38f, Ease.OutBack, startDelay: 0.22f, useUnscaledTime: true);
            }
            if (rightStarRt != null)
            {
                rightStarRt.localScale = Vector3.zero;
                _ = Tween.Scale(rightStarRt, Vector3.one, 0.38f, Ease.OutBack, startDelay: 0.28f, useUnscaledTime: true);
            }
            if (bowRt != null)
            {
                bowRt.localScale = Vector3.one * 0.2f;
                _ = Tween.Scale(bowRt, Vector3.one, 0.42f, Ease.OutBack, startDelay: 0.18f, useUnscaledTime: true);
            }
            if (subtitleRt != null)
                _ = Tween.Scale(subtitleRt, Vector3.one, 0.34f, Ease.OutBack, startDelay: 0.20f, useUnscaledTime: true);

            for (int i = 0; i < burstStars.Count; i++)
            {
                var (prt, endPos, delay) = burstStars[i];
                _ = Tween.UIAnchoredPosition(prt, endPos, 0.52f, Ease.OutBack, startDelay: delay, useUnscaledTime: true);
                _ = Tween.Scale(prt, Vector3.one, 0.38f, Ease.OutBack, startDelay: delay, useUnscaledTime: true);
            }

            PlayDelayedSparkleChimeAsync(audioService, ct).Forget();

            await Tween.Scale(drt, Vector3.one, 0.44f, Ease.OutBack, useUnscaledTime: true);
            ct.ThrowIfCancellationRequested();
        }

        private async UniTaskVoid PlayDelayedSparkleChimeAsync(AudioService audioService, CancellationToken ct)
        {
            if (audioService == null) return;
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(0.24f), ignoreTimeScale: true, cancellationToken: ct);
                audioService.PlayWithPitch(BentoSfx.StarPop, 1.12f, 0.65f);
                await UniTask.Delay(TimeSpan.FromSeconds(0.18f), ignoreTimeScale: true, cancellationToken: ct);
                audioService.PlayWithPitch(BentoSfx.StarPop, 1.28f, 0.55f);
            }
            catch (OperationCanceledException) { }
        }

        private RectTransform BuildDishPlaque(Transform parent, string dishTitle)
        {
            var plaqueImg = CreateUiImage(
                "DishSubtitle",
                parent,
                subtitleBgSprite,
                subtitleBgSprite != null ? Color.white : new Color(0.98f, 0.94f, 0.85f, 0.96f));
            var prt = plaqueImg.rectTransform;
            CenterAt(prt, 0.5f, 0.275f, 470f, 76f);
            if (subtitleBgSprite != null)
            {
                plaqueImg.type = Image.Type.Sliced;
                plaqueImg.pixelsPerUnitMultiplier = 2.0f;
            }

            var subGo = new GameObject("DishSubtitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            subGo.transform.SetParent(prt, false);
            var subRt = subGo.GetComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.08f, 0.12f);
            subRt.anchorMax = new Vector2(0.92f, 0.88f);
            subRt.offsetMin = Vector2.zero;
            subRt.offsetMax = Vector2.zero;
            var subTmp = subGo.GetComponent<TextMeshProUGUI>();
            if (bannerFont != null) subTmp.font = bannerFont;
            subTmp.text = dishTitle;
            subTmp.fontSize = 30f;
            subTmp.enableAutoSizing = true;
            subTmp.fontSizeMin = 20f;
            subTmp.fontSizeMax = 32f;
            subTmp.fontStyle = FontStyles.Bold;
            subTmp.alignment = TextAlignmentOptions.Center;
            subTmp.color = TextDarkBrown;
            subTmp.raycastTarget = false;

            return prt;
        }

        // --- Shared Internal Celebration Builders (reused by BoxUnlockPopupView) ---

        internal static RectTransform BuildFestiveBanner(
            Transform parent,
            string bannerName,
            string titleText,
            float anchorY,
            float width,
            float height,
            Sprite bgSprite,
            Sprite ribbon,
            Sprite star,
            Sprite[] particles,
            Sprite fallbackSparkle,
            TMP_FontAsset font,
            out RectTransform leftStarRt,
            out RectTransform rightStarRt,
            out RectTransform bowRt,
            out TMP_Text titleTmp)
        {
            leftStarRt = null;
            rightStarRt = null;
            bowRt = null;

            var bannerImg = CreateUiImage(bannerName, parent, bgSprite, bgSprite != null ? Color.white : new Color(0.94f, 0.45f, 0.32f, 0.98f));
            var brt = bannerImg.rectTransform;
            CenterAt(brt, 0.5f, anchorY, width, height);
            if (bgSprite != null)
            {
                bannerImg.type = Image.Type.Sliced;
                bannerImg.pixelsPerUnitMultiplier = 1.55f;
            }
            else
            {
                var outline = bannerImg.gameObject.AddComponent<Outline>();
                outline.effectColor = BannerOutlineBrown;
                outline.effectDistance = new Vector2(4f, -4f);
            }

            if (ribbon != null)
            {
                var bowImg = CreateUiImage("RibbonBow", brt, ribbon, Color.white);
                bowRt = bowImg.rectTransform;
                bowRt.anchorMin = new Vector2(0.5f, 1f);
                bowRt.anchorMax = new Vector2(0.5f, 1f);
                bowRt.anchoredPosition = new Vector2(0f, 4f);
                bowRt.sizeDelta = new Vector2(280f, 102f);
                bowImg.preserveAspect = true;
            }

            Sprite accentStar = star != null ? star : (particles != null && particles.Length > 1 ? particles[1] : fallbackSparkle);
            if (accentStar != null)
            {
                var lsImg = CreateUiImage("BannerStarLeft", brt, accentStar, Color.white);
                leftStarRt = lsImg.rectTransform;
                leftStarRt.anchorMin = new Vector2(0f, 0.5f);
                leftStarRt.anchorMax = new Vector2(0f, 0.5f);
                leftStarRt.anchoredPosition = new Vector2(22f, 6f);
                leftStarRt.sizeDelta = new Vector2(80f, 80f);
                leftStarRt.localRotation = Quaternion.Euler(0f, 0f, 16f);
                lsImg.preserveAspect = true;

                var rsImg = CreateUiImage("BannerStarRight", brt, accentStar, Color.white);
                rightStarRt = rsImg.rectTransform;
                rightStarRt.anchorMin = new Vector2(1f, 0.5f);
                rightStarRt.anchorMax = new Vector2(1f, 0.5f);
                rightStarRt.anchoredPosition = new Vector2(-22f, 6f);
                rightStarRt.sizeDelta = new Vector2(80f, 80f);
                rightStarRt.localRotation = Quaternion.Euler(0f, 0f, -16f);
                rsImg.preserveAspect = true;
            }

            var lblGo = new GameObject("Header", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(brt, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.11f, 0.10f);
            lrt.anchorMax = new Vector2(0.89f, 0.90f);
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            titleTmp = lblGo.GetComponent<TextMeshProUGUI>();
            if (font != null) titleTmp.font = font;
            titleTmp.text = titleText;
            titleTmp.fontSize = 46f;
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 26f;
            titleTmp.fontSizeMax = 48f;
            titleTmp.fontStyle = FontStyles.Bold;
            titleTmp.alignment = TextAlignmentOptions.Center;
            titleTmp.color = TextCream;
            titleTmp.outlineWidth = 0.24f;
            titleTmp.outlineColor = BannerOutlineBrown;
            titleTmp.raycastTarget = false;

            return brt;
        }

        internal static List<(RectTransform rt, Vector2 endPos, float delay)> SpawnRadialStarburst(
            RectTransform vfxParent,
            CelebrationVfxDriver driver,
            Sprite[] particles,
            Sprite star,
            Sprite fallbackSparkle,
            float anchorY,
            float radiusScale,
            bool reducedMotion)
        {
            var result = new List<(RectTransform, Vector2, float)>();
            var pool = BuildSpritePool(particles, star, fallbackSparkle);
            if (pool.Count == 0 || vfxParent == null) return result;

            const int starCount = 18;
            float[] radii =
            {
                288f, 365f, 305f, 385f, 275f, 345f,
                315f, 380f, 290f, 355f, 310f, 392f,
                280f, 350f, 305f, 372f, 292f, 360f
            };
            float[] sizes =
            {
                76f, 54f, 68f, 48f, 84f, 56f,
                64f, 50f, 78f, 52f, 70f, 46f,
                82f, 56f, 66f, 48f, 74f, 54f
            };

            for (int i = 0; i < starCount; i++)
            {
                float angle = (i / (float)starCount) * Mathf.PI * 2f + 0.14f;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float vertTighten = Mathf.Lerp(1f, 0.80f, Mathf.Pow(Mathf.Abs(dir.y), 2.5f));
                Vector2 endPos = dir * (radii[i % radii.Length] * radiusScale * vertTighten);

                Sprite chosen = (i % 5 == 0 && star != null) ? star : pool[i % pool.Count];
                var img = CreateUiImage($"Starburst_{i}", vfxParent, chosen, Color.white);
                var prt = img.rectTransform;
                prt.anchorMin = new Vector2(0.5f, anchorY);
                prt.anchorMax = new Vector2(0.5f, anchorY);
                prt.anchoredPosition = reducedMotion ? endPos : dir * (130f * radiusScale);
                float sz = sizes[i % sizes.Length];
                prt.sizeDelta = new Vector2(sz, sz);
                prt.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 18f : -20f) + (i * 7f % 24f - 12f));
                prt.localScale = reducedMotion ? Vector3.one : Vector3.zero;
                img.preserveAspect = true;

                float delay = 0.06f + (i % 5) * 0.045f;
                result.Add((prt, endPos, delay));
                driver?.RegisterTwinkle(prt, phase: i * 0.85f, speed: 4.2f + (i % 3) * 0.8f, startTime: delay + 0.42f);
            }

            return result;
        }

        internal static void SpawnConfettiCannons(
            RectTransform vfxParent,
            CelebrationVfxDriver driver,
            Sprite[] particles,
            Sprite star,
            Sprite fallbackSparkle,
            int seedSalt)
        {
            if (vfxParent == null || driver == null) return;
            Sprite confettiStrip = GetConfettiPillSprite();
            Sprite sakura = particles != null && particles.Length > 2 ? particles[2] : null;
            Sprite ribbon = particles != null && particles.Length > 3 ? particles[3] : null;
            Sprite sparkle = particles != null && particles.Length > 0 ? particles[0] : fallbackSparkle;

            var rng = new System.Random(Environment.TickCount ^ seedSalt);

            // 1. Twin Side Confetti & Sakura Cannons (auto-scaled on <=3GB RAM phones to cut fillrate/CPU while keeping celebrations lush)
            bool lowRam = SystemInfo.systemMemorySize > 0 && SystemInfo.systemMemorySize <= 3200;
            int perSide = lowRam ? 14 : 26;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < perSide; i++)
                {
                    int kind = i % 6;
                    Sprite sp;
                    Color tint;
                    Vector2 size;

                    if (kind == 0 && sakura != null)
                    {
                        sp = sakura; tint = Color.white;
                        float s = 48f + (float)rng.NextDouble() * 24f;
                        size = new Vector2(s, s);
                    }
                    else if (kind == 1 && ribbon != null)
                    {
                        sp = ribbon; tint = Color.white;
                        float s = 54f + (float)rng.NextDouble() * 22f;
                        size = new Vector2(s, s);
                    }
                    else if (kind == 2 && (star != null || sparkle != null))
                    {
                        sp = (i % 4 == 0 && star != null) ? star : (sparkle != null ? sparkle : star);
                        tint = Color.white;
                        float s = 42f + (float)rng.NextDouble() * 26f;
                        size = new Vector2(s, s);
                    }
                    else
                    {
                        sp = confettiStrip;
                        tint = ConfettiPalette[rng.Next(ConfettiPalette.Length)];
                        size = new Vector2(32f + (float)rng.NextDouble() * 18f, 15f + (float)rng.NextDouble() * 9f);
                    }

                    var img = CreateUiImage($"Confetti_{(side < 0 ? "L" : "R")}_{i}", vfxParent, sp, tint);
                    var rt = img.rectTransform;
                    rt.anchorMin = new Vector2(0.5f, 0.50f);
                    rt.anchorMax = new Vector2(0.5f, 0.50f);
                    rt.anchoredPosition = new Vector2(side * (480f + (float)rng.NextDouble() * 60f), -280f + (float)rng.NextDouble() * 440f);
                    rt.sizeDelta = size;
                    rt.localRotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 360f);
                    img.preserveAspect = sp != confettiStrip;

                    driver.AddConfetti(new CelebrationVfxDriver.ConfettiPiece
                    {
                        Rect = rt,
                        Image = img,
                        BaseColor = tint,
                        Velocity = new Vector2(-side * (360f + (float)rng.NextDouble() * 920f), 1120f + (float)rng.NextDouble() * 980f),
                        Delay = 0.03f + (float)rng.NextDouble() * 0.24f,
                        SpinSpeed = ((float)rng.NextDouble() * 2f - 1f) * 340f,
                        FlutterSpeed = 5.5f + (float)rng.NextDouble() * 6.5f,
                        FlutterPhase = (float)rng.NextDouble() * Mathf.PI * 2f,
                        SwayAmp = 34f + (float)rng.NextDouble() * 52f,
                        Gravity = 640f + (float)rng.NextDouble() * 240f,
                        Drag = 1.45f + (float)rng.NextDouble() * 0.55f,
                        IsPaper = (sp == confettiStrip || sp == sakura)
                    });
                }
            }

            // 2. Top celebratory sakura & confetti shower drifting down above banner
            int topCount = lowRam ? 8 : 16;
            for (int i = 0; i < topCount; i++)
            {
                bool useSakura = (i % 3 == 0) && sakura != null;
                bool useRibbon = (i % 3 == 1) && ribbon != null;
                Sprite sp = useSakura ? sakura : (useRibbon ? ribbon : confettiStrip);
                Color tint = (useSakura || useRibbon) ? Color.white : ConfettiPalette[rng.Next(ConfettiPalette.Length)];
                Vector2 size = (useSakura || useRibbon)
                    ? new Vector2(46f + (float)rng.NextDouble() * 18f, 46f + (float)rng.NextDouble() * 18f)
                    : new Vector2(30f + (float)rng.NextDouble() * 16f, 15f + (float)rng.NextDouble() * 8f);

                var img = CreateUiImage($"TopConfetti_{i}", vfxParent, sp, tint);
                var rt = img.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0.50f);
                rt.anchorMax = new Vector2(0.5f, 0.50f);
                rt.anchoredPosition = new Vector2(-460f + (i / (float)(topCount - 1)) * 920f + ((float)rng.NextDouble() - 0.5f) * 60f, 820f + (float)rng.NextDouble() * 140f);
                rt.sizeDelta = size;
                rt.localRotation = Quaternion.Euler(0f, 0f, (float)rng.NextDouble() * 360f);
                img.preserveAspect = sp != confettiStrip;

                driver.AddConfetti(new CelebrationVfxDriver.ConfettiPiece
                {
                    Rect = rt,
                    Image = img,
                    BaseColor = tint,
                    Velocity = new Vector2(((float)rng.NextDouble() - 0.5f) * 140f, -240f - (float)rng.NextDouble() * 220f),
                    Delay = 0.04f + (float)rng.NextDouble() * 0.30f,
                    SpinSpeed = ((float)rng.NextDouble() * 2f - 1f) * 260f,
                    FlutterSpeed = 5.0f + (float)rng.NextDouble() * 5.0f,
                    FlutterPhase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    SwayAmp = 44f + (float)rng.NextDouble() * 44f,
                    Gravity = 160f + (float)rng.NextDouble() * 120f,
                    Drag = 0.45f,
                    IsPaper = true
                });
            }
        }

        private static List<Sprite> BuildSpritePool(Sprite[] particles, Sprite star, Sprite fallbackSparkle)
        {
            var pool = new List<Sprite>();
            if (particles != null && particles.Length > 0)
            {
                for (int i = 0; i < particles.Length; i++)
                    if (particles[i] != null) pool.Add(particles[i]);
            }
            if (pool.Count == 0 && fallbackSparkle != null) pool.Add(fallbackSparkle);
            if (pool.Count == 0 && star != null) pool.Add(star);
            return pool;
        }

        internal static Image CreateUiImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        internal static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        internal static void CenterAt(RectTransform rt, float anchorX, float anchorY, float width, float height)
        {
            rt.anchorMin = new Vector2(anchorX, anchorY);
            rt.anchorMax = new Vector2(anchorX, anchorY);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);
        }

        // --- Procedural Smooth Cozy Glow / Sunburst / Shockwave / Confetti Sprites (cached once) ---

        // Proper GLSL-style smoothstep(edge0, edge1, x) returning 0..1 (unlike Unity's Mathf.SmoothStep(from, to, t)!)
        private static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        internal static Sprite GetRadialGlowSprite()
        {
            if (_cachedRadialGlow != null) return _cachedRadialGlow;
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "BentoWinRadialGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 1f - SmoothRange(0.28f, 1.0f, r);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, makeNoLongerReadable: true);
            _cachedRadialGlow = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _cachedRadialGlow;
        }

        internal static Sprite GetSunburstSprite()
        {
            if (_cachedSunburst != null) return _cachedSunburst;
            const int size = 256;
            const int rayCount = 12;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "BentoWinSunburst",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f)
                    {
                        px[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }
                    float angle = Mathf.Atan2(dy, dx);
                    float wave = 0.5f + 0.5f * Mathf.Cos(angle * rayCount);
                    float rayMask = SmoothRange(0.32f, 0.72f, wave);
                    float innerFade = SmoothRange(0.06f, 0.22f, r);
                    float outerFade = 1f - SmoothRange(0.45f, 1.0f, r);
                    float a = rayMask * innerFade * outerFade;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, makeNoLongerReadable: true);
            _cachedSunburst = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _cachedSunburst;
        }

        internal static Sprite GetRingSprite()
        {
            if (_cachedRing != null) return _cachedRing;
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "BentoWinRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float dist = Mathf.Abs(r - 0.80f);
                    float a = Mathf.Exp(-(dist * dist) / (2f * 0.055f * 0.055f));
                    if (r >= 0.99f) a = 0f;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, makeNoLongerReadable: true);
            _cachedRing = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _cachedRing;
        }

        internal static Sprite GetConfettiPillSprite()
        {
            if (_cachedConfettiPill != null) return _cachedConfettiPill;
            const int w = 32;
            const int h = 16;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false)
            {
                name = "BentoWinConfetti",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color32[w * h];
            float r = h * 0.42f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float cx = Mathf.Clamp(x, r, w - 1 - r);
                    float cy = Mathf.Clamp(y, r, h - 1 - r);
                    float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float a = Mathf.Clamp01((r - dist) * 1.6f);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, makeNoLongerReadable: true);
            _cachedConfettiPill = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            return _cachedConfettiPill;
        }

        private void OnDestroy()
        {
            ResetVisuals();
        }

        /// <summary>
        /// Drives continuous unscaled sunburst rotation, halo pulse, star twinkles, and confetti cannon physics.
        /// Destroys faded-out confetti pieces automatically so idle unlock modals never dirty the UI Canvas.
        /// </summary>
        internal sealed class CelebrationVfxDriver : MonoBehaviour
        {
            public bool Animate;
            public RectTransform HaloRect;
            public RectTransform SunburstBack;
            public RectTransform SunburstFront;
            public RectTransform DishRect;
            public float ConfettiFadeStart = 1.55f;
            public float ConfettiFadeDuration = 0.55f;

            private struct TwinkleStar
            {
                public RectTransform Rect;
                public float Phase;
                public float Speed;
                public float StartTime;
            }

            public struct ConfettiPiece
            {
                public RectTransform Rect;
                public Image Image;
                public Color BaseColor;
                public Vector2 Velocity;
                public float Delay;
                public float SpinSpeed;
                public float FlutterSpeed;
                public float FlutterPhase;
                public float SwayAmp;
                public float Gravity;
                public float Drag;
                public bool IsPaper;
                public float Age;
            }

            private readonly List<TwinkleStar> _twinkles = new List<TwinkleStar>(20);
            private readonly List<ConfettiPiece> _confetti = new List<ConfettiPiece>(72);
            private float _elapsed;

            public int ActiveParticleCount => _twinkles.Count + _confetti.Count;

            public void ResetClock(bool animate)
            {
                Animate = animate;
                _elapsed = 0f;
            }

            public void RegisterTwinkle(RectTransform rt, float phase, float speed, float startTime)
            {
                _twinkles.Add(new TwinkleStar { Rect = rt, Phase = phase, Speed = speed, StartTime = startTime });
            }

            public void AddConfetti(ConfettiPiece piece)
            {
                if (piece.Rect != null) piece.Rect.gameObject.SetActive(false);
                _confetti.Add(piece);
            }

            public void ClearParticles()
            {
                for (int i = 0; i < _twinkles.Count; i++)
                {
                    if (_twinkles[i].Rect != null)
                    {
                        Tween.StopAll(_twinkles[i].Rect);
                        Destroy(_twinkles[i].Rect.gameObject);
                    }
                }
                _twinkles.Clear();

                for (int i = 0; i < _confetti.Count; i++)
                    if (_confetti[i].Rect != null) Destroy(_confetti[i].Rect.gameObject);
                _confetti.Clear();
            }

            private void Update()
            {
                if (!Animate) return;
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                _elapsed += dt;

                if (SunburstBack != null)
                    SunburstBack.Rotate(0f, 0f, -14f * dt);
                if (SunburstFront != null)
                    SunburstFront.Rotate(0f, 0f, 9.5f * dt);

                if (HaloRect != null && _elapsed > 0.48f)
                {
                    float pulse = 1.0f + 0.055f * Mathf.Sin((_elapsed - 0.48f) * 3.4f);
                    HaloRect.localScale = Vector3.one * pulse;
                }

                if (DishRect != null && _elapsed > 0.56f)
                {
                    float breathe = 1.0f + 0.025f * Mathf.Sin((_elapsed - 0.56f) * 3.2f);
                    DishRect.localScale = Vector3.one * breathe;
                }

                for (int i = 0; i < _twinkles.Count; i++)
                {
                    var t = _twinkles[i];
                    if (t.Rect == null || _elapsed < t.StartTime) continue;
                    float localT = _elapsed - t.StartTime;
                    float pulse = 0.88f + 0.22f * Mathf.Sin(localT * t.Speed + t.Phase);
                    t.Rect.localScale = Vector3.one * pulse;
                }

                for (int i = _confetti.Count - 1; i >= 0; i--)
                {
                    var c = _confetti[i];
                    if (c.Rect == null)
                    {
                        _confetti.RemoveAt(i);
                        continue;
                    }
                    if (_elapsed < c.Delay) continue;

                    if (!c.Rect.gameObject.activeSelf)
                        c.Rect.gameObject.SetActive(true);

                    c.Age += dt;
                    if (c.Age >= ConfettiFadeStart + ConfettiFadeDuration)
                    {
                        Destroy(c.Rect.gameObject);
                        _confetti.RemoveAt(i);
                        continue;
                    }

                    float dragFactor = Mathf.Max(0f, 1f - c.Drag * dt);
                    c.Velocity.x *= dragFactor;
                    c.Velocity.y = c.Velocity.y * dragFactor - c.Gravity * dt;
                    if (c.Velocity.y < -220f) c.Velocity.y = Mathf.Lerp(c.Velocity.y, -200f, dt * 3f);

                    float swayX = Mathf.Sin(c.Age * 4.2f + c.FlutterPhase) * c.SwayAmp * dt;
                    c.Rect.anchoredPosition += new Vector2(c.Velocity.x * dt + swayX, c.Velocity.y * dt);
                    c.Rect.Rotate(0f, 0f, c.SpinSpeed * dt);

                    if (c.IsPaper)
                    {
                        float flip = Mathf.Cos(c.Age * c.FlutterSpeed + c.FlutterPhase);
                        float sx = Mathf.Sign(flip) * Mathf.Max(0.22f, Mathf.Abs(flip));
                        c.Rect.localScale = new Vector3(sx, 1f, 1f);
                    }

                    if (c.Age > ConfettiFadeStart && c.Image != null)
                    {
                        float fade = Mathf.Clamp01(1f - (c.Age - ConfettiFadeStart) / Mathf.Max(0.01f, ConfettiFadeDuration));
                        var col = c.BaseColor;
                        col.a *= fade;
                        c.Image.color = col;
                    }

                    _confetti[i] = c;
                }
            }
        }
    }
}
