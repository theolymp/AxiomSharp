namespace AxiomSharp.Statistics;

/// <summary>How the components of a time series combine.</summary>
public enum DecompositionModel
{
    /// <summary>Trend plus season plus residual.</summary>
    Additive,

    /// <summary>Trend times season times residual.</summary>
    Multiplicative,
}
