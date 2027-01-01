namespace AxiomSharp.NumericalAnalysis;

/// <summary>Boundary condition of a spline.</summary>
public enum SplineBoundary
{
    /// <summary>Second derivative zero at both ends.</summary>
    Natural,

    /// <summary>First derivative prescribed at both ends.</summary>
    Clamped,

    /// <summary>Piecewise linear spline without a smoothness condition.</summary>
    Linear,
}
