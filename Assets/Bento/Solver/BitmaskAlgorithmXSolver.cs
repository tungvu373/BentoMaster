using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Bento.Core.Math;
using Bento.Core.Model;
using Bento.Core.Rules;

namespace Bento.Solver
{
    /// <summary>
    /// Fast Bitmask Exact Cover solver (Algorithm X with MRV over both pieces and cells,
    /// plus identical-piece canonical symmetry breaking).
    /// </summary>
    public sealed class BitmaskAlgorithmXSolver : IExactCoverSolver
    {
        public string Name => "BitmaskAlgX";

        public SolveResult Solve(LevelData level, SolverOptions options = null, CancellationToken ct = default)
        {
            options ??= SolverOptions.DefaultUniqueness();
            var sw = Stopwatch.StartNew();
            var result = new SolveResult();

            if (level == null)
            {
                result.Status = SolveStatus.NoSolution;
                return result;
            }

            // Validate fixed placements (if any)
            ulong fixedOcc = 0UL;
            var fixedIds = new HashSet<int>();
            var fixedList = new List<PiecePlacement>();

            if (options.FixedPlacements != null)
            {
                for (int i = 0; i < options.FixedPlacements.Count; i++)
                {
                    var fp = options.FixedPlacements[i];
                    if (!fixedIds.Add(fp.PieceId))
                    {
                        result.Status = SolveStatus.NoSolution;
                        result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                        return result;
                    }
                    var eval = PackingRules.EvaluatePlacement(level, fixedOcc, fp.PieceId, fp.Origin, fp.Rotation);
                    if (!eval.IsValid)
                    {
                        result.Status = SolveStatus.NoSolution;
                        result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                        return result;
                    }
                    fixedOcc |= eval.BoardMask;
                    fixedList.Add(new PiecePlacement(fp.PieceId, eval.Origin, eval.Rotation, eval.BoardMask));
                }
            }

            ulong targetMask = level.UsableMask & ~fixedOcc;
            int totalPieces = level.Pieces.Count;

            // Already solved!
            if (targetMask == 0UL && fixedIds.Count == totalPieces)
            {
                result.Status = SolveStatus.Unique;
                result.SolutionsFound = 1;
                result.FirstSolution = fixedList;
                result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                return result;
            }

            // Collect free piece indices & check area invariant
            var freePieceIndices = new List<int>(totalPieces);
            int freeCellSum = 0;
            for (int i = 0; i < totalPieces; i++)
            {
                if (!fixedIds.Contains(level.Pieces[i].PieceId))
                {
                    freePieceIndices.Add(i);
                    freeCellSum += level.Pieces[i].Shape.CellCount;
                }
            }

            if (freeCellSum != BitMath.PopCount(targetMask))
            {
                result.Status = SolveStatus.NoSolution;
                result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                return result;
            }

            var rows = PlacementEnumerator.Enumerate(level, fixedOcc, fixedIds);
            int boardBits = level.Width * level.Height;

            // Index rows by PieceIndex and by BoardCellBit
            var rowsByPiece = new List<int>[totalPieces];
            for (int i = 0; i < totalPieces; i++) rowsByPiece[i] = new List<int>();

            var rowsByCell = new List<int>[boardBits];
            for (int c = 0; c < boardBits; c++) rowsByCell[c] = new List<int>();

            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                rowsByPiece[row.PieceIndex].Add(r);
                ulong m = row.BoardMask;
                while (m != 0UL)
                {
                    int b = BitMath.TrailingZeroCount(m);
                    m &= m - 1UL;
                    rowsByCell[b].Add(r);
                }
            }

            // Precompute symmetry chain over identical free pieces
            var symPrev = new int[totalPieces];
            var symNext = new int[totalPieces];
            for (int i = 0; i < totalPieces; i++) { symPrev[i] = -1; symNext[i] = -1; }

            if (options.EnableSymmetryBreaking && fixedIds.Count == 0)
            {
                var lastByHash = new Dictionary<ulong, int>();
                for (int i = 0; i < totalPieces; i++)
                {
                    ulong h = level.Pieces[i].Shape.CanonicalHash;
                    if (lastByHash.TryGetValue(h, out int prevIdx))
                    {
                        symPrev[i] = prevIdx;
                        symNext[prevIdx] = i;
                    }
                    lastByHash[h] = i;
                }
            }

            var placedMinBit = new int[totalPieces];
            for (int i = 0; i < totalPieces; i++) placedMinBit[i] = -1;

            var chosenStack = new PiecePlacement[freePieceIndices.Count];
            ulong initialFreePiecesMask = 0UL;
            for (int i = 0; i < freePieceIndices.Count; i++)
                initialFreePiecesMask |= 1UL << freePieceIndices[i];

            // Note: max 64 pieces fits in ulong (since board area <= 64 and each piece >= 1 cell)
            int solLimit = System.Math.Max(1, options.SolutionLimit);
            long nodeLimit = options.NodeLimit > 0 ? options.NodeLimit : long.MaxValue;
            int timeBudgetMs = options.TimeBudgetMs > 0 ? options.TimeBudgetMs : int.MaxValue;

            bool aborted = false;
            var candidateScratch = new List<int>[freePieceIndices.Count + 1];
            for (int d = 0; d < candidateScratch.Length; d++)
                candidateScratch[d] = new List<int>(64);

            void Search(ulong remCells, ulong remPieces, int depth)
            {
                if (aborted || result.SolutionsFound >= solLimit) return;

                if (depth > result.MaxDepth) result.MaxDepth = depth;
                result.NodesVisited++;

                if ((result.NodesVisited & 1023) == 0)
                {
                    if (ct.IsCancellationRequested || result.NodesVisited >= nodeLimit || sw.ElapsedMilliseconds >= timeBudgetMs)
                    {
                        aborted = true;
                        return;
                    }
                }

                if (remCells == 0UL)
                {
                    if (remPieces == 0UL)
                    {
                        result.SolutionsFound++;
                        if (result.SolutionsFound == 1)
                        {
                            var sol = new List<PiecePlacement>(fixedList.Count + depth);
                            sol.AddRange(fixedList);
                            for (int i = 0; i < depth; i++) sol.Add(chosenStack[i]);
                            sol.Sort((a, b) => a.PieceId.CompareTo(b.PieceId));
                            result.FirstSolution = sol;
                        }
                    }
                    return;
                }

                // MRV: choose best constraint (either a free piece or an uncovered cell) with fewest valid rows
                int bestCount = int.MaxValue;
                bool bestIsPiece = true;
                int bestTarget = -1;

                // Check free pieces
                ulong pScan = remPieces;
                while (pScan != 0UL)
                {
                    int pi = BitMath.TrailingZeroCount(pScan);
                    pScan &= pScan - 1UL;

                    int cnt = CountValidRowsForList(rowsByPiece[pi], rows, remCells, remPieces, symPrev, symNext, placedMinBit, bestCount);
                    if (cnt == 0)
                    {
                        result.Backtracks++;
                        return;
                    }
                    if (cnt < bestCount)
                    {
                        bestCount = cnt;
                        bestIsPiece = true;
                        bestTarget = pi;
                        if (bestCount == 1) break;
                    }
                }

                // Check uncovered cells (only if bestCount > 1)
                if (bestCount > 1)
                {
                    ulong cScan = remCells;
                    while (cScan != 0UL)
                    {
                        int ci = BitMath.TrailingZeroCount(cScan);
                        cScan &= cScan - 1UL;

                        int cnt = CountValidRowsForList(rowsByCell[ci], rows, remCells, remPieces, symPrev, symNext, placedMinBit, bestCount);
                        if (cnt == 0)
                        {
                            result.Backtracks++;
                            return;
                        }
                        if (cnt < bestCount)
                        {
                            bestCount = cnt;
                            bestIsPiece = false;
                            bestTarget = ci;
                            if (bestCount == 1) break;
                        }
                    }
                }

                if (bestTarget < 0)
                {
                    result.Backtracks++;
                    return;
                }

                var candidates = candidateScratch[depth];
                candidates.Clear();
                var sourceList = bestIsPiece ? rowsByPiece[bestTarget] : rowsByCell[bestTarget];
                CollectValidRows(sourceList, rows, remCells, remPieces, symPrev, symNext, placedMinBit, candidates);

                for (int i = 0; i < candidates.Count; i++)
                {
                    var row = rows[candidates[i]];
                    int pi = row.PieceIndex;

                    placedMinBit[pi] = row.MinCellBit;
                    chosenStack[depth] = new PiecePlacement(row.PieceId, row.Origin, row.Rotation, row.BoardMask);

                    Search(remCells & ~row.BoardMask, remPieces & ~(1UL << pi), depth + 1);

                    placedMinBit[pi] = -1;
                    if (aborted || result.SolutionsFound >= solLimit) return;
                }

                result.Backtracks++;
            }

            Search(targetMask, initialFreePiecesMask, 0);

            sw.Stop();
            result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
            result.HitBudgetLimit = aborted;

            if (result.SolutionsFound >= 2)
                result.Status = SolveStatus.Multiple;
            else if (aborted)
                result.Status = SolveStatus.Unknown;
            else if (result.SolutionsFound == 1)
                result.Status = SolveStatus.Unique;
            else
                result.Status = SolveStatus.NoSolution;

            return result;
        }

        private static bool IsRowValid(
            in PlacementRow row,
            ulong remCells,
            ulong remPieces,
            int[] symPrev,
            int[] symNext,
            int[] placedMinBit)
        {
            if ((remPieces & (1UL << row.PieceIndex)) == 0UL) return false;
            if ((row.BoardMask & remCells) != row.BoardMask) return false;

            int prev = symPrev[row.PieceIndex];
            if (prev >= 0 && placedMinBit[prev] >= 0 && row.MinCellBit <= placedMinBit[prev])
                return false;

            int next = symNext[row.PieceIndex];
            if (next >= 0 && placedMinBit[next] >= 0 && row.MinCellBit >= placedMinBit[next])
                return false;

            return true;
        }

        private static int CountValidRowsForList(
            List<int> list,
            List<PlacementRow> rows,
            ulong remCells,
            ulong remPieces,
            int[] symPrev,
            int[] symNext,
            int[] placedMinBit,
            int earlyExitThreshold)
        {
            int count = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (IsRowValid(rows[list[i]], remCells, remPieces, symPrev, symNext, placedMinBit))
                {
                    count++;
                    if (count >= earlyExitThreshold) return count;
                }
            }
            return count;
        }

        private static void CollectValidRows(
            List<int> list,
            List<PlacementRow> rows,
            ulong remCells,
            ulong remPieces,
            int[] symPrev,
            int[] symNext,
            int[] placedMinBit,
            List<int> output)
        {
            for (int i = 0; i < list.Count; i++)
            {
                int rowIdx = list[i];
                if (IsRowValid(rows[rowIdx], remCells, remPieces, symPrev, symNext, placedMinBit))
                    output.Add(rowIdx);
            }
        }
    }
}
