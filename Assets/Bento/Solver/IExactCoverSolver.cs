using System.Threading;
using Bento.Core.Model;

namespace Bento.Solver
{
    public interface IExactCoverSolver
    {
        string Name { get; }
        SolveResult Solve(LevelData level, SolverOptions options = null, CancellationToken ct = default);
    }
}
