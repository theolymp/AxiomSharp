namespace AxiomSharp.Core.Solving;

/// <summary>
/// The methods used to solve inequalities; one solution can use several, so the values combine. <see cref="None"/> means that
/// no method was needed or applied. <see cref="InequalityResult.Description"/> lists them in the order of their use.
/// </summary>
[Flags]
public enum InequalityMethod
{
    /// <summary>No method.</summary>
    None = 0,
    /// <summary>A monotone function of the unknown is replaced by a new variable.</summary>
    MonotoneSubstitution = 1,
    /// <summary>A case distinction for the sign inside an absolute value.</summary>
    CaseSplit = 2,
    /// <summary>Squaring of non-negative sides under the domain condition of the root.</summary>
    Squaring = 4,
    /// <summary>A sign chart between roots certified by interval arithmetic.</summary>
    CertifiedSignChart = 8,
    /// <summary>A sign chart over the exact roots and poles.</summary>
    SignChart = 16,
    /// <summary>A linear inequality.</summary>
    Linear = 32,
    /// <summary>Numerical isolation of roots without a closed form.</summary>
    NumericalRootIsolation = 64,
    /// <summary>The boundary points are the roots found by the interval Newton method.</summary>
    IntervalNewton = 128,
    /// <summary>The boundary points are the solutions of the corresponding equation.</summary>
    EquationSolver = 256,
    /// <summary>The sets of several conditions are intersected and united.</summary>
    ConditionCombination = 512,
}

internal static class InequalityMethodText
{
    public static string Describe(this InequalityMethod method) => method switch
    {
        InequalityMethod.MonotoneSubstitution => "monotone substitution",
        InequalityMethod.CaseSplit => "case split on |u|",
        InequalityMethod.Squaring => "squaring",
        InequalityMethod.CertifiedSignChart => "Sign chart between certified roots",
        InequalityMethod.SignChart => "sign chart",
        InequalityMethod.Linear => "linear inequality",
        InequalityMethod.NumericalRootIsolation => "numerical root isolation",
        InequalityMethod.IntervalNewton => "Interval Newton method",
        InequalityMethod.EquationSolver => "equation solver",
        InequalityMethod.ConditionCombination => "combination of conditions",
        InequalityMethod.None => "",
        _ => string.Join(", ", Enum.GetValues<InequalityMethod>().Where(m => m != InequalityMethod.None && method.HasFlag(m)).Select(m => m.Describe())),
    };
}
