using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for MolarEntropy.
/// </summary>
public enum MolarEntropyUnit
{
    /// <summary>JoulesPerMoleKelvin (J/(mol·K)); the base unit (values are stored internally in this unit).</summary>
    JoulePerMoleKelvin,
    /// <summary>KilojoulesPerMoleKelvin (kJ/(mol·K)); 1 kJ/(mol·K) = $10^{3}$ J/(mol·K).</summary>
    KilojoulePerMoleKelvin
}

/// <summary>
/// Represents molar entropy quantity - derived quantity.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct MolarEntropy<TNumber> :
    IArithmeticQuantity<MolarEntropy<TNumber>, MolarEntropyUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<MolarEntropy<TNumber>>,
    IFormattable,
    IEquatable<MolarEntropy<TNumber>>,
    IComparable<MolarEntropy<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of molar entropy.</summary>
    public Dimensions GetDimensions() => QuantityDimensions;

    /// <summary>This molar entropy as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), QuantityDimensions);

    /// <summary>The dimension of every molar entropy.</summary>
    public static Dimensions QuantityDimensions => Dimensions.EnergyDimension / (Dimensions.AmountOfSubstanceDimension * Dimensions.TemperatureDimension);

    /// <summary>Converts a <see cref="Quantity"/> of dimension molar entropy (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static MolarEntropy<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, QuantityDimensions, "molar entropy"), default(MolarEntropy<TNumber>).BaseUnit);

    private readonly TNumber _base;
    private readonly MolarEntropyUnit _unit;

    /// <summary>Creates a molar entropy from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (J/(mol·K)) on construction.</summary>
    public MolarEntropy(TNumber value, MolarEntropyUnit unit)
    {
        _unit = unit;
        _base = ToBaseUnit(value, unit);
    }

    private MolarEntropy(TNumber value)
    {
        _base = value;
        _unit = MolarEntropyUnit.JoulePerMoleKelvin;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this molar entropy expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this molar entropy is expressed in (display unit; the stored value is always in the base unit).</summary>
    public MolarEntropyUnit Unit => _unit;
    /// <summary>Gets the base unit of molar entropy: <see cref="MolarEntropyUnit.JoulePerMoleKelvin"/> (J/(mol·K)).</summary>
    public MolarEntropyUnit BaseUnit => MolarEntropyUnit.JoulePerMoleKelvin;

    /// <summary>Returns this molar entropy re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public MolarEntropy<TNumber> ToUnit(MolarEntropyUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new MolarEntropy<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new MolarEntropy<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new MolarEntropy<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this molar entropy expressed in <paramref name="unit"/>.</summary>
    public TNumber As(MolarEntropyUnit unit) => FromBaseUnit(_base, unit);
    /// <summary>Gets the numeric value in the base unit (J/(mol·K)).</summary>
    public TNumber AsBaseUnit() => _base;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another molar entropy (base-unit values are added).</summary>
    public MolarEntropy<TNumber> Add(MolarEntropy<TNumber> other) => new(_base + other._base);
    /// <summary>Subtracts another molar entropy (base-unit values are subtracted).</summary>
    public MolarEntropy<TNumber> Subtract(MolarEntropy<TNumber> other) => new(_base - other._base);
    /// <summary>Multiplies the molar entropy by a scalar.</summary>
    public MolarEntropy<TNumber> MultiplyBy(TNumber scalar) => new(_base * scalar);
    /// <summary>Divides the molar entropy by a scalar.</summary>
    public MolarEntropy<TNumber> DivideBy(TNumber scalar) => new(_base / scalar);
    /// <summary>Returns the negated molar entropy.</summary>
    public MolarEntropy<TNumber> Negate() => new(-_base);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a molar entropy from a value given in J/(mol·K).</summary>
    public static MolarEntropy<TNumber> FromJoulesPerMoleKelvin(TNumber value) => new(value, MolarEntropyUnit.JoulePerMoleKelvin);
    /// <summary>Creates a molar entropy from a value given in kJ/(mol·K).</summary>
    public static MolarEntropy<TNumber> FromKilojoulesPerMoleKelvin(TNumber value) => new(value, MolarEntropyUnit.KilojoulePerMoleKelvin);

    #endregion

    #region Properties

    /// <summary>Gets the value of this molar entropy in J/(mol·K).</summary>
    public TNumber JoulesPerMoleKelvin => As(MolarEntropyUnit.JoulePerMoleKelvin);
    /// <summary>Gets the value of this molar entropy in kJ/(mol·K).</summary>
    public TNumber KilojoulesPerMoleKelvin => As(MolarEntropyUnit.KilojoulePerMoleKelvin);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(MolarEntropyUnit unit) => TypedUnits.Factor<TNumber, MolarEntropyUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, MolarEntropyUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber value, MolarEntropyUnit unit) => value / Factor(unit);

    #endregion

    #region Standard Operators

    /// <summary>Adds two molar entropy values (in the base unit).</summary>
    public static MolarEntropy<TNumber> operator +(MolarEntropy<TNumber> left, MolarEntropy<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right molar entropy from the left one (in the base unit).</summary>
    public static MolarEntropy<TNumber> operator -(MolarEntropy<TNumber> left, MolarEntropy<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a molar entropy by a scalar.</summary>
    public static MolarEntropy<TNumber> operator *(MolarEntropy<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a molar entropy.</summary>
    public static MolarEntropy<TNumber> operator *(TNumber left, MolarEntropy<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a molar entropy by a scalar.</summary>
    public static MolarEntropy<TNumber> operator /(MolarEntropy<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two molar entropy values: $q = a / b$.</summary>
    public static TNumber operator /(MolarEntropy<TNumber> left, MolarEntropy<TNumber> right) => left._base / right._base;
    /// <summary>Unary minus: the negated molar entropy.</summary>
    public static MolarEntropy<TNumber> operator -(MolarEntropy<TNumber> charge) => charge.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(MolarEntropy<TNumber> left, MolarEntropy<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(MolarEntropy<TNumber> left, MolarEntropy<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(MolarEntropy<TNumber> left, MolarEntropy<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(MolarEntropy<TNumber> left, MolarEntropy<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(MolarEntropy<TNumber> left, MolarEntropy<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(MolarEntropy<TNumber> left, MolarEntropy<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two molar entropy values have equal base-unit values.</summary>
    public bool Equals(MolarEntropy<TNumber> other) => _base.Equals(other._base);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is MolarEntropy<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _base.GetHashCode();
    /// <summary>Compares two molar entropy values by their base-unit values.</summary>
    public int CompareTo(MolarEntropy<TNumber> other) => _base.CompareTo(other._base);

    #endregion

    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<MolarEntropy>(MolarEntropy<TNumber> value) => Si<MolarEntropy>.FromSI(value.AsBaseUnit());

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 J/(mol·K)</c>.</summary>
    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(MolarEntropyUnit unit) => unit switch
    {
        MolarEntropyUnit.JoulePerMoleKelvin => "J/(mol·K)",
        MolarEntropyUnit.KilojoulePerMoleKelvin => "kJ/(mol·K)",
        _ => unit.ToString()
    };
}
