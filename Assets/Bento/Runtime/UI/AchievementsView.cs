using System;
using Bento.Runtime.Bootstrap;
using Bento.Runtime.Feedback;
using Bento.Runtime.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Menu Achievements Tab: displays 10 culinary milestones with progress bars, Coin rewards,
    /// and celebratory Coin Fly VFX + PurchaseSuccess chime on Claim.
    /// </summary>
    public sealed class AchievementsView : MonoBehaviour
    {
        private static readonly Color TextDarkBrown = new Color(0.24f, 0.14f, 0.07f, 1f);
        private static readonly Color TextSecondary = new Color(0.45f, 0.30f, 0.18f, 1f);
        private static readonly Color BorderWarm = new Color(0.74f, 0.58f, 0.42f, 1f);
        private static readonly Color BorderReady = new Color(0.90f, 0.50f, 0.14f, 1f);
        private static readonly Color BorderClaimed = new Color(0.42f, 0.68f, 0.30f, 1f);
        private static readonly Color CardBg = new Color(0.99f, 0.95f, 0.87f, 1f);
        private static readonly Color CardReadyBg = new Color(1f, 0.94f, 0.74f, 1f);
        private static readonly Color CardClaimedBg = new Color(0.90f, 0.95f, 0.86f, 1f);
        private static readonly Color TrackBg = new Color(0.84f, 0.76f, 0.65f, 1f);
        private static readonly Color FillColor = new Color(0.91f, 0.56f, 0.18f, 1f);

        [SerializeField] private RectTransform contentContainer;
        [SerializeField] private TMP_Text summaryText;
        [SerializeField] private Sprite trophyIconSprite;
        [SerializeField] private Sprite coinIconSprite;
        [SerializeField] private Sprite cardBgSprite;
        [SerializeField] private Sprite primaryBtnSprite;
        [SerializeField] private Sprite secondaryBtnSprite;
        [SerializeField] private TMP_FontAsset displayFont;
        [SerializeField] private TMP_FontAsset bodyFont;

        private AppServices _services;
        private CoinFlyVfxOverlay _coinFlyVfx;
        private RectTransform _coinTargetAnchor;

        public void Configure(
            RectTransform container,
            TMP_Text summary,
            Sprite trophyIcon,
            Sprite coinIcon,
            Sprite primaryBtn,
            Sprite secondaryBtn,
            TMP_FontAsset dispFont,
            TMP_FontAsset bFont = null)
        {
            contentContainer = container;
            summaryText = summary;
            trophyIconSprite = trophyIcon;
            coinIconSprite = coinIcon;
            primaryBtnSprite = primaryBtn;
            secondaryBtnSprite = secondaryBtn;
            displayFont = dispFont;
            bodyFont = bFont != null ? bFont : dispFont;
        }

        public void Bind(AppServices services, CoinFlyVfxOverlay coinFlyVfx, RectTransform coinTargetAnchor)
        {
            _services = services;
            _coinFlyVfx = coinFlyVfx;
            _coinTargetAnchor = coinTargetAnchor;
            Refresh();
        }

        public void Refresh()
        {
            if (_services == null || _services.Achievements == null || contentContainer == null) return;

            for (int i = contentContainer.childCount - 1; i >= 0; i--)
                Destroy(contentContainer.GetChild(i).gameObject);

            var all = _services.Achievements.GetAllProgress();
            int claimedCount = 0;
            int readyCount = 0;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].IsClaimed) claimedCount++;
                if (all[i].IsClaimable) readyCount++;
            }

            if (summaryText != null)
            {
                summaryText.text = readyCount > 0
                    ? $"Achievements  •  {claimedCount}/{all.Count} Claimed  •  {readyCount} Ready!"
                    : $"Achievements  •  {claimedCount}/{all.Count} Claimed";
            }

            // Sort Claimable first, then In-Progress, then Claimed!
            all.Sort((a, b) => GetSortRank(a).CompareTo(GetSortRank(b)));

            for (int i = 0; i < all.Count; i++)
                BuildAchievementCard(all[i]);

            LayoutRebuilder.ForceRebuildLayoutImmediate(contentContainer);
        }

        private static int GetSortRank(AchievementProgress p)
        {
            if (p.IsClaimable) return 0;
            if (!p.IsClaimed) return 1;
            return 2;
        }

        private void BuildAchievementCard(AchievementProgress prog)
        {
            var def = prog.Definition;
            Color border = prog.IsClaimable ? BorderReady : (prog.IsClaimed ? BorderClaimed : BorderWarm);
            Color fill = prog.IsClaimable ? CardReadyBg : (prog.IsClaimed ? CardClaimedBg : CardBg);

            var outer = new GameObject($"Ach_{def.Id}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement));
            outer.transform.SetParent(contentContainer, false);
            var le = outer.GetComponent<LayoutElement>();
            le.preferredHeight = 152f;
            le.minHeight = 152f;
            outer.GetComponent<UnityEngine.UI.Image>().color = border;

            var face = new GameObject("Face", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            face.transform.SetParent(outer.transform, false);
            var frt = face.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(4f, 4f); frt.offsetMax = new Vector2(-4f, -4f);
            face.GetComponent<UnityEngine.UI.Image>().color = fill;

            // Large crisp Trophy Icon on left
            var iconGo = new GameObject("Trophy", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            iconGo.transform.SetParent(face.transform, false);
            var irt = iconGo.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.02f, 0.12f);
            irt.anchorMax = new Vector2(0.16f, 0.88f);
            irt.offsetMin = Vector2.zero; irt.offsetMax = Vector2.zero;
            var iImg = iconGo.GetComponent<UnityEngine.UI.Image>();
            iImg.sprite = trophyIconSprite;
            iImg.preserveAspect = true;
            iImg.color = prog.IsCompleted ? Color.white : new Color(0.84f, 0.80f, 0.74f, 0.92f);
            iImg.raycastTarget = false;

            // Title + Description + Crisp numeric progress on right
            AddLabel(face.transform, "Title", def.Title, new Vector2(0.165f, 0.60f), new Vector2(0.64f, 0.92f), displayFont, 23f, FontStyles.Bold, TextDarkBrown, TextAlignmentOptions.MidlineLeft);
            AddLabel(face.transform, "Desc", def.Description, new Vector2(0.165f, 0.34f), new Vector2(0.50f, 0.60f), bodyFont, 17f, FontStyles.Normal, TextSecondary, TextAlignmentOptions.MidlineLeft);
            AddLabel(face.transform, "ProgText", $"{prog.Current}/{def.Target}", new Vector2(0.50f, 0.34f), new Vector2(0.64f, 0.60f), displayFont, 17f, FontStyles.Bold, TextDarkBrown, TextAlignmentOptions.MidlineRight);

            // Progress bar (clean crisp track & vivid orange/green fill)
            float ratio = Mathf.Clamp01(prog.Current / (float)Mathf.Max(1, def.Target));
            var track = new GameObject("BarTrack", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            track.transform.SetParent(face.transform, false);
            var trt = track.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.165f, 0.12f);
            trt.anchorMax = new Vector2(0.64f, 0.28f);
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            var trackImg = track.GetComponent<UnityEngine.UI.Image>();
            trackImg.color = TrackBg;
            trackImg.raycastTarget = false;

            var barFill = new GameObject("Fill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            barFill.transform.SetParent(track.transform, false);
            var bfrt = barFill.GetComponent<RectTransform>();
            bfrt.anchorMin = Vector2.zero;
            bfrt.anchorMax = new Vector2(Mathf.Max(0.03f, ratio), 1f);
            bfrt.offsetMin = new Vector2(2f, 2f); bfrt.offsetMax = new Vector2(-2f, -2f);
            var fillImg = barFill.GetComponent<UnityEngine.UI.Image>();
            fillImg.color = prog.IsClaimed ? BorderClaimed : FillColor;
            fillImg.raycastTarget = false;

            // Right Claim / Progress Button
            var btnGo = new GameObject("ActionBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(face.transform, false);
            var brt = btnGo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.68f, 0.20f);
            brt.anchorMax = new Vector2(0.97f, 0.80f);
            brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;

            var bImg = btnGo.GetComponent<UnityEngine.UI.Image>();
            bImg.sprite = prog.IsClaimable ? primaryBtnSprite : secondaryBtnSprite;
            bImg.type = UnityEngine.UI.Image.Type.Sliced;
            bImg.pixelsPerUnitMultiplier = 2.0f;
            bImg.color = prog.IsClaimable ? Color.white : (prog.IsClaimed ? new Color(0.76f, 0.88f, 0.72f, 0.95f) : new Color(0.84f, 0.80f, 0.74f, 0.88f));

            var btn = btnGo.GetComponent<Button>();
            btn.interactable = prog.IsClaimable;
            BentoButtonFeedback.Attach(btn);

            string btnLabel = prog.IsClaimed
                ? "CLAIMED"
                : (prog.IsClaimable ? $"CLAIM\n+{def.RewardCoins}" : $"+{def.RewardCoins}");
            AddLabel(btnGo.transform, "Lbl", btnLabel, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f), displayFont, 20f, FontStyles.Bold, TextDarkBrown, TextAlignmentOptions.Center);

            string achId = def.Id;
            btn.onClick.AddListener(() =>
            {
                if (_services.Achievements.TryClaim(achId, out int coins))
                {
                    _services.Audio?.Play(BentoSfx.PurchaseSuccess, pitchJitter: 0.02f);
                    _services.Haptics?.PlayMedium();
                    _coinFlyVfx?.PlayBurstFromRect(brt, _coinTargetAnchor, coins, _services.Audio, _services.SaveData.Settings.ReducedMotion);
                    Refresh();
                }
            });
        }

        private static void AddLabel(Transform parent, string name, string text, Vector2 minA, Vector2 maxA, TMP_FontAsset font, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = minA; rt.anchorMax = maxA;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 12f;
            tmp.fontSizeMax = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.raycastTarget = false;
        }
    }
}
