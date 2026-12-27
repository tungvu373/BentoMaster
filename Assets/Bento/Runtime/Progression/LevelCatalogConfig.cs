using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bento.Runtime.Progression
{
    [Serializable]
    public sealed class ChapterCatalogEntry
    {
        public string ChapterId;
        public string DisplayName;
        public string Subtitle;
        public string ThemeId;
        public int UnlockRequiredCompletions;
        public bool IsComingSoon;
        public List<TextAsset> LevelJsonAssets = new List<TextAsset>();
    }

    [CreateAssetMenu(fileName = "LevelCatalogConfig", menuName = "Bento/Configs/Level Catalog Config")]
    public sealed class LevelCatalogConfig : ScriptableObject
    {
        public List<ChapterCatalogEntry> Chapters = new List<ChapterCatalogEntry>();
    }
}
