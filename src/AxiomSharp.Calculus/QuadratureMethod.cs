namespace AxiomSharp.Calculus;

/// <summary>Quadrature rule used for a numerical integral.</summary>
public enum QuadratureMethod
{
    /// <summary>No rule recorded.</summary>
    None,

    /// <summary>Composite trapezoidal rule.</summary>
    Trapezoidal,

    /// <summary>Trapezoidal rule refined until the tolerance is met.</summary>
    AdaptiveTrapezoidal,

    /// <summary>Composite Simpson's rule.</summary>
    Simpson,

    /// <summary>Adaptive Simpson's rule.</summary>
    AdaptiveSimpson,

    /// <summary>Gauss-Legendre quadrature.</summary>
    GaussianQuadrature,

    /// <summary>Monte Carlo sampling.</summary>
    MonteCarlo,

    /// <summary>Romberg extrapolation of trapezoidal sums.</summary>
    Romberg,

    /// <summary>Improper integral with an unbounded upper limit.</summary>
    ImproperToInfinity,

    /// <summary>Improper integral with an unbounded lower limit.</summary>
    ImproperFromMinusInfinity,

    /// <summary>Improper integral with a singularity at an end point.</summary>
    ImproperSingularity,

    /// <summary>Rectangular (midpoint) rule in several variables.</summary>
    Rectangular,

    /// <summary>Rectangular rule in polar coordinates.</summary>
    PolarCoordinates,

    /// <summary>Rectangular rule in cylindrical coordinates.</summary>
    CylindricalCoordinates,

    /// <summary>Rectangular rule in spherical coordinates.</summary>
    SphericalCoordinates,

    /// <summary>Rectangular rule refined until the tolerance is met.</summary>
    AdaptiveRectangular,

    /// <summary>Composite midpoint rule.</summary>
    Midpoint,

    /// <summary>Simpson's 3/8 rule.</summary>
    SimpsonThreeEighths,

    /// <summary>Gauss-Kronrod pair.</summary>
    GaussKronrod,

    /// <summary>Clenshaw-Curtis quadrature.</summary>
    ClenshawCurtis,

    /// <summary>Tanh-sinh quadrature.</summary>
    TanhSinh,

    /// <summary>Exp-sinh quadrature.</summary>
    ExpSinh,

    /// <summary>Sinh-sinh quadrature.</summary>
    SinhSinh,

    /// <summary>Randomised quasi-Monte Carlo with Halton points.</summary>
    QuasiMonteCarlo,
}
