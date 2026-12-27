using System;
using System.Collections.Generic;
using Bento.Core.Model;

namespace Bento.Solver
{
    public enum SolveStatus
    {
        NoSolution = 0,
        Unique = 1,
        Multiple = 2,
        Unknown = 3
    }

    public sealed class SolverOptions
    {
        public int SolutionLimit { get; set; } = 2;
        public long NodeLimit { get; set; } = 250000;
        public int TimeBudgetMs { get; set; } = 1500;
        public bool EnableSymmetryBreaking { get; set; } = true;
        public IReadOnlyList<PiecePlacement> FixedPlacements { get; set; }

        public static SolverOptions DefaultUniqueness() => new SolverOptions
        {
            SolutionLimit = 2,
            NodeLimit = 250000,
            TimeBudgetMs = 1500,
            EnableSymmetryBreaking = true
        };

        public static SolverOptions ForHint(IReadOnlyList<PiecePlacement> fixedPlacements, int timeBudgetMs = 350) => new SolverOptions
        {
            SolutionLimit = 1,
            NodeLimit = 150000,
            TimeBudgetMs = timeBudgetMs,
            EnableSymmetryBreaking = false,
            FixedPlacements = fixedPlacements
        };
    }

    public sealed class SolveResult
    {
        public SolveStatus Status { get; set; }
        public int SolutionsFound { get; set; }
        public IReadOnlyList<PiecePlacement> FirstSolution { get; set; } = Array.Empty<PiecePlacement>();
        public long NodesVisited { get; set; }
        public long Backtracks { get; set; }
        public int MaxDepth { get; set; }
        public double ElapsedMs { get; set; }
        public bool HitBudgetLimit { get; set; }
    }
}
