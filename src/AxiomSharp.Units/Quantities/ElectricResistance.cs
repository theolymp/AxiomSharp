using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for ElectricResistance - derived dimension ML²T⁻³I⁻².
/// </summary>
public enum ElectricResistanceUnit
{
    /// <summary>Ohm (Ω); the base unit (values are stored internally in this unit).</summary>
    Ohm,
    /// <summary>Milliohm (mΩ); 1 mΩ = $10^{-3}$ Ω.</summary>
    Milliohm,
    /// <summary>Kiloohm (kΩ); 1 kΩ = $10^{3}$ Ω.</summary>
    Kiloohm,
    /// <summary>Megaohm (MΩ); 1 MΩ = $10^{6}$ Ω.</summary>
    Megaohm,
    /// <summary>Microohm (μΩ); 1 μΩ = $10^{-6}$ Ω.</summary>
    Microohm,
    /// <summary>Gigaohm (GΩ); 1 GΩ = $10^{9}$ Ω.</summary>
    Gigaohm
}

/// <summary>
/// Represents electric resistance quantity - derived quantity.
/// R = V / I (Ohm's Law)
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct ElectricResistance<TNumber> :
    IArithmeticQuantity<ElectricResistance<TNumber>, ElectricResistanceUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<ElectricResistance<TNumber>>,
    IFormattable,
    IEquatable<ElectricResistance<TNumber>>,
    IComparable<ElectricResistance<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of electric resistance (see <see cref="Dimensions.ElectricResistanceDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.ElectricResistanceDimension;

    /// <summary>This electric resistance as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.ElectricResistanceDimension);

    /// <summary>The dimension of every electric resistance.</summary>
    public static Dimensions QuantityDimensions => Dimensions.ElectricResistanceDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension electric resistance (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static ElectricResistance<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.ElectricResistanceDimension, "electric resistance"), default(ElectricResistance<TNumber>).BaseUnit);

    private readonly TNumber _ohms;
    private readonly ElectricResistanceUnit _unit;

    /// <summary>Creates a electric resistance from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (Ω) on construction.</summary>
    public ElectricResistance(TNumber value, ElectricResistanceUnit unit)
    {
        _unit = unit;
        _ohms = ToBaseUnit(value, unit);
    }

    private ElectricResistance(TNumber ohms)
    {
        _ohms = ohms;
        _unit = ElectricResistanceUnit.Ohm;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this electric resistance expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this electric resistance is expressed in (display unit; the stored value is always in the base unit).</summary>
    public ElectricResistanceUnit Unit => _unit;
    /// <summary>Gets the base unit of electric resistance: <see cref="ElectricResistanceUnit.Ohm"/> (Ω).</summary>
    public ElectricResistanceUnit BaseUnit => ElectricResistanceUnit.Ohm;

    /// <summary>Returns this electric resistance re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public ElectricResistance<TNumber> ToUnit(ElectricResistanceUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new ElectricResistance<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new ElectricResistance<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new ElectricResistance<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this electric resistance expressed in <paramref name="unit"/>.</summary>
    public TNumber As(ElectricResistanceUnit unit) => FromBaseUnit(_ohms, unit);
    /// <summary>Gets the numeric value in the base unit (Ω).</summary>
    public TNumber AsBaseUnit() => _ohms;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another electric resistance (base-unit values are added).</summary>
    public ElectricResistance<TNumber> Add(ElectricResistance<TNumber> other) => new(_ohms + other._ohms);
    /// <summary>Subtracts another electric resistance (base-unit values are subtracted).</summary>
    public ElectricResistance<TNumber> Subtract(ElectricResistance<TNumber> other) => new(_ohms - other._ohms);
    /// <summary>Multiplies the electric resistance by a scalar.</summary>
    public ElectricResistance<TNumber> MultiplyBy(TNumber scalar) => new(_ohms * scalar);
    /// <summary>Divides the electric resistance by a scalar.</summary>
    public ElectricResistance<TNumber> DivideBy(TNumber scalar) => new(_ohms / scalar);
    /// <summary>Returns the negated electric resistance.</summary>
    public ElectricResistance<TNumber> Negate() => new(-_ohms);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a electric resistance from a value given in ohm (Ω).</summary>
    public static ElectricResistance<TNumber> FromOhms(TNumber ohms) => new(ohms, ElectricResistanceUnit.Ohm);
    /// <summary>Creates a electric resistance from a value given in kiloohm (kΩ).</summary>
    public static ElectricResistance<TNumber> FromKiloohms(TNumber kiloohms) => new(kiloohms, ElectricResistanceUnit.Kiloohm);
    /// <summary>Creates a electric resistance from a value given in megaohm (MΩ).</summary>
    public static ElectricResistance<TNumber> FromMegaohms(TNumber megaohms) => new(megaohms, ElectricResistanceUnit.Megaohm);

    #endregion

    #region Properties

    /// <summary>Gets the value of this electric resistance in ohm (Ω).</summary>
    public TNumber Ohms => As(ElectricResistanceUnit.Ohm);
    /// <summary>Gets the value of this electric resistance in kiloohm (kΩ).</summary>
    public TNumber Kiloohms => As(ElectricResistanceUnit.Kiloohm);
    /// <summary>Gets the value of this electric resistance in megaohm (MΩ).</summary>
    public TNumber Megaohms => As(ElectricResistanceUnit.Megaohm);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(ElectricResistanceUnit unit) => TypedUnits.Factor<TNumber, ElectricResistanceUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, ElectricResistanceUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber ohms, ElectricResistanceUnit unit) => ohms / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Electrical Physics!

    /// <summary>
    /// Get ElectricPotential from ElectricResistance * ElectricCurrent.
    /// Ohm's Law: V = R × I
    /// </summary>
    public static ElectricPotential<TNumber> operator *(ElectricResistance<TNumber> resistance, ElectricCurrent<TNumber> current)
    {
        return ElectricPotential<TNumber>.FromVolts(resistance._ohms * current.Amperes);
    }


    #endregion

    #region Standard Operators

    /// <summary>Adds two electric resistance values (in the base unit).</summary>
    public static ElectricResistance<TNumber> operator +(ElectricResistance<TNumber> left, ElectricResistance<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right electric resistance from the left one (in the base unit).</summary>
    public static ElectricResistance<TNumber> operator -(ElectricResistance<TNumber> left, ElectricResistance<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a electric resistance by a scalar.</summary>
    public static ElectricResistance<TNumber> operator *(ElectricResistance<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a electric resistance.</summary>
    public static ElectricResistance<TNumber> operator *(TNumber left, ElectricResistance<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a electric resistance by a scalar.</summary>
    public static ElectricResistance<TNumber> operator /(ElectricResistance<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two electric resistance values: $q = a / b$.</summary>
    public static TNumber operator /(ElectricResistance<TNumber> left, ElectricResistance<TNumber> right) => left._ohms / right._ohms;
    /// <summary>Unary minus: the negated electric resistance.</summary>
    public static ElectricResistance<TNumber> operator -(ElectricResistance<TNumber> resistance) => resistance.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(ElectricResistance<TNumber> left, ElectricResistance<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(ElectricResistance<TNumber> left, ElectricResistance<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(ElectricResistance<TNumber> left, ElectricResistance<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(ElectricResistance<TNumber> left, ElectricResistance<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(ElectricResistance<TNumber> left, ElectricResistance<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(ElectricResistance<TNumber> left, ElectricResistance<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two electric resistance values have equal base-unit values.</summary>
    public bool Equals(ElectricResistance<TNumber> other) => _ohms.Equals(other._ohms);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is ElectricResistance<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _ohms.GetHashCode();
    /// <summary>Compares two electric resistance values by their base-unit values.</summary>
    public int CompareTo(ElectricResistance<TNumber> other) => _ohms.CompareTo(other._ohms);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 Ω</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<ElectricResistance>(ElectricResistance<TNumber> value) => Si<ElectricResistance>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(ElectricResistanceUnit unit) => unit switch
    {
        ElectricResistanceUnit.Ohm => "Ω",
        ElectricResistanceUnit.Milliohm => "mΩ",
        ElectricResistanceUnit.Kiloohm => "kΩ",
        ElectricResistanceUnit.Megaohm => "MΩ",
        ElectricResistanceUnit.Microohm => "μΩ",
        ElectricResistanceUnit.Gigaohm => "GΩ",
        _ => unit.ToString()
    };
}
