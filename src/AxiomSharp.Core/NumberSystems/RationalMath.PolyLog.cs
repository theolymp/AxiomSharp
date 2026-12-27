using System.Numerics;

namespace AxiomSharp.Core.NumberSystems;

public static partial class RationalMath
{
    private const int MaxPolyLogOrder = 1000;

    /// <summary>
    /// The polylogarithm $\operatorname{Li}_s(x) = \sum_{k\ge1} x^k/k^s$ of integer order $s$ for real $x \le 1$ (and $x \lt 1$ for $s \le 1$),
    /// continued analytically below $-1$, to <paramref name="digits"/> decimal places.
    /// </summary>
    /// <remarks>
    /// $s \le 1$ is elementary: $\operatorname{Li}_1(x) = -\ln(1-x)$, $\operatorname{Li}_0(x) = x/(1-x)$ and rational functions below.
    /// For $s \ge 2$ the series is summed directly for $-\frac12 \le x \le \frac34$; close to $1$ it is expanded in $\mu = \ln x$,
    /// $\operatorname{Li}_s(e^\mu) = \sum_{k \ne s-1}\zeta(s-k)\frac{\mu^k}{k!} + \frac{\mu^{s-1}}{(s-1)!}\bigl(H_{s-1} - \ln(-\mu)\bigr)$;
    /// $x \lt -\frac12$ uses $\operatorname{Li}_s(x) = 2^{1-s}\operatorname{Li}_s(x^2) - \operatorname{Li}_s(-x)$ and $x \lt -1$ the inversion
    /// $\operatorname{Li}_s(-e^L) + (-1)^s\operatorname{Li}_s(-e^{-L}) = -\frac{L^s}{s!} - 2\sum_{1 \le k \le s/2}\eta(2k)\frac{L^{s-2k}}{(s-2k)!}$.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">$x \gt 1$ (no real value), $x = 1$ with $s \le 1$ (pole), or $|s| \gt 1000$.</exception>
    public static Rational PolyLog(int s, Rational x, int digits = DefaultDigits)
    {
        _ = Bits(digits);
        if (s is < -MaxPolyLogOrder or > MaxPolyLogOrder)
        {
            throw new ArgumentOutOfRangeException(nameof(s), "polylog is evaluated for orders up to 1000 in modulus.");
        }

        if (x > 1 || (x.IsOne && s <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(x), "polylog has real values only for x <= 1 (x < 1 for orders below 2).");
        }

        if (x.IsZero)
        {
            return Rational.Zero;
        }

        if (s == 1)
        {
            return -Ln(1 - x, digits);
        }

        if (s <= 0)
        {
            return Round(PolyLogRational(-s, x), digits);
        }

        // the inversion formula has powers of ln(-x): their size costs that many digits
        long growth = 0;
        if (x < -1)
        {
            double l = (x.Numerator.GetBitLength() - x.Denominator.GetBitLength() + 1) * 0.6931471805599453;
            double term = 0, largest = 0;
            for (int k = 1; k <= s; k++)
            {
                term += Math.Log10(l / k);
                largest = Math.Max(largest, term);
            }

            growth = (long)largest + 1;
        }

        int work = (int)Math.Min(MaxDigits - 1, digits + growth + 10);
        return Round(PolyLogCore(s, x, work), digits);
    }

    /// <summary>$\operatorname{Li}_{-n}(x)$, $n \ge 0$: $\bigl(x\frac{d}{dx}\bigr)^n \frac{x}{1-x} = \frac{x\,A_n(x)}{(1-x)^{n+1}}$ with the Eulerian polynomials $A_n$.</summary>
    private static Rational PolyLogRational(int n, Rational x)
    {
        var row = EulerianNumbers(n);
        var value = Rational.Zero;
        for (int m = row.Length - 1; m >= 0; m--)
        {
            value = value * x + row[m];
        }

        return x * value / Rational.Pow(1 - x, n + 1);
    }

    // A(n, m) = (m + 1) A(n-1, m) + (n - m) A(n-1, m-1)
    internal static BigInteger[] EulerianNumbers(int n)
    {
        BigInteger[] row = [BigInteger.One];
        for (int i = 2; i <= n; i++)
        {
            var next = new BigInteger[i];
            for (int m = 0; m < i; m++)
            {
                next[m] = (m < row.Length ? (m + 1) * row[m] : 0) + (m > 0 ? (i - m) * row[m - 1] : 0);
            }

            row = next;
        }

        return row;
    }

    private static Rational PolyLogCore(int s, Rational x, int work)
    {
        if (x < -1)
        {
            var l = Ln(-x, work);
            var sum = RoundRelative(Rational.Pow(l, s) / Factorial(s), work + 5);
            for (int k = 1; 2 * k <= s; k++)
            {
                sum += 2 * Eta(2 * k, work) * RoundRelative(Rational.Pow(l, s - 2 * k) / Factorial(s - 2 * k), work + 5);
            }

            var reflected = PolyLogCore(s, x.Reciprocal(), work);
            return Round(-sum - (s % 2 == 0 ? reflected : -reflected), work);
        }

        if (x.IsOne)
        {
            return ZetaInteger(s, work);
        }

        if (x < new Rational(-1, 2))
        {
            return Round(PolyLogCore(s, x * x, work) / BigInteger.Pow(2, s - 1) - PolyLogCore(s, -x, work), work);
        }

        return x <= new Rational(3, 4) ? PolyLogSeries(s, x, work) : PolyLogNearOne(s, x, work);
    }

    // direct series in binary fixed point, |x| <= 3/4
    private static Rational PolyLogSeries(int s, Rational x, int work)
    {
        int bits = (int)(work * 3.33) + 32;
        var one = BigInteger.One << bits;
        var fixedX = x.Numerator * one / x.Denominator;
        var power = fixedX;
        var sum = BigInteger.Zero;
        for (int k = 1; !power.IsZero; k++)
        {
            var term = power / BigInteger.Pow(k, s);
            if (term.IsZero)
            {
                break;                              // every later term is smaller
            }

            sum += term;
            power = power * fixedX / one;
        }

        return Round(new Rational(sum, one), work);
    }

    private static Rational PolyLogNearOne(int s, Rational x, int work)
    {
        // ln x must keep relative accuracy next to 1
        var gap = 1 - x;
        long zeros = Math.Max(0, (long)((gap.Denominator.GetBitLength() - gap.Numerator.GetBitLength()) * 0.30103));
        if (zeros > work)
        {
            return ZetaInteger(s, work);            // Li_s(x) - ζ(s) = O((1-x) ln(1-x)) is below the accuracy
        }

        int inner = (int)Math.Min(MaxDigits - 1, work + zeros + 5);
        var mu = Ln(x, inner);
        var tolerance = new Rational(BigInteger.One, BigInteger.Pow(10, work + 3));
        var bernoulli = new List<Rational>();
        var power = Rational.One;                    // μ^k/k!
        var sum = Rational.Zero;
        for (int k = 0; ; k++)
        {
            if (k == s - 1)
            {
                var harmonic = Rational.Zero;
                for (int i = 1; i < s; i++)
                {
                    harmonic += new Rational(1, i);
                }

                sum += power * (harmonic - Ln(-mu, inner));
            }
            else if (k <= s)
            {
                sum += power * (k == s ? new Rational(-1, 2) : ZetaInteger(s - k, inner));
            }
            else
            {
                int n = k - s;                       // ζ(-n) = -B_{n+1}/(n+1), zero for even n
                if (n % 2 == 1)
                {
                    int half = (n + 1) / 2;
                    if (half > bernoulli.Count)
                    {
                        bernoulli = EvenBernoulli(2 * half + 16);
                    }

                    var term = power * -bernoulli[half - 1] / (n + 1);
                    sum += term;
                    if (Rational.Abs(term) < tolerance)
                    {
                        break;
                    }
                }
            }

            sum = Round(sum, inner);
            power = Round(power * mu / (k + 1), inner);
            if (power.IsZero && k > s)
            {
                break;
            }
        }

        return Round(sum, work);
    }

    // B_2, B_4, ..., B_2n from the tangent numbers: B_2k = (-1)^(k-1) 2k T_k / (4^k (4^k - 1))
    internal static List<Rational> EvenBernoulli(int n)
    {
        var t = new BigInteger[n + 1];
        t[1] = 1;
        for (int k = 2; k <= n; k++)
        {
            t[k] = (k - 1) * t[k - 1];
        }

        for (int k = 2; k <= n; k++)
        {
            for (int j = k; j <= n; j++)
            {
                t[j] = (j - k) * t[j - 1] + (j - k + 2) * t[j];
            }
        }

        var result = new List<Rational>(n);
        for (int k = 1; k <= n; k++)
        {
            var four = BigInteger.One << (2 * k);
            result.Add(new Rational((k % 2 == 1 ? 2 : -2) * k * t[k], four * (four - 1)));
        }

        return result;
    }

    // η(s) = Σ (-1)^k/(k+1)^s for s >= 1 by the Chebyshev acceleration of alternating series: error below 3/(3+√8)^n
    private static Rational Eta(int s, int work)
    {
        int n = (int)(work * 1.31) + 4;
        var d = new BigInteger[n + 1];
        var term = BigInteger.One;
        var total = BigInteger.One;
        d[0] = total;
        for (int i = 0; i < n; i++)
        {
            term = term * 4 * (n + i) * (n - i) / ((2 * i + 1) * (2 * i + 2));
            total += term;
            d[i + 1] = total;
        }

        var one = BigInteger.One << ((int)(work * 3.33) + 32);
        var sum = BigInteger.Zero;
        for (int k = 0; k < n; k++)
        {
            var value = (d[n] - d[k]) * one / BigInteger.Pow(k + 1, s);
            sum += k % 2 == 0 ? value : -value;
        }

        return Round(new Rational(sum, d[n] * one), work);
    }

    // ζ(s) = η(s)/(1 - 2^(1-s)), s >= 2
    internal static Rational ZetaInteger(int s, int work)
    {
        var half = BigInteger.One << (s - 1);
        return Round(Eta(s, work + 2) * new Rational(half, half - 1), work);
    }

    private static BigInteger Factorial(int n)
    {
        var f = BigInteger.One;
        for (int i = 2; i <= n; i++)
        {
            f *= i;
        }

        return f;
    }
}
