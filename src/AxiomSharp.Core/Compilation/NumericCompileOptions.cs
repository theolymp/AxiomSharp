#nullable enable

namespace AxiomSharp.Core.Compilation;

/// <summary>What <c>Compile&lt;T&gt;</c> may change in favour of speed. Without options nothing that alters results.</summary>
public sealed record NumericCompileOptions
{
    /// <summary>Evaluate as written: the default.</summary>
    public static NumericCompileOptions Default { get; } = new();

    /// <summary><see cref="FusedMultiplyAdd"/>, <see cref="Horner"/> and <see cref="ReciprocalDivision"/>.</summary>
    public static NumericCompileOptions Fast { get; } = new() { FusedMultiplyAdd = true, Horner = true, ReciprocalDivision = true };

    /// <summary>A product followed by a sum is rounded once instead of twice.</summary>
    public bool FusedMultiplyAdd { get; init; }

    /// <summary>
    /// A polynomial in the only parameter is rewritten to Horner form with exact coefficients. Rounding errors differ,
    /// infinite arguments may give NaN instead of an infinity, and factors that cancel exactly are no longer evaluated.
    /// </summary>
    public bool Horner { get; init; }

    /// <summary>A division by any constant becomes a multiplication with its rounded reciprocal.</summary>
    public bool ReciprocalDivision { get; init; }
}
