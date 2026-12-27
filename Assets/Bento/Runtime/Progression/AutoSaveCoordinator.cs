using Bento.Core.Sessions;
using Bento.Persistence;
using UnityEngine;

namespace Bento.Runtime.Progression
{
    /// <summary>
    /// Auto-saves the active committed GameSession snapshot on board mutations, pause, and focus loss.
    /// Never persists transient mid-drag state.
    /// </summary>
    public sealed class AutoSaveCoordinator : MonoBehaviour
    {
        private GameSession _session;
        private PlayerSaveData _save;
        private ISaveRepository _repo;
        private bool _dirty;
        private float _debounceTimer;
        private const float DebounceSeconds = 0.4f;

        public void Bind(GameSession session, PlayerSaveData save, ISaveRepository repo)
        {
            Unbind();
            _session = session;
            _save = save;
            _repo = repo;

            if (_session != null)
            {
                _session.OnBoardChanged += MarkDirty;
                _session.OnSessionReset += MarkDirty;
            }
        }

        public void Unbind()
        {
            if (_session != null)
            {
                _session.OnBoardChanged -= MarkDirty;
                _session.OnSessionReset -= MarkDirty;
                _session = null;
            }
            _dirty = false;
        }

        private void MarkDirty()
        {
            if (_session == null || _session.IsWon || _session.IsDragging) return;
            _dirty = true;
            _debounceTimer = DebounceSeconds;
        }

        private void Update()
        {
            if (!_dirty) return;
            _debounceTimer -= Time.unscaledDeltaTime;
            if (_debounceTimer <= 0f)
                FlushNow();
        }

        public void ClearDirty()
        {
            _dirty = false;
        }

        public void FlushNow()
        {
            if (_session == null || _save == null || _repo == null) return;
            _dirty = false;

            if (_session.IsWon)
            {
                _save.ActiveSession = null;
            }
            else
            {
                var snapshot = _session.CaptureCommittedSnapshot();
                _save.ActiveSession = snapshot.Placements.Count > 0 ? ActiveSessionSaveData.FromSnapshot(snapshot) : null;
                _save.LastPlayedLevelId = _session.Level.LevelId;
            }

            _repo.Save(_save);
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) FlushNow();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) FlushNow();
        }

        private void OnDestroy()
        {
            if (_session != null && !_session.IsWon && _dirty)
                FlushNow();
            Unbind();
        }
    }
}
