using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>Units of inductance.</summary>
public enum InductanceUnit
{
    /// <summary>Henries.</summary>
    Henry,
    /// <summary>Millihenries.</summary>
    Millihenry,
    /// <summary>Microhenries.</summary>
    Microhenry,
    /// <summary>Nanohenries.</summary>
    Nanohenry,
}

/// <summary>
/// An inductance, $U = L\,\mathrm{d}I/\mathrm{d}t$.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Inductance<TNumber> :
    IArithmeticQuantity<Inductance<TNumber>, InductanceUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Inductance<TNumber>>,
    IFormattable,
    IEquatable<Inductance<TNumber>>,
    IComparable<Inductance<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of inductance (see <see cref="Inductance"/>).</summary>
    public Dimensions GetDimensions() => QuantityDimensions;

    /// <summary>This inductance as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), QuantityDimensions);

    /// <summary>The dimension of every inductance.</summary>
    public static Dimensions QuantityDimensions =>
        Dimensions.MagneticFluxDensityDimension * Dimensions.LengthDimension.Power(2) / Dimensions.ElectricCurrentDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension inductance (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Inductance<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, QuantityDimensions, "inductance"), default(Inductance<TNumber>).BaseUnit);

    private readonly TNumber _base;
    private readonly InductanceUnit _unit;

    /// <summary>Creates an inductance from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (H) on construction.</summary>
    public Inductance(TNumber value, InductanceUnit unit)
    {
        _unit = unit;
        _base = ToBaseUnit(value, unit);
    }

    private Inductance(TNumber value0)
    {
        _base = value0;
        _unit = InductanceUnit.Henry;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this inductance expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this inductance is expressed in (display unit; the stored value is always in the base unit).</summary>
    public InductanceUnit Unit => _unit;
    /// <summary>Gets the base unit of inductance: <see cref="InductanceUnit.Henry"/> (H).</summary>
    public InductanceUnit BaseUnit => InductanceUnit.Henry;

    /// <summary>Returns this inductance re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Inductance<TNumber> ToUnit(InductanceUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Inductance<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Inductance<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Inductance<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this inductance expressed in <paramref name="unit"/>.</summary>
    public TNumber As(InductanceUnit unit) => FromBaseUnit(_base, unit);
    /// <summary>Gets the numeric value in the base unit (H).</summary>
    public TNumber AsBaseUnit() => _base;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another inductance (base-unit values are added).</summary>
    public Inductance<TNumber> Add(Inductance<TNumber> other) => new(_base + other._base);
    /// <summary>Subtracts another inductance (base-unit values are subtracted).</summary>
    public Inductance<TNumber> Subtract(Inductance<TNumber> other) => new(_base - other._base);
    /// <summary>Multiplies the inductance by a scalar.</summary>
    public Inductance<TNumber> MultiplyBy(TNumber scalar) => new(_base * scalar);
    /// <summary>Divides the inductance by a scalar.</summary>
    public Inductance<TNumber> DivideBy(TNumber scalar) => new(_base / scalar);
    /// <summary>Returns the negated inductance.</summary>
    public Inductance<TNumber> Negate() => new(-_base);

    #endregion

    #region Static Factory Methods

    /// <summary>Inductance from a value in henries.</summary>
    public static Inductance<TNumber> FromHenries(TNumber value) => new(value, InductanceUnit.Henry);
    /// <summary>Inductance from a value in millihenries.</summary>
    public static Inductance<TNumber> FromMillihenries(TNumber value) => new(value, InductanceUnit.Millihenry);
    /// <summary>Inductance from a value in microhenries.</summary>
    public static Inductance<TNumber> FromMicrohenries(TNumber value) => new(value, InductanceUnit.Microhenry);
    /// <summary>Inductance from a value in nanohenries.</summary>
    public static Inductance<TNumber> FromNanohenries(TNumber value) => new(value, InductanceUnit.Nanohenry);

    #endregion

    #region Properties

    /// <summary>The value in henries.</summary>
    public TNumber Henries => As(InductanceUnit.Henry);
    /// <summary>The value in millihenries.</summary>
    public TNumber Millihenries => As(InductanceUnit.Millihenry);
    /// <summary>The value in microhenries.</summary>
    public TNumber Microhenries => As(InductanceUnit.Microhenry);
    /// <summary>The value in nanohenries.</summary>
    public TNumber Nanohenries => As(InductanceUnit.Nanohenry);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(InductanceUnit unit) => TypedUnits.Factor<TNumber, InductanceUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, InductanceUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber value0, InductanceUnit unit) => value0 / Factor(unit);

    #endregion

    #region Standard Operators

    /// <summary>Adds two inductance values (in the base unit).</summary>
    public static Inductance<TNumber> operator +(Inductance<TNumber> left, Inductance<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right inductance from the left one (in the base unit).</summary>
    public static Inductance<TNumber> operator -(Inductance<TNumber> left, Inductance<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies an inductance by a scalar.</summary>
    public static Inductance<TNumber> operator *(Inductance<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by an inductance.</summary>
    public static Inductance<TNumber> operator *(TNumber left, Inductance<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides an inductance by a scalar.</summary>
    public static Inductance<TNumber> operator /(Inductance<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two inductance values: $q = a / b$.</summary>
    public static TNumber operator /(Inductance<TNumber> left, Inductance<TNumber> right) => left._base / right._base;
    /// <summary>Unary minus: the negated inductance.</summary>
    public static Inductance<TNumber> operator -(Inductance<TNumber> resistance) => resistance.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Inductance<TNumber> left, Inductance<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Inductance<TNumber> left, Inductance<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Inductance<TNumber> left, Inductance<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Inductance<TNumber> left, Inductance<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Inductance<TNumber> left, Inductance<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Inductance<TNumber> left, Inductance<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two inductance values have equal base-unit values.</summary>
    public bool Equals(Inductance<TNumber> other) => _base.Equals(other._base);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Inductance<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _base.GetHashCode();
    /// <summary>Compares two inductance values by their base-unit values.</summary>
    public int CompareTo(Inductance<TNumber> other) => _base.CompareTo(other._base);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 unit</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    /// <summary>The value in henries, for a parameter that takes inductance.</summary>
    public static implicit operator Si<Inductance>(Inductance<TNumber> value) => Si<Inductance>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(InductanceUnit unit) => unit switch
    {
        InductanceUnit.Henry => "H",
        InductanceUnit.Millihenry => "mH",
        InductanceUnit.Microhenry => "μH",
        InductanceUnit.Nanohenry => "nH",
        _ => unit.ToString()
    };
}
