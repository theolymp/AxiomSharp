using System.Collections;
using System.Collections.Immutable;

namespace AxiomSharp.Calculus;

/// <summary>A result that holds under conditions on its parameters.</summary>
/// <param name="Value">The result.</param>
/// <param name="Requirements">What the parameters must satisfy.</param>
public sealed record ParameterCase<T>(T Value, ImmutableArray<Requirement> Requirements)
{
    /// <inheritdoc/>
    public override string ToString() => Requirements.IsEmpty ? $"{Value}" : $"{Value} for {string.Join(", ", Requirements.Select(r => r.Condition))}";
}

/// <summary>
/// The results of an operation whose form depends on the signs of parameters, one per case: $\mathcal L^{-1}\{\frac{1}{s^2 + a}\}$ is a sine for
/// $a \gt 0$ and a hyperbolic sine for $a \lt 0$. Letters without a domain are read as real numbers.
/// </summary>
public sealed class ParameterCases<T> : IReadOnlyList<ParameterCase<T>>
{
    private readonly ImmutableArray<ParameterCase<T>> _cases;
    private readonly Func<T, Func<Expression, Expression>, T> _map;

    internal ParameterCases(IEnumerable<ParameterCase<T>> cases, Func<T, Func<Expression, Expression>, T> map) => (_cases, _map) = ([.. cases], map);

    /// <inheritdoc/>
    public int Count => _cases.Length;

    /// <inheritdoc/>
    public ParameterCase<T> this[int index] => _cases[index];

    /// <inheritdoc/>
    public IEnumerator<ParameterCase<T>> GetEnumerator() => ((IEnumerable<ParameterCase<T>>)_cases).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The result with the values inserted, from the case they belong to: <c>cases.For(a.Is(4))</c>.</summary>
    /// <exception cref="InvalidOperationException">No case holds for the values, or they leave several cases open.</exception>
    public T For(params Binding[] parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var open = _cases.Where(c => c.Requirements.All(r => Decide(parameters.Aggregate(r.Condition, (q, b) => q.Substitute(b.Name, Expression.Constant(b.Value))).Simplify())
            is not false)).ToList();
        return open switch
        {
            [var one] => _map(one.Value, e => parameters.Aggregate(e, (f, b) => f.Substitute(b.Name, Expression.Constant(b.Value))).Tidy()),
            [] => throw new InvalidOperationException($"No case holds for these values ({string.Join("; ", _cases.SelectMany(c => c.Requirements).Select(r => r.Condition).Distinct())}): insert them before the calculation."),
            _ => throw new InvalidOperationException($"The values leave {open.Count} cases open: {string.Join("; ", open.Select(c => string.Join(", ", c.Requirements.Select(r => r.Condition))))}."),
        };
    }

    // a condition without letters that Simplify leaves (roots, cos of acos, ...): decided by its value to 40 digits when that is clearly away from 0
    private static bool? Decide(Condition c)
    {
        if (c is Condition.Constant k)
        {
            return k.Value;
        }

        if (c is not Condition.Relation r || !r.Left.GetVariables().IsEmpty || !r.Right.GetVariables().IsEmpty)
        {
            return null;
        }

        Rational d;
        try { d = (r.Left - r.Right).Evaluate(EvaluationContext.Empty.WithDigits(40)); }
        catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException or InvalidOperationException) { return null; }
        if (Rational.Abs(d) < new Rational(1, System.Numerics.BigInteger.Pow(10, 25)))
        {
            return null;
        }

        return r.Kind switch
        {
            RelationKind.Less or RelationKind.LessOrEqual => d.IsNegative,
            RelationKind.Greater or RelationKind.GreaterOrEqual => d.IsPositive,
            RelationKind.Equal => false,
            RelationKind.NotEqual => true,
            _ => null,
        };
    }

    /// <summary>The cases with other expressions, for example with the original symbols.</summary>
    internal ParameterCases<T> Map(Func<Expression, Expression> f) => new(_cases.Select(c => new ParameterCase<T>(_map(c.Value, f),
        [.. c.Requirements.Select(r => r.Condition is Condition.Relation q ? r with { Condition = q with { Left = f(q.Left), Right = f(q.Right) } } : r)])), _map);

    /// <inheritdoc/>
    public override string ToString() => string.Join("; ", _cases);
}
