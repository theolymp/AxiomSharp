using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for ElectricCurrent - base dimension I (Ampere).
/// </summary>
public enum ElectricCurrentUnit
{
    /// <summary>Ampere (A); the base unit (values are stored internally in this unit).</summary>
    Ampere,
    /// <summary>Milliampere (mA); 1 mA = $10^{-3}$ A.</summary>
    Milliampere,
    /// <summary>Microampere (μA); 1 μA = $10^{-6}$ A.</summary>
    Microampere,
    /// <summary>Kiloampere (kA); 1 kA = $10^{3}$ A.</summary>
    Kiloampere,
    /// <summary>Nanoampere (nA); 1 nA = $10^{-9}$ A.</summary>
    Nanoampere,
    /// <summary>Picoampere (pA); 1 pA = $10^{-12}$ A.</summary>
    Picoampere
}

/// <summary>
/// Represents electric current quantity - base dimension in SI system.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct ElectricCurrent<TNumber> :
    IArithmeticQuantity<ElectricCurrent<TNumber>, ElectricCurrentUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<ElectricCurrent<TNumber>>,
    IFormattable,
    IEquatable<ElectricCurrent<TNumber>>,
    IComparable<ElectricCurrent<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of electric current (see <see cref="Dimensions.ElectricCurrentDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.ElectricCurrentDimension;

    /// <summary>This electric current as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.ElectricCurrentDimension);

    /// <summary>The dimension of every electric current.</summary>
    public static Dimensions QuantityDimensions => Dimensions.ElectricCurrentDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension electric current (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static ElectricCurrent<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.ElectricCurrentDimension, "electric current"), default(ElectricCurrent<TNumber>).BaseUnit);

    private readonly TNumber _amperes;
    private readonly ElectricCurrentUnit _unit;

    /// <summary>Creates a electric current from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (A) on construction.</summary>
    public ElectricCurrent(TNumber value, ElectricCurrentUnit unit)
    {
        _unit = unit;
        _amperes = ToBaseUnit(value, unit);
    }

    private ElectricCurrent(TNumber amperes)
    {
        _amperes = amperes;
        _unit = ElectricCurrentUnit.Ampere;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this electric current expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this electric current is expressed in (display unit; the stored value is always in the base unit).</summary>
    public ElectricCurrentUnit Unit => _unit;
    /// <summary>Gets the base unit of electric current: <see cref="ElectricCurrentUnit.Ampere"/> (A).</summary>
    public ElectricCurrentUnit BaseUnit => ElectricCurrentUnit.Ampere;

    /// <summary>Returns this electric current re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public ElectricCurrent<TNumber> ToUnit(ElectricCurrentUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new ElectricCurrent<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new ElectricCurrent<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new ElectricCurrent<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this electric current expressed in <paramref name="unit"/>.</summary>
    public TNumber As(ElectricCurrentUnit unit) => FromBaseUnit(_amperes, unit);
    /// <summary>Gets the numeric value in the base unit (A).</summary>
    public TNumber AsBaseUnit() => _amperes;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another electric current (base-unit values are added).</summary>
    public ElectricCurrent<TNumber> Add(ElectricCurrent<TNumber> other) => new(_amperes + other._amperes);
    /// <summary>Subtracts another electric current (base-unit values are subtracted).</summary>
    public ElectricCurrent<TNumber> Subtract(ElectricCurrent<TNumber> other) => new(_amperes - other._amperes);
    /// <summary>Multiplies the electric current by a scalar.</summary>
    public ElectricCurrent<TNumber> MultiplyBy(TNumber scalar) => new(_amperes * scalar);
    /// <summary>Divides the electric current by a scalar.</summary>
    public ElectricCurrent<TNumber> DivideBy(TNumber scalar) => new(_amperes / scalar);
    /// <summary>Returns the negated electric current.</summary>
    public ElectricCurrent<TNumber> Negate() => new(-_amperes);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a electric current from a value given in ampere (A).</summary>
    public static ElectricCurrent<TNumber> FromAmperes(TNumber amperes) => new(amperes, ElectricCurrentUnit.Ampere);
    /// <summary>Creates a electric current from a value given in milliampere (mA).</summary>
    public static ElectricCurrent<TNumber> FromMilliamperes(TNumber milliamperes) => new(milliamperes, ElectricCurrentUnit.Milliampere);
    /// <summary>Creates a electric current from a value given in microampere (μA).</summary>
    public static ElectricCurrent<TNumber> FromMicroamperes(TNumber microamperes) => new(microamperes, ElectricCurrentUnit.Microampere);

    #endregion

    #region Properties

    /// <summary>Gets the value of this electric current in ampere (A).</summary>
    public TNumber Amperes => As(ElectricCurrentUnit.Ampere);
    /// <summary>Gets the value of this electric current in milliampere (mA).</summary>
    public TNumber Milliamperes => As(ElectricCurrentUnit.Milliampere);
    /// <summary>Gets the value of this electric current in microampere (μA).</summary>
    public TNumber Microamperes => As(ElectricCurrentUnit.Microampere);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(ElectricCurrentUnit unit) => TypedUnits.Factor<TNumber, ElectricCurrentUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, ElectricCurrentUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber amperes, ElectricCurrentUnit unit) => amperes / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Electrical Physics!

    /// <summary>
    /// Get ElectricCharge from ElectricCurrent * Duration.
    /// Charge = Current × Time (Q = I×t)
    /// </summary>
    public static ElectricCharge<TNumber> operator *(ElectricCurrent<TNumber> current, Duration<TNumber> time)
    {
        return ElectricCharge<TNumber>.FromCoulombs(current._amperes * time.Seconds);
    }

    /// <summary>
    /// Get ElectricCharge from Duration * ElectricCurrent.
    /// </summary>
    public static ElectricCharge<TNumber> operator *(Duration<TNumber> time, ElectricCurrent<TNumber> current)
    {
        return current * time;
    }

    /// <summary>
    /// Get ElectricPotential (Voltage) from ElectricCurrent * ElectricResistance.
    /// Ohm's Law: V = I × R
    /// </summary>
    public static ElectricPotential<TNumber> operator *(ElectricCurrent<TNumber> current, ElectricResistance<TNumber> resistance)
    {
        return ElectricPotential<TNumber>.FromVolts(current._amperes * resistance.Ohms);
    }


    #endregion

    #region Standard Operators

    /// <summary>Adds two electric current values (in the base unit).</summary>
    public static ElectricCurrent<TNumber> operator +(ElectricCurrent<TNumber> left, ElectricCurrent<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right electric current from the left one (in the base unit).</summary>
    public static ElectricCurrent<TNumber> operator -(ElectricCurrent<TNumber> left, ElectricCurrent<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a electric current by a scalar.</summary>
    public static ElectricCurrent<TNumber> operator *(ElectricCurrent<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a electric current.</summary>
    public static ElectricCurrent<TNumber> operator *(TNumber left, ElectricCurrent<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a electric current by a scalar.</summary>
    public static ElectricCurrent<TNumber> operator /(ElectricCurrent<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two electric current values: $q = a / b$.</summary>
    public static TNumber operator /(ElectricCurrent<TNumber> left, ElectricCurrent<TNumber> right) => left._amperes / right._amperes;
    /// <summary>Unary minus: the negated electric current.</summary>
    public static ElectricCurrent<TNumber> operator -(ElectricCurrent<TNumber> current) => current.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(ElectricCurrent<TNumber> left, ElectricCurrent<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(ElectricCurrent<TNumber> left, ElectricCurrent<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(ElectricCurrent<TNumber> left, ElectricCurrent<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(ElectricCurrent<TNumber> left, ElectricCurrent<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(ElectricCurrent<TNumber> left, ElectricCurrent<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(ElectricCurrent<TNumber> left, ElectricCurrent<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two electric current values have equal base-unit values.</summary>
    public bool Equals(ElectricCurrent<TNumber> other) => _amperes.Equals(other._amperes);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is ElectricCurrent<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _amperes.GetHashCode();
    /// <summary>Compares two electric current values by their base-unit values.</summary>
    public int CompareTo(ElectricCurrent<TNumber> other) => _amperes.CompareTo(other._amperes);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 A</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<ElectricCurrent>(ElectricCurrent<TNumber> value) => Si<ElectricCurrent>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(ElectricCurrentUnit unit) => unit switch
    {
        ElectricCurrentUnit.Ampere => "A",
        ElectricCurrentUnit.Milliampere => "mA",
        ElectricCurrentUnit.Microampere => "μA",
        ElectricCurrentUnit.Kiloampere => "kA",
        ElectricCurrentUnit.Nanoampere => "nA",
        ElectricCurrentUnit.Picoampere => "pA",
        _ => unit.ToString()
    };
}
