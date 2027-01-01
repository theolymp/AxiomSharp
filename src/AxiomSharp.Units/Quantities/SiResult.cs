using System.Diagnostics.CodeAnalysis;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Quantities;

/// <summary>
/// A result with a dimension: an exact value or a formula with letters in the coherent SI unit of <typeparamref name="TKind"/>.
/// </summary>
/// <remarks>
/// <para>
/// It converts to <see cref="Expression"/> (the value in that unit) and to <see cref="Si{TKind}"/>, so it can be used in formulas
/// and passed on to a parameter of the same kind; a parameter of another kind does not take it. <see cref="ToString"/> and
/// <see cref="ToLatex"/> name the unit.
/// </para>
/// <para>
/// Sums and differences with results or plain values of the same unit, and products and quotients with plain values, keep the
/// kind; the quotient and the product of two results of one kind are plain expressions.
/// </para>
/// </remarks>
/// <typeparam name="TKind">What the value measures.</typeparam>
public sealed record SiResult<TKind> : IDimensional
    where TKind : ISiKind
{
    /// <summary>The value in the coherent SI unit.</summary>
    public SiResult(Expression value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
    }

    /// <summary>The value in the coherent SI unit.</summary>
    public Expression Value { get; }

    private static string Symbol => TKind.Symbol.Length > 0 ? TKind.Symbol : PhysicalUnit.SI(TKind.Dimensions).Symbol;

    /// <summary>The dimension of the kind.</summary>
    public Dimensions GetDimensions() => TKind.Dimensions;

    /// <summary>The simplified value.</summary>
    public SiResult<TKind> Simplify() => new(Value.Simplify());

    /// <summary>The value with letters replaced.</summary>
    public SiResult<TKind> Substitute(params ReadOnlySpan<Binding> bindings) => new(Value.Substitute(bindings));

    /// <summary>The number in the coherent SI unit for the given letters; irrational values to the default accuracy.</summary>
    public Rational Evaluate(params ReadOnlySpan<Binding> bindings) => Value.Evaluate(bindings);

    /// <summary>The number in the coherent SI unit with <paramref name="digits"/> decimal digits of accuracy.</summary>
    public Rational Evaluate(int digits, params ReadOnlySpan<Binding> bindings) => Value.Evaluate(digits, bindings);

    /// <summary>The number in the coherent SI unit in an evaluation context.</summary>
    public Rational Evaluate(IReadOnlyDictionary<string, Rational> variables) => Value.Evaluate(variables);

    /// <summary>The number in the coherent SI unit as a <see cref="double"/>.</summary>
    public double EvaluateDouble(params ReadOnlySpan<Binding> bindings) => Value.EvaluateDouble(bindings);

    /// <summary>The names of the letters.</summary>
    public IReadOnlySet<string> GetVariables() => Value.GetVariables();

    /// <summary>
    /// The value as an exact <see cref="Quantity"/> in the coherent SI unit; an angle that is a rational multiple of $\pi$
    /// is given in degrees.
    /// </summary>
    /// <exception cref="InvalidOperationException">There are letters, or the value is irrational: take <see cref="Evaluate(int, ReadOnlySpan{Binding})"/>.</exception>
    public Quantity ToQuantity()
    {
        var value = Value.Simplify();
        if (value is ConstantExpression constant)
        {
            return new Quantity(constant.Value, PhysicalUnit.Parse(Symbol))
            {
                ApproximateDigits = !constant.IsApproximate ? 0 : constant.Digits > 0 ? constant.Digits : RationalMath.DefaultDigits,
            };
        }

        if (Symbol == "rad" && PiMultiple(value) is { } turns)
        {
            return new Quantity(turns * new Rational(180), PhysicalUnit.Parse("deg"));
        }

        throw new InvalidOperationException($"{this} is not a rational number: a Quantity needs one (use Evaluate for a rounded value).");
    }

    // c when the value is c pi for a rational c
    private static Rational? PiMultiple(Expression e) => e switch
    {
        FunctionExpression { FunctionName: "pi" } => Rational.One,
        MultiplyExpression { Left: ConstantExpression k, Right: var r } when PiMultiple(r) is { } c => k.Value * c,
        MultiplyExpression { Left: var l, Right: ConstantExpression k } when PiMultiple(l) is { } c => k.Value * c,
        DivideExpression { Left: var l, Right: ConstantExpression { Value: var d } } when !d.IsZero && PiMultiple(l) is { } c => c / d,
        NegateExpression { Operand: var o } when PiMultiple(o) is { } c => -c,
        _ => null,
    };

    /// <summary>The value followed by the unit, as LaTeX.</summary>
    public string ToLatex()
    {
        var latex = Value.ToLatex();
        return $@"{(IsSum ? $@"\left({latex}\right)" : latex)}\,\mathrm{{{Symbol}}}";
    }

    private bool IsSum => Value is AddExpression or SubtractExpression;

    /// <summary>The value followed by the unit, such as <c>15 m</c>.</summary>
    public override string ToString() => IsSum ? $"({Value}) {Symbol}" : $"{Value} {Symbol}";

    /// <summary>True when <paramref name="other"/> is the value in the coherent SI unit.</summary>
    public bool Equals(Expression? other) => Value.Equals(other);

    /// <summary>The value in the coherent SI unit.</summary>
    [return: NotNullIfNotNull(nameof(result))]
    public static implicit operator Expression?(SiResult<TKind>? result) => result?.Value;

    /// <summary>The result as a parameter of the same kind; null means not given.</summary>
    public static implicit operator Si<TKind>(SiResult<TKind>? result) => new(result?.Value);

    /// <summary>The sum.</summary>
    public static SiResult<TKind> operator +(SiResult<TKind> left, SiResult<TKind> right) => new(Of(left) + Of(right));

    /// <summary>The sum with a value in the coherent SI unit.</summary>
    public static SiResult<TKind> operator +(SiResult<TKind> left, Expression right) => new(Of(left) + right);

    /// <summary>The sum with a value in the coherent SI unit.</summary>
    public static SiResult<TKind> operator +(Expression left, SiResult<TKind> right) => new(left + Of(right));

    /// <summary>The difference.</summary>
    public static SiResult<TKind> operator -(SiResult<TKind> left, SiResult<TKind> right) => new(Of(left) - Of(right));

    /// <summary>The difference to a value in the coherent SI unit.</summary>
    public static SiResult<TKind> operator -(SiResult<TKind> left, Expression right) => new(Of(left) - right);

    /// <summary>The difference from a value in the coherent SI unit.</summary>
    public static SiResult<TKind> operator -(Expression left, SiResult<TKind> right) => new(left - Of(right));

    /// <summary>The sum with a quantity of the same kind, such as <c>5.Millimeters()</c>.</summary>
    public static SiResult<TKind> operator +(SiResult<TKind> left, Si<TKind> right) => new(Of(left) + right.Value);

    /// <summary>The sum with a quantity of the same kind.</summary>
    public static SiResult<TKind> operator +(Si<TKind> left, SiResult<TKind> right) => new(left.Value + Of(right));

    /// <summary>The difference to a quantity of the same kind, such as <c>5.Millimeters()</c>.</summary>
    public static SiResult<TKind> operator -(SiResult<TKind> left, Si<TKind> right) => new(Of(left) - right.Value);

    /// <summary>The difference from a quantity of the same kind.</summary>
    public static SiResult<TKind> operator -(Si<TKind> left, SiResult<TKind> right) => new(left.Value - Of(right));

    /// <summary>The negated value.</summary>
    public static SiResult<TKind> operator -(SiResult<TKind> result) => new(-Of(result));

    /// <summary>The value times a number.</summary>
    public static SiResult<TKind> operator *(SiResult<TKind> left, Expression right) => new(Of(left) * right);

    /// <summary>The value times a number.</summary>
    public static SiResult<TKind> operator *(Expression left, SiResult<TKind> right) => new(left * Of(right));

    /// <summary>The value divided by a number.</summary>
    public static SiResult<TKind> operator /(SiResult<TKind> left, Expression right) => new(Of(left) / right);

    /// <summary>A number divided by the value: a plain expression.</summary>
    public static Expression operator /(Expression left, SiResult<TKind> right) => left / Of(right);

    /// <summary>The product of two values: a plain expression.</summary>
    public static Expression operator *(SiResult<TKind> left, SiResult<TKind> right) => Of(left) * Of(right);

    /// <summary>The ratio of two values of one kind: a plain expression.</summary>
    public static Expression operator /(SiResult<TKind> left, SiResult<TKind> right) => Of(left) / Of(right);

    /// <summary>A result times an angle in radians, such as radius times angle, as an expression in the coherent SI units.</summary>
    public static Expression operator *(SiResult<TKind> left, SiResult<Angle> right) => Of(left) * SiResult<Angle>.Of(right);

    /// <summary>A result times a length, such as angle times radius, as an expression in the coherent SI units.</summary>
    public static Expression operator *(SiResult<TKind> left, SiResult<Length> right) => Of(left) * SiResult<Length>.Of(right);

    private static Expression Of(SiResult<TKind> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.Value;
    }
}
