namespace AxiomSharp.Calculus;

/// <summary>Way a limit was determined, or why it does not exist.</summary>
public enum LimitMethod
{
    /// <summary>No method recorded.</summary>
    None,

    /// <summary>Sum, product and quotient rules for limits.</summary>
    AlgebraOfLimits,

    /// <summary>Continuity: the point is inserted.</summary>
    Substitution,

    /// <summary>Value of a rational function at a regular point.</summary>
    RationalFunction,

    /// <summary>Sign analysis at a pole (nonzero divided by zero).</summary>
    Pole,

    /// <summary>L'Hopital's rule.</summary>
    LHopital,

    /// <summary>Comparison of the degrees of numerator and denominator.</summary>
    DegreeComparison,

    /// <summary>Comparison of growth orders.</summary>
    OrderComparison,

    /// <summary>Bounded oscillation: there is no limit.</summary>
    BoundedOscillation,

    /// <summary>The one-sided limits differ: there is no limit.</summary>
    OneSidedLimitsDiffer,

    /// <summary>The point cannot be approached within the domain of the variable.</summary>
    PointNotApproached,

    /// <summary>Numerical extrapolation; the result is not exact or not decided.</summary>
    NumericalExtrapolation,
}
