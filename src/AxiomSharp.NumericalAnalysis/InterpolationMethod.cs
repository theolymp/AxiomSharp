namespace AxiomSharp.NumericalAnalysis;

/// <summary>Method of an interpolation.</summary>
public enum InterpolationMethod
{
    /// <summary>No method recorded.</summary>
    None,

    /// <summary>Lagrange form.</summary>
    Lagrange,

    /// <summary>Newton's divided differences.</summary>
    Newton,

    /// <summary>Hermite interpolation with derivatives.</summary>
    Hermite,

    /// <summary>Interpolation at Chebyshev nodes.</summary>
    Chebyshev,

    /// <summary>Rational interpolation.</summary>
    Rational,
}

internal static class InterpolationMethodText
{
    public static string Describe(this InterpolationMethod method) => method switch
    {
        InterpolationMethod.None => "None",
        InterpolationMethod.Lagrange => "Lagrange",
        InterpolationMethod.Newton => "Newton",
        InterpolationMethod.Hermite => "Hermite",
        InterpolationMethod.Chebyshev => "Chebyshev",
        InterpolationMethod.Rational => "Rational",
        _ => method.ToString(),
    };
}
