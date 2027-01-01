namespace AxiomSharp.Calculus;

/// <summary>Test that decided whether a series converges.</summary>
public enum ConvergenceTest
{
    /// <summary>No test decides.</summary>
    None,

    /// <summary>The terms do not tend to 0.</summary>
    TermTest,

    /// <summary>Ratio test.</summary>
    RatioTest,

    /// <summary>Root test.</summary>
    RootTest,

    /// <summary>Gauss' test.</summary>
    GaussTest,

    /// <summary>Comparison with a known series.</summary>
    ComparisonTest,

    /// <summary>Limit comparison, for example with a p-series.</summary>
    LimitComparisonTest,

    /// <summary>Leibniz's test for alternating series.</summary>
    LeibnizTest,

    /// <summary>Comparison of growth rates.</summary>
    GrowthTest,

    /// <summary>Integral test.</summary>
    IntegralTest,

    /// <summary>Every part of a sum decided separately.</summary>
    TermwiseComparison,

    /// <summary>Asymptotic expansion of the terms.</summary>
    AsymptoticExpansion,

    /// <summary>Partial sums computed directly.</summary>
    DirectSummation,

    /// <summary>Closed formula of the geometric series.</summary>
    GeometricSeries,

    /// <summary>Aitken's delta-squared acceleration of the partial sums.</summary>
    AitkenAcceleration,

    /// <summary>Euler transformation of an alternating series.</summary>
    EulerTransformation,
}
