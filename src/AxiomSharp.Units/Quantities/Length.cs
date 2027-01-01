using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Attributes;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Length - base dimension L.
/// </summary>
public enum LengthUnit
{
    /// <summary>Meter (m); the base unit (values are stored internally in this unit).</summary>
    Meter,
    /// <summary>Kilometer (km); 1 km = $10^{3}$ m.</summary>
    Kilometer,
    /// <summary>Centimeter (cm); 1 cm = $10^{-2}$ m.</summary>
    Centimeter,
    /// <summary>Millimeter (mm); 1 mm = $10^{-3}$ m.</summary>
    Millimeter,
    /// <summary>Foot (ft); 1 ft = 0.3048 m.</summary>
    Foot,
    /// <summary>Inch (in); 1 in = 0.0254 m.</summary>
    Inch,
    /// <summary>Yard (yd); 1 yd = 0.9144 m.</summary>
    Yard,
    /// <summary>Mile (mi); 1 mi = 1609.344 m.</summary>
    Mile,
    /// <summary>Nautical Mile (nmi); 1 nmi = 1852 m.</summary>
    NauticalMile,
    /// <summary>Micrometer (µm); 1 µm = $10^{-6}$ m.</summary>
    Micrometer,
    /// <summary>Nanometer (nm); 1 nm = $10^{-9}$ m.</summary>
    Nanometer,
    /// <summary>Astronomical unit (au); 1 au = 149597870700 m.</summary>
    AstronomicalUnit,
    /// <summary>Light year (ly), the way of light in one Julian year; 1 ly = 9460730472580800 m.</summary>
    LightYear
}

/// <summary>
/// Represents a length quantity - base dimension.
/// Supports generic numeric types.
/// </summary>
/// <typeparam name="TNumber">The numeric type (double, Rational, Complex, etc.)</typeparam>
[PhysicalQuantity("Length", SIBaseUnit = "m")]
public readonly struct Length<TNumber> :
    IArithmeticQuantity<Length<TNumber>, LengthUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Length<TNumber>>,
    IFormattable,
    IEquatable<Length<TNumber>>,
    IComparable<Length<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    private readonly TNumber _meters;
    private readonly LengthUnit _unit;

    /// <summary>
    /// Creates a length with the specified value and unit.
    /// </summary>
    public Length(TNumber value, LengthUnit unit)
    {
        _unit = unit;
        _meters = ToBaseUnit(value, unit);
    }

    private Length(TNumber meters)
    {
        _meters = meters;
        _unit = LengthUnit.Meter;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this length expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this length is expressed in (display unit; the stored value is always in the base unit).</summary>
    public LengthUnit Unit => _unit;
    /// <summary>Gets the base unit of length: <see cref="LengthUnit.Meter"/> (m).</summary>
    public LengthUnit BaseUnit => LengthUnit.Meter;

    /// <summary>Returns this length re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    [UnitConversion(Description = "Convert length between different units")]
    [PerformanceCritical(ExpectedCallsPerSecond = 1000000, RequiresZeroAllocation = true)]
    public Length<TNumber> ToUnit([ExpectedUnit(typeof(LengthUnit))] LengthUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Length<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Length<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Length<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this length expressed in <paramref name="unit"/>.</summary>
    public TNumber As(LengthUnit unit) => FromBaseUnit(_meters, unit);
    /// <summary>Gets the numeric value in the base unit (m).</summary>
    public TNumber AsBaseUnit() => _meters;


    #endregion

    #region IDimensional Implementation

    /// <summary>Gets the SI dimension exponents of length.</summary>
    public Dimensions GetDimensions() => Dimensions.LengthDimension;

    /// <summary>This length as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.LengthDimension);

    /// <summary>The dimension of every length.</summary>
    public static Dimensions QuantityDimensions => Dimensions.LengthDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension length (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Length<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.LengthDimension, "length"), default(Length<TNumber>).BaseUnit);


    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another length (base-unit values are added).</summary>
    public Length<TNumber> Add(Length<TNumber> other) => new(_meters + other._meters);
    /// <summary>Subtracts another length (base-unit values are subtracted).</summary>
    public Length<TNumber> Subtract(Length<TNumber> other) => new(_meters - other._meters);
    /// <summary>Multiplies the length by a scalar.</summary>
    public Length<TNumber> MultiplyBy(TNumber scalar) => new(_meters * scalar);
    /// <summary>Divides the length by a scalar.</summary>
    public Length<TNumber> DivideBy(TNumber scalar) => new(_meters / scalar);
    /// <summary>Returns the negated length.</summary>
    public Length<TNumber> Negate() => new(-_meters);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a length from a value given in meter (m).</summary>
    public static Length<TNumber> FromMeters(TNumber meters) => new(meters, LengthUnit.Meter);
    /// <summary>Creates a length from a value given in kilometer (km).</summary>
    public static Length<TNumber> FromKilometers(TNumber kilometers) => new(kilometers, LengthUnit.Kilometer);
    /// <summary>Creates a length from a value given in centimeter (cm).</summary>
    public static Length<TNumber> FromCentimeters(TNumber centimeters) => new(centimeters, LengthUnit.Centimeter);
    /// <summary>Creates a length from a value given in millimeter (mm).</summary>
    public static Length<TNumber> FromMillimeters(TNumber millimeters) => new(millimeters, LengthUnit.Millimeter);
    /// <summary>Creates a length from a value given in foot (ft).</summary>
    public static Length<TNumber> FromFeet(TNumber feet) => new(feet, LengthUnit.Foot);
    /// <summary>Creates a length from a value given in astronomical units (au).</summary>
    public static Length<TNumber> FromAstronomicalUnits(TNumber astronomicalUnits) => new(astronomicalUnits, LengthUnit.AstronomicalUnit);
    /// <summary>Creates a length from a value given in light years (ly).</summary>
    public static Length<TNumber> FromLightYears(TNumber lightYears) => new(lightYears, LengthUnit.LightYear);
    /// <summary>Creates a length from a value given in inch (in).</summary>
    public static Length<TNumber> FromInches(TNumber inches) => new(inches, LengthUnit.Inch);
    /// <summary>Creates a length from a value given in mile (mi).</summary>
    public static Length<TNumber> FromMiles(TNumber miles) => new(miles, LengthUnit.Mile);

    #endregion

    #region Properties

    /// <summary>Gets the value of this length in meter (m).</summary>
    public TNumber Meters => As(LengthUnit.Meter);
    /// <summary>Gets the value of this length in kilometer (km).</summary>
    public TNumber Kilometers => As(LengthUnit.Kilometer);
    /// <summary>Gets the value of this length in centimeter (cm).</summary>
    public TNumber Centimeters => As(LengthUnit.Centimeter);
    /// <summary>Gets the value of this length in millimeter (mm).</summary>
    public TNumber Millimeters => As(LengthUnit.Millimeter);
    /// <summary>Gets the value of this length in astronomical units (au).</summary>
    public TNumber AstronomicalUnits => As(LengthUnit.AstronomicalUnit);
    /// <summary>Gets the value of this length in light years (ly).</summary>
    public TNumber LightYears => As(LengthUnit.LightYear);
    /// <summary>Gets the value of this length in foot (ft).</summary>
    public TNumber Feet => As(LengthUnit.Foot);
    /// <summary>Gets the value of this length in inch (in).</summary>
    public TNumber Inches => As(LengthUnit.Inch);
    /// <summary>Gets the value of this length in mile (mi).</summary>
    public TNumber Miles => As(LengthUnit.Mile);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(LengthUnit unit) => TypedUnits.Factor<TNumber, LengthUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, LengthUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber meters, LengthUnit unit) => meters / Factor(unit);

    #endregion

    #region Inter-Quantity Operations

    /// <summary>
    /// Get Speed from Length / Duration.
    /// Distance / time = speed
    /// </summary>
    public static Speed<TNumber> operator /(Length<TNumber> length, Duration<TNumber> duration)
    {
        return Speed<TNumber>.FromMetersPerSecond(length._meters / duration.Seconds);
    }

    /// <summary>
    /// Get Duration from Length / Speed.
    /// </summary>
    public static Duration<TNumber> operator /(Length<TNumber> length, Speed<TNumber> speed)
    {
        return Duration<TNumber>.FromSeconds(length._meters / speed.MetersPerSecond);
    }

    /// <summary>
    /// Get Area from Length * Length.
    /// </summary>
    [DimensionallyValidated(ExpectedResultType = typeof(Area<>),
                           DimensionalRelationship = "Area = Length × Length",
                           PreservesUnits = false)]
    [return: ExpectedDimensions(length: 2, Description = "Area has dimensions L²")]
    public static Area<TNumber> operator *(Length<TNumber> left, Length<TNumber> right)
    {
        return Area<TNumber>.FromSquareMeters(left._meters * right._meters);
    }

    #endregion

    #region Standard Operators

    /// <summary>Adds two length values (in the base unit).</summary>
    public static Length<TNumber> operator +(Length<TNumber> left, Length<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right length from the left one (in the base unit).</summary>
    public static Length<TNumber> operator -(Length<TNumber> left, Length<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a length by a scalar.</summary>
    public static Length<TNumber> operator *(Length<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a length.</summary>
    public static Length<TNumber> operator *(TNumber left, Length<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a length by a scalar.</summary>
    public static Length<TNumber> operator /(Length<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two length values: $q = a / b$.</summary>
    public static TNumber operator /(Length<TNumber> left, Length<TNumber> right) => left._meters / right._meters;
    /// <summary>Unary minus: the negated length.</summary>
    public static Length<TNumber> operator -(Length<TNumber> length) => length.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Length<TNumber> left, Length<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Length<TNumber> left, Length<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Length<TNumber> left, Length<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Length<TNumber> left, Length<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Length<TNumber> left, Length<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Length<TNumber> left, Length<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two length values have equal base-unit values.</summary>
    public bool Equals(Length<TNumber> other) => _meters.Equals(other._meters);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Length<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _meters.GetHashCode();
    /// <summary>Compares two length values by their base-unit values.</summary>
    public int CompareTo(Length<TNumber> other) => _meters.CompareTo(other._meters);

    #endregion

    #region Formatting

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 m</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Length>(Length<TNumber> value) => Si<Length>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider)
    {
        var unitAbbreviation = GetUnitAbbreviation(_unit);
        return $"{Value.ToString(format, formatProvider)} {unitAbbreviation}";
    }

    private static string GetUnitAbbreviation(LengthUnit unit) => unit switch
    {
        LengthUnit.Meter => "m",
        LengthUnit.Kilometer => "km",
        LengthUnit.Centimeter => "cm",
        LengthUnit.Millimeter => "mm",
        LengthUnit.Foot => "ft",
        LengthUnit.Inch => "in",
        LengthUnit.Yard => "yd",
        LengthUnit.Mile => "mi",
        LengthUnit.NauticalMile => "nmi",
        LengthUnit.Micrometer => "µm",
        LengthUnit.Nanometer => "nm",
        LengthUnit.AstronomicalUnit => "au",
        LengthUnit.LightYear => "ly",
        _ => unit.ToString()
    };

    #endregion
}
