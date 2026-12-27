using System;
using Bento.Runtime.Feedback;
using Bento.Runtime.Rendering;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Full-celebration unlock modal displayed whenever the player purchases or unlocks a new Bento Box theme
    /// OR a new My Bento food/decor item. Reuses CelebrationController's shared sunburst, banner, starburst,
    /// and confetti VFX helpers so Win and Unlock celebrations stay 100% consistent.
    /// </summary>
    public sealed class BoxUnlockPopupView : MonoBehaviour
    {
        private static readonly Color SubtitleCream = new Color(1f, 0.94f, 0.82f, 0.96f);

        [SerializeField] private Sprite primaryBtnSprite;
        [SerializeField] private Sprite secondaryBtnSprite;
        [SerializeField] private Sprite ribbonSprite;
        [SerializeField] private Sprite starSprite;
        [SerializeField] private Sprite sparkleSprite;
        [SerializeField] private Sprite[] celebrationSprites;
        [SerializeField] private TMP_FontAsset displayFont;
        [SerializeField] private TMP_FontAsset bodyFont;

        private bool _built;
        private CanvasGroup _rootCanvasGroup;
        private CelebrationController.CelebrationVfxDriver _vfxDriver;
        private RectTransform _haloRect;
        private RectTransform _sunburstBack;
        private RectTransform _sunburstFront;
        private Image _shockwaveImg;
        private Image _itemPreviewImg;
        private RectTransform _confettiLayerRt;
        private RectTransform _bannerRect;
        private RectTransform _bannerLeftStar;
        private RectTransform _bannerRightStar;
        private RectTransform _bannerBow;
        private TMP_Text _bannerTitleText;
        private RectTransform _plaqueRect;
        private TMP_Text _itemTitleText;
        private TMP_Text _itemSubtitleText;
        private RectTransform _confirmBtnRect;
        private Button _confirmButton;
        private RectTransform _starburstLayerRt;
        private Action _onConfirmed;

        public string CurrentTitle => _itemTitleText != null ? _itemTitleText.text : "";
        public int ActiveVfxParticleCount => _vfxDriver != null ? _vfxDriver.ActiveParticleCount : 0;

        public void Configure(
            Sprite panelBg,
            Sprite primaryBtn,
            Sprite sparkle,
            TMP_FontAsset dispFont,
            TMP_FontAsset bFont = null,
            Sprite[] particles = null,
            Sprite secondaryBtn = null,
            Sprite ribbon = null,
            Sprite star = null)
        {
            primaryBtnSprite = primaryBtn;
            sparkleSprite = sparkle;
            if (particles != null && particles.Length > 0) celebrationSprites = particles;
            if (secondaryBtn != null) secondaryBtnSprite = secondaryBtn;
            if (ribbon != null) ribbonSprite = ribbon;
            if (star != null) starSprite = star;
            displayFont = dispFont;
            bodyFont = bFont != null ? bFont : dispFont;
        }

        public void SetCelebrationSprites(Sprite[] particles)
        {
            celebrationSprites = particles;
        }

        public void Show(BoxThemeEntry theme, AudioService audio, HapticService haptics, bool reducedMotion, Action onConfirmed = null)
        {
            if (theme == null) return;
            Sprite thumb = theme.ShopPreviewSprite != null
                ? theme.ShopPreviewSprite
                : (theme.BoxLidSprite != null ? theme.BoxLidSprite : theme.FrameSprite9Slice);

            string title = BentoLoc.ThemeName(theme.ThemeId, theme.DisplayName);
            string subtitle = BentoLoc.ThemeSubtitle(theme.ThemeId, theme.MaterialSubtitle) + "\nEquipped & Ready to Play!";
            ShowItem(thumb, title, "NEW BENTO BOX!", subtitle, audio, haptics, reducedMotion, onConfirmed);
        }

        public void ShowItem(
            Sprite itemSprite,
            string itemTitle,
            string bannerHeading,
            string subtitleText,
            AudioService audio,
            HapticService haptics,
            bool reducedMotion,
            Action onConfirmed = null)
        {
            EnsureBuilt();
            StopAllTweens();
            _vfxDriver.ClearParticles();

            _onConfirmed = onConfirmed;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();

            if (_bannerTitleText != null)
                _bannerTitleText.text = string.IsNullOrEmpty(bannerHeading) ? "NEW UNLOCK!" : bannerHeading;

            if (_itemPreviewImg != null)
            {
                _itemPreviewImg.sprite = itemSprite;
                _itemPreviewImg.preserveAspect = true;
                _itemPreviewImg.gameObject.SetActive(itemSprite != null);
            }

            if (_itemTitleText != null)
                _itemTitleText.text = itemTitle ?? "";

            if (_itemSubtitleText != null)
            {
                _itemSubtitleText.text = subtitleText ?? "";
                _itemSubtitleText.gameObject.SetActive(!string.IsNullOrEmpty(subtitleText));
            }

            audio?.Play(BentoSfx.BoxUnlock, pitchJitter: 0f);
            haptics?.PlayHeavy();

            var burstStars = CelebrationController.SpawnRadialStarburst(
                _starburstLayerRt,
                _vfxDriver,
                celebrationSprites,
                starSprite,
                sparkleSprite,
                anchorY: 0.525f,
                radiusScale: 0.94f,
                reducedMotion: reducedMotion);

            if (!reducedMotion)
                CelebrationController.SpawnConfettiCannons(_confettiLayerRt, _vfxDriver, celebrationSprites, starSprite, sparkleSprite, seedSalt: 0x3C91);

            _vfxDriver.ResetClock(animate: !reducedMotion);

            if (reducedMotion)
            {
                if (_rootCanvasGroup != null) _rootCanvasGroup.alpha = 1f;
                if (_haloRect != null) _haloRect.localScale = Vector3.one;
                if (_sunburstBack != null) _sunburstBack.localScale = Vector3.one;
                if (_sunburstFront != null) _sunburstFront.localScale = Vector3.one;
                if (_shockwaveImg != null) _shockwaveImg.gameObject.SetActive(false);
                if (_itemPreviewImg != null)
                {
                    _itemPreviewImg.rectTransform.localScale = Vector3.one;
                    _itemPreviewImg.rectTransform.localRotation = Quaternion.identity;
                }
                if (_bannerRect != null) _bannerRect.localScale = Vector3.one;
                if (_bannerLeftStar != null) _bannerLeftStar.localScale = Vector3.one;
                if (_bannerRightStar != null) _bannerRightStar.localScale = Vector3.one;
                if (_bannerBow != null) _bannerBow.localScale = Vector3.one;
                if (_plaqueRect != null) _plaqueRect.localScale = Vector3.one;
                if (_confirmBtnRect != null) _confirmBtnRect.localScale = Vector3.one;
                return;
            }

            if (_rootCanvasGroup != null)
            {
                _rootCanvasGroup.alpha = 0f;
                Tween.Alpha(_rootCanvasGroup, 1f, 0.18f, Ease.OutQuad, useUnscaledTime: true);
            }
            if (_haloRect != null)
            {
                _haloRect.localScale = Vector3.one * 0.38f;
                Tween.Scale(_haloRect, Vector3.one, 0.45f, Ease.OutBack, useUnscaledTime: true);
            }
            if (_sunburstBack != null)
            {
                _sunburstBack.localScale = Vector3.one * 0.35f;
                Tween.Scale(_sunburstBack, Vector3.one, 0.50f, Ease.OutBack, useUnscaledTime: true);
            }
            if (_sunburstFront != null)
            {
                _sunburstFront.localScale = Vector3.one * 0.35f;
                Tween.Scale(_sunburstFront, Vector3.one, 0.54f, Ease.OutBack, startDelay: 0.04f, useUnscaledTime: true);
            }
            if (_shockwaveImg != null)
            {
                _shockwaveImg.gameObject.SetActive(true);
                _shockwaveImg.color = new Color(1f, 0.92f, 0.52f, 0.92f);
                _shockwaveImg.rectTransform.localScale = Vector3.one * 0.32f;
                Tween.Scale(_shockwaveImg.rectTransform, Vector3.one * 1.65f, 0.62f, Ease.OutCubic, startDelay: 0.05f, useUnscaledTime: true);
                Tween.Alpha(_shockwaveImg, 0f, 0.52f, Ease.OutQuad, startDelay: 0.12f, useUnscaledTime: true);
            }
            if (_itemPreviewImg != null)
            {
                var irt = _itemPreviewImg.rectTransform;
                irt.localScale = Vector3.one * 0.22f;
                irt.localRotation = Quaternion.identity;
                Tween.Scale(irt, Vector3.one, 0.44f, Ease.OutBack, useUnscaledTime: true);
                Sequence.Create(useUnscaledTime: true)
                    .Chain(Tween.LocalRotation(irt, Quaternion.Euler(0f, 0f, -6f), 0.14f, Ease.OutQuad, useUnscaledTime: true))
                    .Chain(Tween.LocalRotation(irt, Quaternion.Euler(0f, 0f, 4.5f), 0.16f, Ease.InOutSine, useUnscaledTime: true))
                    .Chain(Tween.LocalRotation(irt, Quaternion.Euler(0f, 0f, -1.8f), 0.14f, Ease.InOutSine, useUnscaledTime: true))
                    .Chain(Tween.LocalRotation(irt, Quaternion.identity, 0.14f, Ease.OutQuad, useUnscaledTime: true));
            }
            if (_bannerRect != null)
            {
                _bannerRect.localScale = Vector3.one * 0.28f;
                Tween.Scale(_bannerRect, Vector3.one, 0.40f, Ease.OutBack, startDelay: 0.07f, useUnscaledTime: true);
            }
            if (_bannerBow != null)
            {
                _bannerBow.localScale = Vector3.one * 0.2f;
                Tween.Scale(_bannerBow, Vector3.one, 0.42f, Ease.OutBack, startDelay: 0.18f, useUnscaledTime: true);
            }
            if (_bannerLeftStar != null)
            {
                _bannerLeftStar.localScale = Vector3.zero;
                Tween.Scale(_bannerLeftStar, Vector3.one, 0.38f, Ease.OutBack, startDelay: 0.22f, useUnscaledTime: true);
            }
            if (_bannerRightStar != null)
            {
                _bannerRightStar.localScale = Vector3.zero;
                Tween.Scale(_bannerRightStar, Vector3.one, 0.38f, Ease.OutBack, startDelay: 0.28f, useUnscaledTime: true);
            }
            if (_plaqueRect != null)
            {
                _plaqueRect.localScale = Vector3.one * 0.5f;
                Tween.Scale(_plaqueRect, Vector3.one, 0.34f, Ease.OutBack, startDelay: 0.18f, useUnscaledTime: true);
            }
            if (_confirmBtnRect != null)
            {
                _confirmBtnRect.localScale = Vector3.one * 0.5f;
                Tween.Scale(_confirmBtnRect, Vector3.one, 0.36f, Ease.OutBack, startDelay: 0.26f, useUnscaledTime: true);
            }

            for (int i = 0; i < burstStars.Count; i++)
            {
                var (prt, endPos, delay) = burstStars[i];
                Tween.UIAnchoredPosition(prt, endPos, 0.52f, Ease.OutBack, startDelay: delay, useUnscaledTime: true);
                Tween.Scale(prt, Vector3.one, 0.38f, Ease.OutBack, startDelay: delay, useUnscaledTime: true);
            }
        }

        public void Hide()
        {
            if (_vfxDriver != null)
            {
                _vfxDriver.ResetClock(animate: false);
                _vfxDriver.ClearParticles();
            }
            StopAllTweens();
            gameObject.SetActive(false);
            var cb = _onConfirmed;
            _onConfirmed = null;
            cb?.Invoke();
        }

        private void OnDestroy()
        {
            if (_vfxDriver != null)
            {
                _vfxDriver.ResetClock(animate: false);
                _vfxDriver.ClearParticles();
            }
            StopAllTweens();
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var rt = transform as RectTransform;
            if (rt != null) CelebrationController.StretchFull(rt);

            _rootCanvasGroup = GetComponent<CanvasGroup>();
            if (_rootCanvasGroup == null) _rootCanvasGroup = gameObject.AddComponent<CanvasGroup>();

            _vfxDriver = GetComponent<CelebrationController.CelebrationVfxDriver>();
            if (_vfxDriver == null) _vfxDriver = gameObject.AddComponent<CelebrationController.CelebrationVfxDriver>();
            _vfxDriver.ConfettiFadeStart = 2.20f;
            _vfxDriver.ConfettiFadeDuration = 0.65f;

            // 1. Fullscreen raycast-blocking warm festive scrim (dark cocoa keeps busy Shop/Studio cards calm behind)
            var scrim = GetComponent<Image>();
            if (scrim == null) scrim = gameObject.AddComponent<Image>();
            scrim.color = new Color(0.11f, 0.05f, 0.02f, 0.85f);
            scrim.raycastTarget = true;

            // 2. Radiant Golden Halo & Counter-Rotating Sunburst Rays
            var haloImg = CelebrationController.CreateUiImage("GoldenHaloGlow", transform, CelebrationController.GetRadialGlowSprite(), new Color(1f, 0.84f, 0.36f, 0.86f));
            _haloRect = haloImg.rectTransform;
            CelebrationController.CenterAt(_haloRect, 0.5f, 0.525f, 1020f, 1020f);
            _vfxDriver.HaloRect = _haloRect;

            var raysBack = CelebrationController.CreateUiImage("SunburstBack", transform, CelebrationController.GetSunburstSprite(), new Color(1f, 0.90f, 0.48f, 0.56f));
            _sunburstBack = raysBack.rectTransform;
            CelebrationController.CenterAt(_sunburstBack, 0.5f, 0.525f, 1280f, 1280f);
            _vfxDriver.SunburstBack = _sunburstBack;

            var raysFront = CelebrationController.CreateUiImage("SunburstFront", transform, CelebrationController.GetSunburstSprite(), new Color(1f, 0.97f, 0.76f, 0.36f));
            _sunburstFront = raysFront.rectTransform;
            CelebrationController.CenterAt(_sunburstFront, 0.5f, 0.525f, 980f, 980f);
            _sunburstFront.localRotation = Quaternion.Euler(0f, 0f, 15f);
            _vfxDriver.SunburstFront = _sunburstFront;

            // 3. Expanding celebratory golden shockwave ring
            _shockwaveImg = CelebrationController.CreateUiImage("ShockwaveRing", transform, CelebrationController.GetRingSprite(), new Color(1f, 0.92f, 0.52f, 0.92f));
            CelebrationController.CenterAt(_shockwaveImg.rectTransform, 0.5f, 0.525f, 560f, 560f);

            // 4. Large Unlocked Bento Box / Item Showcase
            _itemPreviewImg = CelebrationController.CreateUiImage("BoxPreview", transform, null, Color.white);
            CelebrationController.CenterAt(_itemPreviewImg.rectTransform, 0.5f, 0.525f, 440f, 440f);
            _itemPreviewImg.preserveAspect = true;
            _vfxDriver.DishRect = _itemPreviewImg.rectTransform;

            // 5. Confetti & Sakura Cannon layer (nested Canvas isolates confetti rebuilds from Shop/Menu UI while preserving sibling Z-order)
            var confGo = new GameObject("ConfettiCannonsLayer", typeof(RectTransform), typeof(Canvas));
            confGo.transform.SetParent(transform, false);
            _confettiLayerRt = confGo.GetComponent<RectTransform>();
            CelebrationController.StretchFull(_confettiLayerRt);

            // 6. Shared Hand-Drawn Festive Coral Ribbon Banner
            _bannerRect = CelebrationController.BuildFestiveBanner(
                transform,
                "UnlockBanner",
                "NEW BENTO BOX!",
                anchorY: 0.755f,
                width: 640f,
                height: 126f,
                primaryBtnSprite,
                ribbonSprite,
                starSprite,
                celebrationSprites,
                sparkleSprite,
                displayFont,
                out _bannerLeftStar,
                out _bannerRightStar,
                out _bannerBow,
                out _bannerTitleText);

            // 7. Warm Cream-Wood Name Plaque + Subtitle + Awesome CTA
            BuildFooterControls();

            // 8. Foreground Starburst Fireworks IN FRONT OF the unlocked Box/Item rim (nested Canvas isolates twinkles)
            var burstGo = new GameObject("SparkleRingFront", typeof(RectTransform), typeof(Canvas));
            burstGo.transform.SetParent(transform, false);
            _starburstLayerRt = burstGo.GetComponent<RectTransform>();
            CelebrationController.StretchFull(_starburstLayerRt);
        }

        private void BuildFooterControls()
        {
            var plaqueImg = CelebrationController.CreateUiImage(
                "NamePlaque",
                transform,
                secondaryBtnSprite,
                secondaryBtnSprite != null ? Color.white : new Color(0.98f, 0.94f, 0.85f, 0.96f));
            _plaqueRect = plaqueImg.rectTransform;
            CelebrationController.CenterAt(_plaqueRect, 0.5f, 0.295f, 540f, 78f);
            if (secondaryBtnSprite != null)
            {
                plaqueImg.type = Image.Type.Sliced;
                plaqueImg.pixelsPerUnitMultiplier = 2.0f;
            }

            var titleGo = new GameObject("ThemeName", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(_plaqueRect, false);
            var trt = titleGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.08f, 0.10f);
            trt.anchorMax = new Vector2(0.92f, 0.90f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            _itemTitleText = titleGo.GetComponent<TextMeshProUGUI>();
            if (displayFont != null) _itemTitleText.font = displayFont;
            _itemTitleText.fontSize = 32f;
            _itemTitleText.enableAutoSizing = true;
            _itemTitleText.fontSizeMin = 20f;
            _itemTitleText.fontSizeMax = 34f;
            _itemTitleText.fontStyle = FontStyles.Bold;
            _itemTitleText.alignment = TextAlignmentOptions.Center;
            _itemTitleText.color = CelebrationController.TextDarkBrown;
            _itemTitleText.raycastTarget = false;

            var subGo = new GameObject("Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            subGo.transform.SetParent(transform, false);
            var srt = subGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.10f, 0.205f);
            srt.anchorMax = new Vector2(0.90f, 0.268f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            _itemSubtitleText = subGo.GetComponent<TextMeshProUGUI>();
            if (bodyFont != null) _itemSubtitleText.font = bodyFont;
            else if (displayFont != null) _itemSubtitleText.font = displayFont;
            _itemSubtitleText.fontSize = 23f;
            _itemSubtitleText.enableAutoSizing = true;
            _itemSubtitleText.fontSizeMin = 17f;
            _itemSubtitleText.fontSizeMax = 24f;
            _itemSubtitleText.fontStyle = FontStyles.Bold;
            _itemSubtitleText.alignment = TextAlignmentOptions.Center;
            _itemSubtitleText.color = SubtitleCream;
            _itemSubtitleText.outlineWidth = 0.28f;
            _itemSubtitleText.outlineColor = CelebrationController.BannerOutlineBrown;
            _itemSubtitleText.raycastTarget = false;

            var btnGo = new GameObject("Btn_Awesome", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(transform, false);
            _confirmBtnRect = btnGo.GetComponent<RectTransform>();
            CelebrationController.CenterAt(_confirmBtnRect, 0.5f, 0.140f, 440f, 96f);
            var btnImg = btnGo.GetComponent<Image>();
            if (primaryBtnSprite != null)
            {
                btnImg.sprite = primaryBtnSprite;
                btnImg.type = Image.Type.Sliced;
                btnImg.pixelsPerUnitMultiplier = 1.75f;
                btnImg.color = Color.white;
            }
            else
            {
                btnImg.color = BentoUiTokens.BtnPrimary;
            }
            _confirmButton = btnGo.GetComponent<Button>();
            _confirmButton.onClick.AddListener(Hide);
            BentoButtonFeedback.Attach(_confirmButton);

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(btnGo.transform, false);
            CelebrationController.StretchFull(lblGo.GetComponent<RectTransform>());
            var lTmp = lblGo.GetComponent<TextMeshProUGUI>();
            if (displayFont != null) lTmp.font = displayFont;
            lTmp.text = "AWESOME!";
            lTmp.fontSize = 32f;
            lTmp.fontStyle = FontStyles.Bold;
            lTmp.alignment = TextAlignmentOptions.Center;
            lTmp.color = CelebrationController.TextCream;
            lTmp.outlineWidth = 0.20f;
            lTmp.outlineColor = CelebrationController.BannerOutlineBrown;
            lTmp.raycastTarget = false;
        }

        private void StopAllTweens()
        {
            if (_rootCanvasGroup != null) Tween.StopAll(_rootCanvasGroup);
            if (_haloRect != null) Tween.StopAll(_haloRect);
            if (_sunburstBack != null) Tween.StopAll(_sunburstBack);
            if (_sunburstFront != null) Tween.StopAll(_sunburstFront);
            if (_shockwaveImg != null) { Tween.StopAll(_shockwaveImg); Tween.StopAll(_shockwaveImg.rectTransform); }
            if (_itemPreviewImg != null) Tween.StopAll(_itemPreviewImg.rectTransform);
            if (_bannerRect != null) Tween.StopAll(_bannerRect);
            if (_bannerBow != null) Tween.StopAll(_bannerBow);
            if (_bannerLeftStar != null) Tween.StopAll(_bannerLeftStar);
            if (_bannerRightStar != null) Tween.StopAll(_bannerRightStar);
            if (_plaqueRect != null) Tween.StopAll(_plaqueRect);
            if (_confirmBtnRect != null) Tween.StopAll(_confirmBtnRect);
        }
    }
}
