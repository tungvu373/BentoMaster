using System;
using System.Collections.Generic;
using Bento.Core.Math;

namespace Bento.Core.Model
{
    public sealed class PolyominoRotation
    {
        public int RotationSteps { get; }
        public IReadOnlyList<Int2> Cells { get; }
        public int Width { get; }
        public int Height { get; }

        public PolyominoRotation(int rotationSteps, Int2[] sortedNormalizedCells, int width, int height)
        {
            RotationSteps = rotationSteps;
            Cells = sortedNormalizedCells;
            Width = width;
            Height = height;
        }

        public bool HasCell(int x, int y)
        {
            for (int i = 0; i < Cells.Count; i++)
            {
                if (Cells[i].X == x && Cells[i].Y == y) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Immutable normalized 4-connected polyomino.
    /// Supports 90-degree clockwise rotations ONLY (NO reflection / mirroring!).
    /// </summary>
    public sealed class Polyomino
    {
        private readonly PolyominoRotation[] _rotations;
        private readonly int[] _distinctRotationIndices;

        public int CellCount { get; }
        public ulong CanonicalHash { get; }
        public string CanonicalKey { get; }
        public IReadOnlyList<int> DistinctRotationIndices => _distinctRotationIndices;
        public int DistinctRotationCount => _distinctRotationIndices.Length;

        public PolyominoRotation BaseRotation => _rotations[0];

        public Polyomino(IEnumerable<Int2> rawCells)
        {
            if (rawCells == null) throw new ArgumentNullException(nameof(rawCells));

            var unique = new HashSet<Int2>(rawCells);
            if (unique.Count == 0)
                throw new ArgumentException("Polyomino must have at least 1 cell.");

            var normalized0 = NormalizeAndSort(unique, out int w0, out int h0);
            CellCount = normalized0.Length;

            _rotations = new PolyominoRotation[4];
            _rotations[0] = new PolyominoRotation(0, normalized0, w0, h0);

            var seenKeys = new HashSet<string>();
            var distinctList = new List<int>(4);
            string bestKey = null;

            for (int r = 0; r < 4; r++)
            {
                if (r > 0)
                {
                    var rotated = new Int2[CellCount];
                    for (int i = 0; i < CellCount; i++)
                        rotated[i] = normalized0[i].RotateCW(r);
                    var normR = NormalizeAndSort(rotated, out int wr, out int hr);
                    _rotations[r] = new PolyominoRotation(r, normR, wr, hr);
                }

                string key = BuildCellKey(_rotations[r].Cells);
                if (seenKeys.Add(key))
                    distinctList.Add(r);

                if (bestKey == null || string.CompareOrdinal(key, bestKey) < 0)
                    bestKey = key;
            }

            _distinctRotationIndices = distinctList.ToArray();
            CanonicalKey = bestKey;
            CanonicalHash = ComputeFnv1a64(bestKey);
        }

        public PolyominoRotation GetRotation(int rotationSteps)
        {
            int idx = ((rotationSteps % 4) + 4) % 4;
            return _rotations[idx];
        }

        public bool Is4Connected()
        {
            var cells = _rotations[0].Cells;
            if (cells.Count <= 1) return cells.Count == 1;

            var set = new HashSet<Int2>(cells);
            var visited = new HashSet<Int2>();
            var queue = new Queue<Int2>();
            queue.Enqueue(cells[0]);
            visited.Add(cells[0]);

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    var nxt = cur + Int2.Cardinal4[d];
                    if (set.Contains(nxt) && visited.Add(nxt))
                        queue.Enqueue(nxt);
                }
            }

            return visited.Count == cells.Count;
        }

        public bool TryBuildBoardMask(int rotationSteps, Int2 origin, int boardWidth, int boardHeight, out ulong boardMask)
        {
            boardMask = 0UL;
            var rot = GetRotation(rotationSteps);
            if (origin.X < 0 || origin.Y < 0 || origin.X + rot.Width > boardWidth || origin.Y + rot.Height > boardHeight)
                return false;

            ulong mask = 0UL;
            var cells = rot.Cells;
            for (int i = 0; i < cells.Count; i++)
            {
                int gx = origin.X + cells[i].X;
                int gy = origin.Y + cells[i].Y;
                mask |= BitMath.BitAt(gx, gy, boardWidth);
            }
            boardMask = mask;
            return true;
        }

        public static Int2[] NormalizeAndSort(IEnumerable<Int2> cells, out int width, out int height)
        {
            int minX = int.MaxValue, minY = int.MaxValue;
            int maxX = int.MinValue, maxY = int.MinValue;
            var list = new List<Int2>();
            foreach (var c in cells)
            {
                list.Add(c);
                if (c.X < minX) minX = c.X;
                if (c.Y < minY) minY = c.Y;
                if (c.X > maxX) maxX = c.X;
                if (c.Y > maxY) maxY = c.Y;
            }

            var arr = new Int2[list.Count];
            for (int i = 0; i < list.Count; i++)
                arr[i] = new Int2(list[i].X - minX, list[i].Y - minY);

            Array.Sort(arr);
            width = maxX - minX + 1;
            height = maxY - minY + 1;
            return arr;
        }

        public static string BuildCellKey(IReadOnlyList<Int2> sortedCells)
        {
            var chars = new System.Text.StringBuilder(sortedCells.Count * 5);
            for (int i = 0; i < sortedCells.Count; i++)
            {
                if (i > 0) chars.Append(';');
                chars.Append(sortedCells[i].X).Append(',').Append(sortedCells[i].Y);
            }
            return chars.ToString();
        }

        public static ulong ComputeFnv1a64(string text)
        {
            const ulong offsetBasis = 14695981039346656037UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offsetBasis;
            for (int i = 0; i < text.Length; i++)
            {
                hash ^= text[i];
                hash *= prime;
            }
            return hash;
        }
    }
}
