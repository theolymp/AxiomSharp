using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>Units of angle.</summary>
public enum AngleUnit
{
    /// <summary>Radian (rad), the base unit.</summary>
    Radian,
    /// <summary>Degree; $1^\circ = \pi/180$ rad.</summary>
    Degree,
    /// <summary>Full turn; $2\pi$ rad.</summary>
    Turn,
    /// <summary>Gradian; $\pi/200$ rad.</summary>
    Gradian,
    /// <summary>Milliradian.</summary>
    Milliradian,
    /// <summary>Arc minute; $1/60^\circ$.</summary>
    ArcMinute,
    /// <summary>Arc second; $1/3600^\circ$.</summary>
    ArcSecond,
}

/// <summary>
/// An angle. The value is kept in the unit it was given in, because a degree is $\pi/180$ rad: <see cref="ToRadians"/> is exact,
/// and a conversion that needs $\pi$ is approximate for <c>double</c> and refused for exact number types.
/// </summary>
/// <typeparam name="TNumber">The number type.</typeparam>
public readonly struct Angle<TNumber> :
    IArithmeticQuantity<Angle<TNumber>, AngleUnit, TNumber>,
    IDimensional,
    IQuantityConvertible<Angle<TNumber>>,
    IFormattable,
    IEquatable<Angle<TNumber>>,
    IComparable<Angle<TNumber>>
    where TNumber : INumber<TNumber>, IComparable<TNumber>
{
    private readonly TNumber _value;
    private readonly AngleUnit _unit;

    /// <summary>The angle <paramref name="value"/> in <paramref name="unit"/>.</summary>
    public Angle(TNumber value, AngleUnit unit) => (_value, _unit) = (value, unit);

    /// <inheritdoc/>
    public Dimensions GetDimensions() => Dimensions.Dimensionless;

    /// <inheritdoc/>
    public static Dimensions QuantityDimensions => Dimensions.Dimensionless;

    /// <inheritdoc/>
    public Quantity ToQuantity() => new(QuantityNumbers.ToRational(Value), _unit.ToPhysicalUnit());

    /// <summary>The angle of a quantity in an angle unit.</summary>
    /// <exception cref="ArgumentException">The unit is not an angle unit.</exception>
    public static Angle<TNumber> FromQuantity(Quantity quantity)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        var unit = quantity.Unit;
        if (!SiUnits.IsAngle(unit))
        {
            throw new ArgumentException($"{quantity} is not an angle: give an angle unit such as degrees or radians.", nameof(quantity));
        }

        var target = unit.PiPower == 0 ? AngleUnit.Radian : AngleUnit.Degree;
        var factor = unit.Factor / target.ToPhysicalUnit().Factor;
        return new(QuantityNumbers.FromRational<TNumber>(quantity.Value * factor), target);
    }

    /// <inheritdoc/>
    public TNumber Value => _value ?? TNumber.Zero;

    /// <inheritdoc/>
    public AngleUnit Unit => _unit;

    /// <inheritdoc/>
    public AngleUnit BaseUnit => AngleUnit.Radian;

    /// <summary>The angle in radians, exactly: $45^\circ$ is $\pi/4$.</summary>
    public Expression ToRadians() => SiReading.Exact(Exact, _unit.ToPhysicalUnit());

    // a double is read with 15 significant digits: its conversion factor may have been applied in binary
    private Rational Exact => Value is double d ? SiReading.Binary(d) : QuantityNumbers.ToRational(Value);

    /// <summary>The value in <paramref name="unit"/>.</summary>
    /// <exception cref="InvalidOperationException">The number type is exact and the conversion needs $\pi$.</exception>
    public TNumber As(AngleUnit unit)
    {
        if (unit == _unit)
        {
            return Value;
        }

        var from = _unit.ToPhysicalUnit();
        var to = unit.ToPhysicalUnit();
        if (from.PiPower == to.PiPower || TNumber.IsZero(Value))
        {
            return QuantityNumbers.FromRational<TNumber>(QuantityNumbers.ToRational(Value) * (from.Factor / to.Factor));
        }

        if (typeof(TNumber) == typeof(double) || typeof(TNumber) == typeof(float))
        {
            double factor = (from.Factor / to.Factor).ToDouble() * Math.Pow(Math.PI, from.PiPower - to.PiPower);
            return TNumber.CreateChecked(double.CreateChecked(Value) * factor);
        }

        throw new InvalidOperationException($"{this} in {unit} contains π and is not a {typeof(TNumber).Name}: use ToRadians(), which is an Expression.");
    }

    /// <inheritdoc/>
    public Angle<TNumber> ToUnit(AngleUnit unit) => unit == _unit ? this : new(As(unit), unit);

    /// <inheritdoc/>
    public TNumber AsBaseUnit() => As(AngleUnit.Radian);

    /// <inheritdoc/>
    public Angle<TNumber> Add(Angle<TNumber> other) => new(Value + other.As(_unit), _unit);

    /// <inheritdoc/>
    public Angle<TNumber> Subtract(Angle<TNumber> other) => new(Value - other.As(_unit), _unit);

    /// <inheritdoc/>
    public Angle<TNumber> MultiplyBy(TNumber scalar) => new(Value * scalar, _unit);

    /// <inheritdoc/>
    public Angle<TNumber> DivideBy(TNumber scalar) => new(Value / scalar, _unit);

    /// <inheritdoc/>
    public Angle<TNumber> Negate() => new(-Value, _unit);

    /// <summary>The value in radians, exactly, for a parameter that takes an angle.</summary>
    public static implicit operator Si<Angle>(Angle<TNumber> value) => new(value.ToRadians());

    /// <summary>The angle from a value in radians.</summary>
    public static Angle<TNumber> FromRadians(TNumber radians) => new(radians, AngleUnit.Radian);

    /// <summary>The angle from a value in degrees.</summary>
    public static Angle<TNumber> FromDegrees(TNumber degrees) => new(degrees, AngleUnit.Degree);

    /// <summary>The angle from full turns.</summary>
    public static Angle<TNumber> FromTurns(TNumber turns) => new(turns, AngleUnit.Turn);

    /// <summary>The value in radians.</summary>
    public TNumber Radians => As(AngleUnit.Radian);

    /// <summary>The value in degrees.</summary>
    public TNumber Degrees => As(AngleUnit.Degree);

    /// <summary>The value in full turns.</summary>
    public TNumber Turns => As(AngleUnit.Turn);

    /// <summary>The sum.</summary>
    public static Angle<TNumber> operator +(Angle<TNumber> left, Angle<TNumber> right) => left.Add(right);
    /// <summary>The difference.</summary>
    public static Angle<TNumber> operator -(Angle<TNumber> left, Angle<TNumber> right) => left.Subtract(right);
    /// <summary>The angle times a number.</summary>
    public static Angle<TNumber> operator *(Angle<TNumber> left, TNumber right) => left.MultiplyBy(right);
    /// <summary>The angle times a number.</summary>
    public static Angle<TNumber> operator *(TNumber left, Angle<TNumber> right) => right.MultiplyBy(left);
    /// <summary>The angle divided by a number.</summary>
    public static Angle<TNumber> operator /(Angle<TNumber> left, TNumber right) => left.DivideBy(right);
    /// <summary>The negated angle.</summary>
    public static Angle<TNumber> operator -(Angle<TNumber> angle) => angle.Negate();
    /// <summary>Equal angles.</summary>
    public static bool operator ==(Angle<TNumber> left, Angle<TNumber> right) => left.Equals(right);
    /// <summary>Different angles.</summary>
    public static bool operator !=(Angle<TNumber> left, Angle<TNumber> right) => !left.Equals(right);
    /// <summary>Less than.</summary>
    public static bool operator <(Angle<TNumber> left, Angle<TNumber> right) => left.CompareTo(right) < 0;
    /// <summary>Greater than.</summary>
    public static bool operator >(Angle<TNumber> left, Angle<TNumber> right) => left.CompareTo(right) > 0;
    /// <summary>Less than or equal.</summary>
    public static bool operator <=(Angle<TNumber> left, Angle<TNumber> right) => left.CompareTo(right) <= 0;
    /// <summary>Greater than or equal.</summary>
    public static bool operator >=(Angle<TNumber> left, Angle<TNumber> right) => left.CompareTo(right) >= 0;

    // pi is irrational: two angles are equal only if both have the same power of pi and the same multiple, or both are zero
    /// <inheritdoc/>
    public bool Equals(Angle<TNumber> other) =>
        _unit.ToPhysicalUnit().PiPower == other._unit.ToPhysicalUnit().PiPower || TNumber.IsZero(Value)
            ? Exact * _unit.ToPhysicalUnit().Factor == other.Exact * other._unit.ToPhysicalUnit().Factor
            : false;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Angle<TNumber> other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (Exact * _unit.ToPhysicalUnit().Factor).GetHashCode();

    /// <inheritdoc/>
    public int CompareTo(Angle<TNumber> other) => Equals(other)
        ? 0
        : (Exact * _unit.ToPhysicalUnit().FactorValue()).CompareTo(other.Exact * other._unit.ToPhysicalUnit().FactorValue());

    /// <inheritdoc/>
    public override string ToString() => ToString("G", CultureInfo.InvariantCulture);

    /// <inheritdoc/>
    public string ToString(string? format, IFormatProvider? formatProvider) => $"{Value.ToString(format, formatProvider)} {_unit.ToPhysicalUnit().Symbol}";
}
