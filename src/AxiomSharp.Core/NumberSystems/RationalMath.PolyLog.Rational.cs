using System.Numerics;

namespace AxiomSharp.Core.NumberSystems;

public static partial class RationalMath
{
    private const int MaxFractionalPolyLog = 100;
    private const int MaxReflectedModulus = 1000;
    private const int MaxFractionalPolyLogDigits = 1000;
    private const int MaxChebyshevDegree = 4000;

    /// <summary>
    /// The polylogarithm $\operatorname{Li}_s(x) = \sum_{k\ge1} x^k/k^s$ of rational order $s$ for real $x$, to
    /// <paramref name="digits"/> decimal places. Integer orders are those of <see cref="PolyLog(int, Rational, int)"/>.
    /// </summary>
    /// <remarks>
    /// <para>A non-integer $s \gt 0$ takes $-1000 \le x \le 1$ ($x = 1$ needs $s \gt 1$), continued analytically below $-1$; a negative
    /// $s$ takes $|x| \le \frac34$. For $|x| \le \frac12$ (and $s \lt 0$) the series is summed until its geometric tail bound is small.
    /// For $x \lt -\frac12$, $\operatorname{Li}_s(-M) = -M\sum_{k\ge0} (-1)^k a_k$ with the moments
    /// $a_k = \dfrac{M^k}{(k+1)^s} = \int_0^M t^k\,d\mu(t)$ of a positive measure, so that the sum is $\int_0^M \frac{d\mu(t)}{1+t}$.
    /// With $P(t) = T_n(1 - 2t/M)$ and the Chebyshev polynomial $T_n$, the weights of
    /// $Q(t) = \frac{P(-1) - P(t)}{1+t} = \sum_{k \lt n} c_k t^k$ give $\frac1{P(-1)}\sum_k c_k a_k$ with an error of at most
    /// $1/T_n(1 + 2/M)$ times the sum, which is at most $1$.</para>
    /// <para>The degree $n$ grows like the number of digits times $\sqrt M$ and is limited to 4000 (about 1500 digits at $M = 1$,
    /// 100 digits at $M = 1000$).</para>
    /// <para>For $x \gt \frac12$ the duplication formula $\operatorname{Li}_s(x) = 2^{1-s}\operatorname{Li}_s(x^2) - \operatorname{Li}_s(-x)$
    /// is applied until the argument is at most $\frac12$; $x = 1$ is $\zeta(s) = \operatorname{Li}_s(-1)/(2^{1-s} - 1)$.</para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">$x \gt 1$ or $x = 1$ with $s \le 1$.</exception>
    /// <exception cref="NotSupportedException">The argument, order or number of digits is outside the ranges above.</exception>
    public static Rational PolyLog(Rational s, Rational x, int digits = DefaultDigits)
    {
        if (s.IsInteger)
        {
            return PolyLog(checked((int)s.Numerator), x, digits);
        }

        _ = Bits(digits);
        if (x > 1 || (x.IsOne && s < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(x), "polylog has real values only for x <= 1 (x < 1 for orders below 1).");
        }

        if (x.IsZero)
        {
            return Rational.Zero;
        }

        if (Rational.Abs(s) > MaxFractionalPolyLog || s.Denominator > MaxFractionalPolyLog || digits > MaxFractionalPolyLogDigits
            || x < -MaxReflectedModulus || (s.IsNegative && Rational.Abs(x) > new Rational(3, 4)))
        {
            throw new NotSupportedException(
                "polylog of non-integer order needs |s| <= 100 with a denominator up to 100, at most 1000 digits, x >= -1000, and |x| <= 3/4 for s < 0.");
        }

        var half = new Rational(1, 2);
        if (s.IsNegative || Rational.Abs(x) <= half)
        {
            return Round(FractionalSeries(s, x, digits + 5), digits);
        }

        if (x.IsNegative)
        {
            return Round(FractionalReflected(s, -x, digits + 5), digits);
        }

        if (x.IsOne)
        {
            // 1 - s is near 0 when s is near 1, but |1 - s| >= 1/100 here
            var factor = Pow(2, 1 - s, digits + 15) - 1;
            return Round(FractionalReflected(s, Rational.One, digits + 10) / factor, digits);
        }

        // near 1 the duplication is repeated about log2(1/(1 - x)) times
        var squarings = 0;
        for (var y = x; y > half; y = RoundRelative(y * y, digits + 40))
        {
            if (++squarings > 64)
            {
                throw new NotSupportedException("polylog of non-integer order needs 1 - x >= 2^-60 for x < 1.");
            }
        }

        // the factors 2^(j(1-s)) grow for s < 1 and x^(2^j) is squared repeatedly; both cost digits
        var work = digits + (int)(squarings * Math.Max(0.0, 1 - s.ToDouble()) * 0.31) + (int)(squarings * 0.31) + 15;
        var sum = Rational.Zero;
        var scale = Rational.One;
        var power = x;
        var doubling = Pow(2, 1 - s, work + 10);
        for (int j = 0; j < squarings; j++)
        {
            sum -= scale * (power <= half ? FractionalSeries(s, -power, work) : FractionalReflected(s, power, work));
            scale = RoundRelative(scale * doubling, work + 10);
            power = RoundRelative(power * power, work + 20);
        }

        return Round(sum + scale * FractionalSeries(s, power, work), digits);
    }

    // the defining series for |x| <= 3/4; the ratio of consecutive terms is at most r = |x| max(1, (1 + 1/k)^(-s))
    private static Rational FractionalSeries(Rational s, Rational x, int work)
    {
        var tolerance = new Rational(1, BigInteger.Pow(10, work + 1));
        var size = Rational.Abs(x);
        var sum = Rational.Zero;
        var power = Rational.One;
        var exponent = Math.Max(0.0, -s.ToDouble());
        for (int k = 1; ; k++)
        {
            power = RoundRelative(power * x, work + 40);
            // k^(-s) <= k^100: relative to x^k the extra digits cover its size
            var extra = (int)(exponent * Math.Log10(k)) + 2;
            var term = power * Pow(k, -s, work + extra + 5);
            sum += Round(term, work + 5);
            var ratio = size.ToDouble() * Math.Pow(1 + (1.0 / k), exponent) * 1.0001;
            if (ratio < 0.9 && Rational.Abs(term) * new Rational((long)Math.Ceiling(ratio / (1 - ratio) * 1000) + 1, 1000) < tolerance)
            {
                return Round(sum, work);
            }
        }
    }

    // Li_s(-m) for s > 0 and 0 < m <= 1000, by the Chebyshev weights described above
    private static Rational FractionalReflected(Rational s, Rational m, int work)
    {
        var x0 = 1 + (2 / m).ToDouble();
        var n = (int)Math.Ceiling(((work + 2) * Math.Log(10) + Math.Log(2 * Math.Max(1, m.ToDouble()))) / Math.Acosh(x0)) + 1;

        if (n > MaxChebyshevDegree)
        {
            throw new NotSupportedException("polylog of non-integer order: digits times sqrt(|x|) is too large.");
        }

        // p_k M^k for T_n(1 - 2t/M) = sum p_k t^k: (-4)^k n/(n+k) binomial(n+k, 2k)
        var scaled = new BigInteger[n + 1];
        scaled[0] = BigInteger.One;
        var binomial = BigInteger.One;                                   // n/(n+k) binomial(n+k, 2k) 4^k
        for (int k = 1; k <= n; k++)
        {
            binomial = binomial * 4 * (n + k - 1) * (n - k + 1) / ((2 * k - 1) * (2 * k));
            scaled[k] = (k & 1) == 0 ? binomial : -binomial;
        }

        // d = P(-1) = sum p_k (-1)^k
        var d = Rational.Zero;
        var inverse = m.Reciprocal();
        for (int k = n; k >= 0; k--)
        {
            d = (d * -inverse) + new Rational(scaled[k]);
        }

        // c_0 = d - p_0, c_k = -p_k - c_{k-1}; b_k = c_k M^k
        var b = new Rational[n];
        b[0] = d - 1;
        var mk = Rational.One;
        for (int k = 1; k < n; k++)
        {
            mk *= m;
            b[k] = -new Rational(scaled[k]) - (b[k - 1] * m);
        }

        var sum = Rational.Zero;
        for (int k = 0; k < n; k++)
        {
            var weight = b[k] / d;
            var magnitude = (int)Math.Max(0, (weight.Numerator.GetBitLength() - weight.Denominator.GetBitLength()) * 0.30103 + 1);
            var moment = Pow(k + 1, -s, work + magnitude + (int)Math.Log10(n) + 5);
            sum += Round(weight * moment, work + (int)Math.Log10(n) + 5);
        }

        return Round(-m * sum, work);
    }
}
