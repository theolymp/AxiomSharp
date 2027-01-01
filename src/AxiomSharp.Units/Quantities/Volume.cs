using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Volume - derived dimension L³.
/// </summary>
public enum VolumeUnit
{
    /// <summary>Cubic Meter (m³); the base unit (values are stored internally in this unit).</summary>
    CubicMeter,
    /// <summary>Cubic Decimeter (dm³); 1 dm³ = $10^{-3}$ m³.</summary>
    CubicDecimeter,
    /// <summary>Cubic Centimeter (cm³); 1 cm³ = $10^{-6}$ m³.</summary>
    CubicCentimeter,
    /// <summary>Cubic Millimeter (mm³); 1 mm³ = $10^{-9}$ m³.</summary>
    CubicMillimeter,
    /// <summary>Liter (L); 1 L = $10^{-3}$ m³.</summary>
    Liter,
    /// <summary>Milliliter (mL); 1 mL = $10^{-6}$ m³.</summary>
    Milliliter,
    /// <summary>Cubic Inch (in³); 1 in³ = 0.000016387064 m³.</summary>
    CubicInch,
    /// <summary>Cubic Foot (ft³); 1 ft³ = 0.028316846592 m³.</summary>
    CubicFoot,
    /// <summary>Gallon (gal); 1 gal = 0.003785411784 m³.</summary>
    Gallon,
    /// <summary>Quart (qt); 1 qt = 0.000946352946 m³.</summary>
    Quart,
    /// <summary>Pint (pt); 1 pt = 0.000473176473 m³.</summary>
    Pint
}

/// <summary>
/// Represents volume quantity - derived quantity.
/// V = L³ (Length cubed)
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Volume<TNumber> :
    IArithmeticQuantity<Volume<TNumber>, VolumeUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Volume<TNumber>>,
    IFormattable,
    IEquatable<Volume<TNumber>>,
    IComparable<Volume<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of volume (see <see cref="Dimensions.VolumeDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.VolumeDimension;

    /// <summary>This volume as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.VolumeDimension);

    /// <summary>The dimension of every volume.</summary>
    public static Dimensions QuantityDimensions => Dimensions.VolumeDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension volume (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Volume<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.VolumeDimension, "volume"), default(Volume<TNumber>).BaseUnit);

    private readonly TNumber _cubicMeters;
    private readonly VolumeUnit _unit;

    /// <summary>Creates a volume from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (m³) on construction.</summary>
    public Volume(TNumber value, VolumeUnit unit)
    {
        _unit = unit;
        _cubicMeters = ToBaseUnit(value, unit);
    }

    private Volume(TNumber cubicMeters)
    {
        _cubicMeters = cubicMeters;
        _unit = VolumeUnit.CubicMeter;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this volume expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this volume is expressed in (display unit; the stored value is always in the base unit).</summary>
    public VolumeUnit Unit => _unit;
    /// <summary>Gets the base unit of volume: <see cref="VolumeUnit.CubicMeter"/> (m³).</summary>
    public VolumeUnit BaseUnit => VolumeUnit.CubicMeter;

    /// <summary>Returns this volume re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Volume<TNumber> ToUnit(VolumeUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Volume<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Volume<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Volume<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this volume expressed in <paramref name="unit"/>.</summary>
    public TNumber As(VolumeUnit unit) => FromBaseUnit(_cubicMeters, unit);
    /// <summary>Gets the numeric value in the base unit (m³).</summary>
    public TNumber AsBaseUnit() => _cubicMeters;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another volume (base-unit values are added).</summary>
    public Volume<TNumber> Add(Volume<TNumber> other) => new(_cubicMeters + other._cubicMeters);
    /// <summary>Subtracts another volume (base-unit values are subtracted).</summary>
    public Volume<TNumber> Subtract(Volume<TNumber> other) => new(_cubicMeters - other._cubicMeters);
    /// <summary>Multiplies the volume by a scalar.</summary>
    public Volume<TNumber> MultiplyBy(TNumber scalar) => new(_cubicMeters * scalar);
    /// <summary>Divides the volume by a scalar.</summary>
    public Volume<TNumber> DivideBy(TNumber scalar) => new(_cubicMeters / scalar);
    /// <summary>Returns the negated volume.</summary>
    public Volume<TNumber> Negate() => new(-_cubicMeters);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a volume from a value given in cubic meter (m³).</summary>
    public static Volume<TNumber> FromCubicMeters(TNumber cubicMeters) => new(cubicMeters, VolumeUnit.CubicMeter);
    /// <summary>Creates a volume from a value given in liter (L).</summary>
    public static Volume<TNumber> FromLiters(TNumber liters) => new(liters, VolumeUnit.Liter);
    /// <summary>Creates a volume from a value given in milliliter (mL).</summary>
    public static Volume<TNumber> FromMilliliters(TNumber milliliters) => new(milliliters, VolumeUnit.Milliliter);
    /// <summary>Creates a volume from a value given in cubic centimeter (cm³).</summary>
    public static Volume<TNumber> FromCubicCentimeters(TNumber cubicCentimeters) => new(cubicCentimeters, VolumeUnit.CubicCentimeter);

    #endregion

    #region Properties

    /// <summary>Gets the value of this volume in cubic meter (m³).</summary>
    public TNumber CubicMeters => As(VolumeUnit.CubicMeter);
    /// <summary>Gets the value of this volume in liter (L).</summary>
    public TNumber Liters => As(VolumeUnit.Liter);
    /// <summary>Gets the value of this volume in milliliter (mL).</summary>
    public TNumber Milliliters => As(VolumeUnit.Milliliter);
    /// <summary>Gets the value of this volume in cubic centimeter (cm³).</summary>
    public TNumber CubicCentimeters => As(VolumeUnit.CubicCentimeter);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(VolumeUnit unit) => TypedUnits.Factor<TNumber, VolumeUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, VolumeUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber cubicMeters, VolumeUnit unit) => cubicMeters / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Geometry & Thermodynamics!

    /// <summary>
    /// Get Area from Volume / Length.
    /// A = V / L (cross-sectional area)
    /// </summary>
    public static Area<TNumber> operator /(Volume<TNumber> volume, Length<TNumber> length)
    {
        return Area<TNumber>.FromSquareMeters(volume._cubicMeters / length.Meters);
    }

    /// <summary>
    /// Get Length from Volume / Area.
    /// L = V / A (height/depth)
    /// </summary>
    public static Length<TNumber> operator /(Volume<TNumber> volume, Area<TNumber> area)
    {
        return Length<TNumber>.FromMeters(volume._cubicMeters / area.SquareMeters);
    }

    /// <summary>
    /// Get VolumetricFlowRate from Volume / Duration.
    /// Q = V / t (flow rate)
    /// </summary>
    public static VolumetricFlowRate<TNumber> operator /(Volume<TNumber> volume, Duration<TNumber> time)
    {
        return VolumetricFlowRate<TNumber>.FromCubicMetersPerSecond(volume._cubicMeters / time.Seconds);
    }

    #endregion

    #region Standard Operators

    /// <summary>Adds two volume values (in the base unit).</summary>
    public static Volume<TNumber> operator +(Volume<TNumber> left, Volume<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right volume from the left one (in the base unit).</summary>
    public static Volume<TNumber> operator -(Volume<TNumber> left, Volume<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a volume by a scalar.</summary>
    public static Volume<TNumber> operator *(Volume<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a volume.</summary>
    public static Volume<TNumber> operator *(TNumber left, Volume<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a volume by a scalar.</summary>
    public static Volume<TNumber> operator /(Volume<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two volume values: $q = a / b$.</summary>
    public static TNumber operator /(Volume<TNumber> left, Volume<TNumber> right) => left._cubicMeters / right._cubicMeters;
    /// <summary>Unary minus: the negated volume.</summary>
    public static Volume<TNumber> operator -(Volume<TNumber> volume) => volume.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Volume<TNumber> left, Volume<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Volume<TNumber> left, Volume<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Volume<TNumber> left, Volume<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Volume<TNumber> left, Volume<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Volume<TNumber> left, Volume<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Volume<TNumber> left, Volume<TNumber> right) => right.CompareTo(left) <= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two volume values have equal base-unit values.</summary>
    public bool Equals(Volume<TNumber> other) => _cubicMeters.Equals(other._cubicMeters);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Volume<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _cubicMeters.GetHashCode();
    /// <summary>Compares two volume values by their base-unit values.</summary>
    public int CompareTo(Volume<TNumber> other) => _cubicMeters.CompareTo(other._cubicMeters);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 m³</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Volume>(Volume<TNumber> value) => Si<Volume>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(VolumeUnit unit) => unit switch
    {
        VolumeUnit.CubicMeter => "m³",
        VolumeUnit.CubicDecimeter => "dm³",
        VolumeUnit.CubicCentimeter => "cm³",
        VolumeUnit.CubicMillimeter => "mm³",
        VolumeUnit.Liter => "L",
        VolumeUnit.Milliliter => "mL",
        VolumeUnit.CubicInch => "in³",
        VolumeUnit.CubicFoot => "ft³",
        VolumeUnit.Gallon => "gal",
        VolumeUnit.Quart => "qt",
        VolumeUnit.Pint => "pt",
        _ => unit.ToString()
    };
}
