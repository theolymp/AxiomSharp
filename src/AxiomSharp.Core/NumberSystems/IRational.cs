#nullable enable

using System.Numerics;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// A rational number with numerator type <typeparamref name="TNum"/> and denominator type <typeparamref name="TDen"/>:
/// the "is-a" relation of the rational family (<see cref="Rational"/>, <c>Rational&lt;T&gt;</c>,
/// <c>Rational&lt;TNum, TDen&gt;</c>). Generic algorithms constrain on this interface and accept all of them.
/// </summary>
/// <typeparam name="TSelf">The implementing type.</typeparam>
/// <typeparam name="TNum">Numerator type (signed integer).</typeparam>
/// <typeparam name="TDen">Denominator type (integer).</typeparam>
public interface IRational<TSelf, TNum, TDen> : INumber<TSelf>, ISignedNumber<TSelf>
    where TSelf : IRational<TSelf, TNum, TDen>
    where TNum : IBinaryInteger<TNum>, ISignedNumber<TNum>
    where TDen : IBinaryInteger<TDen>
{
    /// <summary>The numerator (carries the sign).</summary>
    TNum Numerator { get; }

    /// <summary>The denominator, always positive; $\gcd(|\text{numerator}|, \text{denominator}) = 1$.</summary>
    TDen Denominator { get; }

    /// <summary>Creates $n/d$ in lowest terms.</summary>
    static abstract TSelf Create(TNum numerator, TDen denominator);
}
