using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Speed - derived dimension L/T.
/// </summary>
public enum SpeedUnit
{
    /// <summary>Meter per Second (m/s); the base unit (values are stored internally in this unit).</summary>
    MeterPerSecond,
    /// <summary>Kilometer per Hour (km/h); 1 km/h = 0.277777778 m/s (value used in code, exact: $1/3.6 = 0.2777\ldots$).</summary>
    KilometerPerHour,
    /// <summary>Mile per Hour (mph); 1 mph = 0.44704 m/s.</summary>
    MilePerHour,
    /// <summary>Foot per Second (ft/s); 1 ft/s = 0.3048 m/s.</summary>
    FootPerSecond,
    /// <summary>Centimeter per Second (cm/s); 1 cm/s = $10^{-2}$ m/s.</summary>
    CentimeterPerSecond,
    /// <summary>Knot (kn); 1 kn = 0.514444 m/s (value used in code, exact: $1852/3600 = 0.51444\ldots$).</summary>
    Knot
}

/// <summary>
/// Represents speed quantity (Length/Duration) - derived from base quantities.
/// Speed results from Length/Duration operations.
/// </summary>
/// <typeparam name="TNumber">The numeric type (double, Rational, Complex, etc.)</typeparam>
public readonly struct Speed<TNumber> :
    IArithmeticQuantity<Speed<TNumber>, SpeedUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Speed<TNumber>>,
    IFormattable,
    IEquatable<Speed<TNumber>>,
    IComparable<Speed<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    private readonly TNumber _metersPerSecond;
    private readonly SpeedUnit _unit;

    /// <summary>Creates a speed from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (m/s) on construction.</summary>
    public Speed(TNumber value, SpeedUnit unit)
    {
        _unit = unit;
        _metersPerSecond = ToBaseUnit(value, unit);
    }

    private Speed(TNumber metersPerSecond)
    {
        _metersPerSecond = metersPerSecond;
        _unit = SpeedUnit.MeterPerSecond;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this speed expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this speed is expressed in (display unit; the stored value is always in the base unit).</summary>
    public SpeedUnit Unit => _unit;
    /// <summary>Gets the base unit of speed: <see cref="SpeedUnit.MeterPerSecond"/> (m/s).</summary>
    public SpeedUnit BaseUnit => SpeedUnit.MeterPerSecond;

    /// <summary>Returns this speed re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Speed<TNumber> ToUnit(SpeedUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Speed<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Speed<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Speed<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this speed expressed in <paramref name="unit"/>.</summary>
    public TNumber As(SpeedUnit unit) => FromBaseUnit(_metersPerSecond, unit);
    /// <summary>Gets the numeric value in the base unit (m/s).</summary>
    public TNumber AsBaseUnit() => _metersPerSecond;


    #endregion

    #region IDimensional Implementation

    /// <summary>Gets the SI dimension exponents of speed.</summary>
    public Dimensions GetDimensions() => Dimensions.SpeedDimension;

    /// <summary>This speed as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.SpeedDimension);

    /// <summary>The dimension of every speed.</summary>
    public static Dimensions QuantityDimensions => Dimensions.SpeedDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension speed (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Speed<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.SpeedDimension, "speed"), default(Speed<TNumber>).BaseUnit);


    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another speed (base-unit values are added).</summary>
    public Speed<TNumber> Add(Speed<TNumber> other) => new(_metersPerSecond + other._metersPerSecond);
    /// <summary>Subtracts another speed (base-unit values are subtracted).</summary>
    public Speed<TNumber> Subtract(Speed<TNumber> other) => new(_metersPerSecond - other._metersPerSecond);
    /// <summary>Multiplies the speed by a scalar.</summary>
    public Speed<TNumber> MultiplyBy(TNumber scalar) => new(_metersPerSecond * scalar);
    /// <summary>Divides the speed by a scalar.</summary>
    public Speed<TNumber> DivideBy(TNumber scalar) => new(_metersPerSecond / scalar);
    /// <summary>Returns the negated speed.</summary>
    public Speed<TNumber> Negate() => new(-_metersPerSecond);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a speed from a value given in meter per second (m/s).</summary>
    public static Speed<TNumber> FromMetersPerSecond(TNumber metersPerSecond) => new(metersPerSecond, SpeedUnit.MeterPerSecond);
    /// <summary>Creates a speed from a value given in kilometer per hour (km/h).</summary>
    public static Speed<TNumber> FromKilometersPerHour(TNumber kilometersPerHour) => new(kilometersPerHour, SpeedUnit.KilometerPerHour);
    /// <summary>Creates a speed from a value given in mile per hour (mph).</summary>
    public static Speed<TNumber> FromMilesPerHour(TNumber milesPerHour) => new(milesPerHour, SpeedUnit.MilePerHour);

    #endregion

    #region Properties

    /// <summary>Gets the value of this speed in meter per second (m/s).</summary>
    public TNumber MetersPerSecond => As(SpeedUnit.MeterPerSecond);
    /// <summary>Gets the value of this speed in kilometer per hour (km/h).</summary>
    public TNumber KilometersPerHour => As(SpeedUnit.KilometerPerHour);
    /// <summary>Gets the value of this speed in mile per hour (mph).</summary>
    public TNumber MilesPerHour => As(SpeedUnit.MilePerHour);
    /// <summary>Gets the value of this speed in foot per second (ft/s).</summary>
    public TNumber FootPerSecond => As(SpeedUnit.FootPerSecond);
    /// <summary>Gets the value of this speed in centimeter per second (cm/s).</summary>
    public TNumber CentimetersPerSecond => As(SpeedUnit.CentimeterPerSecond);
    /// <summary>Gets the value of this speed in knot (kn).</summary>
    public TNumber Knots => As(SpeedUnit.Knot);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(SpeedUnit unit) => TypedUnits.Factor<TNumber, SpeedUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, SpeedUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber metersPerSecond, SpeedUnit unit) => metersPerSecond / Factor(unit);

    #endregion

    #region Inter-Quantity Operations

    /// <summary>
    /// Get Length from Speed * Duration.
    /// s * t = distance
    /// </summary>
    public static Length<TNumber> operator *(Speed<TNumber> speed, Duration<TNumber> duration)
    {
        return Length<TNumber>.FromMeters(speed._metersPerSecond * duration.Seconds);
    }

    /// <summary>
    /// Get Length from Duration * Speed.
    /// </summary>
    public static Length<TNumber> operator *(Duration<TNumber> duration, Speed<TNumber> speed)
    {
        return speed * duration;
    }

    /// <summary>
    /// Get Acceleration from Speed / Duration.
    /// </summary>
    public static Acceleration<TNumber> operator /(Speed<TNumber> speed, Duration<TNumber> duration)
    {
        return Acceleration<TNumber>.FromMetersPerSecondSquared(speed._metersPerSecond / duration.Seconds);
    }

    /// <summary>
    /// Get Duration from Speed / Acceleration.
    /// </summary>
    public static Duration<TNumber> operator /(Speed<TNumber> speed, Acceleration<TNumber> acceleration)
    {
        return Duration<TNumber>.FromSeconds(speed._metersPerSecond / acceleration.MetersPerSecondSquared);
    }

    #endregion

    #region Standard Operators

    /// <summary>Adds two speed values (in the base unit).</summary>
    public static Speed<TNumber> operator +(Speed<TNumber> left, Speed<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right speed from the left one (in the base unit).</summary>
    public static Speed<TNumber> operator -(Speed<TNumber> left, Speed<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a speed by a scalar.</summary>
    public static Speed<TNumber> operator *(Speed<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a speed.</summary>
    public static Speed<TNumber> operator *(TNumber left, Speed<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a speed by a scalar.</summary>
    public static Speed<TNumber> operator /(Speed<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two speed values: $q = a / b$.</summary>
    public static TNumber operator /(Speed<TNumber> left, Speed<TNumber> right) => left._metersPerSecond / right._metersPerSecond;
    /// <summary>Unary minus: the negated speed.</summary>
    public static Speed<TNumber> operator -(Speed<TNumber> speed) => speed.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Speed<TNumber> left, Speed<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Speed<TNumber> left, Speed<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Speed<TNumber> left, Speed<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Speed<TNumber> left, Speed<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Speed<TNumber> left, Speed<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Speed<TNumber> left, Speed<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two speed values have equal base-unit values.</summary>
    public bool Equals(Speed<TNumber> other) => _metersPerSecond.Equals(other._metersPerSecond);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Speed<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _metersPerSecond.GetHashCode();
    /// <summary>Compares two speed values by their base-unit values.</summary>
    public int CompareTo(Speed<TNumber> other) => _metersPerSecond.CompareTo(other._metersPerSecond);

    #endregion

    #region Formatting

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 m/s</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Speed>(Speed<TNumber> value) => Si<Speed>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider)
    {
        var unitAbbreviation = GetUnitAbbreviation(_unit);
        return $"{Value.ToString(format, formatProvider)} {unitAbbreviation}";
    }

    private static string GetUnitAbbreviation(SpeedUnit unit) => unit switch
    {
        SpeedUnit.MeterPerSecond => "m/s",
        SpeedUnit.KilometerPerHour => "km/h",
        SpeedUnit.MilePerHour => "mph",
        SpeedUnit.FootPerSecond => "ft/s",
        SpeedUnit.CentimeterPerSecond => "cm/s",
        SpeedUnit.Knot => "kn",
        _ => unit.ToString()
    };

    #endregion
}
