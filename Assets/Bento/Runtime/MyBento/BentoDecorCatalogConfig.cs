using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bento.Runtime.MyBento
{
    public enum BentoDecorCategory
    {
        Food = 0,
        Decor = 1
    }

    public enum BentoDecorUnlockType
    {
        Starter = 0,
        LevelMilestone = 1,
        Coins = 2
    }

    [Serializable]
    public sealed class BentoDecorItemDef
    {
        public string ItemId;
        public string DisplayName;
        public BentoDecorCategory Category = BentoDecorCategory.Food;
        public Sprite Sprite;
        [Tooltip("Reference visual size in pixels inside a 360x360 showcase box.")]
        public float BaseSize = 104f;
        public BentoDecorUnlockType UnlockType = BentoDecorUnlockType.Starter;
        public int RequiredCompletedLevels;
        public int CoinPrice;
        [Tooltip("True for flowers, chopsticks, ribbons, and leaves that can rest across the wooden rim.")]
        public bool AllowRimPlacement;
    }

    [Serializable]
    public sealed class BentoStarterSlot
    {
        public string ItemId;
        public float NormX;
        public float NormY;
        public float RotationDeg;
        public float Scale = 1f;
        public bool FlipX;
        public int SortOrder;
    }

    [CreateAssetMenu(fileName = "BentoDecorCatalogConfig", menuName = "Bento/Configs/Bento Decor Catalog Config")]
    public sealed class BentoDecorCatalogConfig : ScriptableObject
    {
        public List<BentoDecorItemDef> Items = new List<BentoDecorItemDef>();
        public List<BentoStarterSlot> StarterLayout = new List<BentoStarterSlot>();

        public BentoDecorItemDef GetItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId)) return null;
            for (int i = 0; i < Items.Count; i++)
            {
                if (string.Equals(Items[i].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return Items[i];
            }
            return null;
        }

        public List<BentoDecorItemDef> GetByCategory(BentoDecorCategory category)
        {
            var result = new List<BentoDecorItemDef>();
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i] != null && Items[i].Category == category)
                    result.Add(Items[i]);
            }
            return result;
        }
    }
}
