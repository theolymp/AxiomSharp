namespace AxiomSharp.Statistics;

/// <summary>Distribution family of a prior or likelihood in conjugate analysis.</summary>
public enum ConjugateFamily
{
    /// <summary>No family recorded.</summary>
    None,

    /// <summary>Beta distribution.</summary>
    Beta,

    /// <summary>Binomial distribution.</summary>
    Binomial,

    /// <summary>Gamma distribution.</summary>
    Gamma,

    /// <summary>Poisson distribution.</summary>
    Poisson,

    /// <summary>Normal distribution.</summary>
    Normal,
}
