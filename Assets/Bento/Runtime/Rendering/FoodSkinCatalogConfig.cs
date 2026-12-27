using System;
using System.Collections.Generic;
using Bento.Core.Model;
using UnityEngine;

namespace Bento.Runtime.Rendering
{
    [Serializable]
    public sealed class FoodSkinEntry
    {
        public FoodSkinId SkinId;
        public string DisplayName;
        public Material FillMaterial;
        public Texture2D PreviewTexture;
        public Color FallbackTint = Color.white;
    }

    [CreateAssetMenu(fileName = "FoodSkinCatalogConfig", menuName = "Bento/Configs/Food Skin Catalog")]
    public sealed class FoodSkinCatalogConfig : ScriptableObject
    {
        public Material OutlineMaterial;
        public Material ShadowMaterial;
        public List<FoodSkinEntry> Entries = new List<FoodSkinEntry>();

        public FoodSkinEntry GetEntry(FoodSkinId skinId)
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i].SkinId == skinId)
                    return Entries[i];
            }
            return Entries.Count > 0 ? Entries[0] : null;
        }
    }
}
