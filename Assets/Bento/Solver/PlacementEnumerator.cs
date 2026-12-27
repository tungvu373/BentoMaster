using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;

namespace Bento.Solver
{
    public static class PlacementEnumerator
    {
        /// <summary>
        /// Enumerates all legal board placements for free (non-fixed) pieces using 90-degree CW rotations ONLY (no flip).
        /// </summary>
        public static List<PlacementRow> Enumerate(
            LevelData level,
            ulong forbiddenMask,
            HashSet<int> fixedPieceIds = null)
        {
            var rows = new List<PlacementRow>(256);
            if (level == null) return rows;

            ulong blockedOrOccupied = level.BlockedMask | forbiddenMask;
            int w = level.Width;
            int h = level.Height;
            int nextRowId = 0;

            for (int pi = 0; pi < level.Pieces.Count; pi++)
            {
                var piece = level.Pieces[pi];
                if (fixedPieceIds != null && fixedPieceIds.Contains(piece.PieceId))
                    continue;

                var distinctRots = piece.Shape.DistinctRotationIndices;
                for (int ri = 0; ri < distinctRots.Count; ri++)
                {
                    int rot = distinctRots[ri];
                    var rotShape = piece.Shape.GetRotation(rot);
                    int maxX = w - rotShape.Width;
                    int maxY = h - rotShape.Height;

                    for (int y = 0; y <= maxY; y++)
                    {
                        for (int x = 0; x <= maxX; x++)
                        {
                            var origin = new Int2(x, y);
                            if (!piece.Shape.TryBuildBoardMask(rot, origin, w, h, out ulong mask))
                                continue;
                            if ((mask & blockedOrOccupied) != 0UL)
                                continue;

                            rows.Add(new PlacementRow(nextRowId++, pi, piece.PieceId, origin, rot, mask));
                        }
                    }
                }
            }

            return rows;
        }
    }
}
