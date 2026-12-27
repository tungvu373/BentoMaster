using System;
using System.Threading;
using Bento.Core.Model;

namespace Bento.Solver
{
    public enum DifficultyTier
    {
        Tutorial = 0,
        Easy = 1,
        Medium = 2,
        Hard = 3,
        Master = 4
    }

    public sealed class DifficultyReport
    {
        public SolveStatus Status { get; set; }
        public int SolutionsFound { get; set; }
        public long NodesVisited { get; set; }
        public long Backtracks { get; set; }
        public double SolveMs { get; set; }
        public int DifficultyScore { get; set; }
        public DifficultyTier Tier { get; set; }
    }

    public sealed class DifficultyEvaluator
    {
        private readonly IExactCoverSolver _solver;

        public DifficultyEvaluator(IExactCoverSolver solver = null)
        {
            _solver = solver ?? new BitmaskAlgorithmXSolver();
        }

        public DifficultyReport Evaluate(LevelData level, int timeBudgetMs = 1500, CancellationToken ct = default)
        {
            var opts = new SolverOptions
            {
                SolutionLimit = 5,
                NodeLimit = 300000,
                TimeBudgetMs = timeBudgetMs,
                EnableSymmetryBreaking = true
            };

            var solve = _solver.Solve(level, opts, ct);

            // Calibrated human difficulty score (1..100):
            // Tutorial (~10-25), Easy/Ch1 (~30-47), Medium/Ch2 (~48-66), Hard/Ch3 (~67-84), Master/Ch4 (~85-100)
            double score = 0;
            score += System.Math.Max(0, level.Pieces.Count - 2) * 7.5;
            score += System.Math.Max(0, level.UsableCellCount - 6) * 0.85;
            score += System.Math.Log10(System.Math.Max(1, solve.NodesVisited)) * 9.0;
            score += System.Math.Log10(System.Math.Max(1, solve.Backtracks + 1)) * 5.0;
            if (solve.Status == SolveStatus.Unique) score += 10.0;

            int clamped = System.Math.Max(1, System.Math.Min(100, (int)System.Math.Round(score)));

            DifficultyTier tier;
            if (level.IsTutorial || level.Pieces.Count <= 3) tier = DifficultyTier.Tutorial;
            else if (clamped < 48) tier = DifficultyTier.Easy;
            else if (clamped < 67) tier = DifficultyTier.Medium;
            else if (clamped < 85) tier = DifficultyTier.Hard;
            else tier = DifficultyTier.Master;

            return new DifficultyReport
            {
                Status = solve.Status,
                SolutionsFound = solve.SolutionsFound,
                NodesVisited = solve.NodesVisited,
                Backtracks = solve.Backtracks,
                SolveMs = solve.ElapsedMs,
                DifficultyScore = clamped,
                Tier = tier
            };
        }
    }
}
