using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for AmountOfSubstance.
/// </summary>
public enum AmountOfSubstanceUnit
{
    /// <summary>Moles (mol); the base unit (values are stored internally in this unit).</summary>
    Mole,
    /// <summary>Millimoles (mmol); 1 mmol = $10^{-3}$ mol.</summary>
    Millimole,
    /// <summary>Micromoles (μmol); 1 μmol = $10^{-6}$ mol.</summary>
    Micromole,
    /// <summary>Kilomoles (kmol); 1 kmol = $10^{3}$ mol.</summary>
    Kilomole
}

/// <summary>
/// Represents amount of substance quantity - derived quantity.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct AmountOfSubstance<TNumber> :
    IArithmeticQuantity<AmountOfSubstance<TNumber>, AmountOfSubstanceUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<AmountOfSubstance<TNumber>>,
    IFormattable,
    IEquatable<AmountOfSubstance<TNumber>>,
    IComparable<AmountOfSubstance<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of amount of substance.</summary>
    public Dimensions GetDimensions() => QuantityDimensions;

    /// <summary>This amount of substance as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), QuantityDimensions);

    /// <summary>The dimension of every amount of substance.</summary>
    public static Dimensions QuantityDimensions => Dimensions.AmountOfSubstanceDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension amount of substance (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static AmountOfSubstance<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, QuantityDimensions, "amount of substance"), default(AmountOfSubstance<TNumber>).BaseUnit);

    private readonly TNumber _base;
    private readonly AmountOfSubstanceUnit _unit;

    /// <summary>Creates an amount of substance from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (mol) on construction.</summary>
    public AmountOfSubstance(TNumber value, AmountOfSubstanceUnit unit)
    {
        _unit = unit;
        _base = ToBaseUnit(value, unit);
    }

    private AmountOfSubstance(TNumber value)
    {
        _base = value;
        _unit = AmountOfSubstanceUnit.Mole;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this amount of substance expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this amount of substance is expressed in (display unit; the stored value is always in the base unit).</summary>
    public AmountOfSubstanceUnit Unit => _unit;
    /// <summary>Gets the base unit of amount of substance: <see cref="AmountOfSubstanceUnit.Mole"/> (mol).</summary>
    public AmountOfSubstanceUnit BaseUnit => AmountOfSubstanceUnit.Mole;

    /// <summary>Returns this amount of substance re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public AmountOfSubstance<TNumber> ToUnit(AmountOfSubstanceUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new AmountOfSubstance<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new AmountOfSubstance<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new AmountOfSubstance<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this amount of substance expressed in <paramref name="unit"/>.</summary>
    public TNumber As(AmountOfSubstanceUnit unit) => FromBaseUnit(_base, unit);
    /// <summary>Gets the numeric value in the base unit (mol).</summary>
    public TNumber AsBaseUnit() => _base;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another amount of substance (base-unit values are added).</summary>
    public AmountOfSubstance<TNumber> Add(AmountOfSubstance<TNumber> other) => new(_base + other._base);
    /// <summary>Subtracts another amount of substance (base-unit values are subtracted).</summary>
    public AmountOfSubstance<TNumber> Subtract(AmountOfSubstance<TNumber> other) => new(_base - other._base);
    /// <summary>Multiplies the amount of substance by a scalar.</summary>
    public AmountOfSubstance<TNumber> MultiplyBy(TNumber scalar) => new(_base * scalar);
    /// <summary>Divides the amount of substance by a scalar.</summary>
    public AmountOfSubstance<TNumber> DivideBy(TNumber scalar) => new(_base / scalar);
    /// <summary>Returns the negated amount of substance.</summary>
    public AmountOfSubstance<TNumber> Negate() => new(-_base);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates an amount of substance from a value given in mol.</summary>
    public static AmountOfSubstance<TNumber> FromMoles(TNumber value) => new(value, AmountOfSubstanceUnit.Mole);
    /// <summary>Creates an amount of substance from a value given in mmol.</summary>
    public static AmountOfSubstance<TNumber> FromMillimoles(TNumber value) => new(value, AmountOfSubstanceUnit.Millimole);
    /// <summary>Creates an amount of substance from a value given in μmol.</summary>
    public static AmountOfSubstance<TNumber> FromMicromoles(TNumber value) => new(value, AmountOfSubstanceUnit.Micromole);
    /// <summary>Creates an amount of substance from a value given in kmol.</summary>
    public static AmountOfSubstance<TNumber> FromKilomoles(TNumber value) => new(value, AmountOfSubstanceUnit.Kilomole);

    #endregion

    #region Properties

    /// <summary>Gets the value of this amount of substance in mol.</summary>
    public TNumber Moles => As(AmountOfSubstanceUnit.Mole);
    /// <summary>Gets the value of this amount of substance in mmol.</summary>
    public TNumber Millimoles => As(AmountOfSubstanceUnit.Millimole);
    /// <summary>Gets the value of this amount of substance in μmol.</summary>
    public TNumber Micromoles => As(AmountOfSubstanceUnit.Micromole);
    /// <summary>Gets the value of this amount of substance in kmol.</summary>
    public TNumber Kilomoles => As(AmountOfSubstanceUnit.Kilomole);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(AmountOfSubstanceUnit unit) => TypedUnits.Factor<TNumber, AmountOfSubstanceUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, AmountOfSubstanceUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber value, AmountOfSubstanceUnit unit) => value / Factor(unit);

    #endregion

    #region Operations with other quantities

    /// <summary>Concentration $c = n / V$.</summary>
    public static Concentration<TNumber> operator /(AmountOfSubstance<TNumber> amount, Volume<TNumber> volume)
        => Concentration<TNumber>.FromMolesPerCubicMeter(amount._base / volume.AsBaseUnit());

    #endregion

    #region Standard Operators

    /// <summary>Adds two amount of substance values (in the base unit).</summary>
    public static AmountOfSubstance<TNumber> operator +(AmountOfSubstance<TNumber> left, AmountOfSubstance<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right amount of substance from the left one (in the base unit).</summary>
    public static AmountOfSubstance<TNumber> operator -(AmountOfSubstance<TNumber> left, AmountOfSubstance<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies an amount of substance by a scalar.</summary>
    public static AmountOfSubstance<TNumber> operator *(AmountOfSubstance<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by an amount of substance.</summary>
    public static AmountOfSubstance<TNumber> operator *(TNumber left, AmountOfSubstance<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides an amount of substance by a scalar.</summary>
    public static AmountOfSubstance<TNumber> operator /(AmountOfSubstance<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two amount of substance values: $q = a / b$.</summary>
    public static TNumber operator /(AmountOfSubstance<TNumber> left, AmountOfSubstance<TNumber> right) => left._base / right._base;
    /// <summary>Unary minus: the negated amount of substance.</summary>
    public static AmountOfSubstance<TNumber> operator -(AmountOfSubstance<TNumber> charge) => charge.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(AmountOfSubstance<TNumber> left, AmountOfSubstance<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(AmountOfSubstance<TNumber> left, AmountOfSubstance<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(AmountOfSubstance<TNumber> left, AmountOfSubstance<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(AmountOfSubstance<TNumber> left, AmountOfSubstance<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(AmountOfSubstance<TNumber> left, AmountOfSubstance<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(AmountOfSubstance<TNumber> left, AmountOfSubstance<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two amount of substance values have equal base-unit values.</summary>
    public bool Equals(AmountOfSubstance<TNumber> other) => _base.Equals(other._base);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is AmountOfSubstance<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _base.GetHashCode();
    /// <summary>Compares two amount of substance values by their base-unit values.</summary>
    public int CompareTo(AmountOfSubstance<TNumber> other) => _base.CompareTo(other._base);

    #endregion

    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<AmountOfSubstance>(AmountOfSubstance<TNumber> value) => Si<AmountOfSubstance>.FromSI(value.AsBaseUnit());

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 mol</c>.</summary>
    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(AmountOfSubstanceUnit unit) => unit switch
    {
        AmountOfSubstanceUnit.Mole => "mol",
        AmountOfSubstanceUnit.Millimole => "mmol",
        AmountOfSubstanceUnit.Micromole => "μmol",
        AmountOfSubstanceUnit.Kilomole => "kmol",
        _ => unit.ToString()
    };
}
