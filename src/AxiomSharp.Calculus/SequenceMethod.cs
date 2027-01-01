namespace AxiomSharp.Calculus;

/// <summary>Method that analysed the limit or convergence of a sequence.</summary>
public enum SequenceMethod
{
    /// <summary>No method was successful.</summary>
    None,

    /// <summary>Exact symbolic limit of the formula.</summary>
    SymbolicLimit,

    /// <summary>Richardson extrapolation of the terms.</summary>
    RichardsonExtrapolation,

    /// <summary>Aitken's delta-squared acceleration.</summary>
    AitkenAcceleration,

    /// <summary>Ratio test.</summary>
    RatioTest,

    /// <summary>Root test.</summary>
    RootTest,
}
