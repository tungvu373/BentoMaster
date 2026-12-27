using System;
using Bento.Persistence;

namespace Bento.Runtime.Monetization
{
    /// <summary>
    /// Pure C# fair-ad policy controller enforcing all CH Play & player-friendly guardrails:
    /// 1) Never show Interstitial after RemoveAds
    /// 2) Never show Interstitial on Tutorials
    /// 3) Never show Interstitial until TotalWins >= MinWinsBeforeInterstitial (5)
    /// 4) Show at most once every LevelsPerInterstitial (3) wins (persisted so force-close cannot reset counter!)
    /// 5) Minimum cooldown >= 180s since last Interstitial OR last Rewarded Ad!
    /// </summary>
    public sealed class AdPolicyController
    {
        public int MinWinsBeforeInterstitial { get; }
        public int LevelsPerInterstitial { get; }
        public double CooldownSeconds { get; }

        private int _winsSinceLastInterstitial;
        private double _lastAdTimestampSec = -99999.0;
        private PlayerSaveData _save;
        private ISaveRepository _repo;

        public int WinsSinceLastInterstitial => _winsSinceLastInterstitial;

        public AdPolicyController(int minWinsBeforeInterstitial = 5, int levelsPerInterstitial = 3, double cooldownSeconds = 180.0)
        {
            MinWinsBeforeInterstitial = System.Math.Max(0, minWinsBeforeInterstitial);
            LevelsPerInterstitial = System.Math.Max(1, levelsPerInterstitial);
            CooldownSeconds = System.Math.Max(0.0, cooldownSeconds);
        }

        /// <summary>
        /// Hydrates and persists the win counter & last-ad timestamp in the encrypted save so force-closing
        /// the app every 2 levels cannot bypass interstitial ads.
        /// </summary>
        public void BindPersistence(PlayerSaveData save, ISaveRepository repo, double currentSessionSeconds, DateTime? utcNowOverride = null)
        {
            _save = save;
            _repo = repo;
            if (_save?.Wallet == null) return;

            _winsSinceLastInterstitial = System.Math.Max(0, _save.Wallet.WinsSinceLastInterstitial);
            if (_save.Wallet.LastAdUtcTicks > 0L)
            {
                DateTime nowUtc = utcNowOverride ?? DateTime.UtcNow;
                double elapsedSec = (nowUtc.Ticks - _save.Wallet.LastAdUtcTicks) / (double)TimeSpan.TicksPerSecond;
                // Clamp backward clock tampering to 0 elapsed so rolling clock back never shrinks or breaks state
                if (elapsedSec < 0.0) elapsedSec = 0.0;
                _lastAdTimestampSec = currentSessionSeconds - elapsedSec;
            }
        }

        public bool ShouldShowInterstitialAfterWin(
            bool hasRemovedAds,
            bool wasTutorialLevel,
            int totalLevelsCompleted,
            double nowSeconds)
        {
            if (hasRemovedAds) return false;
            if (wasTutorialLevel) return false;
            if (totalLevelsCompleted < MinWinsBeforeInterstitial) return false;

            _winsSinceLastInterstitial++;
            PersistState(updateAdTimestamp: false);

            if (_winsSinceLastInterstitial < LevelsPerInterstitial)
                return false;

            if (nowSeconds - _lastAdTimestampSec < CooldownSeconds)
                return false;

            return true;
        }

        public void RecordInterstitialShown(double nowSeconds)
        {
            _winsSinceLastInterstitial = 0;
            _lastAdTimestampSec = nowSeconds;
            PersistState(updateAdTimestamp: true);
        }

        /// <summary>
        /// Watching a Rewarded Ad voluntarily resets the Interstitial cooldown and counter
        /// so generous players are NEVER hit with a back-to-back Interstitial!
        /// </summary>
        public void RecordRewardedAdWatched(double nowSeconds)
        {
            _winsSinceLastInterstitial = 0;
            _lastAdTimestampSec = nowSeconds;
            PersistState(updateAdTimestamp: true);
        }

        public double GetRemainingCooldownSeconds(double nowSeconds)
        {
            double rem = CooldownSeconds - (nowSeconds - _lastAdTimestampSec);
            return rem > 0.0 ? rem : 0.0;
        }

        private void PersistState(bool updateAdTimestamp)
        {
            if (_save?.Wallet == null) return;
            _save.Wallet.WinsSinceLastInterstitial = _winsSinceLastInterstitial;
            if (updateAdTimestamp)
                _save.Wallet.LastAdUtcTicks = DateTime.UtcNow.Ticks;
            _repo?.Save(_save);
        }
    }
}
