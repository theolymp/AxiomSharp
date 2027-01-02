using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// $\Gamma(x + h) = c$ with a rational $c \ge 1$ on a set where $u = x + h \gt 0$. $\Gamma$ is strictly convex there, so it
/// takes a value at most twice. $\Gamma(1) = \Gamma(2) = 1$ and $\Gamma(u) \ge 0.88 / u$ for small $u$, so for $c \gt 1$
/// there is exactly one root in $(1/(2c), 1)$ and one above 2; the latter is the integer $n$ exactly if $(n-1)! = c$.
/// Convexity also gives $\Gamma \ge 1$ outside $(1, 2)$, so for $c \lt 1$ every root lies in $(1, 2)$: interval
/// arithmetic there proves that there are two (above the minimum $0.8856\ldots$) or none.
/// </summary>
internal static class GammaEquation
{
    // 170! is near the largest double; larger values are left to the general methods
    private const int MaximumArgument = 170;

    /// <summary>The solutions of a conjunction of such an equation and a condition on $u \gt 0$, else <c>null</c>.</summary>
    public static InequalityResult? Solve(Condition.Conjunction both, VariableExpression x)
        => Try(both.Left, both.Right, x) ?? Try(both.Right, both.Left, x);

    private static InequalityResult? Try(Condition equation, Condition domain, VariableExpression x)
    {
        if (equation is not Condition.Relation { Kind: RelationKind.Equal } eq)
        {
            return null;
        }

        var (gamma, value) = eq.Left is FunctionExpression ? (eq.Left, eq.Right) : (eq.Right, eq.Left);
        if (gamma is not FunctionExpression { FunctionName: KnownFunctions.Gamma, Argument: var u }
            || value is not ConstantExpression { Value: var c, IsApproximate: false }
            || Shift(u, x.Name) is not { } h
            || domain.Intervals(x) is not { } within
            || !within.Except(IntervalSet.Of([new RealInterval(Expression.Constant(-h), false, null, false)])).IsEmpty)
        {
            return null;
        }

        var roots = new List<(Expression Root, Rational At, bool Exact)>();
        if (c.IsOne)
        {
            roots.Add((Expression.Constant(Rational.One - h), Rational.One - h, true));
            roots.Add((Expression.Constant(2 - h), 2 - h, true));
        }
        else if (c < Rational.One)
        {
            if (c.Numerator.Sign > 0)
            {
                RealRootSet between;
                try { between = CertifiedRoots.Find(eq.Left - eq.Right, x, Rational.One - h, 2 - h); }
                catch (Exception e) when (e is NotSupportedException or ArgumentException or OverflowException) { return null; }

                if (!between.IsComplete)
                {
                    return null;
                }

                roots.AddRange(between.Roots.Select(r => (r.ToExpression(), r.Value, r.Exact is not null)));
            }
        }
        else
        {
            var f = eq.Left - eq.Right;
            int n = 2;
            BigInteger factorial = 1;                    // (n - 1)!
            while (new Rational(factorial) < c && n < MaximumArgument)
            {
                factorial *= n;
                n++;
            }

            if (new Rational(factorial) < c || Certified(f, x, Rational.One / (2 * c) - h, Rational.One - h) is not { } low)
            {
                return null;
            }

            roots.Add(low);
            if (new Rational(factorial) == c)
            {
                roots.Add((Expression.Constant(n - h), n - h, true));
            }
            else if (Certified(f, x, 2 - h, n - h) is { } high)
            {
                roots.Add(high);
            }
            else
            {
                return null;
            }
        }

        // an approximate root is compared by its value: the condition on u has rational ends
        ImmutableArray<(Expression Root, Rational At, bool Exact)> kept = [.. roots.Where(r => within.Contains(r.At))];
        return new InequalityResult(IntervalSet.Points(kept.Select(r => r.Root)), kept.All(r => r.Exact), InequalityMethod.IntervalNewton, []);
    }

    // the single root in [a, b], proved
    private static (Expression, Rational, bool)? Certified(Expression f, VariableExpression x, Rational a, Rational b)
    {
        RealRootSet found;
        try { found = CertifiedRoots.Find(f, x, a, b); }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or OverflowException) { return null; }

        return found is { IsComplete: true, Roots: [var root] } ? (root.ToExpression(), root.Value, root.Exact is not null) : null;
    }

    // h with u = x + h
    private static Rational? Shift(Expression u, string x)
        => u switch
        {
            VariableExpression v when v.Name == x => Rational.Zero,
            AddExpression { Left: VariableExpression v, Right: ConstantExpression { Value: var h } } when v.Name == x => h,
            AddExpression { Left: ConstantExpression { Value: var h }, Right: VariableExpression v } when v.Name == x => h,
            SubtractExpression { Left: VariableExpression v, Right: ConstantExpression { Value: var h } } when v.Name == x => -h,
            _ => null,
        };
}
