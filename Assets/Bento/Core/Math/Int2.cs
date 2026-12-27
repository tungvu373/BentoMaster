using System;

namespace Bento.Core.Math
{
    public readonly struct Int2 : IEquatable<Int2>, IComparable<Int2>
    {
        public readonly int X;
        public readonly int Y;

        public static readonly Int2 Zero = new Int2(0, 0);
        public static readonly Int2 One = new Int2(1, 1);
        public static readonly Int2 Right = new Int2(1, 0);
        public static readonly Int2 Left = new Int2(-1, 0);
        public static readonly Int2 Up = new Int2(0, 1);
        public static readonly Int2 Down = new Int2(0, -1);

        public static readonly Int2[] Cardinal4 = { Right, Left, Up, Down };

        public Int2(int x, int y)
        {
            X = x;
            Y = y;
        }

        /// <summary>
        /// Rotates (X, Y) clockwise by steps * 90 degrees around origin in right-handed 2D space (X right, Y up).
        /// Matches Unity Z = -90 * steps rotation.
        /// </summary>
        public Int2 RotateCW(int steps)
        {
            int s = ((steps % 4) + 4) % 4;
            switch (s)
            {
                case 0: return this;
                case 1: return new Int2(Y, -X);
                case 2: return new Int2(-X, -Y);
                case 3: return new Int2(-Y, X);
                default: return this;
            }
        }

        public static Int2 operator +(Int2 a, Int2 b) => new Int2(a.X + b.X, a.Y + b.Y);
        public static Int2 operator -(Int2 a, Int2 b) => new Int2(a.X - b.X, a.Y - b.Y);
        public static Int2 operator -(Int2 a) => new Int2(-a.X, -a.Y);
        public static bool operator ==(Int2 a, Int2 b) => a.X == b.X && a.Y == b.Y;
        public static bool operator !=(Int2 a, Int2 b) => !(a == b);

        public bool Equals(Int2 other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Int2 other && Equals(other);
        public override int GetHashCode() => unchecked((X * 397) ^ Y);

        public int CompareTo(Int2 other)
        {
            int yCmp = Y.CompareTo(other.Y);
            return yCmp != 0 ? yCmp : X.CompareTo(other.X);
        }

        public override string ToString() => $"({X},{Y})";
    }
}
