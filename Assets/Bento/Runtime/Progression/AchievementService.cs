using System;
using System.Collections.Generic;
using Bento.Persistence;
using Bento.Runtime.Monetization;

namespace Bento.Runtime.Progression
{
    public readonly struct AchievementDefinition
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string Description;
        public readonly int Target;
        public readonly int RewardCoins;

        public AchievementDefinition(string id, string title, string description, int target, int rewardCoins)
        {
            Id = id;
            Title = title;
            Description = description;
            Target = target;
            RewardCoins = rewardCoins;
        }
    }

    public readonly struct AchievementProgress
    {
        public readonly AchievementDefinition Definition;
        public readonly int Current;
        public readonly bool IsCompleted;
        public readonly bool IsClaimed;
        public bool IsClaimable => IsCompleted && !IsClaimed;

        public AchievementProgress(AchievementDefinition definition, int current, bool isClaimed)
        {
            Definition = definition;
            Current = Math.Min(Math.Max(0, current), definition.Target);
            IsCompleted = current >= definition.Target;
            IsClaimed = isClaimed;
        }
    }

    public sealed class AchievementService
    {
        public static readonly AchievementDefinition[] Definitions =
        {
            new AchievementDefinition("first_bento", "First Bento", "Complete Level 1", 1, 30),
            new AchievementDefinition("clear_5", "Apprentice Chef", "Complete 5 levels", 5, 50),
            new AchievementDefinition("clear_15", "Sous Chef", "Complete 15 levels", 15, 100),
            new AchievementDefinition("clear_35", "Bento Grandmaster", "Complete all 35 levels", 35, 250),
            new AchievementDefinition("stars_15", "Golden Touch", "Earn 15 total stars", 15, 50),
            new AchievementDefinition("stars_45", "Star Collector", "Earn 45 total stars", 45, 120),
            new AchievementDefinition("stars_90", "Culinary Legend", "Earn 90 total stars", 90, 200),
            new AchievementDefinition("perfect_10", "Perfectionist", "Earn 3 stars on 10 levels", 10, 100),
            new AchievementDefinition("box_collector_2", "Box Enthusiast", "Unlock 2 Bento boxes", 2, 60),
            new AchievementDefinition("box_collector_all", "Master Collector", "Unlock all 6 Bento boxes", 6, 300)
        };

        private readonly PlayerSaveData _save;
        private readonly ISaveRepository _repo;
        private readonly ProgressionService _progression;
        private readonly EconomyService _economy;

        public event Action OnAchievementsChanged;

        public AchievementService(PlayerSaveData save, ISaveRepository repo, ProgressionService progression, EconomyService economy)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _repo = repo ?? throw new ArgumentNullException(nameof(repo));
            _progression = progression ?? throw new ArgumentNullException(nameof(progression));
            _economy = economy ?? throw new ArgumentNullException(nameof(economy));
            if (_save.ClaimedAchievementIds == null)
                _save.ClaimedAchievementIds = new List<string>();
        }

        public bool IsClaimed(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId) || _save.ClaimedAchievementIds == null) return false;
            for (int i = 0; i < _save.ClaimedAchievementIds.Count; i++)
            {
                if (string.Equals(_save.ClaimedAchievementIds[i], achievementId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public int EvaluateCurrentValue(string achievementId)
        {
            switch (achievementId)
            {
                case "first_bento":
                case "clear_5":
                case "clear_15":
                case "clear_35":
                    return _progression.CompletedCount;
                case "stars_15":
                case "stars_45":
                case "stars_90":
                    return _progression.TotalEarnedStars;
                case "perfect_10":
                    return _progression.GetThreeStarLevelCount();
                case "box_collector_2":
                case "box_collector_all":
                    return _economy.Wallet.OwnedThemeIds != null ? _economy.Wallet.OwnedThemeIds.Count : 1;
                default:
                    return 0;
            }
        }

        public List<AchievementProgress> GetAllProgress()
        {
            var list = new List<AchievementProgress>(Definitions.Length);
            for (int i = 0; i < Definitions.Length; i++)
            {
                var def = Definitions[i];
                list.Add(new AchievementProgress(def, EvaluateCurrentValue(def.Id), IsClaimed(def.Id)));
            }
            return list;
        }

        public int GetClaimableCount()
        {
            int count = 0;
            for (int i = 0; i < Definitions.Length; i++)
            {
                var def = Definitions[i];
                if (!IsClaimed(def.Id) && EvaluateCurrentValue(def.Id) >= def.Target)
                    count++;
            }
            return count;
        }

        public bool TryClaim(string achievementId, out int grantedCoins)
        {
            grantedCoins = 0;
            if (string.IsNullOrEmpty(achievementId) || IsClaimed(achievementId))
                return false;

            for (int i = 0; i < Definitions.Length; i++)
            {
                var def = Definitions[i];
                if (!string.Equals(def.Id, achievementId, StringComparison.OrdinalIgnoreCase)) continue;
                if (EvaluateCurrentValue(def.Id) < def.Target) return false;

                _save.ClaimedAchievementIds.Add(def.Id);
                grantedCoins = def.RewardCoins;
                _economy.AddCoins(grantedCoins); // AddCoins persists save + notifies wallet
                _repo.Save(_save);
                OnAchievementsChanged?.Invoke();
                return true;
            }
            return false;
        }
    }
}
