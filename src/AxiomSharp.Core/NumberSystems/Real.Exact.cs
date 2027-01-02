#nullable enable

using System.Numerics;
using AxiomSharp.Core.Expressions;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.NumberSystems;

// Exact forms of Real (rational, surd sum), the field operations on them, and the enclosure plumbing shared by all forms.
public abstract partial class Real
{
    #region Enclosures

    /// <summary>A closed rational interval that contains the true value.</summary>
    internal readonly record struct Iv(Rational Lo, Rational Hi)
    {
        public Rational Width => Hi - Lo;
    }

    private sealed record EncCache(int Bits, Iv Iv);

    private volatile EncCache? _cache;

    /// <summary>Computes an enclosure of width about $2^{-bits}$ (never wider than a small multiple of it, unless a cut-off was hit).</summary>
    private protected abstract Iv Compute(int bits);

    /// <summary>The cached enclosure of at least the requested precision.</summary>
    internal Iv Enclose(int bits)
    {
        var c = _cache;
        if (c is not null && c.Bits >= bits)
        {
            return c.Iv;
        }

        var iv = Compute(bits);
        _cache = new EncCache(bits, iv);
        return iv;
    }

    private static Rational Down(Rational r, int bits)
    {
        if (r.Denominator.IsOne)
        {
            return r;
        }

        var q = BigInteger.DivRem(r.Numerator << bits, r.Denominator, out var rem);
        if (rem.Sign < 0)
        {
            q -= BigInteger.One;
        }

        return new Rational(q, BigInteger.One << bits);
    }

    private static Rational Up(Rational r, int bits) => -Down(-r, bits);

    private static Iv Round(Rational lo, Rational hi, int bits) => new(Down(lo, bits), Up(hi, bits));

    private static Rational Mn(Rational a, Rational b) => a <= b ? a : b;

    private static Rational Mx(Rational a, Rational b) => a >= b ? a : b;

    private static int Digits(int bits) => (int)Math.Ceiling(bits * 0.30103) + 4;

    private static Rational Eps(int digits) => new(BigInteger.One, BigInteger.Pow(10, digits));

    private static int MagBits(Iv iv)
    {
        var m = Rational.Abs(iv.Lo) > Rational.Abs(iv.Hi) ? Rational.Abs(iv.Lo) : Rational.Abs(iv.Hi);
        return (int)Math.Max(0, m.Numerator.GetBitLength() - m.Denominator.GetBitLength() + 1);
    }

    private static int InvMagBits(Rational min)
        => (int)Math.Max(0, min.Denominator.GetBitLength() - min.Numerator.GetBitLength() + 1);

    // Repeats f with growing guard bits until the enclosure is narrow enough (or the guard cap is reached).
    private static Iv Refine(int bits, int guard, Func<int, Iv> f)
    {
        var target = new Rational(BigInteger.One, BigInteger.One << bits);
        for (int g = guard; ; g *= 2)
        {
            var iv = f(bits + g);
            if (iv.Width <= target || g > 4 * bits + 128)
            {
                return iv;
            }
        }
    }

    #endregion

    #region Rational form

    private sealed class RationalReal(Rational q) : Real
    {
        public Rational Q { get; } = q;
        private protected override Iv Compute(int bits) => new(Q, Q);
    }

    #endregion

    #region Surd form

    private readonly record struct Term(BigInteger D, Rational C);

    /// <summary>$\sum q_i\sqrt{d_i}$, terms sorted by $d_i$, all $q_i \ne 0$, $d_i$ square-free, at least one $d_i \gt 1$.</summary>
    private sealed class SurdReal(Term[] terms) : Real
    {
        public Term[] Terms { get; } = terms;

        private protected override Iv Compute(int bits)
        {
            Rational lo = Rational.Zero, hi = Rational.Zero;
            int n = Terms.Length;
            foreach (var t in Terms)
            {
                if (t.D.IsOne) { lo += t.C; hi += t.C; continue; }
                int extra = (int)(BigInteger.Abs(t.C.Numerator).GetBitLength() / 3) + 2 + n;
                int d = Digits(bits) + extra;
                var s = RationalMath.Sqrt(new Rational(t.D), d);
                var e = Eps(d);
                Rational a = s - e, b = s + e;
                if (t.C.Numerator.Sign >= 0) { lo += t.C * a; hi += t.C * b; }
                else { lo += t.C * b; hi += t.C * a; }
            }
            return Round(lo, hi, bits + 2);
        }
    }

    private static Term[] TermsOf(Real r) => r switch
    {
        RationalReal q => q.Q.IsZero ? [] : [new Term(BigInteger.One, q.Q)],
        SurdReal s => s.Terms,
        _ => throw new InvalidOperationException(),
    };

    private static Real FromTerms(List<Term> terms)
    {
        terms.Sort((a, b) => a.D.CompareTo(b.D));
        var merged = new List<Term>(terms.Count);
        foreach (var t in terms)
        {
            if (merged.Count > 0 && merged[^1].D == t.D)
            {
                merged[^1] = merged[^1] with { C = merged[^1].C + t.C };
            }
            else
            {
                merged.Add(t);
            }
        }
        merged.RemoveAll(t => t.C.IsZero);
        if (merged.Count == 0)
        {
            return Zero;
        }

        if (merged.Count == 1 && merged[0].D.IsOne)
        {
            return Of(merged[0].C);
        }

        return new SurdReal(merged.ToArray());
    }

    private static Real AddExact(Real a, Real b)
    {
        var ta = TermsOf(a);
        var tb = TermsOf(b);
        var l = new List<Term>(ta.Length + tb.Length);
        l.AddRange(ta);
        l.AddRange(tb);
        return FromTerms(l);
    }

    private static Real MulExact(Real a, Real b)
    {
        if (a is RationalReal x && b is SurdReal sb)
        {
            return ScaleSurd(sb, x.Q);
        }

        if (b is RationalReal y && a is SurdReal sa)
        {
            return ScaleSurd(sa, y.Q);
        }

        var ta = TermsOf(a);
        var tb = TermsOf(b);
        var l = new List<Term>(ta.Length * tb.Length);
        foreach (var u in ta)
        {
            foreach (var v in tb)
            {
                var g = BigInteger.GreatestCommonDivisor(u.D, v.D);
                // sqrt(d1) sqrt(d2) = g sqrt((d1/g)(d2/g)); the two quotients are coprime and square-free
                l.Add(new Term(u.D / g * (v.D / g), u.C * v.C * new Rational(g)));
            }
        }

        return FromTerms(l);
    }

    private static Real ScaleSurd(SurdReal s, Rational q)
    {
        if (q.IsZero)
        {
            return Zero;
        }

        if (q.IsOne)
        {
            return s;
        }

        var t = new Term[s.Terms.Length];
        for (int i = 0; i < t.Length; i++)
        {
            t[i] = s.Terms[i] with { C = s.Terms[i].C * q };
        }

        return new SurdReal(t);
    }

    // ----- square-free factorisation with a soundness certificate -----

    private const int PrimeLimit = 100_000;
    private static readonly Lazy<int[]> s_primes = new(() =>
    {
        var sieve = new bool[PrimeLimit + 1];
        var list = new List<int>();
        for (int i = 2; i <= PrimeLimit; i++)
        {
            if (sieve[i])
            {
                continue;
            }

            list.Add(i);
            for (long j = (long)i * i; j <= PrimeLimit; j += i)
            {
                sieve[j] = true;
            }
        }
        return list.ToArray();
    });

    /// <summary>
    /// Writes $n = s^2 d$ with $d$ square-free. Returns false if this could not be certified (a cofactor above $10^{15}$
    /// without small prime factors might still hide a square); callers then keep the root as a lazy node.
    /// </summary>
    internal static bool TrySquareFree(BigInteger n, out BigInteger s, out BigInteger d)
    {
        s = BigInteger.One;
        d = BigInteger.One;
        var c = n;
        bool certified = false;
        foreach (int p in s_primes.Value)
        {
            if ((BigInteger)p * p * p > c) { certified = true; break; }
            if (!(c % p).IsZero)
            {
                continue;
            }

            int cnt = 0;
            do { c /= p; cnt++; } while ((c % p).IsZero);
            if (cnt >= 2)
            {
                s *= BigInteger.Pow(p, cnt / 2);
            }

            if ((cnt & 1) != 0)
            {
                d *= p;
            }
        }
        if (!certified)
        {
            if (c > BigInteger.Pow(10, 15))
            {
                return false;
            }
        }
        var r = RationalMath.IntegerSqrt(c);
        if (r * r == c)
        {
            s *= r;
        }
        else
        {
            d *= c;
        }

        return true;
    }

    private static List<BigInteger> PrimeFactorsOfSquareFree(BigInteger d)
    {
        var res = new List<BigInteger>();
        var c = d;
        foreach (int p in s_primes.Value)
        {
            if ((BigInteger)p * p > c)
            {
                break;
            }

            if ((c % p).IsZero) { res.Add(p); c /= p; }
        }
        if (c > 1)
        {
            res.Add(c);
        }

        return res;
    }

    /// <summary>Exact $\sqrt{q}$ for rational $q \gt 0$: rational, a single surd, or a lazy node if not certifiable.</summary>
    /// <summary>
    /// $\sqrt[n]{q} = \frac{s}{b}\sqrt[m]{d}$ for $q = a/b \gt 0$: $\sqrt[n]{a/b} = \sqrt[n]{a b^{n-1}}/b$, the $n$-th powers
    /// $a b^{n-1} = s^n d$ leave the root, and a radicand that is a perfect power $d = e^{j}$ with $j \mid n$ lowers the index.
    /// </summary>
    private static Real RootOfRational(Rational q, int n)
    {
        var radicand = q.Numerator * BigInteger.Pow(q.Denominator, n - 1);
        var (s, d) = PowerFree(radicand, n);
        int m = n;
        for (int j = 2; j <= m; j++)
        {
            while (m % j == 0 && !d.IsOne && RationalMath.IntegerRoot(d, j) is var e && BigInteger.Pow(e, j) == d) { d = e; m /= j; }
        }

        var c = new Rational(s, q.Denominator);
        if (d.IsOne)
        {
            return Of(c);
        }

        var root = m == 2 ? SqrtOfRational(new Rational(d)) : new RootNode(Of(new Rational(d)), m);
        return c.IsOne ? root : MakeMul(Of(c), root);
    }

    // n = s^k d with d free of k-th powers of small primes (a large remaining cofactor stays in d unless it is a perfect power)
    private static (BigInteger S, BigInteger D) PowerFree(BigInteger n, int k)
    {
        BigInteger s = BigInteger.One, d = BigInteger.One, c = n;
        foreach (int p in s_primes.Value)
        {
            if (BigInteger.Pow(p, 2) > c)
            {
                break;
            }

            if (!(c % p).IsZero)
            {
                continue;
            }

            int count = 0;
            do { c /= p; count++; } while ((c % p).IsZero);
            s *= BigInteger.Pow(p, count / k);
            d *= BigInteger.Pow(p, count % k);
        }
        var r = RationalMath.IntegerRoot(c, k);
        if (BigInteger.Pow(r, k) == c)
        {
            s *= r;
        }
        else
        {
            d *= c;
        }

        return (s, d);
    }

    /// <summary>
    /// $\sqrt[n]{x}$ for a sum $x$ of square roots as an element $w = \sum_S c_S\sqrt{d_S}$ of the same field $\mathbb{Q}(\sqrt{p_1}, \dots, \sqrt{p_k})$
    /// ($k \le 3$ for even $n$, $k \le 5$ for odd $n$; even roots over more primes go through the square root first; $d_S$ the products of the primes in $S$) when it exists with small denominators: the automorphisms $\sigma$ flip the
    /// signs of the $\sqrt{p_i}$, $\sigma(w)$ is a real $n$-th root of $\sigma(x)$ (for even $n$ up to its sign), and
    /// $c_S = 2^{-k}\sum_\sigma \chi_S(\sigma)\,\sigma(w)/\sqrt{d_S}$. The $c_S$ are recognised by continued fractions and accepted only when
    /// $w^n = x$ holds exactly ($\sqrt[3]{7+5\sqrt2} = 1+\sqrt2$, $\sqrt{10+2\sqrt6+2\sqrt{10}+2\sqrt{15}} = \sqrt2+\sqrt3+\sqrt5$).
    /// </summary>
    private static Real? DenestRoot(SurdReal x, int n)
    {
        var t = x.Terms;
        if (n > 12 || t.Length > 32)
        {
            return null;
        }

        var primes = new List<BigInteger>();
        foreach (var term in t)
        {
            foreach (var p in PrimeFactorsOfSquareFree(term.D))
            {
                if (!primes.Contains(p))
                {
                    primes.Add(p);
                }
            }
        }

        int k = primes.Count, size = 1 << k;
        if (k == 0 || k > (n % 2 == 0 ? 3 : 5))
        {
            return null;
        }
        // the value of σ(x) for the sign pattern σ (bit i set: √p_i ↦ -√p_i)
        int Character(BigInteger d, int sigma)
        {
            int sign = 1;
            for (int i = 0; i < k; i++)
            {
                if ((sigma >> i & 1) == 1 && (d % primes[i]).IsZero)
                {
                    sign = -sign;
                }
            }

            return sign;
        }
        var roots = new double[size];
        for (int sigma = 0; sigma < size; sigma++)
        {
            double value = 0;
            foreach (var term in t)
            {
                value += Character(term.D, sigma) * term.C.ToDouble() * Math.Sqrt((double)term.D);
            }

            if (value < 0 && n % 2 == 0)
            {
                return null;
            }

            roots[sigma] = Math.Sign(value) * Math.Pow(Math.Abs(value), 1.0 / n);
        }
        var basis = Enumerable.Range(0, size).Select(s => Enumerable.Range(0, k).Where(i => (s >> i & 1) == 1).Aggregate(BigInteger.One, (a, i) => a * primes[i])).ToArray();
        int patterns = n % 2 == 0 ? 1 << (size - 1) : 1;                  // signs of σ(w) for σ ≠ id; w itself is positive
        for (int pattern = 0; pattern < patterns; pattern++)
        {
            var candidate = Zero;
            bool found = true;
            for (int s = 0; s < size && found; s++)
            {
                double sum = 0;
                for (int sigma = 0; sigma < size; sigma++)
                {
                    sum += Character(basis[s], sigma) * (sigma > 0 && (pattern >> (sigma - 1) & 1) == 1 ? -roots[sigma] : roots[sigma]);
                }

                var c = Near(sum / size / Math.Sqrt((double)basis[s]));
                if (c is null) { found = false; break; }
                if (!c.Value.IsZero)
                {
                    candidate = AddExact(candidate, basis[s].IsOne ? Of(c.Value) : MulExact(Of(c.Value), SqrtOfRational(new Rational(basis[s]))));
                }
            }
            if (found && candidate.Sign > 0 && candidate is SurdReal or RationalReal && (Pow(candidate, n) - x) is RationalReal { Q.IsZero: true })
            {
                return candidate;
            }
        }
        return null;

        // a rational with a small denominator within the accuracy of double
        static Rational? Near(double value)
        {
            if (double.IsNaN(value) || Math.Abs(value) > 1e9)
            {
                return null;
            }

            double y = value;
            BigInteger h0 = 0, h1 = 1, k0 = 1, k1 = 0;
            for (int i = 0; i < 30; i++)
            {
                var f = Math.Floor(y);
                var c = (BigInteger)f;
                (h0, h1) = (h1, c * h1 + h0);
                (k0, k1) = (k1, c * k1 + k0);
                if (k1 > 100_000)
                {
                    return null;
                }

                if (Math.Abs(value - (double)h1 / (double)k1) <= 1e-9 * Math.Max(1, Math.Abs(value)))
                {
                    return new Rational(h1, k1);
                }

                if (y - f < 1e-12)
                {
                    return null;
                }

                y = 1 / (y - f);
            }
            return null;
        }
    }

    /// <summary>
    /// $\sqrt x$ for a sum $x$ of square roots with any number of primes, one prime at a time: with the largest prime $p$ write
    /// $x = \alpha + \beta\sqrt p$ ($\alpha, \beta$ free of $\sqrt p$); if $\delta = \sqrt{\alpha^2 - p\beta^2}$ and the roots of $\frac{\alpha \pm \delta}{2}$
    /// denest again, $\sqrt x = \sqrt{\frac{\alpha + \delta}{2}} + \operatorname{sgn}\beta\sqrt{\frac{\alpha - \delta}{2}}$, accepted only when its square is $x$
    /// ($\sqrt{17 + 2\sqrt6 + 2\sqrt{10} + 2\sqrt{14} + 2\sqrt{15} + 2\sqrt{21} + 2\sqrt{35}} = \sqrt2 + \sqrt3 + \sqrt5 + \sqrt7$).
    /// </summary>
    private static Real? DenestSquareRoot(Real x, int depth)
    {
        if (x is RationalReal q)
        {
            return q.Q < Rational.Zero ? null : q.Q.IsZero ? Zero : SqrtOfRational(q.Q);
        }

        if (x is not SurdReal s || depth > 12 || s.Terms.Length > 64 || x.Sign <= 0)
        {
            return null;
        }

        var p = s.Terms.SelectMany(t => PrimeFactorsOfSquareFree(t.D)).Max();
        List<Term> a = [], b = [];
        foreach (var t in s.Terms)
        {
            if ((t.D % p).IsZero)
            {
                b.Add(t with { D = t.D / p });
            }
            else
            {
                a.Add(t);
            }
        }

        Real alpha = FromTerms(a), beta = FromTerms(b);
        var square = AddExact(MulExact(alpha, alpha), MulExact(MulExact(beta, beta), Of(new Rational(-p))));
        if (square is not (RationalReal or SurdReal) || square.Sign < 0 || DenestSquareRoot(square, depth + 1) is not { } delta || delta is not (RationalReal or SurdReal))
        {
            return null;
        }

        var half = Of(new Rational(1, 2));
        var (u, v) = (MulExact(AddExact(alpha, delta), half), MulExact(AddExact(alpha, Negate(delta)), half));
        if (u.Sign < 0 || v.Sign < 0 || DenestSquareRoot(u, depth + 1) is not { } r1 || DenestSquareRoot(v, depth + 1) is not { } r2
            || r1 is not (RationalReal or SurdReal) || r2 is not (RationalReal or SurdReal))
        {
            return null;
        }

        var candidate = AddExact(r1, beta.Sign < 0 ? Negate(r2) : r2);
        return candidate.Sign > 0 && candidate is SurdReal or RationalReal && AddExact(MulExact(candidate, candidate), Negate(x)) is RationalReal { Q.IsZero: true } ? candidate : null;
    }

    private static Real SqrtOfRational(Rational q)
    {
        var n = q.Numerator * q.Denominator;
        if (!TrySquareFree(n, out var s, out var d))
        {
            return new SqrtNode(Of(q));
        }

        var c = new Rational(s, q.Denominator);
        if (d.IsOne)
        {
            return Of(c);
        }

        return new SurdReal([new Term(d, c)]);
    }

    /// <summary>Exact $1/x$ of a surd sum by multiplying with all Galois conjugates; null if the field is too large.</summary>
    private static Real? InvertSurd(SurdReal x)
    {
        var t = x.Terms;
        if (t.Length > 60)
        {
            return null;
        }

        var primes = new List<BigInteger>();
        var masks = new int[t.Length];
        for (int i = 0; i < t.Length; i++)
        {
            if (t[i].D.IsOne)
            {
                continue;
            }

            foreach (var p in PrimeFactorsOfSquareFree(t[i].D))
            {
                int idx = primes.IndexOf(p);
                if (idx < 0) { primes.Add(p); idx = primes.Count - 1; }
                masks[i] |= 1 << idx;
            }
        }
        if (primes.Count > 4)
        {
            return null;
        }

        var patterns = new HashSet<ulong>();
        for (int s = 1; s < 1 << primes.Count; s++)
        {
            ulong pat = 0;
            for (int i = 0; i < t.Length; i++)
            {
                if ((BitOperations.PopCount((uint)(s & masks[i])) & 1) != 0)
                {
                    pat |= 1UL << i;
                }
            }

            if (pat != 0)
            {
                patterns.Add(pat);
            }
        }
        Real prod = One;
        foreach (var pat in patterns)
        {
            var conj = new List<Term>(t.Length);
            for (int i = 0; i < t.Length; i++)
            {
                conj.Add((pat >> i & 1) != 0 ? t[i] with { C = -t[i].C } : t[i]);
            }

            prod = MulExact(prod, FromTerms(conj));
        }
        var norm = MulExact(x, prod);
        if (norm is not RationalReal { Q.IsZero: false } nq)
        {
            return null; // not a full orbit: give up soundly
        }

        return MulExact(prod, Of(nq.Q.Reciprocal()));
    }

    #endregion

    #region Field operations

    private static Real Negate(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        return x switch
        {
            RationalReal r => Of(-r.Q),
            SurdReal s => ScaleSurd(s, Rational.NegativeOne),
            NegNode n => n.A,
            MulNode { A: RationalReal q } m => MakeMul(Of(-q.Q), m.B),
            _ => new NegNode(x),
        };
    }

    private static Real Add(Real a, Real b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a is RationalReal { Q.IsZero: true })
        {
            return b;
        }

        if (b is RationalReal { Q.IsZero: true })
        {
            return a;
        }

        if (a is RationalReal x && b is RationalReal y)
        {
            return Of(x.Q + y.Q);
        }

        if (a is not LazyReal && b is not LazyReal)
        {
            return AddExact(a, b);
        }

        if (b is NegNode nb && ReferenceEquals(nb.A, a))
        {
            return Zero;
        }

        if (a is NegNode na && ReferenceEquals(na.A, b))
        {
            return Zero;
        }
        // c*y + d*y = (c+d)*y
        if (a is MulNode { A: RationalReal ca } ma && b is MulNode { A: RationalReal cb } mb && ReferenceEquals(ma.B, mb.B))
        {
            return MakeMul(Of(ca.Q + cb.Q), ma.B);
        }

        if (a is MulNode { A: RationalReal c1 } m1 && ReferenceEquals(m1.B, b))
        {
            return MakeMul(Of(c1.Q + Rational.One), b);
        }

        if (b is MulNode { A: RationalReal c2 } m2 && ReferenceEquals(m2.B, a))
        {
            return MakeMul(Of(c2.Q + Rational.One), a);
        }

        if (ReferenceEquals(a, b))
        {
            return MakeMul(Of(new Rational(2)), a);
        }

        return new AddNode(a, b);
    }

    private static Real Multiply(Real a, Real b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a is RationalReal x && b is RationalReal y)
        {
            return Of(x.Q * y.Q);
        }

        if (a is not LazyReal && b is not LazyReal)
        {
            return MulExact(a, b);
        }

        return MakeMul(a, b);
    }

    // at least one operand is lazy
    private static Real MakeMul(Real a, Real b)
    {
        if (a is RationalReal { Q.IsZero: true } || b is RationalReal { Q.IsZero: true })
        {
            return Zero;
        }

        if (a is RationalReal { Q.IsOne: true })
        {
            return b;
        }

        if (b is RationalReal { Q.IsOne: true })
        {
            return a;
        }

        if (b is RationalReal)
        {
            (a, b) = (b, a);
        }

        if (a is RationalReal q)
        {
            if (b is MulNode { A: RationalReal q2 } m)
            {
                return MakeMul(Of(q.Q * q2.Q), m.B);
            }

            if (b is RationalReal q3)
            {
                return Of(q.Q * q3.Q);
            }

            return new MulNode(a, b);
        }
        if (b is InvNode ib && ReferenceEquals(ib.A, a))
        {
            return One;
        }

        if (a is InvNode ia && ReferenceEquals(ia.A, b))
        {
            return One;
        }

        if (a is SqrtNode sa && b is SqrtNode sb && ReferenceEquals(sa.A, sb.A))
        {
            return sa.A;
        }

        if (a is SqrtNode { A: RationalReal } ra && b is SqrtNode { A: RationalReal } rb)
        {
            return Sqrt(Multiply(ra.A, rb.A));
        }

        if (a is RootNode { A: RationalReal } ka && b is RootNode { A: RationalReal } kb && ka.K == kb.K)
        {
            return Root(Multiply(ka.A, kb.A), ka.K);
        }

        if (a is ExpNode ea && b is ExpNode eb)
        {
            return Exp(Add(ea.A, eb.A));
        }

        if (a is MulNode { A: RationalReal qa } ma)
        {
            return MakeMul(Of(qa.Q), Multiply(ma.B, b));
        }

        if (b is MulNode { A: RationalReal qb } mb)
        {
            return MakeMul(Of(qb.Q), Multiply(a, mb.B));
        }

        return new MulNode(a, b);
    }

    private static Real Invert(Real x)
    {
        ArgumentNullException.ThrowIfNull(x);
        switch (x)
        {
            case RationalReal r:
                if (r.Q.IsZero)
                {
                    throw new DivideByZeroException("Division by zero.");
                }

                return Of(r.Q.Reciprocal());
            case SurdReal s:
                return InvertSurd(s) ?? new InvNode(x);
            case InvNode i:
                return i.A;
            case MulNode { A: RationalReal q } m:
                return MakeMul(Of(q.Q.Reciprocal()), Invert(m.B));
            default:
                return new InvNode(x);
        }
    }

    #endregion
}
