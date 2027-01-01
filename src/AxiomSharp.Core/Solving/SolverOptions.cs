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

    /// <summary>
    /// A deterministic limit on the work of the search, or <c>null</c> (the default) for none. The units count operations of
    /// elimination, factorisation and root isolation, weighted by the size of the numbers; they are not a time, and the same
    /// problem spends the same number on every run of one version, however fast the machine is. When the limit is reached,
    /// <see cref="ProblemSolution.Limit"/> says where, and the status is not <see cref="SolutionStatus.Complete"/>.
    /// </summary>
    public long? WorkLimit { get; init; }
}
