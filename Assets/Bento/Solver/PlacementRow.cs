using Bento.Core.Math;

namespace Bento.Solver
{
    public readonly struct PlacementRow
    {
        public readonly int RowId;
        public readonly int PieceIndex;
        public readonly int PieceId;
        public readonly Int2 Origin;
        public readonly int Rotation;
        public readonly ulong BoardMask;
        public readonly int MinCellBit;

        public PlacementRow(int rowId, int pieceIndex, int pieceId, Int2 origin, int rotation, ulong boardMask)
        {
            RowId = rowId;
            PieceIndex = pieceIndex;
            PieceId = pieceId;
            Origin = origin;
            Rotation = rotation;
            BoardMask = boardMask;
            MinCellBit = BitMath.TrailingZeroCount(boardMask);
        }
    }
}
