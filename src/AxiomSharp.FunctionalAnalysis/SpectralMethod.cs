namespace AxiomSharp.FunctionalAnalysis;

/// <summary>How the kernel of a certified spectrum was approximated.</summary>
public enum SpectralMethod
{
    /// <summary>No method recorded.</summary>
    None,

    /// <summary>The kernel has finite rank and is used as it is.</summary>
    Exact,

    /// <summary>Orthogonal projection onto polynomials.</summary>
    L2Projection,

    /// <summary>Taylor expansion of the kernel.</summary>
    Taylor,
}
