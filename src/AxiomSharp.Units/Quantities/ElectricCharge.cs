using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for ElectricCharge - derived dimension IT.
/// </summary>
public enum ElectricChargeUnit
{
    /// <summary>Coulomb (C); the base unit (values are stored internally in this unit).</summary>
    Coulomb,
    /// <summary>Millicoulomb (mC); 1 mC = $10^{-3}$ C.</summary>
    Millicoulomb,
    /// <summary>Microcoulomb (μC); 1 μC = $10^{-6}$ C.</summary>
    Microcoulomb,
    /// <summary>Nanocoulomb (nC); 1 nC = $10^{-9}$ C.</summary>
    Nanocoulomb,
    /// <summary>Ampere-hour (Ah); 1 Ah = 3600 C.</summary>
    AmpereHour,
    /// <summary>Milliampere-hour (mAh); 1 mAh = 3.6 C.</summary>
    MilliampereHour,
    /// <summary>Elementary charge $e$ (e); 1 e = $1.602176634\times10^{-19}$ C.</summary>
    ElectronCharge
}

/// <summary>
/// Represents electric charge quantity (Current × Time) - derived quantity.
/// Q = I × t
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct ElectricCharge<TNumber> :
    IArithmeticQuantity<ElectricCharge<TNumber>, ElectricChargeUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<ElectricCharge<TNumber>>,
    IFormattable,
    IEquatable<ElectricCharge<TNumber>>,
    IComparable<ElectricCharge<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of electric charge (see <see cref="Dimensions.ElectricChargeDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.ElectricChargeDimension;

    /// <summary>This electric charge as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.ElectricChargeDimension);

    /// <summary>The dimension of every electric charge.</summary>
    public static Dimensions QuantityDimensions => Dimensions.ElectricChargeDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension electric charge (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static ElectricCharge<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.ElectricChargeDimension, "electric charge"), default(ElectricCharge<TNumber>).BaseUnit);

    private readonly TNumber _coulombs;
    private readonly ElectricChargeUnit _unit;

    /// <summary>Creates a electric charge from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (C) on construction.</summary>
    public ElectricCharge(TNumber value, ElectricChargeUnit unit)
    {
        _unit = unit;
        _coulombs = ToBaseUnit(value, unit);
    }

    private ElectricCharge(TNumber coulombs)
    {
        _coulombs = coulombs;
        _unit = ElectricChargeUnit.Coulomb;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this electric charge expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this electric charge is expressed in (display unit; the stored value is always in the base unit).</summary>
    public ElectricChargeUnit Unit => _unit;
    /// <summary>Gets the base unit of electric charge: <see cref="ElectricChargeUnit.Coulomb"/> (C).</summary>
    public ElectricChargeUnit BaseUnit => ElectricChargeUnit.Coulomb;

    /// <summary>Returns this electric charge re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public ElectricCharge<TNumber> ToUnit(ElectricChargeUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new ElectricCharge<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new ElectricCharge<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new ElectricCharge<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this electric charge expressed in <paramref name="unit"/>.</summary>
    public TNumber As(ElectricChargeUnit unit) => FromBaseUnit(_coulombs, unit);
    /// <summary>Gets the numeric value in the base unit (C).</summary>
    public TNumber AsBaseUnit() => _coulombs;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another electric charge (base-unit values are added).</summary>
    public ElectricCharge<TNumber> Add(ElectricCharge<TNumber> other) => new(_coulombs + other._coulombs);
    /// <summary>Subtracts another electric charge (base-unit values are subtracted).</summary>
    public ElectricCharge<TNumber> Subtract(ElectricCharge<TNumber> other) => new(_coulombs - other._coulombs);
    /// <summary>Multiplies the electric charge by a scalar.</summary>
    public ElectricCharge<TNumber> MultiplyBy(TNumber scalar) => new(_coulombs * scalar);
    /// <summary>Divides the electric charge by a scalar.</summary>
    public ElectricCharge<TNumber> DivideBy(TNumber scalar) => new(_coulombs / scalar);
    /// <summary>Returns the negated electric charge.</summary>
    public ElectricCharge<TNumber> Negate() => new(-_coulombs);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a electric charge from a value given in coulomb (C).</summary>
    public static ElectricCharge<TNumber> FromCoulombs(TNumber coulombs) => new(coulombs, ElectricChargeUnit.Coulomb);
    /// <summary>Creates a electric charge from a value given in ampere-hour (Ah).</summary>
    public static ElectricCharge<TNumber> FromAmpereHours(TNumber ampereHours) => new(ampereHours, ElectricChargeUnit.AmpereHour);
    /// <summary>Creates a electric charge from a value given in milliampere-hour (mAh).</summary>
    public static ElectricCharge<TNumber> FromMilliampereHours(TNumber milliampereHours) => new(milliampereHours, ElectricChargeUnit.MilliampereHour);

    #endregion

    #region Properties

    /// <summary>Gets the value of this electric charge in coulomb (C).</summary>
    public TNumber Coulombs => As(ElectricChargeUnit.Coulomb);
    /// <summary>Gets the value of this electric charge in ampere-hour (Ah).</summary>
    public TNumber AmpereHours => As(ElectricChargeUnit.AmpereHour);
    /// <summary>Gets the value of this electric charge in milliampere-hour (mAh).</summary>
    public TNumber MilliampereHours => As(ElectricChargeUnit.MilliampereHour);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(ElectricChargeUnit unit) => TypedUnits.Factor<TNumber, ElectricChargeUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, ElectricChargeUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber coulombs, ElectricChargeUnit unit) => coulombs / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Electrical Physics!

    /// <summary>
    /// Get ElectricCurrent from ElectricCharge / Duration.
    /// From Q = I×t, we get I = Q/t
    /// </summary>
    public static ElectricCurrent<TNumber> operator /(ElectricCharge<TNumber> charge, Duration<TNumber> time)
    {
        return ElectricCurrent<TNumber>.FromAmperes(charge._coulombs / time.Seconds);
    }

    /// <summary>
    /// Get Duration from ElectricCharge / ElectricCurrent.
    /// From Q = I×t, we get t = Q/I
    /// </summary>
    public static Duration<TNumber> operator /(ElectricCharge<TNumber> charge, ElectricCurrent<TNumber> current)
    {
        return Duration<TNumber>.FromSeconds(charge._coulombs / current.Amperes);
    }

    #endregion

    #region Standard Operators

    /// <summary>Adds two electric charge values (in the base unit).</summary>
    public static ElectricCharge<TNumber> operator +(ElectricCharge<TNumber> left, ElectricCharge<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right electric charge from the left one (in the base unit).</summary>
    public static ElectricCharge<TNumber> operator -(ElectricCharge<TNumber> left, ElectricCharge<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a electric charge by a scalar.</summary>
    public static ElectricCharge<TNumber> operator *(ElectricCharge<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a electric charge.</summary>
    public static ElectricCharge<TNumber> operator *(TNumber left, ElectricCharge<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a electric charge by a scalar.</summary>
    public static ElectricCharge<TNumber> operator /(ElectricCharge<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two electric charge values: $q = a / b$.</summary>
    public static TNumber operator /(ElectricCharge<TNumber> left, ElectricCharge<TNumber> right) => left._coulombs / right._coulombs;
    /// <summary>Unary minus: the negated electric charge.</summary>
    public static ElectricCharge<TNumber> operator -(ElectricCharge<TNumber> charge) => charge.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(ElectricCharge<TNumber> left, ElectricCharge<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(ElectricCharge<TNumber> left, ElectricCharge<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(ElectricCharge<TNumber> left, ElectricCharge<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(ElectricCharge<TNumber> left, ElectricCharge<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(ElectricCharge<TNumber> left, ElectricCharge<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(ElectricCharge<TNumber> left, ElectricCharge<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two electric charge values have equal base-unit values.</summary>
    public bool Equals(ElectricCharge<TNumber> other) => _coulombs.Equals(other._coulombs);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is ElectricCharge<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _coulombs.GetHashCode();
    /// <summary>Compares two electric charge values by their base-unit values.</summary>
    public int CompareTo(ElectricCharge<TNumber> other) => _coulombs.CompareTo(other._coulombs);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 C</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<ElectricCharge>(ElectricCharge<TNumber> value) => Si<ElectricCharge>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(ElectricChargeUnit unit) => unit switch
    {
        ElectricChargeUnit.Coulomb => "C",
        ElectricChargeUnit.Millicoulomb => "mC",
        ElectricChargeUnit.Microcoulomb => "μC",
        ElectricChargeUnit.Nanocoulomb => "nC",
        ElectricChargeUnit.AmpereHour => "Ah",
        ElectricChargeUnit.MilliampereHour => "mAh",
        ElectricChargeUnit.ElectronCharge => "e",
        _ => unit.ToString()
    };
}
