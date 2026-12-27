using System;
using Bento.Runtime.Feedback;
using Bento.Runtime.Monetization;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Dedicated Daily Gift Modal opened from the outside Menu Gift Box button:
    /// 1) 7-Day Check-In Streak (Day 1..7 escalating Coins & Hints, Day 7 grand chest)
    /// 2) Daily Active Playtime Milestones (3m / 10m / 20m free claim + optional Watch Ad x2)
    /// </summary>
    public sealed class DailyGiftPopupView : MonoBehaviour
    {
        private static readonly Color TextDarkBrown = new Color(0.24f, 0.14f, 0.07f, 1f);
        private static readonly Color TextSecondary = new Color(0.45f, 0.30f, 0.18f, 1f);
        private static readonly Color SectionHeaderColor = new Color(0.58f, 0.25f, 0.09f, 1f);
        private static readonly Color CardBorder = new Color(0.76f, 0.62f, 0.45f, 1f);
        private static readonly Color CardFill = new Color(0.99f, 0.95f, 0.88f, 1f);
        private static readonly Color TodayHighlightBorder = new Color(0.84f, 0.46f, 0.12f, 1f);
        private static readonly Color TodayHighlightFill = new Color(1f, 0.92f, 0.68f, 1f);
        private static readonly Color ClaimedFill = new Color(0.89f, 0.94f, 0.84f, 1f);
        private static readonly Color ClaimedText = new Color(0.22f, 0.44f, 0.18f, 1f);
        private static readonly Color ProgressTrack = new Color(0.85f, 0.77f, 0.66f, 1f);
        private static readonly Color ProgressFill = new Color(0.89f, 0.56f, 0.18f, 1f);

        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text playtimeLiveText;
        [SerializeField] private TMP_Text toastText;
        [SerializeField] private RectTransform contentContainer;
        [SerializeField] private Button closeButton;
        [SerializeField] private Sprite cardBgSprite;
        [SerializeField] private Sprite primaryBtnSprite;
        [SerializeField] private Sprite secondaryBtnSprite;
        [SerializeField] private Sprite giftIconSprite;
        [SerializeField] private TMP_FontAsset displayFont;
        [SerializeField] private TMP_FontAsset bodyFont;

        private DailyRewardsService _dailyRewards;
        private IAdsService _ads;
        private AdPolicyController _adPolicy;
        private AudioService _audio;
        private CoinFlyVfxOverlay _coinFlyVfx;
        private RectTransform _coinTargetAnchor;
        private bool _reducedMotion;
        private bool _busy;
        private float _uiRefreshAccum;
        private int _lastSeenClaimableCount = -1;

        public event Action OnClosed;

        public void Configure(
            TMP_Text title,
            TMP_Text playtimeLive,
            TMP_Text toast,
            RectTransform container,
            Button closeBtn,
            Sprite primaryBtn,
            Sprite secondaryBtn,
            Sprite giftIcon,
            TMP_FontAsset dispFont,
            TMP_FontAsset bFont)
        {
            titleText = title;
            playtimeLiveText = playtimeLive;
            toastText = toast;
            contentContainer = container;
            closeButton = closeBtn;
            primaryBtnSprite = primaryBtn;
            secondaryBtnSprite = secondaryBtn;
            giftIconSprite = giftIcon;
            displayFont = dispFont;
            bodyFont = bFont;
            WireStaticButtons();
        }

        private void Awake() => WireStaticButtons();

        private void WireStaticButtons()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(Hide);
                BentoButtonFeedback.Attach(closeButton);
            }
        }

        public void Open(
            DailyRewardsService dailyRewards,
            IAdsService ads,
            AdPolicyController adPolicy,
            AudioService audio = null,
            CoinFlyVfxOverlay coinFlyVfx = null,
            RectTransform coinTargetAnchor = null,
            bool reducedMotion = false)
        {
            _dailyRewards = dailyRewards;
            _ads = ads;
            _adPolicy = adPolicy;
            _audio = audio;
            _coinFlyVfx = coinFlyVfx;
            _coinTargetAnchor = coinTargetAnchor;
            _reducedMotion = reducedMotion;
            _uiRefreshAccum = 0f;
            _lastSeenClaimableCount = _dailyRewards != null ? _dailyRewards.GetClaimableCount(DateTime.Now) : 0;

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            SetToast("");
            if (titleText != null) titleText.text = BentoLoc.T("Daily Gift Box", "Hộp Quà Hằng Ngày");
            if (closeButton != null)
            {
                var closeLbl = closeButton.GetComponentInChildren<TMP_Text>(true);
                if (closeLbl != null) closeLbl.text = BentoLoc.T("Close", "Đóng");
            }
            UpdateLiveTimerHeader();
            RebuildContent();

            var sr = contentContainer != null ? contentContainer.GetComponentInParent<ScrollRect>() : null;
            if (sr != null)
            {
                Canvas.ForceUpdateCanvases();
                sr.verticalNormalizedPosition = 1f;
            }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            OnClosed?.Invoke();
        }

        private void Update()
        {
            if (!gameObject.activeInHierarchy || _dailyRewards == null) return;
            _uiRefreshAccum += Time.unscaledDeltaTime;
            if (_uiRefreshAccum >= 0.5f)
            {
                _uiRefreshAccum = 0f;
                UpdateLiveTimerHeader();
                int claimableNow = _dailyRewards.GetClaimableCount(DateTime.Now);
                if (claimableNow != _lastSeenClaimableCount)
                {
                    _lastSeenClaimableCount = claimableNow;
                    RebuildContent();
                }
            }
        }

        private void UpdateLiveTimerHeader()
        {
            if (playtimeLiveText == null || _dailyRewards == null) return;
            int totalSec = Mathf.FloorToInt(_dailyRewards.GetTodayPlaySeconds(DateTime.Now));
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            playtimeLiveText.text = totalSec >= 20 * 60
                ? $"Today: {mins:00}:{secs:00}  •  Daily Goal Reached!"
                : $"Today: {mins:00}:{secs:00}  /  20:00";
        }

        public void RebuildContent()
        {
            if (_dailyRewards == null || contentContainer == null) return;

            for (int i = contentContainer.childCount - 1; i >= 0; i--)
                Destroy(contentContainer.GetChild(i).gameObject);

            DateTime now = DateTime.Now;

            // --- SECTION 1: 7-DAY CHECK-IN STREAK ---
            AddSectionHeader(BentoLoc.T("7-DAY CHECK-IN", "ĐIỂM DANH 7 NGÀY"));
            BuildSevenDayGrid(now);

            // --- SECTION 2: DAILY PLAYTIME MILESTONES ---
            AddSectionHeader(BentoLoc.T("DAILY PLAYTIME", "QUÀ PHÚT CHƠI HẰNG NGÀY"));
            BuildPlaytimeProgressBar(now);

            for (int i = 0; i < DailyRewardsService.PlaytimeMilestones.Length; i++)
                BuildPlaytimeMilestoneCard(DailyRewardsService.PlaytimeMilestones[i], now);

            LayoutRebuilder.ForceRebuildLayoutImmediate(contentContainer);
        }

        private void BuildSevenDayGrid(DateTime now)
        {
            // Row 1: Days 1..4
            var row1 = CreateHorizontalRow("CheckInRow1", 156f, 10f);
            for (int i = 0; i < 4; i++)
                BuildDaySlot(row1.transform, DailyRewardsService.SevenDayRewards[i], now, flexWidth: 1f);

            // Row 2: Days 5, 6 + Grand Day 7 (wider 2x highlight card!)
            var row2 = CreateHorizontalRow("CheckInRow2", 162f, 10f);
            BuildDaySlot(row2.transform, DailyRewardsService.SevenDayRewards[4], now, flexWidth: 1f);
            BuildDaySlot(row2.transform, DailyRewardsService.SevenDayRewards[5], now, flexWidth: 1f);
            BuildDaySlot(row2.transform, DailyRewardsService.SevenDayRewards[6], now, flexWidth: 2f, isGrand: true);
        }

        private void BuildDaySlot(Transform rowParent, DailyCheckInDayInfo info, DateTime now, float flexWidth, bool isGrand = false)
        {
            int state = _dailyRewards.GetCheckInSlotState(info.DayIndex, now); // -1 claimed, 0 today, +1 upcoming
            bool canClaim = state == 0 && !_busy;

            var slot = new GameObject($"DaySlot_{info.DayIndex + 1}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(LayoutElement));
            slot.transform.SetParent(rowParent, false);
            var le = slot.GetComponent<LayoutElement>();
            le.flexibleWidth = flexWidth;
            le.flexibleHeight = 1f;

            var borderImg = slot.GetComponent<UnityEngine.UI.Image>();
            borderImg.color = state == 0 ? TodayHighlightBorder : (state < 0 ? new Color(0.45f, 0.66f, 0.36f, 1f) : CardBorder);

            var face = new GameObject("Face", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            face.transform.SetParent(slot.transform, false);
            var frt = face.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(4f, 4f); frt.offsetMax = new Vector2(-4f, -4f);
            var faceImg = face.GetComponent<UnityEngine.UI.Image>();
            faceImg.color = state == 0 ? TodayHighlightFill : (state < 0 ? ClaimedFill : CardFill);
            faceImg.raycastTarget = false;

            string dayTitle = BentoLoc.CheckInDayTitle(info.DayIndex);
            string rewardTxt = BentoLoc.FormatReward(info.Coins, info.Hints);

            // Day Header
            CreateText(face.transform, "DayTitle", dayTitle + (isGrand ? BentoLoc.T(" (Grand)", " (Quà Lớn)") : ""),
                new Vector2(0.05f, 0.72f), new Vector2(0.95f, 0.96f),
                displayFont, 21f, 15f, 22f, FontStyles.Bold, TextDarkBrown, TextAlignmentOptions.Center);

            // Reward Label
            CreateText(face.transform, "Reward", rewardTxt,
                new Vector2(0.05f, 0.32f), new Vector2(0.95f, 0.72f),
                bodyFont != null ? bodyFont : displayFont, 19f, 14f, 20f, FontStyles.Bold, SectionHeaderColor, TextAlignmentOptions.Center);

            // Status Pill
            string statusTxt = state < 0
                ? BentoLoc.T("Claimed", "Đã nhận")
                : (state == 0 ? BentoLoc.T("CLAIM NOW", "NHẬN NGAY") : BentoLoc.T("Upcoming", "Sắp tới"));
            Color statusCol = state < 0 ? ClaimedText : (state == 0 ? new Color(0.75f, 0.22f, 0.08f, 1f) : TextSecondary);
            CreateText(face.transform, "Status", statusTxt,
                new Vector2(0.05f, 0.06f), new Vector2(0.95f, 0.30f),
                displayFont, 18f, 13f, 19f, FontStyles.Bold, statusCol, TextAlignmentOptions.Center);

            var btn = slot.GetComponent<Button>();
            btn.interactable = canClaim;
            BentoButtonFeedback.Attach(btn);
            var slotRt = slot.GetComponent<RectTransform>();
            btn.onClick.AddListener(() =>
            {
                if (_dailyRewards.TryClaimTodayCheckIn(DateTime.Now, out var claimed))
                {
                    string cTitle = BentoLoc.CheckInDayTitle(claimed.DayIndex);
                    string cReward = BentoLoc.FormatReward(claimed.Coins, claimed.Hints);
                    SetToast($"Checked in {cTitle}: {cReward}!");
                    _audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.03f);
                    if (claimed.Coins > 0)
                        _coinFlyVfx?.PlayBurstFromRect(slotRt, _coinTargetAnchor, claimed.Coins, _audio, _reducedMotion);
                    RebuildContent();
                }
            });
        }

        private void BuildPlaytimeProgressBar(DateTime now)
        {
            float played = _dailyRewards.GetTodayPlaySeconds(now);
            float maxSec = DailyRewardsService.PlaytimeMilestones[DailyRewardsService.PlaytimeMilestones.Length - 1].RequiredSeconds;
            float ratio = Mathf.Clamp01(played / Mathf.Max(1f, maxSec));

            var barRoot = new GameObject("PlaytimeBar", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement));
            barRoot.transform.SetParent(contentContainer, false);
            var le = barRoot.GetComponent<LayoutElement>();
            le.preferredHeight = 24f;
            le.minHeight = 24f;
            var trackImg = barRoot.GetComponent<UnityEngine.UI.Image>();
            trackImg.color = ProgressTrack;
            trackImg.raycastTarget = false;

            var fill = new GameObject("Fill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fill.transform.SetParent(barRoot.transform, false);
            var frt = fill.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(Mathf.Max(0.03f, ratio), 1f);
            frt.offsetMin = new Vector2(3f, 3f);
            frt.offsetMax = new Vector2(-3f, -3f);
            var fillImg = fill.GetComponent<UnityEngine.UI.Image>();
            fillImg.color = ProgressFill;
            fillImg.raycastTarget = false;
        }

        private void BuildPlaytimeMilestoneCard(PlaytimeMilestoneInfo m, DateTime now)
        {
            float played = _dailyRewards.GetTodayPlaySeconds(now);
            bool reached = _dailyRewards.IsPlaytimeMilestoneReached(m.Index, now);
            bool claimed = _dailyRewards.IsPlaytimeMilestoneClaimed(m.Index, now);
            bool doubled = _dailyRewards.IsPlaytimeMilestoneDoubled(m.Index, now);

            var outer = new GameObject($"PlayMilestone_{m.RequiredMinutes}m", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement));
            outer.transform.SetParent(contentContainer, false);
            var le = outer.GetComponent<LayoutElement>();
            le.preferredHeight = (reached && !claimed) ? 148f : 126f;
            le.minHeight = le.preferredHeight;
            outer.GetComponent<UnityEngine.UI.Image>().color = (reached && !claimed) ? TodayHighlightBorder : CardBorder;
            outer.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            var face = new GameObject("Face", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            face.transform.SetParent(outer.transform, false);
            var frt = face.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(3f, 3f); frt.offsetMax = new Vector2(-3f, -3f);
            face.GetComponent<UnityEngine.UI.Image>().color = claimed ? ClaimedFill : ((reached && !claimed) ? TodayHighlightFill : CardFill);
            face.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;

            int remSec = Mathf.Max(0, m.RequiredSeconds - Mathf.FloorToInt(played));
            string mLabel = BentoLoc.PlaytimeMilestoneLabel(m.RequiredMinutes);
            string mReward = BentoLoc.FormatReward(m.Coins, m.Hints);
            string sub = claimed
                ? (doubled
                    ? BentoLoc.T($"{mReward}  •  Claimed x2!", $"{mReward}  •  Đã nhận x2!")
                    : BentoLoc.T($"{mReward}  •  Claimed free", $"{mReward}  •  Đã nhận miễn phí"))
                : (reached
                    ? BentoLoc.T($"Goal reached! Reward: {mReward}", $"Đạt mốc! Thưởng: {mReward}")
                    : BentoLoc.T($"Reward {mReward}  •  {remSec / 60:00}:{remSec % 60:00} left", $"Thưởng {mReward}  •  Còn {remSec / 60:00}:{remSec % 60:00}"));

            CreateText(face.transform, "Title", mLabel,
                new Vector2(0.03f, 0.52f), new Vector2(0.58f, 0.92f),
                displayFont, 23f, 17f, 24f, FontStyles.Bold, TextDarkBrown, TextAlignmentOptions.MidlineLeft);

            CreateText(face.transform, "Sub", sub,
                new Vector2(0.03f, 0.10f), new Vector2(0.58f, 0.52f),
                bodyFont != null ? bodyFont : displayFont, 18f, 14f, 19f, FontStyles.Normal, TextSecondary, TextAlignmentOptions.TopLeft);

            int idx = m.Index;
            if (!reached)
            {
                AddActionButton(face.transform, BentoLoc.T($"{Mathf.Min(m.RequiredMinutes, Mathf.FloorToInt(played / 60f))}/{m.RequiredMinutes} min", $"{Mathf.Min(m.RequiredMinutes, Mathf.FloorToInt(played / 60f))}/{m.RequiredMinutes} phút"),
                    new Vector2(0.61f, 0.20f), new Vector2(0.97f, 0.80f), false, secondaryBtnSprite, 2.0f, null, isPrimary: false);
            }
            else if (!claimed)
            {
                // Free claim (top) + optional Watch Ad x2 (bottom)
                AddActionButton(face.transform, BentoLoc.T("Claim Free", "Nhận miễn phí"),
                    new Vector2(0.61f, 0.53f), new Vector2(0.97f, 0.92f), !_busy, primaryBtnSprite, 2.1f, () =>
                    {
                        if (_dailyRewards.TryClaimPlaytimeMilestone(idx, DateTime.Now, out var info, doubledImmediately: false))
                        {
                            string lbl = BentoLoc.PlaytimeMilestoneLabel(info.RequiredMinutes);
                            string rew = BentoLoc.FormatReward(info.Coins, info.Hints);
                            SetToast($"Claimed {lbl}: {rew}!");
                            _audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.03f);
                            if (info.Coins > 0)
                                _coinFlyVfx?.PlayBurst(new Vector2(Screen.width * 0.5f, Screen.height * 0.45f), _coinTargetAnchor, info.Coins, _audio, _reducedMotion);
                            RebuildContent();
                        }
                    }, isPrimary: true);
                AddActionButton(face.transform, BentoLoc.T("Watch Ad x2", "Xem QC nhận x2"),
                    new Vector2(0.61f, 0.08f), new Vector2(0.97f, 0.47f), !_busy && _ads != null, secondaryBtnSprite, 2.3f, () =>
                    {
                        HandleDoublePlaytimeAdAsync(idx, claimAndDouble: true).Forget();
                    }, isPrimary: false);
            }
            else if (!doubled)
            {
                AddActionButton(face.transform, BentoLoc.T("Ad Bonus x2", "QC nhận thêm x2"),
                    new Vector2(0.61f, 0.20f), new Vector2(0.97f, 0.80f), !_busy && _ads != null, secondaryBtnSprite, 2.1f, () =>
                    {
                        HandleDoublePlaytimeAdAsync(idx, claimAndDouble: false).Forget();
                    }, isPrimary: false);
            }
            else
            {
                AddActionButton(face.transform, BentoLoc.T("All Claimed", "Đã nhận đủ"),
                    new Vector2(0.61f, 0.20f), new Vector2(0.97f, 0.80f), false, secondaryBtnSprite, 2.0f, null, isPrimary: false);
            }
        }

        private async UniTaskVoid HandleDoublePlaytimeAdAsync(int milestoneIndex, bool claimAndDouble)
        {
            if (_busy || _ads == null || _dailyRewards == null) return;
            _busy = true;
            AdResult res;
            try
            {
                res = await _ads.ShowRewardedAsync(RewardedAdPlacement.DailyFreeGift);
            }
            finally
            {
                _busy = false;
            }

            if (this == null) return;
            if (res.IsRewardEarned)
            {
                _adPolicy?.RecordRewardedAdWatched(Time.realtimeSinceStartupAsDouble);
                bool alreadyClaimed = _dailyRewards.IsPlaytimeMilestoneClaimed(milestoneIndex, DateTime.Now);
                bool shouldClaimAndDouble = claimAndDouble && !alreadyClaimed;
                bool ok = shouldClaimAndDouble
                    ? _dailyRewards.TryClaimPlaytimeMilestone(milestoneIndex, DateTime.Now, out var m, doubledImmediately: true)
                    : _dailyRewards.TryDoubleClaimedPlaytimeMilestone(milestoneIndex, DateTime.Now, out m);

                if (ok)
                {
                    string lbl = BentoLoc.PlaytimeMilestoneLabel(m.RequiredMinutes);
                    SetToast($"Awesome! Claimed x2 reward for {lbl}!");
                    _audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.02f);
                    int coinGain = shouldClaimAndDouble ? m.Coins * 2 : m.Coins;
                    if (coinGain > 0)
                        _coinFlyVfx?.PlayBurst(new Vector2(Screen.width * 0.5f, Screen.height * 0.45f), _coinTargetAnchor, coinGain, _audio, _reducedMotion);
                }
            }
            else
            {
                SetToast(BentoLoc.T("Finish watching the video to double your reward.", "Bạn cần xem hết video để nhân đôi phần thưởng."));
            }
            RebuildContent();
        }

        private void SetToast(string msg)
        {
            if (toastText != null) toastText.text = msg ?? "";
        }

        private void AddSectionHeader(string text)
        {
            var go = new GameObject("SectionHeader", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(contentContainer, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 44f;
            le.minHeight = 44f;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (displayFont != null) tmp.font = displayFont;
            tmp.text = text;
            tmp.fontSize = 22f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = SectionHeaderColor;
            tmp.alignment = TextAlignmentOptions.BottomLeft;
            tmp.raycastTarget = false;
        }

        private GameObject CreateHorizontalRow(string name, float height, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(contentContainer, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            return go;
        }

        private void CreateText(Transform parent, string name, string text, Vector2 minAnchor, Vector2 maxAnchor,
            TMP_FontAsset font, float size, float minSize, float maxSize, FontStyles style, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = minAnchor; rt.anchorMax = maxAnchor;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.raycastTarget = false;
        }

        private void AddActionButton(Transform parent, string label, Vector2 minAnchor, Vector2 maxAnchor, bool interactable, Sprite sprite, float ppuMult, Action onClick, bool isPrimary = true)
        {
            var go = new GameObject("ActionBtn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = minAnchor; rt.anchorMax = maxAnchor;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = sprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.pixelsPerUnitMultiplier = ppuMult;
            img.color = interactable ? Color.white : new Color(0.76f, 0.72f, 0.67f, 0.90f);

            var btn = go.GetComponent<Button>();
            btn.interactable = interactable;
            BentoButtonFeedback.Attach(btn);
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(go.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(12f, 6f); lrt.offsetMax = new Vector2(-12f, -6f);
            var tmp = lblGo.GetComponent<TextMeshProUGUI>();
            if (displayFont != null) tmp.font = displayFont;
            tmp.text = label;
            tmp.fontSize = 20f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 14f;
            tmp.fontSizeMax = 21f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.color = TextDarkBrown;
            tmp.raycastTarget = false;
        }
    }
}
