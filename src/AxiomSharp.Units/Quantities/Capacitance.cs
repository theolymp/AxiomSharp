using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>Units of capacitance.</summary>
public enum CapacitanceUnit
{
    /// <summary>Farads.</summary>
    Farad,
    /// <summary>Millifarads.</summary>
    Millifarad,
    /// <summary>Microfarads.</summary>
    Microfarad,
    /// <summary>Nanofarads.</summary>
    Nanofarad,
    /// <summary>Picofarads.</summary>
    Picofarad,
}

/// <summary>
/// A capacitance, $C = Q/U$.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Capacitance<TNumber> :
    IArithmeticQuantity<Capacitance<TNumber>, CapacitanceUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Capacitance<TNumber>>,
    IFormattable,
    IEquatable<Capacitance<TNumber>>,
    IComparable<Capacitance<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of capacitance (see <see cref="Dimensions.CapacitanceDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.CapacitanceDimension;

    /// <summary>This capacitance as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => Quantity.FromSI(QuantityNumbers.ToRational(AsBaseUnit()), Dimensions.CapacitanceDimension);

    /// <summary>The dimension of every capacitance.</summary>
    public static Dimensions QuantityDimensions => Dimensions.CapacitanceDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension capacitance (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Capacitance<TNumber> FromQuantity(Quantity quantity)
        => new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.CapacitanceDimension, "capacitance"), default(Capacitance<TNumber>).BaseUnit);

    private readonly TNumber _base;
    private readonly CapacitanceUnit _unit;

    /// <summary>Creates a capacitance from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (F) on construction.</summary>
    public Capacitance(TNumber value, CapacitanceUnit unit)
    {
        _unit = unit;
        _base = ToBaseUnit(value, unit);
    }

    private Capacitance(TNumber value0)
    {
        _base = value0;
        _unit = CapacitanceUnit.Farad;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this capacitance expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this capacitance is expressed in (display unit; the stored value is always in the base unit).</summary>
    public CapacitanceUnit Unit => _unit;
    /// <summary>Gets the base unit of capacitance: <see cref="CapacitanceUnit.Farad"/> (F).</summary>
    public CapacitanceUnit BaseUnit => CapacitanceUnit.Farad;

    /// <summary>Returns this capacitance re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Capacitance<TNumber> ToUnit(CapacitanceUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Capacitance<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Capacitance<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Capacitance<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this capacitance expressed in <paramref name="unit"/>.</summary>
    public TNumber As(CapacitanceUnit unit) => FromBaseUnit(_base, unit);
    /// <summary>Gets the numeric value in the base unit (F).</summary>
    public TNumber AsBaseUnit() => _base;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another capacitance (base-unit values are added).</summary>
    public Capacitance<TNumber> Add(Capacitance<TNumber> other) => new(_base + other._base);
    /// <summary>Subtracts another capacitance (base-unit values are subtracted).</summary>
    public Capacitance<TNumber> Subtract(Capacitance<TNumber> other) => new(_base - other._base);
    /// <summary>Multiplies the capacitance by a scalar.</summary>
    public Capacitance<TNumber> MultiplyBy(TNumber scalar) => new(_base * scalar);
    /// <summary>Divides the capacitance by a scalar.</summary>
    public Capacitance<TNumber> DivideBy(TNumber scalar) => new(_base / scalar);
    /// <summary>Returns the negated capacitance.</summary>
    public Capacitance<TNumber> Negate() => new(-_base);

    #endregion

    #region Static Factory Methods

    /// <summary>Capacitance from a value in farads.</summary>
    public static Capacitance<TNumber> FromFarads(TNumber value) => new(value, CapacitanceUnit.Farad);
    /// <summary>Capacitance from a value in millifarads.</summary>
    public static Capacitance<TNumber> FromMillifarads(TNumber value) => new(value, CapacitanceUnit.Millifarad);
    /// <summary>Capacitance from a value in microfarads.</summary>
    public static Capacitance<TNumber> FromMicrofarads(TNumber value) => new(value, CapacitanceUnit.Microfarad);
    /// <summary>Capacitance from a value in nanofarads.</summary>
    public static Capacitance<TNumber> FromNanofarads(TNumber value) => new(value, CapacitanceUnit.Nanofarad);
    /// <summary>Capacitance from a value in picofarads.</summary>
    public static Capacitance<TNumber> FromPicofarads(TNumber value) => new(value, CapacitanceUnit.Picofarad);

    #endregion

    #region Properties

    /// <summary>The value in farads.</summary>
    public TNumber Farads => As(CapacitanceUnit.Farad);
    /// <summary>The value in millifarads.</summary>
    public TNumber Millifarads => As(CapacitanceUnit.Millifarad);
    /// <summary>The value in microfarads.</summary>
    public TNumber Microfarads => As(CapacitanceUnit.Microfarad);
    /// <summary>The value in nanofarads.</summary>
    public TNumber Nanofarads => As(CapacitanceUnit.Nanofarad);
    /// <summary>The value in picofarads.</summary>
    public TNumber Picofarads => As(CapacitanceUnit.Picofarad);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(CapacitanceUnit unit) => TypedUnits.Factor<TNumber, CapacitanceUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, CapacitanceUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber value0, CapacitanceUnit unit) => value0 / Factor(unit);

    #endregion

    #region Standard Operators

    /// <summary>Adds two capacitance values (in the base unit).</summary>
    public static Capacitance<TNumber> operator +(Capacitance<TNumber> left, Capacitance<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right capacitance from the left one (in the base unit).</summary>
    public static Capacitance<TNumber> operator -(Capacitance<TNumber> left, Capacitance<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a capacitance by a scalar.</summary>
    public static Capacitance<TNumber> operator *(Capacitance<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a capacitance.</summary>
    public static Capacitance<TNumber> operator *(TNumber left, Capacitance<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a capacitance by a scalar.</summary>
    public static Capacitance<TNumber> operator /(Capacitance<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two capacitance values: $q = a / b$.</summary>
    public static TNumber operator /(Capacitance<TNumber> left, Capacitance<TNumber> right) => left._base / right._base;
    /// <summary>Unary minus: the negated capacitance.</summary>
    public static Capacitance<TNumber> operator -(Capacitance<TNumber> resistance) => resistance.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Capacitance<TNumber> left, Capacitance<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Capacitance<TNumber> left, Capacitance<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Capacitance<TNumber> left, Capacitance<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Capacitance<TNumber> left, Capacitance<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Capacitance<TNumber> left, Capacitance<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Capacitance<TNumber> left, Capacitance<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two capacitance values have equal base-unit values.</summary>
    public bool Equals(Capacitance<TNumber> other) => _base.Equals(other._base);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Capacitance<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _base.GetHashCode();
    /// <summary>Compares two capacitance values by their base-unit values.</summary>
    public int CompareTo(Capacitance<TNumber> other) => _base.CompareTo(other._base);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 unit</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    /// <summary>The value in farads, for a parameter that takes capacitance.</summary>
    public static implicit operator Si<Capacitance>(Capacitance<TNumber> value) => Si<Capacitance>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(CapacitanceUnit unit) => unit switch
    {
        CapacitanceUnit.Farad => "F",
        CapacitanceUnit.Millifarad => "mF",
        CapacitanceUnit.Microfarad => "μF",
        CapacitanceUnit.Nanofarad => "nF",
        CapacitanceUnit.Picofarad => "pF",
        _ => unit.ToString()
    };
}
