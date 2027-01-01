#nullable enable

using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Simplification;

/// <summary>
/// Sums $\sum r_i \ln q_i$ of logarithms of positive rationals, also divided by the logarithm of a rational base. The numbers
/// are split into a base of pairwise coprime integers $b_k &gt; 1$ by greatest common divisors. Such integers are
/// multiplicatively independent, so $\sum c_k \ln b_k = 0$ only if every $c_k = 0$: the test for zero is exact and needs no
/// prime factorisation.
/// </summary>
internal static class LogarithmSums
{
    /// <summary>Numbers with more bits than this are left as they are (the gcd work grows with their size).</summary>
    public const int MaximumBits = 4096;

    private const int MaximumLogarithms = 64;

    private sealed record Part(Rational Coefficient, BigInteger Numerator, BigInteger Denominator);

    /// <summary>
    /// Replaces the logarithm summands of one base by fewer ones: none if they cancel, else the summands over the coprime base
    /// if there are fewer of them than logarithms before. Other sums stay as written.
    /// </summary>
    public static void Reduce(List<(Rational Coef, Expression Mono)> terms, ref Rational constant)
    {
        int candidates = 0;
        bool quotients = false;
        foreach (var (coefficient, mono) in terms)
        {
            if (!coefficient.IsZero && IsCandidate(mono))
            {
                candidates++;
                quotients |= mono is DivideExpression;
            }
        }

        if (candidates < 2 && !quotients)
        {
            return;
        }

        // key: the primitive base g of the denominator ln g, or zero without a denominator
        var groups = new Dictionary<Rational, (List<int> Terms, List<Part> Parts)>();
        for (int i = 0; i < terms.Count; i++)
        {
            var (coefficient, mono) = terms[i];
            if (coefficient.IsZero || !IsCandidate(mono))
            {
                continue;
            }

            var parts = new List<Part>();
            var key = Rational.Zero;
            var numerator = mono;
            var scale = coefficient;
            if (mono is DivideExpression { Right: var right } quotient)
            {
                if (LogarithmOf(right) is not { } @base || @base.IsOne || Primitive(@base) is not var (root, exponent))
                {
                    continue;
                }

                key = root;
                scale /= exponent;
                numerator = quotient.Left;
            }

            if (!Linear(numerator, scale, parts))
            {
                continue;
            }

            if (!groups.TryGetValue(key, out var group))
            {
                groups[key] = group = ([], []);
            }

            group.Terms.Add(i);
            group.Parts.AddRange(parts);
        }

        var appended = new List<(Rational, Expression)>();
        foreach (var (g, (indices, parts)) in groups.OrderBy(k => k.Key))
        {
            if (parts.Count > MaximumLogarithms || (g.IsZero && parts.Count < 2))
            {
                continue;
            }

            var vector = Vector(parts, g, out var ofBase);
            if (!g.IsZero && Multiple(vector, ofBase) is { } rational)
            {
                foreach (int i in indices)
                {
                    terms[i] = (Rational.Zero, terms[i].Mono);
                }

                constant += rational;
                continue;
            }

            if (parts.Count < 2)
            {
                continue;
            }

            var nonZero = vector.Where(v => !v.Value.IsZero).ToList();
            if (nonZero.Count >= parts.Count)
            {
                continue;
            }

            foreach (int i in indices)
            {
                terms[i] = (Rational.Zero, terms[i].Mono);
            }

            foreach (var (b, c) in nonZero)
            {
                if (!g.IsZero && g.IsInteger && g.Numerator == b)
                {
                    constant += c;                       // ln g / ln g
                    continue;
                }

                Expression log = Expression.Log(Expression.Constant(new Rational(b)));
                if (!g.IsZero)
                {
                    log /= Expression.Log(Expression.Constant(g));
                }

                appended.Add((c, log));
            }
        }

        foreach (var (c, m) in appended)
        {
            int i = terms.FindIndex(t => t.Mono.Equals(m));
            if (i >= 0)
            {
                terms[i] = (terms[i].Coef + c, m);
            }
            else
            {
                terms.Add((c, m));
            }
        }
    }

    /// <summary>
    /// The rational value of a quotient $(\sum r_i \ln q_i)/\ln q$, $\ln 8/\ln 2 = 3$; <c>null</c> if the numerator is not such a
    /// sum or the quotient is not rational.
    /// </summary>
    public static Rational? Quotient(Expression numerator, Expression denominator)
    {
        if (LogarithmOf(denominator) is not { } @base || Primitive(@base) is not var (g, exponent))
        {
            return null;
        }

        var parts = new List<Part>();
        if (!Linear(numerator, Rational.One / exponent, parts) || parts.Count > MaximumLogarithms)
        {
            return null;
        }

        var vector = Vector(parts, g, out var ofBase);
        return Multiple(vector, ofBase);
    }

    // r with vector = r * of, else null; 'of' is not zero
    private static Rational? Multiple(SortedDictionary<BigInteger, Rational> vector, SortedDictionary<BigInteger, Rational> of)
    {
        var (key, value) = of.First(v => !v.Value.IsZero);
        var r = vector.GetValueOrDefault(key) / value;
        return vector.Keys.Union(of.Keys).All(b => vector.GetValueOrDefault(b) == r * of.GetValueOrDefault(b)) ? r : null;
    }

    /// <summary>
    /// $q = g^m$ with the largest $m$, so that $\ln q = m \ln g$; $g &gt; 1$. <c>null</c> for $q \le 0$, $q = 1$ and
    /// numbers above <see cref="MaximumBits"/>.
    /// </summary>
    public static (Rational Root, int Exponent)? Primitive(Rational q)
    {
        if (q <= Rational.Zero || q.IsOne || Bits(q.Numerator) > 256 || Bits(q.Denominator) > 256)
        {
            return null;
        }

        int sign = 1;
        if (q < Rational.One)
        {
            (q, sign) = (Rational.One / q, -1);
        }

        for (int m = (int)Math.Max(Bits(q.Numerator), 1); m > 1; m--)
        {
            if (Root(q.Numerator, m) is { } n && Root(q.Denominator, m) is { } d)
            {
                return (new Rational(n, d), sign * m);
            }
        }

        return (q, sign);
    }

    private static long Bits(BigInteger n) => (long)BigInteger.Abs(n).GetBitLength();

    private static BigInteger? Root(BigInteger n, int m)
    {
        BigInteger low = 1, high = BigInteger.One << (int)(Bits(n) / m + 1);
        while (low <= high)
        {
            var mid = (low + high) >> 1;
            int order = BigInteger.Pow(mid, m).CompareTo(n);
            if (order == 0)
            {
                return mid;
            }

            if (order < 0) { low = mid + 1; }
            else { high = mid - 1; }
        }

        return null;
    }

    private static bool IsCandidate(Expression mono) => mono is DivideExpression d
        ? LogarithmOf(d.Right) is not null
        : LogarithmOf(mono) is not null;

    private static Rational? LogarithmOf(Expression e)
        => e is FunctionExpression { FunctionName: KnownFunctions.Ln, Argument: ConstantExpression { Value: var q } } && q > Rational.Zero
            ? q : null;

    // scale * e as a list of r ln q
    private static bool Linear(Expression e, Rational scale, List<Part> into)
    {
        var pending = new Stack<(Expression Node, Rational Scale)>();
        pending.Push((e, scale));
        while (pending.TryPop(out var item))
        {
            var (node, c) = item;
            switch (node)
            {
                case AddExpression a: pending.Push((a.Right, c)); pending.Push((a.Left, c)); break;
                case SubtractExpression s: pending.Push((s.Right, -c)); pending.Push((s.Left, c)); break;
                case NegateExpression n: pending.Push((n.Operand, -c)); break;
                case MultiplyExpression { Left: ConstantExpression k } m: pending.Push((m.Right, c * k.Value)); break;
                default:
                    if (LogarithmOf(node) is not { } q || Bits(q.Numerator) > MaximumBits || Bits(q.Denominator) > MaximumBits)
                    {
                        return false;
                    }

                    into.Add(new(c, q.Numerator, q.Denominator));
                    break;
            }

            if (into.Count > MaximumLogarithms)
            {
                return false;
            }
        }

        return true;
    }

    // coefficients of the sum and of ln g over a pairwise coprime base of all numerators and denominators; g = 0: no base
    private static SortedDictionary<BigInteger, Rational> Vector(List<Part> parts, Rational g, out SortedDictionary<BigInteger, Rational> ofBase)
    {
        var basis = new List<BigInteger>();
        var pending = new Stack<BigInteger>(parts.SelectMany(p => new[] { p.Numerator, p.Denominator }));
        if (!g.IsZero)
        {
            pending.Push(g.Numerator);
            pending.Push(g.Denominator);
        }
        while (pending.TryPop(out var n))
        {
            if (n <= 1 || basis.Contains(n))
            {
                continue;
            }

            int i = 0;
            BigInteger common = 1;
            for (; i < basis.Count; i++)
            {
                common = BigInteger.GreatestCommonDivisor(n, basis[i]);
                if (common > 1)
                {
                    break;
                }
            }

            if (i == basis.Count)
            {
                basis.Add(n);
                continue;
            }

            var other = basis[i];
            basis.RemoveAt(i);
            pending.Push(common);
            pending.Push(n / common);
            pending.Push(other / common);
        }

        var vector = new SortedDictionary<BigInteger, Rational>();
        foreach (var part in parts)
        {
            Add(vector, part.Numerator, part.Coefficient);
            Add(vector, part.Denominator, -part.Coefficient);
        }

        ofBase = [];
        if (!g.IsZero)
        {
            Add(ofBase, g.Numerator, Rational.One);
            Add(ofBase, g.Denominator, Rational.NegativeOne);
        }

        return vector;

        void Add(SortedDictionary<BigInteger, Rational> into, BigInteger n, Rational c)
        {
            foreach (var b in basis)
            {
                while (n > 1 && (n % b).IsZero)
                {
                    into[b] = into.GetValueOrDefault(b) + c;
                    n /= b;
                }
            }
        }
    }
}
