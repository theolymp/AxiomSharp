using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Core;

/// <summary>
/// A quantity $\{q\}\,[q]$ whose value is any number type <typeparamref name="T"/> (<c>double</c>, <see cref="Rational"/>,
/// <c>decimal</c>, <c>Real</c>, ...) or a symbolic <see cref="Expression"/>, and whose unit is checked at run time. It implements the BCL operator interfaces, so
/// generic algorithms written against <see cref="IAdditionOperators{TSelf, TOther, TResult}"/>,
/// <see cref="IMultiplyOperators{TSelf, TOther, TResult}"/> and <see cref="IAdditiveIdentity{TSelf, TResult}"/> run on
/// quantities and return the right unit.
/// </summary>
/// <remarks>
/// <see cref="Zero"/> is a zero without a unit that adds to a quantity of any dimension, so sums can start
/// from the additive identity. Sums and differences are expressed in the unit of the left operand; products and quotients
/// multiply the units. Unit factors are exact fractions converted to <typeparamref name="T"/> (exact for <see cref="Rational"/>
/// and <c>decimal</c>, correctly rounded for <c>double</c>). Affine scales (°C, °F) are rejected in arithmetic.
/// </remarks>
public readonly record struct Quantity<T>(T Value, PhysicalUnit? Unit) :
    IAdditionOperators<Quantity<T>, Quantity<T>, Quantity<T>>,
    ISubtractionOperators<Quantity<T>, Quantity<T>, Quantity<T>>,
    IUnaryNegationOperators<Quantity<T>, Quantity<T>>,
    IMultiplyOperators<Quantity<T>, Quantity<T>, Quantity<T>>,
    IDivisionOperators<Quantity<T>, Quantity<T>, Quantity<T>>,
    IMultiplyOperators<Quantity<T>, T, Quantity<T>>,
    IDivisionOperators<Quantity<T>, T, Quantity<T>>,
    IAdditiveIdentity<Quantity<T>, Quantity<T>>,
    IComparable<Quantity<T>>
    where T : IAdditionOperators<T, T, T>, ISubtractionOperators<T, T, T>, IMultiplyOperators<T, T, T>,
        IDivisionOperators<T, T, T>, IUnaryNegationOperators<T, T>, IAdditiveIdentity<T, T>, IMultiplicativeIdentity<T, T>,
        IEqualityOperators<T, T, bool>
{
    /// <summary>The zero without a unit; it adds to a quantity of any dimension.</summary>
    public static Quantity<T> Zero => new(T.AdditiveIdentity, null);

    /// <inheritdoc cref="Zero"/>
    public static Quantity<T> AdditiveIdentity => Zero;

    /// <summary>The dimension of the unit (dimensionless for <see cref="Zero"/>).</summary>
    public Dimensions Dimensions => Unit?.Dimensions ?? Dimensions.Dimensionless;

    /// <summary>The value in the coherent SI unit of the dimension.</summary>
    public T SIValue => Unit is null ? Value : Value * Factor(Unit, PhysicalUnit.SI(Unit.Dimensions));

    /// <summary>The same quantity in <paramref name="target"/> (equal dimensions required).</summary>
    /// <exception cref="DimensionalAnalysisException">The dimensions differ or a unit is affine.</exception>
    public Quantity<T> To(PhysicalUnit target)
    {
        if (Unit is null)
        {
            return new(Value, target);
        }

        Require(Unit, target, "convert");
        return new(Value * Factor(Unit, target), target);
    }

    /// <summary>The quantity with an exact <see cref="Rational"/> value (see <see cref="QuantityNumbers.ToRational{TNumber}"/>).</summary>
    /// <exception cref="NotSupportedException"><typeparamref name="T"/> is an <see cref="Expression"/> that is not constant.</exception>
    public Quantity ToQuantity() => new(Numbers.ToRational(Value), Unit ?? PhysicalUnit.One);

    /// <summary>A quantity of the Rational kernel with its value converted to <typeparamref name="T"/>.</summary>
    public static Quantity<T> From(Quantity quantity) => new(Numbers.FromRational(quantity.Value), quantity.Unit);

    /// <summary>A typed quantity (<c>Length&lt;TNumber&gt;</c>, <c>Force&lt;TNumber&gt;</c>, ...) as a <see cref="Quantity{T}"/> in its coherent SI unit.</summary>
    public static Quantity<T> From(IQuantityConvertible quantity) => From(quantity.ToQuantity());

    /// <summary>The quantity as a typed quantity such as <c>Length&lt;double&gt;</c> (equal dimensions required).</summary>
    /// <exception cref="DimensionalAnalysisException">The dimensions differ.</exception>
    public TQuantity As<TQuantity>() where TQuantity : IQuantityConvertible<TQuantity> => TQuantity.FromQuantity(ToQuantity());

    /// <summary>Sum in the unit of the left operand; requires equal dimensions.</summary>
    public static Quantity<T> operator +(Quantity<T> a, Quantity<T> b)
    {
        if (b.Unit is null && b.Value == T.AdditiveIdentity)
        {
            return a;
        }

        if (a.Unit is null && a.Value == T.AdditiveIdentity)
        {
            return b;
        }

        var (ua, ub) = (a.Unit ?? PhysicalUnit.One, b.Unit ?? PhysicalUnit.One);
        Require(ua, ub, "add");
        return new(a.Value + b.Value * Factor(ub, ua), ua);
    }

    /// <summary>Difference in the unit of the left operand; requires equal dimensions.</summary>
    public static Quantity<T> operator -(Quantity<T> a, Quantity<T> b) => a + -b;

    /// <summary>Negation.</summary>
    public static Quantity<T> operator -(Quantity<T> a) => a with { Value = -a.Value };

    /// <summary>Product: values multiply, units multiply.</summary>
    public static Quantity<T> operator *(Quantity<T> a, Quantity<T> b)
    {
        if (a.Unit is null || b.Unit is null)
        {
            return new(a.Value * b.Value, a.Unit ?? b.Unit);
        }

        RequireLinear(a.Unit, "multiply"); RequireLinear(b.Unit, "multiply");
        return new(a.Value * b.Value, a.Unit * b.Unit);
    }

    /// <summary>Quotient: values divide, units divide.</summary>
    public static Quantity<T> operator /(Quantity<T> a, Quantity<T> b)
    {
        var (ua, ub) = (a.Unit ?? PhysicalUnit.One, b.Unit ?? PhysicalUnit.One);
        RequireLinear(ua, "divide"); RequireLinear(ub, "divide");
        return new(a.Value / b.Value, ua / ub);
    }

    /// <summary>Scalar multiple.</summary>
    public static Quantity<T> operator *(Quantity<T> a, T k) => a with { Value = a.Value * k };

    /// <summary>Scalar multiple.</summary>
    public static Quantity<T> operator *(T k, Quantity<T> a) => a with { Value = k * a.Value };

    /// <summary>Division by a scalar.</summary>
    public static Quantity<T> operator /(Quantity<T> a, T k) => a with { Value = a.Value / k };

    /// <summary>
    /// Compares by SI value; requires equal dimensions (<see cref="Zero"/> compares with any dimension) and a comparable
    /// <typeparamref name="T"/> (not <see cref="Expression"/>).
    /// </summary>
    public int CompareTo(Quantity<T> other)
    {
        if (Unit is not null && other.Unit is not null)
        {
            Require(Unit, other.Unit, "compare");
        }

        return Comparer<T>.Default.Compare(SIValue, other.SIValue);
    }

    /// <summary>Less than (by SI value).</summary>
    public static bool operator <(Quantity<T> a, Quantity<T> b) => a.CompareTo(b) < 0;
    /// <summary>Greater than (by SI value).</summary>
    public static bool operator >(Quantity<T> a, Quantity<T> b) => a.CompareTo(b) > 0;
    /// <summary>Less than or equal (by SI value).</summary>
    public static bool operator <=(Quantity<T> a, Quantity<T> b) => a.CompareTo(b) <= 0;
    /// <summary>Greater than or equal (by SI value).</summary>
    public static bool operator >=(Quantity<T> a, Quantity<T> b) => a.CompareTo(b) >= 0;

    /// <summary>The value followed by the unit symbol, e.g. <c>2.5 km</c>.</summary>
    public override string ToString() => Unit is null || Unit.Symbol == "1" ? $"{Value}" : $"{Value} {Unit.Symbol}";

    private static T Factor(PhysicalUnit from, PhysicalUnit to) =>
        from == to ? T.MultiplicativeIdentity : Numbers.FromRational(from.ConversionFactorTo(to));

    private static void RequireLinear(PhysicalUnit unit, string op)
    {
        if (unit.IsAffine)
        {
            throw new DimensionalAnalysisException($"Cannot {op} a quantity in {unit.Symbol}: an affine scale; convert to K first.");
        }
    }

    private static void Require(PhysicalUnit a, PhysicalUnit b, string op)
    {
        RequireLinear(a, op); RequireLinear(b, op);
        if (a.Dimensions != b.Dimensions)
        {
            throw new DimensionalAnalysisException($"Cannot {op} [{a.Dimensions}] and [{b.Dimensions}]: the dimensions differ.");
        }
    }

    /// <summary>The value of a dimensionless quantity in the unit 1 (retraction to <typeparamref name="T"/>).</summary>
    public bool TryRetract(out T value)
    {
        bool ok = Dimensions == Dimensions.Dimensionless;
        value = ok ? SIValue : T.AdditiveIdentity;
        return ok;
    }

    /// <summary>The value of a dimensionless quantity in the unit 1; same as <c>(T)q</c>.</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has a dimension.</exception>
    public T Retract() => (T)this;

    /// <summary>A number as a dimensionless quantity.</summary>
    public static implicit operator Quantity<T>(T value) => new(value, null);

    /// <summary>The value of a dimensionless quantity (in the unit 1, so 50 % gives 0.5).</summary>
    /// <exception cref="DimensionalAnalysisException">The quantity has a dimension.</exception>
    public static explicit operator T(Quantity<T> quantity) =>
        quantity.Dimensions == Dimensions.Dimensionless
            ? quantity.SIValue
            : throw new DimensionalAnalysisException($"{quantity} [{quantity.Dimensions}] is not dimensionless.");

    // Rational <-> T: Expression via constants, the known number types via QuantityNumbers without reflection.
    // Other INumber<T> types are bound by reflection where the runtime can generate code (not under NativeAOT).
    private static class Numbers
    {
        public static readonly Func<Rational, T> FromRational = typeof(T) == typeof(Expression)
            ? r => (T)(object)Expression.Constant(r)
            : r => QuantityNumbers.TryFromRationalKnown(r, out T result) ? result : OtherFromRational(r);

        public static readonly Func<T, Rational> ToRational = typeof(T) == typeof(Expression)
            ? v => v is ConstantExpression c ? c.Value
                : throw new NotSupportedException($"{v} is not a constant; substitute its variables first.")
            : v => QuantityNumbers.TryToRationalKnown(v, out Rational result) ? result : OtherToRational(v);

        private static Func<Rational, T>? s_fromRational;
        private static Func<T, Rational>? s_toRational;

        private static T OtherFromRational(Rational r) =>
            (s_fromRational ??= Bind<Func<Rational, T>>(nameof(QuantityNumbers.FromRational)) ?? (_ => throw Unsupported()))(r);

        private static Rational OtherToRational(T v) =>
            (s_toRational ??= Bind<Func<T, Rational>>(nameof(QuantityNumbers.ToRational)) ?? (_ => throw Unsupported()))(v);

        [UnconditionalSuppressMessage("Trimming", "IL2090", Justification = "If trimming removed the interface, the conversion reports NotSupportedException.")]
        [UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "Guarded by IsDynamicCodeSupported; a missing instantiation reports NotSupportedException.")]
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Guarded by IsDynamicCodeSupported.")]
        private static TDelegate? Bind<TDelegate>(string name) where TDelegate : Delegate
        {
            if (!RuntimeFeature.IsDynamicCodeSupported)
            {
                return null;
            }

            if (!typeof(T).GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(INumber<>)))
            {
                return null;
            }

            return typeof(QuantityNumbers).GetMethod(name, BindingFlags.Public | BindingFlags.Static)?
                .MakeGenericMethod(typeof(T)).CreateDelegate<TDelegate>();
        }

        private static NotSupportedException Unsupported() => new($"{typeof(T).Name} has no conversion from or to Rational.");
    }
}
