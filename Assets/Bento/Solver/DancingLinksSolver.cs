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
    /// Knuth's Algorithm X with Dancing Links (DLX) implemented over a flat struct pool (zero GC during search).
    /// Supports identical-piece symmetry breaking matching BitmaskAlgorithmXSolver.
    /// </summary>
    public sealed class DancingLinksSolver : IExactCoverSolver
    {
        public string Name => "DancingLinks(DLX)";

        private struct DlxNode
        {
            public int L, R, U, D;
            public int Col;
            public int RowId;
            public int Size; // Used only by column header nodes
        }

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

            if (targetMask == 0UL && fixedIds.Count == totalPieces)
            {
                result.Status = SolveStatus.Unique;
                result.SolutionsFound = 1;
                result.FirstSolution = fixedList;
                result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                return result;
            }

            // Map free pieces and free cells to compact column indices [1 .. numCols]
            var pieceIdxToCol = new int[totalPieces];
            for (int i = 0; i < totalPieces; i++) pieceIdxToCol[i] = -1;

            int numCols = 0;
            int freePieceCount = 0;
            int freeCellSum = 0;
            for (int i = 0; i < totalPieces; i++)
            {
                if (!fixedIds.Contains(level.Pieces[i].PieceId))
                {
                    pieceIdxToCol[i] = ++numCols;
                    freePieceCount++;
                    freeCellSum += level.Pieces[i].Shape.CellCount;
                }
            }

            if (freeCellSum != BitMath.PopCount(targetMask))
            {
                result.Status = SolveStatus.NoSolution;
                result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                return result;
            }

            int boardBits = level.Width * level.Height;
            var cellBitToCol = new int[boardBits];
            for (int b = 0; b < boardBits; b++) cellBitToCol[b] = -1;

            ulong cellScan = targetMask;
            while (cellScan != 0UL)
            {
                int b = BitMath.TrailingZeroCount(cellScan);
                cellScan &= cellScan - 1UL;
                cellBitToCol[b] = ++numCols;
            }

            var rows = PlacementEnumerator.Enumerate(level, fixedOcc, fixedIds);

            // Count exact nodes needed: 1 root + numCols headers + sum(1 + popcount(row.BoardMask))
            int totalNodes = 1 + numCols;
            for (int r = 0; r < rows.Count; r++)
                totalNodes += 1 + BitMath.PopCount(rows[r].BoardMask);

            var nodes = new DlxNode[totalNodes];

            // Initialize root (0) and column headers (1 .. numCols)
            nodes[0].L = numCols;
            nodes[0].R = 1;
            nodes[0].U = 0;
            nodes[0].D = 0;
            nodes[0].Col = 0;
            nodes[0].RowId = -1;

            for (int c = 1; c <= numCols; c++)
            {
                nodes[c].L = c - 1;
                nodes[c].R = (c == numCols) ? 0 : c + 1;
                nodes[c].U = c;
                nodes[c].D = c;
                nodes[c].Col = c;
                nodes[c].RowId = -1;
                nodes[c].Size = 0;
            }

            int nextNode = numCols + 1;
            var rowColsBuf = new int[65];

            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                int k = 0;
                rowColsBuf[k++] = pieceIdxToCol[row.PieceIndex];

                ulong m = row.BoardMask;
                while (m != 0UL)
                {
                    int b = BitMath.TrailingZeroCount(m);
                    m &= m - 1UL;
                    rowColsBuf[k++] = cellBitToCol[b];
                }

                int firstInRow = nextNode;
                for (int i = 0; i < k; i++)
                {
                    int col = rowColsBuf[i];
                    int cur = nextNode++;

                    // Vertical insertion at bottom of column (above header)
                    int bottom = nodes[col].U;
                    nodes[cur].U = bottom;
                    nodes[cur].D = col;
                    nodes[bottom].D = cur;
                    nodes[col].U = cur;
                    nodes[cur].Col = col;
                    nodes[cur].RowId = r;
                    nodes[col].Size++;

                    // Horizontal circular link
                    nodes[cur].L = (i == 0) ? (firstInRow + k - 1) : (cur - 1);
                    nodes[cur].R = (i == k - 1) ? firstInRow : (cur + 1);
                }
            }

            // Symmetry chains over identical free pieces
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

            var chosenStack = new PiecePlacement[freePieceCount];
            int solLimit = System.Math.Max(1, options.SolutionLimit);
            long nodeLimit = options.NodeLimit > 0 ? options.NodeLimit : long.MaxValue;
            int timeBudgetMs = options.TimeBudgetMs > 0 ? options.TimeBudgetMs : int.MaxValue;
            bool aborted = false;

            void Cover(int col)
            {
                nodes[nodes[col].R].L = nodes[col].L;
                nodes[nodes[col].L].R = nodes[col].R;

                for (int i = nodes[col].D; i != col; i = nodes[i].D)
                {
                    for (int j = nodes[i].R; j != i; j = nodes[j].R)
                    {
                        nodes[nodes[j].D].U = nodes[j].U;
                        nodes[nodes[j].U].D = nodes[j].D;
                        nodes[nodes[j].Col].Size--;
                    }
                }
            }

            void Uncover(int col)
            {
                for (int i = nodes[col].U; i != col; i = nodes[i].U)
                {
                    for (int j = nodes[i].L; j != i; j = nodes[j].L)
                    {
                        nodes[nodes[j].Col].Size++;
                        nodes[nodes[j].D].U = j;
                        nodes[nodes[j].U].D = j;
                    }
                }

                nodes[nodes[col].R].L = col;
                nodes[nodes[col].L].R = col;
            }

            void Search(int depth)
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

                if (nodes[0].R == 0)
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
                    return;
                }

                // MRV column selection
                int bestCol = -1;
                int bestSize = int.MaxValue;
                for (int c = nodes[0].R; c != 0; c = nodes[c].R)
                {
                    int sz = nodes[c].Size;
                    if (sz == 0)
                    {
                        result.Backtracks++;
                        return;
                    }
                    if (sz < bestSize)
                    {
                        bestSize = sz;
                        bestCol = c;
                        if (bestSize == 1) break;
                    }
                }

                Cover(bestCol);

                for (int rNode = nodes[bestCol].D; rNode != bestCol; rNode = nodes[rNode].D)
                {
                    var row = rows[nodes[rNode].RowId];
                    int pi = row.PieceIndex;

                    // Symmetry breaking check
                    int prev = symPrev[pi];
                    if (prev >= 0 && placedMinBit[prev] >= 0 && row.MinCellBit <= placedMinBit[prev])
                        continue;
                    int next = symNext[pi];
                    if (next >= 0 && placedMinBit[next] >= 0 && row.MinCellBit >= placedMinBit[next])
                        continue;

                    placedMinBit[pi] = row.MinCellBit;
                    chosenStack[depth] = new PiecePlacement(row.PieceId, row.Origin, row.Rotation, row.BoardMask);

                    for (int j = nodes[rNode].R; j != rNode; j = nodes[j].R)
                        Cover(nodes[j].Col);

                    Search(depth + 1);

                    for (int j = nodes[rNode].L; j != rNode; j = nodes[j].L)
                        Uncover(nodes[j].Col);

                    placedMinBit[pi] = -1;
                    if (aborted || result.SolutionsFound >= solLimit) break;
                }

                Uncover(bestCol);
                result.Backtracks++;
            }

            Search(0);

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
    }
}
