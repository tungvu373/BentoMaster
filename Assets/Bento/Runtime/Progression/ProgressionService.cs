using System;
using Bento.Core.Rules;
using Bento.Persistence;

namespace Bento.Runtime.Progression
{
    public readonly struct LevelCompletionOutcome
    {
        public readonly bool IsFirstClear;
        public readonly int EarnedStars;
        public readonly int PreviousBestStars;
        public readonly int BestStars;
        public readonly int NewlyEarnedStars;

        public LevelCompletionOutcome(bool isFirstClear, int earnedStars, int previousBestStars, int bestStars)
        {
            IsFirstClear = isFirstClear;
            EarnedStars = earnedStars;
            PreviousBestStars = previousBestStars;
            BestStars = bestStars;
            NewlyEarnedStars = Math.Max(0, bestStars - previousBestStars);
        }
    }

    public sealed class ProgressionService
    {
        private readonly PlayerSaveData _save;
        private readonly LevelCatalog _catalog;
        private readonly ISaveRepository _repo;

        public PlayerSaveData SaveData => _save;
        public event Action OnProgressionChanged;

        public ProgressionService(PlayerSaveData save, LevelCatalog catalog, ISaveRepository repo)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _repo = repo ?? throw new ArgumentNullException(nameof(repo));
        }

        public bool IsLevelCompleted(string levelId)
        {
            return !string.IsNullOrEmpty(levelId) && _save.CompletedLevels.ContainsKey(levelId);
        }

        public int GetLevelStars(string levelId)
        {
            if (string.IsNullOrEmpty(levelId)) return 0;
            if (!_save.CompletedLevels.TryGetValue(levelId, out var rec) || rec == null) return 0;
            return Math.Clamp(rec.BestStars > 0 ? rec.BestStars : 1, 1, 3);
        }

        public bool TryGetCompletionRecord(string levelId, out LevelCompletionRecord record)
        {
            if (string.IsNullOrEmpty(levelId))
            {
                record = null;
                return false;
            }
            return _save.CompletedLevels.TryGetValue(levelId, out record);
        }

        public int GetChapterStars(string chapterId, out int maxChapterStars)
        {
            var levels = _catalog.GetLevelsInChapter(chapterId);
            maxChapterStars = levels.Count * 3;
            int sum = 0;
            for (int i = 0; i < levels.Count; i++)
                sum += GetLevelStars(levels[i].LevelId);
            return sum;
        }

        public int TotalEarnedStars
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _catalog.AllLevels.Count; i++)
                    total += GetLevelStars(_catalog.AllLevels[i].LevelId);
                return total;
            }
        }

        public int MaxPossibleStars => _catalog.TotalCount * 3;

        public bool IsLevelUnlocked(string levelId)
        {
            if (_save.Settings != null && _save.Settings.DevUnlockAll) return true;
            if (!_catalog.TryGetLevel(levelId, out var info)) return false;
            if (info.GlobalIndex == 0) return true;

            // Unlocked if previous level is completed
            var prev = _catalog.AllLevels[info.GlobalIndex - 1];
            return IsLevelCompleted(prev.LevelId);
        }

        public string GetNextRecommendedLevelId()
        {
            for (int i = 0; i < _catalog.AllLevels.Count; i++)
            {
                var lvl = _catalog.AllLevels[i];
                if (!IsLevelCompleted(lvl.LevelId))
                    return lvl.LevelId;
            }
            return _catalog.TotalCount > 0 ? _catalog.AllLevels[_catalog.TotalCount - 1].LevelId : "TUT_01";
        }

        public int CompletedCount => _save.CompletedLevels.Count;

        public bool RecordLevelCompleted(string levelId, int moves, float timeSeconds, int hintsUsed)
        {
            int pieceCount = _catalog.TryGetLevel(levelId, out var info) && info.LevelData != null
                ? info.LevelData.Pieces.Count
                : Math.Max(1, moves);
            return RecordLevelCompletedWithStars(levelId, pieceCount, moves, 0, timeSeconds, hintsUsed).IsFirstClear;
        }

        public LevelCompletionOutcome RecordLevelCompletedWithStars(
            string levelId,
            int pieceCount,
            int moves,
            int undos,
            float timeSeconds,
            int hintsUsed)
        {
            int earnedStars = StarRatingEvaluator.EvaluateStars(pieceCount, moves, undos, hintsUsed);
            bool isFirstClear = !_save.CompletedLevels.TryGetValue(levelId, out var rec);
            int prevBestStars = isFirstClear ? 0 : Math.Clamp(rec.BestStars, 0, 3);

            if (isFirstClear)
            {
                rec = new LevelCompletionRecord
                {
                    LevelId = levelId,
                    BestMoves = moves,
                    BestTimeSeconds = timeSeconds,
                    BestHintsUsed = hintsUsed,
                    BestStars = earnedStars,
                    CompletionCount = 1,
                    CompletedUtcTicks = DateTime.UtcNow.Ticks
                };
                _save.CompletedLevels[levelId] = rec;
            }
            else
            {
                rec.CompletionCount++;
                if (moves < rec.BestMoves || rec.BestMoves <= 0) rec.BestMoves = moves;
                if (timeSeconds < rec.BestTimeSeconds || rec.BestTimeSeconds <= 0f) rec.BestTimeSeconds = timeSeconds;
                if (hintsUsed < rec.BestHintsUsed) rec.BestHintsUsed = hintsUsed;
                if (earnedStars > rec.BestStars) rec.BestStars = earnedStars;
                rec.CompletedUtcTicks = DateTime.UtcNow.Ticks;
            }

            _save.TotalLevelsCompleted++;
            _save.LastPlayedLevelId = levelId;
            _save.ActiveSession = null;
            _repo.Save(_save);
            OnProgressionChanged?.Invoke();

            return new LevelCompletionOutcome(isFirstClear, earnedStars, prevBestStars, rec.BestStars);
        }

        public bool IsChapterCompleted(string chapterId)
        {
            var levels = _catalog.GetLevelsInChapter(chapterId);
            if (levels.Count == 0) return false;
            for (int i = 0; i < levels.Count; i++)
            {
                if (!IsLevelCompleted(levels[i].LevelId)) return false;
            }
            return true;
        }

        public int GetThreeStarLevelCount()
        {
            int count = 0;
            for (int i = 0; i < _catalog.AllLevels.Count; i++)
            {
                if (GetLevelStars(_catalog.AllLevels[i].LevelId) >= 3) count++;
            }
            return count;
        }

        public void SetDevUnlockAll(bool enabled)
        {
            _save.Settings.DevUnlockAll = enabled;
            _repo.Save(_save);
            OnProgressionChanged?.Invoke();
        }

        /// <summary>
        /// Saves user settings without firing OnProgressionChanged (prevents rebuilding Menu level grid while dragging sliders).
        /// </summary>
        public void PersistSettings()
        {
            _repo.Save(_save);
        }
    }
}
