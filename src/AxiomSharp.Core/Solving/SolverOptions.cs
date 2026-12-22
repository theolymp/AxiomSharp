#nullable enable

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Switches for <see cref="Problem.Solve(SolverOptions)"/>. <see cref="Default"/> is what <see cref="Problem.Solve()"/> does.
/// </summary>
public sealed record SolverOptions
{
    /// <summary>The default options: worked steps are recorded.</summary>
    public static SolverOptions Default { get; } = new();

    /// <summary>
    /// Whether the worked steps are built (<see cref="ProblemSolution.Steps"/>). With <c>false</c> the steps are not
    /// formatted, the step list is empty, and the solutions, status, discarded points, requirements and warnings are
    /// unchanged. Use it in production code that does not show the derivation.
    /// </summary>
    public bool RecordSteps { get; init; } = true;
}
