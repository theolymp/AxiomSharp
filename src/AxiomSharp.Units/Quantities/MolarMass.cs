using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for MolarMass.
/// </summary>
public enum MolarMassUnit
{
    /// <summary>KilogramsPerMole (kg/mol); the base unit (values are stored internally in this unit).</summary>
    KilogramPerMole,
    /// <summary>GramsPerMole (g/mol); 1 g/mol = $10^{-3}$ kg/mol.</summary>
    GramPerMole
}

/// <summary>
/// Represents molar mass quantity - derived quantity.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct MolarMass<TNumber> :
    IArithmeticQuantity<MolarMass<TNumber>, MolarMassUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<MolarMass<TNumber>>,
    IFormattable,
    IEquatable<MolarMass<TNumber>>,
    IComparable<MolarMass<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of molar mass.</summary>
    public Dimensions GetDimensions() => QuantityDimensions;

    /// <summary>This molar mass as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), QuantityDimensions);

    /// <summary>The dimension of every molar mass.</summary>
    public static Dimensions QuantityDimensions => Dimensions.MassDimension / Dimensions.AmountOfSubstanceDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension molar mass (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static MolarMass<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, QuantityDimensions, "molar mass"), default(MolarMass<TNumber>).BaseUnit);

    private readonly TNumber _base;
    private readonly MolarMassUnit _unit;

    /// <summary>Creates a molar mass from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (kg/mol) on construction.</summary>
    public MolarMass(TNumber value, MolarMassUnit unit)
    {
        _unit = unit;
        _base = ToBaseUnit(value, unit);
    }

    private MolarMass(TNumber value)
    {
        _base = value;
        _unit = MolarMassUnit.KilogramPerMole;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this molar mass expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this molar mass is expressed in (display unit; the stored value is always in the base unit).</summary>
    public MolarMassUnit Unit => _unit;
    /// <summary>Gets the base unit of molar mass: <see cref="MolarMassUnit.KilogramPerMole"/> (kg/mol).</summary>
    public MolarMassUnit BaseUnit => MolarMassUnit.KilogramPerMole;

    /// <summary>Returns this molar mass re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public MolarMass<TNumber> ToUnit(MolarMassUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new MolarMass<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new MolarMass<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new MolarMass<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this molar mass expressed in <paramref name="unit"/>.</summary>
    public TNumber As(MolarMassUnit unit) => FromBaseUnit(_base, unit);
    /// <summary>Gets the numeric value in the base unit (kg/mol).</summary>
    public TNumber AsBaseUnit() => _base;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another molar mass (base-unit values are added).</summary>
    public MolarMass<TNumber> Add(MolarMass<TNumber> other) => new(_base + other._base);
    /// <summary>Subtracts another molar mass (base-unit values are subtracted).</summary>
    public MolarMass<TNumber> Subtract(MolarMass<TNumber> other) => new(_base - other._base);
    /// <summary>Multiplies the molar mass by a scalar.</summary>
    public MolarMass<TNumber> MultiplyBy(TNumber scalar) => new(_base * scalar);
    /// <summary>Divides the molar mass by a scalar.</summary>
    public MolarMass<TNumber> DivideBy(TNumber scalar) => new(_base / scalar);
    /// <summary>Returns the negated molar mass.</summary>
    public MolarMass<TNumber> Negate() => new(-_base);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a molar mass from a value given in kg/mol.</summary>
    public static MolarMass<TNumber> FromKilogramsPerMole(TNumber value) => new(value, MolarMassUnit.KilogramPerMole);
    /// <summary>Creates a molar mass from a value given in g/mol.</summary>
    public static MolarMass<TNumber> FromGramsPerMole(TNumber value) => new(value, MolarMassUnit.GramPerMole);

    #endregion

    #region Properties

    /// <summary>Gets the value of this molar mass in kg/mol.</summary>
    public TNumber KilogramsPerMole => As(MolarMassUnit.KilogramPerMole);
    /// <summary>Gets the value of this molar mass in g/mol.</summary>
    public TNumber GramsPerMole => As(MolarMassUnit.GramPerMole);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(MolarMassUnit unit) => TypedUnits.Factor<TNumber, MolarMassUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, MolarMassUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber value, MolarMassUnit unit) => value / Factor(unit);

    #endregion

    #region Operations with other quantities

    /// <summary>Mass $m = M n$.</summary>
    public static Mass<TNumber> operator *(MolarMass<TNumber> molarMass, AmountOfSubstance<TNumber> amount)
        => Mass<TNumber>.FromKilograms(molarMass._base * amount.AsBaseUnit());

    #endregion

    #region Standard Operators

    /// <summary>Adds two molar mass values (in the base unit).</summary>
    public static MolarMass<TNumber> operator +(MolarMass<TNumber> left, MolarMass<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right molar mass from the left one (in the base unit).</summary>
    public static MolarMass<TNumber> operator -(MolarMass<TNumber> left, MolarMass<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a molar mass by a scalar.</summary>
    public static MolarMass<TNumber> operator *(MolarMass<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a molar mass.</summary>
    public static MolarMass<TNumber> operator *(TNumber left, MolarMass<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a molar mass by a scalar.</summary>
    public static MolarMass<TNumber> operator /(MolarMass<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two molar mass values: $q = a / b$.</summary>
    public static TNumber operator /(MolarMass<TNumber> left, MolarMass<TNumber> right) => left._base / right._base;
    /// <summary>Unary minus: the negated molar mass.</summary>
    public static MolarMass<TNumber> operator -(MolarMass<TNumber> charge) => charge.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(MolarMass<TNumber> left, MolarMass<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(MolarMass<TNumber> left, MolarMass<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(MolarMass<TNumber> left, MolarMass<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(MolarMass<TNumber> left, MolarMass<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(MolarMass<TNumber> left, MolarMass<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(MolarMass<TNumber> left, MolarMass<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two molar mass values have equal base-unit values.</summary>
    public bool Equals(MolarMass<TNumber> other) => _base.Equals(other._base);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is MolarMass<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _base.GetHashCode();
    /// <summary>Compares two molar mass values by their base-unit values.</summary>
    public int CompareTo(MolarMass<TNumber> other) => _base.CompareTo(other._base);

    #endregion

    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<MolarMass>(MolarMass<TNumber> value) => Si<MolarMass>.FromSI(value.AsBaseUnit());

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 kg/mol</c>.</summary>
    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(MolarMassUnit unit) => unit switch
    {
        MolarMassUnit.KilogramPerMole => "kg/mol",
        MolarMassUnit.GramPerMole => "g/mol",
        _ => unit.ToString()
    };
}
