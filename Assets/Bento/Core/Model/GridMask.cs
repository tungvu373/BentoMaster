using System;
using System.Collections.Generic;
using Bento.Core.Math;

namespace Bento.Core.Model
{
    public readonly struct GridMask : IEquatable<GridMask>
    {
        public readonly int Width;
        public readonly int Height;
        public readonly ulong Bits;

        public GridMask(int width, int height, ulong bits)
        {
            if (!IsValidBoardSize(width, height))
                throw new ArgumentOutOfRangeException($"Invalid board dimensions {width}x{height}. Must be >= 2x2 and area <= 64.");
            Width = width;
            Height = height;
            Bits = bits & BitMath.FullMask(width * height);
        }

        public static bool IsValidBoardSize(int width, int height)
        {
            return width >= 2 && height >= 2 && width * height <= 64;
        }

        public int Area => Width * Height;
        public int PopCount => BitMath.PopCount(Bits);
        public bool IsEmpty => Bits == 0UL;
        public ulong BoardFullMask => BitMath.FullMask(Width * Height);

        public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;
        public bool InBounds(Int2 p) => InBounds(p.X, p.Y);

        public bool HasBit(int x, int y)
        {
            if (!InBounds(x, y)) return false;
            return (Bits & BitMath.BitAt(x, y, Width)) != 0UL;
        }

        public bool HasBit(Int2 p) => HasBit(p.X, p.Y);

        public GridMask WithBit(int x, int y)
        {
            if (!InBounds(x, y)) return this;
            return new GridMask(Width, Height, Bits | BitMath.BitAt(x, y, Width));
        }

        public GridMask WithoutBit(int x, int y)
        {
            if (!InBounds(x, y)) return this;
            return new GridMask(Width, Height, Bits & ~BitMath.BitAt(x, y, Width));
        }

        public static GridMask FromCells(int width, int height, IEnumerable<Int2> cells)
        {
            ulong bits = 0UL;
            if (cells != null)
            {
                foreach (var c in cells)
                {
                    if (c.X >= 0 && c.X < width && c.Y >= 0 && c.Y < height)
                        bits |= BitMath.BitAt(c.X, c.Y, width);
                }
            }
            return new GridMask(width, height, bits);
        }

        public List<Int2> ToCellList()
        {
            var result = new List<Int2>(PopCount);
            ulong rem = Bits;
            while (rem != 0UL)
            {
                int idx = BitMath.TrailingZeroCount(rem);
                result.Add(BitMath.IndexToInt2(idx, Width));
                rem &= rem - 1UL;
            }
            return result;
        }

        public bool Is4Connected()
        {
            if (Bits == 0UL) return false;
            int firstBit = BitMath.TrailingZeroCount(Bits);
            ulong visited = 1UL << firstBit;
            ulong frontier = visited;
            ulong notLeft = BitMath.BuildNotLeftColMask(Width, Height);
            ulong notRight = BitMath.BuildNotRightColMask(Width, Height);
            ulong full = BoardFullMask;

            while (frontier != 0UL)
            {
                ulong expand = 0UL;
                expand |= (frontier & notRight) << 1;
                expand |= (frontier & notLeft) >> 1;
                expand |= (frontier << Width) & full;
                expand |= frontier >> Width;
                frontier = (expand & Bits) & ~visited;
                visited |= frontier;
            }
            return visited == Bits;
        }

        public bool Equals(GridMask other) => Width == other.Width && Height == other.Height && Bits == other.Bits;
        public override bool Equals(object obj) => obj is GridMask other && Equals(other);
        public override int GetHashCode() => unchecked(((Width * 397 ^ Height) * 397) ^ Bits.GetHashCode());
        public static bool operator ==(GridMask a, GridMask b) => a.Equals(b);
        public static bool operator !=(GridMask a, GridMask b) => !a.Equals(b);
    }
}
