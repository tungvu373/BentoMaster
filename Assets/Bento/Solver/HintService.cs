using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Bento.Core.Model;

namespace Bento.Solver
{
    public enum HintActionKind
    {
        None = 0,
        PlacePiece = 1,
        RemoveSingleDeadEnd = 2,
        ResetConflictingPieces = 3,
        SolverTimedOut = 4
    }

    public sealed class HintResult
    {
        public HintActionKind Kind { get; set; }
        public PiecePlacement? SuggestedPlacement { get; set; }
        public int? PieceIdToRemove { get; set; }
        public List<int> ConflictingPieceIds { get; set; } = new List<int>();
        public string Reason { get; set; } = "";
    }

    public sealed class HintService
    {
        private readonly IExactCoverSolver _solver;

        public HintService(IExactCoverSolver solver = null)
        {
            _solver = solver ?? new BitmaskAlgorithmXSolver();
        }

        public Task<HintResult> ComputeHintAsync(LevelData level, SessionSnapshot snapshot, int timeBudgetMs = 400, CancellationToken ct = default)
        {
            return Task.Run(() => ComputeHint(level, snapshot, timeBudgetMs, ct), ct);
        }

        public HintResult ComputeHint(LevelData level, SessionSnapshot snapshot, int timeBudgetMs = 400, CancellationToken ct = default)
        {
            if (level == null)
                return new HintResult { Kind = HintActionKind.None, Reason = "No active level." };

            var placed = snapshot?.Placements ?? Array.Empty<PiecePlacement>();
            var placedIds = new HashSet<int>();
            for (int i = 0; i < placed.Count; i++) placedIds.Add(placed[i].PieceId);

            if (placedIds.Count >= level.Pieces.Count)
                return new HintResult { Kind = HintActionKind.None, Reason = "Board already complete." };

            // 1. Solve from current committed board state (symmetry breaking OFF because player fixed pieces)
            var directSolve = _solver.Solve(level, SolverOptions.ForHint(placed, timeBudgetMs), ct);
            if (directSolve.SolutionsFound >= 1 && directSolve.FirstSolution.Count > 0)
            {
                var best = PickBestUnplacedPiece(level, directSolve.FirstSolution, placedIds);
                if (best.HasValue)
                {
                    return new HintResult
                    {
                        Kind = HintActionKind.PlacePiece,
                        SuggestedPlacement = best.Value,
                        Reason = "Direct continuation from current board."
                    };
                }
            }

            if (directSolve.Status == SolveStatus.Unknown && ct.IsCancellationRequested)
            {
                return new HintResult { Kind = HintActionKind.SolverTimedOut, Reason = "Cancelled." };
            }

            // 2. Player reached a dead end! Probe removing a single non-locked placed piece
            int perProbeBudget = System.Math.Max(60, timeBudgetMs / System.Math.Max(1, placed.Count));
            for (int i = placed.Count - 1; i >= 0; i--)
            {
                if (ct.IsCancellationRequested)
                    return new HintResult { Kind = HintActionKind.SolverTimedOut, Reason = "Cancelled." };

                var candidateRemove = placed[i];
                if (level.TryGetPiece(candidateRemove.PieceId, out var def) && def.IsLocked)
                    continue;

                var reduced = new List<PiecePlacement>(placed.Count - 1);
                var reducedIds = new HashSet<int>();
                for (int j = 0; j < placed.Count; j++)
                {
                    if (j == i) continue;
                    reduced.Add(placed[j]);
                    reducedIds.Add(placed[j].PieceId);
                }

                var probe = _solver.Solve(level, SolverOptions.ForHint(reduced, perProbeBudget), ct);
                if (probe.SolutionsFound >= 1)
                {
                    PiecePlacement? corrected = null;
                    for (int s = 0; s < probe.FirstSolution.Count; s++)
                    {
                        if (probe.FirstSolution[s].PieceId == candidateRemove.PieceId)
                        {
                            corrected = probe.FirstSolution[s];
                            break;
                        }
                    }

                    return new HintResult
                    {
                        Kind = HintActionKind.RemoveSingleDeadEnd,
                        PieceIdToRemove = candidateRemove.PieceId,
                        SuggestedPlacement = corrected,
                        ConflictingPieceIds = new List<int> { candidateRemove.PieceId },
                        Reason = $"Piece #{candidateRemove.PieceId} is blocking all remaining solutions."
                    };
                }
            }

            // 3. Multiple pieces conflict with the witness -> identify pieces differing from witness
            var witnessMap = new Dictionary<int, PiecePlacement>();
            if (level.Witness != null)
            {
                for (int i = 0; i < level.Witness.Placements.Count; i++)
                    witnessMap[level.Witness.Placements[i].PieceId] = level.Witness.Placements[i];
            }

            var conflicts = new List<int>();
            for (int i = 0; i < placed.Count; i++)
            {
                var p = placed[i];
                if (!witnessMap.TryGetValue(p.PieceId, out var wp) || wp.BoardMask != p.BoardMask)
                    conflicts.Add(p.PieceId);
            }

            PiecePlacement? witnessHint = null;
            if (level.Witness != null && level.Witness.Placements.Count > 0)
                witnessHint = level.Witness.Placements[0];

            return new HintResult
            {
                Kind = HintActionKind.ResetConflictingPieces,
                ConflictingPieceIds = conflicts,
                SuggestedPlacement = witnessHint,
                Reason = "Multiple placed pieces conflict with valid solutions."
            };
        }

        private static PiecePlacement? PickBestUnplacedPiece(LevelData level, IReadOnlyList<PiecePlacement> solution, HashSet<int> placedIds)
        {
            PiecePlacement? best = null;
            int bestCells = -1;

            for (int i = 0; i < solution.Count; i++)
            {
                var pl = solution[i];
                if (placedIds.Contains(pl.PieceId)) continue;
                int cells = level.TryGetPiece(pl.PieceId, out var def) ? def.Shape.CellCount : 0;
                if (cells > bestCells)
                {
                    bestCells = cells;
                    best = pl;
                }
            }

            return best;
        }
    }
}
