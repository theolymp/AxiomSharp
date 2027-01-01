using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for ElectricPotential (Voltage) - derived dimension ML²T⁻³I⁻¹.
/// </summary>
public enum ElectricPotentialUnit
{
    /// <summary>Volt (V); the base unit (values are stored internally in this unit).</summary>
    Volt,
    /// <summary>Millivolt (mV); 1 mV = $10^{-3}$ V.</summary>
    Millivolt,
    /// <summary>Kilovolt (kV); 1 kV = $10^{3}$ V.</summary>
    Kilovolt,
    /// <summary>Microvolt (μV); 1 μV = $10^{-6}$ V.</summary>
    Microvolt,
    /// <summary>Megavolt (MV); 1 MV = $10^{6}$ V.</summary>
    Megavolt,
    /// <summary>Gigavolt (GV); 1 GV = $10^{9}$ V.</summary>
    Gigavolt
}

/// <summary>
/// Represents electric potential (voltage) quantity - derived quantity.
/// V = I × R (Ohm's Law)
/// V = W / Q (Energy per unit charge)
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct ElectricPotential<TNumber> :
    IArithmeticQuantity<ElectricPotential<TNumber>, ElectricPotentialUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<ElectricPotential<TNumber>>,
    IFormattable,
    IEquatable<ElectricPotential<TNumber>>,
    IComparable<ElectricPotential<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of electric potential (see <see cref="Dimensions.ElectricPotentialDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.ElectricPotentialDimension;

    /// <summary>This electric potential as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.ElectricPotentialDimension);

    /// <summary>The dimension of every electric potential.</summary>
    public static Dimensions QuantityDimensions => Dimensions.ElectricPotentialDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension electric potential (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static ElectricPotential<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.ElectricPotentialDimension, "electric potential"), default(ElectricPotential<TNumber>).BaseUnit);

    private readonly TNumber _volts;
    private readonly ElectricPotentialUnit _unit;

    /// <summary>Creates a electric potential from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (V) on construction.</summary>
    public ElectricPotential(TNumber value, ElectricPotentialUnit unit)
    {
        _unit = unit;
        _volts = ToBaseUnit(value, unit);
    }

    private ElectricPotential(TNumber volts)
    {
        _volts = volts;
        _unit = ElectricPotentialUnit.Volt;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this electric potential expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this electric potential is expressed in (display unit; the stored value is always in the base unit).</summary>
    public ElectricPotentialUnit Unit => _unit;
    /// <summary>Gets the base unit of electric potential: <see cref="ElectricPotentialUnit.Volt"/> (V).</summary>
    public ElectricPotentialUnit BaseUnit => ElectricPotentialUnit.Volt;

    /// <summary>Returns this electric potential re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public ElectricPotential<TNumber> ToUnit(ElectricPotentialUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new ElectricPotential<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new ElectricPotential<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new ElectricPotential<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this electric potential expressed in <paramref name="unit"/>.</summary>
    public TNumber As(ElectricPotentialUnit unit) => FromBaseUnit(_volts, unit);
    /// <summary>Gets the numeric value in the base unit (V).</summary>
    public TNumber AsBaseUnit() => _volts;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another electric potential (base-unit values are added).</summary>
    public ElectricPotential<TNumber> Add(ElectricPotential<TNumber> other) => new(_volts + other._volts);
    /// <summary>Subtracts another electric potential (base-unit values are subtracted).</summary>
    public ElectricPotential<TNumber> Subtract(ElectricPotential<TNumber> other) => new(_volts - other._volts);
    /// <summary>Multiplies the electric potential by a scalar.</summary>
    public ElectricPotential<TNumber> MultiplyBy(TNumber scalar) => new(_volts * scalar);
    /// <summary>Divides the electric potential by a scalar.</summary>
    public ElectricPotential<TNumber> DivideBy(TNumber scalar) => new(_volts / scalar);
    /// <summary>Returns the negated electric potential.</summary>
    public ElectricPotential<TNumber> Negate() => new(-_volts);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a electric potential from a value given in volt (V).</summary>
    public static ElectricPotential<TNumber> FromVolts(TNumber volts) => new(volts, ElectricPotentialUnit.Volt);
    /// <summary>Creates a electric potential from a value given in millivolt (mV).</summary>
    public static ElectricPotential<TNumber> FromMillivolts(TNumber millivolts) => new(millivolts, ElectricPotentialUnit.Millivolt);
    /// <summary>Creates a electric potential from a value given in kilovolt (kV).</summary>
    public static ElectricPotential<TNumber> FromKilovolts(TNumber kilovolts) => new(kilovolts, ElectricPotentialUnit.Kilovolt);

    #endregion

    #region Properties

    /// <summary>Gets the value of this electric potential in volt (V).</summary>
    public TNumber Volts => As(ElectricPotentialUnit.Volt);
    /// <summary>Gets the value of this electric potential in millivolt (mV).</summary>
    public TNumber Millivolts => As(ElectricPotentialUnit.Millivolt);
    /// <summary>Gets the value of this electric potential in kilovolt (kV).</summary>
    public TNumber Kilovolts => As(ElectricPotentialUnit.Kilovolt);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(ElectricPotentialUnit unit) => TypedUnits.Factor<TNumber, ElectricPotentialUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, ElectricPotentialUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber volts, ElectricPotentialUnit unit) => volts / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Electrical Physics!

    /// <summary>
    /// Get ElectricCurrent from ElectricPotential / ElectricResistance.
    /// From V = I×R, we get I = V/R
    /// </summary>
    public static ElectricCurrent<TNumber> operator /(ElectricPotential<TNumber> voltage, ElectricResistance<TNumber> resistance)
    {
        return ElectricCurrent<TNumber>.FromAmperes(voltage._volts / resistance.Ohms);
    }

    /// <summary>
    /// Get ElectricResistance from ElectricPotential / ElectricCurrent.
    /// From V = I×R, we get R = V/I
    /// </summary>
    public static ElectricResistance<TNumber> operator /(ElectricPotential<TNumber> voltage, ElectricCurrent<TNumber> current)
    {
        return ElectricResistance<TNumber>.FromOhms(voltage._volts / current.Amperes);
    }

    /// <summary>
    /// Get Power from ElectricPotential * ElectricCurrent.
    /// P = V × I
    /// </summary>
    public static Power<TNumber> operator *(ElectricPotential<TNumber> voltage, ElectricCurrent<TNumber> current)
    {
        return Power<TNumber>.FromWatts(voltage._volts * current.Amperes);
    }


    #endregion

    #region Standard Operators

    /// <summary>Adds two electric potential values (in the base unit).</summary>
    public static ElectricPotential<TNumber> operator +(ElectricPotential<TNumber> left, ElectricPotential<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right electric potential from the left one (in the base unit).</summary>
    public static ElectricPotential<TNumber> operator -(ElectricPotential<TNumber> left, ElectricPotential<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a electric potential by a scalar.</summary>
    public static ElectricPotential<TNumber> operator *(ElectricPotential<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a electric potential.</summary>
    public static ElectricPotential<TNumber> operator *(TNumber left, ElectricPotential<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a electric potential by a scalar.</summary>
    public static ElectricPotential<TNumber> operator /(ElectricPotential<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two electric potential values: $q = a / b$.</summary>
    public static TNumber operator /(ElectricPotential<TNumber> left, ElectricPotential<TNumber> right) => left._volts / right._volts;
    /// <summary>Unary minus: the negated electric potential.</summary>
    public static ElectricPotential<TNumber> operator -(ElectricPotential<TNumber> voltage) => voltage.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(ElectricPotential<TNumber> left, ElectricPotential<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(ElectricPotential<TNumber> left, ElectricPotential<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(ElectricPotential<TNumber> left, ElectricPotential<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(ElectricPotential<TNumber> left, ElectricPotential<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(ElectricPotential<TNumber> left, ElectricPotential<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(ElectricPotential<TNumber> left, ElectricPotential<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two electric potential values have equal base-unit values.</summary>
    public bool Equals(ElectricPotential<TNumber> other) => _volts.Equals(other._volts);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is ElectricPotential<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _volts.GetHashCode();
    /// <summary>Compares two electric potential values by their base-unit values.</summary>
    public int CompareTo(ElectricPotential<TNumber> other) => _volts.CompareTo(other._volts);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 V</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<ElectricPotential>(ElectricPotential<TNumber> value) => Si<ElectricPotential>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(ElectricPotentialUnit unit) => unit switch
    {
        ElectricPotentialUnit.Volt => "V",
        ElectricPotentialUnit.Millivolt => "mV",
        ElectricPotentialUnit.Kilovolt => "kV",
        ElectricPotentialUnit.Microvolt => "μV",
        ElectricPotentialUnit.Megavolt => "MV",
        ElectricPotentialUnit.Gigavolt => "GV",
        _ => unit.ToString()
    };
}
