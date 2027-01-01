namespace AxiomSharp.Optimization;

/// <summary>Outcome of a linear or quadratic program.</summary>
public enum ProgramStatus
{
    /// <summary>No outcome was determined.</summary>
    NotSolved,

    /// <summary>An optimal point was found.</summary>
    Optimal,

    /// <summary>No point satisfies the constraints.</summary>
    Infeasible,

    /// <summary>The objective is unbounded on the feasible set.</summary>
    Unbounded,

    /// <summary>The iteration limit was reached before optimality.</summary>
    IterationLimit,
}
