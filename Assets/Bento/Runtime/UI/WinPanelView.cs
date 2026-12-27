using System;
using System.Collections.Generic;
using Bento.Runtime.Feedback;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    public sealed class WinPanelView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text statsText;
        [SerializeField] private TMP_Text movesValueText;
        [SerializeField] private TMP_Text timeValueText;
        [SerializeField] private TMP_Text rewardCoinsText;
        [SerializeField] private Image[] starImages;
        [SerializeField] private Sprite starFilledSprite;
        [SerializeField] private Sprite starEmptySprite;
        [SerializeField] private Sprite[] starBurstSprites;
        [SerializeField] private Button doubleCoinsButton;
        [SerializeField] private TMP_Text doubleCoinsButtonLabel;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private Button replayButton;
        [SerializeField] private Button menuButton;

        private readonly List<GameObject> _transientVfx = new List<GameObject>();

        public void SetStarBurstSprites(Sprite[] sprites)
        {
            starBurstSprites = sprites;
        }

        public RectTransform RewardCoinsAnchor => rewardCoinsText != null ? rewardCoinsText.rectTransform : null;

        public event Action OnDoubleCoinsClicked;
        public event Action OnNextLevelClicked;
        public event Action OnReplayClicked;
        public event Action OnMenuClicked;

        public void Configure(
            TMP_Text title,
            TMP_Text stats,
            TMP_Text rewardCoins,
            Button doubleCoins,
            TMP_Text doubleCoinsLabel,
            Button nextLevel,
            Button replay,
            Button menu,
            Image[] stars = null,
            Sprite filledStar = null,
            Sprite emptyStar = null)
        {
            titleText = title;
            statsText = stats;
            rewardCoinsText = rewardCoins;
            doubleCoinsButton = doubleCoins;
            doubleCoinsButtonLabel = doubleCoinsLabel;
            nextLevelButton = nextLevel;
            replayButton = replay;
            menuButton = menu;
            if (stars != null && stars.Length > 0) starImages = stars;
            if (filledStar != null) starFilledSprite = filledStar;
            if (emptyStar != null) starEmptySprite = emptyStar;
            WireButtons();
        }

        private void Awake() => WireButtons();

        private void WireButtons()
        {
            BindBtn(doubleCoinsButton, () => OnDoubleCoinsClicked?.Invoke());
            BindBtn(nextLevelButton, () => OnNextLevelClicked?.Invoke());
            BindBtn(replayButton, () => OnReplayClicked?.Invoke());
            BindBtn(menuButton, () => OnMenuClicked?.Invoke());
        }

        private static void BindBtn(Button btn, Action handler)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => handler());
            BentoButtonFeedback.Attach(btn);
        }

        public void Show(
            string levelTitle,
            int moves,
            float elapsedSeconds,
            int baseCoinsEarned,
            bool hasNextLevel,
            bool canDoubleCoins,
            int earnedStars = 3,
            int undoCount = 0,
            int hintsUsed = 0,
            int starBonusCoins = 0,
            bool reducedMotion = false,
            AudioService audioService = null)
        {
            ClearTransientVfx();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            int clampedStars = Mathf.Clamp(earnedStars, 1, 3);
            int secs = Mathf.Max(1, Mathf.RoundToInt(elapsedSeconds));

            // Celebratory card pop-in
            if (transform.childCount > 0)
            {
                var cardTf = transform.GetChild(0);
                Tween.StopAll(cardTf);
                if (!reducedMotion)
                {
                    cardTf.localScale = Vector3.one * 0.84f;
                    Tween.Scale(cardTf, Vector3.one, 0.32f, Ease.OutBack, useUnscaledTime: true);
                }
                else
                {
                    cardTf.localScale = Vector3.one;
                }
            }

            if (titleText != null) titleText.text = string.IsNullOrEmpty(levelTitle) ? "Level 1" : levelTitle;

            if (movesValueText != null && timeValueText != null)
            {
                movesValueText.text = moves.ToString();
                timeValueText.text = $"{secs}s";
                if (statsText != null) statsText.gameObject.SetActive(false);
            }
            else if (statsText != null)
            {
                statsText.gameObject.SetActive(true);
                statsText.enableAutoSizing = true;
                statsText.fontSizeMin = 16f;
                statsText.fontSizeMax = 24f;
                statsText.textWrappingMode = TextWrappingModes.NoWrap;
                statsText.text = $"{moves}  •  {secs}s";
            }

            if (rewardCoinsText != null)
            {
                rewardCoinsText.enableAutoSizing = true;
                rewardCoinsText.fontSizeMin = 24f;
                rewardCoinsText.fontSizeMax = 40f;
                rewardCoinsText.textWrappingMode = TextWrappingModes.NoWrap;
                rewardCoinsText.text = starBonusCoins > 0
                    ? $"+{baseCoinsEarned}  (+{starBonusCoins})"
                    : $"+{baseCoinsEarned}";
            }

            if (starImages != null)
            {
                for (int i = 0; i < starImages.Length; i++)
                {
                    var img = starImages[i];
                    if (img == null) continue;
                    bool earned = (i + 1) <= clampedStars;
                    img.sprite = earned ? starFilledSprite : starEmptySprite;
                    img.preserveAspect = true;
                    img.color = earned ? Color.white : new Color(1f, 1f, 1f, 0.72f);

                    if (earned && !reducedMotion)
                    {
                        int starIdx = i;
                        var starRt = img.rectTransform;
                        float delay = 0.16f + i * 0.17f;
                        Tween.StopAll(img.transform);
                        img.transform.localScale = Vector3.zero;
                        img.transform.localRotation = Quaternion.Euler(0f, 0f, starIdx == 1 ? -18f : (starIdx == 0 ? 20f : -20f));
                        Tween.LocalRotation(img.transform, Quaternion.identity, 0.36f, Ease.OutBack, startDelay: delay, useUnscaledTime: true);
                        Tween.Scale(img.transform, Vector3.one, 0.36f, Ease.OutBack, startDelay: delay, useUnscaledTime: true)
                            .OnComplete(() =>
                            {
                                if (this == null || !gameObject.activeInHierarchy) return;
                                audioService?.PlayWithPitch(BentoSfx.StarPop, 0.96f + starIdx * 0.13f);
                                SpawnStarSparkleBurst(starRt, starIdx);
                            }, warnIfTargetDestroyed: false);
                    }
                    else
                    {
                        img.transform.localScale = Vector3.one;
                        img.transform.localRotation = Quaternion.identity;
                    }
                }
            }

            if (doubleCoinsButton != null)
            {
                doubleCoinsButton.gameObject.SetActive(canDoubleCoins && baseCoinsEarned > 0);
                doubleCoinsButton.interactable = true;
            }
            if (doubleCoinsButtonLabel != null)
                doubleCoinsButtonLabel.text = $"×2   +{baseCoinsEarned}";

            if (nextLevelButton != null)
                nextLevelButton.gameObject.SetActive(hasNextLevel);
        }

        public void MarkCoinsDoubled(int totalCoinsEarned)
        {
            if (rewardCoinsText != null) rewardCoinsText.text = $"+{totalCoinsEarned}  (×2)";
            if (doubleCoinsButton != null) doubleCoinsButton.interactable = false;
            if (doubleCoinsButtonLabel != null) doubleCoinsButtonLabel.text = "×2";
        }

        public void Hide()
        {
            StopActiveTweens();
            ClearTransientVfx();
            gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            StopActiveTweens();
            ClearTransientVfx();
        }

        private void StopActiveTweens()
        {
            if (transform.childCount > 0)
                Tween.StopAll(transform.GetChild(0));
            if (starImages != null)
            {
                for (int i = 0; i < starImages.Length; i++)
                    if (starImages[i] != null) Tween.StopAll(starImages[i].transform);
            }
        }

        private void SpawnStarSparkleBurst(RectTransform starRt, int starIdx)
        {
            if (starRt == null || !gameObject.activeInHierarchy) return;
            Sprite[] pool = (starBurstSprites != null && starBurstSprites.Length > 0)
                ? starBurstSprites
                : (starFilledSprite != null ? new[] { starFilledSprite } : Array.Empty<Sprite>());
            if (pool.Length == 0) return;

            const int count = 7;
            for (int i = 0; i < count; i++)
            {
                var pGo = new GameObject($"StarBurst_{starIdx}_{i}", typeof(RectTransform), typeof(Image));
                pGo.transform.SetParent(starRt, false);
                _transientVfx.Add(pGo);

                var prt = pGo.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.5f, 0.5f);
                prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.anchoredPosition = Vector2.zero;
                float sz = (i % 2 == 0) ? 44f : 34f;
                prt.sizeDelta = new Vector2(sz, sz);
                prt.localScale = Vector3.one * 0.35f;

                var pImg = pGo.GetComponent<Image>();
                pImg.sprite = pool[(i + starIdx) % pool.Length];
                pImg.preserveAspect = true;
                pImg.color = Color.white;
                pImg.raycastTarget = false;

                float angle = (i / (float)count) * Mathf.PI * 2f + starIdx * 0.45f;
                float radius = (i % 2 == 0) ? 98f : 72f;
                Vector2 target = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

                _ = Sequence.Create(useUnscaledTime: true)
                    .Group(Tween.UIAnchoredPosition(prt, target, 0.48f, Ease.OutCubic, useUnscaledTime: true))
                    .Group(Tween.Scale(prt, Vector3.one * 1.08f, 0.16f, Ease.OutBack, useUnscaledTime: true))
                    .Group(Tween.LocalRotation(prt, Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 55f : -55f)), 0.48f, Ease.OutQuad, useUnscaledTime: true))
                    .Group(Tween.Alpha(pImg, 0f, 0.24f, Ease.InQuad, startDelay: 0.24f, useUnscaledTime: true))
                    .OnComplete(() =>
                    {
                        if (pGo != null) Destroy(pGo);
                    }, warnIfTargetDestroyed: false);
            }
        }

        private void ClearTransientVfx()
        {
            for (int i = 0; i < _transientVfx.Count; i++)
                if (_transientVfx[i] != null) Destroy(_transientVfx[i]);
            _transientVfx.Clear();
        }
    }
}
