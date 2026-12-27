using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bento.Runtime.Monetization
{
    [Serializable]
    public sealed class ShopIapItemConfig
    {
        public string ProductId;
        public string DisplayTitle;
        public string Description;
        public string FallbackPriceLabel;
        public IapProductKind Kind;
        public int GrantCoins;
        public int GrantHints;
        public bool GrantsRemoveAds;
        public bool IsStarterBundle;
        public string HighlightBadge;
    }

    [CreateAssetMenu(fileName = "ShopCatalogConfig", menuName = "Bento/Configs/Shop Catalog Config")]
    public sealed class ShopCatalogConfig : ScriptableObject
    {
        public int HintCoinCost = 50;
        public int HintPack3CoinCost = 130;
        public int MaxDailyHintAds = 5;
        public int FirstClearBaseCoins = 25;
        public int ReplayClearBaseCoins = 10;
        public int StarUpgradeBonusCoins = 10;
        public int ThemeTrialLevelsCount = 3;

        public List<ShopIapItemConfig> IapItems = new List<ShopIapItemConfig>
        {
            new ShopIapItemConfig
            {
                ProductId = ShopSkuIds.StarterBundle,
                DisplayTitle = "Bento Starter Bundle",
                Description = "Remove interstitial ads + 10 Hints + 300 Coins",
                FallbackPriceLabel = "$1.99",
                Kind = IapProductKind.NonConsumable,
                GrantCoins = 300,
                GrantHints = 10,
                GrantsRemoveAds = true,
                IsStarterBundle = true,
                HighlightBadge = "BEST VALUE"
            },
            new ShopIapItemConfig
            {
                ProductId = ShopSkuIds.RemoveAds,
                DisplayTitle = "Remove Ads",
                Description = "Permanently remove interstitial ads while playing",
                FallbackPriceLabel = "$2.99",
                Kind = IapProductKind.NonConsumable,
                GrantCoins = 0,
                GrantHints = 0,
                GrantsRemoveAds = true,
                HighlightBadge = "POPULAR"
            },
            new ShopIapItemConfig
            {
                ProductId = ShopSkuIds.HintsPack5,
                DisplayTitle = "5 Hints Pouch",
                Description = "+5 Smart Hints + 50 Coins",
                FallbackPriceLabel = "$0.99",
                Kind = IapProductKind.Consumable,
                GrantCoins = 50,
                GrantHints = 5
            },
            new ShopIapItemConfig
            {
                ProductId = ShopSkuIds.HintsPack20,
                DisplayTitle = "20 Hints Box",
                Description = "+20 Smart Hints + 250 Coins",
                FallbackPriceLabel = "$2.99",
                Kind = IapProductKind.Consumable,
                GrantCoins = 250,
                GrantHints = 20,
                HighlightBadge = "SAVE"
            }
        };

        public ShopIapItemConfig GetItem(string productId)
        {
            for (int i = 0; i < IapItems.Count; i++)
            {
                if (string.Equals(IapItems[i].ProductId, productId, StringComparison.OrdinalIgnoreCase))
                    return IapItems[i];
            }
            return null;
        }
    }
}
