using System.Collections.Generic;
using Bento.Core.Math;
using Bento.Core.Model;

namespace Bento.Core.Rules
{
    public sealed class LevelValidationResult
    {
        public bool IsValid => Errors.Count == 0;
        public List<string> Errors { get; } = new List<string>();
    }

    public static class LevelValidator
    {
        public static LevelValidationResult Validate(LevelData level, bool requireWitness = true)
        {
            var res = new LevelValidationResult();
            if (level == null)
            {
                res.Errors.Add("LevelData is null.");
                return res;
            }

            if (string.IsNullOrWhiteSpace(level.LevelId))
                res.Errors.Add("LevelId is empty.");

            if (!GridMask.IsValidBoardSize(level.Width, level.Height))
                res.Errors.Add($"Board size {level.Width}x{level.Height} is invalid (must be >=2x2 and area <= 64).");

            if (level.UsableMask == 0UL)
                res.Errors.Add("UsableMask is empty (all cells blocked).");

            if (level.Pieces == null || level.Pieces.Count == 0)
            {
                res.Errors.Add("Level has no pieces.");
                return res;
            }

            var seenPieceIds = new HashSet<int>();
            int totalPieceCells = 0;

            for (int i = 0; i < level.Pieces.Count; i++)
            {
                var p = level.Pieces[i];
                if (p == null)
                {
                    res.Errors.Add($"Piece at index {i} is null.");
                    continue;
                }

                if (!seenPieceIds.Add(p.PieceId))
                    res.Errors.Add($"Duplicate PieceId {p.PieceId}.");

                if (p.Shape == null || p.Shape.CellCount <= 0)
                {
                    res.Errors.Add($"Piece {p.PieceId} has empty shape.");
                    continue;
                }

                if (!p.Shape.Is4Connected())
                    res.Errors.Add($"Piece {p.PieceId} is not 4-connected.");

                totalPieceCells += p.Shape.CellCount;
            }

            if (totalPieceCells != level.UsableCellCount)
                res.Errors.Add($"Sum of piece cells ({totalPieceCells}) != UsableCellCount ({level.UsableCellCount}).");

            if (requireWitness)
            {
                ValidateWitness(level, res);
            }

            return res;
        }

        public static bool ValidateWitness(LevelData level, LevelValidationResult res = null)
        {
            res ??= new LevelValidationResult();
            if (level.Witness == null || level.Witness.Placements == null || level.Witness.Placements.Count == 0)
            {
                res.Errors.Add("Level witness is missing.");
                return false;
            }

            if (level.Witness.Placements.Count != level.Pieces.Count)
            {
                res.Errors.Add($"Witness placement count ({level.Witness.Placements.Count}) != piece count ({level.Pieces.Count}).");
                return false;
            }

            ulong occupancy = 0UL;
            var usedPieces = new HashSet<int>();

            for (int i = 0; i < level.Witness.Placements.Count; i++)
            {
                var pl = level.Witness.Placements[i];
                if (!usedPieces.Add(pl.PieceId))
                {
                    res.Errors.Add($"Witness uses duplicate PieceId {pl.PieceId}.");
                    return false;
                }

                var eval = PackingRules.EvaluatePlacement(level, occupancy, pl.PieceId, pl.Origin, pl.Rotation);
                if (!eval.IsValid)
                {
                    res.Errors.Add($"Witness placement for Piece {pl.PieceId} at {pl.Origin} rot {pl.Rotation} is invalid: {eval.InvalidReason}.");
                    return false;
                }

                occupancy |= eval.BoardMask;
            }

            if (!PackingRules.IsWin(level, occupancy, usedPieces.Count))
            {
                res.Errors.Add($"Witness replay does not match UsableMask (occupancy=0x{occupancy:X}, usable=0x{level.UsableMask:X}).");
                return false;
            }

            return true;
        }
    }
}
