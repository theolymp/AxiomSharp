using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Acceleration - derived dimension L/T².
/// </summary>
public enum AccelerationUnit
{
    /// <summary>Meter per Second Squared (m/s²); the base unit (values are stored internally in this unit).</summary>
    MeterPerSecondSquared,
    /// <summary>Foot per Second Squared (ft/s²); 1 ft/s² = 0.3048 m/s².</summary>
    FootPerSecondSquared,
    /// <summary>Standard gravity $g_n$ (g); 1 g = 9.80665 m/s².</summary>
    StandardGravity
}

/// <summary>
/// Represents acceleration quantity (Speed/Duration or Length/Duration²) - derived quantity.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Acceleration<TNumber> :
    IArithmeticQuantity<Acceleration<TNumber>, AccelerationUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Acceleration<TNumber>>,
    IFormattable,
    IEquatable<Acceleration<TNumber>>,
    IComparable<Acceleration<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of acceleration (see <see cref="Dimensions.AccelerationDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.AccelerationDimension;

    /// <summary>This acceleration as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.AccelerationDimension);

    /// <summary>The dimension of every acceleration.</summary>
    public static Dimensions QuantityDimensions => Dimensions.AccelerationDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension acceleration (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Acceleration<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.AccelerationDimension, "acceleration"), default(Acceleration<TNumber>).BaseUnit);

    private readonly TNumber _metersPerSecondSquared;
    private readonly AccelerationUnit _unit;

    /// <summary>Creates a acceleration from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (m/s²) on construction.</summary>
    public Acceleration(TNumber value, AccelerationUnit unit)
    {
        _unit = unit;
        _metersPerSecondSquared = ToBaseUnit(value, unit);
    }

    private Acceleration(TNumber metersPerSecondSquared)
    {
        _metersPerSecondSquared = metersPerSecondSquared;
        _unit = AccelerationUnit.MeterPerSecondSquared;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this acceleration expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this acceleration is expressed in (display unit; the stored value is always in the base unit).</summary>
    public AccelerationUnit Unit => _unit;
    /// <summary>Gets the base unit of acceleration: <see cref="AccelerationUnit.MeterPerSecondSquared"/> (m/s²).</summary>
    public AccelerationUnit BaseUnit => AccelerationUnit.MeterPerSecondSquared;

    /// <summary>Returns this acceleration re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Acceleration<TNumber> ToUnit(AccelerationUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Acceleration<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Acceleration<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Acceleration<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this acceleration expressed in <paramref name="unit"/>.</summary>
    public TNumber As(AccelerationUnit unit) => FromBaseUnit(_metersPerSecondSquared, unit);
    /// <summary>Gets the numeric value in the base unit (m/s²).</summary>
    public TNumber AsBaseUnit() => _metersPerSecondSquared;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another acceleration (base-unit values are added).</summary>
    public Acceleration<TNumber> Add(Acceleration<TNumber> other) => new(_metersPerSecondSquared + other._metersPerSecondSquared);
    /// <summary>Subtracts another acceleration (base-unit values are subtracted).</summary>
    public Acceleration<TNumber> Subtract(Acceleration<TNumber> other) => new(_metersPerSecondSquared - other._metersPerSecondSquared);
    /// <summary>Multiplies the acceleration by a scalar.</summary>
    public Acceleration<TNumber> MultiplyBy(TNumber scalar) => new(_metersPerSecondSquared * scalar);
    /// <summary>Divides the acceleration by a scalar.</summary>
    public Acceleration<TNumber> DivideBy(TNumber scalar) => new(_metersPerSecondSquared / scalar);
    /// <summary>Returns the negated acceleration.</summary>
    public Acceleration<TNumber> Negate() => new(-_metersPerSecondSquared);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a acceleration from a value given in meter per second squared (m/s²).</summary>
    public static Acceleration<TNumber> FromMetersPerSecondSquared(TNumber metersPerSecondSquared) => new(metersPerSecondSquared, AccelerationUnit.MeterPerSecondSquared);
    /// <summary>Creates a acceleration from a value given in standard gravity g_n (g).</summary>
    public static Acceleration<TNumber> FromStandardGravity(TNumber g) => new(g, AccelerationUnit.StandardGravity);

    #endregion

    #region Properties

    /// <summary>Gets the value of this acceleration in meter per second squared (m/s²).</summary>
    public TNumber MetersPerSecondSquared => As(AccelerationUnit.MeterPerSecondSquared);
    /// <summary>Gets the value of this acceleration in standard gravity g_n (g).</summary>
    public TNumber StandardGravity => As(AccelerationUnit.StandardGravity);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(AccelerationUnit unit) => TypedUnits.Factor<TNumber, AccelerationUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, AccelerationUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber metersPerSecondSquared, AccelerationUnit unit) => metersPerSecondSquared / Factor(unit);

    #endregion

    #region Operators

    /// <summary>Adds two acceleration values (in the base unit).</summary>
    public static Acceleration<TNumber> operator +(Acceleration<TNumber> left, Acceleration<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right acceleration from the left one (in the base unit).</summary>
    public static Acceleration<TNumber> operator -(Acceleration<TNumber> left, Acceleration<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a acceleration by a scalar.</summary>
    public static Acceleration<TNumber> operator *(Acceleration<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a acceleration.</summary>
    public static Acceleration<TNumber> operator *(TNumber left, Acceleration<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a acceleration by a scalar.</summary>
    public static Acceleration<TNumber> operator /(Acceleration<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two acceleration values: $q = a / b$.</summary>
    public static TNumber operator /(Acceleration<TNumber> left, Acceleration<TNumber> right) => left._metersPerSecondSquared / right._metersPerSecondSquared;
    /// <summary>Unary minus: the negated acceleration.</summary>
    public static Acceleration<TNumber> operator -(Acceleration<TNumber> acceleration) => acceleration.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Acceleration<TNumber> left, Acceleration<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Acceleration<TNumber> left, Acceleration<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Acceleration<TNumber> left, Acceleration<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Acceleration<TNumber> left, Acceleration<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Acceleration<TNumber> left, Acceleration<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Acceleration<TNumber> left, Acceleration<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two acceleration values have equal base-unit values.</summary>
    public bool Equals(Acceleration<TNumber> other) => _metersPerSecondSquared.Equals(other._metersPerSecondSquared);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Acceleration<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _metersPerSecondSquared.GetHashCode();
    /// <summary>Compares two acceleration values by their base-unit values.</summary>
    public int CompareTo(Acceleration<TNumber> other) => _metersPerSecondSquared.CompareTo(other._metersPerSecondSquared);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 m/s²</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Acceleration>(Acceleration<TNumber> value) => Si<Acceleration>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(AccelerationUnit unit) => unit switch
    {
        AccelerationUnit.MeterPerSecondSquared => "m/s²",
        AccelerationUnit.FootPerSecondSquared => "ft/s²",
        AccelerationUnit.StandardGravity => "g",
        _ => unit.ToString()
    };
}
