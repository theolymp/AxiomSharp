using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>Units of frequency.</summary>
public enum FrequencyUnit
{
    /// <summary>Hertz.</summary>
    Hertz,
    /// <summary>Kilohertz.</summary>
    Kilohertz,
    /// <summary>Megahertz.</summary>
    Megahertz,
    /// <summary>Gigahertz.</summary>
    Gigahertz,
    /// <summary>Millihertz.</summary>
    Millihertz,
    /// <summary>Terahertz.</summary>
    Terahertz,
}

/// <summary>
/// A frequency $f$ in cycles per time; as a parameter of an angular frequency it is $\omega = 2\pi f$, exactly.
/// </summary>
/// <typeparam name="TNumber">The numeric type</typeparam>
public readonly struct Frequency<TNumber> :
    IArithmeticQuantity<Frequency<TNumber>, FrequencyUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Frequency<TNumber>>,
    IFormattable,
    IEquatable<Frequency<TNumber>>,
    IComparable<Frequency<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    /// <summary>Gets the SI dimension exponents of frequency (see <see cref="Dimensions.FrequencyDimension"/>).</summary>
    public Dimensions GetDimensions() => Dimensions.FrequencyDimension;

    /// <summary>This frequency as an untyped <see cref="Quantity"/> in the SI unit (exact unless <typeparamref name="TNumber"/> is binary floating point; see <see cref="QuantityNumbers.ToRational{TNumber}(TNumber)"/>).</summary>
    public Quantity ToQuantity() => new(QuantityNumbers.ToRational(AsBaseUnit()), PhysicalUnit.Parse("Hz"));

    /// <summary>The dimension of every frequency.</summary>
    public static Dimensions QuantityDimensions => Dimensions.FrequencyDimension;

    /// <summary>Converts a <see cref="Quantity"/> of dimension frequency (in any unit) to this type, expressed in the SI unit.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has another dimension.</exception>
    public static Frequency<TNumber> FromQuantity(Quantity quantity)
        => quantity.Dimensions != QuantityDimensions || (!SiUnits.IsAngular(quantity.Unit))
            ? new(QuantityNumbers.SIValueOf<TNumber>(quantity, Dimensions.FrequencyDimension, "frequency"), default(Frequency<TNumber>).BaseUnit)
            : throw new ArgumentException($"{quantity} is not a frequency in Hz: the units differ by 2 pi.", nameof(quantity));

    private readonly TNumber _base;
    private readonly FrequencyUnit _unit;

    /// <summary>Creates a frequency from <paramref name="value"/> given in <paramref name="unit"/>; it is converted to the base unit (Hz) on construction.</summary>
    public Frequency(TNumber value, FrequencyUnit unit)
    {
        _unit = unit;
        _base = ToBaseUnit(value, unit);
    }

    private Frequency(TNumber value0)
    {
        _base = value0;
        _unit = FrequencyUnit.Hertz;
    }

    #region IQuantity Implementation

    /// <summary>Gets the numeric value of this frequency expressed in <see cref="Unit"/>.</summary>
    public TNumber Value => As(_unit);
    /// <summary>Gets the unit this frequency is expressed in (display unit; the stored value is always in the base unit).</summary>
    public FrequencyUnit Unit => _unit;
    /// <summary>Gets the base unit of frequency: <see cref="FrequencyUnit.Hertz"/> (Hz).</summary>
    public FrequencyUnit BaseUnit => FrequencyUnit.Hertz;

    /// <summary>Returns this frequency re-expressed in <paramref name="unit"/>; the physical quantity is unchanged.</summary>
    public Frequency<TNumber> ToUnit(FrequencyUnit unit)
    {
        if (unit == _unit)
        {
            return this;
        }

        if (Steps.IsRecording)
        {
            UnitSteps.Report(Value, GetUnitAbbreviation(_unit), new Frequency<TNumber>(TNumber.One, _unit).AsBaseUnit(), GetUnitAbbreviation(BaseUnit),
                AsBaseUnit(), new Frequency<TNumber>(TNumber.One, unit).AsBaseUnit(), GetUnitAbbreviation(unit), As(unit));
        }

        return new Frequency<TNumber>(As(unit), unit);
    }

    /// <summary>Gets the numeric value of this frequency expressed in <paramref name="unit"/>.</summary>
    public TNumber As(FrequencyUnit unit) => FromBaseUnit(_base, unit);
    /// <summary>Gets the numeric value in the base unit (Hz).</summary>
    public TNumber AsBaseUnit() => _base;

    #endregion

    #region IArithmeticQuantity Implementation

    /// <summary>Adds another frequency (base-unit values are added).</summary>
    public Frequency<TNumber> Add(Frequency<TNumber> other) => new(_base + other._base);
    /// <summary>Subtracts another frequency (base-unit values are subtracted).</summary>
    public Frequency<TNumber> Subtract(Frequency<TNumber> other) => new(_base - other._base);
    /// <summary>Multiplies the frequency by a scalar.</summary>
    public Frequency<TNumber> MultiplyBy(TNumber scalar) => new(_base * scalar);
    /// <summary>Divides the frequency by a scalar.</summary>
    public Frequency<TNumber> DivideBy(TNumber scalar) => new(_base / scalar);
    /// <summary>Returns the negated frequency.</summary>
    public Frequency<TNumber> Negate() => new(-_base);

    #endregion

    #region Static Factory Methods

    /// <summary>Frequency from a value in hertz.</summary>
    public static Frequency<TNumber> FromHertz(TNumber value) => new(value, FrequencyUnit.Hertz);
    /// <summary>Frequency from a value in kilohertz.</summary>
    public static Frequency<TNumber> FromKilohertz(TNumber value) => new(value, FrequencyUnit.Kilohertz);
    /// <summary>Frequency from a value in megahertz.</summary>
    public static Frequency<TNumber> FromMegahertz(TNumber value) => new(value, FrequencyUnit.Megahertz);
    /// <summary>Frequency from a value in gigahertz.</summary>
    public static Frequency<TNumber> FromGigahertz(TNumber value) => new(value, FrequencyUnit.Gigahertz);
    /// <summary>Frequency from a value in millihertz.</summary>
    public static Frequency<TNumber> FromMillihertz(TNumber value) => new(value, FrequencyUnit.Millihertz);

    /// <summary>Frequency from a value in terahertz.</summary>
    public static Frequency<TNumber> FromTerahertz(TNumber value) => new(value, FrequencyUnit.Terahertz);

    #endregion

    #region Properties

    /// <summary>The value in hertz.</summary>
    public TNumber Hertz => As(FrequencyUnit.Hertz);
    /// <summary>The value in kilohertz.</summary>
    public TNumber Kilohertz => As(FrequencyUnit.Kilohertz);
    /// <summary>The value in megahertz.</summary>
    public TNumber Megahertz => As(FrequencyUnit.Megahertz);
    /// <summary>The value in gigahertz.</summary>
    public TNumber Gigahertz => As(FrequencyUnit.Gigahertz);
    /// <summary>The value in millihertz.</summary>
    public TNumber Millihertz => As(FrequencyUnit.Millihertz);

    /// <summary>The value in terahertz.</summary>
    public TNumber Terahertz => As(FrequencyUnit.Terahertz);

    #endregion

    #region Unit Conversion

    // exact factor of the catalog unit (shared with PhysicalUnit and Quantity<T>), cached per number type
    private static TNumber Factor(FrequencyUnit unit) => TypedUnits.Factor<TNumber, FrequencyUnit>((int)unit, TypedUnits.ToPhysicalUnit);

    private static TNumber ToBaseUnit(TNumber value, FrequencyUnit unit) => value * Factor(unit);

    private static TNumber FromBaseUnit(TNumber value0, FrequencyUnit unit) => value0 / Factor(unit);

    #endregion

    #region Standard Operators

    /// <summary>Adds two frequency values (in the base unit).</summary>
    public static Frequency<TNumber> operator +(Frequency<TNumber> left, Frequency<TNumber> right) => left.Add(right);
    /// <summary>Subtracts the right frequency from the left one (in the base unit).</summary>
    public static Frequency<TNumber> operator -(Frequency<TNumber> left, Frequency<TNumber> right) => left.Subtract(right);
    /// <summary>Multiplies a frequency by a scalar.</summary>
    public static Frequency<TNumber> operator *(Frequency<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>Multiplies a scalar by a frequency.</summary>
    public static Frequency<TNumber> operator *(TNumber left, Frequency<TNumber> right) => right.MultiplyBy(left);
    /// <summary>Divides a frequency by a scalar.</summary>
    public static Frequency<TNumber> operator /(Frequency<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>Dimensionless ratio of two frequency values: $q = a / b$.</summary>
    public static TNumber operator /(Frequency<TNumber> left, Frequency<TNumber> right) => left._base / right._base;
    /// <summary>Unary minus: the negated frequency.</summary>
    public static Frequency<TNumber> operator -(Frequency<TNumber> resistance) => resistance.Negate();

    /// <summary>Equality (compares base-unit values exactly).</summary>
    public static bool operator ==(Frequency<TNumber> left, Frequency<TNumber> right) => left.Equals(right);
    /// <summary>Inequality (compares base-unit values exactly).</summary>
    public static bool operator !=(Frequency<TNumber> left, Frequency<TNumber> right) => !left.Equals(right);
    /// <summary>Returns true if left is smaller than right.</summary>
    public static bool operator <(Frequency<TNumber> left, Frequency<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Returns true if left is greater than right.</summary>
    public static bool operator >(Frequency<TNumber> left, Frequency<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Returns true if left is smaller than or equal to right.</summary>
    public static bool operator <=(Frequency<TNumber> left, Frequency<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Returns true if left is greater than or equal to right.</summary>
    public static bool operator >=(Frequency<TNumber> left, Frequency<TNumber> right) => left.CompareTo(right) >= 0;

    #endregion

    #region IEquatable & IComparable

    /// <summary>Determines whether two frequency values have equal base-unit values.</summary>
    public bool Equals(Frequency<TNumber> other) => _base.Equals(other._base);
    /// <summary>Determines whether the object is a quantity of the same type with an equal base-unit value.</summary>
    public override bool Equals(object? obj) => obj is Frequency<TNumber> other && Equals(other);
    /// <summary>Hash code of the base-unit value.</summary>
    public override int GetHashCode() => _base.GetHashCode();
    /// <summary>Compares two frequency values by their base-unit values.</summary>
    public int CompareTo(Frequency<TNumber> other) => _base.CompareTo(other._base);

    #endregion

    /// <summary>Formats the value in the current unit with its abbreviation, for example <c>1 unit</c>.</summary>
    /// <summary>The value in the coherent SI unit, for a parameter of this kind.</summary>
    /// <summary>The value in hertz, for a parameter that takes frequency.</summary>
    public static implicit operator Si<Frequency>(Frequency<TNumber> value) => Si<Frequency>.FromSI(value.AsBaseUnit());
    /// <summary>The angular frequency $\omega = 2\pi f$, exactly.</summary>
    public static implicit operator Si<AngularFrequency>(Frequency<TNumber> value) =>
        new((2 * Si<Frequency>.FromSI(value.AsBaseUnit()).Value * Expression.Pi).Simplify());

    public override string ToString() => ToString("G", null);

    /// <summary>Formats the value in the current unit with <paramref name="format"/> and <paramref name="formatProvider"/> (for example <c>"F2"</c>, <c>CultureInfo.InvariantCulture</c>), followed by the unit abbreviation.</summary>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {GetUnitAbbreviation(_unit)}";

    private static string GetUnitAbbreviation(FrequencyUnit unit) => unit switch
    {
        FrequencyUnit.Hertz => "Hz",
        FrequencyUnit.Kilohertz => "kHz",
        FrequencyUnit.Megahertz => "MHz",
        FrequencyUnit.Gigahertz => "GHz",
        FrequencyUnit.Millihertz => "mHz",
        FrequencyUnit.Terahertz => "THz",
        _ => unit.ToString()
    };
}
