namespace AxiomSharp.Calculus;

/// <summary>Kind of a special function integral.</summary>
public enum SpecialFunctionKind
{
    /// <summary>Not classified.</summary>
    None,

    /// <summary>Integral expressed with the error function.</summary>
    GaussianErrorFunction,

    /// <summary>Gaussian integral over the whole line.</summary>
    CompleteGaussianIntegral,

    /// <summary>Gaussian integral with linear and constant terms.</summary>
    GeneralGaussian,

    /// <summary>Integral involving a Bessel function.</summary>
    Bessel,

    /// <summary>Result of integration by parts.</summary>
    IntegrationByParts,
}
