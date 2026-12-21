using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Core;

/// <summary>
/// A quantity that can be expressed as an untyped <see cref="Quantity"/> (exact value in the coherent SI unit of its
/// dimension). Implemented by <see cref="Quantity"/> itself and by every typed quantity (<c>Length&lt;T&gt;</c>, ...), so
/// APIs that take quantities of mixed kinds (such as solving a physical formula) accept both.
/// </summary>
public interface IQuantityConvertible : IDimensional
{
    /// <summary>The quantity as an untyped <see cref="Quantity"/> in the coherent SI unit.</summary>
    Quantity ToQuantity();
}

/// <summary>
/// A typed quantity that can also be created from an untyped <see cref="Quantity"/> of the same dimension.
/// </summary>
/// <typeparam name="TSelf">The implementing type.</typeparam>
public interface IQuantityConvertible<TSelf> : IQuantityConvertible where TSelf : IQuantityConvertible<TSelf>
{
    /// <summary>The dimension every value of <typeparamref name="TSelf"/> has.</summary>
    static abstract Dimensions QuantityDimensions { get; }

    /// <summary>
    /// Converts <paramref name="quantity"/> (any unit of the right dimension) to <typeparamref name="TSelf"/>, expressed in
    /// its base unit.
    /// </summary>
    /// <exception cref="DimensionalAnalysisException">The dimension of <paramref name="quantity"/> differs.</exception>
    static abstract TSelf FromQuantity(Quantity quantity);
}

/// <summary>
/// Exact conversions between the number types of the typed quantities (<c>double</c>, <c>decimal</c>,
/// <see cref="Rational"/>, integers) and <see cref="Rational"/>.
/// </summary>
public static class QuantityNumbers
{
    /// <summary>
    /// The value as a <see cref="Rational"/>: exact for <see cref="Rational"/>, <c>decimal</c>
    /// and integer types; a <c>double</c> (or <c>float</c>) becomes the exact value of its shortest round-trip decimal
    /// representation ($0.1 \mapsto \tfrac1{10}$).
    /// </summary>
    public static Rational ToRational<TNumber>(TNumber value) where TNumber : INumber<TNumber>
    {
        switch (value)
        {
            case Rational r: return r;
            case decimal m: return Rational.FromDecimal(m);
            case double d: return FromDouble(d);
            case float f: return FromDouble(f);
            case Half h: return FromDouble((double)h);
            case BigInteger b: return new Rational(b);
        }
        if (TNumber.IsInteger(value)) return new Rational(BigInteger.CreateChecked(value));
        throw new NotSupportedException($"Number type {typeof(TNumber)} cannot be converted to Rational.");
    }

    // the elementary charge 1.602176634e-19 = 1602176634/10^28: exact for Rational and decimal, the double literal otherwise
    internal static TNumber ElementaryCharge<TNumber>() where TNumber : INumber<TNumber> =>
        typeof(TNumber) == typeof(Rational) || typeof(TNumber) == typeof(decimal)
            ? FromRational<TNumber>(new Rational(1602176634, BigInteger.Pow(10, 28)))
            : TNumber.CreateChecked(1.602176634e-19);

    /// <summary>
    /// The rational <paramref name="value"/> as a <typeparamref name="TNumber"/>: exact for <see cref="Rational"/> and for <c>decimal</c> when the value has
    /// a terminating decimal expansion within its 28 digits; otherwise the nearest value of the type.
    /// </summary>
    public static TNumber FromRational<TNumber>(Rational value) where TNumber : INumber<TNumber>
    {
        if (typeof(TNumber) == typeof(Rational)) return (TNumber)(object)value;
        if (typeof(TNumber) == typeof(double)) return (TNumber)(object)value.ToDouble();
        if (typeof(TNumber) == typeof(float)) return (TNumber)(object)(float)value.ToDouble();
        if (typeof(TNumber) == typeof(decimal))
            return (TNumber)(object)((decimal)value.Numerator / (decimal)value.Denominator);
        if (!value.IsInteger)
            throw new ArgumentException($"{value} is not an integer and cannot be represented as {typeof(TNumber)}.", nameof(value));
        return TNumber.CreateChecked(value.Numerator);
    }

    private static Rational FromDouble(double d)
    {
        if (!double.IsFinite(d)) throw new ArgumentException($"{d} is not a finite number.", nameof(d));
        return Quantity.ParseExactNumber(d.ToString("R", CultureInfo.InvariantCulture));
    }

    /// <summary>Checks the dimension of <paramref name="quantity"/> and returns its SI value as <typeparamref name="TNumber"/>.</summary>
    internal static TNumber SIValueOf<TNumber>(Quantity quantity, Dimensions expected, string kind) where TNumber : INumber<TNumber>
        => quantity.Dimensions == expected
            ? FromRational<TNumber>(quantity.SIValue)
            : throw new DimensionalAnalysisException(
                $"A {kind} needs dimension [{expected}], got {quantity} [{quantity.Dimensions}].");
}
