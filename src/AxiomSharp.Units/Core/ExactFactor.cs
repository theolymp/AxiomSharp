using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Core;

/// <summary>
/// Builds unit conversion factors as exact fractions $n/d$ in the requested number type. For
/// <see cref="Rational"/> and <c>decimal</c> the factor is exact; for <c>double</c> it is the correctly
/// rounded quotient (identical to the corresponding decimal literal whenever that literal is the nearest double).
/// </summary>
internal static class Exact
{
    /// <summary>Returns the factor $n/d$ as a <typeparamref name="TNumber"/>.</summary>
    public static TNumber Of<TNumber>(long numerator, long denominator) where TNumber : INumber<TNumber>
    {
        if (typeof(TNumber) == typeof(double))
        {
            return (TNumber)(object)((double)numerator / denominator);
        }

        if (typeof(TNumber) == typeof(float))
        {
            return (TNumber)(object)(float)((double)numerator / denominator);
        }

        return TNumber.CreateChecked(numerator) / TNumber.CreateChecked(denominator);
    }
}
