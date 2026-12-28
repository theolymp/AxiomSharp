using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>Small exact counting helpers of the distributions.</summary>
internal static class Counting
{
    public static BigInteger Choose(long n, long k)
    {
        if (k < 0 || k > n)
        {
            return BigInteger.Zero;
        }

        k = Math.Min(k, n - k);
        BigInteger result = BigInteger.One;
        for (long i = 1; i <= k; i++)
        {
            result = result * (n - k + i) / i;
        }

        return result;
    }

    public static BigInteger Factorial(int n)
    {
        BigInteger result = BigInteger.One;
        for (int i = 2; i <= n; i++)
        {
            result *= i;
        }

        return result;
    }

    public static Rational Pow(Rational x, int n)
    {
        if (x.IsZero)
        {
            return n == 0 ? Rational.One : Rational.Zero;
        }

        var numerator = BigInteger.Pow(x.Numerator, Math.Abs(n));
        var denominator = BigInteger.Pow(x.Denominator, Math.Abs(n));
        return n >= 0 ? new Rational(numerator, denominator) : new Rational(denominator * numerator.Sign, BigInteger.Abs(numerator));
    }

    // the integer value of x, or null if x is not an integer that fits into a long
    public static long? Integer(Rational x)
        => x.IsInteger && x.Numerator >= long.MinValue && x.Numerator <= long.MaxValue ? (long)x.Numerator : null;

    // decimal places needed on top of the wanted ones to keep the digits of a value of the size |x|
    public static int Zeros(Rational x) => x.IsZero ? 0 : SpecialFunctions.LeadingZeros(x);
}

/// <summary>
/// Negative binomial distribution: the number of trials up to and including the $r$-th success, $k \ge r$
/// (for $r=1$ it is the <see cref="GeometricDistribution"/>). All probabilities are exact.
/// </summary>
public partial class NegativeBinomialDistribution : DiscreteDistribution
{
    /// <summary>Number $r \ge 1$ of successes waited for.</summary>
    public int Successes { get; }

    /// <summary>Success probability $p \in (0,1]$ of a single trial.</summary>
    public Rational P { get; }

    /// <summary>Creates the distribution of the number of trials needed for <paramref name="successes"/> successes.</summary>
    public NegativeBinomialDistribution(int successes, Rational p)
    {
        if (successes < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(successes), "The number of successes must be at least 1.");
        }

        if (p <= Rational.Zero || p > Rational.One)
        {
            throw new ArgumentException("Probability must be in (0, 1]", nameof(p));
        }

        Successes = successes;
        P = p;
    }

    /// <inheritdoc/>
    protected override long SupportMinimum => Successes;

    /// <summary>Expected value $r/p$.</summary>
    public override Rational Mean => new Rational(Successes) / P;

    /// <summary>Variance $r(1-p)/p^2$.</summary>
    public override Rational Variance => new Rational(Successes) * (Rational.One - P) / (P * P);

    /// <summary>$P(X=k)=\binom{k-1}{r-1}p^r(1-p)^{k-r}$ for integral $k \ge r$.</summary>
    public override Rational ProbabilityMass(Rational x)
    {
        if (Counting.Integer(x) is not { } k || k < Successes)
        {
            return Rational.Zero;
        }

        return new Rational(Counting.Choose(k - 1, Successes - 1)) * Counting.Pow(P, Successes)
               * Counting.Pow(Rational.One - P, checked((int)(k - Successes)));
    }

    /// <summary>$P(X \le k)$: the probability of at least $r$ successes in $k$ trials.</summary>
    public override Rational CumulativeProbability(Rational x)
    {
        if (x < new Rational(Successes))
        {
            return Rational.Zero;
        }

        int k = checked((int)x.WholePart);
        var q = Rational.One - P;
        var fewer = Rational.Zero;
        for (int j = 0; j < Successes; j++)
        {
            fewer += new Rational(Counting.Choose(k, j)) * Counting.Pow(P, j) * Counting.Pow(q, k - j);
        }

        return Rational.One - fewer;
    }
}

/// <summary>Discrete uniform distribution on the integers $a, a+1, \dots, b$.</summary>
public partial class DiscreteUniformDistribution : DiscreteDistribution
{
    /// <summary>Smallest value $a$.</summary>
    public long A { get; }

    /// <summary>Largest value $b \ge a$.</summary>
    public long B { get; }

    /// <summary>Creates the uniform distribution on $\{a,\dots,b\}$.</summary>
    public DiscreteUniformDistribution(long a, long b)
    {
        if (b < a)
        {
            throw new ArgumentException("b must not be smaller than a", nameof(b));
        }

        A = a;
        B = b;
    }

    private BigInteger Count => (BigInteger)B - A + 1;

    /// <inheritdoc/>
    protected override long SupportMinimum => A;

    /// <inheritdoc/>
    protected override long? SupportMaximum => B;

    /// <summary>Quantile $a+\lceil pn\rceil-1$ with $n=b-a+1$ ($a$ for $p=0$).</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        if (p.IsNegative || p > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(p), "p must lie between 0 and 1.");
        }

        return p.IsZero ? new Rational(A) : A + Rational.Ceiling(p * new Rational(Count)) - 1;
    }

    /// <summary>Expected value $(a+b)/2$.</summary>
    public override Rational Mean => new Rational((BigInteger)A + B, 2);

    /// <summary>Variance $(n^2-1)/12$ with $n=b-a+1$.</summary>
    public override Rational Variance => new Rational(Count * Count - 1, 12);

    /// <summary>$1/n$ on the support.</summary>
    public override Rational ProbabilityMass(Rational x)
        => Counting.Integer(x) is { } k && k >= A && k <= B ? new Rational(BigInteger.One, Count) : Rational.Zero;

    /// <summary>$(\lfloor x \rfloor - a + 1)/n$ on the support.</summary>
    public override Rational CumulativeProbability(Rational x)
    {
        var floor = Rational.Floor(x).Numerator;
        if (floor < A)
        {
            return Rational.Zero;
        }

        return floor >= B ? Rational.One : new Rational(floor - A + 1, Count);
    }
}

/// <summary>
/// Weibull distribution with shape $k \gt 0$ and scale $\lambda \gt 0$: $F(x)=1-e^{-(x/\lambda)^k}$ for $x \ge 0$.
/// </summary>
public partial class WeibullDistribution : ContinuousDistribution
{
    /// <summary>Shape $k$.</summary>
    public Rational Shape { get; }

    /// <summary>Scale $\lambda$.</summary>
    public Rational Scale { get; }

    /// <summary>Creates a Weibull distribution.</summary>
    public WeibullDistribution(Rational shape, Rational scale)
    {
        if (shape <= Rational.Zero || scale <= Rational.Zero)
        {
            throw new ArgumentException("Shape and scale must be positive");
        }

        Shape = shape;
        Scale = scale;
    }

    /// <inheritdoc/>
    protected override Rational? SupportLower => Rational.Zero;

    /// <inheritdoc/>
    protected override Rational InitialGuess => Scale;

    private Rational GammaMoment(int k, int digits)
        => ExpOfLog(SpecialFunctions.LnGamma(Rational.One + new Rational(k) / Shape, digits + 6), digits);

    /// <summary>Expected value $\lambda\,\Gamma(1+1/k)$ (30 digits).</summary>
    public override Rational Mean => RationalMath.RoundRelative(Scale * GammaMoment(1, DigitsOf(null) + 6), DigitsOf(null));

    /// <summary>Variance $\lambda^2\left(\Gamma(1+2/k)-\Gamma(1+1/k)^2\right)$ (30 digits).</summary>
    public override Rational Variance
    {
        get
        {
            int d = DigitsOf(null);
            // the difference is of the order 1/k^2 for a large shape
            int w = d + 10 + 2 * Counting.Zeros(Rational.One / Shape);
            var first = GammaMoment(1, w);
            return RationalMath.RoundRelative(Scale * Scale * (GammaMoment(2, w) - first * first), d);
        }
    }

    // (x / scale)^shape to d significant digits; null if it exceeds 10^6 (e^-that is 0 to all supported digits)
    private Rational? Reduced(Rational x, int digits)
    {
        var log = Shape * RationalMath.Ln(x / Scale, digits + 12);
        return log > new Rational(14) ? null : ExpOfLog(log, digits);
    }

    /// <summary>Density $\frac{k}{\lambda}(x/\lambda)^{k-1}e^{-(x/\lambda)^k}$ (unbounded at $0$ for $k \lt 1$).</summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        if (x < Rational.Zero)
        {
            return Rational.Zero;
        }

        if (x.IsZero)
        {
            if (Shape < Rational.One)
            {
                throw new ArithmeticException("The Weibull density with shape < 1 is unbounded at 0.");
            }

            return Shape.IsOne ? Rational.One / Scale : Rational.Zero;
        }

        int d = DigitsOf(context);
        if (Reduced(x, d + 8) is not { } y)
        {
            return Rational.Zero;
        }

        var log = RationalMath.Ln(Shape / Scale, d + 8) + (Shape - Rational.One) * RationalMath.Ln(x / Scale, d + 8) - y;
        return ExpOfLog(log, d);
    }

    /// <summary>Distribution function $1-e^{-(x/\lambda)^k}$.</summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        if (x <= Rational.Zero)
        {
            return Rational.Zero;
        }

        int d = DigitsOf(context);
        if (Reduced(x, d + 8) is not { } y)
        {
            return Rational.One;
        }

        return RationalMath.RoundRelative(Rational.One - RationalMath.Exp(-y, d + Counting.Zeros(y) + 4), d);
    }

    /// <summary>Survival function $e^{-(x/\lambda)^k}$.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
    {
        if (x <= Rational.Zero)
        {
            return Rational.One;
        }

        int d = DigitsOf(context);
        return Reduced(x, d + 8) is { } y ? ExpOfLog(-y, d) : Rational.Zero;
    }

    /// <summary>Quantile $\lambda(-\ln(1-p))^{1/k}$.</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        QuantileArgument.Check(p);
        int d = DigitsOf(context);
        int w = d + Counting.Zeros(p) + 10;
        var y = -RationalMath.Ln(Rational.One - p, w);
        return RationalMath.RoundRelative(Scale * ExpOfLog(RationalMath.Ln(y, w) / Shape, d + 6), d);
    }
}

internal static class QuantileArgument
{
    public static void Check(Rational p)
    {
        if (p <= Rational.Zero || p >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(p), "p must lie strictly between 0 and 1.");
        }
    }

    // location + scale * standard to d relative digits, where standard(w) is irrational with an absolute error of about 10^-w;
    // the precision grows until it covers a result close to 0 (p near the median, or cancellation against the location)
    public static Rational Round(Rational location, Rational scale, Func<int, Rational> standard, int d)
    {
        int magnitude = Counting.Zeros(Rational.One / scale);
        for (int zeros = 0; ;)
        {
            var value = location + scale * standard(d + magnitude + zeros + 12);
            int found = value.IsZero ? 2 * (zeros + d) : Counting.Zeros(value);
            if (found <= zeros)
            {
                return RationalMath.RoundRelative(value, d);
            }

            zeros = found + 2;
        }
    }
}

/// <summary>
/// Pareto distribution with minimum $x_m \gt 0$ and shape $\alpha \gt 0$: $F(x)=1-(x_m/x)^\alpha$ for $x \ge x_m$.
/// Probabilities are exact for an integral shape.
/// </summary>
public partial class ParetoDistribution : ContinuousDistribution
{
    /// <summary>Smallest value $x_m$.</summary>
    public Rational Minimum { get; }

    /// <summary>Shape $\alpha$.</summary>
    public Rational Shape { get; }

    /// <summary>Creates a Pareto distribution.</summary>
    public ParetoDistribution(Rational minimum, Rational shape)
    {
        if (minimum <= Rational.Zero || shape <= Rational.Zero)
        {
            throw new ArgumentException("Minimum and shape must be positive");
        }

        Minimum = minimum;
        Shape = shape;
    }

    /// <inheritdoc/>
    protected override Rational? SupportLower => Minimum;

    /// <inheritdoc/>
    protected override Rational InitialGuess => 2 * Minimum;

    /// <summary>Expected value $\alpha x_m/(\alpha-1)$ for $\alpha \gt 1$.</summary>
    /// <exception cref="InvalidOperationException">$\alpha \le 1$: the mean is infinite.</exception>
    public override Rational Mean => Shape > Rational.One
        ? Shape * Minimum / (Shape - Rational.One)
        : throw new InvalidOperationException($"The mean of the Pareto distribution is infinite for α = {Shape} ≤ 1.");

    /// <summary>Variance $\frac{\alpha x_m^2}{(\alpha-1)^2(\alpha-2)}$ for $\alpha \gt 2$.</summary>
    /// <exception cref="InvalidOperationException">$\alpha \le 2$: the variance is infinite (or undefined).</exception>
    public override Rational Variance => Shape > new Rational(2)
        ? Shape * Minimum * Minimum / ((Shape - Rational.One) * (Shape - Rational.One) * (Shape - new Rational(2)))
        : throw new InvalidOperationException($"The variance of the Pareto distribution does not exist for α = {Shape} ≤ 2.");

    // (minimum / x)^exponent, exact for a small integral shape
    private Rational Tail(Rational x, int digits)
        => Counting.Integer(Shape) is { } a && a <= 1000
            ? Counting.Pow(Minimum / x, (int)a)
            : ExpOfLog(Shape * RationalMath.Ln(Minimum / x, digits + 12), digits);

    /// <summary>Density $\alpha x_m^\alpha/x^{\alpha+1}$ for $x \ge x_m$.</summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
        => x < Minimum ? Rational.Zero : Shape * Tail(x, DigitsOf(context) + 6) / x;

    /// <summary>Distribution function $1-(x_m/x)^\alpha$.</summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        if (x <= Minimum)
        {
            return Rational.Zero;
        }

        int d = DigitsOf(context);
        // 1 - tail is about alpha (x - x_m)/x_m close to the minimum
        int zeros = Counting.Zeros(Shape * (x - Minimum) / x);
        return Rational.One - Tail(x, d + zeros + 4);
    }

    /// <summary>Survival function $(x_m/x)^\alpha$.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
        => x <= Minimum ? Rational.One : Tail(x, DigitsOf(context));

    /// <summary>Quantile $x_m(1-p)^{-1/\alpha}$.</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        QuantileArgument.Check(p);
        int d = DigitsOf(context);
        return RationalMath.RoundRelative(Minimum * ExpOfLog(-RationalMath.Ln(Rational.One - p, d + Counting.Zeros(p) + 12) / Shape, d + 6), d);
    }
}

/// <summary>
/// Log-normal distribution: $\ln X$ is normal with mean $\mu$ and standard deviation $\sigma$.
/// </summary>
public partial class LogNormalDistribution : ContinuousDistribution
{
    /// <summary>Mean $\mu$ of $\ln X$.</summary>
    public Rational Mu { get; }

    /// <summary>Standard deviation $\sigma \gt 0$ of $\ln X$.</summary>
    public Rational Sigma { get; }

    /// <summary>Creates a log-normal distribution.</summary>
    public LogNormalDistribution(Rational mu, Rational sigma)
    {
        if (sigma <= Rational.Zero)
        {
            throw new ArgumentException("Sigma must be positive", nameof(sigma));
        }

        Mu = mu;
        Sigma = sigma;
    }

    /// <inheritdoc/>
    protected override Rational? SupportLower => Rational.Zero;

    /// <inheritdoc/>
    protected override Rational InitialGuess => ExpOfLog(Mu, 12);

    /// <summary>Expected value $e^{\mu+\sigma^2/2}$ (30 digits).</summary>
    public override Rational Mean => ExpOfLog(Mu + Sigma * Sigma / 2, DigitsOf(null));

    /// <summary>Variance $(e^{\sigma^2}-1)\,e^{2\mu+\sigma^2}$ (30 digits).</summary>
    public override Rational Variance
    {
        get
        {
            int d = DigitsOf(null);
            var s2 = Sigma * Sigma;
            var spread = ExpOfLog(s2, d + Counting.Zeros(s2) + 6) - Rational.One;
            return RationalMath.RoundRelative(spread * ExpOfLog(2 * Mu + s2, d + 6), d);
        }
    }

    private Rational Score(Rational x, int digits)
    {
        int w = digits + Counting.Zeros(Sigma) + 10;
        return RationalMath.RoundRelative((RationalMath.Ln(x, w) - Mu) / Sigma, w);
    }

    /// <summary>Density $\frac{1}{x\sigma\sqrt{2\pi}}e^{-(\ln x-\mu)^2/(2\sigma^2)}$ for $x \gt 0$.</summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        if (x <= Rational.Zero)
        {
            return Rational.Zero;
        }

        int d = DigitsOf(context);
        var z = Score(x, d + 6);
        var log = -z * z / 2 - RationalMath.Ln(x * Sigma, d + 10) - RationalMath.Ln(2 * RationalMath.Pi(d + 10), d + 10) / 2;
        return ExpOfLog(log, d);
    }

    /// <summary>Distribution function $\Phi((\ln x-\mu)/\sigma)$.</summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
        => x <= Rational.Zero ? Rational.Zero
            : NormalDistribution.Standard().CumulativeProbability(Score(x, DigitsOf(context) + 4), context);

    /// <summary>Survival function $1-\Phi((\ln x-\mu)/\sigma)$.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
        => x <= Rational.Zero ? Rational.One
            : NormalDistribution.Standard().SurvivalProbability(Score(x, DigitsOf(context) + 4), context);

    /// <summary>Quantile $e^{\mu+\sigma\,\Phi^{-1}(p)}$.</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        QuantileArgument.Check(p);
        int d = DigitsOf(context);
        var inner = (context ?? EvaluationContext.Empty).WithDigits(d + Counting.Zeros(Rational.One / (Sigma + Rational.One)) + 10);
        var z = NormalDistribution.Standard().Quantile(p, inner);
        return ExpOfLog(Mu + Sigma * z, d);
    }
}

/// <summary>
/// Cauchy distribution with location $x_0$ and scale $\gamma \gt 0$. It has no mean and no variance.
/// </summary>
public partial class CauchyDistribution : ContinuousDistribution
{
    /// <summary>Location $x_0$ (median).</summary>
    public Rational Location { get; }

    /// <summary>Scale $\gamma$ (half the interquartile range).</summary>
    public Rational Scale { get; }

    /// <summary>Creates a Cauchy distribution.</summary>
    public CauchyDistribution(Rational location, Rational scale)
    {
        if (scale <= Rational.Zero)
        {
            throw new ArgumentException("Scale must be positive", nameof(scale));
        }

        Location = location;
        Scale = scale;
    }

    /// <inheritdoc/>
    protected override Rational InitialGuess => Location;

    /// <summary>Always throws: the mean does not exist.</summary>
    public override Rational Mean => throw new InvalidOperationException("The Cauchy distribution has no mean.");

    /// <summary>Always throws: the variance does not exist.</summary>
    public override Rational Variance => throw new InvalidOperationException("The Cauchy distribution has no variance.");

    /// <summary>Density $\frac{\gamma}{\pi(\gamma^2+(x-x_0)^2)}$.</summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        int d = DigitsOf(context);
        var u = x - Location;
        var rest = Scale / (Scale * Scale + u * u);
        return RationalMath.RoundRelative(rest / RationalMath.Pi(d + 8), d);
    }

    /// <summary>Distribution function $\tfrac12+\arctan((x-x_0)/\gamma)/\pi$.</summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        int d = DigitsOf(context);
        var z = (x - Location) / Scale;
        var half = new Rational(1, 2);
        if (z.IsZero)
        {
            return half;
        }

        if (z >= -Rational.One)
        {
            return RationalMath.RoundRelative(half + RationalMath.Atan(z, d + 8) / RationalMath.Pi(d + 8), d);
        }

        // left tail: atan(1/|z|)/pi, without cancellation
        var inverse = -Rational.One / z;
        int w = d + Counting.Zeros(inverse) + 8;
        return RationalMath.RoundRelative(RationalMath.Atan(inverse, w) / RationalMath.Pi(w), d);
    }

    /// <summary>Survival function, the mirror image of the distribution function.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
        => CumulativeProbability(2 * Location - x, context);

    /// <summary>Quantile $x_0+\gamma\tan(\pi(p-\tfrac12))$.</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        QuantileArgument.Check(p);
        int d = DigitsOf(context);
        var quarter = new Rational(1, 4);
        // the only rational values of tan(pi r): 0 and +-1
        if (p == 2 * quarter || p == quarter || p == 3 * quarter)
        {
            return Location + Scale * (4 * p - 2);
        }

        if (p > quarter && p < 3 * quarter)
        {
            return QuantileArgument.Round(Location, Scale, w => RationalMath.Tan(RationalMath.Pi(w + 4) * (p - 2 * quarter), w), d);
        }

        // tails: tan(pi (p - 1/2)) = -1 / tan(pi p)
        var near = p <= quarter ? p : Rational.One - p;
        int extra = 2 * Counting.Zeros(near) + 4;
        return QuantileArgument.Round(Location, p < quarter ? -Scale : Scale,
            w => Rational.One / RationalMath.Tan(RationalMath.Pi(w + extra) * near, w + extra), d);
    }
}

/// <summary>Laplace (two-sided exponential) distribution with location $\mu$ and scale $b \gt 0$.</summary>
public partial class LaplaceDistribution : ContinuousDistribution
{
    /// <summary>Location $\mu$.</summary>
    public Rational Location { get; }

    /// <summary>Scale $b$.</summary>
    public Rational Scale { get; }

    /// <summary>Creates a Laplace distribution.</summary>
    public LaplaceDistribution(Rational location, Rational scale)
    {
        if (scale <= Rational.Zero)
        {
            throw new ArgumentException("Scale must be positive", nameof(scale));
        }

        Location = location;
        Scale = scale;
    }

    /// <inheritdoc/>
    protected override Rational InitialGuess => Location;

    /// <summary>Expected value $\mu$.</summary>
    public override Rational Mean => Location;

    /// <summary>Variance $2b^2$.</summary>
    public override Rational Variance => 2 * Scale * Scale;

    /// <summary>Density $\frac{1}{2b}e^{-|x-\mu|/b}$.</summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        int d = DigitsOf(context);
        return RationalMath.RoundRelative(ExpOfLog(-Rational.Abs(x - Location) / Scale, d + 6) / (2 * Scale), d);
    }

    /// <summary>Distribution function $\tfrac12 e^{(x-\mu)/b}$ below $\mu$, $1-\tfrac12 e^{-(x-\mu)/b}$ above.</summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        int d = DigitsOf(context);
        var half = ExpOfLog(-Rational.Abs(x - Location) / Scale, d + 4) / 2;
        return x <= Location ? RationalMath.RoundRelative(half, d) : RationalMath.RoundRelative(Rational.One - half, d);
    }

    /// <summary>Survival function, the mirror image of the distribution function.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
        => CumulativeProbability(2 * Location - x, context);

    /// <summary>Quantile $\mu+b\ln(2p)$ below the median, $\mu-b\ln(2(1-p))$ above.</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        QuantileArgument.Check(p);
        int d = DigitsOf(context);
        if (p == new Rational(1, 2))
        {
            return Location;
        }

        bool lower = p < new Rational(1, 2);
        var ratio = 2 * (lower ? p : Rational.One - p);
        return QuantileArgument.Round(Location, lower ? Scale : -Scale, w => RationalMath.Ln(ratio, w), d);
    }
}

/// <summary>Logistic distribution with location $\mu$ and scale $s \gt 0$: $F(x)=1/(1+e^{-(x-\mu)/s})$.</summary>
public partial class LogisticDistribution : ContinuousDistribution
{
    /// <summary>Location $\mu$.</summary>
    public Rational Location { get; }

    /// <summary>Scale $s$.</summary>
    public Rational Scale { get; }

    /// <summary>Creates a logistic distribution.</summary>
    public LogisticDistribution(Rational location, Rational scale)
    {
        if (scale <= Rational.Zero)
        {
            throw new ArgumentException("Scale must be positive", nameof(scale));
        }

        Location = location;
        Scale = scale;
    }

    /// <inheritdoc/>
    protected override Rational InitialGuess => Location;

    /// <summary>Expected value $\mu$.</summary>
    public override Rational Mean => Location;

    /// <summary>Variance $s^2\pi^2/3$ (30 digits).</summary>
    public override Rational Variance
    {
        get
        {
            var pi = RationalMath.Pi(DigitsOf(null) + 10);
            return RationalMath.RoundRelative(Scale * Scale * pi * pi / 3, DigitsOf(null));
        }
    }

    /// <summary>Density $\frac{e^{-z}}{s(1+e^{-z})^2}$ with $z=(x-\mu)/s$.</summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        int d = DigitsOf(context);
        var e = ExpOfLog(-Rational.Abs(x - Location) / Scale, d + 6);
        return RationalMath.RoundRelative(e / (Scale * (Rational.One + e) * (Rational.One + e)), d);
    }

    /// <summary>Distribution function $1/(1+e^{-z})$.</summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        int d = DigitsOf(context);
        var e = ExpOfLog(-Rational.Abs(x - Location) / Scale, d + 6);
        var numerator = x <= Location ? e : Rational.One;
        return RationalMath.RoundRelative(numerator / (Rational.One + e), d);
    }

    /// <summary>Survival function, the mirror image of the distribution function.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
        => CumulativeProbability(2 * Location - x, context);

    /// <summary>Quantile $\mu+s\ln\frac{p}{1-p}$.</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        QuantileArgument.Check(p);
        int d = DigitsOf(context);
        if (p == new Rational(1, 2))
        {
            return Location;
        }

        return QuantileArgument.Round(Location, Scale, w => RationalMath.Ln(p / (Rational.One - p), w), d);
    }
}

/// <summary>
/// Triangular distribution on $[a,b]$ with mode $c$, $a \le c \le b$, $a \lt b$. Density and distribution function
/// are exact.
/// </summary>
public partial class TriangularDistribution : ContinuousDistribution
{
    /// <summary>Lower end $a$.</summary>
    public Rational A { get; }

    /// <summary>Upper end $b$.</summary>
    public Rational B { get; }

    /// <summary>Mode $c$.</summary>
    public Rational Mode { get; }

    /// <summary>Creates a triangular distribution on $[a,b]$ with mode <paramref name="mode"/>.</summary>
    public TriangularDistribution(Rational a, Rational b, Rational mode)
    {
        if (a >= b || mode < a || mode > b)
        {
            throw new ArgumentException("Need a < b and a <= mode <= b");
        }

        A = a;
        B = b;
        Mode = mode;
    }

    /// <inheritdoc/>
    protected override Rational? SupportLower => A;

    /// <inheritdoc/>
    protected override Rational? SupportUpper => B;

    /// <inheritdoc/>
    protected override Rational InitialGuess => Mode;

    /// <summary>Expected value $(a+b+c)/3$.</summary>
    public override Rational Mean => (A + B + Mode) / 3;

    /// <summary>Variance $(a^2+b^2+c^2-ab-ac-bc)/18$.</summary>
    public override Rational Variance => (A * A + B * B + Mode * Mode - A * B - A * Mode - B * Mode) / 18;

    /// <summary>The piecewise linear density (its value at the mode is $2/(b-a)$).</summary>
    public override Rational ProbabilityDensity(Rational x)
    {
        if (x < A || x > B)
        {
            return Rational.Zero;
        }

        if (x == Mode)
        {
            return 2 / (B - A);
        }

        return x < Mode ? 2 * (x - A) / ((B - A) * (Mode - A)) : 2 * (B - x) / ((B - A) * (B - Mode));
    }

    /// <summary>The piecewise quadratic distribution function.</summary>
    public override Rational CumulativeProbability(Rational x)
    {
        if (x <= A)
        {
            return Rational.Zero;
        }

        if (x >= B)
        {
            return Rational.One;
        }

        return x <= Mode
            ? (x - A) * (x - A) / ((B - A) * (Mode - A))
            : Rational.One - (B - x) * (B - x) / ((B - A) * (B - Mode));
    }

    /// <summary>Quantile through a square root (exact when the root is rational).</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        if (p < Rational.Zero || p > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(p), "p must lie between 0 and 1.");
        }

        int d = DigitsOf(context);
        bool lower = p <= (Mode - A) / (B - A);
        var square = (lower ? p * (Mode - A) : (Rational.One - p) * (B - Mode)) * (B - A);
        var root = square.IsZero ? Rational.Zero : StatSteps.Sqrt(square, d + 6);
        var value = lower ? A + root : B - root;
        return root * root == square ? value : RationalMath.RoundRelative(value, d);
    }
}

/// <summary>
/// Multinomial distribution: the counts of $m$ categories in $n$ independent trials with category probabilities
/// $p_1,\dots,p_m$. Everything is exact.
/// </summary>
public sealed class MultinomialDistribution
{
    /// <summary>Number $n$ of trials.</summary>
    public int Trials { get; }

    /// <summary>Category probabilities (they sum to $1$).</summary>
    public IReadOnlyList<Rational> Probabilities { get; }

    /// <summary>Creates a multinomial distribution.</summary>
    public MultinomialDistribution(int trials, params IReadOnlyList<Rational> probabilities)
    {
        ArgumentNullException.ThrowIfNull(probabilities);
        if (trials < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(trials), "The number of trials must be positive.");
        }

        Probabilities = [.. ProbabilityVector.Validate(probabilities, nameof(probabilities))];
        Trials = trials;
    }

    /// <summary>$\frac{n!}{k_1!\cdots k_m!}\,p_1^{k_1}\cdots p_m^{k_m}$; $0$ unless the counts are non-negative and sum to $n$.</summary>
    public Rational ProbabilityMass(params IReadOnlyList<int> counts)
    {
        if (counts.Count != Probabilities.Count)
        {
            throw new ArgumentException($"Expected {Probabilities.Count} counts", nameof(counts));
        }

        if (counts.Any(c => c < 0) || counts.Sum(c => (long)c) != Trials)
        {
            return Rational.Zero;
        }

        var result = Rational.One;
        int rest = Trials;
        for (int i = 0; i < counts.Count; i++)
        {
            result *= new Rational(Counting.Choose(rest, counts[i])) * Counting.Pow(Probabilities[i], counts[i]);
            rest -= counts[i];
        }

        return result;
    }

    /// <summary>The mean counts $np_i$.</summary>
    public IReadOnlyList<Rational> Mean => [.. Probabilities.Select(p => Trials * p)];

    /// <summary>Covariance matrix: $np_i(1-p_i)$ on the diagonal, $-np_ip_j$ elsewhere.</summary>
    public Rational[,] Covariance
    {
        get
        {
            int m = Probabilities.Count;
            var result = new Rational[m, m];
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < m; j++)
                {
                    result[i, j] = Trials * Probabilities[i] * ((i == j ? Rational.One : Rational.Zero) - Probabilities[j]);
                }
            }

            return result;
        }
    }

    /// <summary>The distribution of the count of one category, which is binomial.</summary>
    public BinomialDistribution Marginal(int category) => new(Trials, Probabilities[category]);
}

internal static class ProbabilityVector
{
    public static Rational[] Validate(IEnumerable<Rational> probabilities, string name)
    {
        var p = probabilities.ToArray();
        if (p.Length == 0)
        {
            throw new ArgumentException("At least one probability is needed", name);
        }

        var sum = Rational.Zero;
        foreach (var value in p)
        {
            if (value.IsNegative)
            {
                throw new ArgumentException("Probabilities must not be negative", name);
            }

            sum += value;
        }

        return sum.IsOne ? p : throw new ArgumentException($"Probabilities must sum to 1, not {sum}", name);
    }
}
