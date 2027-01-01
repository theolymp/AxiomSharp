using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for VolumetricFlowRate - derived dimension L³T⁻¹.
/// </summary>
public enum VolumetricFlowRateUnit
{
    /// <summary>Cubic Meter per Second (m³/s); the base unit (values are stored internally in this unit).</summary>
    CubicMeterPerSecond,
    /// <summary>Cubic Meter per Minute (m³/min); 1 m³/min = $\frac{1}{60}$ m³/s.</summary>
    CubicMeterPerMinute,
    /// <summary>Cubic Meter per Hour (m³/h); 1 m³/h = $\frac{1}{3600}$ m³/s.</summary>
    CubicMeterPerHour,
    /// <summary>Liter per Second (L/s); 1 L/s = $10^{-3}$ m³/s.</summary>
    LiterPerSecond,
    /// <summary>Liter per Minute (L/min); 1 L/min = $10^{-3}/60$ m³/s.</summary>
    LiterPerMinute,
    /// <summary>Liter per Hour (L/h); 1 L/h = $10^{-3}/3600$ m³/s.</summary>
    LiterPerHour,
    /// <summary>Cubic Foot per Second (ft³/s); 1 ft³/s = 0.028316846592 m³/s.</summary>
    CubicFootPerSecond,
    /// <summary>Cubic Foot per Minute (CFM); 1 CFM = 0.028316846592/60 m³/s.</summary>
    CubicFootPerMinute,
    /// <summary>Gallon per Minute (GPM); 1 GPM = 0.003785411784/60 m³/s.</summary>
    GallonPerMinute,
    /// <summary>Gallon per Hour (GPH); 1 GPH = 0.003785411784/3600 m³/s.</summary>
    GallonPerHour
}

/// <summary>
/// Represents volumetric flow rate quantity - derived quantity.
/// Q = V / t (Volume per unit time)
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct VolumetricFlowRate<TNumber> :
    IArithmeticQuantity<VolumetricFlowRate<TNumber>, VolumetricFlowRateUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<VolumetricFlowRate<TNumber>>,
    IFormattable,
    IEquatable<VolumetricFlowRate<TNumber>>,
    IComparable<VolumetricFlowRate<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of volumetric flow rate (see <see cref="Dimensions.VolumetricFlowRateDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.VolumetricFlowRateDimension;

    /// <summary>This volumetric flow rate as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.VolumetricFlowRateDimension);

    /// <summary>The dimension of every volumetric flow rate.</summary>
    public static Dimensions QuantityDimensions => Dimensions.VolumetricFlowRateDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension volumetric flow rate (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static VolumetricFlowRate<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.VolumetricFlowRateDimension, "volumetric flow rate"), default(VolumetricFlowRate<TNumber>).BaseUnit);

    private readonly TNumber _cubicMetersPerSecond;
    private readonly VolumetricFlowRateUnit _unit;

    /// <summary>Creates a volumetric flow rate from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (m³/s) on construction.</summary>
    public VolumetricFlowRate(TNumber value, VolumetricFlowRateUnit unit)
    {
        _unit = unit;
        _cubicMetersPerSecond = ToBaseUnit(value, unit);
    }

    private VolumetricFlowRate(TNumber cubicMetersPerSecond)
    {
        _cubicMetersPerSecond = cubicMetersPerSecond;
        _unit = VolumetricFlowRateUnit.CubicMeterPerSecond;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this volumetric flow rate expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this volumetric flow rate is expressed in (display unit; the stored value is always in the base unit).</summary>
    public VolumetricFlowRateUnit Unit => _unit;
    /// <summary>Gets the base unit of volumetric flow rate: <see cref="VolumetricFlowRateUnit.CubicMeterPerSecond"/> (m³/s).</summary>
    public VolumetricFlowRateUnit BaseUnit => VolumetricFlowRateUnit.CubicMeterPerSecond;

    /// <summary>Returns this volumetric flow rate re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public VolumetricFlowRate<TNumber> ToUnit(VolumetricFlowRateUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new VolumetricFlowRate<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new VolumetricFlowRate<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new VolumetricFlowRate<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this volumetric flow rate expressed in <paramref name="unit"/>.</summary>
    public TNumber As(VolumetricFlowRateUnit unit) => FromBaseUnit(_cubicMetersPerSecond, unit);
    /// <summary>Gets the numeric value in the base unit (m³/s).</summary>
    public TNumber AsBaseUnit() => _cubicMetersPerSecond;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another volumetric flow rate (base-unit values are added).</summary>
    public VolumetricFlowRate<TNumber> Add(VolumetricFlowRate<TNumber> other) => new(_cubicMetersPerSecond + other._cubicMetersPerSecond);
    /// <summary>Subtracts another volumetric flow rate (base-unit values are subtracted).</summary>
    public VolumetricFlowRate<TNumber> Subtract(VolumetricFlowRate<TNumber> other) => new(_cubicMetersPerSecond - other._cubicMetersPerSecond);
    /// <summary>Multiplies the volumetric flow rate by a scalar.</summary>
    public VolumetricFlowRate<TNumber> MultiplyBy(TNumber scalar) => new(_cubicMetersPerSecond * scalar);
    /// <summary>Divides the volumetric flow rate by a scalar.</summary>
    public VolumetricFlowRate<TNumber> DivideBy(TNumber scalar) => new(_cubicMetersPerSecond / scalar);
    /// <summary>Returns the negated volumetric flow rate.</summary>
    public VolumetricFlowRate<TNumber> Negate() => new(-_cubicMetersPerSecond);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a volumetric flow rate from a value given in cubic meter per second (m³/s).</summary>
    public static VolumetricFlowRate<TNumber> FromCubicMetersPerSecond(TNumber cubicMetersPerSecond) => new(cubicMetersPerSecond, VolumetricFlowRateUnit.CubicMeterPerSecond);
    /// <summary>Creates a volumetric flow rate from a value given in liter per minute (L/min).</summary>
    public static VolumetricFlowRate<TNumber> FromLitersPerMinute(TNumber litersPerMinute) => new(litersPerMinute, VolumetricFlowRateUnit.LiterPerMinute);
    /// <summary>Creates a volumetric flow rate from a value given in gallon per minute (GPM).</summary>
    public static VolumetricFlowRate<TNumber> FromGallonsPerMinute(TNumber gallonsPerMinute) => new(gallonsPerMinute, VolumetricFlowRateUnit.GallonPerMinute);

    #endregion

    #region Properties

    /// <summary>Gets the value of this volumetric flow rate in cubic meter per second (m³/s).</summary>
    public TNumber CubicMetersPerSecond => As(VolumetricFlowRateUnit.CubicMeterPerSecond);
    /// <summary>Gets the value of this volumetric flow rate in liter per minute (L/min).</summary>
    public TNumber LitersPerMinute => As(VolumetricFlowRateUnit.LiterPerMinute);
    /// <summary>Gets the value of this volumetric flow rate in gallon per minute (GPM).</summary>
    public TNumber GallonsPerMinute => As(VolumetricFlowRateUnit.GallonPerMinute);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(VolumetricFlowRateUnit unit) => TypedUnits.Factor<TNumber, VolumetricFlowRateUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, VolumetricFlowRateUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber cubicMetersPerSecond, VolumetricFlowRateUnit unit) => cubicMetersPerSecond / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Fluid Dynamics!

    /// <summary>
    /// Get Volume from VolumetricFlowRate * Duration.
    /// V = Q × t
    /// </summary>
    public static Volume<TNumber> operator *(VolumetricFlowRate<TNumber> flowRate, Duration<TNumber> time)
    {
        return Volume<TNumber>.FromCubicMeters(flowRate._cubicMetersPerSecond * time.Seconds);
    }

    /// <summary>
    /// Get Volume from Duration * VolumetricFlowRate.
    /// </summary>
    public static Volume<TNumber> operator *(Duration<TNumber> time, VolumetricFlowRate<TNumber> flowRate)
    {
        return flowRate * time;
    }

    /// <summary>
    /// Get Duration from Volume / VolumetricFlowRate.
    /// From V = Q×t, we get t = V/Q
    /// </summary>
    public static Duration<TNumber> operator /(Volume<TNumber> volume, VolumetricFlowRate<TNumber> flowRate)
    {
        return Duration<TNumber>.FromSeconds(volume.CubicMeters / flowRate._cubicMetersPerSecond);
    }

    #endregion

    #region Standard Operators

    /// <summary>Adds two volumetric flow rate values (in the base unit).</summary>
    public static VolumetricFlowRate<TNumber> operator +(VolumetricFlowRate<TNumber> left, VolumetricFlowRate<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right volumetric flow rate from the left one (in the base unit).</summary>
    public static VolumetricFlowRate<TNumber> operator -(VolumetricFlowRate<TNumber> left, VolumetricFlowRate<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a volumetric flow rate by a scalar.</summary>
    public static VolumetricFlowRate<TNumber> operator *(VolumetricFlowRate<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a volumetric flow rate.</summary>
    public static VolumetricFlowRate<TNumber> operator *(TNumber left, VolumetricFlowRate<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a volumetric flow rate by a scalar.</summary>
    public static VolumetricFlowRate<TNumber> operator /(VolumetricFlowRate<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two volumetric flow rate values: $q = a / b$.</summary>
    public static TNumber operator /(VolumetricFlowRate<TNumber> left, VolumetricFlowRate<TNumber> right) => left._cubicMetersPerSecond / right._cubicMetersPerSecond;
    /// <summary>Unary minus: the negated volumetric flow rate.</summary>
    public static VolumetricFlowRate<TNumber> operator -(VolumetricFlowRate<TNumber> flowRate) => flowRate.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(VolumetricFlowRate<TNumber> left, VolumetricFlowRate<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(VolumetricFlowRate<TNumber> left, VolumetricFlowRate<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(VolumetricFlowRate<TNumber> left, VolumetricFlowRate<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(VolumetricFlowRate<TNumber> left, VolumetricFlowRate<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(VolumetricFlowRate<TNumber> left, VolumetricFlowRate<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(VolumetricFlowRate<TNumber> left, VolumetricFlowRate<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two volumetric flow rate values have equal base-unit values.</summary>
    public bool Equals(VolumetricFlowRate<TNumber> other) => _cubicMetersPerSecond.Equals(other._cubicMetersPerSecond);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is VolumetricFlowRate<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _cubicMetersPerSecond.GetHashCode();
    /// <summary>Compares two volumetric flow rate values by their base-unit values.</summary>
    public int CompareTo(VolumetricFlowRate<TNumber> other) => _cubicMetersPerSecond.CompareTo(other._cubicMetersPerSecond);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 m³/s</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<VolumetricFlowRate>(VolumetricFlowRate<TNumber> value) => Si<VolumetricFlowRate>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(VolumetricFlowRateUnit unit) => unit switch
    {
        VolumetricFlowRateUnit.CubicMeterPerSecond => "m³/s",
        VolumetricFlowRateUnit.CubicMeterPerMinute => "m³/min",
        VolumetricFlowRateUnit.CubicMeterPerHour => "m³/h",
        VolumetricFlowRateUnit.LiterPerSecond => "L/s",
        VolumetricFlowRateUnit.LiterPerMinute => "L/min",
        VolumetricFlowRateUnit.LiterPerHour => "L/h",
        VolumetricFlowRateUnit.CubicFootPerSecond => "ft³/s",
        VolumetricFlowRateUnit.CubicFootPerMinute => "CFM",
        VolumetricFlowRateUnit.GallonPerMinute => "GPM",
        VolumetricFlowRateUnit.GallonPerHour => "GPH",
        _ => unit.ToString()
    };
}
