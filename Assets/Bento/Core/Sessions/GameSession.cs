using System;
using System.Collections.Generic;
using Bento.Core.Commands;
using Bento.Core.Math;
using Bento.Core.Model;
using Bento.Core.Rules;

namespace Bento.Core.Sessions
{
    public sealed class GameSession : IBoardMutator
    {
        private readonly Dictionary<int, PiecePlacement> _placedPieces = new Dictionary<int, PiecePlacement>();
        private readonly Dictionary<int, int> _trayRotations = new Dictionary<int, int>();
        private readonly CommandHistory _history = new CommandHistory();

        public LevelData Level { get; }
        public ulong OccupancyMask { get; private set; }
        public DragTransaction ActiveDrag { get; private set; }
        public bool IsDragging => ActiveDrag != null;
        public bool IsWon { get; private set; }
        public int MoveCount { get; private set; }
        public int UndoCount { get; private set; }
        public int HintUsedCount { get; private set; }
        public float ElapsedSeconds { get; private set; }

        public int PlacedCount => _placedPieces.Count;
        public int RemainingTrayCount => Level.Pieces.Count - _placedPieces.Count;
        public bool CanUndo => !IsDragging && !IsWon && _history.CanUndo;
        public bool CanRedo => !IsDragging && !IsWon && _history.CanRedo;
        public IReadOnlyDictionary<int, PiecePlacement> PlacedPieces => _placedPieces;

        public event Action OnBoardChanged;
        public event Action<PiecePlacement> OnPiecePlaced;
        public event Action<int> OnPieceRemoved;
        public event Action<int, int> OnTrayPieceRotated;
        public event Action<DragTransaction> OnDragStarted;
        public event Action<DragTransaction, PlacementPreview?> OnDragUpdated;
        public event Action<int, bool> OnDragEnded;
        public event Action OnUndoRedoChanged;
        public event Action OnLevelWon;
        public event Action OnSessionReset;

        public GameSession(LevelData level)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            InitializeTrayRotations();
        }

        private void InitializeTrayRotations()
        {
            _trayRotations.Clear();
            for (int i = 0; i < Level.Pieces.Count; i++)
            {
                var p = Level.Pieces[i];
                _trayRotations[p.PieceId] = p.InitialTrayRotation;
            }
        }

        public void TickElapsed(float deltaSeconds)
        {
            if (!IsWon && deltaSeconds > 0f)
                ElapsedSeconds += deltaSeconds;
        }

        public bool IsPiecePlaced(int pieceId) => _placedPieces.ContainsKey(pieceId);

        public bool TryGetPlacement(int pieceId, out PiecePlacement placement) => _placedPieces.TryGetValue(pieceId, out placement);

        public int GetTrayRotation(int pieceId)
        {
            return _trayRotations.TryGetValue(pieceId, out int rot) ? rot : 0;
        }

        public bool TryRotateTrayPiece(int pieceId, int deltaSteps = 1)
        {
            if (IsWon || IsDragging) return false;
            if (!Level.TryGetPiece(pieceId, out _)) return false;
            if (_placedPieces.ContainsKey(pieceId)) return false;

            int cur = GetTrayRotation(pieceId);
            int next = (((cur + deltaSteps) % 4) + 4) % 4;
            _trayRotations[pieceId] = next;
            OnTrayPieceRotated?.Invoke(pieceId, next);
            return true;
        }

        public bool BeginDragFromTray(int pieceId)
        {
            if (IsWon || IsDragging) return false;
            if (!Level.TryGetPiece(pieceId, out _)) return false;
            if (_placedPieces.ContainsKey(pieceId)) return false;

            int trayRot = GetTrayRotation(pieceId);
            ActiveDrag = new DragTransaction(pieceId, DragSource.Tray, null, trayRot, trayRot);
            OnDragStarted?.Invoke(ActiveDrag);
            return true;
        }

        public bool BeginDragFromBoard(int pieceId)
        {
            if (IsWon || IsDragging) return false;
            if (!Level.TryGetPiece(pieceId, out var def) || def.IsLocked) return false;
            if (!_placedPieces.TryGetValue(pieceId, out var current)) return false;

            // Temporarily lift piece from board occupancy for clean preview evaluation
            _placedPieces.Remove(pieceId);
            OccupancyMask &= ~current.BoardMask;

            ActiveDrag = new DragTransaction(pieceId, DragSource.Board, current, current.Rotation, current.Rotation);
            OnDragStarted?.Invoke(ActiveDrag);
            OnBoardChanged?.Invoke();
            return true;
        }

        public PlacementPreview? UpdateDragPreview(Int2? candidateOrigin)
        {
            if (!IsDragging) return null;

            if (!candidateOrigin.HasValue)
            {
                ActiveDrag.LastPreview = null;
                OnDragUpdated?.Invoke(ActiveDrag, null);
                return null;
            }

            var preview = PackingRules.EvaluatePlacement(
                Level,
                OccupancyMask,
                ActiveDrag.PieceId,
                candidateOrigin.Value,
                ActiveDrag.CurrentRotation);

            ActiveDrag.LastPreview = preview;
            OnDragUpdated?.Invoke(ActiveDrag, preview);
            return preview;
        }

        public bool RotateActiveDrag(int deltaSteps = 1)
        {
            if (!IsDragging) return false;
            ActiveDrag.CurrentRotation = (((ActiveDrag.CurrentRotation + deltaSteps) % 4) + 4) % 4;
            if (ActiveDrag.LastPreview.HasValue)
            {
                UpdateDragPreview(ActiveDrag.LastPreview.Value.Origin);
            }
            else
            {
                OnDragUpdated?.Invoke(ActiveDrag, null);
            }
            return true;
        }

        public bool CommitDrag(bool dropToTray = false)
        {
            if (!IsDragging) return false;

            var tx = ActiveDrag;
            ActiveDrag = null;

            if (dropToTray)
            {
                if (tx.Source == DragSource.Board && tx.OriginalBoardPlacement.HasValue)
                {
                    // Re-insert temporarily so RemovePieceCommand can cleanly execute/undo
                    var orig = tx.OriginalBoardPlacement.Value;
                    _placedPieces[orig.PieceId] = orig;
                    OccupancyMask |= orig.BoardMask;

                    _history.Execute(new RemovePieceCommand(this, orig, tx.CurrentRotation));
                    MoveCount++;
                    OnDragEnded?.Invoke(tx.PieceId, true);
                    NotifyStateAfterMutation();
                    return true;
                }

                // Started from tray & dropped back to tray
                _trayRotations[tx.PieceId] = tx.CurrentRotation;
                OnTrayPieceRotated?.Invoke(tx.PieceId, tx.CurrentRotation);
                OnDragEnded?.Invoke(tx.PieceId, false);
                return false;
            }

            var preview = tx.LastPreview;
            if (preview.HasValue && preview.Value.IsValid)
            {
                var p = preview.Value;
                var newPlacement = new PiecePlacement(tx.PieceId, p.Origin, p.Rotation, p.BoardMask);

                if (tx.Source == DragSource.Tray)
                {
                    _history.Execute(new PlacePieceCommand(this, newPlacement, tx.OriginalTrayRotation));
                    MoveCount++;
                    OnDragEnded?.Invoke(tx.PieceId, true);
                    NotifyStateAfterMutation();
                    return true;
                }
                else if (tx.OriginalBoardPlacement.HasValue)
                {
                    var orig = tx.OriginalBoardPlacement.Value;
                    if (orig == newPlacement)
                    {
                        // Dropped right back on its exact same spot & rotation: restore silently, no move increment
                        _placedPieces[orig.PieceId] = orig;
                        OccupancyMask |= orig.BoardMask;
                        OnDragEnded?.Invoke(tx.PieceId, false);
                        OnBoardChanged?.Invoke();
                        return false;
                    }

                    // Restore briefly before command execution so state stays strictly consistent
                    _placedPieces[orig.PieceId] = orig;
                    OccupancyMask |= orig.BoardMask;
                    _history.Execute(new MovePieceCommand(this, orig, newPlacement));
                    MoveCount++;
                    OnDragEnded?.Invoke(tx.PieceId, true);
                    NotifyStateAfterMutation();
                    return true;
                }
            }

            // Invalid drop -> atomic rollback!
            RollbackTransaction(tx);
            return false;
        }

        public void CancelDrag()
        {
            if (!IsDragging) return;
            var tx = ActiveDrag;
            ActiveDrag = null;
            RollbackTransaction(tx);
        }

        private void RollbackTransaction(DragTransaction tx)
        {
            if (tx.Source == DragSource.Board && tx.OriginalBoardPlacement.HasValue)
            {
                var orig = tx.OriginalBoardPlacement.Value;
                _placedPieces[orig.PieceId] = orig;
                OccupancyMask |= orig.BoardMask;
                OnPiecePlaced?.Invoke(orig);
            }
            else
            {
                _trayRotations[tx.PieceId] = tx.OriginalTrayRotation;
                OnTrayPieceRotated?.Invoke(tx.PieceId, tx.OriginalTrayRotation);
            }

            OnDragEnded?.Invoke(tx.PieceId, false);
            OnBoardChanged?.Invoke();
        }

        public bool TryRotatePlacedPieceOnBoard(int pieceId, bool allowWallKick = true)
        {
            if (IsWon || IsDragging) return false;
            if (!Level.TryGetPiece(pieceId, out var def) || def.IsLocked) return false;
            if (!_placedPieces.TryGetValue(pieceId, out var current)) return false;

            ulong occWithout = OccupancyMask & ~current.BoardMask;
            if (!PackingRules.TryFindNextValidRotationOnBoard(Level, occWithout, current, allowWallKick, out var rotated))
                return false;

            _history.Execute(new RotatePieceCommand(this, current, rotated));
            MoveCount++;
            NotifyStateAfterMutation();
            return true;
        }

        public bool TryPlacePieceDirect(int pieceId, Int2 origin, int rotation, bool countAsHint = false)
        {
            if (IsWon || IsDragging) return false;
            if (!Level.TryGetPiece(pieceId, out _)) return false;

            ulong occWithout = OccupancyMask;
            bool wasPlaced = _placedPieces.TryGetValue(pieceId, out var prev);
            if (wasPlaced) occWithout &= ~prev.BoardMask;

            var preview = PackingRules.EvaluatePlacement(Level, occWithout, pieceId, origin, rotation);
            if (!preview.IsValid) return false;

            var next = new PiecePlacement(pieceId, preview.Origin, preview.Rotation, preview.BoardMask);
            if (wasPlaced)
            {
                _history.Execute(new MovePieceCommand(this, prev, next));
            }
            else
            {
                int prevTrayRot = GetTrayRotation(pieceId);
                _history.Execute(new PlacePieceCommand(this, next, prevTrayRot));
            }

            MoveCount++;
            if (countAsHint) HintUsedCount++;
            NotifyStateAfterMutation();
            return true;
        }

        public bool TryRemovePieceDirect(int pieceId)
        {
            if (IsWon || IsDragging) return false;
            if (!_placedPieces.TryGetValue(pieceId, out var prev)) return false;
            if (Level.TryGetPiece(pieceId, out var def) && def.IsLocked) return false;

            _history.Execute(new RemovePieceCommand(this, prev, prev.Rotation));
            MoveCount++;
            NotifyStateAfterMutation();
            return true;
        }

        public bool Undo()
        {
            if (!CanUndo) return false;
            if (!_history.Undo()) return false;
            UndoCount++;
            NotifyStateAfterMutation();
            return true;
        }

        public bool Redo()
        {
            if (!CanRedo) return false;
            if (!_history.Redo()) return false;
            NotifyStateAfterMutation();
            return true;
        }

        public void ResetBoard()
        {
            if (IsDragging) CancelDrag();
            _placedPieces.Clear();
            OccupancyMask = 0UL;
            _history.Clear();
            InitializeTrayRotations();
            IsWon = false;
            MoveCount = 0;
            UndoCount = 0;
            HintUsedCount = 0;
            ElapsedSeconds = 0f;
            OnSessionReset?.Invoke();
            OnUndoRedoChanged?.Invoke();
            OnBoardChanged?.Invoke();
        }

        /// <summary>
        /// Captures committed board state (excludes transient ActiveDrag).
        /// </summary>
        public SessionSnapshot CaptureCommittedSnapshot()
        {
            var list = new List<PiecePlacement>(_placedPieces.Count + 1);
            foreach (var kvp in _placedPieces)
                list.Add(kvp.Value);

            if (ActiveDrag != null && ActiveDrag.Source == DragSource.Board && ActiveDrag.OriginalBoardPlacement.HasValue)
                list.Add(ActiveDrag.OriginalBoardPlacement.Value);

            list.Sort((a, b) => a.PieceId.CompareTo(b.PieceId));
            return new SessionSnapshot(Level.LevelId, list, MoveCount, HintUsedCount, ElapsedSeconds, UndoCount);
        }

        public bool TryRestoreSnapshot(SessionSnapshot snapshot)
        {
            if (snapshot == null || snapshot.LevelId != Level.LevelId) return false;
            if (IsDragging) CancelDrag();

            // Validate every single placement cleanly before mutating live session
            ulong testOcc = 0UL;
            var validated = new Dictionary<int, PiecePlacement>(snapshot.Placements.Count);

            for (int i = 0; i < snapshot.Placements.Count; i++)
            {
                var p = snapshot.Placements[i];
                if (validated.ContainsKey(p.PieceId)) return false;

                var eval = PackingRules.EvaluatePlacement(Level, testOcc, p.PieceId, p.Origin, p.Rotation);
                if (!eval.IsValid) return false;

                var cleanPlacement = new PiecePlacement(p.PieceId, eval.Origin, eval.Rotation, eval.BoardMask);
                validated[p.PieceId] = cleanPlacement;
                testOcc |= eval.BoardMask;
            }

            _placedPieces.Clear();
            foreach (var kvp in validated)
                _placedPieces[kvp.Key] = kvp.Value;

            OccupancyMask = testOcc;
            _history.Clear();
            MoveCount = snapshot.MoveCount;
            UndoCount = snapshot.UndoCount;
            HintUsedCount = snapshot.HintUsedCount;
            ElapsedSeconds = snapshot.ElapsedSeconds;
            IsWon = PackingRules.IsWin(Level, OccupancyMask, _placedPieces.Count);

            OnSessionReset?.Invoke();
            OnUndoRedoChanged?.Invoke();
            OnBoardChanged?.Invoke();
            return true;
        }

        void IBoardMutator.InternalApplyPlacement(PiecePlacement placement)
        {
            if (_placedPieces.TryGetValue(placement.PieceId, out var existing))
            {
                OccupancyMask &= ~existing.BoardMask;
            }
            _placedPieces[placement.PieceId] = placement;
            OccupancyMask |= placement.BoardMask;
            OnPiecePlaced?.Invoke(placement);
        }

        void IBoardMutator.InternalRemovePlacement(int pieceId, int restoreTrayRotation)
        {
            if (_placedPieces.TryGetValue(pieceId, out var existing))
            {
                OccupancyMask &= ~existing.BoardMask;
                _placedPieces.Remove(pieceId);
            }
            _trayRotations[pieceId] = ((restoreTrayRotation % 4) + 4) % 4;
            OnPieceRemoved?.Invoke(pieceId);
            OnTrayPieceRotated?.Invoke(pieceId, _trayRotations[pieceId]);
        }

        private void NotifyStateAfterMutation()
        {
            OnUndoRedoChanged?.Invoke();
            OnBoardChanged?.Invoke();

            if (!IsWon && PackingRules.IsWin(Level, OccupancyMask, _placedPieces.Count))
            {
                IsWon = true;
                OnLevelWon?.Invoke();
            }
        }
    }
}
