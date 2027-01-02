#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>Linear expressions $a_1x_1 + \dots + a_nx_n + c$ with rational numbers.</summary>
internal static class LinearForm
{
    /// <summary>The coefficients and the constant, or <c>null</c> if the expression is not linear in the unknowns.</summary>
    public static (Rational[] A, Rational C)? Read(MultivariatePolynomialRing ring, Expression f)
    {
        MultivariatePolynomial<Rational> p;
        try { p = ring.FromExpression(f); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or InvalidOperationException) { return null; }
        var a = Enumerable.Repeat(Rational.Zero, ring.Variables.Count).ToArray();
        var constant = Rational.Zero;
        foreach (var (m, c) in p.Terms)
        {
            int degree = 0, at = -1;
            for (int i = 0; i < m.Count; i++)
            {
                if (m[i] > 0) { degree += m[i]; at = i; }
            }

            if (degree > 1)
            {
                return null;
            }

            if (at < 0)
            {
                constant = c;
            }
            else
            {
                a[at] = c;
            }
        }
        return (a, constant);
    }

    public static BigInteger CommonDenominator(IEnumerable<Rational> a)
        => a.Aggregate(BigInteger.One, (l, v) => l / BigInteger.GreatestCommonDivisor(l, v.Denominator) * v.Denominator);
}

/// <summary>
/// Linear equations in integer unknowns: $Ax = b$ is brought to the echelon form $(AU)y = b$ by a unimodular matrix $U$
/// (integer column operations). The solutions are $x = x_0 + t_1v_1 + \dots + t_kv_k$ with integer parameters. If the
/// conditions leave finitely many values for a single parameter, the points are listed.
/// </summary>
internal static class DiophantineSystem
{
    private const int MaxListed = 1000;

    public static ImmutableArray<SolutionPoint>? Solve(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns, IReadOnlyList<Condition> conditions)
    {
        if (unknowns.Any(x => !Assumptions.DomainOf(x).IsInteger))
        {
            return null;
        }

        int n = unknowns.Count, m = equations.Count;
        var ring = new MultivariatePolynomialRing(VariableList.Of([.. unknowns]));
        var a = new BigInteger[m, n];
        var b = new BigInteger[m];
        for (int i = 0; i < m; i++)
        {
            if (LinearForm.Read(ring, equations[i]) is not var (row, c))
            {
                return null;
            }

            var scale = new Rational(LinearForm.CommonDenominator(row.Append(c)));
            for (int j = 0; j < n; j++)
            {
                a[i, j] = (row[j] * scale).Numerator;
            }

            b[i] = -(c * scale).Numerator;
        }

        // x = U y; column operations on A and U together
        var u = new BigInteger[n, n];
        for (int j = 0; j < n; j++)
        {
            u[j, j] = 1;
        }

        var y = new BigInteger[n];
        int rank = 0;
        for (int i = 0; i < m; i++)
        {
            for (int j = rank + 1; j < n; j++)
            {
                while (!a[i, j].IsZero)
                {
                    var q = a[i, rank] / a[i, j];           // Euclid on the two columns
                    Combine(rank, j, q);
                }
            }

            var rest = b[i];
            for (int j = 0; j < rank; j++)
            {
                rest -= a[i, j] * y[j];
            }

            if (rank == n || a[i, rank].IsZero)
            {
                if (!rest.IsZero)
                {
                    return None($"Equation {i + 1} contradicts the others");
                }

                continue;
            }
            y[rank] = BigInteger.DivRem(rest, a[i, rank], out var remainder);
            if (!remainder.IsZero)
            {
                return None($"Equation {i + 1} needs {rest} to be divisible by {BigInteger.Abs(a[i, rank])}");
            }

            rank++;
        }

        var start = new BigInteger[n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < rank; j++)
            {
                start[i] += u[i, j] * y[j];
            }
        }

        var directions = Enumerable.Range(rank, n - rank).Select(j => Enumerable.Range(0, n).Select(i => u[i, j]).ToArray()).ToList();
        foreach (var v in directions)
        {
            if (v.First(e => !e.IsZero).Sign < 0)
            {
                for (int i = 0; i < n; i++)
                {
                    v[i] = -v[i];
                }
            }
            // a short particular solution: remove the multiple of v nearest to the projection
            var dot = Rational.Zero;
            var norm = Rational.Zero;
            for (int i = 0; i < n; i++) { dot += new Rational(start[i] * v[i]); norm += new Rational(v[i] * v[i]); }
            var k = Rational.Round(dot / norm).Numerator;
            for (int i = 0; i < n; i++)
            {
                start[i] -= k * v[i];
            }
        }

        var parameters = Parameters(directions.Count, equations, conditions, unknowns);
        var values = new Expression[n];
        for (int i = 0; i < n; i++)
        {
            values[i] = Expression.Constant(new Rational(start[i]));
            for (int k = 0; k < directions.Count; k++)
            {
                values[i] += Expression.Constant(new Rational(directions[k][i])) * parameters[k];
            }

            values[i] = SystemDispatch.Expand(values[i]);
        }
        var general = new SolutionPoint(unknowns, values) { Parameters = [.. parameters] };
        Steps.Add(directions.Count == 0 ? $"The only integer solution is {general}"
            : $"All integer solutions: {general} with {string.Join(", ", parameters.Select(p => p.ToString()))} ∈ ℤ", rule: "unimodular elimination");
        return directions.Count == 1 && Listed(general, parameters[0], unknowns, conditions) is { } points ? points : [general];

        void Combine(int p, int q, BigInteger factor)
        {
            // column p <- column p - factor * column q, then exchange the two
            for (int r = 0; r < m; r++)
            {
                (a[r, p], a[r, q]) = (a[r, q], a[r, p] - factor * a[r, q]);
            }

            for (int r = 0; r < n; r++)
            {
                (u[r, p], u[r, q]) = (u[r, q], u[r, p] - factor * u[r, q]);
            }
        }

        static ImmutableArray<SolutionPoint>? None(string reason)
        {
            Steps.Add($"{reason}: there is no integer solution", rule: "divisibility");
            return ImmutableArray<SolutionPoint>.Empty;
        }
    }

    // the points for the finitely many parameter values that the conditions allow, or null if there are infinitely (or too) many
    private static ImmutableArray<SolutionPoint>? Listed(SolutionPoint general, VariableExpression t, IReadOnlyList<VariableExpression> unknowns, IReadOnlyList<Condition> conditions)
    {
        var allowed = IntervalSet.All;
        using (Steps.Suppress())
        using (Assumptions.Suspend())
        {
            foreach (var c in conditions.Concat(unknowns.Select(x => x.Domain.ToCondition(x))))
            {
                var s = general.Substitute(c);
                if (s is Condition.Constant { Value: true })
                {
                    continue;
                }

                if (s is Condition.Constant)
                {
                    return [];
                }

                if (s.Symbols.Any(v => v != t.Symbol))
                {
                    return null;
                }

                try { allowed = allowed.Intersect(s.Solve(t).FiniteSolution); }
                catch (NotSupportedException) { return null; }
            }
        }

        if (allowed.Intervals.Any(i => i.Lower is null || i.Upper is null))
        {
            return null;
        }

        var points = ImmutableArray.CreateBuilder<SolutionPoint>();
        foreach (var i in allowed.Intervals)
        {
            // one more on each side than the rounded bounds give; Contains decides
            var from = Rational.Ceiling(i.Lower!.Evaluate(40)) - 1;
            var to = Rational.Floor(i.Upper!.Evaluate(40)) + 1;
            if (to - from > MaxListed)
            {
                return null;
            }

            for (var k = from; k <= to; k += 1)
            {
                if (i.Contains(k))
                {
                    points.Add(new SolutionPoint(unknowns, general.Values.Select(v => v.Substitute(t.Name, Expression.Constant(k)).Simplify())));
                }
            }
        }
        Steps.Add($"The conditions allow {t} ∈ {allowed}: {points.Count} solution(s)", rule: "bounds of the parameter");
        return points.ToImmutable();
    }

    private static VariableExpression[] Parameters(int count, IReadOnlyList<Expression> equations, IReadOnlyList<Condition> conditions, IReadOnlyList<VariableExpression> unknowns)
    {
        var used = equations.SelectMany(e => e.GetSymbols()).Concat(conditions.SelectMany(c => c.Symbols)).Select(s => s.ToString())
            .Concat(unknowns.Select(x => x.Name)).ToHashSet();
        var names = count == 1 ? new[] { "t", "s", "k" }.Concat(Numbered()) : Numbered();
        var scope = new SymbolScope();
        return [.. names.Where(n => !used.Contains(n)).Take(count).Select(n => scope.Variable(n, Domain.Integers))];

        static IEnumerable<string> Numbered()
        {
            for (int i = 1; ; i++)
            {
                yield return $"t{i}";
            }
        }
    }
}
