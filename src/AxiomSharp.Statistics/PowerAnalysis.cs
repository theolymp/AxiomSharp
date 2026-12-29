using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>
/// Power and sample size of tests. Effects are standardised: $d = (\mu_1 - \mu_0)/\sigma$. The z and t results are computed to
/// <c>digits</c> decimal places; the binomial results are exact.
/// </summary>
public static class PowerAnalysis
{
    /// <summary>The largest <c>digits</c>.</summary>
    public const int MaxDigits = 100;

    /// <summary>The largest sample size that is searched.</summary>
    public const int MaxSampleSize = 1_000_000;

    /// <summary>The largest sample size of the exact binomial methods.</summary>
    public const int MaxBinomialSize = 2000;

    /// <summary>The largest $|d| \sqrt{n}$ (for two groups $|d|\sqrt{n/2}$) of <see cref="TTest"/>.</summary>
    public const int MaxNoncentrality = 20;

    /// <summary>
    /// The power of the z-test of a mean with known standard deviation: $\Phi(d\sqrt n - z_{1-\alpha})$, and for a two-sided test
    /// $\Phi(d\sqrt n - z_{1-\alpha/2}) + \Phi(-d\sqrt n - z_{1-\alpha/2})$.
    /// </summary>
    public static Rational ZTest(Rational effect, int n, Rational alpha, Alternative alternative = Alternative.TwoSided, int digits = 20)
    {
        Check(n, alpha, digits);
        return RationalMath.Round(ZPower(effect, n, alpha, alternative, digits), digits);
    }

    // not rounded; the absolute error is below 10^-digits
    private static Rational ZPower(Rational effect, int n, Rational alpha, Alternative alternative, int digits)
    {
        int work = Math.Max(digits, Magnitude(alpha)) + 15;
        var shift = effect * RationalMath.Sqrt(n, work);
        if (alternative == Alternative.Less)
        {
            shift = -shift;
        }

        var z = CriticalZ(alternative == Alternative.TwoSided ? alpha / 2 : alpha, work);
        var power = Phi(shift - z, work);
        if (alternative == Alternative.TwoSided)
        {
            power += Phi(-shift - z, work);
        }

        return power;
    }

    /// <summary>
    /// The power of the t-test from the noncentral t distribution: one sample or paired with $n - 1$ degrees of freedom and
    /// noncentrality $d\sqrt n$, or two independent groups of $n$ each with $2n-2$ degrees of freedom and $d\sqrt{n/2}$.
    /// </summary>
    public static Rational TTest(Rational effect, int n, Rational alpha, Alternative alternative = Alternative.TwoSided,
        bool twoSample = false, int digits = 20)
    {
        Check(n, alpha, digits);
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 2);
        return RationalMath.Round(TPower(effect, n, alpha, alternative, twoSample, digits), digits);
    }

    private static Rational TPower(Rational effect, int n, Rational alpha, Alternative alternative, bool twoSample, int digits)
    {
        int work = Math.Max(digits, Magnitude(alpha)) + 15;
        int nu = twoSample ? 2 * n - 2 : n - 1;
        var delta = effect * RationalMath.Sqrt(twoSample ? new Rational(n, 2) : n, work);
        if (Rational.Abs(delta) > MaxNoncentrality)
        {
            throw new ArgumentOutOfRangeException(nameof(effect), effect, $"The noncentrality must be at most {MaxNoncentrality}.");
        }

        if (alternative == Alternative.Less)
        {
            delta = -delta;
        }

        var critical = Critical(nu, alpha, alternative, work);
        var power = 1 - NoncentralT(critical, nu, delta, work);
        if (alternative == Alternative.TwoSided)
        {
            power += 1 - NoncentralT(critical, nu, -delta, work);
        }

        return power;
    }

    private static Rational Critical(int nu, Rational alpha, Alternative alternative, int digits)
        => new StudentTDistribution(nu).Quantile(1 - (alternative == Alternative.TwoSided ? alpha / 2 : alpha),
            EvaluationContext.Empty.WithDigits(digits));

    // Z + delta > delta - a and sqrt(V / nu) < (delta - a) / c give T > c, and Z and V are independent:
    // P(T > c) >= Phi(a) P(V < nu ((delta - a) / c)^2) with V chi-square, for 0 <= a <= delta
    private static bool BoundReaches(Rational effect, int n, Rational power, Rational alpha, Alternative alternative, bool twoSample, int digits)
    {
        int work = Math.Max(digits, Magnitude(alpha)) + 15;
        int nu = twoSample ? 2 * n - 2 : n - 1;
        var delta = Rational.Abs(effect) * RationalMath.Sqrt(twoSample ? new Rational(n, 2) : n, work);
        var root = RationalMath.Sqrt(5 * digits, work);
        var a = delta / 2 < root ? delta / 2 : root;
        var critical = Critical(nu, alpha, alternative, work);
        var ratio = (delta - a) / critical;
        // a smaller argument keeps the bound valid
        var t = RationalMath.Round(nu * ratio * ratio, work);
        t = t > 4 * nu + 10 * digits ? 4 * nu + 10 * digits : t;
        var bound = Phi(a, work) * SpecialFunctions.RegularizedGammaP(new Rational(nu, 2), t / 2, work);
        return bound - new Rational(1, BigInteger.Pow(10, digits - 5)) >= power;
    }

    /// <summary>The smallest $n$ with <see cref="ZTest"/> power at least <paramref name="power"/>.</summary>
    public static int ZTestSampleSize(Rational effect, Rational power, Rational alpha, Alternative alternative = Alternative.TwoSided)
    {
        CheckTarget(effect, power, alpha, alternative);
        int digits = Needed(power, alpha);
        return Smallest(1, MaxSampleSize, n => ZPower(effect, n, alpha, alternative, digits) >= power)
            ?? throw new InvalidOperationException($"More than {MaxSampleSize} observations would be needed.");
    }

    /// <summary>The smallest $n$ (per group if <paramref name="twoSample"/>) with <see cref="TTest"/> power at least <paramref name="power"/>.</summary>
    public static int TTestSampleSize(Rational effect, Rational power, Rational alpha, Alternative alternative = Alternative.TwoSided,
        bool twoSample = false)
    {
        CheckTarget(effect, power, alpha, alternative);
        int digits = Needed(power, alpha);
        // the largest n with a noncentrality that the series accepts
        var limit = Rational.Floor(MaxNoncentrality * MaxNoncentrality * (twoSample ? 2 : 1) / (effect * effect));
        int last = limit > MaxSampleSize ? MaxSampleSize : (int)limit.Numerator;
        if (Smallest(2, last, n => TPower(effect, n, alpha, alternative, twoSample, digits) >= power) is { } size)
        {
            return size;
        }

        if (last == MaxSampleSize)
        {
            throw new InvalidOperationException($"More than {MaxSampleSize} observations would be needed.");
        }

        // beyond the limit only a lower bound of the power is available; it decides the first size after the limit
        int next = Math.Max(2, last + 1);
        return BoundReaches(effect, next, power, alpha, alternative, twoSample, digits)
            ? next
            : throw new InvalidOperationException(
                $"The sample size cannot be decided: from {next} observations the noncentrality exceeds {MaxNoncentrality}, "
                + "where only a lower bound of the power is available, and it does not reach the target.");
    }

    /// <summary>
    /// The exact power of the binomial test of $H_0: p = p_0$ when the success probability is $p_1$. The rejection region is the
    /// largest tail with probability at most $\alpha$ under $H_0$ (two-sided: each tail at most $\alpha/2$).
    /// </summary>
    public static Rational BinomialTest(Rational p0, Rational p1, int n, Rational alpha, Alternative alternative = Alternative.TwoSided)
    {
        Check(n, alpha, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(n, MaxBinomialSize);
        CheckProportion(p0, nameof(p0));
        CheckProportion(p1, nameof(p1));
        var tail = alternative == Alternative.TwoSided ? alpha / 2 : alpha;
        var power = Rational.Zero;
        if (alternative != Alternative.Less)
        {
            power += UpperTail(p0, p1, n, tail);
        }

        if (alternative != Alternative.Greater)
        {
            power += UpperTail(1 - p0, 1 - p1, n, tail);
        }

        return power;
    }

    /// <summary>
    /// The smallest $n$ whose exact binomial test has at least the given power. The exact power is not monotone in $n$, so some
    /// larger sizes can fall slightly below the target again.
    /// </summary>
    public static int BinomialTestSampleSize(Rational p0, Rational p1, Rational power, Rational alpha, Alternative alternative = Alternative.TwoSided)
    {
        CheckTarget(p1 - p0, power, alpha, alternative);
        for (int n = 1; n <= MaxBinomialSize; n++)
        {
            if (BinomialTest(p0, p1, n, alpha, alternative) >= power)
            {
                return n;
            }
        }

        throw new InvalidOperationException($"More than {MaxBinomialSize} observations would be needed.");
    }

    /// <summary>
    /// The size of each of two groups for comparing proportions with the usual normal approximation,
    /// $n = \left\lceil \left(z_{1-\alpha/2}\sqrt{2\bar p(1-\bar p)} + z_{1-\beta}\sqrt{p_1(1-p_1) + p_2(1-p_2)}\right)^2 / (p_1-p_2)^2 \right\rceil$
    /// with $\bar p = (p_1+p_2)/2$ (one-sided: $z_{1-\alpha}$). An approximation, not an exact power statement.
    /// </summary>
    public static int TwoProportionsSampleSizeNormalApproximation(Rational p1, Rational p2, Rational power, Rational alpha,
        Alternative alternative = Alternative.TwoSided)
    {
        CheckProportion(p1, nameof(p1));
        CheckProportion(p2, nameof(p2));
        CheckTarget(p1 - p2, power, alpha, alternative);
        int work = Needed(power, alpha) + 20;
        var mean = (p1 + p2) / 2;
        var root = CriticalZ(alternative == Alternative.TwoSided ? alpha / 2 : alpha, work) * RationalMath.Sqrt(2 * mean * (1 - mean), work)
            + CriticalZ(1 - power, work) * RationalMath.Sqrt(p1 * (1 - p1) + p2 * (1 - p2), work);
        var n = root.IsPositive ? Rational.Ceiling(RationalMath.Round(root * root / ((p1 - p2) * (p1 - p2)), 25)) : Rational.One;
        return n > MaxSampleSize
            ? throw new InvalidOperationException($"More than {MaxSampleSize} observations per group would be needed.")
            : (int)n.Numerator;
    }

    private static Rational UpperTail(Rational p0, Rational p1, int n, Rational alpha)
    {
        // probabilities times the common denominators, from k = n downwards
        BigInteger a = p0.Numerator, b = p0.Denominator - a, c = p1.Numerator, d = p1.Denominator - c;
        var scale0 = BigInteger.Pow(p0.Denominator, n);
        BigInteger term0 = BigInteger.Pow(a, n), term1 = BigInteger.Pow(c, n), sum0 = 0, sum1 = 0;
        for (int k = n; k >= 0; k--)
        {
            sum0 += term0;
            if (sum0 * alpha.Denominator > scale0 * alpha.Numerator)
            {
                break;
            }

            sum1 += term1;
            if (k > 0)
            {
                term0 = term0 * k * b / ((n - k + 1) * a);
                term1 = term1 * k * d / ((n - k + 1) * c);
            }
        }

        return new Rational(sum1, BigInteger.Pow(p1.Denominator, n));
    }

    // P(T <= t) for the noncentral t distribution, t >= 0: Phi(-delta) + 1/2 sum (p_j I_x(j+1/2, nu/2) + q_j I_x(j+1, nu/2))
    private static Rational NoncentralT(Rational t, int nu, Rational delta, int digits)
    {
        // e^{-lambda} is as small as 10^{-87}: the sum runs with that many extra places
        int work = digits + 100;
        var lambda = delta * delta / 2;
        var x = RationalMath.Round(t * t / (t * t + nu), work);
        var b = new Rational(nu, 2);
        var half = new Rational(1, 2);
        var tail = RationalMath.Pow(1 - x, b, work);
        var even = SpecialFunctions.RegularizedBeta(x, half, b, digits + 10);
        var odd = 1 - tail;
        // g(a) = x^a (1-x)^b / (a B(a, b)) = I_x(a, b) - I_x(a+1, b)
        var evenStep = RationalMath.Round(RationalMath.Sqrt(x, work) * tail / (half * SpecialFunctions.Beta(half, b, digits + 10)), work);
        var oddStep = RationalMath.Round(x * tail * b, work);
        var p = SpecialFunctions.ExpRelative(-lambda, digits + 10);
        // q_0 = delta e^{-lambda} / (sqrt 2 Gamma(3/2)) = delta e^{-lambda} sqrt(2/pi)
        var q = RationalMath.Round(delta * p * RationalMath.Sqrt(2 / RationalMath.Pi(work), work), work);
        p = RationalMath.Round(p, work);
        var sum = Rational.Zero;
        var negligible = new Rational(1, BigInteger.Pow(10, digits + 3));
        for (int j = 0; j <= 2000; j++)
        {
            sum += p * even + q * odd;
            // the remaining terms are at most (1 + |delta|) times the Poisson tail
            if (j + 2 > 2 * lambda && p * (1 + Rational.Abs(delta)) <= negligible)
            {
                return Phi(-delta, digits) + RationalMath.Round(sum, digits + 5) / 2;
            }

            even = RationalMath.Round(even - evenStep, work);
            odd = RationalMath.Round(odd - oddStep, work);
            var a = j + half;
            evenStep = RationalMath.Round(evenStep * x * (a + b) / (a + 1), work);
            oddStep = RationalMath.Round(oddStep * x * (j + 1 + b) / (j + 2), work);
            p = RationalMath.Round(p * lambda / (j + 1), work);
            q = RationalMath.Round(q * lambda / (j + new Rational(3, 2)), work);
        }

        throw new InvalidOperationException("The series of the noncentral t distribution did not converge.");
    }

    private static Rational Phi(Rational x, int digits)
        => SpecialFunctions.Erfc(-x / RationalMath.Sqrt(2, digits + 5), digits) / 2;

    // z with P(Z > z) = tail
    private static Rational CriticalZ(Rational tail, int digits)
        => new NormalDistribution(0, 1).Quantile(1 - tail, EvaluationContext.Empty.WithDigits(digits));

    // the smallest n in [first, last] that reaches the target, or null
    private static int? Smallest(int first, int last, Func<int, bool> reaches)
    {
        if (last < first)
        {
            return null;
        }

        if (reaches(first))
        {
            return first;
        }

        int low = first, high = first;
        do
        {
            if (high >= last)
            {
                return null;
            }

            low = high;
            high = Math.Min(2 * high, last);
        }
        while (!reaches(high));

        while (high - low > 1)
        {
            int middle = low + (high - low) / 2;
            if (reaches(middle))
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        return high;
    }

    // the smallest k >= 0 with p >= 10^-k, for p > 0 (possibly one more)
    private static int Magnitude(Rational p)
        => p >= 1 ? 0 : (p.Denominator / p.Numerator).ToString(System.Globalization.CultureInfo.InvariantCulture).Length;

    // the decimal places that separate a power from the target
    private static int Needed(Rational power, Rational alpha)
    {
        int digits = Math.Max(Math.Max(Magnitude(power), Magnitude(1 - power)), Magnitude(alpha)) + 20;
        return digits <= 3 * MaxDigits
            ? digits
            : throw new ArgumentOutOfRangeException(nameof(power), power, "The level or the power is too close to 0 or 1.");
    }

    private static void Check(int n, Rational alpha, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(n, MaxSampleSize);
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
        if (!alpha.IsPositive || alpha >= new Rational(1, 2))
        {
            throw new ArgumentOutOfRangeException(nameof(alpha), alpha, "The level must lie in (0, 1/2).");
        }
    }

    private static void CheckProportion(Rational p, string name)
    {
        if (!p.IsPositive || p >= 1)
        {
            throw new ArgumentOutOfRangeException(name, p, "The proportion must lie in (0, 1).");
        }
    }

    private static void CheckTarget(Rational effect, Rational power, Rational alpha, Alternative alternative)
    {
        Check(1, alpha, 1);
        if (power <= alpha || power >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(power), power, "The power must lie between the level and 1.");
        }

        if (effect.IsZero || (alternative == Alternative.Greater && effect.IsNegative) || (alternative == Alternative.Less && effect.IsPositive))
        {
            throw new ArgumentException("The effect must be non-zero and point towards the alternative.", nameof(effect));
        }
    }
}
