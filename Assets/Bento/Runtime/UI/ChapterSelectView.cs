using System;
using Bento.Runtime.Monetization;
using Bento.Runtime.Progression;
using Bento.Runtime.Rendering;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Renders Chapter selector tabs, live Bento Box showcase (switches Bento box visuals immediately
    /// when tapping each chapter tab!), and square Level nodes with 1-3 earned stars centered inside each box.
    /// Completed levels remain clickable so players can replay to chase 3 stars.
    /// </summary>
    public sealed class ChapterSelectView : MonoBehaviour
    {
        private static readonly Color TextDarkBrown = new Color(0.24f, 0.14f, 0.07f, 1f);
        private static readonly Color TextSecondary = new Color(0.45f, 0.30f, 0.18f, 1f);
        private static readonly Color TabSelectedBg = new Color(0.96f, 0.78f, 0.42f, 1f);
        private static readonly Color TabIdleBg = new Color(0.97f, 0.92f, 0.82f, 1f);
        private static readonly Color TabBorderIdle = new Color(0.68f, 0.52f, 0.36f, 1f);

        [SerializeField] private RectTransform chapterTabsContainer;
        [SerializeField] private RectTransform levelGridContainer;
        [SerializeField] private TMP_Text chapterHeaderText;
        [SerializeField] private Image chapterBoxPreviewImage;
        [SerializeField] private Image chapterShowcaseBorderImage;
        [SerializeField] private TMP_Text chapterSubtitleText;
        [SerializeField] private Sprite nodeCompletedSprite;
        [SerializeField] private Sprite nodeUnlockedSprite;
        [SerializeField] private Sprite nodeLockedSprite;
        [SerializeField] private Sprite starFilledSprite;
        [SerializeField] private Sprite starEmptySprite;
        [SerializeField] private Sprite tabButtonSprite;
        [SerializeField] private Sprite tabActiveSprite;
        [SerializeField] private Sprite tabIdleSprite;
        [SerializeField] private Sprite comingSoonLockSprite;
        [SerializeField] private ChapterThemeConfig themeConfig;
        [SerializeField] private TMP_FontAsset uiFont;
        [SerializeField] private TMP_FontAsset bodyFont;

        private LevelCatalog _catalog;
        private ProgressionService _progression;
        private EconomyService _economy;
        private string _selectedChapterId;
        private Action<string> _onLevelSelected;

        public string SelectedChapterId => _selectedChapterId;

        public void Configure(
            RectTransform tabsContainer,
            RectTransform gridContainer,
            TMP_Text header,
            Sprite completedSp,
            Sprite unlockedSp,
            Sprite lockedSp,
            Sprite tabSp,
            ChapterThemeConfig themes,
            TMP_FontAsset font = null,
            TMP_FontAsset bodyFnt = null,
            Sprite starFilled = null,
            Sprite starEmpty = null,
            Image boxPreviewImg = null,
            Image showcaseBorderImg = null,
            TMP_Text subtitleTxt = null)
        {
            chapterTabsContainer = tabsContainer;
            levelGridContainer = gridContainer;
            chapterHeaderText = header;
            nodeCompletedSprite = completedSp;
            nodeUnlockedSprite = unlockedSp;
            nodeLockedSprite = lockedSp;
            tabButtonSprite = tabSp;
            themeConfig = themes;
            uiFont = font;
            bodyFont = bodyFnt != null ? bodyFnt : font;
            if (starFilled != null) starFilledSprite = starFilled;
            if (starEmpty != null) starEmptySprite = starEmpty;
            if (boxPreviewImg != null) chapterBoxPreviewImage = boxPreviewImg;
            if (showcaseBorderImg != null) chapterShowcaseBorderImage = showcaseBorderImg;
            if (subtitleTxt != null) chapterSubtitleText = subtitleTxt;
        }

        public void Bind(LevelCatalog catalog, ProgressionService progression, Action<string> onLevelSelected, EconomyService economy = null)
        {
            _catalog = catalog;
            _progression = progression;
            _economy = economy;
            _onLevelSelected = onLevelSelected;

            if (_catalog == null || _catalog.Config == null || _catalog.Config.Chapters.Count == 0) return;

            if (string.IsNullOrEmpty(_selectedChapterId))
            {
                string lastLevelId = _progression?.SaveData?.LastPlayedLevelId;
                if (!string.IsNullOrEmpty(lastLevelId) && _catalog.TryGetLevel(lastLevelId, out var lastInfo))
                    _selectedChapterId = lastInfo.ChapterId;
                else
                    _selectedChapterId = _catalog.Config.Chapters[0].ChapterId;
            }

            RebuildChapterTabs();
            UpdateChapterBentoShowcase(_selectedChapterId, animate: false);
            RebuildLevelGrid(_selectedChapterId);
        }

        public void SelectChapter(string chapterId, bool animate = true)
        {
            if (string.IsNullOrEmpty(chapterId)) return;
            _selectedChapterId = chapterId;
            RebuildChapterTabs();
            UpdateChapterBentoShowcase(_selectedChapterId, animate);
            RebuildLevelGrid(_selectedChapterId);
        }

        public void Refresh()
        {
            if (_catalog == null) return;
            RebuildChapterTabs();
            UpdateChapterBentoShowcase(_selectedChapterId, animate: false);
            RebuildLevelGrid(_selectedChapterId);
        }

        private void UpdateChapterBentoShowcase(string chapterId, bool animate)
        {
            if (_catalog == null || _catalog.Config == null) return;
            ChapterCatalogEntry chapter = null;
            for (int i = 0; i < _catalog.Config.Chapters.Count; i++)
            {
                if (string.Equals(_catalog.Config.Chapters[i].ChapterId, chapterId, StringComparison.OrdinalIgnoreCase))
                {
                    chapter = _catalog.Config.Chapters[i];
                    break;
                }
            }
            if (chapter == null) return;

            var chapterTheme = themeConfig != null ? themeConfig.GetTheme(chapter.ThemeId) : null;

            // Update the live showcased Bento Box artwork to match the selected chapter!
            if (chapterBoxPreviewImage != null && chapterTheme != null)
            {
                Sprite boxSp = chapterTheme.ShopPreviewSprite != null
                    ? chapterTheme.ShopPreviewSprite
                    : (chapterTheme.BoxLidSprite != null ? chapterTheme.BoxLidSprite : chapterTheme.FrameSprite9Slice);

                chapterBoxPreviewImage.sprite = boxSp;
                chapterBoxPreviewImage.preserveAspect = true;
                chapterBoxPreviewImage.gameObject.SetActive(boxSp != null);

                if (animate && boxSp != null)
                {
                    Tween.StopAll(chapterBoxPreviewImage.transform);
                    Tween.StopAll(chapterBoxPreviewImage);
                    chapterBoxPreviewImage.transform.localScale = Vector3.one * 0.84f;
                    Tween.Scale(chapterBoxPreviewImage.transform, Vector3.one, 0.22f, Ease.OutBack, useUnscaledTime: true);
                    var c = chapterBoxPreviewImage.color;
                    chapterBoxPreviewImage.color = new Color(c.r, c.g, c.b, 0.35f);
                    Tween.Alpha(chapterBoxPreviewImage, 1f, 0.18f, Ease.OutQuad, useUnscaledTime: true);
                }
            }

            if (chapterShowcaseBorderImage != null && chapterTheme != null)
            {
                chapterShowcaseBorderImage.color = chapterTheme.AccentColor;
            }

            if (chapterSubtitleText != null)
            {
                string boxName = chapterTheme != null
                    ? BentoLoc.ThemeName(chapterTheme.ThemeId, chapterTheme.DisplayName)
                    : BentoLoc.ChapterName(chapter.ChapterId, chapter.DisplayName);
                string chSub = BentoLoc.ChapterSubtitle(chapter.ChapterId, chapter.Subtitle);
                string shopNote = "";
                if (_economy != null && !_economy.IsAutoChapterTheme)
                {
                    string activeId = _economy.GetEffectiveActiveThemeId(chapter.ThemeId);
                    var activeTheme = themeConfig != null ? themeConfig.GetTheme(activeId) : null;
                    if (activeTheme != null)
                    {
                        string activeName = BentoLoc.ThemeName(activeTheme.ThemeId, activeTheme.DisplayName);
                        shopNote = BentoLoc.T(
                            $"\n<color=#8C4614>Active Box: {activeName}</color>",
                            $"\n<color=#8C4614>Đang dùng: {activeName}</color>");
                    }
                }
                chapterSubtitleText.text = $"{boxName} — {chSub}{shopNote}";
            }
        }

        private void RebuildChapterTabs()
        {
            if (chapterTabsContainer == null) return;
            ClearChildren(chapterTabsContainer);

            var chapters = _catalog.Config.Chapters;
            for (int i = 0; i < chapters.Count; i++)
            {
                var ch = chapters[i];
                bool isSelected = string.Equals(ch.ChapterId, _selectedChapterId, StringComparison.OrdinalIgnoreCase);
                bool isSoon = ch.IsComingSoon;
                var theme = themeConfig != null ? themeConfig.GetTheme(ch.ThemeId) : null;

                var tabGo = new GameObject($"Tab_{ch.ChapterId}", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button), typeof(LayoutElement));
                tabGo.transform.SetParent(chapterTabsContainer, false);

                var le = tabGo.GetComponent<LayoutElement>();
                le.flexibleWidth = 1f;
                le.minWidth = 108f;
                le.preferredWidth = 118f;
                le.preferredHeight = 122f;

                var bgImg = tabGo.GetComponent<UnityEngine.UI.Image>();
                Sprite chosenTabSp = isSelected ? tabActiveSprite : tabIdleSprite;
                if (chosenTabSp != null)
                {
                    bgImg.sprite = chosenTabSp;
                    bgImg.type = UnityEngine.UI.Image.Type.Sliced;
                    bgImg.pixelsPerUnitMultiplier = 2.0f;
                    bgImg.color = isSoon ? new Color(0.88f, 0.85f, 0.80f, 1f) : Color.white;
                }
                else
                {
                    bgImg.color = isSelected ? TabSelectedBg : (isSoon ? new Color(0.90f, 0.86f, 0.80f, 1f) : TabIdleBg);
                }

                var faceGo = tabGo;

                if (theme != null && theme.ChapterBadgeSprite != null)
                {
                    var iconGo = new GameObject("Badge", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                    iconGo.transform.SetParent(faceGo.transform, false);
                    var irt = iconGo.GetComponent<RectTransform>();
                    irt.anchorMin = new Vector2(0.12f, 0.34f);
                    irt.anchorMax = new Vector2(0.88f, 0.90f);
                    irt.offsetMin = Vector2.zero;
                    irt.offsetMax = Vector2.zero;
                    var iimg = iconGo.GetComponent<UnityEngine.UI.Image>();
                    iimg.sprite = theme.ChapterBadgeSprite;
                    iimg.preserveAspect = true;
                    iimg.color = isSoon ? new Color(0.75f, 0.72f, 0.68f, 0.90f) : Color.white;
                    iimg.raycastTarget = false;
                }

                if (isSoon && comingSoonLockSprite != null)
                {
                    var lockGo = new GameObject("LockOverlay", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                    lockGo.transform.SetParent(faceGo.transform, false);
                    var lckRt = lockGo.GetComponent<RectTransform>();
                    lckRt.anchorMin = new Vector2(0.56f, 0.50f);
                    lckRt.anchorMax = new Vector2(0.90f, 0.90f);
                    lckRt.offsetMin = Vector2.zero; lckRt.offsetMax = Vector2.zero;
                    var lckImg = lockGo.GetComponent<UnityEngine.UI.Image>();
                    lckImg.sprite = comingSoonLockSprite;
                    lckImg.preserveAspect = true;
                    lckImg.raycastTarget = false;
                }

                var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                lblGo.transform.SetParent(faceGo.transform, false);
                var lrt = lblGo.GetComponent<RectTransform>();
                lrt.anchorMin = new Vector2(0.06f, 0.08f);
                lrt.anchorMax = new Vector2(0.94f, 0.34f);
                lrt.offsetMin = Vector2.zero;
                lrt.offsetMax = Vector2.zero;
                var tmp = lblGo.GetComponent<TextMeshProUGUI>();
                if (uiFont != null) tmp.font = uiFont;
                tmp.text = BentoLoc.ChapterName(ch.ChapterId, ch.DisplayName);
                tmp.fontSize = 18f;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 12f;
                tmp.fontSizeMax = 19f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.overflowMode = TextOverflowModes.Truncate;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.color = TextDarkBrown;
                tmp.raycastTarget = false;

                string cid = ch.ChapterId;
                var btn = tabGo.GetComponent<UnityEngine.UI.Button>();
                BentoButtonFeedback.Attach(btn);
                btn.onClick.AddListener(() => SelectChapter(cid, animate: true));
            }
        }

        private void RebuildLevelGrid(string chapterId)
        {
            if (levelGridContainer == null) return;
            ClearChildren(levelGridContainer);

            ChapterCatalogEntry chEntry = null;
            for (int i = 0; i < _catalog.Config.Chapters.Count; i++)
            {
                if (string.Equals(_catalog.Config.Chapters[i].ChapterId, chapterId, StringComparison.OrdinalIgnoreCase))
                {
                    chEntry = _catalog.Config.Chapters[i];
                    break;
                }
            }

            // Locked Coming Soon chapter preview card (outside the 35 playable levels)
            var gridLayout = levelGridContainer.GetComponent<GridLayoutGroup>();
            var gridCsf = levelGridContainer.GetComponent<ContentSizeFitter>();
            if (chEntry != null && chEntry.IsComingSoon)
            {
                if (chapterHeaderText != null)
                    chapterHeaderText.text = $"{BentoLoc.ChapterName(chapterId, chEntry.DisplayName)}  •  COMING SOON";
                if (gridLayout != null) gridLayout.enabled = false;
                if (gridCsf != null) gridCsf.enabled = false;
                levelGridContainer.sizeDelta = new Vector2(levelGridContainer.sizeDelta.x, 620f);
                BuildComingSoonCard(chEntry);
                return;
            }
            if (gridLayout != null) gridLayout.enabled = true;
            if (gridCsf != null) gridCsf.enabled = true;

            var levels = _catalog.GetLevelsInChapter(chapterId);
            int doneCount = 0;
            for (int i = 0; i < levels.Count; i++)
                if (_progression.IsLevelCompleted(levels[i].LevelId)) doneCount++;

            int chapterStars = _progression.GetChapterStars(chapterId, out int maxChapterStars);

            if (chapterHeaderText != null)
            {
                string chName = levels.Count > 0 ? BentoLoc.ChapterName(chapterId, levels[0].ChapterName) : BentoLoc.ChapterName(chapterId, chapterId);
                chapterHeaderText.text = $"{chName}  ({doneCount}/{levels.Count})  •  {chapterStars}/{maxChapterStars} Stars";
            }

            for (int i = 0; i < levels.Count; i++)
            {
                var info = levels[i];
                bool completed = _progression.IsLevelCompleted(info.LevelId);
                bool unlocked = _progression.IsLevelUnlocked(info.LevelId);
                int stars = _progression.GetLevelStars(info.LevelId);

                var nodeGo = new GameObject($"LevelNode_{info.LevelId}", typeof(RectTransform), typeof(Image), typeof(Button));
                nodeGo.transform.SetParent(levelGridContainer, false);

                var img = nodeGo.GetComponent<Image>();
                img.sprite = completed ? nodeCompletedSprite : (unlocked ? nodeUnlockedSprite : nodeLockedSprite);
                img.preserveAspect = true;
                img.color = unlocked ? Color.white : new Color(0.84f, 0.80f, 0.74f, 0.95f);

                var btn = nodeGo.GetComponent<Button>();
                btn.interactable = unlocked; // Completed & unlocked levels are always replayable!
                BentoButtonFeedback.Attach(btn);

                // Top-center global level label ("Level 1" .. "Level 35")
                var titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
                titleGo.transform.SetParent(nodeGo.transform, false);
                var trt = titleGo.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.10f, 0.56f);
                trt.anchorMax = new Vector2(0.90f, 0.84f);
                trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;

                var tTmp = titleGo.GetComponent<TextMeshProUGUI>();
                if (uiFont != null) tTmp.font = uiFont;
                tTmp.text = unlocked
                    ? BentoLoc.GlobalLevelLabel(info.GlobalIndex)
                    : "Locked";
                tTmp.fontSize = 24f;
                tTmp.enableAutoSizing = true;
                tTmp.fontSizeMin = 15f;
                tTmp.fontSizeMax = 25f;
                tTmp.fontStyle = FontStyles.Bold;
                tTmp.alignment = TextAlignmentOptions.Center;
                tTmp.textWrappingMode = TextWrappingModes.NoWrap;
                tTmp.color = completed
                    ? new Color(0.20f, 0.36f, 0.14f, 1f)
                    : (unlocked ? TextDarkBrown : new Color(0.36f, 0.30f, 0.25f, 1f));
                tTmp.raycastTarget = false;

                // Middle grid size badge ("4×4")
                var dimGo = new GameObject("GridSize", typeof(RectTransform), typeof(TextMeshProUGUI));
                dimGo.transform.SetParent(nodeGo.transform, false);
                var drt = dimGo.GetComponent<RectTransform>();
                drt.anchorMin = new Vector2(0.16f, 0.40f);
                drt.anchorMax = new Vector2(0.84f, 0.58f);
                drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;

                var dTmp = dimGo.GetComponent<TextMeshProUGUI>();
                if (bodyFont != null) dTmp.font = bodyFont;
                else if (uiFont != null) dTmp.font = uiFont;
                dTmp.text = $"{info.LevelData.Width}×{info.LevelData.Height}";
                dTmp.fontSize = 17f;
                dTmp.enableAutoSizing = true;
                dTmp.fontSizeMin = 12f;
                dTmp.fontSizeMax = 18f;
                dTmp.fontStyle = FontStyles.Bold;
                dTmp.alignment = TextAlignmentOptions.Center;
                dTmp.color = TextSecondary;
                dTmp.raycastTarget = false;

                // Center-bottom 3-Star row strictly inside the wooden level box!
                if (unlocked)
                {
                    BuildCenterStarRow(nodeGo.transform, completed ? stars : 0);
                }

                string lvlId = info.LevelId;
                btn.onClick.AddListener(() => _onLevelSelected?.Invoke(lvlId));
            }
        }

        private void BuildCenterStarRow(Transform nodeParent, int earnedStars)
        {
            var rowGo = new GameObject("StarsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(nodeParent, false);
            var rrt = rowGo.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0.16f, 0.14f);
            rrt.anchorMax = new Vector2(0.84f, 0.40f);
            rrt.offsetMin = Vector2.zero; rrt.offsetMax = Vector2.zero;

            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            for (int s = 1; s <= 3; s++)
            {
                bool filled = s <= earnedStars;
                var starGo = new GameObject($"Star_{s}", typeof(RectTransform), typeof(Image));
                starGo.transform.SetParent(rowGo.transform, false);
                var simg = starGo.GetComponent<Image>();
                simg.sprite = filled ? starFilledSprite : starEmptySprite;
                simg.preserveAspect = true;
                simg.color = filled ? Color.white : new Color(1f, 1f, 1f, 0.72f);
                simg.raycastTarget = false;
            }
        }

        private void BuildComingSoonCard(ChapterCatalogEntry ch)
        {
            var card = new GameObject("ComingSoonCard", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            card.transform.SetParent(levelGridContainer, false);
            var crt = card.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.06f, 1f);
            crt.anchorMax = new Vector2(0.94f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = new Vector2(0f, -36f);
            crt.sizeDelta = new Vector2(0f, 520f);
            card.GetComponent<UnityEngine.UI.Image>().color = new Color(0.76f, 0.64f, 0.50f, 1f);

            var face = new GameObject("Face", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            face.transform.SetParent(card.transform, false);
            var frt = face.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(5f, 5f); frt.offsetMax = new Vector2(-5f, -5f);
            face.GetComponent<UnityEngine.UI.Image>().color = new Color(0.98f, 0.94f, 0.86f, 1f);

            var lockGo = new GameObject("LockIcon", typeof(RectTransform), typeof(Image));
            lockGo.transform.SetParent(face.transform, false);
            var lrt = lockGo.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0.66f);
            lrt.anchorMax = new Vector2(0.5f, 0.66f);
            lrt.sizeDelta = new Vector2(124f, 124f);
            var lImg = lockGo.GetComponent<Image>();
            lImg.sprite = comingSoonLockSprite;
            lImg.preserveAspect = true;
            lImg.gameObject.SetActive(comingSoonLockSprite != null);

            var titleGo = new GameObject("SoonTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(face.transform, false);
            var trt = titleGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.08f, 0.34f);
            trt.anchorMax = new Vector2(0.92f, 0.50f);
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            var tTmp = titleGo.GetComponent<TextMeshProUGUI>();
            if (uiFont != null) tTmp.font = uiFont;
            tTmp.text = "COMING SOON";
            tTmp.fontSize = 36f;
            tTmp.fontStyle = FontStyles.Bold;
            tTmp.alignment = TextAlignmentOptions.Center;
            tTmp.color = new Color(0.68f, 0.32f, 0.12f, 1f);

            var descGo = new GameObject("SoonDesc", typeof(RectTransform), typeof(TextMeshProUGUI));
            descGo.transform.SetParent(face.transform, false);
            var drt = descGo.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0.10f, 0.12f);
            drt.anchorMax = new Vector2(0.90f, 0.34f);
            drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
            var dTmp = descGo.GetComponent<TextMeshProUGUI>();
            if (bodyFont != null) dTmp.font = bodyFont;
            else if (uiFont != null) dTmp.font = uiFont;
            dTmp.text = $"{BentoLoc.ChapterName(ch.ChapterId, ch.DisplayName)} Chapter is currently locked.\nNew handcrafted Bento puzzles are coming soon!";
            dTmp.fontSize = 21f;
            dTmp.alignment = TextAlignmentOptions.Center;
            dTmp.color = TextSecondary;
        }

        private static void ClearChildren(RectTransform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
        }
    }
}
