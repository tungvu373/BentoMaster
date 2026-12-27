using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bento.Runtime.Rendering
{
    [Serializable]
    public sealed class BoxThemeEntry
    {
        public string ThemeId;
        public string DisplayName;
        public string MaterialSubtitle;
        public string ChapterId;

        [Header("7-Layer Complete Visual Pack")]
        public Sprite FrameSprite9Slice;
        public Sprite InteriorCellSprite;
        public Sprite BlockedCellSprite;
        public Sprite TrayPanelSprite;
        public Sprite GameplayBgSprite;
        public Sprite BoxLidSprite;
        public Sprite ShopPreviewSprite;
        public Sprite CompletedDishSprite;

        [Header("Badges & Palette")]
        public Sprite ChapterBadgeSprite;
        public Color InteriorTint = Color.white;
        public Color GridLineTint = new Color(0.68f, 0.54f, 0.39f, 0.35f);
        public Color AccentColor = new Color(0.76f, 0.45f, 0.24f, 1f);
        public Color CardBackdropTint = new Color(0.98f, 0.94f, 0.86f, 1f);

        [Header("Shop")]
        public int CoinPrice;
        public bool DefaultUnlocked;
    }

    [CreateAssetMenu(fileName = "ChapterThemeConfig", menuName = "Bento/Configs/Chapter Theme Config")]
    public sealed class ChapterThemeConfig : ScriptableObject
    {
        public Sprite BoxLidSprite;
        public Sprite WinRibbonSprite;
        public Sprite TutorialDishSprite;
        public List<BoxThemeEntry> Themes = new List<BoxThemeEntry>();

        public BoxThemeEntry GetTheme(string themeId)
        {
            if (!string.IsNullOrEmpty(themeId))
            {
                for (int i = 0; i < Themes.Count; i++)
                {
                    if (string.Equals(Themes[i].ThemeId, themeId, StringComparison.OrdinalIgnoreCase))
                        return Themes[i];
                }
            }
            return Themes.Count > 0 ? Themes[0] : null;
        }

        public BoxThemeEntry GetThemeByChapter(string chapterId)
        {
            if (!string.IsNullOrEmpty(chapterId))
            {
                for (int i = 0; i < Themes.Count; i++)
                {
                    if (string.Equals(Themes[i].ChapterId, chapterId, StringComparison.OrdinalIgnoreCase))
                        return Themes[i];
                }
            }
            return Themes.Count > 0 ? Themes[0] : null;
        }

        public Sprite GetCompletedDishSprite(string chapterId)
        {
            if (string.Equals(chapterId, "ch0_tutorial", StringComparison.OrdinalIgnoreCase) && TutorialDishSprite != null)
                return TutorialDishSprite;
            var t = GetThemeByChapter(chapterId);
            if (t != null && t.CompletedDishSprite != null) return t.CompletedDishSprite;
            return TutorialDishSprite;
        }
    }
}
