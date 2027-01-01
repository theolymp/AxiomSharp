namespace AxiomSharp.NumericalAnalysis;

/// <summary>Method that computed a root.</summary>
public enum RootFindingMethod
{
    /// <summary>No method recorded.</summary>
    None,

    /// <summary>Bisection.</summary>
    Bisection,

    /// <summary>Newton-Raphson iteration.</summary>
    NewtonRaphson,

    /// <summary>Secant method.</summary>
    Secant,

    /// <summary>Regula falsi.</summary>
    RegulaFalsi,

    /// <summary>Fixed-point iteration.</summary>
    FixedPoint,

    /// <summary>Muller's method.</summary>
    Muller,

    /// <summary>Brent's method.</summary>
    Brent,

    /// <summary>Ridders' method.</summary>
    Ridders,

    /// <summary>Exact zero found while scanning an interval.</summary>
    Scan,

    /// <summary>Interval Newton method.</summary>
    IntervalNewton,
}

internal static class RootFindingMethodText
{
    public static string Describe(this RootFindingMethod method) => method switch
    {
        RootFindingMethod.None => "None",
        RootFindingMethod.Bisection => "Bisection",
        RootFindingMethod.NewtonRaphson => "Newton-Raphson",
        RootFindingMethod.Secant => "Secant",
        RootFindingMethod.RegulaFalsi => "Regula Falsi",
        RootFindingMethod.FixedPoint => "Fixed-Point",
        RootFindingMethod.Muller => "Müller",
        RootFindingMethod.Brent => "Brent",
        RootFindingMethod.Ridders => "Ridders",
        RootFindingMethod.Scan => "Scan",
        RootFindingMethod.IntervalNewton => "Interval Newton",
        _ => method.ToString(),
    };
}
