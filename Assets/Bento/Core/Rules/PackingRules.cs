using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;

namespace Bento.Core.Rules
{
    public static class PackingRules
    {
        public static PlacementPreview EvaluatePlacement(
            LevelData level,
            ulong currentOccupancyMask,
            int pieceId,
            Int2 origin,
            int rotation)
        {
            if (level == null || !level.TryGetPiece(pieceId, out var piece))
                return new PlacementPreview(pieceId, origin, rotation, 0UL, false, PlacementInvalidReason.PieceNotFound);

            int normRot = ((rotation % 4) + 4) % 4;
            if (!piece.Shape.TryBuildBoardMask(normRot, origin, level.Width, level.Height, out ulong mask))
                return new PlacementPreview(pieceId, origin, normRot, 0UL, false, PlacementInvalidReason.OutOfBounds);

            if ((mask & level.BlockedMask) != 0UL)
                return new PlacementPreview(pieceId, origin, normRot, mask, false, PlacementInvalidReason.HitsBlockedCell);

            if ((mask & currentOccupancyMask) != 0UL)
                return new PlacementPreview(pieceId, origin, normRot, mask, false, PlacementInvalidReason.OverlapsPiece);

            return new PlacementPreview(pieceId, origin, normRot, mask, true, PlacementInvalidReason.None);
        }

        public static bool CanPlace(LevelData level, ulong currentOccupancyMask, int pieceId, Int2 origin, int rotation, out ulong boardMask)
        {
            var preview = EvaluatePlacement(level, currentOccupancyMask, pieceId, origin, rotation);
            boardMask = preview.BoardMask;
            return preview.IsValid;
        }

        public static bool IsWin(LevelData level, ulong occupancyMask, int placedPieceCount)
        {
            if (level == null) return false;
            return occupancyMask == level.UsableMask && placedPieceCount == level.Pieces.Count;
        }

        /// <summary>
        /// Probes +90, +180, +270 CW rotations (skipping symmetric duplicates) around the current origin,
        /// with optional +/-1 wall-kick offsets to feel forgiving on mobile touchscreens.
        /// </summary>
        public static bool TryFindNextValidRotationOnBoard(
            LevelData level,
            ulong occupancyWithoutPiece,
            PiecePlacement current,
            bool allowWallKick,
            out PiecePlacement nextPlacement)
        {
            nextPlacement = current;
            if (level == null || !level.TryGetPiece(current.PieceId, out var piece))
                return false;

            if (piece.Shape.DistinctRotationCount <= 1)
                return false;

            var oldRotShape = piece.Shape.GetRotation(current.Rotation);
            Int2[] kicks = allowWallKick
                ? new[]
                {
                    Int2.Zero,
                    Int2.Left, Int2.Right, Int2.Down, Int2.Up,
                    new Int2(-1, -1), new Int2(1, -1), new Int2(-1, 1), new Int2(1, 1)
                }
                : new[] { Int2.Zero };

            for (int step = 1; step <= 3; step++)
            {
                int candidateRot = (current.Rotation + step) % 4;
                var newRotShape = piece.Shape.GetRotation(candidateRot);

                // Compute center-preserving base offset first
                int dxCenter = (oldRotShape.Width - newRotShape.Width) / 2;
                int dyCenter = (oldRotShape.Height - newRotShape.Height) / 2;
                var preferredOrigin = new Int2(current.Origin.X + dxCenter, current.Origin.Y + dyCenter);

                // Check preferred origin first, then exact current origin, then kicks
                var tried = new HashSet<Int2>();

                if (tried.Add(preferredOrigin) &&
                    CanPlace(level, occupancyWithoutPiece, current.PieceId, preferredOrigin, candidateRot, out ulong prefMask))
                {
                    nextPlacement = new PiecePlacement(current.PieceId, preferredOrigin, candidateRot, prefMask);
                    return true;
                }

                for (int k = 0; k < kicks.Length; k++)
                {
                    var testOrigin = current.Origin + kicks[k];
                    if (!tried.Add(testOrigin)) continue;
                    if (CanPlace(level, occupancyWithoutPiece, current.PieceId, testOrigin, candidateRot, out ulong mask))
                    {
                        nextPlacement = new PiecePlacement(current.PieceId, testOrigin, candidateRot, mask);
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
