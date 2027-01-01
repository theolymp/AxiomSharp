using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Temperature - base dimension K (Kelvin).
/// </summary>
public enum TemperatureUnit
{
    /// <summary>Kelvin (K); SI base unit (K).</summary>
    Kelvin,
    /// <summary>Celsius (°C); $T_{\mathrm{K}} = T_{\mathrm{C}} + 273.15$.</summary>
    Celsius,
    /// <summary>Fahrenheit (°F); $T_{\mathrm{K}} = (T_{\mathrm{F}} - 32)\cdot\frac{5}{9} + 273.15$.</summary>
    Fahrenheit,
    /// <summary>Rankine scale (°R); $T_{\mathrm{K}} = \frac{5}{9}\,T_{\mathrm{R}}$.</summary>
    Rankine,
    /// <summary>Delisle scale (°De); $T_{\mathrm{K}} = 373.15 - \frac{2}{3}\,T_{\mathrm{De}}$.</summary>
    Delisle,
    /// <summary>Newton (°N); $T_{\mathrm{K}} = \frac{100}{33}\,T_{\mathrm{N}} + 273.15$.</summary>
    Newton,
    /// <summary>Reaumur scale (°Ré); $T_{\mathrm{K}} = \frac{5}{4}\,T_{\mathrm{Re}} + 273.15$.</summary>
    Reaumur,
    /// <summary>Romer scale (°Rø); $T_{\mathrm{K}} = (T_{\mathrm{Ro}} - 7.5)\cdot\frac{40}{21} + 273.15$.</summary>
    Romer
}

/// <summary>
/// Represents temperature quantity - base dimension.
/// Note: Temperature conversions often involve offsets, not just scaling.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Temperature<TNumber> :
    IArithmeticQuantity<Temperature<TNumber>, TemperatureUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Temperature<TNumber>>,
    IFormattable,
    IEquatable<Temperature<TNumber>>,
    IComparable<Temperature<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of temperature (see <see cref="Dimensions.TemperatureDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.TemperatureDimension;

    /// <summary>This temperature as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.TemperatureDimension);

    /// <summary>The dimension of every temperature.</summary>
    public static Dimensions QuantityDimensions => Dimensions.TemperatureDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension temperature (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Temperature<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.TemperatureDimension, "temperature"), default(Temperature<TNumber>).BaseUnit);

    private readonly TNumber _kelvin;
    private readonly TemperatureUnit _unit;

    /// <summary>Creates a temperature from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (K) on construction.</summary>
    public Temperature(TNumber value, TemperatureUnit unit)
    {
        _unit = unit;
        _kelvin = ToBaseUnit(value, unit);
    }

    private Temperature(TNumber kelvin)
    {
        _kelvin = kelvin;
        _unit = TemperatureUnit.Kelvin;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this temperature expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this temperature is expressed in (display unit; the stored value is always in the base unit).</summary>
    public TemperatureUnit Unit => _unit;
    /// <summary>Gets the base unit of temperature: <see cref="TemperatureUnit.Kelvin"/> (K).</summary>
    public TemperatureUnit BaseUnit => TemperatureUnit.Kelvin;

    /// <summary>Returns this temperature re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Temperature<TNumber> ToUnit(TemperatureUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.ReportAffine(Value, GetUnitAbbreviation(_unit), AsBaseUnit(), As(unit), GetUnitAbbreviation(unit));
        }

        return new Temperature<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this temperature expressed in <paramref name="unit"/>.</summary>
    public TNumber As(TemperatureUnit unit) => FromBaseUnit(_kelvin, unit);
    /// <summary>Gets the numeric value in the base unit (K).</summary>
    public TNumber AsBaseUnit() => _kelvin;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>
    /// Sum of the <b>absolute</b> temperatures $T_1 + T_2$ in kelvin (the result is in kelvin, so
    /// $20\,^\circ\mathrm{C} + 10\,^\circ\mathrm{C} = 576.3\,\mathrm{K}$). This is what averages and gas-law sums need; to shift a
    /// temperature by a difference add a <see cref="TemperatureInterval{TNumber}"/>.
    /// </summary>
    public Temperature<TNumber> Add(Temperature<TNumber> other) => new(_kelvin + other._kelvin);
    /// <summary>
    /// $T_1 - T_2$ of the absolute values, returned as a temperature in kelvin; use <see cref="DifferenceFrom"/> for a
    /// <see cref="TemperatureInterval{TNumber}"/> in the unit of this temperature.
    /// </summary>
    public Temperature<TNumber> Subtract(Temperature<TNumber> other) => new(_kelvin - other._kelvin);
    /// <summary>Multiplies the temperature by a scalar.</summary>
    public Temperature<TNumber> MultiplyBy(TNumber scalar) => new(_kelvin * scalar);
    /// <summary>Divides the temperature by a scalar.</summary>
    public Temperature<TNumber> DivideBy(TNumber scalar) => new(_kelvin / scalar);
    /// <summary>Returns the negated temperature.</summary>
    public Temperature<TNumber> Negate() => new(-_kelvin);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a temperature from a value given in kelvin (K).</summary>
    public static Temperature<TNumber> FromKelvin(TNumber kelvin) => new(kelvin, TemperatureUnit.Kelvin);
    /// <summary>Creates a temperature from a value given in celsius (°C).</summary>
    public static Temperature<TNumber> FromCelsius(TNumber celsius) => new(celsius, TemperatureUnit.Celsius);
    /// <summary>Creates a temperature from a value given in fahrenheit (°F).</summary>
    public static Temperature<TNumber> FromFahrenheit(TNumber fahrenheit) => new(fahrenheit, TemperatureUnit.Fahrenheit);
    /// <summary>Creates a temperature from a value given in rankine scale (°R).</summary>
    public static Temperature<TNumber> FromRankine(TNumber rankine) => new(rankine, TemperatureUnit.Rankine);

    #endregion

    #region Properties

    /// <summary>Gets the value of this temperature in kelvin (K).</summary>
    public TNumber Kelvin => As(TemperatureUnit.Kelvin);
    /// <summary>Gets the value of this temperature in celsius (°C).</summary>
    public TNumber Celsius => As(TemperatureUnit.Celsius);
    /// <summary>Gets the value of this temperature in fahrenheit (°F).</summary>
    public TNumber Fahrenheit => As(TemperatureUnit.Fahrenheit);
    /// <summary>Gets the value of this temperature in rankine scale (°R).</summary>
    public TNumber Rankine => As(TemperatureUnit.Rankine);

    #endregion

    #region Unit Conversion - Temperature requires offset handling

    private static TNumber ToBaseUnit(TNumber value, TemperatureUnit unit)
    {
        return unit switch
        {
            TemperatureUnit.Kelvin => value,
            TemperatureUnit.Celsius => value + Exact.Of<TNumber>(5463, 20),
            TemperatureUnit.Fahrenheit => (value - TNumber.CreateChecked(32)) * TNumber.CreateChecked(5) / TNumber.CreateChecked(9) + Exact.Of<TNumber>(5463, 20),
            TemperatureUnit.Rankine => value * TNumber.CreateChecked(5) / TNumber.CreateChecked(9),
            TemperatureUnit.Delisle => (Exact.Of<TNumber>(7463, 20) - value * TNumber.CreateChecked(2) / TNumber.CreateChecked(3)),
            TemperatureUnit.Newton => value * TNumber.CreateChecked(100) / TNumber.CreateChecked(33) + Exact.Of<TNumber>(5463, 20),
            TemperatureUnit.Reaumur => value * Exact.Of<TNumber>(5, 4) + Exact.Of<TNumber>(5463, 20),
            TemperatureUnit.Romer => (value - Exact.Of<TNumber>(15, 2)) * TNumber.CreateChecked(40) / TNumber.CreateChecked(21) + Exact.Of<TNumber>(5463, 20),
            _ => throw new ArgumentException($"Unknown unit: {unit}")
        };
    }

    private static TNumber FromBaseUnit(TNumber kelvin, TemperatureUnit unit)
    {
        return unit switch
        {
            TemperatureUnit.Kelvin => kelvin,
            TemperatureUnit.Celsius => kelvin - Exact.Of<TNumber>(5463, 20),
            TemperatureUnit.Fahrenheit => (kelvin - Exact.Of<TNumber>(5463, 20)) * TNumber.CreateChecked(9) / TNumber.CreateChecked(5) + TNumber.CreateChecked(32),
            TemperatureUnit.Rankine => kelvin * TNumber.CreateChecked(9) / TNumber.CreateChecked(5),
            TemperatureUnit.Delisle => (Exact.Of<TNumber>(7463, 20) - kelvin) * TNumber.CreateChecked(3) / TNumber.CreateChecked(2),
            TemperatureUnit.Newton => (kelvin - Exact.Of<TNumber>(5463, 20)) * TNumber.CreateChecked(33) / TNumber.CreateChecked(100),
            TemperatureUnit.Reaumur => (kelvin - Exact.Of<TNumber>(5463, 20)) * Exact.Of<TNumber>(4, 5),
            TemperatureUnit.Romer => (kelvin - Exact.Of<TNumber>(5463, 20)) * TNumber.CreateChecked(21) / TNumber.CreateChecked(40) + Exact.Of<TNumber>(15, 2),
            _ => throw new ArgumentException($"Unknown unit: {unit}")
        };
    }

    #endregion

    #region Temperature differences

    /// <summary>
    /// The difference $\Delta T = T_\text{this} - T_\text{other}$ as a <see cref="TemperatureInterval{TNumber}"/> in the
    /// unit of this temperature (no offset: $30\,^\circ\mathrm{C} - 20\,^\circ\mathrm{C} = \Delta 10\,^\circ\mathrm{C}$).
    /// </summary>
    public TemperatureInterval<TNumber> DifferenceFrom(Temperature<TNumber> other)
        => TemperatureInterval<TNumber>.FromKelvins(_kelvin - other._kelvin).ToUnit(_unit);

    /// <summary>Shifts a temperature by a difference; the result keeps the unit of <paramref name="t"/>.</summary>
    public static Temperature<TNumber> operator +(Temperature<TNumber> t, TemperatureInterval<TNumber> d)
        => new(FromBaseUnit(t._kelvin + d.Kelvins, t._unit), t._unit);

    /// <summary>Shifts a temperature down by a difference; the result keeps the unit of <paramref name="t"/>.</summary>
    public static Temperature<TNumber> operator -(Temperature<TNumber> t, TemperatureInterval<TNumber> d)
        => new(FromBaseUnit(t._kelvin - d.Kelvins, t._unit), t._unit);

    #endregion

    #region Standard Operators

    /// <summary>Sum of the absolute (kelvin) values, see <see cref="Add"/>; not a shift of the scale.</summary>
    public static Temperature<TNumber> operator +(Temperature<TNumber> left, Temperature<TNumber> right) => left.Add(right);
    /// <summary>Difference of the absolute (kelvin) values as a temperature in kelvin, see <see cref="Subtract"/>.</summary>
    public static Temperature<TNumber> operator -(Temperature<TNumber> left, Temperature<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a temperature by a scalar.</summary>
    public static Temperature<TNumber> operator *(Temperature<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a temperature.</summary>
    public static Temperature<TNumber> operator *(TNumber left, Temperature<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a temperature by a scalar.</summary>
    public static Temperature<TNumber> operator /(Temperature<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two temperature values: $q = a / b$.</summary>
    public static TNumber operator /(Temperature<TNumber> left, Temperature<TNumber> right) => left._kelvin / right._kelvin;
    /// <summary>Unary minus: the negated temperature.</summary>
    public static Temperature<TNumber> operator -(Temperature<TNumber> temperature) => temperature.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Temperature<TNumber> left, Temperature<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Temperature<TNumber> left, Temperature<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Temperature<TNumber> left, Temperature<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Temperature<TNumber> left, Temperature<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Temperature<TNumber> left, Temperature<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Temperature<TNumber> left, Temperature<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two temperature values have equal base-unit values.</summary>
    public bool Equals(Temperature<TNumber> other) => _kelvin.Equals(other._kelvin);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Temperature<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _kelvin.GetHashCode();
    /// <summary>Compares two temperature values by their base-unit values.</summary>
    public int CompareTo(Temperature<TNumber> other) => _kelvin.CompareTo(other._kelvin);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 K</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Temperature>(Temperature<TNumber> value) => Si<Temperature>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(TemperatureUnit unit) => unit switch
    {
        TemperatureUnit.Kelvin => "K",
        TemperatureUnit.Celsius => "°C",
        TemperatureUnit.Fahrenheit => "°F",
        TemperatureUnit.Rankine => "°R",
        TemperatureUnit.Delisle => "°De",
        TemperatureUnit.Newton => "°N",
        TemperatureUnit.Reaumur => "°Ré",
        TemperatureUnit.Romer => "°Rø",
        _ => unit.ToString()
    };
}
