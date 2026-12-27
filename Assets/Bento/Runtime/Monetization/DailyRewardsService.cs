using System;
using Bento.Persistence;

namespace Bento.Runtime.Monetization
{
    public readonly struct DailyCheckInDayInfo
    {
        public readonly int DayIndex; // 0..6
        public readonly int Coins;
        public readonly int Hints;
        public readonly string Title;
        public readonly string RewardLabel;

        public DailyCheckInDayInfo(int dayIndex, int coins, int hints, string title, string rewardLabel)
        {
            DayIndex = dayIndex;
            Coins = coins;
            Hints = hints;
            Title = title;
            RewardLabel = rewardLabel;
        }
    }

    public readonly struct PlaytimeMilestoneInfo
    {
        public readonly int Index; // 0..2
        public readonly int RequiredMinutes;
        public readonly int RequiredSeconds;
        public readonly int Coins;
        public readonly int Hints;
        public readonly string Label;
        public readonly string RewardLabel;

        public PlaytimeMilestoneInfo(int index, int requiredMinutes, int coins, int hints, string label, string rewardLabel)
        {
            Index = index;
            RequiredMinutes = requiredMinutes;
            RequiredSeconds = requiredMinutes * 60;
            Coins = coins;
            Hints = hints;
            Label = label;
            RewardLabel = rewardLabel;
        }
    }

    /// <summary>
    /// Manages the outside Menu Daily Gift Box:
    /// 1) 7-Day Check-In Streak (Days 1..7 cycling cleanly, escalating Coins & Hints)
    /// 2) Daily Active Playtime Milestones (3 min / 10 min / 20 min free claim + optional Watch Ad x2)
    /// Fires OnDailyRewardsChanged whenever claimable state changes (driving red circle badge & wiggle!).
    /// </summary>
    public sealed class DailyRewardsService
    {
        public static readonly DailyCheckInDayInfo[] SevenDayRewards =
        {
            new DailyCheckInDayInfo(0, 25, 0, "Day 1", "+25 Coins"),
            new DailyCheckInDayInfo(1, 35, 0, "Day 2", "+35 Coins"),
            new DailyCheckInDayInfo(2, 0, 1,  "Day 3", "+1 Hint"),
            new DailyCheckInDayInfo(3, 50, 0, "Day 4", "+50 Coins"),
            new DailyCheckInDayInfo(4, 60, 0, "Day 5", "+60 Coins"),
            new DailyCheckInDayInfo(5, 40, 1, "Day 6", "+40 Coins & 1 Hint"),
            new DailyCheckInDayInfo(6, 150, 2, "Day 7", "+150 Coins & 2 Hints")
        };

        public static readonly PlaytimeMilestoneInfo[] PlaytimeMilestones =
        {
            new PlaytimeMilestoneInfo(0, 3,  25, 0, "Play 3 min",  "+25 Coins"),
            new PlaytimeMilestoneInfo(1, 10, 40, 1, "Play 10 min", "+40 Coins & 1 Hint"),
            new PlaytimeMilestoneInfo(2, 20, 60, 1, "Play 20 min", "+60 Coins & 1 Hint")
        };

        private readonly PlayerSaveData _save;
        private readonly ISaveRepository _repo;
        private readonly EconomyService _economy;

        public event Action OnDailyRewardsChanged;

        public DailyRewardSaveData Data
        {
            get
            {
                if (_save.DailyRewards == null)
                    _save.DailyRewards = new DailyRewardSaveData();
                return _save.DailyRewards;
            }
        }

        public DailyRewardsService(PlayerSaveData save, ISaveRepository repo, EconomyService economy)
        {
            _save = save ?? throw new ArgumentNullException(nameof(save));
            _repo = repo ?? throw new ArgumentNullException(nameof(repo));
            _economy = economy ?? throw new ArgumentNullException(nameof(economy));
        }

        public void EnsurePlaytimeDateCurrent(DateTime localNow)
        {
            string today = FormatDate(localNow);
            if (string.IsNullOrEmpty(Data.PlaytimeDateLocal))
            {
                Data.PlaytimeDateLocal = today;
                return;
            }
            // Monotonic check: rolling device clock backward NEVER resets daily playtime milestones
            if (string.CompareOrdinal(today, Data.PlaytimeDateLocal) > 0)
            {
                Data.PlaytimeDateLocal = today;
                Data.DailyPlaySeconds = 0f;
                Data.ClaimedPlaytimeMask = 0;
                Data.DoubledPlaytimeMask = 0;
                OnDailyRewardsChanged?.Invoke();
            }
        }

        // --- 7-Day Check-In ---

        public int CurrentCheckInDayIndex => Math.Clamp(Data.CheckInDayIndex, 0, SevenDayRewards.Length - 1);

        public bool HasCheckedInToday(DateTime localNow)
        {
            // Monotonic check: rolling device clock backward (today <= LastCheckInDateLocal) blocks re-claiming!
            return !string.IsNullOrEmpty(Data.LastCheckInDateLocal)
                   && string.CompareOrdinal(FormatDate(localNow), Data.LastCheckInDateLocal) <= 0;
        }

        public bool CanClaimTodayCheckIn(DateTime localNow) => !HasCheckedInToday(localNow);

        public bool TryClaimTodayCheckIn(DateTime localNow, out DailyCheckInDayInfo claimed)
        {
            if (HasCheckedInToday(localNow))
            {
                claimed = default;
                return false;
            }

            int idx = CurrentCheckInDayIndex;
            claimed = SevenDayRewards[idx];
            Data.LastCheckInDateLocal = FormatDate(localNow);
            Data.CheckInDayIndex = (idx + 1) % SevenDayRewards.Length;

            GrantCoinsAndHints(claimed.Coins, claimed.Hints);
            _repo.Save(_save);
            OnDailyRewardsChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Visual helper for each day slot 0..6:
        /// returns -1 if already claimed in current 7-day cycle, 0 if today's active claimable slot, +1 if upcoming.
        /// </summary>
        public int GetCheckInSlotState(int slotIndex, DateTime localNow)
        {
            int nextIdx = CurrentCheckInDayIndex;
            if (!HasCheckedInToday(localNow))
            {
                if (slotIndex < nextIdx) return -1;
                if (slotIndex == nextIdx) return 0;
                return 1;
            }

            // Already claimed today: nextIdx has already advanced (or wrapped to 0 after claiming Day 7!)
            if (nextIdx == 0) return -1; // Just completed Day 7 today -> all 7 shown claimed today
            return slotIndex < nextIdx ? -1 : 1;
        }

        // --- Daily Playtime Milestones ---

        public float GetTodayPlaySeconds(DateTime localNow)
        {
            EnsurePlaytimeDateCurrent(localNow);
            return Data.DailyPlaySeconds;
        }

        public bool IsPlaytimeMilestoneReached(int index, DateTime localNow)
        {
            if (index < 0 || index >= PlaytimeMilestones.Length) return false;
            EnsurePlaytimeDateCurrent(localNow);
            return Data.DailyPlaySeconds >= PlaytimeMilestones[index].RequiredSeconds;
        }

        public bool IsPlaytimeMilestoneClaimed(int index, DateTime localNow)
        {
            if (index < 0 || index >= PlaytimeMilestones.Length) return false;
            EnsurePlaytimeDateCurrent(localNow);
            return (Data.ClaimedPlaytimeMask & (1 << index)) != 0;
        }

        public bool IsPlaytimeMilestoneDoubled(int index, DateTime localNow)
        {
            if (index < 0 || index >= PlaytimeMilestones.Length) return false;
            EnsurePlaytimeDateCurrent(localNow);
            return (Data.DoubledPlaytimeMask & (1 << index)) != 0;
        }

        public bool CanClaimPlaytimeMilestone(int index, DateTime localNow)
        {
            return IsPlaytimeMilestoneReached(index, localNow) && !IsPlaytimeMilestoneClaimed(index, localNow);
        }

        public bool CanDoublePlaytimeMilestone(int index, DateTime localNow)
        {
            return IsPlaytimeMilestoneReached(index, localNow)
                   && IsPlaytimeMilestoneClaimed(index, localNow)
                   && !IsPlaytimeMilestoneDoubled(index, localNow);
        }

        /// <summary>
        /// Adds active gameplay/session seconds. Returns true if a new playtime milestone just unlocked!
        /// </summary>
        public bool AddPlaySeconds(float deltaSeconds, DateTime localNow)
        {
            if (deltaSeconds <= 0f) return false;
            EnsurePlaytimeDateCurrent(localNow);

            int beforeUnlocked = CountReachedUnclaimed(localNow);
            Data.DailyPlaySeconds += deltaSeconds;
            int afterUnlocked = CountReachedUnclaimed(localNow);

            if (afterUnlocked > beforeUnlocked)
            {
                _repo.Save(_save);
                OnDailyRewardsChanged?.Invoke();
                return true;
            }
            return false;
        }

        public bool TryClaimPlaytimeMilestone(int index, DateTime localNow, out PlaytimeMilestoneInfo milestone, bool doubledImmediately = false)
        {
            if (!CanClaimPlaytimeMilestone(index, localNow))
            {
                milestone = default;
                return false;
            }

            milestone = PlaytimeMilestones[index];
            int bit = 1 << index;
            Data.ClaimedPlaytimeMask |= bit;
            if (doubledImmediately) Data.DoubledPlaytimeMask |= bit;

            int mult = doubledImmediately ? 2 : 1;
            GrantCoinsAndHints(milestone.Coins * mult, milestone.Hints * mult);
            _repo.Save(_save);
            OnDailyRewardsChanged?.Invoke();
            return true;
        }

        public bool TryDoubleClaimedPlaytimeMilestone(int index, DateTime localNow, out PlaytimeMilestoneInfo milestone)
        {
            if (!CanDoublePlaytimeMilestone(index, localNow))
            {
                milestone = default;
                return false;
            }

            milestone = PlaytimeMilestones[index];
            Data.DoubledPlaytimeMask |= (1 << index);
            GrantCoinsAndHints(milestone.Coins, milestone.Hints);
            _repo.Save(_save);
            OnDailyRewardsChanged?.Invoke();
            return true;
        }

        // --- Notification Badge Helpers ---

        public int GetClaimableCount(DateTime localNow)
        {
            EnsurePlaytimeDateCurrent(localNow);
            int count = CanClaimTodayCheckIn(localNow) ? 1 : 0;
            count += CountReachedUnclaimed(localNow);
            return count;
        }

        public bool HasAnyClaimableReward(DateTime localNow) => GetClaimableCount(localNow) > 0;

        public void FlushPlaytime()
        {
            _repo.Save(_save);
        }

        private int CountReachedUnclaimed(DateTime localNow)
        {
            int c = 0;
            for (int i = 0; i < PlaytimeMilestones.Length; i++)
            {
                if (IsPlaytimeMilestoneReached(i, localNow) && !IsPlaytimeMilestoneClaimed(i, localNow))
                    c++;
            }
            return c;
        }

        private void GrantCoinsAndHints(int coins, int hints)
        {
            if (coins > 0) _economy.AddCoins(coins);
            if (hints > 0) _economy.AddHints(hints);
        }

        private static string FormatDate(DateTime dt) => dt.ToString("yyyy-MM-dd");
    }
}
