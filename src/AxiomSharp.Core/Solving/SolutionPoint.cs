#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Core.Solving;

/// <summary>What is known about the solution set of a <see cref="Problem"/>.</summary>
public enum SolutionStatus
{
    /// <summary>Every real solution is listed (under the stated requirements). An empty list proves that there is none.</summary>
    Complete,
    /// <summary>The listed solutions are correct, but there may be others.</summary>
    Partial,
    /// <summary>No method found a solution, and it is not proven that there is none.</summary>
    Unknown,
}

/// <summary>
/// One solution of a problem with one or several unknowns: <c>point[x]</c> is the value of $x$, and
/// <c>var (a, b) = point;</c> takes the values in the order of the unknowns.
/// </summary>
public sealed class SolutionPoint
{
    /// <summary>Creates the point with one value per unknown.</summary>
    public SolutionPoint(IEnumerable<VariableExpression> unknowns, IEnumerable<Expression> values, bool isExact = true)
    {
        Unknowns = [.. unknowns];
        Values = [.. values];
        IsExact = isExact;
        if (Unknowns.Length != Values.Length)
        {
            throw new ArgumentException("One value per unknown is needed.", nameof(values));
        }
    }

    /// <summary>The unknowns.</summary>
    public ImmutableArray<VariableExpression> Unknowns { get; }

    /// <summary>The values in the order of <see cref="Unknowns"/>; a free unknown has itself as value.</summary>
    public ImmutableArray<Expression> Values { get; }

    /// <summary><c>false</c> if the values are numerical approximations.</summary>
    public bool IsExact { get; }

    /// <summary>The integer parameters in the values if the point stands for infinitely many integer solutions; otherwise empty.</summary>
    public ImmutableArray<VariableExpression> Parameters { get; init; } = [];

    // exact member of a family whose formula contains roots; such a family satisfies all conditions
    internal Func<int, SolutionPoint>? Member { get; init; }

    /// <summary>The solution for the given values of <see cref="Parameters"/>: <c>pell.Point.At(2)</c>.</summary>
    /// <exception cref="ArgumentException">There is not one value per parameter, or a value is not in the parameter's domain.</exception>
    public SolutionPoint At(params int[] values)
    {
        if (values.Length != Parameters.Length)
        {
            throw new ArgumentException($"The solution has {Parameters.Length} parameter(s), not {values.Length}.", nameof(values));
        }

        for (int i = 0; i < values.Length; i++)
        {
            if (!Parameters[i].Domain.Contains(values[i]))
            {
                throw new ArgumentException($"{Parameters[i]} = {values[i]} is not in {Parameters[i].Domain}.", nameof(values));
            }
        }

        if (Member is { } member)
        {
            return member(values[0]);
        }

        var result = Values.AsEnumerable();
        for (int i = 0; i < values.Length; i++)
        {
            var (name, value) = (Parameters[i].Name, values[i]);
            result = result.Select(v => v.Substitute(name, Expression.Constant(new NumberSystems.Rational(value))));
        }
        return new SolutionPoint(Unknowns, result.Select(v => v.Simplify()), IsExact);
    }

    /// <summary>The value of the unknown.</summary>
    /// <exception cref="KeyNotFoundException">It is not an unknown of the problem.</exception>
    public Expression this[Expression unknown]
    {
        get
        {
            var variable = Expression.Var(unknown);
            for (int i = 0; i < Unknowns.Length; i++)
            {
                if (Unknowns[i].Symbol == variable.Symbol)
                {
                    return Values[i];
                }
            }

            throw new KeyNotFoundException($"{unknown} is not an unknown of the problem.");
        }
    }

    /// <summary>The values of two unknowns.</summary>
    public void Deconstruct(out Expression first, out Expression second)
    {
        Require(2);
        (first, second) = (Values[0], Values[1]);
    }

    /// <summary>The values of three unknowns.</summary>
    public void Deconstruct(out Expression first, out Expression second, out Expression third)
    {
        Require(3);
        (first, second, third) = (Values[0], Values[1], Values[2]);
    }

    /// <summary>The expression at this point.</summary>
    public Expression Substitute(Expression expression)
        => Replace(expression, (e, name, value) => e.Substitute(name, value)).Simplify();

    /// <summary>Whether the condition provably holds at this point.</summary>
    public bool Holds(Condition condition) => Substitute(condition).Decide() == true;

    internal Condition Substitute(Condition condition)
        => Replace(condition, (c, name, value) => c.Substitute(name, value)).Simplify();

    // values never contain a solved unknown, so one substitution after the other is simultaneous
    private T Replace<T>(T target, Func<T, string, Expression, T> substitute)
    {
        for (int i = 0; i < Unknowns.Length; i++)
        {
            if (!Values[i].Equals(Unknowns[i]))
            {
                target = substitute(target, Unknowns[i].Name, Values[i]);
            }
        }

        return target;
    }

    private void Require(int count)
    {
        if (Unknowns.Length != count)
        {
            throw new InvalidOperationException($"The problem has {Unknowns.Length} unknowns, not {count}.");
        }
    }

    /// <summary>
    /// <c>x = 3, y = 7</c>, approximations as <c>x ≈ 0.739085133215161</c> (15 digits; <see cref="Values"/> has 30). Exact values
    /// that are formulas in a <see cref="RootOfExpression"/> are shown as decimal numbers, too; <see cref="Values"/> has the formula.
    /// </summary>
    public override string ToString()
        => string.Join(", ", Unknowns.Zip(Values, (x, v) => v.Equals(x) ? $"{x} free"
            : !IsExact ? $"{x} ≈ {Decimal(v)}" : v is RootOfExpression && Unknowns.Length == 1 ? $"{x} = {v}" : Short(v) is { } d ? $"{x} ≈ {d}" : $"{x} = {v}"));

    // a formula in roots of polynomials without radicals as a decimal number, otherwise null
    internal static string? Short(Expression value)
    {
        static bool HasRoot(Expression e) => e is RootOfExpression || e.GetChildren().Any(HasRoot);
        return HasRoot(value) && value.GetVariables().Count == 0 ? Decimal(Expression.Constant(RealOrder.Value(value))) : null;
    }

    private static string Decimal(Expression value) => value is ConstantExpression c
        ? c.Value.ToDouble().ToString("G15", System.Globalization.CultureInfo.InvariantCulture) : value.ToString();
}

/// <summary>A point that was found but violates a domain or a guard.</summary>
/// <param name="Point">The point.</param>
/// <param name="Reason">What it violates.</param>
public sealed record DiscardedPoint(SolutionPoint Point, string Reason);
