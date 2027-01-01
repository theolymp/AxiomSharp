namespace AxiomSharp.Core.Solving;

/// <summary>Kind of the single kernel of an expression.</summary>
public enum FunctionKernel
{
    /// <summary>A power of a term containing the unknown.</summary>
    Power,

    /// <summary>The unknown stands in an exponent.</summary>
    Exponential,

    /// <summary>A logarithm of a term containing the unknown.</summary>
    Logarithmic,

    /// <summary>Sine, cosine or tangent of a term containing the unknown.</summary>
    Trigonometric,

    /// <summary>An arc or area function of a term containing the unknown.</summary>
    ArcOrArea,
}
