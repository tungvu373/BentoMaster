using System;
using System.Collections.Generic;
using Bento.Core.Model;
using Bento.Persistence;
using UnityEngine;

namespace Bento.Runtime.Progression
{
    public sealed class LevelCatalogEntryInfo
    {
        public string LevelId;
        public string ChapterId;
        public string ChapterName;
        public string ThemeId;
        public int GlobalIndex;
        public int OrderInChapter;
        public LevelData LevelData;
    }

    public sealed class LevelCatalog
    {
        private readonly List<LevelCatalogEntryInfo> _orderedLevels = new List<LevelCatalogEntryInfo>();
        private readonly Dictionary<string, LevelCatalogEntryInfo> _byId = new Dictionary<string, LevelCatalogEntryInfo>(StringComparer.OrdinalIgnoreCase);
        private readonly LevelCatalogConfig _config;

        public IReadOnlyList<LevelCatalogEntryInfo> AllLevels => _orderedLevels;
        public LevelCatalogConfig Config => _config;
        public int TotalCount => _orderedLevels.Count;

        public LevelCatalog(LevelCatalogConfig config)
        {
            _config = config;
            LoadFromConfig();
        }

        private void LoadFromConfig()
        {
            _orderedLevels.Clear();
            _byId.Clear();
            if (_config == null || _config.Chapters == null) return;

            int globalIndex = 0;
            for (int c = 0; c < _config.Chapters.Count; c++)
            {
                var ch = _config.Chapters[c];
                if (ch.IsComingSoon || ch.LevelJsonAssets == null) continue;

                for (int i = 0; i < ch.LevelJsonAssets.Count; i++)
                {
                    var asset = ch.LevelJsonAssets[i];
                    if (asset == null || string.IsNullOrWhiteSpace(asset.text)) continue;

                    try
                    {
                        var levelData = LevelJsonCodec.FromJson(asset.text);
                        var info = new LevelCatalogEntryInfo
                        {
                            LevelId = levelData.LevelId,
                            ChapterId = ch.ChapterId,
                            ChapterName = ch.DisplayName,
                            ThemeId = ch.ThemeId,
                            GlobalIndex = globalIndex++,
                            OrderInChapter = i + 1,
                            LevelData = levelData
                        };
                        _orderedLevels.Add(info);
                        _byId[info.LevelId] = info;
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[LevelCatalog] Failed to parse level asset '{asset.name}': {ex.Message}");
                    }
                }
            }
        }

        public bool TryGetLevel(string levelId, out LevelCatalogEntryInfo info)
        {
            if (string.IsNullOrEmpty(levelId))
            {
                info = null;
                return false;
            }
            return _byId.TryGetValue(levelId, out info);
        }

        public LevelCatalogEntryInfo GetFirstLevel()
        {
            return _orderedLevels.Count > 0 ? _orderedLevels[0] : null;
        }

        public LevelCatalogEntryInfo GetNextLevel(string currentLevelId)
        {
            if (!_byId.TryGetValue(currentLevelId ?? "", out var cur))
                return GetFirstLevel();

            int nextIdx = cur.GlobalIndex + 1;
            return nextIdx < _orderedLevels.Count ? _orderedLevels[nextIdx] : null;
        }

        public List<LevelCatalogEntryInfo> GetLevelsInChapter(string chapterId)
        {
            var list = new List<LevelCatalogEntryInfo>();
            for (int i = 0; i < _orderedLevels.Count; i++)
            {
                if (string.Equals(_orderedLevels[i].ChapterId, chapterId, StringComparison.OrdinalIgnoreCase))
                    list.Add(_orderedLevels[i]);
            }
            return list;
        }
    }
}
