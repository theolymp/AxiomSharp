#nullable enable

using System.Collections.Concurrent;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Exact element of the field generated over $\mathbb{Q}$ by roots of unity and square roots of rationals: a finite sum
/// $z = \sum_m \sqrt m\, P_m(\zeta_N)$ with $\zeta_N = e^{2\pi i/N}$, polynomials $P_m$ with rational coefficients and distinct
/// squarefree integers $m \ge 1$.
/// </summary>
/// <remarks>
/// <para><b>Normal form.</b> The level $N$ is always a multiple of $4$ (so $i = \zeta_N^{N/4}$ is available). $P_m(\zeta_N)$ is reduced
/// modulo the cyclotomic polynomial $\Phi_N$ of degree $\varphi(N)$, so it is a unique combination of $1, \zeta_N, \dots,
/// \zeta_N^{\varphi(N)-1}$. A square root that already lies in $\mathbb{Q}(\zeta_N)$ is not kept as a surd: for an odd prime
/// $p \mid N$ the quadratic Gauss sum gives</para>
/// $$ g_p = \sum_{a=1}^{p-1}\left(\frac ap\right)\zeta_p^a, \qquad g_p = \sqrt p \ (p \equiv 1 \bmod 4), \qquad g_p = i\sqrt p \ (p \equiv 3 \bmod 4), $$
/// <para>and $\sqrt2 = \zeta_8 + \zeta_8^{-1}$ when $8 \mid N$. The remaining surds $\sqrt m$ only contain primes $p$ with $p \nmid N$ (or
/// $p = 2$, $8 \nmid N$); by Kummer theory they are linearly independent over $\mathbb{Q}(\zeta_N)$, so the representation is unique
/// and equality is a comparison of coefficients. Two numbers of levels $N_1, N_2$ are first embedded into level
/// $\operatorname{lcm}(N_1, N_2)$ by $\zeta_{N_1} = \zeta_N^{N/N_1}$.</para>
/// <para><b>Arithmetic.</b> $\sqrt{m_1}\sqrt{m_2} = g\sqrt{m_1m_2/g^2}$ with $g = \gcd(m_1, m_2)$. The reciprocal removes one surd prime
/// $p$ at a time with the automorphism $\sigma_p: \sqrt p \mapsto -\sqrt p$ ($z\,\sigma_p(z)$ no longer contains $\sqrt p$) and finally
/// inverts an element of $\mathbb{Q}(\zeta_N)$ by the extended Euclidean algorithm modulo $\Phi_N$. Complex conjugation maps
/// $\zeta_N \mapsto \zeta_N^{-1}$ and fixes the (positive real) surds.</para>
/// <para>The cost grows with $\varphi(N)$ times the number of surds; levels up to a few hundred are cheap.</para>
/// </remarks>
public readonly struct CyclotomicNumber : IEquatable<CyclotomicNumber>, IMathFormattable,
    global::AxiomSharp.Core.Algebra.IFieldElement<CyclotomicNumber>
{
    private readonly int _n;                 // level N (multiple of 4); 0 for default(=zero, level 4)
    private readonly BigInteger[]? _surds;   // sorted squarefree m
    private readonly Rational[][]? _coeffs;  // P_m in the power basis of Q(zeta_N), length phi(N), not all zero

    private CyclotomicNumber(int n, BigInteger[] surds, Rational[][] coeffs)
    {
        _n = n;
        _surds = surds;
        _coeffs = coeffs;
    }

    /// <summary>The level $N$ (a multiple of $4$): the number lies in $\mathbb{Q}(\zeta_N)(\sqrt{m_1}, \dots)$.</summary>
    public int Level => _n == 0 ? 4 : _n;

    private int TermCount => _surds?.Length ?? 0;

    #region Construction

    /// <summary>$0$.</summary>
    public static CyclotomicNumber Zero => new(4, [], []);

    /// <summary>$1$.</summary>
    public static CyclotomicNumber One => Of(Rational.One);

    /// <summary>$0$, the additive identity (BCL generic math).</summary>
    public static CyclotomicNumber AdditiveIdentity => Zero;

    /// <summary>$1$, the multiplicative identity (BCL generic math).</summary>
    public static CyclotomicNumber MultiplicativeIdentity => One;

    /// <summary>The imaginary unit $i = \zeta_4$.</summary>
    public static CyclotomicNumber I => RootOfUnity(1, 4);

    /// <summary>The rational number <paramref name="r"/>.</summary>
    public static CyclotomicNumber Of(Rational r)
    {
        if (r.IsZero)
        {
            return Zero;
        }

        var c = Level4Zeros();
        c[0] = r;
        return new(4, [BigInteger.One], [c]);
    }

    /// <summary>The Gaussian rational $re + i\,im$.</summary>
    public static CyclotomicNumber Gaussian(Rational re, Rational im)
    {
        if (re.IsZero && im.IsZero)
        {
            return Zero;
        }

        return new(4, [BigInteger.One], [[re, im]]);
    }

    /// <summary>The rational complex number <paramref name="z"/>.</summary>
    public static CyclotomicNumber Of(ComplexOf<Rational> z) => Gaussian(z.Re, z.Im);

    /// <summary>
    /// The number $a + b\sqrt d + i(c + e\sqrt d)$ of a field $\mathbb{Q}(\sqrt d, i)$ (with $\sqrt{p/q} = \sqrt{pq}/q$).
    /// </summary>
    public static CyclotomicNumber Of(AlgebraicNumber z)
    {
        var re = Of(z.A) + (z.B.IsZero ? Zero : z.B * Sqrt(z.D));
        var im = Of(z.C) + (z.E.IsZero ? Zero : z.E * Sqrt(z.D));
        return im.IsZero ? re : re + I * im;
    }

    /// <summary>The root of unity $\zeta_n^k = e^{2\pi i k/n}$.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="n"/> is not positive.</exception>
    public static CyclotomicNumber RootOfUnity(int k, int n)
    {
        if (n <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "The order must be positive.");
        }

        int level = Lcm(n, 4);
        int j = (int)(((long)k * (level / n)) % level);
        if (j < 0)
        {
            j += level;
        }

        return new(level, [BigInteger.One], [Cyclo.Get(level).Power(j)]);
    }

    /// <summary>
    /// The weighted sum $\sum_{k=0}^{n-1} w_k\,\zeta_n^k$ of all $n$-th roots of unity, $n$ = <c>weights.Length</c>
    /// (a discrete Fourier coefficient or a Gauss sum). Reduces the powers directly modulo $\Phi_N$, so the cost is
    /// $O(n\,\varphi(N))$ instead of $n$ separate additions.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="weights"/> is empty.</exception>
    public static CyclotomicNumber SumOfRootsOfUnity(ReadOnlySpan<Rational> weights)
    {
        int n = weights.Length;
        if (n == 0)
        {
            throw new ArgumentException("At least one weight is required.", nameof(weights));
        }

        int level = Lcm(n, 4), step = level / n;
        var field = Cyclo.Get(level);
        var acc = field.Zeros();
        bool any = false;
        for (int k = 0; k < n; k++)
        {
            if (!weights[k].IsZero) { field.AddPower(acc, k * step, weights[k]); any = true; }
        }

        if (!any || Array.TrueForAll(acc, c => c.IsZero))
        {
            return Zero;
        }

        return new(level, [BigInteger.One], [acc]);
    }

    /// <summary>$e^{i\pi r}$ for a rational $r = p/q$, i.e. $\zeta_{2q}^{p}$.</summary>
    public static CyclotomicNumber ExpIPi(Rational r)
    {
        if (r.Denominator > 1_000_000 || BigInteger.Abs(r.Numerator) > int.MaxValue)
        {
            throw new NotSupportedException("The angle needs a denominator of at most 10^6.");
        }

        var q = (int)r.Denominator;
        var p = (int)(r.Numerator % (2 * q));
        return RootOfUnity(p, 2 * q);
    }

    /// <summary>$\cos(\pi r)$ for a rational $r$ (exact, $\tfrac12(\zeta + \zeta^{-1})$).</summary>
    public static CyclotomicNumber CosPi(Rational r)
    {
        var e = ExpIPi(r);
        return new Rational(1, 2) * (e + e.Conjugate());
    }

    /// <summary>$\sin(\pi r)$ for a rational $r$ (exact, $\tfrac1{2i}(\zeta - \zeta^{-1})$).</summary>
    public static CyclotomicNumber SinPi(Rational r)
    {
        var e = ExpIPi(r);
        return new Rational(1, 2) * ((e - e.Conjugate()) * -I);
    }

    /// <summary>
    /// The principal square root of a rational $q$: with $|q| = p/s$ and $ps = k^2 m$ ($m$ squarefree) $\sqrt{|q|} = \tfrac ks\sqrt m$;
    /// a negative $q$ gives $i\sqrt{|q|}$.
    /// </summary>
    public static CyclotomicNumber Sqrt(Rational q)
    {
        if (q.IsZero)
        {
            return Zero;
        }

        var a = Rational.Abs(q);
        var (k, m) = SquarefreeSplit(a.Numerator * a.Denominator);
        var coeff = new Rational(k, a.Denominator);
        CyclotomicNumber root;
        if (m.IsOne)
        {
            root = Of(coeff);
        }
        else
        {
            var c = Level4Zeros();
            c[0] = coeff;
            root = new(4, [m], [c]);
        }
        return q.IsNegative ? I * root : root;
    }

    /// <summary>$1/\sqrt q$ for a positive rational $q$.</summary>
    public static CyclotomicNumber InverseSqrt(Rational q)
    {
        if (!q.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(q), "The radicand must be positive.");
        }

        var r = Sqrt(q);
        // 1/(c sqrt m) = sqrt m / (c m)
        return (Rational.One / q) * r;
    }

    /// <summary>A rational converts implicitly.</summary>
    public static implicit operator CyclotomicNumber(Rational r) => Of(r);

    /// <summary>An integer converts implicitly.</summary>
    public static implicit operator CyclotomicNumber(int r) => Of(new Rational(r));

    /// <summary>An element of a field $\mathbb{Q}(\sqrt d, i)$ converts implicitly.</summary>
    public static implicit operator CyclotomicNumber(AlgebraicNumber z) => Of(z);

    private static Rational[] Level4Zeros() => [Rational.Zero, Rational.Zero];

    #endregion

    #region Properties

    /// <summary>True for $0$.</summary>
    public bool IsZero => TermCount == 0;

    /// <summary>True if the number is rational.</summary>
    public bool IsRational => TermCount == 0 || (TermCount == 1 && _surds![0].IsOne && _coeffs![0].Skip(1).All(c => c.IsZero));

    /// <summary>The rational value.</summary>
    /// <exception cref="InvalidOperationException">The number is not rational.</exception>
    public Rational ToRational()
    {
        if (!IsRational)
        {
            throw new InvalidOperationException("The value is not rational.");
        }

        return TermCount == 0 ? Rational.Zero : _coeffs![0][0];
    }

    /// <summary>True if the number is real ($z = \bar z$).</summary>
    public bool IsReal => this == Conjugate();

    /// <summary>Real part $\tfrac12(z + \bar z)$.</summary>
    public CyclotomicNumber Re => new Rational(1, 2) * (this + Conjugate());

    /// <summary>Imaginary part $\tfrac1{2i}(z - \bar z)$.</summary>
    public CyclotomicNumber Im => new Rational(1, 2) * ((this - Conjugate()) * -I);

    /// <summary>$|z|^2 = z\bar z$ (real).</summary>
    public CyclotomicNumber AbsSquared => this * Conjugate();

    #endregion

    #region Arithmetic

    /// <summary>Sum.</summary>
    public static CyclotomicNumber operator +(CyclotomicNumber x, CyclotomicNumber y)
    {
        if (x.IsZero)
        {
            return y;
        }

        if (y.IsZero)
        {
            return x;
        }

        int n = Common(ref x, ref y);
        return Merge(n, x, y, 1);
    }

    /// <summary>Difference.</summary>
    public static CyclotomicNumber operator -(CyclotomicNumber x, CyclotomicNumber y)
    {
        if (y.IsZero)
        {
            return x;
        }

        int n = Common(ref x, ref y);
        return Merge(n, x, y, -1);
    }

    /// <summary>Negation.</summary>
    public static CyclotomicNumber operator -(CyclotomicNumber x) => Rational.NegativeOne * x;

    /// <summary>Product with a rational.</summary>
    public static CyclotomicNumber operator *(Rational r, CyclotomicNumber x)
    {
        if (r.IsZero || x.IsZero)
        {
            return Zero;
        }

        if (r.IsOne)
        {
            return x;
        }

        return new(x._n, x._surds!, [.. x._coeffs!.Select(c => c.Select(v => r * v).ToArray())]);
    }

    /// <summary>Product: $\sqrt{m_1}\sqrt{m_2} = g\sqrt{m_1 m_2/g^2}$, polynomial parts multiplied modulo $\Phi_N$.</summary>
    public static CyclotomicNumber operator *(CyclotomicNumber x, CyclotomicNumber y)
    {
        if (x.IsZero || y.IsZero)
        {
            return Zero;
        }

        if (x.IsRational)
        {
            return x.ToRational() * y;
        }

        if (y.IsRational)
        {
            return y.ToRational() * x;
        }

        int n = Common(ref x, ref y);
        var field = Cyclo.Get(n);
        var acc = new SortedDictionary<BigInteger, Rational[]>();
        for (int a = 0; a < x.TermCount; a++)
        {
            for (int b = 0; b < y.TermCount; b++)
            {
                var m1 = x._surds![a];
                var m2 = y._surds![b];
                var g = BigInteger.GreatestCommonDivisor(m1, m2);
                var m = m1 / g * (m2 / g);
                var prod = field.Field.Multiply(x._coeffs![a], y._coeffs![b]);
                AddInto(acc, m, prod, new Rational(g), field.Phi);
            }
        }

        return FromMap(n, acc);
    }

    /// <summary>Quotient.</summary>
    /// <exception cref="DivideByZeroException">The divisor is zero.</exception>
    public static CyclotomicNumber operator /(CyclotomicNumber x, CyclotomicNumber y) => x * y.Reciprocal();

    /// <summary>$1/z$: multiply by $\sigma_p(z)$ for every surd prime $p$, then invert in $\mathbb{Q}(\zeta_N)$ modulo $\Phi_N$.</summary>
    /// <exception cref="DivideByZeroException">The number is zero.</exception>
    public CyclotomicNumber Reciprocal()
    {
        if (IsZero)
        {
            throw new DivideByZeroException("Division by the cyclotomic number 0.");
        }

        if (IsRational)
        {
            return Of(Rational.One / ToRational());
        }

        var w = this;
        var numerator = One;
        foreach (var p in w.SurdPrimes())
        {
            var c = w.FlipSurdPrime(p);
            numerator *= c;
            w *= c;
        }
        // w lies in Q(zeta_N) now (only m = 1)
        if (w.TermCount != 1 || !w._surds![0].IsOne)
        {
            throw new InvalidOperationException("Surd elimination failed.");
        }

        var field = Cyclo.Get(w._n);
        var inv = new CyclotomicNumber(w._n, [BigInteger.One], [field.Field.Inverse(w._coeffs![0])]);
        return numerator * inv;
    }

    /// <summary>Integer power by repeated squaring (negative exponents through the reciprocal).</summary>
    public CyclotomicNumber Pow(int k)
    {
        if (k < 0)
        {
            return Reciprocal().Pow(-k);
        }

        var result = One;
        var b = this;
        while (k > 0)
        {
            if ((k & 1) == 1)
            {
                result *= b;
            }

            k >>= 1;
            if (k > 0)
            {
                b *= b;
            }
        }
        return result;
    }

    /// <summary>Complex conjugate: $\zeta_N \mapsto \zeta_N^{-1}$, surds fixed.</summary>
    public CyclotomicNumber Conjugate()
    {
        if (IsZero)
        {
            return this;
        }

        var c = Cyclo.Get(_n);
        var coeffs = new Rational[TermCount][];
        for (int t = 0; t < TermCount; t++)
        {
            var r = c.Zeros();
            var src = _coeffs![t];
            for (int j = 0; j < src.Length; j++)
            {
                if (!src[j].IsZero)
                {
                    c.AddPower(r, (_n - j) % _n, src[j]);
                }
            }

            coeffs[t] = r;
        }
        return new(_n, _surds!, coeffs);
    }

    private IEnumerable<BigInteger> SurdPrimes()
    {
        var primes = new SortedSet<BigInteger>();
        for (int t = 0; t < TermCount; t++)
        {
            foreach (var p in PrimeFactors(_surds![t]))
            {
                primes.Add(p);
            }
        }

        return primes;
    }

    /// <summary>The automorphism $\sqrt p \mapsto -\sqrt p$ (fixes $\zeta_N$ and the other surd primes).</summary>
    private CyclotomicNumber FlipSurdPrime(BigInteger p)
    {
        var coeffs = new Rational[TermCount][];
        for (int t = 0; t < TermCount; t++)
        {
            coeffs[t] = _surds![t] % p == 0 ? [.. _coeffs![t].Select(v => -v)] : _coeffs![t];
        }

        return new(_n, _surds!, coeffs);
    }

    private static CyclotomicNumber Merge(int n, CyclotomicNumber x, CyclotomicNumber y, int sign)
    {
        var acc = new SortedDictionary<BigInteger, Rational[]>();
        int phi = Cyclo.Get(n).Phi;
        for (int t = 0; t < x.TermCount; t++)
        {
            AddInto(acc, x._surds![t], x._coeffs![t], Rational.One, phi);
        }

        for (int t = 0; t < y.TermCount; t++)
        {
            AddInto(acc, y._surds![t], y._coeffs![t], new Rational(sign), phi);
        }

        return FromMap(n, acc);
    }

    private static void AddInto(SortedDictionary<BigInteger, Rational[]> acc, BigInteger m, Rational[] c, Rational scale, int phi)
    {
        if (!acc.TryGetValue(m, out var target))
        {
            target = new Rational[phi];
            Array.Fill(target, Rational.Zero);
            acc[m] = target;
        }
        for (int j = 0; j < phi; j++)
        {
            if (!c[j].IsZero)
            {
                target[j] += scale * c[j];
            }
        }
    }

    private static CyclotomicNumber FromMap(int n, SortedDictionary<BigInteger, Rational[]> acc)
    {
        var surds = new List<BigInteger>();
        var coeffs = new List<Rational[]>();
        foreach (var (m, c) in acc)
        {
            if (c.All(v => v.IsZero))
            {
                continue;
            }

            surds.Add(m);
            coeffs.Add(c);
        }
        return new(n, [.. surds], [.. coeffs]);
    }

    /// <summary>Embeds both numbers into the common level $\operatorname{lcm}(N_x, N_y)$.</summary>
    private static int Common(ref CyclotomicNumber x, ref CyclotomicNumber y)
    {
        int n = Lcm(x.Level, y.Level);
        x = x.Lift(n);
        y = y.Lift(n);
        return n;
    }

    /// <summary>
    /// The same number at level <paramref name="n"/> (a multiple of the current level): $\zeta_{N} = \zeta_n^{n/N}$, and surd primes that
    /// divide the new level (or $2$ when $8 \mid n$) are replaced by their Gauss-sum expressions.
    /// </summary>
    private CyclotomicNumber Lift(int n)
    {
        if (IsZero)
        {
            return new(n, [], []);
        }

        if (n == _n)
        {
            return this;
        }

        var target = Cyclo.Get(n);
        int step = n / _n;
        var acc = new SortedDictionary<BigInteger, Rational[]>();
        for (int t = 0; t < TermCount; t++)
        {
            var r = target.Zeros();
            var src = _coeffs![t];
            for (int j = 0; j < src.Length; j++)
            {
                if (!src[j].IsZero)
                {
                    target.AddPower(r, j * step % n, src[j]);
                }
            }

            var (absorbed, rest) = SplitAbsorbed(_surds![t], n);
            if (!absorbed.IsOne)
            {
                r = target.Field.Multiply(r, target.SqrtInField(absorbed));
            }

            AddInto(acc, rest, r, Rational.One, target.Phi);
        }
        return FromMap(n, acc);
    }

    /// <summary>Splits a squarefree $m$ into the part whose primes lie in $\mathbb{Q}(\zeta_n)$ and the rest.</summary>
    private static (BigInteger Absorbed, BigInteger Remainder) SplitAbsorbed(BigInteger m, int n)
    {
        BigInteger absorbed = BigInteger.One;
        foreach (var p in PrimeFactors(m))
        {
            if (p == 2 ? n % 8 == 0 : n % p == 0)
            {
                absorbed *= p;
            }
        }

        return (absorbed, m / absorbed);
    }

    #endregion

    #region Values and output

    /// <summary>Rational approximation of the real and imaginary part, accurate to about <paramref name="digits"/> decimals.</summary>
    public ComplexOf<Rational> Approximate(int digits = 30)
    {
        if (IsZero)
        {
            return ComplexOf<Rational>.Zero;
        }

        if (IsRational)
        {
            return new ComplexOf<Rational>(ToRational());
        }

        int work = digits + 6;
        var twoPiOverN = 2 * RationalMath.Pi(work) / _n;
        var phi = Cyclo.Get(_n).Phi;
        var cos = new Rational[phi];
        var sin = new Rational[phi];
        for (int j = 0; j < phi; j++)
        {
            var (s, c) = j == 0 ? (Rational.Zero, Rational.One) : RationalMath.SinCos(twoPiOverN * j, work);
            (sin[j], cos[j]) = (s, c);
        }
        Rational re = Rational.Zero, im = Rational.Zero;
        for (int t = 0; t < TermCount; t++)
        {
            var root = _surds![t].IsOne ? Rational.One : RationalMath.Sqrt(new Rational(_surds[t]), work);
            Rational pr = Rational.Zero, pi = Rational.Zero;
            for (int j = 0; j < phi; j++)
            {
                var c = _coeffs![t][j];
                if (c.IsZero)
                {
                    continue;
                }

                pr += c * cos[j];
                pi += c * sin[j];
            }
            re += root * pr;
            im += root * pi;
        }
        return new ComplexOf<Rational>(RationalMath.Round(re, digits), RationalMath.Round(im, digits));
    }

    /// <summary>Floating-point value.</summary>
    public System.Numerics.Complex ToComplex()
    {
        var z = Approximate(20);
        return new System.Numerics.Complex(z.Re.ToDouble(), z.Im.ToDouble());
    }

    /// <summary>
    /// The number as $\sum_k (a_k + i b_k)\sqrt{k}$ with rational $a_k, b_k$ if it lies in a field $\mathbb{Q}(\sqrt{k_1}, \dots, i)$,
    /// otherwise <c>null</c>. The coordinates come from the normalised trace $t(x) = \frac1{[L:\mathbb{Q}]}\operatorname{Tr}_{L/\mathbb{Q}}x$:
    /// $t(\sqrt k\sqrt{k'}) = 0$ for $k \ne k'$, $t(k) = k$, and $t(i\sqrt k) = 0$.
    /// </summary>
    public IReadOnlyList<(BigInteger Radicand, Rational Real, Rational Imaginary)>? ToSurdForm()
    {
        if (IsZero)
        {
            return [];
        }

        var c = Cyclo.Get(_n);
        var absorbed = AbsorbedPrimes(_n);
        var result = new List<(BigInteger, Rational, Rational)>();
        var check = Zero;
        for (int t = 0; t < TermCount; t++)
        {
            var part = new CyclotomicNumber(_n, [BigInteger.One], [_coeffs![t]]);
            var re = part.Re;
            var im = part.Im;
            for (int mask = 0; mask < 1 << absorbed.Count; mask++)
            {
                BigInteger d = BigInteger.One;
                for (int b = 0; b < absorbed.Count; b++)
                {
                    if ((mask >> b & 1) == 1)
                    {
                        d *= absorbed[b];
                    }
                }

                var sq = d.IsOne ? One : new CyclotomicNumber(_n, [BigInteger.One], [c.SqrtInField(d)]);
                var a = (re * sq).NormalizedTraceCyclotomic() / new Rational(d);
                var bb = (im * sq).NormalizedTraceCyclotomic() / new Rational(d);
                if (a.IsZero && bb.IsZero)
                {
                    continue;
                }

                result.Add((d * _surds![t], a, bb));
                check += (Gaussian(a, bb) * sq) * SurdAtLevel(_surds[t], _n);
            }
        }
        if (check != this)
        {
            return null;
        }

        result.Sort((x, y) => x.Item1.CompareTo(y.Item1));
        return result;
    }

    private static CyclotomicNumber SurdAtLevel(BigInteger m, int n)
    {
        var c = Cyclo.Get(n);
        var one = c.Zeros();
        one[0] = Rational.One;
        return new(n, [m], [one]);
    }

    /// <summary>Normalised trace of the $m = 1$ part (elements of $\mathbb{Q}(\zeta_N)$ only).</summary>
    private Rational NormalizedTraceCyclotomic()
    {
        var s = Rational.Zero;
        for (int t = 0; t < TermCount; t++)
        {
            if (!_surds![t].IsOne)
            {
                continue;
            }

            var c = _coeffs![t];
            for (int j = 0; j < c.Length; j++)
            {
                if (!c[j].IsZero)
                {
                    s += c[j] * Cyclo.NormalizedTraceOfPower(_n, j);
                }
            }
        }
        return s;
    }

    /// <summary>
    /// The number as an expression: $\sum (a_k + b_k i)\sqrt k$ when it lies in a multiquadratic field (imaginary unit: the variable
    /// <c>i</c> or <paramref name="imaginaryUnit"/>), otherwise real and imaginary part as sums of $\sqrt m\cos\frac{2\pi j}{N}$ and
    /// $\sqrt m\sin\frac{2\pi j}{N}$.
    /// </summary>
    public Expression ToExpression(Expression? imaginaryUnit = null)
    {
        var i = imaginaryUnit ?? Expression.Variable("i");
        var surd = ToSurdForm();
        Expression? re = null, im = null;
        static Expression? Add(Expression? acc, Expression term) => acc is null ? term : acc + term;
        if (surd is not null)
        {
            foreach (var (k, a, b) in surd)
            {
                Expression root = k.IsOne ? Expression.Constant(Rational.One) : Expression.Sqrt(Expression.Constant(new Rational(k)));
                if (!a.IsZero)
                {
                    re = Add(re, k.IsOne ? Expression.Constant(a) : a.IsOne ? root : Expression.Constant(a) * root);
                }

                if (!b.IsZero)
                {
                    im = Add(im, k.IsOne ? Expression.Constant(b) : b.IsOne ? root : Expression.Constant(b) * root);
                }
            }
        }
        else
        {
            for (int t = 0; t < TermCount; t++)
            {
                Expression root = Expression.Sqrt(Expression.Constant(new Rational(_surds![t])));
                for (int j = 0; j < _coeffs![t].Length; j++)
                {
                    var c = _coeffs[t][j];
                    if (c.IsZero)
                    {
                        continue;
                    }

                    var angle = Expression.Constant(new Rational(2 * j, _n)) * Expression.Pi;
                    Expression factor = _surds[t].IsOne ? Expression.Constant(c) : Expression.Constant(c) * root;
                    re = Add(re, j == 0 ? factor : factor * Expression.Cos(angle));
                    if (j != 0)
                    {
                        im = Add(im, factor * Expression.Sin(angle));
                    }
                }
            }
        }
        if (im is null)
        {
            return re ?? Expression.Constant(Rational.Zero);
        }

        var imTerm = im is ConstantExpression { Value: var v } && v.IsOne ? i : im * i;
        return re is null ? imTerm : re + imTerm;
    }

    /// <summary>LaTeX of the number (surd form when possible, otherwise with $\zeta_N$).</summary>
    public string ToLatex()
    {
        if (IsZero)
        {
            return "0";
        }

        var surd = ToSurdForm();
        if (surd is not null)
        {
            string Part(Func<(BigInteger Radicand, Rational Real, Rational Imaginary), Rational> pick)
            {
                var sb = new StringBuilder();
                foreach (var t in surd)
                {
                    var c = pick(t);
                    if (c.IsZero)
                    {
                        continue;
                    }

                    var abs = Rational.Abs(c);
                    var root = t.Radicand.IsOne ? "" : $@"\sqrt{{{t.Radicand}}}";
                    var body = t.Radicand.IsOne ? LatexFormatter.Format(abs) : abs.IsOne ? root : LatexFormatter.Format(abs) + root;
                    if (sb.Length == 0)
                    {
                        sb.Append(c.IsNegative ? "-" : "").Append(body);
                    }
                    else
                    {
                        sb.Append(c.IsNegative ? " - " : " + ").Append(body);
                    }
                }
                return sb.ToString();
            }
            var re = Part(t => t.Real);
            var im = Part(t => t.Imaginary);
            if (im.Length == 0)
            {
                return re;
            }

            var imText = im == "1" ? "i" : im == "-1" ? "-i" : surd.Count(t => !t.Imaginary.IsZero) > 1 ? $@"\left({im}\right) i" : $@"{im}\,i";
            if (re.Length == 0)
            {
                return imText;
            }

            return imText.StartsWith('-') ? $"{re} - {imText[1..]}" : $"{re} + {imText}";
        }
        var terms = new List<string>();
        for (int t = 0; t < TermCount; t++)
        {
            for (int j = 0; j < _coeffs![t].Length; j++)
            {
                var c = _coeffs[t][j];
                if (c.IsZero)
                {
                    continue;
                }

                var root = _surds![t].IsOne ? "" : $@"\sqrt{{{_surds[t]}}}";
                var zeta = j == 0 ? "" : j == 1 ? $@"\zeta_{{{_n}}}" : $@"\zeta_{{{_n}}}^{{{j}}}";
                terms.Add($"{LatexFormatter.Format(c)}{root}{zeta}");
            }
        }

        return string.Join(" + ", terms).Replace("+ -", "- ");
    }

    /// <inheritdoc />
    public override string ToString() => ToLatex();

    #endregion

    #region Equality

    /// <inheritdoc />
    public bool Equals(CyclotomicNumber other)
    {
        if (IsZero || other.IsZero)
        {
            return IsZero && other.IsZero;
        }

        var x = this;
        var y = other;
        Common(ref x, ref y);
        if (x.TermCount != y.TermCount)
        {
            return false;
        }

        for (int t = 0; t < x.TermCount; t++)
        {
            if (x._surds![t] != y._surds![t] || !x._coeffs![t].AsSpan().SequenceEqual(y._coeffs![t]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is CyclotomicNumber z && Equals(z);

    /// <summary>Hash of the normalised trace (independent of the level, so equal numbers hash equally).</summary>
    public override int GetHashCode() => NormalizedTraceCyclotomic().GetHashCode();

    /// <summary>Equality.</summary>
    public static bool operator ==(CyclotomicNumber x, CyclotomicNumber y) => x.Equals(y);

    /// <summary>Inequality.</summary>
    public static bool operator !=(CyclotomicNumber x, CyclotomicNumber y) => !x.Equals(y);

    #endregion

    #region Number theory helpers

    private static int Lcm(int a, int b) => checked(a / (int)BigInteger.GreatestCommonDivisor(a, b) * b);

    private static List<BigInteger> PrimeFactors(BigInteger m)
    {
        var list = new List<BigInteger>();
        for (BigInteger f = 2; f * f <= m; f += f == 2 ? 1 : 2)
        {
            if (m % f != 0)
            {
                continue;
            }

            list.Add(f);
            while (m % f == 0)
            {
                m /= f;
            }
        }
        if (m > 1)
        {
            list.Add(m);
        }

        return list;
    }

    private static List<BigInteger> AbsorbedPrimes(int n)
    {
        var list = new List<BigInteger>();
        if (n % 8 == 0)
        {
            list.Add(2);
        }

        foreach (var p in PrimeFactors(n))
        {
            if (p != 2)
            {
                list.Add(p);
            }
        }

        return list;
    }

    /// <summary>$x = k^2 m$ with squarefree $m$.</summary>
    private static (BigInteger K, BigInteger M) SquarefreeSplit(BigInteger x)
    {
        BigInteger k = BigInteger.One, m = BigInteger.One;
        for (BigInteger f = 2; f * f <= x; f += f == 2 ? 1 : 2)
        {
            int e = 0;
            while (x % f == 0) { x /= f; e++; }
            for (int t = 0; t < e / 2; t++)
            {
                k *= f;
            }

            if (e % 2 == 1)
            {
                m *= f;
            }
        }
        m *= x;
        return (k, m);
    }

    /// <summary>Cached data of $\mathbb{Q}(\zeta_N)$: $\Phi_N$, the reduced powers $\zeta_N^j$ ($0 \le j &lt; N$) and square roots.</summary>
    private sealed class Cyclo
    {
        private static readonly ConcurrentDictionary<int, Cyclo> s_cache = new();
        private static readonly ConcurrentDictionary<int, Polynomial<Rational>> s_phi = new();
        private readonly Rational[][] _powers;
        private readonly ConcurrentDictionary<BigInteger, Rational[]> _sqrt = new();

        public NumberField Field { get; }
        public int N { get; }
        public int Phi => Field.Degree;

        private Cyclo(int n)
        {
            N = n;
            Field = new NumberField([.. CyclotomicPolynomial(n).Coefficients]);
            _powers = new Rational[n][];
            var current = Zeros();
            current[0] = Rational.One;
            var zeta = Zeros();
            if (Phi > 1)
            {
                zeta[1] = Rational.One;
            }
            else
            {
                zeta[0] = Rational.One;
            }

            for (int j = 0; j < n; j++)
            {
                _powers[j] = current;
                current = Field.Multiply(current, zeta);
            }
        }

        public static Cyclo Get(int n) => s_cache.GetOrAdd(n, k => new Cyclo(k));

        public Rational[] Zeros()
        {
            var c = new Rational[Phi];
            Array.Fill(c, Rational.Zero);
            return c;
        }

        public Rational[] Power(int j) => (Rational[])_powers[((j % N) + N) % N].Clone();

        public void AddPower(Rational[] acc, int j, Rational s)
        {
            var row = _powers[((j % N) + N) % N];
            for (int k = 0; k < row.Length; k++)
            {
                if (!row[k].IsZero)
                {
                    acc[k] += s * row[k];
                }
            }
        }

        /// <summary>$\sqrt d$ in $\mathbb{Q}(\zeta_N)$ for a squarefree $d$ whose primes all lie in the field (Gauss sums).</summary>
        public Rational[] SqrtInField(BigInteger d) => _sqrt.GetOrAdd(d, ComputeSqrt);

        private Rational[] ComputeSqrt(BigInteger d)
        {
            var result = Zeros();
            result[0] = Rational.One;
            foreach (var p in PrimeFactors(d))
            {
                var g = Zeros();
                if (p == 2)
                {
                    AddPower(g, N / 8, Rational.One);       // zeta_8 + zeta_8^-1 = sqrt 2
                    AddPower(g, N - N / 8, Rational.One);
                }
                else
                {
                    int q = (int)p, step = N / q;
                    for (int a = 1; a < q; a++)
                    {
                        AddPower(g, a * step, new Rational(Legendre(a, q)));
                    }

                    if (q % 4 == 3)
                    {
                        // g = i sqrt p  ->  sqrt p = -i g
                        var minusI = Zeros();
                        AddPower(minusI, 3 * N / 4, Rational.One);
                        g = Field.Multiply(g, minusI);
                    }
                }
                result = Field.Multiply(result, g);
            }
            return result;
        }

        private static int Legendre(int a, int p)
        {
            BigInteger r = BigInteger.ModPow(a, (p - 1) / 2, p);
            return r.IsOne ? 1 : r.IsZero ? 0 : -1;
        }

        /// <summary>$\frac1{\varphi(N)}\operatorname{Tr}\zeta_N^j = \mu(N/g)/\varphi(N/g)$ with $g = \gcd(j, N)$ (Ramanujan's sum).</summary>
        public static Rational NormalizedTraceOfPower(int n, int j)
        {
            int g = (int)BigInteger.GreatestCommonDivisor(j, n);
            int q = n / g;
            return new Rational(Mobius(q), Totient(q));
        }

        private static int Mobius(int q)
        {
            int result = 1;
            for (int f = 2; f * f <= q; f++)
            {
                if (q % f != 0)
                {
                    continue;
                }

                q /= f;
                if (q % f == 0)
                {
                    return 0;
                }

                result = -result;
            }
            return q > 1 ? -result : result;
        }

        private static int Totient(int q)
        {
            int result = q;
            for (int f = 2; f * f <= q; f++)
            {
                if (q % f != 0)
                {
                    continue;
                }

                while (q % f == 0)
                {
                    q /= f;
                }

                result -= result / f;
            }
            if (q > 1)
            {
                result -= result / q;
            }

            return result;
        }

        /// <summary>$\Phi_n = (x^n - 1)/\prod_{d \mid n,\, d &lt; n}\Phi_d$.</summary>
        private static Polynomial<Rational> CyclotomicPolynomial(int n) => s_phi.GetOrAdd(n, k =>
        {
            var c = new Rational[k + 1];
            Array.Fill(c, Rational.Zero);
            c[0] = Rational.NegativeOne;
            c[k] = Rational.One;
            var p = Polynomial.Of(c);
            for (int d = 1; d < k; d++)
            {
                if (k % d == 0)
                {
                    p /= CyclotomicPolynomial(d);
                }
            }

            return p;
        });
    }

    #endregion
}
