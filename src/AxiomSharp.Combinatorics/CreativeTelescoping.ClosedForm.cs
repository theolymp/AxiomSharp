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
        private const int MaxClosedStart = 30;

        // S(n+1) = r(n) S(n) with rational r gives S(n) = S(n0) prod_{m=n0}^{n-1} r(m), written with factorials
        // the sum over from <= k <= u n + v
        public static ClosedSum? ClosedForm(Expression f, VariableExpression k, VariableExpression n, int from, int u = 1,
            int v = 0)
        {
            Telescoping? telescoping;
            Result? result;
            using (Steps.Suppress())
            {
                telescoping = For(f, k, n);
                // order one first; with parameters only order one is solved
                result = telescoping?.Read(f) is { } read
                    ? telescoping.Find(read, telescoping.HasParameters ? 1 : MaxTelescopingOrder) : null;
            }

            if (telescoping is null || result is null || !CoversSupport(result.Term, result.Start, from, u, v))
            {
                return null;
            }

            if (telescoping.HasParameters)
            {
                return telescoping.ParametricClosedForm(result, n, from, u, v);
            }

            if (result.Recurrence.Order > 1)
            {
                return Telescoping.HypergeometricClosedForm(result, n, from, u, v);
            }

            ClosedSum sum;
            using (Steps.Suppress())
            {
                var c0 = result.Recurrence.Coefficients[0];
                var c1 = result.Recurrence.Coefficients[1];
                var (top, restTop) = (-c0).RationalRootsWithMultiplicity();
                var (bottom, restBottom) = c1.RationalRootsWithMultiplicity();
                if (c0.IsZero || restTop.Degree > 0 || restBottom.Degree > 0)
                {
                    return null;
                }

                // start beyond every root, so that no factor of the product is zero or undefined
                var largest = top.Concat(bottom).Select(x => x.Root).Append(Rational.Zero).Max();
                if (largest > MaxClosedStart)
                {
                    return null;
                }

                int start = Math.Max(result.Recurrence.ValidFrom, (int)Rational.Floor(largest).Numerator + 1);
                var initial = SumAt(result.Term, start);
                var z = restTop[0] / restBottom[0];
                var roots = top.SelectMany(x => Enumerable.Repeat((x.Root, Power: 1), x.Multiplicity))
                    .Concat(bottom.SelectMany(x => Enumerable.Repeat((x.Root, Power: -1), x.Multiplicity)))
                    .ToList();
                if (Product(roots, n, start, ref z) is not { } product)
                {
                    return null;
                }

                var value = Expression.Constant(initial * Rational.Pow(z, -start));
                Expression closed = z == Rational.One ? value * product : value * Expression.Pow(Expression.Constant(z), n) * product;
                closed = closed.Simplify();

                // a last check against the sum itself
                for (int m = start; m < start + 4; m++)
                {
                    if (closed.Evaluate(new Dictionary<string, Rational> { [n.Name] = m }) != SumAt(result.Term, m))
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

            Steps.Add("Solve the recurrence of order one from its first value", sum.Value, rule: "creative telescoping");
            return sum;
        }

        private static bool Matches(Expression closed, VariableExpression n, int m, Term term)
        {
            try
            {
                return closed.Evaluate(new Dictionary<string, Rational> { [n.Name] = m }) == SumAt(term, m);
            }
            catch (Exception e) when (e is ArgumentException or ArithmeticException)
            {
                return false;
            }
        }

        // (a, b) if e = a n + b with a positive integer a
        internal static (int A, int B)? Slope(Expression e, VariableExpression k, VariableExpression n)
        {
            using (Steps.Suppress())
            {
                return For(e, k, n)?.Affine(e) is { A: > 0 and var a, B: 0, P.Length: 0, C: var c } ? (a, c) : null;
            }
        }

        // from which n on the terms F(n,k) with k > n are proved to vanish (and to have no poles), or null
        internal static int? VanishesAboveBound(Expression f, VariableExpression k, VariableExpression n)
        {
            using (Steps.Suppress())
            {
                if (For(f, k, n) is not { } telescoping || telescoping.Read(f) is not { } term
                    || NaturalFrom(term) is not { } start || start > MaxCheckedBelow)
                {
                    return null;
                }

                // a factorial (a n + b k + c)! in the denominator with b < 0 that is negative at k = n + 1 stays negative
                bool vanishes = term.Down.Keys.Any(x => x.P.Length == 0 && x.B < 0 && x.A + x.B <= 0
                    && (x.A + x.B) * start + x.B + x.C < 0);
                // no factorial in the numerator may have a pole there
                bool defined = term.Up.Keys.All(x => x.P.Length > 0
                    || (x.B >= 0 && (x.B == 0 || (x.A + x.B >= 0 && (x.A + x.B) * start + x.B + x.C >= 0))));
                return vanishes && defined ? start : null;
            }
        }

        private static bool InRange(Term term, int n, int from, int u, int v)
        {
            var (low, high) = Support(term, n);
            return low > high || (low >= from && high <= u * n + v);
        }

        // every term of the support has from <= k <= u n + v
        private static bool CoversSupport(Term term, int start, int from, int u, int v)
        {
            bool below = false, above = false;
            foreach (var (a, b, c, _) in term.Down.Keys.Where(x => x.P.Length == 0))
            {
                // ceil(-(a n + c) / b) >= from for all n
                below |= b > 0 && a <= 0 && -(a * start + c) > b * (from - 1);
                // floor((a n + c) / -b) <= u n + v for all n >= start
                above |= b < 0 && a + b * u <= 0 && (a + b * u) * start + c + b * (v + 1) < 0;
            }

            return below && above;
        }

        // prod_{m=start}^{n-1} prod (m - root)^power, up to a constant factor, which is taken from the value at start;
        // the powers of constants go into z
        private static Expression? Product(List<(Rational Root, int Power)> roots, VariableExpression n, int start, ref Rational z)
        {
            // the factor (root part) of the value at start is divided out at the end; z^start is divided out by the caller
            var factorials = new List<(int A, int C, int Power)>();
            var rest = roots.ToList();
            while (rest.Count > 0)
            {
                var (root, power) = rest[0];
                rest.RemoveAt(0);
                // m - root = m + t + p/q with 0 <= p/q < 1
                var shift = -root;
                int t = (int)Rational.Floor(shift).Numerator;
                var fraction = shift - t;
                if (fraction.IsZero)
                {
                    // prod (m + t) = (n + t - 1)! / const
                    factorials.Add((1, t - 1, power));
                    continue;
                }

                int q = (int)fraction.Denominator;
                if (fraction == new Rational(1, 2))
                {
                    // prod (2m + 2t + 1) / 2 = (2n + 2t)! / (n + t)! / 4^n / const
                    factorials.Add((2, 2 * t, power));
                    factorials.Add((1, t, -power));
                    z *= Rational.Pow(new Rational(1, 4), power);
                    continue;
                }

                if (q is not (3 or 4))
                {
                    return null;
                }

                // the conjugate residue 1 - p/q belongs to the same quotient of factorials
                int i = rest.FindIndex(x => x.Power == power && (-x.Root - t - (Rational.One - fraction)).IsZero);
                if (i < 0)
                {
                    return null;
                }

                rest.RemoveAt(i);
                if (q == 3)
                {
                    // prod (3m+3t+1)(3m+3t+2)/9 = (3n+3t)! / (n+t)! / 27^n / const
                    factorials.Add((3, 3 * t, power));
                    factorials.Add((1, t, -power));
                    z *= Rational.Pow(new Rational(1, 27), power);
                }
                else
                {
                    // prod (4m+4t+1)(4m+4t+3)/16 = (4n+4t)! / (2n+2t)! / 64^n / const
                    factorials.Add((4, 4 * t, power));
                    factorials.Add((2, 2 * t, -power));
                    z *= Rational.Pow(new Rational(1, 64), power);
                }
            }

            if (factorials.Any(x => x.A * start + x.C < 0))
            {
                return null;
            }

            RegisterFactorial();
            Expression? total = null;
            foreach (var group in factorials.GroupBy(x => (x.A, x.C)))
            {
                int power = group.Sum(x => x.Power);
                if (power == 0)
                {
                    continue;
                }

                var (a, c) = group.Key;
                Expression argument = a == 1 ? n : a * n;
                if (c != 0)
                {
                    argument = c > 0 ? argument + c : argument - (-c);
                }

                Expression factor = Expression.Function("factorial", argument);
                if (Math.Abs(power) > 1)
                {
                    factor = Expression.Pow(factor, Math.Abs(power));
                }

                total = total is null ? power > 0 ? factor : Expression.Constant(Rational.One) / factor
                    : power > 0 ? total * factor : total / factor;
            }

            // (n0 + t - 1)! and the like are part of the constant: divide the product by its value at the start
            total ??= Expression.Constant(Rational.One);
            var atStart = total.Evaluate(new Dictionary<string, Rational> { [n.Name] = start });
            return total / Expression.Constant(atStart);
        }
    }
}
