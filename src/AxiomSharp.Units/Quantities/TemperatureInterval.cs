using System.Numerics;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// A temperature <em>difference</em> $\Delta T$. Unlike a temperature, a difference converts without offset:
/// $\Delta T_\mathrm{K} = \Delta T_{^\circ\mathrm{C}}$, $\Delta T_\mathrm{K} = \tfrac59\,\Delta T_{^\circ\mathrm{F}} = \tfrac59\,\Delta T_{^\circ\mathrm{R}}$
/// (and $-\tfrac23$, $\tfrac{100}{33}$, $\tfrac54$, $\tfrac{40}{21}$ for Delisle, Newton, Réaumur, Rømer).
/// Obtain one with <see cref="Temperature{TNumber}.DifferenceFrom"/> and add it to a temperature with <c>+</c>/<c>-</c>:
/// $20\,^\circ\mathrm{C} + \Delta 10\,^\circ\mathrm{C} = 30\,^\circ\mathrm{C}$.
/// </summary>
/// <typeparam name="TNumber">The numeric type.</typeparam>
public readonly struct TemperatureInterval<TNumber> : IQuantityConvertible<TemperatureInterval<TNumber>>, IFormattable, IEquatable<TemperatureInterval<TNumber>>, IComparable<TemperatureInterval<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    private readonly TNumber _kelvins;

    /// <summary>Creates a difference of <paramref name="value"/> degrees of the scale <paramref name="unit"/>.</summary>
    public TemperatureInterval(TNumber value, TemperatureUnit unit)
    {
        Unit = unit;
        _kelvins = value * Factor(unit);
    }

    /// <summary>The scale this difference is expressed in.</summary>
    public TemperatureUnit Unit { get; }

    /// <summary>The value in <see cref="Unit"/>.</summary>
    public TNumber Value => As(Unit);

    /// <summary>The difference in kelvin.</summary>
    public TNumber Kelvins => _kelvins;

    /// <summary>The value in degrees of <paramref name="unit"/> (no offset).</summary>
    public TNumber As(TemperatureUnit unit) => _kelvins / Factor(unit);

    /// <summary>The same difference expressed in <paramref name="unit"/>.</summary>
    public TemperatureInterval<TNumber> ToUnit(TemperatureUnit unit) => new(As(unit), unit);

    /// <summary>A difference given in kelvin.</summary>
    public static TemperatureInterval<TNumber> FromKelvins(TNumber kelvins) => new(kelvins, TemperatureUnit.Kelvin);

    /// <summary>A difference given in degrees Celsius (equal to kelvin).</summary>
    public static TemperatureInterval<TNumber> FromDegreesCelsius(TNumber value) => new(value, TemperatureUnit.Celsius);

    /// <summary>A difference given in degrees Fahrenheit ($\tfrac59$ K each).</summary>
    public static TemperatureInterval<TNumber> FromDegreesFahrenheit(TNumber value) => new(value, TemperatureUnit.Fahrenheit);

    /// <summary>Kelvin per degree of the scale <paramref name="unit"/>.</summary>
    public static TNumber Factor(TemperatureUnit unit) => unit switch
    {
        TemperatureUnit.Kelvin or TemperatureUnit.Celsius => TNumber.One,
        TemperatureUnit.Fahrenheit or TemperatureUnit.Rankine => Exact.Of<TNumber>(5, 9),
        TemperatureUnit.Delisle => Exact.Of<TNumber>(-2, 3),
        TemperatureUnit.Newton => Exact.Of<TNumber>(100, 33),
        TemperatureUnit.Reaumur => Exact.Of<TNumber>(5, 4),
        TemperatureUnit.Romer => Exact.Of<TNumber>(40, 21),
        _ => throw new ArgumentException($"Unknown unit: {unit}", nameof(unit))
    };

    /// <inheritdoc/>
    public Dimensions GetDimensions() => Dimensions.TemperatureDimension;

    /// <summary>This temperature interval as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(Kelvins), Dimensions.TemperatureDimension);

    /// <summary>The dimension of every temperature interval.</summary>
    public static Dimensions QuantityDimensions => Dimensions.TemperatureDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension temperature interval (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static TemperatureInterval<TNumber> FromQuantity(Quantity quantity)
        => quantity.Unit.IsAffine
            ? throw new ArgumentException($"{quantity} is a point on a temperature scale, not an interval: give kelvin.", nameof(quantity))
            : new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.TemperatureDimension, "temperature interval"), TemperatureUnit.Kelvin);

    /// <summary>Sum of two differences (in the unit of the left one).</summary>
    public static TemperatureInterval<TNumber> operator +(TemperatureInterval<TNumber> a, TemperatureInterval<TNumber> b)
        => new((a._kelvins + b._kelvins) / Factor(a.Unit), a.Unit);
    /// <summary>Difference of two differences (in the unit of the left one).</summary>
    public static TemperatureInterval<TNumber> operator -(TemperatureInterval<TNumber> a, TemperatureInterval<TNumber> b)
        => new((a._kelvins - b._kelvins) / Factor(a.Unit), a.Unit);
    /// <summary>Negation.</summary>
    public static TemperatureInterval<TNumber> operator -(TemperatureInterval<TNumber> a) => new(-a.Value, a.Unit);
    /// <summary>Scalar multiple.</summary>
    public static TemperatureInterval<TNumber> operator *(TNumber k, TemperatureInterval<TNumber> a) => new(k * a.Value, a.Unit);

    /// <inheritdoc/>
    public bool Equals(TemperatureInterval<TNumber> other) => _kelvins.Equals(other._kelvins);
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is TemperatureInterval<TNumber> o && Equals(o);
    /// <inheritdoc/>
    public override int GetHashCode() => _kelvins.GetHashCode();
    /// <inheritdoc/>
    public int CompareTo(TemperatureInterval<TNumber> other) => _kelvins.CompareTo(other._kelvins);
    /// <summary>Equality of the kelvin values.</summary>
    public static bool operator ==(TemperatureInterval<TNumber> a, TemperatureInterval<TNumber> b) => a.Equals(b);
    /// <summary>Inequality of the kelvin values.</summary>
    public static bool operator !=(TemperatureInterval<TNumber> a, TemperatureInterval<TNumber> b) => !a.Equals(b);

    /// <inheritdoc/>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<TemperatureInterval>(TemperatureInterval<TNumber> value) => Si<TemperatureInterval>.FromSI(value.Kelvins);

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the difference as <c>Δ</c>, the value with <paramref name="format"/> and <paramref name="formatProvider"/>, and the unit.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"Δ{Value.ToString(format, formatProvider)} {Unit}";
}
