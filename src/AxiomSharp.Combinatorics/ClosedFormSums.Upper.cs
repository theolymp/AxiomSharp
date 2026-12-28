using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    // the upper bound a n + b
    private static ClosedSum? ClosedFormAffine(Expression f, VariableExpression k, int from, Expression upper)
    {
        var names = upper.GetVariables();
        if (names.Count != 1 || names.Contains(k.Name)
            || Telescoping.Slope(upper, k, Expression.Variable(names.First())) is not var (a, b))
        {
            throw new ArgumentException("The upper bound must be a variable n or a n + b with a positive integer a", nameof(upper));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(from, -MaxLowerBound);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(from, MaxLowerBound);
        var n = Expression.Variable(names.First());
        if (!HasMixedFactorial(f, k.Name, n.Name))
        {
            var used = f.GetVariables();
            var name = "m";
            while (used.Contains(name) || name == n.Name || name == k.Name)
            {
                name += "_";
            }

            var m = Expression.Variable(name);
            if (ClosedForm(f, k, from, m) is not { } inner)
            {
                return null;
            }

            Expression At(Expression e)
            {
                using (Steps.Suppress())
                {
                    return e.Substitute(m, upper).Simplify();
                }
            }

            var sum = new ClosedSum(At(inner.Value), n, from, CeilDivide(inner.ValidFrom - b, a),
                [.. inner.Exceptions.Select(x => x with { Value = At(x.Value) })])
            {
                Requirements = inner.Requirements,
                AngleCases = [.. inner.AngleCases.Select(x => x with { Value = At(x.Value) })],
                Upper = upper,
            };
            Steps.Add($"Substitute the upper bound for {name}", sum.Value, rule: "substitution");
            return sum;
        }

        // the sum up to n, extended by vanishing terms
        if ((a > 1 || b >= 0) && Telescoping.VanishesAboveBound(f, k, n) is { } start
            && Summation.Binomial(f, k, n, from) is { } definite)
        {
            int first = a > 1 ? Math.Max(start, CeilDivide(-b, a - 1)) : start;
            return definite with { ValidFrom = Math.Max(definite.ValidFrom, first), Upper = upper };
        }

        return Telescoping.ClosedForm(f, k, n, from, a, b) is { } telescoped ? telescoped with { Upper = upper } : null;

        static int CeilDivide(int x, int y) => x > 0 ? (x + y - 1) / y : -(-x / y);
    }
}
