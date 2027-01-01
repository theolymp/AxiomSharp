using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for MolarEnergy.
/// </summary>
public enum MolarEnergyUnit
{
    /// <summary>JoulesPerMole (J/mol); the base unit (values are stored internally in this unit).</summary>
    JoulePerMole,
    /// <summary>KilojoulesPerMole (kJ/mol); 1 kJ/mol = $10^{3}$ J/mol.</summary>
    KilojoulePerMole
}

/// <summary>
/// Represents molar energy quantity - derived quantity.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct MolarEnergy<TNumber> :
    IArithmeticQuantity<MolarEnergy<TNumber>, MolarEnergyUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<MolarEnergy<TNumber>>,
    IFormattable,
    IEquatable<MolarEnergy<TNumber>>,
    IComparable<MolarEnergy<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of molar energy.</summary>
    public Dimensions GetDimensions() => QuantityDimensions;

    /// <summary>This molar energy as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), QuantityDimensions);

    /// <summary>The dimension of every molar energy.</summary>
    public static Dimensions QuantityDimensions => Dimensions.EnergyDimension / Dimensions.AmountOfSubstanceDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension molar energy (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static MolarEnergy<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, QuantityDimensions, "molar energy"), default(MolarEnergy<TNumber>).BaseUnit);

    private readonly TNumber _base;
    private readonly MolarEnergyUnit _unit;

    /// <summary>Creates a molar energy from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (J/mol) on construction.</summary>
    public MolarEnergy(TNumber value, MolarEnergyUnit unit)
    {
        _unit = unit;
        _base = ToBaseUnit(value, unit);
    }

    private MolarEnergy(TNumber value)
    {
        _base = value;
        _unit = MolarEnergyUnit.JoulePerMole;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this molar energy expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this molar energy is expressed in (display unit; the stored value is always in the base unit).</summary>
    public MolarEnergyUnit Unit => _unit;
    /// <summary>Gets the base unit of molar energy: <see cref="MolarEnergyUnit.JoulePerMole"/> (J/mol).</summary>
    public MolarEnergyUnit BaseUnit => MolarEnergyUnit.JoulePerMole;

    /// <summary>Returns this molar energy re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public MolarEnergy<TNumber> ToUnit(MolarEnergyUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new MolarEnergy<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new MolarEnergy<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new MolarEnergy<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this molar energy expressed in <paramref name="unit"/>.</summary>
    public TNumber As(MolarEnergyUnit unit) => FromBaseUnit(_base, unit);
    /// <summary>Gets the numeric value in the base unit (J/mol).</summary>
    public TNumber AsBaseUnit() => _base;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another molar energy (base-unit values are added).</summary>
    public MolarEnergy<TNumber> Add(MolarEnergy<TNumber> other) => new(_base + other._base);
    /// <summary>Subtracts another molar energy (base-unit values are subtracted).</summary>
    public MolarEnergy<TNumber> Subtract(MolarEnergy<TNumber> other) => new(_base - other._base);
    /// <summary>Multiplies the molar energy by a scalar.</summary>
    public MolarEnergy<TNumber> MultiplyBy(TNumber scalar) => new(_base * scalar);
    /// <summary>Divides the molar energy by a scalar.</summary>
    public MolarEnergy<TNumber> DivideBy(TNumber scalar) => new(_base / scalar);
    /// <summary>Returns the negated molar energy.</summary>
    public MolarEnergy<TNumber> Negate() => new(-_base);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a molar energy from a value given in J/mol.</summary>
    public static MolarEnergy<TNumber> FromJoulesPerMole(TNumber value) => new(value, MolarEnergyUnit.JoulePerMole);
    /// <summary>Creates a molar energy from a value given in kJ/mol.</summary>
    public static MolarEnergy<TNumber> FromKilojoulesPerMole(TNumber value) => new(value, MolarEnergyUnit.KilojoulePerMole);

    #endregion

    #region Properties

    /// <summary>Gets the value of this molar energy in J/mol.</summary>
    public TNumber JoulesPerMole => As(MolarEnergyUnit.JoulePerMole);
    /// <summary>Gets the value of this molar energy in kJ/mol.</summary>
    public TNumber KilojoulesPerMole => As(MolarEnergyUnit.KilojoulePerMole);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(MolarEnergyUnit unit) => TypedUnits.Factor<TNumber, MolarEnergyUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, MolarEnergyUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber value, MolarEnergyUnit unit) => value / Factor(unit);

    #endregion

    #region Standard Operators

    /// <summary>Adds two molar energy values (in the base unit).</summary>
    public static MolarEnergy<TNumber> operator +(MolarEnergy<TNumber> left, MolarEnergy<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right molar energy from the left one (in the base unit).</summary>
    public static MolarEnergy<TNumber> operator -(MolarEnergy<TNumber> left, MolarEnergy<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a molar energy by a scalar.</summary>
    public static MolarEnergy<TNumber> operator *(MolarEnergy<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a molar energy.</summary>
    public static MolarEnergy<TNumber> operator *(TNumber left, MolarEnergy<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a molar energy by a scalar.</summary>
    public static MolarEnergy<TNumber> operator /(MolarEnergy<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two molar energy values: $q = a / b$.</summary>
    public static TNumber operator /(MolarEnergy<TNumber> left, MolarEnergy<TNumber> right) => left._base / right._base;
    /// <summary>Unary minus: the negated molar energy.</summary>
    public static MolarEnergy<TNumber> operator -(MolarEnergy<TNumber> charge) => charge.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(MolarEnergy<TNumber> left, MolarEnergy<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(MolarEnergy<TNumber> left, MolarEnergy<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(MolarEnergy<TNumber> left, MolarEnergy<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(MolarEnergy<TNumber> left, MolarEnergy<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(MolarEnergy<TNumber> left, MolarEnergy<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(MolarEnergy<TNumber> left, MolarEnergy<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two molar energy values have equal base-unit values.</summary>
    public bool Equals(MolarEnergy<TNumber> other) => _base.Equals(other._base);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is MolarEnergy<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _base.GetHashCode();
    /// <summary>Compares two molar energy values by their base-unit values.</summary>
    public int CompareTo(MolarEnergy<TNumber> other) => _base.CompareTo(other._base);

    #endregion

    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<MolarEnergy>(MolarEnergy<TNumber> value) => Si<MolarEnergy>.FromSI(value.AsBaseUnit());

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 J/mol</c>.</summary>
    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(MolarEnergyUnit unit) => unit switch
    {
        MolarEnergyUnit.JoulePerMole => "J/mol",
        MolarEnergyUnit.KilojoulePerMole => "kJ/mol",
        _ => unit.ToString()
    };
}
