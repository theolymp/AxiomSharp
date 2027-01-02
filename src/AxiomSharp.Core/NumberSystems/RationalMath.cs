#nullable enable

using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Core.NumberSystems;

/// <summary>
/// Elementary functions on <see cref="Rational"/> with a guaranteed accuracy.
/// </summary>
/// <remarks>
/// <para>
/// Results are <b>exact</b> whenever the mathematical value is rational and can be detected cheaply:
/// $\sqrt{4/9} = 2/3$, $\sqrt[3]{-8} = -2$, $8^{2/3} = 4$, $e^0 = 1$, $\ln 1 = 0$, $\sin 0 = 0$, $|x|$, …
/// </para>
/// <para>
/// Otherwise the value is approximated with an absolute error below $10^{-d}$, where $d$ is the requested
/// number of decimal <c>digits</c> (default <see cref="DefaultDigits"/>). The approximation is computed in
/// BigInteger fixed-point arithmetic (not via <c>double</c>), so any precision can be requested; the result
/// is a dyadic rational $m / 2^k$.
/// </para>
/// <para>
/// Algorithms: Newton iteration for roots; $e^x$ by halving $x$ and squaring back with a Taylor series;
/// $\ln x = k\ln 2 + 2\operatorname{artanh}\frac{m-1}{m+1}$; $\pi$ by Machin's formula
/// $\pi = 16\arctan\frac15 - 4\arctan\frac{1}{239}$; $\sin$/$\cos$ by reduction modulo $2\pi$ and Taylor series;
/// $\arctan$ by argument halving $\arctan x = 2\arctan\frac{x}{1+\sqrt{1+x^2}}$.
/// </para>
/// <para>
/// <b>Error bound.</b> For an exact argument and $d$ digits let $b = \lceil d\log_2 10\rceil + 24$. Every kernel returns a value
/// within $2^{-(b-3)}$ of the true one, which is below $10^{-d}$ by a factor of more than $10^5$. The kernels work in fixed point
/// with $w \ge b + 16$ fraction bits and round once to $b$ bits, which costs at most $2^{-(b+1)}$.
/// </para>
/// <para>
/// <i>Roots</i> are the integer floor root, so the error is below one unit $2^{-b}$. <i>Series</i> (exponential, logarithm, sine,
/// cosine, arc tangent) stop at the first term that is zero in fixed point; there are fewer than $2^{14}$ terms for the largest
/// $d$, each truncated by at most two units $2^{-w}$, and the omitted tail is smaller than the last term. The exponential halves
/// the argument $h$ times and squares $h$ times, which multiplies the relative error by $2^h$: $w$ holds the bits of the result,
/// $h$ and 16 more. Sine and cosine reduce by $2\pi k$ and use 32 guard bits plus the bit length of $x$, so $k$ times the error of
/// $\pi$ stays below the guard; the four doubling steps amplify by less than $4^4$. The logarithm adds $k\ln 2$ for
/// $x = m\,2^k$: only for $|k|$ beyond $2^{18}/b$ does the error of $\ln 2$ add $\log_2(|k|\,b/2^{18})$ bits to the bound.
/// </para>
/// <para>
/// <i>Composed kernels</i> compute their parts with guard digits: hyperbolic and inverse functions with at least 4, and where a
/// part is small (next to a pole of tan, cot, sec, csc, coth, csch) with as many more digits as twice its leading zeros, because
/// an error $\Delta$ of $c$ shows as $\Delta/c^2$ in $1/c$. A general power $x^y = e^{y\ln x}$ has the bound
/// $2^{-b} + 2^{-b'}(1 + |y|)\max(1, x^y)$ with $b'$ the bits of the guard digits. The Lambert functions stop their Newton
/// iteration below $10^{-(d+1)}$, which relies on its quadratic convergence and is checked by tests, not proved here.
/// </para>
/// </remarks>
public static partial class RationalMath
{
    /// <summary>Default accuracy in decimal digits (absolute error $\lt 10^{-30}$).</summary>
    public const int DefaultDigits = 30;

    /// <summary>Largest accuracy accepted, to keep run time bounded.</summary>
    public const int MaxDigits = 10_000;

    #region Precision helpers

    // Guard digits of internal computations may pass the public limit by this much; 0 outside such a computation.
    [ThreadStatic]
    internal static int Headroom;

    internal const int MaxHeadroom = 50_000;

    // Working precision in bits for d decimal digits plus guard bits.
    private static int Bits(int digits)
    {
        if (digits < 1 || digits > MaxDigits + Headroom)
        {
            throw new ArgumentOutOfRangeException(nameof(digits), digits, $"Digits must be between 1 and {MaxDigits}.");
        }

        return (int)Math.Ceiling(digits * 3.3219280948873622) + 24;
    }

    /// <summary>Converts a rational to a fixed-point integer ⌊x·2^bits⌉ (rounded).</summary>
    private static BigInteger ToFixed(Rational x, int bits)
    {
        var scaled = x.Numerator << bits;
        var q = BigInteger.DivRem(scaled, x.Denominator, out var r);
        if (BigInteger.Abs(r) * 2 >= x.Denominator)
        {
            q += scaled.Sign;
        }

        return q;
    }

    /// <summary>Converts a fixed-point integer back to a rational rounded to the target bits.</summary>
    private static Rational FromFixed(BigInteger value, int workBits, int resultBits)
    {
        int drop = workBits - resultBits;
        if (drop > 0)
        {
            var half = BigInteger.One << (drop - 1);
            value = value.Sign >= 0 ? (value + half) >> drop : -((-value + half) >> drop);
            workBits = resultBits;
        }
        return Rational.FromDyadic(value, workBits);
    }

    // Truncates toward zero (an arithmetic shift would floor negative values to -1 forever,
    // so alternating series terms would never reach zero).
    private static BigInteger Mul(BigInteger a, BigInteger b, int bits)
    {
        var p = a * b;
        return p.Sign >= 0 ? p >> bits : -((-p) >> bits);
    }

    private static BigInteger Div(BigInteger a, BigInteger b, int bits) => (a << bits) / b;

    // Limb buffers up to this size (8 KB) live on the stack; larger precisions use a heap array.
    private const int StackLimbs = 1024;

    private static void SetPowerOfTwo(Span<ulong> dst, int exponent)
    {
        dst.Clear();
        dst[exponent >> 6] = 1UL << (exponent & 63);
    }

    private static void AddSigned(Span<ulong> acc, ReadOnlySpan<ulong> magnitude, bool negative)
    {
        if (negative)
        {
            FixedPointLimbs.Subtract(acc, magnitude);
        }
        else
        {
            FixedPointLimbs.Add(acc, magnitude);
        }
    }

    /// <summary>Integer square root ⌊√n⌋ for n ≥ 0.</summary>
    public static BigInteger IntegerSqrt(BigInteger n)
    {
        if (n.Sign < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Square root of a negative integer.");
        }

        if (n < 2)
        {
            return n;
        }
        // Initial guess from the bit length, then Newton (monotone decreasing from above).
        var x = BigInteger.One << (int)((n.GetBitLength() + 1) / 2);
        while (true)
        {
            var y = (x + n / x) >> 1;
            if (y >= x)
            {
                return x;
            }

            x = y;
        }
    }

    /// <summary>Integer k-th root ⌊n^{1/k}⌋ for n ≥ 0, k ≥ 1.</summary>
    public static BigInteger IntegerRoot(BigInteger n, int k)
    {
        if (k < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(k));
        }

        if (n.Sign < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        if (k == 1 || n < 2)
        {
            return n;
        }

        if (k == 2)
        {
            return IntegerSqrt(n);
        }

        var x = BigInteger.One << (int)(n.GetBitLength() / k + 1);
        while (true)
        {
            var y = ((k - 1) * x + n / BigInteger.Pow(x, k - 1)) / k;
            if (y >= x)
            {
                return x;
            }

            x = y;
        }
    }

    /// <summary>Exact k-th root of a non-negative integer, if it exists.</summary>
    private static bool TryExactRoot(BigInteger n, int k, out BigInteger root)
    {
        root = IntegerRoot(n, k);
        return BigInteger.Pow(root, k) == n;
    }

    #endregion

    #region Roots and powers

    /// <summary>Square root $\sqrt{x}$ for $x \ge 0$; exact if numerator and denominator are perfect squares.</summary>
    public static Rational Sqrt(Rational x, int digits = DefaultDigits) => Root(x, 2, digits);

    /// <summary>
    /// Real $k$-th root $\sqrt[k]{x}$. For even $k$ requires $x \ge 0$; for odd $k$, $\sqrt[k]{-x} = -\sqrt[k]{x}$.
    /// Exact when $x = (p/q)^k$, otherwise the absolute error is below $10^{-\text{digits}}$; for roots below $10^{-5}$ the
    /// <paramref name="digits"/> count relative to the size of the root, so that the root of a tiny number is not 0.
    /// </summary>
    public static Rational Root(Rational x, int k, int digits = DefaultDigits)
    {
        if (k < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(k), "Root index must be positive.");
        }

        if (x.IsZero || k == 1)
        {
            return x;
        }

        if (x.IsNegative)
        {
            if (k % 2 == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(x), $"Even root of the negative number {x}.");
            }

            return -Root(-x, k, digits);
        }

        if (TryExactRoot(x.Numerator, k, out var p) && TryExactRoot(x.Denominator, k, out var q))
        {
            return new Rational(p, q);
        }

        // ⌊(n/d · 2^{k·bits})^{1/k}⌋ / 2^bits; a tiny root (below about 10^-5) gets one more bit per leading zero bit
        int bits = Bits(digits);
        var zeros = (x.Denominator.GetBitLength() - x.Numerator.GetBitLength() - 1) / k;    // the root is below 2^-zeros
        if (zeros > 16)
        {
            bits = checked(bits + (int)zeros);
        }

        var scaled = (x.Numerator << (k * bits)) / x.Denominator;
        return FromFixed(IntegerRoot(scaled, k), bits, bits);
    }

    /// <summary>
    /// Power with a rational exponent $x^{p/q} = \left(\sqrt[q]{x}\right)^p$.
    /// Exact for integer exponents and for perfect powers; otherwise accurate to <paramref name="digits"/>.
    /// </summary>
    public static Rational Pow(Rational x, Rational exponent, int digits = DefaultDigits)
    {
        if (exponent.IsInteger)
        {
            if (BigInteger.Abs(exponent.Numerator) > int.MaxValue)
            {
                throw new OverflowException("Integer exponent too large.");
            }

            return Rational.Pow(x, (int)exponent.Numerator);
        }

        if (x.IsZero)
        {
            if (exponent.IsNegative)
            {
                throw new DivideByZeroException("0 raised to a negative power.");
            }

            return Rational.Zero;
        }

        if (exponent.Denominator <= 64)
        {
            int q = (int)exponent.Denominator;
            var p = exponent.Numerator;
            if (x.IsNegative && q % 2 == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(x), $"{x}^({exponent}) is not real.");
            }

            // Exact root available? Then raise exactly.
            var ax = Rational.Abs(x);
            if (TryExactRoot(ax.Numerator, q, out var rn) && TryExactRoot(ax.Denominator, q, out var rd) &&
                BigInteger.Abs(p) <= int.MaxValue)
            {
                var r = Rational.Pow(new Rational(rn, rd), (int)p);
                return x.IsNegative && !p.IsEven ? -r : r;
            }

            // Odd root of a negative number: x^{p/q} = sign · |x|^{p/q}
            if (x.IsNegative)
            {
                var r = Pow(ax, exponent, digits);
                return p.IsEven ? r : -r;
            }

            // Small numerator: x^{p/q} = (x^p)^{1/q} with the exact rational power x^p and one integer root
            // (absolute error below 2^{-bits}, as for every other result) instead of exp(y ln x).
            if (BigInteger.Abs(p) <= 64 && (long)BigInteger.Abs(p) * (ax.Numerator.GetBitLength() + ax.Denominator.GetBitLength()) <= 8192)
            {
                return Root(Rational.Pow(ax, (int)p), q, digits);
            }
        }
        else if (x.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"{x}^({exponent}) is not real.");
        }

        // General case: x^y = exp(y · ln x), with extra guard digits for the error amplification.
        // An error δ in z = y·ln x becomes ≈ e^z·δ in e^z: add ⌈z / ln 10⌉ guard digits.
        double z = exponent.ToDouble() * ApproximateLn(x);
        int extra = 5 + (double.IsFinite(z) && z > 0 ? (int)Math.Ceiling(z / Math.Log(10)) : 0);
        return Round(Exp(exponent * Ln(x, digits + extra), digits + extra), digits);
    }

    #endregion

    #region Exponential and logarithm

    /// <summary>Exponential function $e^x$; exact for $x = 0$.</summary>
    public static Rational Exp(Rational x, int digits = DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.One;
        }

        // Result magnitude ~ e^x: request enough fractional bits for an absolute error < 10^-digits,
        // plus extra bits for the relative error growth of the squaring steps.
        int bits = Bits(digits);
        double approx = x.ToDouble();
        if (approx > 1e6)
        {
            throw new OverflowException("Exponent too large for Exp.");
        }

        // e^x < 2^-bits rounds to zero; this also covers arguments below the range of double.
        if (approx < -(bits + 2) * Math.Log(2))
        {
            return Rational.Zero;
        }

        int magnitudeBits = Math.Max(0, (int)(approx / Math.Log(2)) + 2);

        // Halve until |x| ≤ 1/2^8, Taylor, then square back.
        int halvings = 8 + Math.Max(0, (int)Math.Ceiling(Math.Log2(Math.Abs(approx) + 1)));
        int work = bits + magnitudeBits + halvings + 16;
        var t = ToFixed(x, work) >> halvings;

        // Series Σ tⁿ/n! and the squarings in the limb kernel (|t| < 2^-8, so every partial sum is positive).
        int limbs = FixedPointLimbs.LimbsFor(work + magnitudeBits + 2);
        int total = 5 * limbs;
        Span<ulong> buffer = total <= StackLimbs ? stackalloc ulong[total] : new ulong[total];
        Span<ulong> sum = buffer.Slice(0, limbs), term = buffer.Slice(limbs, limbs), tm = buffer.Slice(2 * limbs, limbs);
        Span<ulong> scratch = buffer.Slice(3 * limbs, 2 * limbs);
        SetPowerOfTwo(sum, work);
        SetPowerOfTwo(term, work);
        FixedPointLimbs.Load(t, tm);
        bool tNegative = t.Sign < 0, termNegative = false;
        for (int n = 1; ; n++)
        {
            FixedPointLimbs.MultiplyShiftRight(term, tm, work, term, scratch);
            FixedPointLimbs.DivideInPlace(term, (ulong)n);
            if (FixedPointLimbs.IsZero(term))
            {
                break;
            }

            termNegative ^= tNegative;
            AddSigned(sum, term, termNegative);
        }
        for (int i = 0; i < halvings; i++)
        {
            FixedPointLimbs.MultiplyShiftRight(sum, sum, work, sum, scratch);
        }

        return FromFixed(FixedPointLimbs.ToBigInteger(sum), work, bits);
    }

    /// <summary>Natural logarithm $\ln x$ for $x \gt 0$; exact for $x = 1$.</summary>
    public static Rational Ln(Rational x, int digits = DefaultDigits)
    {
        if (!x.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "Logarithm of a non-positive number.");
        }

        if (x.IsOne)
        {
            return Rational.Zero;
        }

        int bits = Bits(digits);
        int work = bits + 16;

        // x = m · 2^k with m in [1/√2, √2) approximately (via bit lengths), ln x = k ln2 + ln m
        long k = x.Numerator.GetBitLength() - x.Denominator.GetBitLength();
        var m = k >= 0 ? new Rational(x.Numerator, x.Denominator << (int)k) : new Rational(x.Numerator << (int)-k, x.Denominator);
        if (m > new Rational(3, 2)) { m /= 2; k++; }
        else if (m < new Rational(3, 4)) { m *= 2; k--; }

        var lnM = AtanhSeries2((m - 1) / (m + 1), work);   // 2·artanh((m-1)/(m+1))
        var result = lnM + k * Ln2Fixed(work);
        return FromFixed(result, work, bits);
    }

    /// <summary>Logarithm to an arbitrary base $\log_b x = \ln x / \ln b$; exact if $x = b^n$ for an integer $n$.</summary>
    public static Rational Log(Rational x, Rational @base, int digits = DefaultDigits)
    {
        if (!@base.IsPositive || @base.IsOne)
        {
            throw new ArgumentOutOfRangeException(nameof(@base));
        }

        if (!x.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(x));
        }

        // exact integer powers (e.g. log10 1000 = 3, log2 1/8 = -3)
        double lnX = ApproximateLn(x), lnBase = ApproximateLn(@base);
        var approx = lnX / lnBase;
        if (double.IsFinite(approx) && Math.Abs(approx) < 100_000)
        {
            var n = (int)Math.Round(approx);
            if (Rational.Pow(@base, n) == x)
            {
                return n;
            }
        }
        // a base next to 1 has a tiny logarithm: its error is amplified by ln x / ln² base
        int small = lnBase == 0 ? 0 : Math.Max(0, (int)Math.Ceiling(-Math.Log10(Math.Abs(lnBase))));
        int extra = 4 + 2 * small + (int)Math.Ceiling(Math.Log10(1 + Math.Abs(lnX)));
        return Round(Ln(x, digits + extra) / Ln(@base, digits + extra), digits);
    }

    // natural logarithm of x > 0 as a double estimate, also beyond the range of double and next to 1
    internal static double ApproximateLn(Rational x)
    {
        double difference = (x - 1).ToDouble();
        return Math.Abs(difference) < 1e-8
            ? difference
            : BigInteger.Log(x.Numerator) - BigInteger.Log(x.Denominator);
    }

    // 2·artanh(z) = 2(z + z³/3 + z⁵/5 + …) in fixed point, for |z| ≤ 1/5 (fast convergence)
    private static BigInteger AtanhSeries2(Rational z, int work)
    {
        var zf = ToFixed(z, work);
        int limbs = FixedPointLimbs.LimbsFor(work + 2);
        int total = 6 * limbs;
        Span<ulong> buffer = total <= StackLimbs ? stackalloc ulong[total] : new ulong[total];
        Span<ulong> power = buffer.Slice(0, limbs), z2 = buffer.Slice(limbs, limbs), term = buffer.Slice(2 * limbs, limbs);
        Span<ulong> sum = buffer.Slice(3 * limbs, limbs), scratch = buffer.Slice(4 * limbs, 2 * limbs);
        // All terms have the sign of z: sum the magnitudes, apply the sign at the end.
        FixedPointLimbs.Load(zf, power);
        FixedPointLimbs.MultiplyShiftRight(power, power, work, z2, scratch);
        for (int n = 1; !FixedPointLimbs.IsZero(power); n += 2)
        {
            power.CopyTo(term);
            FixedPointLimbs.DivideInPlace(term, (ulong)n);
            FixedPointLimbs.Add(sum, term);
            FixedPointLimbs.MultiplyShiftRight(power, z2, work, power, scratch);
        }
        return FixedPointLimbs.ToBigInteger(sum, zf.Sign < 0) << 1;
    }

    // ln 2 = 2 artanh(1/3); cached per working precision (the value only depends on it)
    private static BigInteger Ln2Fixed(int work) => ConstantCache.Get(Ln2Cache, work, static w => AtanhSeries2(new Rational(1, 3), w));

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, BigInteger> Ln2Cache = new();

    #endregion

    #region Constants

    /// <summary>The circle constant $\pi$ (Machin's formula).</summary>
    public static Rational Pi(int digits = DefaultDigits)
    {
        int bits = Bits(digits);
        return FromFixed(PiFixed(bits + 16), bits + 16, bits);
    }

    /// <summary>Euler's number $e = \exp(1)$.</summary>
    public static Rational E(int digits = DefaultDigits) => Exp(Rational.One, digits);

    // Cached per working precision: the fixed-point value only depends on it, so results stay bit-identical.
    private static BigInteger PiFixed(int work)
        => ConstantCache.Get(PiCache, work, static w => 16 * AtanInverseInteger(5, w) - 4 * AtanInverseInteger(239, w));

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, BigInteger> PiCache = new();

    /// <summary>Bounded per-precision cache of fixed-point constants (cleared when it grows beyond a few hundred precisions).</summary>
    private static class ConstantCache
    {
        private const int MaxEntries = 256;

        public static BigInteger Get(System.Collections.Concurrent.ConcurrentDictionary<int, BigInteger> cache, int work, Func<int, BigInteger> compute)
        {
            if (cache.TryGetValue(work, out var value))
            {
                return value;
            }

            value = compute(work);
            if (cache.Count >= MaxEntries)
            {
                cache.Clear();
            }

            cache.TryAdd(work, value);
            return value;
        }
    }

    // arctan(1/n) = Σ (-1)^k / ((2k+1) n^{2k+1})
    private static BigInteger AtanInverseInteger(int n, int work)
    {
        int limbs = FixedPointLimbs.LimbsFor(work + 2);
        int total = 3 * limbs;
        Span<ulong> buffer = total <= StackLimbs ? stackalloc ulong[total] : new ulong[total];
        Span<ulong> power = buffer.Slice(0, limbs), term = buffer.Slice(limbs, limbs), sum = buffer.Slice(2 * limbs, limbs);
        SetPowerOfTwo(power, work);
        FixedPointLimbs.DivideInPlace(power, (ulong)n);
        ulong n2 = (ulong)n * (ulong)n;
        for (int k = 0; !FixedPointLimbs.IsZero(power); k++)
        {
            power.CopyTo(term);
            FixedPointLimbs.DivideInPlace(term, (ulong)(2 * k + 1));
            AddSigned(sum, term, (k & 1) != 0);
            FixedPointLimbs.DivideInPlace(power, n2);
        }
        return FixedPointLimbs.TwosComplementToBigInteger(sum);
    }

    #endregion

    #region Trigonometric functions

    /// <summary>Sine $\sin x$ (radians); exact for $x = 0$.</summary>
    public static Rational Sin(Rational x, int digits = DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        var (s, _) = SinCos(x, digits);
        return s;
    }

    /// <summary>Cosine $\cos x$ (radians); exact for $x = 0$.</summary>
    public static Rational Cos(Rational x, int digits = DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.One;
        }

        var (_, c) = SinCos(x, digits);
        return c;
    }

    /// <summary>Tangent $\tan x = \sin x / \cos x$.</summary>
    public static Rational Tan(Rational x, int digits = DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        _ = Bits(digits);
        var before = Headroom;
        Headroom = MaxHeadroom;
        try
        {
            // an error Δ of the cosine shows as Δ/cos² in the tangent: next to a pole more digits are needed
            for (int work = digits + 10; ;)
            {
                var (s, c) = SinCos(x, work);
                int zeros = c.IsZero ? work : LeadingZeros(c);
                if (!c.IsZero && 2 * zeros <= work - digits - 2)
                {
                    return Round(s / c, digits);
                }

                work = NextWork(work, digits, zeros, c.IsZero);
            }
        }
        finally
        {
            Headroom = before;
        }
    }

    // 1/f(x) with the digits of f raised until the quotient has the accuracy asked for; x = 0 may be a pole, no other rational is.
    internal static Rational Reciprocal(Func<Rational, int, Rational> f, Rational x, int digits, string name, bool poleAtZero)
    {
        _ = Bits(digits);
        if (x.IsZero && poleAtZero)
        {
            throw new DivideByZeroException($"{name} is undefined here.");
        }

        var before = Headroom;
        Headroom = MaxHeadroom;
        try
        {
            for (int work = digits + 10; ;)
            {
                var value = f(x, work);
                int zeros = value.IsZero ? work : LeadingZeros(value);
                if (!value.IsZero && 2 * zeros <= work - digits - 2)
                {
                    return value.Reciprocal();
                }

                work = NextWork(work, digits, zeros, value.IsZero);
            }
        }
        finally
        {
            Headroom = before;
        }
    }

    // the number of zeros after the decimal point of a number below 1, at most one too many
    private static int LeadingZeros(Rational v)
    {
        var bits = v.Denominator.GetBitLength() - BigInteger.Abs(v.Numerator).GetBitLength() + 1;
        return bits <= 0 ? 0 : (int)Math.Min(int.MaxValue / 4, (long)Math.Ceiling(bits * 0.30103));
    }

    private static int NextWork(int work, int digits, int zeros, bool vanished)
    {
        long next = vanished ? 2L * work : digits + 2L * zeros + 12;
        return work >= MaxDigits + Headroom
            ? throw new AccuracyException($"A value next to a pole needs more than {work} working digits.")
            : (int)Math.Min(MaxDigits + Headroom, Math.Max(next, work + 10L));
    }


    /// <summary>Sine and cosine together (shared argument reduction).</summary>
    public static (Rational Sin, Rational Cos) SinCos(Rational x, int digits = DefaultDigits)
    {
        int bits = Bits(digits);
        // guard bits for the magnitude of x (from the bit lengths: x may be beyond the range of double)
        long magnitude = x.Numerator.GetBitLength() - x.Denominator.GetBitLength() + 1;
        int work = checked(bits + 32 + (int)Math.Max(0, magnitude));

        // reduce x to r = x - 2πk ∈ [-π, π]
        var pi = PiFixed(work);
        var xf = ToFixed(x, work);
        var twoPi = pi << 1;
        var k = BigInteger.Divide(xf + pi, twoPi);
        if ((xf + pi).Sign < 0 && !BigInteger.Remainder(xf + pi, twoPi).IsZero)
        {
            k -= 1;
        }

        var r = xf - k * twoPi;

        // halve 4 times, Taylor for sin/cos, then double-angle formulas
        const int halvings = 4;
        var t = r >> halvings;

        // Taylor series and double-angle steps in the limb kernel; values are kept as magnitude + sign.
        int limbs = FixedPointLimbs.LimbsFor(work + 4);
        int total = 9 * limbs;
        Span<ulong> buffer = total <= StackLimbs ? stackalloc ulong[total] : new ulong[total];
        Span<ulong> termS = buffer.Slice(0, limbs), termC = buffer.Slice(limbs, limbs), t2 = buffer.Slice(2 * limbs, limbs);
        Span<ulong> sin = buffer.Slice(3 * limbs, limbs), cos = buffer.Slice(4 * limbs, limbs);
        Span<ulong> tmpA = buffer.Slice(5 * limbs, limbs), tmpB = buffer.Slice(6 * limbs, limbs);
        Span<ulong> scratch = buffer.Slice(7 * limbs, 2 * limbs);
        FixedPointLimbs.Load(t, termS);
        SetPowerOfTwo(termC, work);
        FixedPointLimbs.MultiplyShiftRight(termS, termS, work, t2, scratch);
        bool sNegative = t.Sign < 0, cNegative = false;
        for (int n = 1; !FixedPointLimbs.IsZero(termS) || !FixedPointLimbs.IsZero(termC); n += 2)
        {
            AddSigned(sin, termS, sNegative);
            AddSigned(cos, termC, cNegative);
            FixedPointLimbs.MultiplyShiftRight(termS, t2, work, termS, scratch);
            FixedPointLimbs.DivideInPlace(termS, (ulong)((long)(n + 1) * (n + 2)));
            sNegative = !sNegative;
            FixedPointLimbs.MultiplyShiftRight(termC, t2, work, termC, scratch);
            FixedPointLimbs.DivideInPlace(termC, (ulong)((long)n * (n + 1)));
            cNegative = !cNegative;
        }

        // two's-complement accumulators -> magnitude + sign
        sNegative = FixedPointLimbs.IsNegative(sin);
        if (sNegative)
        {
            FixedPointLimbs.Negate(sin);
        }

        cNegative = FixedPointLimbs.IsNegative(cos);
        if (cNegative)
        {
            FixedPointLimbs.Negate(cos);
        }

        for (int i = 0; i < halvings; i++)
        {
            // sin 2a = 2 sin a cos a
            FixedPointLimbs.MultiplyShiftRight(sin, cos, work, tmpA, scratch);
            FixedPointLimbs.Add(tmpA, tmpA);
            bool s2Negative = sNegative ^ cNegative;
            // cos 2a = cos² a - sin² a
            FixedPointLimbs.MultiplyShiftRight(cos, cos, work, tmpB, scratch);
            FixedPointLimbs.MultiplyShiftRight(sin, sin, work, cos, scratch);
            if (FixedPointLimbs.Compare(tmpB, cos) >= 0)
            {
                FixedPointLimbs.Subtract(tmpB, cos);
                tmpB.CopyTo(cos);
                cNegative = false;
            }
            else
            {
                FixedPointLimbs.Subtract(cos, tmpB);
                cNegative = true;
            }
            tmpA.CopyTo(sin);
            sNegative = s2Negative;
        }
        return (FromFixed(FixedPointLimbs.ToBigInteger(sin, sNegative), work, bits),
                FromFixed(FixedPointLimbs.ToBigInteger(cos, cNegative), work, bits));
    }

    /// <summary>Arc tangent $\arctan x \in (-\pi/2, \pi/2)$; exact for $x = 0$.</summary>
    public static Rational Atan(Rational x, int digits = DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        int bits = Bits(digits);
        int work = bits + 32;
        return FromFixed(AtanFixed(x, work), work, bits);
    }

    private static BigInteger AtanFixed(Rational x, int work)
    {
        bool negative = x.IsNegative;
        if (negative)
        {
            x = -x;
        }

        bool invert = x > Rational.One;
        if (invert)
        {
            x = x.Reciprocal();       // arctan x = π/2 - arctan(1/x)
        }

        var one = BigInteger.One << work;
        var xf = ToFixed(x, work);
        // halve the angle 3 times: arctan x = 2 arctan(x / (1 + √(1 + x²)))
        const int halvings = 3;
        for (int i = 0; i < halvings; i++)
        {
            var root = IntegerSqrt((one + Mul(xf, xf, work)) << work);
            xf = Div(xf, one + root, work);
        }
        var sum = AtanSeries(xf, work) << halvings;
        if (invert)
        {
            sum = (PiFixed(work) >> 1) - sum;
        }

        return negative ? -sum : sum;
    }

    // arctan x = x - x³/3 + x⁵/5 - … in fixed point for 0 ≤ x ≤ tan(π/32) (after the halvings)
    private static BigInteger AtanSeries(BigInteger xf, int work)
    {
        int limbs = FixedPointLimbs.LimbsFor(work + 2);
        int total = 6 * limbs;
        Span<ulong> buffer = total <= StackLimbs ? stackalloc ulong[total] : new ulong[total];
        Span<ulong> power = buffer.Slice(0, limbs), x2 = buffer.Slice(limbs, limbs), term = buffer.Slice(2 * limbs, limbs);
        Span<ulong> sum = buffer.Slice(3 * limbs, limbs), scratch = buffer.Slice(4 * limbs, 2 * limbs);
        FixedPointLimbs.Load(xf, power);
        FixedPointLimbs.MultiplyShiftRight(power, power, work, x2, scratch);
        for (int n = 1; !FixedPointLimbs.IsZero(power); n += 2)
        {
            power.CopyTo(term);
            FixedPointLimbs.DivideInPlace(term, (ulong)n);
            AddSigned(sum, term, ((n >> 1) & 1) != 0);
            FixedPointLimbs.MultiplyShiftRight(power, x2, work, power, scratch);
        }
        return FixedPointLimbs.TwosComplementToBigInteger(sum);
    }

    /// <summary>Two-argument arc tangent $\operatorname{atan2}(y, x) \in (-\pi, \pi]$.</summary>
    public static Rational Atan2(Rational y, Rational x, int digits = DefaultDigits)
    {
        if (x.IsZero && y.IsZero)
        {
            throw new ArgumentException("atan2(0, 0) is undefined.");
        }

        if (x.IsPositive)
        {
            return Atan(y / x, digits);
        }

        var pi = Pi(digits + 2);
        if (x.IsZero)
        {
            return Round(y.IsPositive ? pi / 2 : -pi / 2, digits);
        }

        var a = Atan(y / x, digits + 2);
        return Round(y.IsNegative ? a - pi : a + pi, digits);
    }

    /// <summary>Arc sine $\arcsin x$ for $|x| \le 1$: $\arcsin x = \arctan\frac{x}{\sqrt{1-x^2}}$.</summary>
    public static Rational Asin(Rational x, int digits = DefaultDigits)
    {
        if (Rational.Abs(x) > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "arcsin requires |x| ≤ 1.");
        }

        if (x.IsZero)
        {
            return Rational.Zero;
        }

        if (Rational.Abs(x).IsOne)
        {
            return Round(x.Sign() * Pi(digits + 2) / 2, digits);
        }

        return Round(Atan(x / Sqrt(1 - x * x, digits + 10), digits + 2), digits);
    }

    /// <summary>Arc cosine $\arccos x = \frac{\pi}{2} - \arcsin x$ for $|x| \le 1$; exact for $x = 1$.</summary>
    public static Rational Acos(Rational x, int digits = DefaultDigits)
    {
        if (x.IsOne)
        {
            return Rational.Zero;
        }

        return Round(Pi(digits + 2) / 2 - Asin(x, digits + 2), digits);
    }

    #endregion

    #region Lambert W

    /// <summary>
    /// Principal branch $W_0$ of the Lambert $W$ function: the solution $w \ge -1$ of $w e^w = x$ for $x \ge -1/e$.
    /// </summary>
    /// <remarks>
    /// Halley's iteration on $w e^w = x$, or Newton's iteration on $w + \ln w = \ln x$ for $x \gt 3$. An argument within
    /// $10^{-(2d+5)}$ of $-1/e$ (relative to $e x + 1$) counts as $-1/e$, where $W = -1$: a rounded $-e^{-1}$ stays in the domain.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">$x \lt -1/e$.</exception>
    public static Rational LambertW(Rational x, int digits = DefaultDigits) => Lambert(x, digits, lower: false, clamp: false);

    /// <summary>
    /// Lower real branch $W_{-1}$ of the Lambert $W$ function: the solution $w \le -1$ of $w e^w = x$ for $-1/e \le x \lt 0$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">$x \lt -1/e$ or $x \ge 0$.</exception>
    public static Rational LambertWm1(Rational x, int digits = DefaultDigits) => Lambert(x, digits, lower: true, clamp: false);

    // clamp: an argument below -1/e counts as -1/e (lower ends of enclosures)
    internal static Rational Lambert(Rational x, int digits, bool lower, bool clamp)
    {
        _ = Bits(digits);
        if (lower && !x.IsNegative)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "lambertwm requires -1/e <= x < 0.");
        }

        if (x.IsZero)
        {
            return Rational.Zero;
        }

        var quarter = new Rational(-1, 4);
        int work = Math.Min(MaxDigits, digits + 10);
        long zeros = Math.Max(0, (long)((x.Denominator.GetBitLength() - BigInteger.Abs(x.Numerator).GetBitLength()) * 0.30103));
        Rational w;
        if (x < quarter)
        {
            // the branch point has square-root behaviour: the distance to it needs twice the digits
            int twice = Math.Min(MaxDigits - 10, 2 * digits + 20);
            var g = E(twice + 5) * x + 1;
            var tolerance = new Rational(1, BigInteger.Pow(10, Math.Max(1, twice - 15)));
            if (g < -tolerance && !clamp)
            {
                throw new ArgumentOutOfRangeException(nameof(x), "The Lambert W function has real values only for x >= -1/e.");
            }

            if (g <= tolerance)
            {
                return -Rational.One;
            }

            work = twice;
            var p = Sqrt(RoundRelative(2 * g, 20), 20);
            w = -1 + (lower ? -p : p) - p * p / 3;
        }
        else if (lower || x > 3)
        {
            // w + ln|w| = ln|x|, well conditioned away from the branch point, also for tiny and huge |x|
            var magnitude = Rational.Abs(x);
            var target = Ln(magnitude, work);
            var start = Ln(magnitude, 20);
            w = start - Ln(Rational.Abs(start), 20);
            var stop = new Rational(1, BigInteger.Pow(10, work - 2));
            for (int i = 0; i < 200; i++)
            {
                var step = (w + Ln(Rational.Abs(w), work) - target) * w / (w + 1);
                w = Round(w - step, work);
                if (Rational.Abs(step) < stop)
                {
                    return RoundRelative(w, digits);
                }
            }

            throw new ArithmeticException("The iteration for the Lambert W function did not converge.");
        }
        else
        {
            if (zeros > digits + 5)
            {
                return RoundRelative(x, digits); // W(x) = x - x^2 + ...
            }

            work = (int)Math.Min(MaxDigits, work + zeros);
            w = Round(x / (1 + x), 20);
            if (w.IsZero)
            {
                w = x;
            }
        }

        // Halley on f(w) = w e^w - x
        var goal = new Rational(1, BigInteger.Pow(10, (int)Math.Min(MaxDigits, digits + 8 + zeros)));
        for (int i = 0; i < 500; i++)
        {
            var exp = Exp(w, work);
            var f = w * exp - x;
            if (f.IsZero)
            {
                return RoundRelative(w, digits);
            }

            var step = f / (exp * (w + 1) - (w + 2) * f / (2 * w + 2));
            step = RoundRelative(step, 20);
            w = Round(w - step, work);
            if (Rational.Abs(step) < goal)
            {
                return RoundRelative(w, digits);
            }
        }

        throw new ArithmeticException("The iteration for the Lambert W function did not converge.");
    }

    #endregion

    #region Hyperbolic functions

    /// <summary>Hyperbolic sine $\sinh x = \frac{e^x - e^{-x}}{2}$.</summary>
    public static Rational Sinh(Rational x, int digits = DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        // the large one of e^x and e^-x is computed: the small one may round to zero
        var e = Exp(Rational.Abs(x), digits + 4);
        var sinh = Round((IsNegligibleDecay(x, digits) ? e : e - e.Reciprocal()) / 2, digits);
        return x.IsNegative ? -sinh : sinh;
    }

    // e^-|x| < 2^-(Bits(digits) + 10): left out, it stays far below the guard bits of the result
    private static bool IsNegligibleDecay(Rational x, int digits)
        => Rational.Abs(x) > Bits(digits) + 12; // e > 2

    /// <summary>Hyperbolic cosine $\cosh x = \frac{e^x + e^{-x}}{2}$.</summary>
    public static Rational Cosh(Rational x, int digits = DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.One;
        }

        var e = Exp(Rational.Abs(x), digits + 4);
        return Round((IsNegligibleDecay(x, digits) ? e : e + e.Reciprocal()) / 2, digits);
    }

    /// <summary>Hyperbolic tangent $\tanh x = \frac{e^{2x} - 1}{e^{2x} + 1}$.</summary>
    public static Rational Tanh(Rational x, int digits = DefaultDigits)
    {
        if (x.IsZero)
        {
            return Rational.Zero;
        }

        // 1 - |tanh x| < 2 e^(-2|x|): a long argument needs no exponential of several thousand digits
        if (IsNegligibleDecay(2 * x, digits))
        {
            return x.IsNegative ? -Rational.One : Rational.One;
        }

        var e2 = Exp(2 * x, digits + 4);
        return Round((e2 - 1) / (e2 + 1), digits);
    }

    #endregion

    // x rounded to the given number of decimal places, without trailing zeros: the text of a value known to be approximate
    internal static string DecimalText(Rational x, int digits)
    {
        var scale = BigInteger.Pow(10, digits);
        var units = (BigInteger.Abs(x.Numerator) * scale * 2 + x.Denominator) / (x.Denominator * 2);
        // a value far below the last decimal place would read as 0 or lose its digits: six significant ones instead
        if (!x.IsZero && (units.IsZero || (digits >= 6 && units < 1000 && new Rational(units, scale) != Rational.Abs(x))))
        {
            return x.ToDouble().ToString("G6", System.Globalization.CultureInfo.InvariantCulture);
        }

        var whole = BigInteger.DivRem(units, scale, out var rest);
        var decimals = rest.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(digits, '0').TrimEnd('0');
        var text = decimals.Length == 0 ? whole.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{whole}.{decimals}");
        return x.IsNegative && !units.IsZero ? "-" + text : text;
    }

    /// <summary>Rounds <paramref name="x"/> to a dyadic rational with absolute error $\lt 10^{-d}$ (shortens huge denominators).</summary>
    public static Rational Round(Rational x, int digits = DefaultDigits)
    {
        int bits = Bits(digits);
        if (x.Denominator.GetBitLength() <= bits)
        {
            return x;
        }

        return FromFixed(ToFixed(x, bits), bits, bits);
    }

    /// <summary>
    /// <see cref="Round"/> with the digits counted like those of <see cref="Root"/>: decimal places, but relative to the size of
    /// <paramref name="x"/> below about $10^{-5}$, so that a tiny result is not rounded to 0.
    /// </summary>
    internal static Rational RoundRelative(Rational x, int digits)
    {
        var zeros = x.Denominator.GetBitLength() - BigInteger.Abs(x.Numerator).GetBitLength() - 1;
        return x.IsZero || zeros <= 16 ? Round(x, digits) : Round(x, checked(digits + (int)(zeros * 0.30103) + 1));
    }

    private static int Sign(this Rational x) => x.Numerator.Sign;
}
