using System.Collections.Generic;
using System.Collections.Generic;
using Bento.Core.Math;

namespace Bento.Generation
{
    public static class BitboardFloodFill
    {
        public static ulong ExpandCardinal(ulong sourceMask, int width, int height, ulong notLeftCol, ulong notRightCol, ulong fullMask)
        {
            ulong expand = 0UL;
            expand |= (sourceMask & notRightCol) << 1;
            expand |= (sourceMask & notLeftCol) >> 1;
            expand |= (sourceMask << width) & fullMask;
            expand |= sourceMask >> width;
            return expand;
        }

        public static List<ulong> GetConnectedComponents(ulong regionMask, int width, int height)
        {
            var components = new List<ulong>();
            if (regionMask == 0UL) return components;

            ulong notLeft = BitMath.BuildNotLeftColMask(width, height);
            ulong notRight = BitMath.BuildNotRightColMask(width, height);
            ulong full = BitMath.FullMask(width * height);
            ulong unvisited = regionMask;

            while (unvisited != 0UL)
            {
                int seedBit = BitMath.TrailingZeroCount(unvisited);
                ulong comp = 1UL << seedBit;
                ulong frontier = comp;

                while (frontier != 0UL)
                {
                    ulong expanded = ExpandCardinal(frontier, width, height, notLeft, notRight, full);
                    frontier = (expanded & unvisited) & ~comp;
                    comp |= frontier;
                }

                components.Add(comp);
                unvisited &= ~comp;
            }

            return components;
        }

        /// <summary>
        /// Checks whether any connected component of <paramref name="remainingMask"/> has strictly fewer than
        /// <paramref name="minPieceSize"/> cells (impossible to partition cleanly).
        /// </summary>
        public static bool HasUnpartitionableIsland(ulong remainingMask, int width, int height, int minPieceSize)
        {
            if (remainingMask == 0UL) return false;
            if (minPieceSize <= 1) return false;

            ulong notLeft = BitMath.BuildNotLeftColMask(width, height);
            ulong notRight = BitMath.BuildNotRightColMask(width, height);
            ulong full = BitMath.FullMask(width * height);
            ulong unvisited = remainingMask;

            while (unvisited != 0UL)
            {
                int seedBit = BitMath.TrailingZeroCount(unvisited);
                ulong comp = 1UL << seedBit;
                ulong frontier = comp;

                while (frontier != 0UL)
                {
                    ulong expanded = ExpandCardinal(frontier, width, height, notLeft, notRight, full);
                    frontier = (expanded & unvisited) & ~comp;
                    comp |= frontier;
                }

                int count = BitMath.PopCount(comp);
                if (count < minPieceSize)
                    return true;

                unvisited &= ~comp;
            }

            return false;
        }

        public static int CountNeighborsInMask(int bitIndex, ulong regionMask, int width, int height, ulong notLeftCol, ulong notRightCol, ulong fullMask)
        {
            ulong bit = 1UL << bitIndex;
            ulong neighbors = ExpandCardinal(bit, width, height, notLeftCol, notRightCol, fullMask) & regionMask;
            return BitMath.PopCount(neighbors);
        }
    }
}
