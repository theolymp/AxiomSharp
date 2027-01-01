using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>Units of angular frequency.</summary>
public enum AngularFrequencyUnit
{
    /// <summary>RadiansPerSecond.</summary>
    RadianPerSecond,
    /// <summary>KiloradiansPerSecond.</summary>
    KiloradianPerSecond,
    /// <summary>MegaradiansPerSecond.</summary>
    MegaradianPerSecond,
}

/// <summary>
/// An angular frequency $\omega = 2\pi f$ in radians per time.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct AngularFrequency<TNumber> :
    IArithmeticQuantity<AngularFrequency<TNumber>, AngularFrequencyUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<AngularFrequency<TNumber>>,
    IFormattable,
    IEquatable<AngularFrequency<TNumber>>,
    IComparable<AngularFrequency<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of angular frequency (see <see cref="Dimensions.FrequencyDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.FrequencyDimension;

    /// <summary>This angular frequency as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => new(QuantityNumbers.ToRational(AsBaseUnit()), PhysicalUnit.Parse("rad/s"));

    /// <summary>The dimension of every angular frequency.</summary>
    public static Dimensions QuantityDimensions => Dimensions.FrequencyDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension angular frequency (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static AngularFrequency<TNumber> FromQuantity(Quantity quantity)
        => quantity.Dimensions != QuantityDimensions || (SiUnits.IsAngular(quantity.Unit) && quantity.Unit.PiPower == 0)
            ? new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.FrequencyDimension, "angular frequency"), default(AngularFrequency<TNumber>).BaseUnit)
            : throw new ArgumentException($"{quantity} is not an angular frequency in rad/s: the units differ by 2 pi.", nameof(quantity));

    private readonly TNumber _base;
    private readonly AngularFrequencyUnit _unit;

    /// <summary>Creates an angular frequency from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (rad/s) on construction.</summary>
    public AngularFrequency(TNumber value, AngularFrequencyUnit unit)
    {
        _unit = unit;
        _base = ToBaseUnit(value, unit);
    }

    private AngularFrequency(TNumber value0)
    {
        _base = value0;
        _unit = AngularFrequencyUnit.RadianPerSecond;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this angular frequency expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this angular frequency is expressed in (display unit; the stored value is always in the base unit).</summary>
    public AngularFrequencyUnit Unit => _unit;
    /// <summary>Gets the base unit of angular frequency: <see cref="AngularFrequencyUnit.RadianPerSecond"/> (rad/s).</summary>
    public AngularFrequencyUnit BaseUnit => AngularFrequencyUnit.RadianPerSecond;

    /// <summary>Returns this angular frequency re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public AngularFrequency<TNumber> ToUnit(AngularFrequencyUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new AngularFrequency<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new AngularFrequency<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new AngularFrequency<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this angular frequency expressed in <paramref name="unit"/>.</summary>
    public TNumber As(AngularFrequencyUnit unit) => FromBaseUnit(_base, unit);
    /// <summary>Gets the numeric value in the base unit (rad/s).</summary>
    public TNumber AsBaseUnit() => _base;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another angular frequency (base-unit values are added).</summary>
    public AngularFrequency<TNumber> Add(AngularFrequency<TNumber> other) => new(_base + other._base);
    /// <summary>Subtracts another angular frequency (base-unit values are subtracted).</summary>
    public AngularFrequency<TNumber> Subtract(AngularFrequency<TNumber> other) => new(_base - other._base);
    /// <summary>Multiplies the angular frequency by a scalar.</summary>
    public AngularFrequency<TNumber> MultiplyBy(TNumber scalar) => new(_base * scalar);
    /// <summary>Divides the angular frequency by a scalar.</summary>
    public AngularFrequency<TNumber> DivideBy(TNumber scalar) => new(_base / scalar);
    /// <summary>Returns the negated angular frequency.</summary>
    public AngularFrequency<TNumber> Negate() => new(-_base);

    #endregion

    #region Static Factory Methods

    /// <summary>Angular frequency from a value in radianspersecond.</summary>
    public static AngularFrequency<TNumber> FromRadiansPerSecond(TNumber value) => new(value, AngularFrequencyUnit.RadianPerSecond);
    /// <summary>Angular frequency from a value in kiloradianspersecond.</summary>
    public static AngularFrequency<TNumber> FromKiloradiansPerSecond(TNumber value) => new(value, AngularFrequencyUnit.KiloradianPerSecond);
    /// <summary>Angular frequency from a value in megaradianspersecond.</summary>
    public static AngularFrequency<TNumber> FromMegaradiansPerSecond(TNumber value) => new(value, AngularFrequencyUnit.MegaradianPerSecond);

    #endregion

    #region Properties

    /// <summary>The value in radianspersecond.</summary>
    public TNumber RadiansPerSecond => As(AngularFrequencyUnit.RadianPerSecond);
    /// <summary>The value in kiloradianspersecond.</summary>
    public TNumber KiloradiansPerSecond => As(AngularFrequencyUnit.KiloradianPerSecond);
    /// <summary>The value in megaradianspersecond.</summary>
    public TNumber MegaradiansPerSecond => As(AngularFrequencyUnit.MegaradianPerSecond);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(AngularFrequencyUnit unit) => TypedUnits.Factor<TNumber, AngularFrequencyUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, AngularFrequencyUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber value0, AngularFrequencyUnit unit) => value0 / Factor(unit);

    #endregion

    #region Standard Operators

    /// <summary>Adds two angular frequency values (in the base unit).</summary>
    public static AngularFrequency<TNumber> operator +(AngularFrequency<TNumber> left, AngularFrequency<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right angular frequency from the left one (in the base unit).</summary>
    public static AngularFrequency<TNumber> operator -(AngularFrequency<TNumber> left, AngularFrequency<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies an angular frequency by a scalar.</summary>
    public static AngularFrequency<TNumber> operator *(AngularFrequency<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by an angular frequency.</summary>
    public static AngularFrequency<TNumber> operator *(TNumber left, AngularFrequency<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides an angular frequency by a scalar.</summary>
    public static AngularFrequency<TNumber> operator /(AngularFrequency<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two angular frequency values: $q = a / b$.</summary>
    public static TNumber operator /(AngularFrequency<TNumber> left, AngularFrequency<TNumber> right) => left._base / right._base;
    /// <summary>Unary minus: the negated angular frequency.</summary>
    public static AngularFrequency<TNumber> operator -(AngularFrequency<TNumber> resistance) => resistance.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(AngularFrequency<TNumber> left, AngularFrequency<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(AngularFrequency<TNumber> left, AngularFrequency<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(AngularFrequency<TNumber> left, AngularFrequency<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(AngularFrequency<TNumber> left, AngularFrequency<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(AngularFrequency<TNumber> left, AngularFrequency<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(AngularFrequency<TNumber> left, AngularFrequency<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two angular frequency values have equal base-unit values.</summary>
    public bool Equals(AngularFrequency<TNumber> other) => _base.Equals(other._base);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is AngularFrequency<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _base.GetHashCode();
    /// <summary>Compares two angular frequency values by their base-unit values.</summary>
    public int CompareTo(AngularFrequency<TNumber> other) => _base.CompareTo(other._base);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 unit</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    /// <summary>The value in radians per second, for a parameter that takes angular frequency.</summary>
    public static implicit operator Si<AngularFrequency>(AngularFrequency<TNumber> value) => Si<AngularFrequency>.FromSI(value.AsBaseUnit());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(AngularFrequencyUnit unit) => unit switch
    {
        AngularFrequencyUnit.RadianPerSecond => "rad/s",
        AngularFrequencyUnit.KiloradianPerSecond => "krad/s",
        AngularFrequencyUnit.MegaradianPerSecond => "Mrad/s",
        _ => unit.ToString()
    };
}
