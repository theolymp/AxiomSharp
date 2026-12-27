using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    private sealed partial class Telescoping
    {
        private const int MaxHypergeometricDegree = 30;
        private const int MaxFactorChoices = 1024;

        // S(n) = sum of hypergeometric solutions of a recurrence of order J >= 2 (Petkovsek's algorithm over Q). A solution
        // has y(n+1)/y(n) = z a(n)/b(n) c(n+1)/c(n) with a | p_0(n), b | p_J(n-J+1) and a polynomial c. A combination that
        // agrees with S at J consecutive n, from where p_J has no zero, agrees with it everywhere after.
        private static ClosedSum? HypergeometricClosedForm(Result result, VariableExpression n, int from, int u, int v)
        {
            ClosedSum sum;
            using (Steps.Suppress())
            {
                var p = result.Recurrence.Coefficients;
                int order = result.Recurrence.Order;
                if (p[0].IsZero)
                {
                    return null;
                }

                var (leadingRoots, _) = p[order].RationalRootsWithMultiplicity();
                var aChoices = Divisors(p[0].RationalRootsWithMultiplicity().Roots);
                var bChoices = Divisors([.. leadingRoots.Select(x => (x.Root + order - 1, x.Multiplicity))]);
                if (aChoices is null || bChoices is null || (long)aChoices.Count * bChoices.Count > MaxFactorChoices)
                {
                    return null;
                }

                int lowest = leadingRoots.Where(x => x.Root.IsInteger).Select(x => (int)Math.Min(MaxClosedStart, (double)x.Root.Numerator) + 1)
                    .Append(result.Recurrence.ValidFrom).Max();

                var candidates = new List<(List<(Rational Root, int Power)> Roots, Rational Z, Poly C)>();
                foreach (var a in aChoices)
                {
                    foreach (var b in bChoices)
                    {
                        AddSolutions(p, a, b, candidates);
                    }
                }

                if (candidates.Count == 0)
                {
                    return null;
                }

                // one start for all of them, beyond every root, so that no factor of a product is zero or undefined
                var largest = candidates.SelectMany(x => x.Roots).Select(x => x.Root).Append(Rational.Zero).Max();
                if (largest > MaxClosedStart || lowest > MaxClosedStart)
                {
                    return null;
                }

                int start = Math.Max(lowest, (int)Rational.Floor(largest).Numerator + 1);
                var basis = new List<Expression>();
                var values = new List<Rational[]>();
                foreach (var (roots, ratio, c) in candidates)
                {
                    var z = ratio;
                    if (Product([.. roots], n, start, ref z) is not { } product)
                    {
                        continue;
                    }

                    Expression y = product;
                    if (c.Degree > 0 || c[0] != Rational.One)
                    {
                        y *= c.ToExpression(n);
                    }

                    if (z != Rational.One)
                    {
                        y = Expression.Constant(Rational.Pow(z, -start)) * Expression.Pow(Expression.Constant(z), n) * y;
                    }

                    basis.Add(y);
                    values.Add([.. Enumerable.Range(start, order).Select(m => y.Evaluate(new Dictionary<string, Rational> { [n.Name] = m }))]);
                }

                var initial = Enumerable.Range(start, order).Select(m => SumAt(result.Term, m)).ToArray();
                if (Combine(values, initial) is not { } alpha)
                {
                    return null;
                }

                Expression closed = Expression.Constant(Rational.Zero);
                for (int i = 0; i < alpha.Length; i++)
                {
                    if (!alpha[i].IsZero)
                    {
                        closed += Expression.Constant(alpha[i]) * basis[i];
                    }
                }

                closed = closed.Simplify();
                for (int m = start; m < start + order + 4; m++)
                {
                    if (!Matches(closed, n, m, result.Term))
                    {
                        return null;
                    }
                }

                int validFrom = start;
                while (validFrom > 0 && InRange(result.Term, validFrom - 1, from, u, v)
                    && Matches(closed, n, validFrom - 1, result.Term))
                {
                    validFrom--;
                }

                sum = new ClosedSum(closed, n, from, validFrom, []);
            }

            Steps.Add($"Combine the hypergeometric solutions of the recurrence of order {result.Recurrence.Order} to match the first values",
                sum.Value, rule: "Petkovsek");
            return sum;
        }

        // the monic divisors with rational roots, as multisets of roots; null if there are too many
        private static List<List<Rational>>? Divisors(IReadOnlyList<(Rational Root, int Multiplicity)> roots)
        {
            List<List<Rational>> result = [[]];
            foreach (var (root, multiplicity) in roots)
            {
                if ((long)result.Count * (multiplicity + 1) > MaxFactorChoices)
                {
                    return null;
                }

                result = [.. result.SelectMany(d => Enumerable.Range(0, multiplicity + 1)
                    .Select(e => d.Concat(Enumerable.Repeat(root, e)).ToList()))];
            }

            return result;
        }

        private static void AddSolutions(IReadOnlyList<Poly> p, List<Rational> a, List<Rational> b,
            List<(List<(Rational Root, int Power)> Roots, Rational Z, Poly C)> solutions)
        {
            // a root in both cancels: that pair of divisors is covered by the smaller one
            if (a.Intersect(b).Any())
            {
                return;
            }

            int order = p.Count - 1;
            Poly Monic(List<Rational> roots, int shift) =>
                roots.Aggregate(Polynomial.Of(1), (product, r) => product * Polynomial.Of(shift - r, 1));
            var q = new Poly[order + 1];
            for (int j = 0; j <= order; j++)
            {
                q[j] = p[j];
                for (int i = 0; i < order; i++)
                {
                    q[j] *= i < j ? Monic(a, i) : Monic(b, i);
                }
            }

            // z is a root of the leading terms
            int degree = q.Max(x => x.Degree);
            var characteristic = Polynomial.Of([.. q.Select(x => x.Degree == degree ? x[degree] : Rational.Zero)]);
            foreach (var (z, _) in characteristic.RationalRootsWithMultiplicity().Roots)
            {
                if (z.IsZero)
                {
                    continue;
                }

                // sum_j z^j q_j(n) c(n+j) = 0 is linear in the coefficients of c
                var columns = new List<Poly>();
                for (int d = 0; d <= MaxHypergeometricDegree; d++)
                {
                    var column = Polynomial.Of(0);
                    var power = Rational.One;
                    for (int j = 0; j <= order; j++)
                    {
                        column += power * (q[j] * Polynomial.Of(j, 1).Pow(d));
                        power *= z;
                    }

                    columns.Add(column);
                    // the first dependency among the columns is a solution of least degree
                    if (Dependency(columns) is { } c)
                    {
                        var roots = a.Select(r => (r, 1)).Concat(b.Select(r => (r, -1))).ToList();
                        solutions.Add((roots, z, Polynomial.Of(c)));
                        break;
                    }
                }
            }
        }

        // the coefficients of a vanishing combination that ends with 1 for the last polynomial, or null
        private static Rational[]? Dependency(List<Poly> columns)
        {
            int rows = Math.Max(1, columns.Max(x => x.Degree) + 1);
            var values = columns.Take(columns.Count - 1)
                .Select(x => Enumerable.Range(0, rows).Select(i => i <= x.Degree ? x[i] : Rational.Zero).ToArray()).ToList();
            var last = columns[^1];
            var target = Enumerable.Range(0, rows).Select(i => i <= last.Degree ? -last[i] : Rational.Zero).ToArray();
            return Combine(values, target) is { } x ? [.. x, Rational.One] : null;
        }

        // x with sum_i x_i columns_i = target (free unknowns zero), or null
        private static Rational[]? Combine(List<Rational[]> columns, Rational[] target)
        {
            int rows = target.Length, count = columns.Count;
            var m = new Rational[rows][];
            for (int r = 0; r < rows; r++)
            {
                m[r] = [.. columns.Select(c => c[r]), target[r]];
            }

            var pivots = new List<int>();
            for (int col = 0; col < count && pivots.Count < rows; col++)
            {
                int rank = pivots.Count, pivot = rank;
                while (pivot < rows && m[pivot][col].IsZero)
                {
                    pivot++;
                }

                if (pivot == rows)
                {
                    continue;
                }

                (m[rank], m[pivot]) = (m[pivot], m[rank]);
                for (int r = 0; r < rows; r++)
                {
                    if (r == rank || m[r][col].IsZero)
                    {
                        continue;
                    }

                    var factor = m[r][col] / m[rank][col];
                    for (int c = col; c <= count; c++)
                    {
                        m[r][c] -= factor * m[rank][c];
                    }
                }

                pivots.Add(col);
            }

            if (Enumerable.Range(pivots.Count, rows - pivots.Count).Any(r => !m[r][count].IsZero))
            {
                return null;
            }

            var x = new Rational[count];
            for (int r = 0; r < pivots.Count; r++)
            {
                x[pivots[r]] = m[r][count] / m[r][pivots[r]];
            }

            return x;
        }
    }
}
