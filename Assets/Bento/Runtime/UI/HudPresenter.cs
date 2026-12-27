using System;
using Bento.Core.Sessions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    public sealed class HudPresenter : MonoBehaviour
    {
        [SerializeField] private TMP_Text levelTitleText;
        [SerializeField] private Image chapterBadgeIcon;
        [SerializeField] private TMP_Text pieceCounterText;
        [SerializeField] private TMP_Text coinsText;
        [SerializeField] private TMP_Text hintBadgeText;
        [SerializeField] private TMP_Text trialBannerText;
        [SerializeField] private Button backButton;
        [SerializeField] private Button undoButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button hintButton;
        [SerializeField] private Button rotateButton;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button shopButton;

        private GameSession _session;

        public RectTransform CoinsPillAnchor => coinsText != null
            ? (shopButton != null ? shopButton.GetComponent<RectTransform>() : coinsText.rectTransform)
            : null;

        public event Action OnBackClicked;
        public event Action OnUndoClicked;
        public event Action OnRestartClicked;
        public event Action OnHintClicked;
        public event Action OnRotateClicked;
        public event Action OnPauseClicked;
        public event Action OnShopClicked;

        public void Configure(
            TMP_Text title,
            TMP_Text pieceCounter,
            TMP_Text coins,
            TMP_Text hintBadge,
            TMP_Text trialBanner,
            Button back,
            Button undo,
            Button restart,
            Button hint,
            Button rotate,
            Button pause,
            Button shop)
        {
            levelTitleText = title;
            pieceCounterText = pieceCounter;
            coinsText = coins;
            hintBadgeText = hintBadge;
            trialBannerText = trialBanner;
            backButton = back;
            undoButton = undo;
            restartButton = restart;
            hintButton = hint;
            rotateButton = rotate;
            pauseButton = pause;
            shopButton = shop;
            WireButtons();
        }

        private void Awake()
        {
            WireButtons();
        }

        private void WireButtons()
        {
            BindBtn(backButton, () => OnBackClicked?.Invoke());
            BindBtn(undoButton, () => OnUndoClicked?.Invoke());
            BindBtn(restartButton, () => OnRestartClicked?.Invoke());
            BindBtn(hintButton, () => OnHintClicked?.Invoke());
            BindBtn(rotateButton, () => OnRotateClicked?.Invoke());
            BindBtn(pauseButton, () => OnPauseClicked?.Invoke());
            BindBtn(shopButton, () => OnShopClicked?.Invoke());
        }

        private static void BindBtn(Button btn, Action handler)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() => handler());
            BentoButtonFeedback.Attach(btn);
        }

        public void BindSession(GameSession session, string displayTitle, Sprite chapterBadge = null)
        {
            UnbindSession();
            _session = session;
            SetDisplayTitle(displayTitle, chapterBadge);

            if (_session != null)
            {
                _session.OnBoardChanged += RefreshBoardStats;
                _session.OnUndoRedoChanged += RefreshBoardStats;
                _session.OnSessionReset += RefreshBoardStats;
            }
            RefreshBoardStats();
            RefreshLocalizedLabels();
        }

        public void SetDisplayTitle(string displayTitle, Sprite chapterBadge = null)
        {
            if (levelTitleText != null)
                levelTitleText.text = displayTitle ?? (_session?.Level != null ? $"Level {_session.Level.OrderInChapter}" : "Level 1");
            if (chapterBadgeIcon != null)
            {
                chapterBadgeIcon.sprite = chapterBadge;
                chapterBadgeIcon.gameObject.SetActive(chapterBadge != null);
            }
        }

        public void RefreshLocalizedLabels()
        {
            // Icon-only Gameplay Action Bar: hide text labels cleanly on all 4 action buttons
            HideBtnText(undoButton);
            HideBtnText(rotateButton);
            HideBtnText(restartButton);
            if (hintButton != null)
            {
                var tmps = hintButton.GetComponentsInChildren<TMP_Text>(true);
                for (int i = 0; i < tmps.Length; i++)
                {
                    if (tmps[i] != null && tmps[i] != hintBadgeText)
                        tmps[i].gameObject.SetActive(false);
                }
            }
        }

        private static void HideBtnText(Button btn)
        {
            if (btn == null) return;
            var lbl = btn.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null) lbl.gameObject.SetActive(false);
        }

        public void UpdateWallet(int coins, int hints, string trialBanner = null)
        {
            if (coinsText != null)
            {
                coinsText.textWrappingMode = TextWrappingModes.NoWrap;
                coinsText.enableAutoSizing = true;
                coinsText.fontSizeMin = 15f;
                coinsText.fontSizeMax = 24f;
                coinsText.margin = Vector4.zero;
                coinsText.text = coins.ToString();
            }
            if (hintBadgeText != null) hintBadgeText.text = hints > 0 ? hints.ToString() : "+";
            if (trialBannerText != null)
            {
                bool showTrial = !string.IsNullOrEmpty(trialBanner);
                trialBannerText.gameObject.SetActive(showTrial);
                if (showTrial) trialBannerText.text = trialBanner;
            }
        }

        public void SetHintBusy(bool busy)
        {
            if (hintButton != null)
            {
                hintButton.interactable = !busy;
                SyncBorderlessIconAlpha(hintButton, !busy);
            }
        }

        private void RefreshBoardStats()
        {
            if (_session == null) return;
            if (pieceCounterText != null)
                pieceCounterText.text = $"{_session.PlacedCount} / {_session.Level.Pieces.Count}";
            if (undoButton != null)
            {
                undoButton.interactable = _session.CanUndo;
                SyncBorderlessIconAlpha(undoButton, _session.CanUndo);
            }
        }

        private static void SyncBorderlessIconAlpha(Button btn, bool enabled)
        {
            if (btn == null) return;
            var icon = btn.transform.Find("Content/Icon")?.GetComponent<UnityEngine.UI.Image>()
                       ?? btn.transform.Find("Icon")?.GetComponent<UnityEngine.UI.Image>();
            if (icon != null)
                icon.color = enabled ? Color.white : new Color(0.65f, 0.58f, 0.50f, 0.42f);
        }

        private void UnbindSession()
        {
            if (_session == null) return;
            _session.OnBoardChanged -= RefreshBoardStats;
            _session.OnUndoRedoChanged -= RefreshBoardStats;
            _session.OnSessionReset -= RefreshBoardStats;
            _session = null;
        }

        private void OnDestroy()
        {
            UnbindSession();
        }
    }
}
