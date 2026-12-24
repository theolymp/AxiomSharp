using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    private static partial class Summation
    {
        private sealed record Part(Expression? Value, int ValidFrom);

        public static ClosedSum? Solve(List<SummandTerm> terms, VariableExpression k, VariableExpression n, int from)
        {
            // factorials (a k + b)! become (a k)! times a rational function, so that shifted factorials combine
            var normal = SummandReader.Merge([.. terms.Select(Normalize)]);
            foreach (var i in Enumerable.Range(0, normal.Count))
            {
                normal[i] = Reduce(normal[i]);
            }

            var parts = new List<Expression>();
            var atUnity = new List<(Expression Base, int Index, Expression Value)>();
            int validFrom = from - 1;

            // terms p(k) q^k without factorials, grouped by q
            var polynomial = normal.Where(t => t.Factorials.Count == 0 && t.Den.Degree == 0).ToList();
            foreach (var group in polynomial.GroupBy(t => (t.Ratio, t.Base)))
            {
                var (ratio, symbol) = group.Key;
                var q = symbol is null ? Expression.Constant(ratio)
                    : ratio == Rational.One ? symbol : (Expression.Constant(ratio) * symbol).Simplify();
                if (q is ConstantExpression { Value: var z })
                {
                    foreach (var t in group)
                    {
                        var p = t.Num.Scale(Rational.One / t.Den[0]);
                        if (p.Degree > MaxDegree / 2 || (z.IsZero && from < 0))
                        {
                            return null;
                        }

                        parts.Add(With(t.Coefficient, z == Rational.One ? PowerSums(p, n, from) : Geometric(p, z, n, from)));
                    }
                }
                else
                {
                    var general = new List<Expression>();
                    var atOne = new List<Expression>();
                    foreach (var t in group)
                    {
                        var p = t.Num.Scale(Rational.One / t.Den[0]);
                        if (p.Degree > 20)
                        {
                            return null;
                        }

                        general.Add(With(t.Coefficient, Geometric(p, q, n, from)));
                        using (Steps.Suppress())
                        {
                            atOne.Add(With(t.Coefficient, PowerSums(p, n, from)));
                        }
                    }

                    if (atUnity.Count == MaxParameterBases)
                    {
                        return null;
                    }

                    atUnity.Add((q, parts.Count, Total(atOne)));
                    parts.Add(Total(general));
                }
            }

            // everything else: Gosper's algorithm
            foreach (var t in normal.Except(polynomial))
            {
                if (t.Base is not null || t.Ratio.IsZero || (Gosper(t, k, n, from) ?? Harmonic(t, n, from)) is not { } part)
                {
                    return null;
                }

                validFrom = Math.Max(validFrom, part.ValidFrom);
                parts.Add(With(t.Coefficient, part.Value!));
            }

            using (Steps.Suppress())
            {
                var value = Total(parts).Simplify();
                // several parameter bases can equal 1 at the same time: one case for every non-empty set of them
                var cases = new List<SumCase>();
                for (int set = 1; set < 1 << atUnity.Count; set++)
                {
                    var chosen = atUnity.Where((_, i) => (set & (1 << i)) != 0).ToList();
                    var replaced = parts.Select((p, i) => chosen.Find(x => x.Index == i) is { Value: { } v } ? v : p).ToList();
                    cases.Add(new SumCase([.. chosen.Select(x => x.Base)], Total(replaced).Simplify()));
                }

                return new ClosedSum(value, n, from, validFrom, cases);
            }
        }

        private static Expression Total(IReadOnlyList<Expression> parts)
        {
            Expression? total = null;
            foreach (var p in parts)
            {
                total = total is null ? p : total + p;
            }

            return total ?? Expression.Constant(Rational.Zero);
        }

        private static Expression With(Expression? coefficient, Expression value)
            => coefficient is null ? value : coefficient * value;

        private static SummandTerm Normalize(SummandTerm t)
        {
            var num = t.Num;
            var den = t.Den;
            var factorials = new SortedDictionary<(int A, int B), int>();
            foreach (var ((a, b), e) in t.Factorials)
            {
                // (a k + b)! / (a k)!
                var product = Polynomial.Of(Rational.One);
                for (int j = Math.Min(b, 0) + 1; j <= Math.Max(b, 0); j++)
                {
                    product *= Polynomial.Of(j, a);
                }

                var power = product.Pow(Math.Abs(e));
                if ((b > 0) == (e > 0))
                {
                    num *= power;
                }
                else
                {
                    den *= power;
                }

                factorials[(a, 0)] = factorials.GetValueOrDefault((a, 0)) + e;
                if (factorials[(a, 0)] == 0)
                {
                    factorials.Remove((a, 0));
                }
            }

            return t with { Num = num, Den = den, Factorials = factorials };
        }

        // gcd, factorisation and root search would only clutter the worked solution
        private static T Quietly<T>(Func<T> compute)
        {
            using (Steps.Suppress())
            {
                return compute();
            }
        }

        private static Poly Gcd(Poly a, Poly b) => Quietly(() => PolyMath.Gcd(a, b));

        private static SummandTerm Reduce(SummandTerm t)
        {
            var g = Gcd(t.Num, t.Den);
            var num = t.Num / g;
            var den = t.Den / g;
            var lead = Rational.One / den.LeadingCoefficient;
            return t with { Num = num.Scale(lead), Den = den.Scale(lead) };
        }

        // sum_{k=from}^{n} p(k) = sum_i p_i (S_i(n) - S_i(from - 1))
        private static Expression PowerSums(Poly p, VariableExpression n, int from)
        {
            var total = Polynomial.Of(Rational.Zero);
            for (int i = 0; i <= p.Degree; i++)
            {
                if (!p[i].IsZero)
                {
                    total += Polynomial.Of(PowerSumPolynomial(i)).Scale(p[i]);
                }
            }

            total -= Polynomial.Of(total.Evaluate(from - 1));
            var value = total.ToExpression(n);
            Steps.Add("Sum the powers of the index by Faulhaber's formula", value, rule: "Faulhaber formula");
            return value;
        }

        // p, Delta p, Delta^2 p, ... with Delta p(k) = p(k+1) - p(k)
        private static List<Poly> Differences(Poly p)
        {
            var shift = Polynomial.Of(Rational.One, Rational.One);
            var result = new List<Poly>();
            for (var d = p; !d.IsZero; d = d.Compose(shift) - d)
            {
                result.Add(d);
            }

            return result;
        }

        // rational q != 1: y(k) = sum_j (-q)^j Delta^j p(k) / (q-1)^(j+1) satisfies q y(k+1) - y(k) = p(k)
        private static Expression Geometric(Poly p, Rational q, VariableExpression n, int from)
        {
            var differences = Differences(p);
            var y = Polynomial.Of(Rational.Zero);
            for (int j = 0; j < differences.Count; j++)
            {
                y += differences[j].Scale(Rational.Pow(-q, j) / Rational.Pow(q - Rational.One, j + 1));
            }

            var upper = y.Compose(Polynomial.Of(Rational.One, Rational.One));
            var lower = q.IsZero && from == 0 ? y[0] : Rational.Pow(q, from) * y.Evaluate(from);
            var value = Expression.Pow(Expression.Constant(q), n + 1) * upper.ToExpression(n) - Expression.Constant(lower);
            Steps.Add("Sum p(k) q^k with the antidifference q^k y(k), where q y(k+1) - y(k) = p(k)", value, rule: "geometric summation");
            return value;
        }

        // the same with a parameter q, over the common denominator (q-1)^(d+1)
        private static Expression Geometric(Poly p, Expression q, VariableExpression n, int from)
        {
            var differences = Differences(p);
            var shift = Polynomial.Of(Rational.One, Rational.One);
            var minusOne = q - 1;
            var upper = new List<Expression>();
            var lower = new List<Expression>();
            for (int j = 0; j < differences.Count; j++)
            {
                Expression factor = Expression.Constant(j % 2 == 0 ? Rational.One : -Rational.One);
                if (j > 0)
                {
                    factor *= Expression.Pow(q, j);
                }

                if (differences.Count - 1 - j > 0)
                {
                    factor *= Expression.Pow(minusOne, differences.Count - 1 - j);
                }

                upper.Add(factor * differences[j].Compose(shift).ToExpression(n));
                var atStart = differences[j].Evaluate(from);
                if (!atStart.IsZero)
                {
                    lower.Add(factor * Expression.Constant(atStart));
                }
            }

            var value = (Expression.Pow(q, n + 1) * Total(upper) - Expression.Pow(q, from) * Total(lower))
                / Expression.Pow(minusOne, differences.Count);
            Steps.Add($"Sum p(k) q^k with the antidifference q^k y(k), where q y(k+1) - y(k) = p(k); valid for q = {q} other than 1",
                value, rule: "geometric summation");
            return value;
        }

        private static Part? Gosper(SummandTerm term, VariableExpression index, VariableExpression n, int from)
        {
            var shift = Polynomial.Of(Rational.One, Rational.One);
            var fp = Polynomial.Of(Rational.One);
            var fq = Polynomial.Of(Rational.One);
            foreach (var ((a, _), e) in term.Factorials)
            {
                for (int j = 1; j <= a; j++)
                {
                    var factor = Polynomial.Of(j, a).Pow(Math.Abs(e));
                    if (e > 0)
                    {
                        fp *= factor;
                    }
                    else
                    {
                        fq *= factor;
                    }
                }

                if (fp.Degree > MaxDegree || fq.Degree > MaxDegree)
                {
                    return null;
                }
            }

            // term ratio t(k+1)/t(k) = top/bottom
            var top = (term.Num.Compose(shift) * term.Den * fp).Scale(term.Ratio);
            var bottom = term.Num * term.Den.Compose(shift) * fq;
            var common = Gcd(top, bottom);
            top /= common;
            bottom /= common;
            var lead = Rational.One / bottom.LeadingCoefficient;
            top = top.Scale(lead);
            bottom = bottom.Scale(lead);
            var k = index.Name;
            if (Steps.IsRecording)
            {
                Steps.Add("Term ratio t(k+1)/t(k)", top.ToExpression(index) / bottom.ToExpression(index), rule: "Gosper algorithm");
            }

            // t(k+1)/t(k) = a(k) c(k+1) / (b(k) c(k)) with gcd(a(k), b(k+h)) = 1 for all integers h >= 0
            var (pa, pb, c) = (top, bottom, Polynomial.Of(Rational.One));
            var factorsOfC = new List<(Poly Factor, int Shift)>();
            foreach (int h in Dispersion(top, bottom))
            {
                var g = Gcd(pa, pb.Compose(Polynomial.Of(h, 1)));
                if (g.Degree < 1)
                {
                    continue;
                }

                g = g.MakeMonic();
                if (c.Degree + (long)g.Degree * h > MaxDegree)
                {
                    return null;
                }

                pa /= g;
                pb /= g.Compose(Polynomial.Of(-h, 1));
                factorsOfC.Add((g, h));
                for (int i = 1; i <= h; i++)
                {
                    c *= g.Compose(Polynomial.Of(-i, 1));
                }
            }

            var previous = pb.Compose(Polynomial.Of(-1, 1));
            if (SolveKey(pa, previous, c) is not { } x)
            {
                return null;
            }

            if (Steps.IsRecording)
            {
                Steps.Add($"Gosper equation a({k}) x({k}+1) - b({k}-1) x({k}) = c({k}) solved by x", x.ToExpression(index), rule: "Gosper algorithm");
            }

            // antidifference T(k) = y(k) t(k), written as G(k) q^k F(k)
            var gn = term.Num * previous * x;
            var gd = term.Den * c;
            var reduce = Gcd(gn, gd);
            gn /= reduce;
            gd /= reduce;
            var normalize = Rational.One / gd.LeadingCoefficient;
            gn = gn.Scale(normalize);
            gd = gd.Scale(normalize);

            // proof: G(k+1) q F(k+1)/F(k) - G(k) = R(k)
            var left = ((gn.Compose(shift) * fp * gd).Scale(term.Ratio) - gn * gd.Compose(shift) * fq) * term.Den;
            if (left != term.Num * gd.Compose(shift) * gd * fq)
            {
                return null;
            }

            // T is valid from the first integer on which it has no pole
            int start = from;
            // gd divides Den c with c = prod g(k-1) ... g(k-h): its roots are among those of Den and the shifted ones of g,
            // which is far cheaper than searching the roots of gd itself
            var candidates = Quietly(() => term.Den.RationalRoots()
                .Concat(factorsOfC.SelectMany(f => f.Factor.RationalRoots()
                    .SelectMany(r => Enumerable.Range(1, f.Shift).Select(i => r + i))))
                .ToList());
            foreach (var root in candidates.Where(r => r.IsInteger && gd.Evaluate(r).IsZero))
            {
                if (root.IsInteger && root >= start)
                {
                    if (root - from >= MaxLeadingTerms)
                    {
                        return null;
                    }

                    start = (int)root.Numerator + 1;
                }
            }

            // the factorials at the bounds are evaluated exactly
            if (term.Factorials.Count > 0 && start > MaxLeadingTerms)
            {
                return null;
            }

            var constant = Rational.Zero;
            for (int i = from; i < start; i++)
            {
                constant += TermAt(term, i);
            }

            constant -= gn.Evaluate(start) / gd.Evaluate(start) * PowerAndFactorials(term, start);

            var next = n + 1;
            var antidifference = gn.Compose(shift).ToExpression(n);
            if (gd.Degree > 0)
            {
                antidifference = antidifference / gd.Compose(shift).ToExpression(n);
            }

            if (term.Ratio != Rational.One)
            {
                antidifference *= Expression.Pow(Expression.Constant(term.Ratio), next);
            }

            foreach (var ((a, _), e) in term.Factorials)
            {
                RegisterFactorial();
                var factorial = Expression.Function("factorial", a == 1 ? next : a * next);
                var power = Math.Abs(e) == 1 ? factorial : Expression.Pow(factorial, Math.Abs(e));
                antidifference = e > 0 ? antidifference * power : antidifference / power;
            }

            var value = constant.IsZero ? antidifference : antidifference + Expression.Constant(constant);
            Steps.Add("Telescope with the antidifference: T(n+1) minus T at the lower bound", value, rule: "Gosper algorithm");
            return new Part(value, start - 1);
        }

        private static Rational PowerAndFactorials(SummandTerm term, int k)
        {
            var value = Rational.Pow(term.Ratio, k);
            foreach (var ((a, _), e) in term.Factorials)
            {
                value *= Rational.Pow(new Rational(Combinatorics.Factorial(a * k)), e);
            }

            return value;
        }

        private static Rational TermAt(SummandTerm term, int k)
            => term.Num.Evaluate(k) / term.Den.Evaluate(k) * PowerAndFactorials(term, k);

        // The integers 0 <= h <= MaxDegree for which a(k) and b(k+h) can have a common factor: those for which they have one
        // modulo a prime p that divides neither leading coefficient (a common factor over Q survives the reduction). The
        // caller takes the exact gcd, so an unlucky prime costs nothing but that gcd. No factorisation is needed.
        private static IEnumerable<int> Dispersion(Poly a, Poly b)
        {
            if (a.Degree < 1 || b.Degree < 1)
            {
                return [];
            }

            var left = Residues(a);
            var right = Residues(b);
            if (left[^1] == 0 || right[^1] == 0)
            {
                return Enumerable.Range(0, MaxDegree + 1);
            }

            var shifts = new List<int>();
            var u = new long[left.Length];
            var v = new long[right.Length];
            for (int h = 0; h <= MaxDegree; h++)
            {
                left.CopyTo(u, 0);
                right.CopyTo(v, 0);
                if (!Coprime(u, v))
                {
                    shifts.Add(h);
                }

                // Taylor shift by one: b(k + h) -> b(k + h + 1)
                for (int i = 0; i < right.Length - 1; i++)
                {
                    for (int j = right.Length - 2; j >= i; j--)
                    {
                        right[j] = (right[j] + right[j + 1]) % Prime;
                    }
                }
            }

            return shifts;
        }

        private const long Prime = int.MaxValue;    // 2^31 - 1, so products of residues fit in a long

        // the coefficients modulo Prime; a coefficient whose denominator Prime divides becomes 0 and so does the leading one,
        // which makes the caller try every shift
        private static long[] Residues(Poly p)
        {
            var result = new long[p.Degree + 1];
            for (int i = 0; i <= p.Degree; i++)
            {
                long denominator = (long)(p[i].Denominator % Prime);
                if (denominator == 0)
                {
                    return new long[p.Degree + 1];
                }

                long numerator = ((long)(p[i].Numerator % Prime) + Prime) % Prime;
                result[i] = numerator * Inverse(denominator) % Prime;
            }

            return result;
        }

        // Fermat: x^(Prime - 2)
        private static long Inverse(long x)
        {
            long inverse = 1;
            for (long e = Prime - 2; e > 0; e >>= 1, x = x * x % Prime)
            {
                if ((e & 1) != 0)
                {
                    inverse = inverse * x % Prime;
                }
            }

            return inverse;
        }

        // Euclid modulo Prime on non-zero leading coefficients; overwrites both arrays
        private static bool Coprime(long[] u, long[] v)
        {
            int m = u.Length - 1, n = v.Length - 1;
            while (n > 0)
            {
                long inverse = Inverse(v[n]);

                for (; m >= n; m--)
                {
                    long factor = u[m] * inverse % Prime;
                    if (factor != 0)
                    {
                        for (int j = 0; j <= n; j++)
                        {
                            u[m - n + j] = (u[m - n + j] + (Prime - factor) * v[j]) % Prime;
                        }
                    }
                }

                while (m >= 0 && u[m] == 0)
                {
                    m--;
                }

                if (m < 0)
                {
                    return false;    // v divides u
                }

                (u, v, m, n) = (v, u, n, m);
            }

            return true;
        }

        // polynomial solution of a(k) x(k+1) - b(k) x(k) = c(k)
        private static Poly? SolveKey(Poly a, Poly b, Poly c)
        {
            int bound;
            if (a.Degree != b.Degree || a.LeadingCoefficient != b.LeadingCoefficient)
            {
                bound = c.Degree - Math.Max(a.Degree, b.Degree);
            }
            else
            {
                int d = a.Degree;
                bound = c.Degree - d + 1;
                var other = d > 0 ? (b[d - 1] - a[d - 1]) / a.LeadingCoefficient : Rational.Zero;
                if (other.IsInteger && other >= 0 && other <= MaxDegree)
                {
                    bound = Math.Max(bound, (int)other.Numerator);
                }
            }

            if (bound < 0 || bound > MaxDegree)
            {
                return null;
            }

            var shift = Polynomial.Of(Rational.One, Rational.One);
            var columns = new List<Poly>();
            var power = Polynomial.Of(Rational.One);
            var shifted = Polynomial.Of(Rational.One);
            for (int j = 0; j <= bound; j++)
            {
                columns.Add(a * shifted - b * power);
                power *= Polynomial.X;
                shifted *= shift;
            }

            int rows = Math.Max(c.Degree, columns.Max(p => p.Degree)) + 1;
            var m = new Rational[rows][];
            for (int r = 0; r < rows; r++)
            {
                m[r] = [.. columns.Select(p => p[r]), c[r]];
            }

            var pivots = new List<int>();
            for (int col = 0, row = 0; col <= bound && row < rows; col++)
            {
                int found = Array.FindIndex(m, row, line => !line[col].IsZero);
                if (found < 0)
                {
                    continue;
                }

                (m[row], m[found]) = (m[found], m[row]);
                var inverse = Rational.One / m[row][col];
                for (int j = col; j <= bound + 1; j++)
                {
                    m[row][j] *= inverse;
                }

                for (int r = 0; r < rows; r++)
                {
                    if (r != row && !m[r][col].IsZero)
                    {
                        var factor = m[r][col];
                        for (int j = col; j <= bound + 1; j++)
                        {
                            m[r][j] -= factor * m[row][j];
                        }
                    }
                }

                pivots.Add(col);
                row++;
            }

            for (int r = pivots.Count; r < rows; r++)
            {
                if (!m[r][bound + 1].IsZero)
                {
                    return null;
                }
            }

            var solution = new Rational[bound + 1];
            Array.Fill(solution, Rational.Zero);
            for (int r = 0; r < pivots.Count; r++)
            {
                solution[pivots[r]] = m[r][bound + 1];
            }

            return Polynomial.Of(solution);
        }
    }

    internal static void RegisterFactorial()
    {
        if (!FunctionRegistry.Contains("factorial"))
        {
            FunctionRegistry.Register("factorial", (x, _) => x.IsInteger && x >= 0 && x <= 100_000
                ? new Rational(Combinatorics.Factorial((int)x.Numerator))
                : throw new ArgumentException("factorial needs an integer from 0 to 100000 (reference AxiomSharp.AdvancedFunctions for other arguments)"));
        }
    }
}
