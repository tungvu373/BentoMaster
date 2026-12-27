using System;

namespace Bento.Runtime.UI
{
    /// <summary>
    /// English-only text & label formatter for Bento Master (global Level 1..35 numbering).
    /// Keeps legacy method signatures so existing callers and tests remain clean without extra indirection.
    /// </summary>
    public static class BentoLoc
    {
        public const string English = "en";

        public static string CurrentLanguage => English;
        public static bool IsVietnamese => false;

        public static event Action OnLanguageChanged;

        public static string Normalize(string code) => English;

        public static void SetLanguage(string code)
        {
            // English-only build
        }

        public static string ToggleLanguage()
        {
            OnLanguageChanged?.Invoke();
            return English;
        }

        public static string T(string en, string vi = null) => en;

        public static string GlobalLevelLabel(int globalIndex) => $"Level {Math.Max(1, globalIndex + 1)}";

        public static string ChapterName(string chapterId, string fallback = "")
        {
            switch (chapterId)
            {
                case "ch0_tutorial": return "Tutorial";
                case "ch1_hinoki": return "Hinoki";
                case "ch2_sakura": return "Sakura";
                case "ch3_bamboo": return "Bamboo";
                case "ch4_lacquer": return "Master";
                case "ch5_matcha": return "Matcha";
                case "ch6_kintsugi": return "Kintsugi";
                default: return string.IsNullOrEmpty(fallback) ? chapterId : fallback;
            }
        }

        public static string ChapterSubtitle(string chapterId, string fallback = "")
        {
            switch (chapterId)
            {
                case "ch0_tutorial": return "Learn the art of Bento packing";
                case "ch1_hinoki": return "Warm Japanese Hinoki wood";
                case "ch2_sakura": return "Spring cherry blossom season";
                case "ch3_bamboo": return "Zen bamboo garden";
                case "ch4_lacquer": return "Royal lacquerware craft";
                case "ch5_matcha": return "Kyoto ceramic tea garden";
                case "ch6_kintsugi": return "Midnight gold kintsugi artistry";
                default: return fallback;
            }
        }

        public static string DishName(string chapterId)
        {
            switch (chapterId)
            {
                case "ch0_tutorial": return "Onigiri Starter Bento";
                case "ch1_hinoki": return "Classic Hinoki Sushi Bento";
                case "ch2_sakura": return "Sakura Hanami Blossom Bento";
                case "ch3_bamboo": return "Kyoto Tempura & Matcha Bento";
                case "ch4_lacquer": return "Imperial Unagi Master Bento";
                default: return "Signature Bento";
            }
        }

        public static string LevelTitle(string levelId, string chapterId, int orderInChapter, string fallback = "")
        {
            return $"Level {Math.Max(1, orderInChapter)}";
        }

        public static string TutorialHint(string levelId, string fallback = "")
        {
            return string.IsNullOrEmpty(fallback) ? "" : fallback;
        }

        public static string ThemeName(string themeId, string fallback = "")
        {
            switch (themeId)
            {
                case "ch1_hinoki": return "Classic Hinoki Wood";
                case "ch2_sakura": return "Sakura Blossom Wood";
                case "ch3_bamboo": return "Zen Bamboo Tray";
                case "ch4_lacquer": return "Imperial Lacquerware";
                case "ch5_matcha": return "Kyoto Matcha Ceramic";
                case "ch6_kintsugi": return "Midnight Gold Kintsugi";
                default: return string.IsNullOrEmpty(fallback) ? themeId : fallback;
            }
        }

        public static string ThemeSubtitle(string themeId, string fallback = "")
        {
            switch (themeId)
            {
                case "ch1_hinoki": return "Traditional warm Japanese cypress wood";
                case "ch2_sakura": return "Blush cherry wood & blossom silk cloth";
                case "ch3_bamboo": return "Handwoven bamboo with golden rattan & tatami";
                case "ch4_lacquer": return "Glossy vermilion lacquer with gold trim";
                case "ch5_matcha": return "VIP Kyoto green-tea glazed ceramic & stoneware";
                case "ch6_kintsugi": return "Luxury midnight indigo lacquer with gold seams";
                default: return fallback;
            }
        }

        public static string IapTitle(string productId, string fallback = "")
        {
            switch (productId)
            {
                case "bento_starter_bundle": return "Bento Starter Bundle";
                case "bento_remove_ads": return "Remove Ads";
                case "bento_hints_5": return "5 Hints Pouch";
                case "bento_hints_20": return "20 Hints Box";
                default: return fallback;
            }
        }

        public static string IapDesc(string productId, string fallback = "")
        {
            switch (productId)
            {
                case "bento_starter_bundle": return "Remove interstitial ads + 10 Hints + 300 Coins";
                case "bento_remove_ads": return "Permanently remove interstitial ads while playing";
                case "bento_hints_5": return "+5 Smart Hints + 50 Coins";
                case "bento_hints_20": return "+20 Smart Hints + 250 Coins";
                default: return fallback;
            }
        }

        public static string IapBadge(string productId, string fallback = "")
        {
            switch (productId)
            {
                case "bento_starter_bundle": return "BEST VALUE";
                case "bento_remove_ads": return "POPULAR";
                case "bento_hints_20": return "SAVE";
                default: return fallback;
            }
        }

        public static string IapFallbackPrice(string productId, string fallback = "")
        {
            switch (productId)
            {
                case "bento_starter_bundle": return "$1.99";
                case "bento_remove_ads": return "$2.99";
                case "bento_hints_5": return "$0.99";
                case "bento_hints_20": return "$2.99";
                default: return fallback;
            }
        }

        public static string CheckInDayTitle(int dayIndex) => $"Day {dayIndex + 1}";

        public static string FormatReward(int coins, int hints)
        {
            if (coins > 0 && hints > 0)
                return $"+{coins} Coins & {hints} {(hints == 1 ? "Hint" : "Hints")}";
            if (hints > 0)
                return $"+{hints} {(hints == 1 ? "Hint" : "Hints")}";
            return $"+{coins} Coins";
        }

        public static string PlaytimeMilestoneLabel(int minutes) => $"Play {minutes} min";
    }
}
