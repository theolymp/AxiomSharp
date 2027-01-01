namespace AxiomSharp.Calculus;

/// <summary>Kind of rule with which an antiderivative was found.</summary>
public enum IntegrationRule
{
    /// <summary>No pattern matched.</summary>
    None,

    /// <summary>Linearity, substitution, partial fractions and integration by parts combined.</summary>
    Combination,

    /// <summary>Integral of a constant.</summary>
    Constant,

    /// <summary>Power rule, including fractional powers and roots.</summary>
    PowerRule,

    /// <summary>Integral leading to a logarithm.</summary>
    Logarithmic,

    /// <summary>Exponential integrand.</summary>
    Exponential,

    /// <summary>Basic trigonometric integral.</summary>
    Trigonometric,

    /// <summary>Basic hyperbolic integral.</summary>
    Hyperbolic,

    /// <summary>Product of sines and cosines rewritten as a sum.</summary>
    ProductToSum,

    /// <summary>Product of an exponential and a trigonometric function.</summary>
    ExponentialTrigonometric,

    /// <summary>Rational integrand.</summary>
    RationalFunction,

    /// <summary>Integrand with a square root of a polynomial.</summary>
    SquareRoot,

    /// <summary>Integration by parts.</summary>
    ByParts,

    /// <summary>Reduction formula.</summary>
    ReductionFormula,

    /// <summary>Inverse function integrated by parts.</summary>
    InverseFunction,

    /// <summary>Known special integral.</summary>
    SpecialDefiniteIntegral,
}
