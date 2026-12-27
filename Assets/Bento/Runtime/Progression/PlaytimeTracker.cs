using System;
using Bento.Runtime.Monetization;
using UnityEngine;

namespace Bento.Runtime.Progression
{
    /// <summary>
    /// App-lifetime active playtime tracker attached to PF_AppRoot.
    /// Counts unscaled active app time across Menu & Gameplay, unlocks Daily Playtime Milestones
    /// in real time (3m / 10m / 20m), and persists cleanly every 15 seconds & on pause/quit.
    /// </summary>
    public sealed class PlaytimeTracker : MonoBehaviour
    {
        private const float FlushIntervalSeconds = 15f;

        private DailyRewardsService _dailyRewards;
        private float _flushTimer;
        private bool _isPaused;

        public void Initialize(DailyRewardsService dailyRewards)
        {
            _dailyRewards = dailyRewards;
            _flushTimer = 0f;
        }

        private void Update()
        {
            if (_dailyRewards == null || _isPaused) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.5f);
            if (dt <= 0f) return;

            _dailyRewards.AddPlaySeconds(dt, DateTime.Now);
            _flushTimer += dt;
            if (_flushTimer >= FlushIntervalSeconds)
            {
                _flushTimer = 0f;
                _dailyRewards.FlushPlaytime();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            _isPaused = pauseStatus;
            if (pauseStatus) _dailyRewards?.FlushPlaytime();
        }

        private void OnApplicationQuit()
        {
            _dailyRewards?.FlushPlaytime();
        }
    }
}
