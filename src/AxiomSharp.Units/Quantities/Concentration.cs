using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Concentration.
/// </summary>
public enum ConcentrationUnit
{
    /// <summary>MolesPerCubicMeter (mol/m³); the base unit (values are stored internally in this unit).</summary>
    MolePerCubicMeter,
    /// <summary>MolesPerLiter (mol/L); 1 mol/L = 1000 mol/m³.</summary>
    MolePerLiter,
    /// <summary>MillimolesPerLiter (mmol/L); 1 mmol/L = 1 mol/m³.</summary>
    MillimolePerLiter,
    /// <summary>MicromolesPerLiter (μmol/L); 1 μmol/L = $10^{-3}$ mol/m³.</summary>
    MicromolePerLiter
}

/// <summary>
/// Represents amount concentration quantity - derived quantity.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Concentration<TNumber> :
    IArithmeticQuantity<Concentration<TNumber>, ConcentrationUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Concentration<TNumber>>,
    IFormattable,
    IEquatable<Concentration<TNumber>>,
    IComparable<Concentration<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of amount concentration.</summary>
    public Dimensions GetDimensions() => QuantityDimensions;

    /// <summary>This amount concentration as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), QuantityDimensions);

    /// <summary>The dimension of every amount concentration.</summary>
    public static Dimensions QuantityDimensions => Dimensions.AmountOfSubstanceDimension / (Dimensions.LengthDimension * Dimensions.LengthDimension * Dimensions.LengthDimension);

    /// <summary>Converts a <see cref="Quantity"/> of dimension amount concentration (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Concentration<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, QuantityDimensions, "amount concentration"), default(Concentration<TNumber>).BaseUnit);

    private readonly TNumber _base;
    private readonly ConcentrationUnit _unit;

    /// <summary>Creates an amount concentration from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (mol/m³) on construction.</summary>
    public Concentration(TNumber value, ConcentrationUnit unit)
    {
        _unit = unit;
        _base = ToBaseUnit(value, unit);
    }

    private Concentration(TNumber value)
    {
        _base = value;
        _unit = ConcentrationUnit.MolePerCubicMeter;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this amount concentration expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this amount concentration is expressed in (display unit; the stored value is always in the base unit).</summary>
    public ConcentrationUnit Unit => _unit;
    /// <summary>Gets the base unit of amount concentration: <see cref="ConcentrationUnit.MolePerCubicMeter"/> (mol/m³).</summary>
    public ConcentrationUnit BaseUnit => ConcentrationUnit.MolePerCubicMeter;

    /// <summary>Returns this amount concentration re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Concentration<TNumber> ToUnit(ConcentrationUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Concentration<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Concentration<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Concentration<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this amount concentration expressed in <paramref name="unit"/>.</summary>
    public TNumber As(ConcentrationUnit unit) => FromBaseUnit(_base, unit);
    /// <summary>Gets the numeric value in the base unit (mol/m³).</summary>
    public TNumber AsBaseUnit() => _base;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another amount concentration (base-unit values are added).</summary>
    public Concentration<TNumber> Add(Concentration<TNumber> other) => new(_base + other._base);
    /// <summary>Subtracts another amount concentration (base-unit values are subtracted).</summary>
    public Concentration<TNumber> Subtract(Concentration<TNumber> other) => new(_base - other._base);
    /// <summary>Multiplies the amount concentration by a scalar.</summary>
    public Concentration<TNumber> MultiplyBy(TNumber scalar) => new(_base * scalar);
    /// <summary>Divides the amount concentration by a scalar.</summary>
    public Concentration<TNumber> DivideBy(TNumber scalar) => new(_base / scalar);
    /// <summary>Returns the negated amount concentration.</summary>
    public Concentration<TNumber> Negate() => new(-_base);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates an amount concentration from a value given in mol/m³.</summary>
    public static Concentration<TNumber> FromMolesPerCubicMeter(TNumber value) => new(value, ConcentrationUnit.MolePerCubicMeter);
    /// <summary>Creates an amount concentration from a value given in mol/L.</summary>
    public static Concentration<TNumber> FromMolesPerLiter(TNumber value) => new(value, ConcentrationUnit.MolePerLiter);
    /// <summary>Creates an amount concentration from a value given in mmol/L.</summary>
    public static Concentration<TNumber> FromMillimolesPerLiter(TNumber value) => new(value, ConcentrationUnit.MillimolePerLiter);
    /// <summary>Creates an amount concentration from a value given in μmol/L.</summary>
    public static Concentration<TNumber> FromMicromolesPerLiter(TNumber value) => new(value, ConcentrationUnit.MicromolePerLiter);

    #endregion

    #region Properties

    /// <summary>Gets the value of this amount concentration in mol/m³.</summary>
    public TNumber MolesPerCubicMeter => As(ConcentrationUnit.MolePerCubicMeter);
    /// <summary>Gets the value of this amount concentration in mol/L.</summary>
    public TNumber MolesPerLiter => As(ConcentrationUnit.MolePerLiter);
    /// <summary>Gets the value of this amount concentration in mmol/L.</summary>
    public TNumber MillimolesPerLiter => As(ConcentrationUnit.MillimolePerLiter);
    /// <summary>Gets the value of this amount concentration in μmol/L.</summary>
    public TNumber MicromolesPerLiter => As(ConcentrationUnit.MicromolePerLiter);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(ConcentrationUnit unit) => TypedUnits.Factor<TNumber, ConcentrationUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, ConcentrationUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber value, ConcentrationUnit unit) => value / Factor(unit);

    #endregion

    #region Operations with other quantities

    /// <summary>Amount of substance $n = c V$.</summary>
    public static AmountOfSubstance<TNumber> operator *(Concentration<TNumber> concentration, Volume<TNumber> volume)
        => AmountOfSubstance<TNumber>.FromMoles(concentration._base * volume.AsBaseUnit());

    #endregion

    #region Standard Operators

    /// <summary>Adds two amount concentration values (in the base unit).</summary>
    public static Concentration<TNumber> operator +(Concentration<TNumber> left, Concentration<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right amount concentration from the left one (in the base unit).</summary>
    public static Concentration<TNumber> operator -(Concentration<TNumber> left, Concentration<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies an amount concentration by a scalar.</summary>
    public static Concentration<TNumber> operator *(Concentration<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by an amount concentration.</summary>
    public static Concentration<TNumber> operator *(TNumber left, Concentration<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides an amount concentration by a scalar.</summary>
    public static Concentration<TNumber> operator /(Concentration<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two amount concentration values: $q = a / b$.</summary>
    public static TNumber operator /(Concentration<TNumber> left, Concentration<TNumber> right) => left._base / right._base;
    /// <summary>Unary minus: the negated amount concentration.</summary>
    public static Concentration<TNumber> operator -(Concentration<TNumber> charge) => charge.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Concentration<TNumber> left, Concentration<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Concentration<TNumber> left, Concentration<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Concentration<TNumber> left, Concentration<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Concentration<TNumber> left, Concentration<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Concentration<TNumber> left, Concentration<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Concentration<TNumber> left, Concentration<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two amount concentration values have equal base-unit values.</summary>
    public bool Equals(Concentration<TNumber> other) => _base.Equals(other._base);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Concentration<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _base.GetHashCode();
    /// <summary>Compares two amount concentration values by their base-unit values.</summary>
    public int CompareTo(Concentration<TNumber> other) => _base.CompareTo(other._base);

    #endregion

    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Concentration>(Concentration<TNumber> value) => Si<Concentration>.FromSI(value.AsBaseUnit());

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 mol/m³</c>.</summary>
    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(ConcentrationUnit unit) => unit switch
    {
        ConcentrationUnit.MolePerCubicMeter => "mol/m³",
        ConcentrationUnit.MolePerLiter => "mol/L",
        ConcentrationUnit.MillimolePerLiter => "mmol/L",
        ConcentrationUnit.MicromolePerLiter => "μmol/L",
        _ => unit.ToString()
    };
}
