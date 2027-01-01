#nullable enable

using AxiomSharp.Core.Solving;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// The $\mathbb{Q}[x]$ members of <see cref="Polynomial{T}"/>: exact signs, rational roots, Sturm sequences and real-root
/// isolation (used by the inequality solver), antiderivatives, and the conversion from and to expressions.
/// </summary>
public static partial class Polynomial
{
    /// <summary>The polynomial $\sum_k c_k x^k$ over $\mathbb{Q}$ from a sequence (lowest degree first).</summary>
    public static Polynomial<Rational> Of(IEnumerable<Rational> coefficients)
        => Polynomial<Rational>.Create(Q, coefficients);

    /// <summary>The monomial $c\,x^{k}$ over $\mathbb{Q}$.</summary>
    public static Polynomial<Rational> Monomial(Rational c, int k) => Polynomial<Rational>.MonomialOver(Q, c, k);

    /// <summary>The linear factor $x - r$ over $\mathbb{Q}$.</summary>
    public static Polynomial<Rational> Linear(Rational root) => Of(-root, Rational.One);

    private static WitnessField<Rational, FieldOf<Rational>> Q => WitnessField<Rational, FieldOf<Rational>>.Instance;

    /// <summary>Typed-variable form of <see cref="TryFrom(Expression, string, out Polynomial{Rational})"/>.</summary>
    public static bool TryFrom(Expression expression, VariableExpression variable, [NotNullWhen(true)] out Polynomial<Rational>? polynomial)
    {
        polynomial = null;
        return (!Symbol.HasHomonyms || expression.GetSymbols().All(s => s == variable.Symbol || s.ToString() != variable.Name))
            && TryFrom(expression, variable.Name, out polynomial);
    }

    /// <summary>
    /// Tries to read <paramref name="expression"/> as a polynomial in the variable <paramref name="variable"/>
    /// with rational coefficients (sums, products, quotients by constants, non-negative integer powers).
    /// </summary>
    public static bool TryFrom(Expression expression, string variable, [NotNullWhen(true)] out Polynomial<Rational>? polynomial)
    {
        // several different variables of this name are not one indeterminate
        polynomial = Symbol.HasHomonyms && expression.GetSymbols().Count(s => s.ToString() == variable) > 1 ? null : From(expression, variable);
        return polynomial is not null;
    }

    private static Polynomial<Rational>? From(Expression e, string x)
    {
        switch (e)
        {
            case ConstantExpression c: return Of(c.Value);
            case VariableExpression v: return v.Name == x ? X : null;
            case AddExpression or SubtractExpression or MultiplyExpression: return FromChain(e, x);
            case NegateExpression n: return From(n.Operand, x) is { } o ? -o : null;
            case DivideExpression d:
                if (From(d.Right, x) is { Degree: 0 } den && From(d.Left, x) is { } num)
                {
                    return num.Scale(Rational.One / den[0]);
                }

                return null;
            case PowerExpression p:
                if (From(p.Exponent, x) is { Degree: <= 0 } ex && ex[0].IsInteger && ex[0] >= 0 && ex[0] <= 1000
                    && From(p.Base, x) is { } b)
                {
                    return b.Pow((int)ex[0].Numerator);
                }

                return null;
            default: return null;
        }
    }

    // The left spine of sums and products is combined in a loop, so long chains do not recurse once per operand.
    private static Polynomial<Rational>? FromChain(Expression e, string x)
    {
        var spine = new Stack<BinaryExpression>();
        while (e is AddExpression or SubtractExpression or MultiplyExpression)
        {
            spine.Push((BinaryExpression)e);
            e = ((BinaryExpression)e).Left;
        }

        var result = From(e, x);
        while (result is not null && spine.TryPop(out var node))
        {
            result = From(node.Right, x) is { } right
                ? node switch { AddExpression => result + right, SubtractExpression => result - right, _ => result * right }
                : null;
        }

        return result;
    }

    /// <summary>Number of distinct real roots in $(a, b]$ (Sturm's theorem; <paramref name="a"/> must not be a root).</summary>
    public static int CountRoots(IReadOnlyList<Polynomial<Rational>> sturm, Rational a, Rational b) =>
        SignVariations(sturm, a) - SignVariations(sturm, b);

    private static int SignVariations(IReadOnlyList<Polynomial<Rational>> sturm, Rational x)
    {
        int count = 0, last = 0;
        foreach (var p in sturm)
        {
            int s = p.SignAt(x);
            if (s == 0)
            {
                continue;
            }

            if (last != 0 && s != last)
            {
                count++;
            }

            last = s;
        }
        return count;
    }

    // Monic Euclid without step recording: the Q members below are building blocks of other derivations.
    internal static Polynomial<Rational> QuietGcd(Polynomial<Rational> a, Polynomial<Rational> b)
    {
        b = b.MakeMonic();
        while (!b.IsZero)
        {
            WorkBudget.Current?.Charge(SearchStage.Factorisation, (a.Degree + 1L) * WorkBudget.Words(b.LeadingCoefficient));
            (a, b) = (b, (a % b).MakeMonic());
        }

        return a.MakeMonic();
    }

    private sealed class RationalCache
    {
        public (BigInteger[] Coefficients, BigInteger Denominator)? Integer;
        public double[]? Double;
        public bool DoubleComputed;
        public List<Polynomial<Rational>>? Sturm;
    }

    private static RationalCache CacheOf(Polynomial<Rational> p)
    {
        if (p.DerivedCache is RationalCache c)
        {
            return c;
        }

        var fresh = new RationalCache();
        return Interlocked.CompareExchange(ref p.DerivedCache, fresh, null) as RationalCache ?? fresh;
    }

    private static List<BigInteger>? Divisors(BigInteger n)
    {
        if (n > 1_000_000_000_000L)
        {
            return null;
        }

        long m = (long)n;
        var result = new List<BigInteger>();
        for (long i = 1; i * i <= m; i++)
        {
            if (m % i != 0)
            {
                continue;
            }

            result.Add(i);
            if (i != m / i)
            {
                result.Add(m / i);
            }
        }
        return result;
    }

    extension(Polynomial<Rational> p)
    {
        /// <summary>Sign of the value at <paramref name="x"/>: -1, 0 or 1.</summary>
        /// <remarks>
        /// Computed without fractions: with $L$ the common denominator of the coefficients and $x = a/q$ ($q \gt 0$),
        /// $\operatorname{sign} P(x) = \operatorname{sign}\bigl(L q^n P(a/q)\bigr)$ and $L q^n P(a/q) = \sum_k (L c_k)\, a^k q^{n-k}$
        /// is evaluated by a homogeneous Horner scheme in integers (no GCDs, unlike rational Horner).
        /// A floating-point filter answers first when the double value is provably far enough from zero:
        /// with $S = \sum_k |c_k|\,|x|^k$, rounding $x$, the $c_k$ and every Horner step changes the result by at most
        /// about $(2n + 4)\,u\,S$ ($u = 2^{-53}$); a value larger than $16(n+2)\,u\,S$ therefore has the exact sign.
        /// </remarks>
        public int SignAt(Rational x)
        {
            var c = p.IntegerForm().Coefficients;
            if (c.Length == 0)
            {
                return 0;
            }

            int filtered = p.SignAtFiltered(x);
            if (filtered != 0)
            {
                return filtered;
            }

            var a = x.Numerator;
            var q = x.Denominator;
            var v = c[^1];
            if (q.IsOne)
            {
                for (int k = c.Length - 2; k >= 0; k--)
                {
                    v = v * a + c[k];
                }
            }
            else
            {
                var qPower = BigInteger.One;
                for (int k = c.Length - 2; k >= 0; k--)
                {
                    qPower *= q;
                    v = v * a + c[k] * qPower;
                }
            }
            return v.Sign;
        }

        private int SignAtFiltered(Rational x)
        {
            var c = p.DoubleForm();
            if (c is null)
            {
                return 0;
            }

            double xd = (double)x.Numerator / (double)x.Denominator;
            if (!double.IsFinite(xd))
            {
                return 0;
            }

            double ax = Math.Abs(xd), v = c[^1], s = Math.Abs(c[^1]);
            for (int k = c.Length - 2; k >= 0; k--)
            {
                v = v * xd + c[k];
                s = s * ax + Math.Abs(c[k]);
            }
            int n = c.Length - 1;
            double bound = 16.0 * (n + 2) * (1.0 / (1L << 53)) * s;
            // Outside the normal range the relative error model does not hold: let the exact path decide.
            if (!double.IsFinite(s) || s < 1e-250 || s > 1e250)
            {
                return 0;
            }

            return v > bound ? 1 : v < -bound ? -1 : 0;
        }

        private double[]? DoubleForm()
        {
            var cache = CacheOf(p);
            if (cache.DoubleComputed)
            {
                return cache.Double;
            }

            var c = p.IntegerForm().Coefficients;
            var d = new double[c.Length];
            bool ok = true;
            for (int k = 0; k < c.Length; k++)
            {
                d[k] = (double)c[k];
                if (!double.IsFinite(d[k]) || Math.Abs(d[k]) > 1e250)
                {
                    ok = false;
                }
            }
            cache.Double = ok ? d : null;
            cache.DoubleComputed = true;
            return cache.Double;
        }

        /// <summary>Integer coefficients $L c_k$ with $L$ the least common denominator of the $c_k$ (computed once).</summary>
        internal (BigInteger[] Coefficients, BigInteger Denominator) IntegerForm()
        {
            var cache = CacheOf(p);
            if (cache.Integer is { } cached)
            {
                return cached;
            }

            var cs = p.Coefficients;
            var lcm = BigInteger.One;
            foreach (var r in cs)
            {
                if (!r.Denominator.IsOne)
                {
                    lcm = lcm / BigInteger.GreatestCommonDivisor(lcm, r.Denominator) * r.Denominator;
                }
            }

            var result = new BigInteger[cs.Length];
            for (int k = 0; k < cs.Length; k++)
            {
                result[k] = cs[k].Numerator * (lcm / cs[k].Denominator);
            }

            cache.Integer = (result, lcm);
            return (result, lcm);
        }

        /// <summary>
        /// Squarefree factorisation (Yun's algorithm): $f = \mathrm{lc}(f) \prod_i a_i^{\,i}$ with monic, squarefree,
        /// pairwise coprime $a_i$. Returns the non-constant factors with their multiplicities; records no steps.
        /// </summary>
        public List<(Polynomial<Rational> Factor, int Multiplicity)> SquarefreeFactorization()
        {
            var result = new List<(Polynomial<Rational>, int)>();
            if (p.IsConstant)
            {
                return result;
            }

            var f = p.MakeMonic();
            var df = f.Derivative();
            var a0 = QuietGcd(f, df);
            var b = f / a0;
            var c = df / a0;
            var d = c - b.Derivative();
            for (int i = 1; !b.IsConstant; i++)
            {
                var a = QuietGcd(b, d);
                if (!a.IsConstant)
                {
                    result.Add((a, i));
                }

                b /= a;
                c = d / a;
                d = c - b.Derivative();
            }
            return result;
        }

        /// <summary>The squarefree part $f / \gcd(f, f')$ (monic; $1$ for constants).</summary>
        public Polynomial<Rational> SquarefreePart() => p.IsConstant ? p.One : (p.MakeMonic() / QuietGcd(p, p.Derivative())).MakeMonic();

        /// <summary>
        /// All rational roots (rational root theorem: every root $a/q$ in lowest terms of an integer polynomial has $a \mid c_0$
        /// and $q \mid c_n$). If a coefficient is too large to enumerate its divisors, the real roots are isolated instead and $c_n x$ is
        /// searched among the integers in each interval, so the list is always complete.
        /// </summary>
        public List<Rational> RationalRoots()
        {
            var roots = new List<Rational>();
            var r = p;
            if (r.IsConstant)
            {
                return roots;
            }

            int zeros = 0;
            while (r[zeros].IsZero)
            {
                zeros++;
            }

            if (zeros > 0) { roots.Add(Rational.Zero); r = Polynomial<Rational>.Create(r.Domain, r.Coefficients.AsSpan()[zeros..]); }
            if (r.IsConstant)
            {
                return roots;
            }

            var ints = r.IntegerForm().Coefficients;
            var ps = Divisors(BigInteger.Abs(ints[0]));
            var qs = Divisors(BigInteger.Abs(ints[^1]));
            if (ps is null || qs is null) { roots.AddRange(r.RationalRootsByIsolation()); return roots; }
            foreach (var num in ps)
            {
                foreach (var den in qs)
                {
                    foreach (var sign in new[] { 1, -1 })
                    {
                        var cand = new Rational(sign * num, den);
                        if (!roots.Contains(cand) && r.SignAt(cand) == 0)
                        {
                            roots.Add(cand);
                        }
                    }
                }
            }

            return roots;
        }

        // every rational root is k/q with the leading coefficient q of the integer form: bisection over the integers k
        private IEnumerable<Rational> RationalRootsByIsolation()
        {
            var s = p.SquarefreePart();
            var q = new Rational(BigInteger.Abs(s.IntegerForm().Coefficients[^1]));
            foreach (var (lo, hi) in s.IsolateRoots())
            {
                int left = s.SignAt(lo);
                var (low, high) = (Rational.Floor(lo * q).Numerator, Rational.Ceiling(hi * q).Numerator);
                while (high - low > 1)
                {
                    WorkBudget.Current?.Charge(SearchStage.RootIsolation, s.Degree + 1L);
                    var mid = (low + high) >> 1;
                    var x = new Rational(mid) / q;
                    int sign = x <= lo ? left : x >= hi ? -left : s.SignAt(x);
                    if (sign == 0) { yield return x; break; }
                    if (sign == left)
                    {
                        low = mid;
                    }
                    else
                    {
                        high = mid;
                    }
                }
            }
        }

        /// <summary>
        /// All rational roots with multiplicity, and the remaining factor without rational roots, so that the polynomial equals
        /// $\mathrm{rest} \cdot \prod (x - r_i)^{m_i}$.
        /// </summary>
        public (List<(Rational Root, int Multiplicity)> Roots, Polynomial<Rational> Remaining) RationalRootsWithMultiplicity()
        {
            var roots = new List<(Rational, int)>();
            var r = p;
            int m = 0;
            while (!r.IsZero && r[m].IsZero)
            {
                m++;
            }

            if (m > 0) { roots.Add((Rational.Zero, m)); r = Polynomial<Rational>.Create(r.Domain, r.Coefficients.AsSpan()[m..]); }
            while (r.Degree >= 1)
            {
                if (r.RationalRoots() is not { Count: > 0 } found)
                {
                    break;
                }

                var root = found[0];
                int mult = 0;
                var lin = Linear(root);
                while (r.Degree >= 1 && r.Evaluate(root).IsZero)
                {
                    r /= lin;
                    mult++;
                }
                roots.Add((root, mult));
            }
            return (roots, r);
        }

        /// <summary>Sturm sequence $p_0 = p$, $p_1 = p'$, $p_{k+1} = -\operatorname{rem}(p_{k-1}, p_k)$ (up to positive factors).</summary>
        /// <remarks>Computed once per polynomial instance; the returned list is shared and must not be modified.</remarks>
        public List<Polynomial<Rational>> SturmSequence()
        {
            var cache = CacheOf(p);
            if (cache.Sturm is { } s)
            {
                return s;
            }
            // p_{k+1} = -rem(p_{k-1}, p_k) / |lc|: dividing by a positive constant keeps every sign, and monic-up-to-sign
            // divisors make the next division free of coefficient divisions.
            var seq = new List<Polynomial<Rational>> { p, p.Derivative() };
            while (!seq[^1].IsZero)
            {
                WorkBudget.Current?.Charge(SearchStage.RootIsolation, (seq[^1].Degree + 1L) * WorkBudget.Words(seq[^1].LeadingCoefficient));
                var rem = seq[^2] % seq[^1];
                if (rem.IsZero)
                {
                    break;
                }

                var lc = rem.LeadingCoefficient;
                seq.Add(rem.Scale((lc.IsNegative ? Rational.One : Rational.NegativeOne) / lc));
            }
            return cache.Sturm = seq;
        }

        /// <summary>Cauchy bound: every real root satisfies $|x| &lt; 1 + \max_k |c_k / c_n|$.</summary>
        public Rational RootBound()
        {
            var c = p.Coefficients;
            var max = Rational.Zero;
            for (int k = 0; k < c.Length - 1; k++)
            {
                var q = Rational.Abs(c[k] / c[^1]);
                if (q > max)
                {
                    max = q;
                }
            }
            return Rational.Ceiling(max) + 1;
        }

        /// <summary>
        /// Isolates the distinct real roots of a squarefree polynomial by bisection with Sturm counts. Every interval
        /// $(lo, hi]$ contains exactly one root; endpoints are never roots and the intervals are disjoint and sorted.
        /// </summary>
        public List<(Rational Lo, Rational Hi)> IsolateRoots()
        {
            var result = new List<(Rational, Rational)>();
            if (p.IsConstant)
            {
                return result;
            }

            var sturm = p.SturmSequence();
            var bound = p.RootBound();
            p.Isolate(sturm, -bound, bound, result);
            return result;
        }

        private void Isolate(List<Polynomial<Rational>> sturm, Rational lo, Rational hi, List<(Rational, Rational)> result)
        {
            WorkBudget.Current?.Charge(SearchStage.RootIsolation, sturm.Count * (long)(sturm.Count + WorkBudget.Words(lo)));
            int n = CountRoots(sturm, lo, hi);
            if (n == 0)
            {
                return;
            }

            if (n == 1) { result.Add((lo, hi)); return; }
            var mid = p.SplitPoint(lo, hi);
            p.Isolate(sturm, lo, mid, result);
            p.Isolate(sturm, mid, hi, result);
        }

        /// <summary>A rational point strictly inside $(lo, hi)$ that is not a root (near the midpoint).</summary>
        public Rational SplitPoint(Rational lo, Rational hi)
        {
            var width = hi - lo;
            foreach (var t in new[] { new Rational(1, 2), new Rational(1, 3), new Rational(2, 3), new Rational(2, 5), new Rational(3, 5), new Rational(3, 7), new Rational(4, 7) })
            {
                var m = lo + width * t;
                if (p.SignAt(m) != 0)
                {
                    return m;
                }
            }
            for (int k = 8; ; k++)
            {
                var m = lo + width * new Rational(k, 2 * k + 1);
                if (p.SignAt(m) != 0)
                {
                    return m;
                }
            }
        }

        /// <summary>Shrinks an isolating interval $(lo, hi]$ of a squarefree polynomial by one bisection.</summary>
        public (Rational Lo, Rational Hi) Refine(IReadOnlyList<Polynomial<Rational>> sturm, Rational lo, Rational hi)
        {
            var mid = p.SplitPoint(lo, hi);
            return CountRoots(sturm, lo, mid) == 1 ? (lo, mid) : (mid, hi);
        }

        /// <summary>Antiderivative $\int p\,dx$ with constant term 0.</summary>
        public Polynomial<Rational> Integral()
        {
            var c = p.Coefficients;
            if (c.Length == 0)
            {
                return p;
            }

            var r = new Rational[c.Length + 1];
            r[0] = Rational.Zero;
            for (int k = 0; k < c.Length; k++)
            {
                r[k + 1] = c[k] / (k + 1);
            }

            return Polynomial<Rational>.Create(p.Domain, r);
        }

        /// <summary>Converts to an expression in the shared variable named <paramref name="variable"/> (default $x$).</summary>
        public Expression ToExpression(string variable = "x") => p.ToExpression(Expression.Variable(variable));

        /// <summary>Converts to an expression $c_n x^{n} + \dots + c_0$ in the variable <paramref name="x"/> (highest degree first).</summary>
        public Expression ToExpression(Expression x)
        {
            var c = p.Coefficients;
            Expression? sum = null;
            for (int k = c.Length - 1; k >= 0; k--)
            {
                if (c[k].IsZero)
                {
                    continue;
                }

                Expression power = k == 0 ? Expression.Constant(Rational.One) : k == 1 ? x : Expression.Pow(x, Expression.Constant(new Rational(k)));
                var abs = Rational.Abs(c[k]);
                Expression term = k == 0 ? Expression.Constant(abs) : abs.IsOne ? power : Expression.Constant(abs) * power;
                sum = sum is null ? (c[k].IsNegative ? -term : term) : c[k].IsNegative ? sum - term : sum + term;
            }
            return sum ?? Expression.Constant(Rational.Zero);
        }
    }

    extension(Factored<Polynomial<Rational>, Rational> factorization)
    {
        /// <summary>Multiplies the factorisation over $\mathbb{Q}$ out again: $c \prod_k f_k^{m_k}$ (a check of the result).</summary>
        public Polynomial<Rational> Expand() => factorization.Expand(Q);

        /// <summary>The factorisation as a product expression in <paramref name="x"/>.</summary>
        public Expression ToExpression(Expression x)
        {
            Expression? product = factorization.Unit.IsOne ? null : Expression.Constant(factorization.Unit);
            foreach (var f in factorization.Factors)
            {
                var e = f.Factor.ToExpression(x);
                if (f.Multiplicity > 1)
                {
                    e = Expression.Pow(e, Expression.Constant(new Rational(f.Multiplicity)));
                }

                product = product is null ? e : product * e;
            }
            return product ?? Expression.Constant(factorization.Unit);
        }
    }
}
