using System;
using Bento.Runtime.Bootstrap;
using Bento.Runtime.Feedback;
using Bento.Runtime.Rendering;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// Menu Collection Tab with 2 clean sub-tabs:
    /// 1) Bento Boxes (all 6 box crafts — quick equip owned boxes or open Shop for locked ones)
    /// 2) Dishes & Ingredients (5 completed illustrated chapter Bento dishes + 8 culinary ingredients)
    /// </summary>
    public sealed class CollectionView : MonoBehaviour
    {
        private static readonly Color TextDarkBrown = new Color(0.24f, 0.14f, 0.07f, 1f);
        private static readonly Color TextSecondary = new Color(0.45f, 0.30f, 0.18f, 1f);
        private static readonly Color AccentCoral = new Color(0.95f, 0.48f, 0.36f, 1f);
        private static readonly Color BorderWarm = new Color(0.74f, 0.58f, 0.42f, 1f);
        private static readonly Color BorderEquipped = new Color(0.38f, 0.66f, 0.28f, 1f);
        private static readonly Color CardBg = new Color(0.99f, 0.95f, 0.87f, 1f);
        private static readonly Color CardLockedBg = new Color(0.90f, 0.86f, 0.79f, 1f);

        [SerializeField] private RectTransform contentContainer;
        [SerializeField] private Button boxesSubTabButton;
        [SerializeField] private Button dishesSubTabButton;
        [SerializeField] private TMP_Text summaryText;
        [SerializeField] private Sprite cardBgSprite;
        [SerializeField] private Sprite primaryBtnSprite;
        [SerializeField] private Sprite secondaryBtnSprite;
        [SerializeField] private Sprite lockIconSprite;
        [SerializeField] private TMP_FontAsset displayFont;
        [SerializeField] private TMP_FontAsset bodyFont;

        private AppServices _services;
        private Action _onOpenShopRequested;
        private bool _showingDishes;

        public void Configure(
            RectTransform container,
            Button boxesTab,
            Button dishesTab,
            TMP_Text summary,
            Sprite primaryBtn,
            Sprite secondaryBtn,
            Sprite lockIcon,
            TMP_FontAsset dispFont,
            TMP_FontAsset bFont = null)
        {
            contentContainer = container;
            boxesSubTabButton = boxesTab;
            dishesSubTabButton = dishesTab;
            summaryText = summary;
            primaryBtnSprite = primaryBtn;
            secondaryBtnSprite = secondaryBtn;
            lockIconSprite = lockIcon;
            displayFont = dispFont;
            bodyFont = bFont != null ? bFont : dispFont;
            WireTabs();
        }

        private void Awake() => WireTabs();

        private void WireTabs()
        {
            if (boxesSubTabButton != null)
            {
                boxesSubTabButton.onClick.RemoveAllListeners();
                boxesSubTabButton.onClick.AddListener(() => { _showingDishes = false; Refresh(); });
                BentoButtonFeedback.Attach(boxesSubTabButton);
            }
            if (dishesSubTabButton != null)
            {
                dishesSubTabButton.onClick.RemoveAllListeners();
                dishesSubTabButton.onClick.AddListener(() => { _showingDishes = true; Refresh(); });
                BentoButtonFeedback.Attach(dishesSubTabButton);
            }
        }

        public void Bind(AppServices services, Action onOpenShopRequested)
        {
            _services = services;
            _onOpenShopRequested = onOpenShopRequested;
            Refresh();
        }

        public void Refresh()
        {
            if (_services == null || contentContainer == null) return;

            UpdateSubTabStyles();

            for (int i = contentContainer.childCount - 1; i >= 0; i--)
                Destroy(contentContainer.GetChild(i).gameObject);

            if (_showingDishes)
                BuildDishesAndIngredients();
            else
                BuildBentoBoxes();

            LayoutRebuilder.ForceRebuildLayoutImmediate(contentContainer);
        }

        private void UpdateSubTabStyles()
        {
            StyleSubTab(boxesSubTabButton, !_showingDishes);
            StyleSubTab(dishesSubTabButton, _showingDishes);
        }

        private void StyleSubTab(Button btn, bool active)
        {
            if (btn == null) return;
            var img = btn.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
            {
                img.sprite = active ? primaryBtnSprite : secondaryBtnSprite;
                img.type = UnityEngine.UI.Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2.2f;
                img.color = Color.white;
            }
        }

        private void BuildBentoBoxes()
        {
            var themes = _services.ChapterThemes != null ? _services.ChapterThemes.Themes : null;
            if (themes == null) return;

            int ownedCount = 0;
            for (int i = 0; i < themes.Count; i++)
                if (_services.Economy.IsThemeOwned(themes[i].ThemeId)) ownedCount++;

            if (summaryText != null)
                summaryText.text = $"Bento Box Collection  •  {ownedCount}/{themes.Count} Unlocked";

            for (int i = 0; i < themes.Count; i++)
            {
                var theme = themes[i];
                bool owned = _services.Economy.IsThemeOwned(theme.ThemeId);
                bool equipped = string.Equals(_services.Economy.EquippedThemeId, theme.ThemeId, StringComparison.OrdinalIgnoreCase);

                var face = CreateRowCard(154f, equipped ? BorderEquipped : BorderWarm, owned ? CardBg : CardLockedBg);

                // Left box preview
                var thumbGo = new GameObject("Preview", typeof(RectTransform), typeof(Image));
                thumbGo.transform.SetParent(face.transform, false);
                var trt = thumbGo.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.02f, 0.10f);
                trt.anchorMax = new Vector2(0.24f, 0.90f);
                trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
                var tImg = thumbGo.GetComponent<Image>();
                tImg.sprite = theme.ShopPreviewSprite != null ? theme.ShopPreviewSprite : theme.BoxLidSprite;
                tImg.preserveAspect = true;
                tImg.color = owned ? Color.white : new Color(0.55f, 0.50f, 0.45f, 0.85f);
                tImg.raycastTarget = false;

                if (!owned && lockIconSprite != null)
                {
                    var lck = new GameObject("Lock", typeof(RectTransform), typeof(Image));
                    lck.transform.SetParent(thumbGo.transform, false);
                    var lrt = lck.GetComponent<RectTransform>();
                    lrt.anchorMin = new Vector2(0.55f, 0.04f);
                    lrt.anchorMax = new Vector2(0.98f, 0.50f);
                    lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
                    var li = lck.GetComponent<Image>();
                    li.sprite = lockIconSprite;
                    li.preserveAspect = true;
                    li.raycastTarget = false;
                }

                string name = BentoLoc.ThemeName(theme.ThemeId, theme.DisplayName);
                string sub = BentoLoc.ThemeSubtitle(theme.ThemeId, theme.MaterialSubtitle);
                AddLabel(face.transform, "Title", name, new Vector2(0.26f, 0.54f), new Vector2(0.66f, 0.92f), displayFont, 24f, FontStyles.Bold, TextDarkBrown, TextAlignmentOptions.MidlineLeft);
                AddLabel(face.transform, "Sub", sub, new Vector2(0.26f, 0.10f), new Vector2(0.66f, 0.54f), bodyFont, 17f, FontStyles.Normal, TextSecondary, TextAlignmentOptions.TopLeft);

                string btnText = owned ? (equipped ? "Equipped" : "Equip") : $"Shop ({theme.CoinPrice})";
                bool canClick = !owned || !equipped;
                string capturedId = theme.ThemeId;
                bool isPrimaryBtn = owned && !equipped;
                AddButton(face.transform, btnText, new Vector2(0.68f, 0.22f), new Vector2(0.97f, 0.78f),
                    canClick, isPrimaryBtn ? primaryBtnSprite : secondaryBtnSprite, isPrimaryBtn, () =>
                    {
                        if (owned)
                        {
                            _services.Economy.EquipTheme(capturedId);
                            Refresh();
                        }
                        else
                        {
                            _onOpenShopRequested?.Invoke();
                        }
                    });
            }
        }

        private void BuildDishesAndIngredients()
        {
            string[] chapterIds = { "ch0_tutorial", "ch1_hinoki", "ch2_sakura", "ch3_bamboo", "ch4_lacquer" };
            int unlockedDishes = 0;
            for (int i = 0; i < chapterIds.Length; i++)
                if (_services.Progression.IsChapterCompleted(chapterIds[i])) unlockedDishes++;

            if (summaryText != null)
                summaryText.text = $"Signature Dishes {unlockedDishes}/{chapterIds.Length}  •  8 Ingredients";

            AddSectionHeader("SIGNATURE BENTO DISHES");

            for (int i = 0; i < chapterIds.Length; i++)
            {
                string chId = chapterIds[i];
                bool unlocked = _services.Progression.IsChapterCompleted(chId);
                Sprite dishSp = _services.ChapterThemes != null ? _services.ChapterThemes.GetCompletedDishSprite(chId) : null;

                var face = CreateRowCard(148f, unlocked ? BorderEquipped : BorderWarm, unlocked ? CardBg : CardLockedBg);

                var thumbGo = new GameObject("DishPreview", typeof(RectTransform), typeof(Image));
                thumbGo.transform.SetParent(face.transform, false);
                var trt = thumbGo.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.02f, 0.08f);
                trt.anchorMax = new Vector2(0.26f, 0.92f);
                trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
                var tImg = thumbGo.GetComponent<Image>();
                tImg.sprite = dishSp;
                tImg.preserveAspect = true;
                tImg.color = unlocked ? Color.white : new Color(0.22f, 0.18f, 0.15f, 0.75f);
                tImg.raycastTarget = false;

                if (!unlocked && lockIconSprite != null)
                {
                    var lck = new GameObject("Lock", typeof(RectTransform), typeof(Image));
                    lck.transform.SetParent(thumbGo.transform, false);
                    var lrt = lck.GetComponent<RectTransform>();
                    lrt.anchorMin = new Vector2(0.28f, 0.24f);
                    lrt.anchorMax = new Vector2(0.72f, 0.76f);
                    lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
                    var li = lck.GetComponent<Image>();
                    li.sprite = lockIconSprite;
                    li.preserveAspect = true;
                    li.raycastTarget = false;
                }

                string title = unlocked ? BentoLoc.DishName(chId) : $"{BentoLoc.ChapterName(chId)} Secret Dish";
                string status = unlocked
                    ? $"Mastered {BentoLoc.ChapterName(chId)} Chapter"
                    : $"Complete all {BentoLoc.ChapterName(chId)} levels to unlock";

                AddLabel(face.transform, "Title", title, new Vector2(0.28f, 0.54f), new Vector2(0.96f, 0.92f), displayFont, 24f, FontStyles.Bold, TextDarkBrown, TextAlignmentOptions.MidlineLeft);
                AddLabel(face.transform, "Sub", status, new Vector2(0.28f, 0.12f), new Vector2(0.96f, 0.52f), bodyFont, 18f, FontStyles.Normal, unlocked ? BorderEquipped : TextSecondary, TextAlignmentOptions.TopLeft);
            }

            // 8 Culinary Ingredients showcase (2 rows of 4!)
            if (_services.FoodSkins != null && _services.FoodSkins.Entries.Count > 0)
            {
                AddSectionHeader("BENTO INGREDIENTS (8)");
                var entries = _services.FoodSkins.Entries;
                for (int row = 0; row < entries.Count; row += 4)
                {
                    var rowGo = new GameObject($"IngRow_{row}", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                    rowGo.transform.SetParent(contentContainer, false);
                    var rle = rowGo.GetComponent<LayoutElement>();
                    rle.preferredHeight = 148f;
                    rle.minHeight = 148f;
                    var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
                    hlg.spacing = 12f;
                    hlg.childControlWidth = true;
                    hlg.childControlHeight = true;
                    hlg.childForceExpandWidth = true;
                    hlg.childForceExpandHeight = true;

                    for (int k = 0; k < 4 && row + k < entries.Count; k++)
                    {
                        var entry = entries[row + k];
                        var cell = new GameObject($"Ing_{entry.SkinId}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                        cell.transform.SetParent(rowGo.transform, false);
                        cell.GetComponent<UnityEngine.UI.Image>().color = BorderWarm;

                        var cf = new GameObject("Face", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                        cf.transform.SetParent(cell.transform, false);
                        var cfrt = cf.GetComponent<RectTransform>();
                        cfrt.anchorMin = Vector2.zero; cfrt.anchorMax = Vector2.one;
                        cfrt.offsetMin = new Vector2(3f, 3f); cfrt.offsetMax = new Vector2(-3f, -3f);
                        cf.GetComponent<UnityEngine.UI.Image>().color = CardBg;

                        var rawGo = new GameObject("Tex", typeof(RectTransform), typeof(RawImage));
                        rawGo.transform.SetParent(cf.transform, false);
                        var rrt = rawGo.GetComponent<RectTransform>();
                        rrt.anchorMin = new Vector2(0.18f, 0.34f);
                        rrt.anchorMax = new Vector2(0.82f, 0.90f);
                        rrt.offsetMin = Vector2.zero; rrt.offsetMax = Vector2.zero;
                        var raw = rawGo.GetComponent<RawImage>();
                        raw.texture = entry.PreviewTexture;
                        raw.color = entry.PreviewTexture != null ? Color.white : entry.FallbackTint;
                        raw.raycastTarget = false;

                        string ingName = string.IsNullOrEmpty(entry.DisplayName) ? entry.SkinId.ToString() : entry.DisplayName;
                        AddLabel(cf.transform, "Name", ingName, new Vector2(0.06f, 0.04f), new Vector2(0.94f, 0.32f), displayFont, 17f, FontStyles.Bold, TextDarkBrown, TextAlignmentOptions.Center);
                    }
                }
            }
        }

        private void AddSectionHeader(string text)
        {
            var go = new GameObject("Header", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(contentContainer, false);
            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = 44f;
            le.minHeight = 44f;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (displayFont != null) tmp.font = displayFont;
            tmp.text = text;
            tmp.fontSize = 21f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(0.58f, 0.27f, 0.10f, 1f);
            tmp.alignment = TextAlignmentOptions.BottomLeft;
            tmp.raycastTarget = false;
        }

        private GameObject CreateRowCard(float height, Color borderColor, Color fillColor)
        {
            var outer = new GameObject("ColCard", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(LayoutElement));
            outer.transform.SetParent(contentContainer, false);
            var le = outer.GetComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            outer.GetComponent<UnityEngine.UI.Image>().color = borderColor;

            var inner = new GameObject("Face", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            inner.transform.SetParent(outer.transform, false);
            var irt = inner.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(4f, 4f); irt.offsetMax = new Vector2(-4f, -4f);
            inner.GetComponent<UnityEngine.UI.Image>().color = fillColor;
            return inner;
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
            tmp.fontSizeMin = 13f;
            tmp.fontSizeMax = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.raycastTarget = false;
        }

        private void AddButton(Transform parent, string label, Vector2 minA, Vector2 maxA, bool interactable, Sprite sprite, bool isPrimary, Action onClick)
        {
            var go = new GameObject("Btn", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = minA; rt.anchorMax = maxA;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.type = sprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 2.0f;
            img.color = interactable ? Color.white : new Color(0.80f, 0.76f, 0.70f, 0.92f);

            var btn = go.GetComponent<Button>();
            btn.interactable = interactable;
            BentoButtonFeedback.Attach(btn);
            btn.onClick.AddListener(() => onClick?.Invoke());

            AddLabel(go.transform, "Lbl", label, Vector2.zero, Vector2.one, displayFont, 20f, FontStyles.Bold, TextDarkBrown, TextAlignmentOptions.Center);
        }
    }
}
