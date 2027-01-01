using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// Unit enumeration for Mass - base dimension M.
/// </summary>
public enum MassUnit
{
    /// <summary>Kilogram (kg); the base unit (values are stored internally in this unit).</summary>
    Kilogram,
    /// <summary>Gram (g); 1 g = $10^{-3}$ kg.</summary>
    Gram,
    /// <summary>Milligram (mg); 1 mg = $10^{-6}$ kg.</summary>
    Milligram,
    /// <summary>Tonne (t); 1 t = $10^{3}$ kg.</summary>
    Tonne,
    /// <summary>Pound (lb); 1 lb = 0.45359237 kg.</summary>
    Pound,
    /// <summary>Ounce (oz); 1 oz = 0.0283495231 kg (value used in code, exact: 0.028349523125).</summary>
    Ounce,
    /// <summary>Stone (st); 1 st = 6.35029318 kg.</summary>
    Stone,
    /// <summary>Slug (slug); 1 slug = 14.593903 kg (value used in code, exact: 14.59390294).</summary>
    Slug
}

/// <summary>
/// Represents mass quantity - base dimension.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Mass<TNumber> :
    IArithmeticQuantity<Mass<TNumber>, MassUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Mass<TNumber>>,
    IFormattable,
    IEquatable<Mass<TNumber>>,
    IComparable<Mass<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    private readonly TNumber _kilograms;
    private readonly MassUnit _unit;

    /// <summary>Creates a mass from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (kg) on construction.</summary>
    public Mass(TNumber value, MassUnit unit)
    {
        _unit = unit;
        _kilograms = ToBaseUnit(value, unit);
    }

    private Mass(TNumber kilograms)
    {
        _kilograms = kilograms;
        _unit = MassUnit.Kilogram;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this mass expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this mass is expressed in (display unit; the stored value is always in the base unit).</summary>
    public MassUnit Unit => _unit;
    /// <summary>Gets the base unit of mass: <see cref="MassUnit.Kilogram"/> (kg).</summary>
    public MassUnit BaseUnit => MassUnit.Kilogram;

    /// <summary>Returns this mass re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Mass<TNumber> ToUnit(MassUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Mass<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Mass<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Mass<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this mass expressed in <paramref name="unit"/>.</summary>
    public TNumber As(MassUnit unit) => FromBaseUnit(_kilograms, unit);
    /// <summary>Gets the numeric value in the base unit (kg).</summary>
    public TNumber AsBaseUnit() => _kilograms;


    #endregion

    #region IDimensional Implementation

    /// <summary>Gets the SI dimension exponents of mass.</summary>
    public Dimensions GetDimensions() => Dimensions.MassDimension;

    /// <summary>This mass as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.MassDimension);

    /// <summary>The dimension of every mass.</summary>
    public static Dimensions QuantityDimensions => Dimensions.MassDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension mass (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Mass<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.MassDimension, "mass"), default(Mass<TNumber>).BaseUnit);


    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another mass (base-unit values are added).</summary>
    public Mass<TNumber> Add(Mass<TNumber> other) => new(_kilograms + other._kilograms);
    /// <summary>Subtracts another mass (base-unit values are subtracted).</summary>
    public Mass<TNumber> Subtract(Mass<TNumber> other) => new(_kilograms - other._kilograms);
    /// <summary>Multiplies the mass by a scalar.</summary>
    public Mass<TNumber> MultiplyBy(TNumber scalar) => new(_kilograms * scalar);
    /// <summary>Divides the mass by a scalar.</summary>
    public Mass<TNumber> DivideBy(TNumber scalar) => new(_kilograms / scalar);
    /// <summary>Returns the negated mass.</summary>
    public Mass<TNumber> Negate() => new(-_kilograms);

    #endregion

    #region Static Factory Methods

    /// <summary>Creates a mass from a value given in kilogram (kg).</summary>
    public static Mass<TNumber> FromKilograms(TNumber kilograms) => new(kilograms, MassUnit.Kilogram);
    /// <summary>Creates a mass from a value given in gram (g).</summary>
    public static Mass<TNumber> FromGrams(TNumber grams) => new(grams, MassUnit.Gram);
    /// <summary>Creates a mass from a value given in pound (lb).</summary>
    public static Mass<TNumber> FromPounds(TNumber pounds) => new(pounds, MassUnit.Pound);
    /// <summary>Creates a mass from a value given in tonne (t).</summary>
    public static Mass<TNumber> FromTonnes(TNumber tonnes) => new(tonnes, MassUnit.Tonne);

    #endregion

    #region Properties

    /// <summary>Gets the value of this mass in kilogram (kg).</summary>
    public TNumber Kilograms => As(MassUnit.Kilogram);
    /// <summary>Gets the value of this mass in gram (g).</summary>
    public TNumber Grams => As(MassUnit.Gram);
    /// <summary>Gets the value of this mass in pound (lb).</summary>
    public TNumber Pounds => As(MassUnit.Pound);
    /// <summary>Gets the value of this mass in tonne (t).</summary>
    public TNumber Tonnes => As(MassUnit.Tonne);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(MassUnit unit) => TypedUnits.Factor<TNumber, MassUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, MassUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber kilograms, MassUnit unit) => kilograms / Factor(unit);

    #endregion

    #region Inter-Quantity Operations - Physics Relationships!

    /// <summary>
    /// Get Force from Mass * Acceleration.
    /// This is Newton's second law: F = ma
    /// </summary>
    public static Force<TNumber> operator *(Mass<TNumber> mass, Acceleration<TNumber> acceleration)
    {
        return Force<TNumber>.FromNewtons(mass._kilograms * acceleration.MetersPerSecondSquared);
    }

    /// <summary>
    /// Get Force from Acceleration * Mass.
    /// </summary>
    public static Force<TNumber> operator *(Acceleration<TNumber> acceleration, Mass<TNumber> mass)
    {
        return mass * acceleration;
    }

    #endregion

    #region Standard Operators

    /// <summary>Adds two mass values (in the base unit).</summary>
    public static Mass<TNumber> operator +(Mass<TNumber> left, Mass<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right mass from the left one (in the base unit).</summary>
    public static Mass<TNumber> operator -(Mass<TNumber> left, Mass<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a mass by a scalar.</summary>
    public static Mass<TNumber> operator *(Mass<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a mass.</summary>
    public static Mass<TNumber> operator *(TNumber left, Mass<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a mass by a scalar.</summary>
    public static Mass<TNumber> operator /(Mass<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two mass values: $q = a / b$.</summary>
    public static TNumber operator /(Mass<TNumber> left, Mass<TNumber> right) => left._kilograms / right._kilograms;
    /// <summary>Unary minus: the negated mass.</summary>
    public static Mass<TNumber> operator -(Mass<TNumber> mass) => mass.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Mass<TNumber> left, Mass<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Mass<TNumber> left, Mass<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Mass<TNumber> left, Mass<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Mass<TNumber> left, Mass<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Mass<TNumber> left, Mass<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Mass<TNumber> left, Mass<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two mass values have equal base-unit values.</summary>
    public bool Equals(Mass<TNumber> other) => _kilograms.Equals(other._kilograms);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Mass<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _kilograms.GetHashCode();
    /// <summary>Compares two mass values by their base-unit values.</summary>
    public int CompareTo(Mass<TNumber> other) => _kilograms.CompareTo(other._kilograms);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 kg</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    public static implicit operator Si<Mass>(Mass<TNumber> value) => Si<Mass>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(MassUnit unit) => unit switch
    {
        MassUnit.Kilogram => "kg",
        MassUnit.Gram => "g",
        MassUnit.Milligram => "mg",
        MassUnit.Tonne => "t",
        MassUnit.Pound => "lb",
        MassUnit.Ounce => "oz",
        MassUnit.Stone => "st",
        MassUnit.Slug => "slug",
        _ => unit.ToString()
    };
}
