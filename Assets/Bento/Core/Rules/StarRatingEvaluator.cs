using System;

namespace Bento.Core.Rules
{
    public readonly struct StarRatingBreakdown
    {
        public readonly int Stars;
        public readonly int PieceCount;
        public readonly int TotalActions;
        public readonly int ExtraMoves;
        public readonly int HintsUsed;
        public readonly int ThreeStarMaxExtra;
        public readonly int TwoStarMaxExtra;

        public StarRatingBreakdown(
            int stars,
            int pieceCount,
            int totalActions,
            int extraMoves,
            int hintsUsed,
            int threeStarMaxExtra,
            int twoStarMaxExtra)
        {
            Stars = stars;
            PieceCount = pieceCount;
            TotalActions = totalActions;
            ExtraMoves = extraMoves;
            HintsUsed = hintsUsed;
            ThreeStarMaxExtra = threeStarMaxExtra;
            TwoStarMaxExtra = twoStarMaxExtra;
        }
    }

    /// <summary>
    /// Pure C# balanced 1-3 star evaluator based on extra moves (repositioning / removing / undo) and hint usage.
    /// Rotating a piece while still in the tray before placing never penalizes stars.
    /// </summary>
    public static class StarRatingEvaluator
    {
        public static int EvaluateStars(int pieceCount, int moveCount, int undoCount, int hintsUsed)
        {
            return EvaluateDetailed(pieceCount, moveCount, undoCount, hintsUsed).Stars;
        }

        public static StarRatingBreakdown EvaluateDetailed(int pieceCount, int moveCount, int undoCount, int hintsUsed)
        {
            int minMoves = System.Math.Max(1, pieceCount);
            int safeMoves = System.Math.Max(0, moveCount);
            int safeUndos = System.Math.Max(0, undoCount);
            int safeHints = System.Math.Max(0, hintsUsed);

            int totalActions = safeMoves + safeUndos;
            int extraMoves = System.Math.Max(0, totalActions - minMoves);

            int threeStarMaxExtra = System.Math.Max(1, (int)System.Math.Floor(minMoves * 0.25));
            int twoStarMaxExtra = System.Math.Max(2, (int)System.Math.Ceiling(minMoves * 0.80));

            int stars;
            if (safeHints == 0 && extraMoves <= threeStarMaxExtra)
                stars = 3;
            else if (safeHints <= 1 && extraMoves <= twoStarMaxExtra)
                stars = 2;
            else
                stars = 1;

            return new StarRatingBreakdown(
                stars,
                minMoves,
                totalActions,
                extraMoves,
                safeHints,
                threeStarMaxExtra,
                twoStarMaxExtra);
        }
    }
}
