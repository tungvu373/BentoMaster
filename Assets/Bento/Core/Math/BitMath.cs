using System;

namespace Bento.Core.Math
{
    public static class BitMath
    {
        private static readonly int[] DeBruijn64 =
        {
            0,  1,  2, 53,  3,  7, 54, 27,
            4, 38, 41,  8, 34, 55, 48, 28,
            62,  5, 39, 46, 44, 42, 22,  9,
            24, 35, 59, 56, 49, 18, 29, 11,
            63, 52,  6, 26, 37, 40, 33, 47,
            61, 45, 43, 21, 23, 58, 17, 10,
            51, 25, 36, 32, 60, 20, 57, 16,
            50, 31, 19, 15, 30, 14, 13, 12
        };

        /// <summary>
        /// Portable 64-bit SWAR popcount. Safe on all .NET Standard 2.1 / IL2CPP targets.
        /// </summary>
        public static int PopCount(ulong v)
        {
            v -= (v >> 1) & 0x5555555555555555UL;
            v = (v & 0x3333333333333333UL) + ((v >> 2) & 0x3333333333333333UL);
            v = (v + (v >> 4)) & 0x0F0F0F0F0F0F0F0FUL;
            return (int)((v * 0x0101010101010101UL) >> 56);
        }

        /// <summary>
        /// Portable 64-bit trailing zero count. Returns 64 when value == 0.
        /// </summary>
        public static int TrailingZeroCount(ulong v)
        {
            if (v == 0UL) return 64;
            ulong lsb = v & (0UL - v);
            int idx = (int)((lsb * 0x022FDD63CC95386DUL) >> 58);
            return DeBruijn64[idx];
        }

        /// <summary>
        /// Returns a mask with the lowest <paramref name="bitCount"/> bits set.
        /// Explicitly guards against bitCount == 64 (1UL &lt;&lt; 64 wraparound).
        /// </summary>
        public static ulong FullMask(int bitCount)
        {
            if (bitCount <= 0) return 0UL;
            if (bitCount >= 64) return ulong.MaxValue;
            return (1UL << bitCount) - 1UL;
        }

        public static int CellIndex(int x, int y, int width) => y * width + x;

        public static ulong BitAt(int x, int y, int width) => 1UL << (y * width + x);

        public static Int2 IndexToInt2(int index, int width) => new Int2(index % width, index / width);

        /// <summary>
        /// Mask of all board cells except column x == 0 (used to prevent left-shift horizontal wrap).
        /// </summary>
        public static ulong BuildNotLeftColMask(int width, int height)
        {
            ulong mask = 0UL;
            for (int y = 0; y < height; y++)
            {
                for (int x = 1; x < width; x++)
                {
                    mask |= 1UL << (y * width + x);
                }
            }
            return mask;
        }

        /// <summary>
        /// Mask of all board cells except column x == width - 1 (used to prevent right-shift horizontal wrap).
        /// </summary>
        public static ulong BuildNotRightColMask(int width, int height)
        {
            ulong mask = 0UL;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width - 1; x++)
                {
                    mask |= 1UL << (y * width + x);
                }
            }
            return mask;
        }
    }
}
