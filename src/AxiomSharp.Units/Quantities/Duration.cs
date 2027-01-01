using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Duration - base dimension T.
/// </summary>
public enum DurationUnit
{
    /// <summary>Second (s); the base unit (values are stored internally in this unit).</summary>
    Second,
    /// <summary>Millisecond (ms); 1 ms = $10^{-3}$ s.</summary>
    Millisecond,
    /// <summary>Microsecond (μs); 1 μs = $10^{-6}$ s.</summary>
    Microsecond,
    /// <summary>Nanosecond (ns); 1 ns = $10^{-9}$ s.</summary>
    Nanosecond,
    /// <summary>Minute (min); 1 min = 60 s.</summary>
    Minute,
    /// <summary>Hour (h); 1 h = 3600 s.</summary>
    Hour,
    /// <summary>Day (d); 1 d = 86400 s.</summary>
    Day,
    /// <summary>Week (w); 1 w = 604800 s.</summary>
    Week,
    /// <summary>Picosecond (ps); 1 ps = $10^{-12}$ s.</summary>
    Picosecond,
    /// <summary>Julian year (yr); 1 yr = 365.25 d = 31557600 s.</summary>
    JulianYear
}

/// <summary>
/// Represents a duration (time) quantity - base dimension.
/// </summary>
/// <typeparam name="TNumber">The numeric type (double, Rational, Complex, etc.)</typeparam>
public readonly struct Duration<TNumber> :
    IArithmeticQuantity<Duration<TNumber>, DurationUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Duration<TNumber>>,
    IFormattable,
    IEquatable<Duration<TNumber>>,
    IComparable<Duration<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of duration (see <see cref="Dimensions.TimeDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.TimeDimension;

    /// <summary>This duration as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.TimeDimension);

    /// <summary>The dimension of every duration.</summary>
    public static Dimensions QuantityDimensions => Dimensions.TimeDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension duration (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Duration<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.TimeDimension, "duration"), default(Duration<TNumber>).BaseUnit);

    private readonly TNumber _seconds;
    private readonly DurationUnit _unit;

    /// <summary>Creates a duration from a value given in Julian years of 365.25 days (yr).</summary>
    public static Duration<TNumber> FromJulianYears(TNumber julianYears) => new(julianYears, DurationUnit.JulianYear);
    /// <summary>Creates a duration from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (s) on construction.</summary>
    public Duration(TNumber value, DurationUnit unit)
    {
        _unit = unit;
        _seconds = ToBaseUnit(value, unit);
    }

    private Duration(TNumber seconds)
    {
        _seconds = seconds;
        _unit = DurationUnit.Second;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this duration expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this duration is expressed in (display unit; the stored value is always in the base unit).</summary>
    public DurationUnit Unit => _unit;
    /// <summary>Gets the base unit of duration: <see cref="DurationUnit.Second"/> (s).</summary>
    public DurationUnit BaseUnit => DurationUnit.Second;

    /// <summary>Returns this duration re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Duration<TNumber> ToUnit(DurationUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Duration<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Duration<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Duration<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this duration expressed in <paramref name="unit"/>.</summary>
    public TNumber As(DurationUnit unit) => FromBaseUnit(_seconds, unit);
    /// <summary>Gets the numeric value in the base unit (s).</summary>
    public TNumber AsBaseUnit() => _seconds;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another duration (base-unit values are added).</summary>
    public Duration<TNumber> Add(Duration<TNumber> other) => new(_seconds + other._seconds);
    /// <summary>Subtracts another duration (base-unit values are subtracted).</summary>
    public Duration<TNumber> Subtract(Duration<TNumber> other) => new(_seconds - other._seconds);
    /// <summary>Multiplies the duration by a scalar.</summary>
    public Duration<TNumber> MultiplyBy(TNumber scalar) => new(_seconds * scalar);
    /// <summary>Divides the duration by a scalar.</summary>
    public Duration<TNumber> DivideBy(TNumber scalar) => new(_seconds / scalar);
    /// <summary>Returns the negated duration.</summary>
    public Duration<TNumber> Negate() => new(-_seconds);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a duration from a value given in second (s).</summary>
    public static Duration<TNumber> FromSeconds(TNumber seconds) => new(seconds, DurationUnit.Second);
    /// <summary>Creates a duration from a value given in millisecond (ms).</summary>
    public static Duration<TNumber> FromMilliseconds(TNumber milliseconds) => new(milliseconds, DurationUnit.Millisecond);
    /// <summary>Creates a duration from a value given in minute (min).</summary>
    public static Duration<TNumber> FromMinutes(TNumber minutes) => new(minutes, DurationUnit.Minute);
    /// <summary>Creates a duration from a value given in hour (h).</summary>
    public static Duration<TNumber> FromHours(TNumber hours) => new(hours, DurationUnit.Hour);
    /// <summary>Creates a duration from a value given in day (d).</summary>
    public static Duration<TNumber> FromDays(TNumber days) => new(days, DurationUnit.Day);

    #endregion

    #region Properties

    /// <summary>Gets the value of this duration in second (s).</summary>
    public TNumber Seconds => As(DurationUnit.Second);
    /// <summary>Gets the value of this duration in millisecond (ms).</summary>
    public TNumber Milliseconds => As(DurationUnit.Millisecond);
    /// <summary>Gets the value of this duration in minute (min).</summary>
    public TNumber Minutes => As(DurationUnit.Minute);
    /// <summary>Gets the value of this duration in hour (h).</summary>
    public TNumber Hours => As(DurationUnit.Hour);
    /// <summary>Gets the value of this duration in day (d).</summary>
    public TNumber Days => As(DurationUnit.Day);
    /// <summary>Gets the value of this duration in Julian years of 365.25 days (yr).</summary>
    public TNumber JulianYears => As(DurationUnit.JulianYear);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(DurationUnit unit) => TypedUnits.Factor<TNumber, DurationUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, DurationUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber seconds, DurationUnit unit) => seconds / Factor(unit);

    #endregion

    #region Operators

    /// <summary>Adds two duration values (in the base unit).</summary>
    public static Duration<TNumber> operator +(Duration<TNumber> left, Duration<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right duration from the left one (in the base unit).</summary>
    public static Duration<TNumber> operator -(Duration<TNumber> left, Duration<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a duration by a scalar.</summary>
    public static Duration<TNumber> operator *(Duration<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a duration.</summary>
    public static Duration<TNumber> operator *(TNumber left, Duration<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a duration by a scalar.</summary>
    public static Duration<TNumber> operator /(Duration<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two duration values: $q = a / b$.</summary>
    public static TNumber operator /(Duration<TNumber> left, Duration<TNumber> right) => left._seconds / right._seconds;
    /// <summary>Unary minus: the negated duration.</summary>
    public static Duration<TNumber> operator -(Duration<TNumber> duration) => duration.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Duration<TNumber> left, Duration<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Duration<TNumber> left, Duration<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Duration<TNumber> left, Duration<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Duration<TNumber> left, Duration<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Duration<TNumber> left, Duration<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Duration<TNumber> left, Duration<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two duration values have equal base-unit values.</summary>
    public bool Equals(Duration<TNumber> other) => _seconds.Equals(other._seconds);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Duration<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _seconds.GetHashCode();
    /// <summary>Compares two duration values by their base-unit values.</summary>
    public int CompareTo(Duration<TNumber> other) => _seconds.CompareTo(other._seconds);

    #endregion

    #region Formatting

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 s</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Duration>(Duration<TNumber> value) => Si<Duration>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider)
    {
        var unitAbbreviation = GetUnitAbbreviation(_unit);
        return $"{Value.ToString(format, formatProvider)} {unitAbbreviation}";
    }

    private static string GetUnitAbbreviation(DurationUnit unit) => unit switch
    {
        DurationUnit.Second => "s",
        DurationUnit.Millisecond => "ms",
        DurationUnit.Microsecond => "μs",
        DurationUnit.Nanosecond => "ns",
        DurationUnit.Picosecond => "ps",
        DurationUnit.JulianYear => "yr",
        DurationUnit.Minute => "min",
        DurationUnit.Hour => "h",
        DurationUnit.Day => "d",
        DurationUnit.Week => "w",
        _ => unit.ToString()
    };

    #endregion
}
