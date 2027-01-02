using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>
/// Probability distributions: discrete (Bernoulli, binomial, Poisson, geometric, hypergeometric) and
/// continuous (uniform, exponential, normal, chi-squared, Student t, F, gamma, beta).
/// </summary>
/// <remarks>
/// Probabilities of the discrete distributions with rational parameters and the uniform distribution are exact
/// rationals. Densities and distribution functions that involve $e^x$, $\pi$ or the Gamma/Beta functions are
/// accurate to <see cref="EvaluationContext.Digits"/> decimal digits (default 30; pass an
/// <see cref="EvaluationContext"/> to the overloads that take one) and exact where the result is rational. Below about
/// $10^{-5}$ the digits count relative to the size of the value, so that densities and tail probabilities far out are not
/// rounded to 0; values below $10^{-2000}$ are 0.
/// Quantiles (inverse distribution functions) are found by a safeguarded Newton iteration on the distribution function and
/// follow the same rule for the digits.
/// </remarks>
public abstract partial class ProbabilityDistribution
{
    internal static int DigitsOf(EvaluationContext? context) => (context ?? EvaluationContext.Empty).Digits;

    // e^log to d digits. Densities are assembled as logarithms: their factors (powers, Gamma values) are so large or so
    // small that rounding one of them to a fixed number of decimal places destroys the product.
    private protected static Rational ExpOfLog(Rational log, int d) => SpecialFunctions.ExpRelative(log, d);

    /// <summary>
    /// Mean (expected value) of the distribution
    /// </summary>
    public abstract Rational Mean { get; }

    /// <summary>
    /// Variance of the distribution
    /// </summary>
    public abstract Rational Variance { get; }

    /// <summary>
    /// Standard deviation $\sigma=\sqrt{\operatorname{Var}(X)}$ (exact when the variance is a rational square,
    /// otherwise accurate to 30 digits; see <see cref="GetStandardDeviation"/>).
    /// </summary>
    public virtual Rational StandardDeviation => GetStandardDeviation(null);

    /// <summary>Standard deviation $\sigma=\sqrt{\operatorname{Var}(X)}$ accurate to <c>context.Digits</c> digits.</summary>
    public virtual Rational GetStandardDeviation(EvaluationContext? context)
        => StatSteps.Sqrt(Variance, DigitsOf(context));

    /// <summary>
    /// Probability density/mass function
    /// </summary>
    public abstract Rational Probability(Rational x);

    /// <summary>
    /// Cumulative distribution function
    /// </summary>
    public abstract Rational CumulativeProbability(Rational x);

    /// <summary>Cumulative distribution function $F(x)=P(X\le x)$ accurate to <c>context.Digits</c> digits.</summary>
    public virtual Rational CumulativeProbability(Rational x, EvaluationContext? context) => CumulativeProbability(x);

    /// <summary>Survival function $P(X \gt x)=1-F(x)$.</summary>
    public virtual Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
        => Rational.One - CumulativeProbability(x, context);

    /// <summary>
    /// Quantile function $F^{-1}(p)$: the smallest $x$ with $F(x)\ge p$ (discrete) or the $x$ with $F(x)=p$ (continuous),
    /// for $0 \lt p \lt 1$.
    /// </summary>
    public virtual Rational Quantile(Rational p, EvaluationContext? context = null)
        => throw new NotSupportedException($"{GetType().Name} does not provide a quantile function.");
}

/// <summary>
/// Discrete probability distribution base class
/// </summary>
public abstract partial class DiscreteDistribution : ProbabilityDistribution
{
    /// <summary>
    /// Probability mass function
    /// </summary>
    public override Rational Probability(Rational x) => ProbabilityMass(x);

    /// <summary>
    /// Probability mass function for discrete values
    /// </summary>
    public abstract Rational ProbabilityMass(Rational x);

    /// <summary>Smallest value of the support.</summary>
    protected virtual long SupportMinimum => 0;

    /// <summary>Largest value of the support, or <c>null</c> if unbounded.</summary>
    protected virtual long? SupportMaximum => null;

    /// <summary>
    /// Quantile: the smallest integer $k$ with $F(k)\ge p$ (exponential search followed by bisection).
    /// </summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        if (p <= Rational.Zero || p >= Rational.One)
        {
            if (p == Rational.Zero)
            {
                return new Rational(SupportMinimum);
            }

            if (p == Rational.One && SupportMaximum is { } max)
            {
                return new Rational(max);
            }

            throw new ArgumentOutOfRangeException(nameof(p), "p must lie strictly between 0 and 1.");
        }
        long lo = SupportMinimum;
        long? top = SupportMaximum;
        if (CumulativeProbability(new Rational(lo), context) >= p)
        {
            return new Rational(lo);
        }

        long hi = lo + 1, step = 1;
        while ((top is null || hi < top) && CumulativeProbability(new Rational(hi), context) < p)
        {
            lo = hi;
            step *= 2;
            hi += step;
        }
        if (top is { } t && hi > t)
        {
            hi = t;
        }
        // invariant: F(lo) < p <= F(hi)
        while (hi - lo > 1)
        {
            long mid = lo + (hi - lo) / 2;
            if (CumulativeProbability(new Rational(mid), context) >= p)
            {
                hi = mid;
            }
            else
            {
                lo = mid;
            }
        }
        return new Rational(hi);
    }
}

/// <summary>
/// Bernoulli distribution (0-1 distribution)
/// </summary>
public partial class BernoulliDistribution : DiscreteDistribution
{
    /// <summary>
    /// Success probability $p \in [0,1]$.
    /// </summary>
    public Rational P { get; }

    /// <inheritdoc/>
    protected override long? SupportMaximum => 1;

    /// <summary>
    /// Creates a Bernoulli distribution with success probability $p$.
    /// </summary>
    public BernoulliDistribution(Rational p)
    {
        if (p < Rational.Zero || p > Rational.One)
        {
            throw new ArgumentException("Probability must be between 0 and 1");
        }

        P = p;
    }

    /// <summary>
    /// Expected value $E[X] = p$.
    /// </summary>
    public override Rational Mean => P;
    /// <summary>
    /// Variance $\operatorname{Var}(X) = p(1-p)$.
    /// </summary>
    public override Rational Variance => P * (Rational.One - P);

    /// <summary>
    /// Probability mass $P(X=1)=p$, $P(X=0)=1-p$, and $0$ for every other $x$.
    /// </summary>
    public override Rational ProbabilityMass(Rational x)
    {
        if (x == Rational.Zero)
        {
            return Rational.One - P;
        }

        if (x == Rational.One)
        {
            return P;
        }

        return Rational.Zero;
    }

    /// <summary>
    /// Cumulative distribution function: $0$ for $x \lt 0$, $1-p$ for $0 \le x \lt 1$, $1$ for $x \ge 1$.
    /// </summary>
    public override Rational CumulativeProbability(Rational x)
    {
        if (x < Rational.Zero)
        {
            return Rational.Zero;
        }

        if (x < Rational.One)
        {
            return Rational.One - P;
        }

        return Rational.One;
    }
}

/// <summary>
/// Binomial distribution
/// </summary>
public partial class BinomialDistribution : DiscreteDistribution
{
    /// <summary>
    /// Number of trials $n$.
    /// </summary>
    public int N { get; }
    /// <summary>
    /// Success probability $p$ of a single trial.
    /// </summary>
    public Rational P { get; }

    /// <inheritdoc/>
    protected override long? SupportMaximum => N;

    /// <summary>
    /// Creates a binomial distribution $B(n,p)$ with $n \ge 1$ trials and success probability $p \in [0,1]$.
    /// </summary>
    public BinomialDistribution(int n, Rational p)
    {
        if (n <= 0)
        {
            throw new ArgumentException("Number of trials must be positive");
        }

        if (p < Rational.Zero || p > Rational.One)
        {
            throw new ArgumentException("Probability must be between 0 and 1");
        }

        N = n;
        P = p;
    }

    /// <summary>
    /// Expected value $E[X] = np$.
    /// </summary>
    public override Rational Mean => new Rational(N) * P;
    /// <summary>
    /// Variance $\operatorname{Var}(X) = np(1-p)$.
    /// </summary>
    public override Rational Variance => new Rational(N) * P * (Rational.One - P);

    /// <summary>
    /// Exact probability mass $P(X=k)=\binom{n}{k}p^k(1-p)^{n-k}$ for integral $x=k$, otherwise $0$.
    /// </summary>
    public override Rational ProbabilityMass(Rational x)
    {
        if (x < Rational.Zero || x > new Rational(N))
        {
            return Rational.Zero;
        }

        int k = checked((int)x.WholePart);
        if (x != new Rational(k))
        {
            return Rational.Zero;
        }

        // P(X = k) = C(n,k) * p^k * (1-p)^(n-k)
        var coefficient = BinomialCoefficient(N, k);
        var pPower = Power(P, k);
        var qPower = Power(Rational.One - P, N - k);

        return coefficient * pPower * qPower;
    }

    /// <summary>
    /// Exact cumulative probability $P(X \le k)=\sum_{i=0}^{k}\binom{n}{i}p^i(1-p)^{n-i}$ with $k=\lfloor x \rfloor$.
    /// </summary>
    public override Rational CumulativeProbability(Rational x)
    {
        if (x < Rational.Zero)
        {
            return Rational.Zero;
        }

        if (x >= new Rational(N))
        {
            return Rational.One;
        }

        int k = checked((int)x.WholePart);   // x >= 0: the exact floor
        var sum = Rational.Zero;
        for (int i = 0; i <= k; i++)
        {
            sum = sum + ProbabilityMass(new Rational(i));
        }
        return sum;
    }

    private static Rational BinomialCoefficient(int n, int k)
    {
        if (k < 0 || k > n)
        {
            return Rational.Zero;
        }

        if (k == 0 || k == n)
        {
            return Rational.One;
        }

        // Use Pascal's triangle property for efficiency
        k = Math.Min(k, n - k);

        Rational result = Rational.One;
        for (int i = 0; i < k; i++)
        {
            result = result * new Rational(n - i) / new Rational(i + 1);
        }
        return result;
    }

    private static Rational Power(Rational baseValue, int exponent)
    {
        if (exponent == 0)
        {
            return Rational.One;
        }

        Rational result = Rational.One;
        for (int i = 0; i < exponent; i++)
        {
            result = result * baseValue;
        }
        return result;
    }
}

/// <summary>
/// Poisson distribution
/// </summary>
public partial class PoissonDistribution : DiscreteDistribution
{
    /// <summary>
    /// Rate parameter $\lambda \gt 0$ (mean and variance).
    /// </summary>
    public Rational Lambda { get; }

    /// <summary>
    /// Creates a Poisson distribution with parameter $\lambda \gt 0$.
    /// </summary>
    public PoissonDistribution(Rational lambda)
    {
        if (lambda <= Rational.Zero)
        {
            throw new ArgumentException("Lambda must be positive");
        }

        Lambda = lambda;
    }

    /// <summary>
    /// Expected value $E[X] = \lambda$.
    /// </summary>
    public override Rational Mean => Lambda;
    /// <summary>
    /// Variance $\operatorname{Var}(X) = \lambda$.
    /// </summary>
    public override Rational Variance => Lambda;

    /// <summary>
    /// Probability mass $P(X=k)=\frac{\lambda^k}{k!}e^{-\lambda}$ (accurate to 30 digits).
    /// </summary>
    public override Rational ProbabilityMass(Rational x) => ProbabilityMass(x, null);

    /// <summary>Probability mass $P(X=k)=\frac{\lambda^k}{k!}e^{-\lambda}$ accurate to <c>context.Digits</c> digits.</summary>
    public Rational ProbabilityMass(Rational x, EvaluationContext? context)
    {
        if (x < Rational.Zero || !x.IsInteger)
        {
            return Rational.Zero;
        }

        int k = checked((int)x.Numerator);
        int d = DigitsOf(context);
        // λ^k/k! can be as large as e^λ, so e^-λ needs that many more digits
        return RationalMath.RoundRelative(Rational.Pow(Lambda, k) / Factorial(k) * RationalMath.Exp(-Lambda, d + 4 + (int)Rational.Floor(Lambda * new Rational(10, 23)).Numerator), d);
    }

    /// <summary>
    /// Cumulative probability $P(X \le k)=e^{-\lambda}\sum_{i=0}^{k}\frac{\lambda^i}{i!}$ (accurate to 30 digits).
    /// </summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        if (x < Rational.Zero)
        {
            return Rational.Zero;
        }

        int k = checked((int)Rational.Floor(x).Numerator);
        var sum = Rational.Zero;
        var term = Rational.One;
        for (int i = 0; i <= k; i++)
        {
            if (i > 0)
            {
                term = term * Lambda / new Rational(i);
            }

            sum += term;
        }
        int d = DigitsOf(context);
        return RationalMath.RoundRelative(sum * RationalMath.Exp(-Lambda, d + 4 + (int)Rational.Floor(Lambda * new Rational(10, 23)).Numerator), d);
    }

    /// <summary>Upper tail $P(X \gt k) = P(k+1, \lambda)$ (regularised incomplete gamma function), without cancellation.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
        => x < Rational.Zero ? Rational.One
            : SpecialFunctions.RegularizedGammaP(Rational.Floor(x) + 1, Lambda, DigitsOf(context));

    private static Rational Factorial(int n)
    {
        BigInteger result = 1;
        for (int i = 2; i <= n; i++)
        {
            result *= i;
        }

        return new Rational(result);
    }
}

/// <summary>
/// Geometric distribution
/// </summary>
public partial class GeometricDistribution : DiscreteDistribution
{
    /// <summary>
    /// Success probability $p \in (0,1]$ of a single trial.
    /// </summary>
    public Rational P { get; }

    /// <inheritdoc/>
    protected override long SupportMinimum => 1;

    /// <summary>
    /// Creates a geometric distribution (number of trials up to and including the first success) with $p \in (0,1]$.
    /// </summary>
    public GeometricDistribution(Rational p)
    {
        if (p <= Rational.Zero || p > Rational.One)
        {
            throw new ArgumentException("Probability must be in (0, 1]");
        }

        P = p;
    }

    /// <summary>
    /// Expected value $E[X] = 1/p$.
    /// </summary>
    public override Rational Mean => Rational.One / P;
    /// <summary>
    /// Variance $\operatorname{Var}(X) = (1-p)/p^2$.
    /// </summary>
    public override Rational Variance => (Rational.One - P) / (P * P);

    /// <summary>
    /// Exact probability mass $P(X=k)=(1-p)^{k-1}p$ for integral $k \ge 1$, otherwise $0$.
    /// </summary>
    public override Rational ProbabilityMass(Rational x)
    {
        if (x < Rational.One)
        {
            return Rational.Zero;
        }

        int k = checked((int)x.WholePart);
        if (x != new Rational(k))
        {
            return Rational.Zero;
        }

        // P(X = k) = (1-p)^(k-1) * p
        var qPower = Power(Rational.One - P, k - 1);
        return qPower * P;
    }

    /// <summary>
    /// Exact cumulative probability $P(X \le k)=1-(1-p)^k$ with $k=\lfloor x \rfloor \ge 1$.
    /// </summary>
    public override Rational CumulativeProbability(Rational x)
    {
        if (x < Rational.One)
        {
            return Rational.Zero;
        }

        int k = checked((int)x.WholePart);   // x >= 0: the exact floor
        // F(k) = 1 - (1-p)^k
        var qPower = Power(Rational.One - P, k);
        return Rational.One - qPower;
    }

    private static Rational Power(Rational baseValue, int exponent)
    {
        if (exponent == 0)
        {
            return Rational.One;
        }

        Rational result = Rational.One;
        for (int i = 0; i < exponent; i++)
        {
            result = result * baseValue;
        }
        return result;
    }
}

/// <summary>
/// Hypergeometric distribution: number of marked items in a sample of size $n$ drawn without replacement
/// from a population of $N$ items of which $K$ are marked.
/// </summary>
public partial class HypergeometricDistribution : DiscreteDistribution
{
    /// <summary>Population size $N$.</summary>
    public int PopulationSize { get; }
    /// <summary>Number of marked items $K$ in the population.</summary>
    public int Marked { get; }
    /// <summary>Sample size $n$.</summary>
    public int SampleSize { get; }

    /// <summary>Creates the distribution with $0 \le K \le N$ and $0 \le n \le N$.</summary>
    public HypergeometricDistribution(int populationSize, int marked, int sampleSize)
    {
        if (populationSize <= 0)
        {
            throw new ArgumentException("Population size must be positive");
        }

        if (marked < 0 || marked > populationSize)
        {
            throw new ArgumentException("Marked items must be between 0 and the population size");
        }

        if (sampleSize < 0 || sampleSize > populationSize)
        {
            throw new ArgumentException("Sample size must be between 0 and the population size");
        }

        PopulationSize = populationSize;
        Marked = marked;
        SampleSize = sampleSize;
    }

    /// <summary>Expected value $nK/N$.</summary>
    public override Rational Mean => new Rational(SampleSize) * new Rational(Marked, PopulationSize);

    /// <summary>Variance $n\frac{K}{N}\left(1-\frac{K}{N}\right)\frac{N-n}{N-1}$ ($0$ for $N=1$).</summary>
    public override Rational Variance
    {
        get
        {
            if (PopulationSize == 1)
            {
                return Rational.Zero;
            }

            var p = new Rational(Marked, PopulationSize);
            return new Rational(SampleSize) * p * (Rational.One - p) * new Rational(PopulationSize - SampleSize, PopulationSize - 1);
        }
    }

    /// <inheritdoc/>
    protected override long SupportMinimum => Math.Max(0, SampleSize - (PopulationSize - Marked));
    /// <inheritdoc/>
    protected override long? SupportMaximum => Math.Min(SampleSize, Marked);

    private static BigInteger Binomial(int n, int k)
    {
        if (k < 0 || k > n)
        {
            return 0;
        }

        k = Math.Min(k, n - k);
        BigInteger r = 1;
        for (int i = 0; i < k; i++)
        {
            r = r * (n - i) / (i + 1);
        }

        return r;
    }

    /// <summary>Exact probability mass $P(X=k)=\binom{K}{k}\binom{N-K}{n-k}\big/\binom{N}{n}$.</summary>
    public override Rational ProbabilityMass(Rational x)
    {
        if (!x.IsInteger)
        {
            return Rational.Zero;
        }

        long k = (long)x.Numerator;
        if (k < SupportMinimum || k > SupportMaximum)
        {
            return Rational.Zero;
        }

        return new Rational(Binomial(Marked, (int)k) * Binomial(PopulationSize - Marked, SampleSize - (int)k),
                            Binomial(PopulationSize, SampleSize));
    }

    /// <summary>Exact cumulative probability $\sum_{i\le k}P(X=i)$.</summary>
    public override Rational CumulativeProbability(Rational x)
    {
        if (x < new Rational(SupportMinimum))
        {
            return Rational.Zero;
        }

        if (x >= new Rational(SupportMaximum!.Value))
        {
            return Rational.One;
        }

        long kmax = (long)Rational.Floor(x).Numerator;
        var sum = Rational.Zero;
        for (long i = SupportMinimum; i <= kmax; i++)
        {
            sum += ProbabilityMass(new Rational(i));
        }

        return sum;
    }
}

/// <summary>
/// Continuous probability distribution base class
/// </summary>
public abstract partial class ContinuousDistribution : ProbabilityDistribution
{
    /// <summary>
    /// Probability density function
    /// </summary>
    public override Rational Probability(Rational x) => ProbabilityDensity(x);

    /// <summary>
    /// Probability density function
    /// </summary>
    public abstract Rational ProbabilityDensity(Rational x);

    /// <summary>Probability density accurate to <c>context.Digits</c> digits.</summary>
    public virtual Rational ProbabilityDensity(Rational x, EvaluationContext? context) => ProbabilityDensity(x);

    /// <summary>Lower end of the support, or <c>null</c> if unbounded.</summary>
    protected virtual Rational? SupportLower => null;

    /// <summary>Upper end of the support, or <c>null</c> if unbounded.</summary>
    protected virtual Rational? SupportUpper => null;

    /// <summary>Starting point of the quantile search (a location of the distribution).</summary>
    protected virtual Rational InitialGuess => Rational.Zero;

    /// <summary>
    /// Quantile $x=F^{-1}(p)$ for $0 \lt p \lt 1$: the root of $F(x)-p$, found by Newton's method
    /// $x \leftarrow x - \frac{F(x)-p}{f(x)}$ inside a bisection bracket (the iterate is replaced by the midpoint whenever
    /// Newton's step leaves the bracket; a bracket over many orders of magnitude is halved in the exponent), accurate to
    /// <c>context.Digits</c> decimal places and, below about $10^{-5}$, to as many digits relative to its size. The distribution
    /// function is evaluated with as many further digits as the flatness of $F$ at the root requires. Quantiles below
    /// $10^{-2000}$ are $0$.
    /// </summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        if (p <= Rational.Zero || p >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(p), "p must lie strictly between 0 and 1.");
        }

        int digits = DigitsOf(context);
        // close to 1 the distribution function must be told apart from p
        int work = digits + 4 + SpecialFunctions.LeadingZeros(Rational.One - p);
        var ctx = (context ?? EvaluationContext.Empty).WithDigits(work);
        var tiny = new Rational(1, 65536);
        var negligible = new Rational(BigInteger.One, BigInteger.Pow(10, 2000));
        // below 10^-5 the distribution functions keep digits relative to their value
        var size = p < tiny ? p : Rational.One;

        var x0 = InitialGuess;
        Rational lo, hi;
        if (SupportLower is { } sl)
        {
            lo = sl;
        }
        else
        {
            var step = Rational.One;
            lo = x0 - step;
            while (CumulativeProbability(lo, ctx) > p) { step *= 2; lo = x0 - step; }
        }
        if (SupportUpper is { } su)
        {
            hi = su;
        }
        else
        {
            var step = Rational.One;
            var start = SupportLower is { } l0 && x0 < l0 ? l0 : x0;
            hi = start + step;
            while (CumulativeProbability(hi, ctx) < p) { step *= 2; hi = start + step; }
        }

        var x = x0 > lo && x0 < hi ? x0 : (lo + hi) / 2;
        int shrink = 1;
        for (int iteration = 0; iteration < 1000; iteration++)
        {
            var f = CumulativeProbability(x, ctx) - p;
            var density = ProbabilityDensity(x, ctx);
            var scale = Rational.Abs(x) < tiny ? Rational.Abs(x) : Rational.One;

            // |F - p| at the level of the rounding errors: the sign says nothing about the side of the root
            if (Rational.Abs(f) <= size * new Rational(BigInteger.One, BigInteger.Pow(10, work - 2)))
            {
                int needed = density.IsPositive
                    ? digits + 4 + SpecialFunctions.LeadingZeros(scale * density / size)
                    : work;
                if (needed > work)
                {
                    work = needed;
                    ctx = ctx.WithDigits(work);
                    continue;
                }

                if (density.IsPositive || f.IsZero)
                {
                    break;
                }
            }

            if (f.IsPositive)
            {
                hi = x;
            }
            else
            {
                lo = x;
            }

            if (hi.IsPositive && hi < negligible && !lo.IsNegative)
            {
                return Rational.Zero;
            }

            var next = density.IsPositive ? x - f / density : lo;
            if (next <= lo || next >= hi)
            {
                next = Middle(lo, hi, ref shrink);
            }

            next = RationalMath.RoundRelative(next, work);
            var tol = scale * new Rational(BigInteger.One, BigInteger.Pow(10, digits + 2));
            bool done = Rational.Abs(next - x) < tol || hi - lo < tol;
            x = next;
            if (done)
            {
                break;
            }
        }
        return RationalMath.RoundRelative(x, digits);

        // the midpoint; in the exponent if the root may be many orders of magnitude below the upper end
        Rational Middle(Rational lo, Rational hi, ref int shrink)
        {
            var mean = (lo + hi) / 2;
            if (lo.IsNegative || hi >= Rational.One)
            {
                return mean;
            }

            if (lo.IsZero)
            {
                if (hi >= tiny)
                {
                    return mean;
                }

                shrink = Math.Min(2 * shrink, 4096);
                return hi / new Rational(BigInteger.One << shrink);
            }

            if (hi <= 16 * lo)
            {
                return mean;
            }

            long exponent = (lo.Numerator.GetBitLength() - lo.Denominator.GetBitLength()
                             + hi.Numerator.GetBitLength() - hi.Denominator.GetBitLength()) / 2;
            var middle = exponent < 0 ? new Rational(BigInteger.One, BigInteger.One << (int)-exponent) : new Rational(BigInteger.One << (int)exponent);
            return middle > lo && middle < hi ? middle : mean;
        }
    }
}

/// <summary>
/// Uniform distribution
/// </summary>
public partial class UniformDistribution : ContinuousDistribution
{
    /// <summary>
    /// Lower bound $a$ of the support.
    /// </summary>
    public Rational A { get; }
    /// <summary>
    /// Upper bound $b$ of the support.
    /// </summary>
    public Rational B { get; }

    /// <summary>
    /// Creates the continuous uniform distribution on $[a,b]$ with $a \lt b$.
    /// </summary>
    public UniformDistribution(Rational a, Rational b)
    {
        if (a >= b)
        {
            throw new ArgumentException("Lower bound must be less than upper bound");
        }

        A = a;
        B = b;
    }

    /// <summary>
    /// Expected value $E[X] = (a+b)/2$.
    /// </summary>
    public override Rational Mean => (A + B) / new Rational(2);
    /// <summary>
    /// Variance $\operatorname{Var}(X) = (b-a)^2/12$.
    /// </summary>
    public override Rational Variance => (B - A) * (B - A) / new Rational(12);

    /// <summary>
    /// Exact density $f(x)=\frac{1}{b-a}$ on $[a,b]$, otherwise $0$.
    /// </summary>
    public override Rational ProbabilityDensity(Rational x)
    {
        if (x < A || x > B)
        {
            return Rational.Zero;
        }

        return Rational.One / (B - A);
    }

    /// <summary>
    /// Exact distribution function $F(x)=\frac{x-a}{b-a}$ on $[a,b]$, $0$ left and $1$ right of it.
    /// </summary>
    public override Rational CumulativeProbability(Rational x)
    {
        if (x < A)
        {
            return Rational.Zero;
        }

        if (x > B)
        {
            return Rational.One;
        }

        return (x - A) / (B - A);
    }

    /// <summary>Exact quantile $a + p\,(b-a)$.</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        if (p < Rational.Zero || p > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(p), "p must lie between 0 and 1.");
        }

        return A + p * (B - A);
    }
}

/// <summary>
/// Exponential distribution
/// </summary>
public partial class ExponentialDistribution : ContinuousDistribution
{
    /// <summary>
    /// Rate parameter $\lambda \gt 0$.
    /// </summary>
    public Rational Lambda { get; }

    /// <summary>
    /// Creates an exponential distribution with rate $\lambda \gt 0$.
    /// </summary>
    public ExponentialDistribution(Rational lambda)
    {
        if (lambda <= Rational.Zero)
        {
            throw new ArgumentException("Lambda must be positive");
        }

        Lambda = lambda;
    }

    /// <summary>
    /// Expected value $E[X] = 1/\lambda$.
    /// </summary>
    public override Rational Mean => Rational.One / Lambda;
    /// <summary>
    /// Variance $\operatorname{Var}(X) = 1/\lambda^2$.
    /// </summary>
    public override Rational Variance => Rational.One / (Lambda * Lambda);

    /// <inheritdoc/>
    protected override Rational? SupportLower => Rational.Zero;
    /// <inheritdoc/>
    protected override Rational InitialGuess => Mean;

    /// <summary>
    /// Density $f(x)=\lambda e^{-\lambda x}$ for $x \ge 0$, otherwise $0$.
    /// </summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        if (x < Rational.Zero)
        {
            return Rational.Zero;
        }

        int d = DigitsOf(context);
        var log = -Lambda * x;
        return RationalMath.RoundRelative(Lambda * ExpOfLog(log, d + 4), d);
    }

    /// <summary>
    /// Distribution function $F(x)=1-e^{-\lambda x}$ for $x \ge 0$, otherwise $0$.
    /// </summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        if (x <= Rational.Zero)
        {
            return Rational.Zero;
        }

        // 1 - e^(-y) is about y for a small y: as many more places as y has leading zeros
        var y = Lambda * x;
        int d = DigitsOf(context);
        int zeros = (int)Math.Min(2000, Math.Max(0, (y.Denominator.GetBitLength() - y.Numerator.GetBitLength()) * 0.30103));
        return RationalMath.RoundRelative(Rational.One - RationalMath.Exp(-y, d + zeros + 4), d);
    }

    /// <summary>Survival function $e^{-\lambda x}$.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
        => x <= Rational.Zero ? Rational.One : ExpOfLog(-Lambda * x, DigitsOf(context));

    /// <summary>Quantile $-\ln(1-p)/\lambda$.</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        if (p <= Rational.Zero || p >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(p), "p must lie strictly between 0 and 1.");
        }

        int d = DigitsOf(context);
        int zeros = (int)Math.Min(2000, Math.Max(0, (p.Denominator.GetBitLength() - p.Numerator.GetBitLength()) * 0.30103));
        return RationalMath.RoundRelative(-RationalMath.Ln(Rational.One - p, d + zeros + 4) / Lambda, d);
    }
}

/// <summary>
/// Normal (Gaussian) distribution
/// </summary>
public partial class NormalDistribution : ContinuousDistribution
{
    /// <summary>
    /// Mean $\mu$.
    /// </summary>
    public Rational Mu { get; }
    /// <summary>
    /// Standard deviation $\sigma \gt 0$.
    /// </summary>
    public Rational Sigma { get; }

    /// <summary>
    /// Creates a normal distribution $N(\mu,\sigma^2)$ with $\sigma \gt 0$.
    /// </summary>
    public NormalDistribution(Rational mu, Rational sigma)
    {
        if (sigma <= Rational.Zero)
        {
            throw new ArgumentException("Standard deviation must be positive");
        }

        Mu = mu;
        Sigma = sigma;
    }

    /// <summary>
    /// Expected value $E[X] = \mu$.
    /// </summary>
    public override Rational Mean => Mu;
    /// <summary>
    /// Variance $\operatorname{Var}(X) = \sigma^2$.
    /// </summary>
    public override Rational Variance => Sigma * Sigma;
    /// <summary>Standard deviation $\sigma$ (exact).</summary>
    public override Rational StandardDeviation => Sigma;
    /// <inheritdoc/>
    public override Rational GetStandardDeviation(EvaluationContext? context) => Sigma;

    /// <inheritdoc/>
    protected override Rational InitialGuess => Mu;

    /// <summary>
    /// Density $f(x)=\frac{1}{\sigma\sqrt{2\pi}}\exp\left(-\frac{(x-\mu)^2}{2\sigma^2}\right)$ (accurate to 30 digits).
    /// </summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        int d = DigitsOf(context);
        var z = (x - Mu) / Sigma;
        var exponent = ExpOfLog(-z * z / 2, d + 4);
        return RationalMath.RoundRelative(exponent / (Sigma * StatSteps.Sqrt(2 * RationalMath.Pi(d + 4), d + 4)), d);
    }

    /// <summary>
    /// Distribution function $F(x)=\Phi\left(\frac{x-\mu}{\sigma}\right)=\frac12+\frac12\operatorname{erf}\left(\frac{x-\mu}{\sigma\sqrt2}\right)$
    /// (accurate to 30 digits; exactly $\frac12$ at $x=\mu$).
    /// </summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        var z = (x - Mu) / Sigma;
        if (z.IsZero)
        {
            return Rational.Half;
        }

        int d = DigitsOf(context);
        if (z.IsNegative)
        {
            // the lower tail is the mirrored upper tail, without cancellation
            return SurvivalProbability(Mu + (Mu - x), context);
        }

        // Phi(z) = 1/2 + P(1/2, z^2/2)/2 for z > 0
        return RationalMath.Round(Rational.Half + SpecialFunctions.RegularizedGammaP(Rational.Half, z * z / 2, d + 2) / 2, d);
    }

    /// <summary>Upper tail $1-F(x)$ without cancellation.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
    {
        var z = (x - Mu) / Sigma;
        if (z.IsZero)
        {
            return Rational.Half;
        }

        int d = DigitsOf(context);
        if (z.IsNegative)
        {
            return Rational.One - SurvivalProbability(Mu + (Mu - x), context);
        }

        return RationalMath.RoundRelative(SpecialFunctions.RegularizedGammaQ(Rational.Half, z * z / 2, d + 2) / 2, d);
    }

    /// <summary>
    /// Standard normal distribution (μ=0, σ=1)
    /// </summary>
    public static NormalDistribution Standard()
        => new(Rational.Zero, Rational.One);
}

/// <summary>
/// Chi-squared distribution
/// </summary>
public partial class ChiSquaredDistribution : ContinuousDistribution
{
    /// <summary>
    /// Degrees of freedom $k \ge 1$.
    /// </summary>
    public int DegreesOfFreedom { get; }

    /// <summary>
    /// Creates a chi-squared distribution with $k \ge 1$ degrees of freedom.
    /// </summary>
    public ChiSquaredDistribution(int degreesOfFreedom)
    {
        if (degreesOfFreedom <= 0)
        {
            throw new ArgumentException("Degrees of freedom must be positive");
        }

        DegreesOfFreedom = degreesOfFreedom;
    }

    /// <summary>
    /// Expected value $E[X] = k$.
    /// </summary>
    public override Rational Mean => new Rational(DegreesOfFreedom);
    /// <summary>
    /// Variance $\operatorname{Var}(X) = 2k$.
    /// </summary>
    public override Rational Variance => new Rational(2 * DegreesOfFreedom);

    /// <inheritdoc/>
    protected override Rational? SupportLower => Rational.Zero;
    /// <inheritdoc/>
    protected override Rational InitialGuess => Mean;

    /// <summary>
    /// Density $f(x)=\frac{x^{k/2-1}e^{-x/2}}{2^{k/2}\Gamma(k/2)}$ for $x \gt 0$ (accurate to 30 digits).
    /// For $k=1$ the density is unbounded at $0$ and the call throws <see cref="ArithmeticException"/> there.
    /// </summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        if (x < Rational.Zero)
        {
            return Rational.Zero;
        }

        int d = DigitsOf(context);
        var half = new Rational(DegreesOfFreedom, 2);
        if (x.IsZero)
        {
            if (DegreesOfFreedom == 1)
            {
                throw new ArithmeticException("The chi-squared density with 1 degree of freedom is unbounded at 0.");
            }

            return DegreesOfFreedom == 2 ? Rational.Half : Rational.Zero;
        }
        int w = d + 12;
        return ExpOfLog((half - Rational.One) * RationalMath.Ln(x, w) - x / 2
                        - half * RationalMath.Ln(new Rational(2), w) - SpecialFunctions.LnGamma(half, w), d);
    }

    /// <summary>
    /// Distribution function $F(x)=P(k/2,\,x/2)$ (regularised incomplete gamma function), accurate to 30 digits.
    /// </summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        if (x <= Rational.Zero)
        {
            return Rational.Zero;
        }

        return SpecialFunctions.RegularizedGammaP(new Rational(DegreesOfFreedom, 2), x / 2, DigitsOf(context));
    }

    /// <summary>Upper tail $Q(k/2,x/2)$ without cancellation (the p-value of a chi-squared statistic).</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
    {
        if (x <= Rational.Zero)
        {
            return Rational.One;
        }

        return SpecialFunctions.RegularizedGammaQ(new Rational(DegreesOfFreedom, 2), x / 2, DigitsOf(context));
    }
}

/// <summary>
/// Student's t-distribution
/// </summary>
public partial class StudentTDistribution : ContinuousDistribution
{
    /// <summary>
    /// Degrees of freedom $\nu \gt 0$ (a whole number except for Welch's test).
    /// </summary>
    public Rational Nu { get; }

    /// <summary>
    /// Degrees of freedom $\nu$ as an integer (rounded down for a fractional $\nu$).
    /// </summary>
    public int DegreesOfFreedom => (int)Rational.Floor(Nu).Numerator;

    /// <summary>
    /// Creates a Student t distribution with $\nu \ge 1$ degrees of freedom.
    /// </summary>
    public StudentTDistribution(int degreesOfFreedom)
        : this(new Rational(degreesOfFreedom))
    {
    }

    /// <summary>
    /// Creates a Student t distribution with a possibly fractional number $\nu \gt 0$ of degrees of freedom
    /// (as arises from the Welch-Satterthwaite formula).
    /// </summary>
    public StudentTDistribution(Rational nu)
    {
        if (nu <= Rational.Zero)
        {
            throw new ArgumentException("Degrees of freedom must be positive");
        }

        Nu = nu;
    }

    /// <summary>
    /// Expected value $0$ by symmetry for $\nu \gt 1$.
    /// </summary>
    /// <exception cref="InvalidOperationException">$\nu \le 1$: the integral $\int |x| f(x)\,dx$ diverges, the mean does not exist.</exception>
    public override Rational Mean => Nu > Rational.One
        ? Rational.Zero
        : throw new InvalidOperationException($"The mean of the t distribution does not exist for ν = {Nu} ≤ 1.");
    /// <summary>
    /// Variance $\nu/(\nu-2)$ for $\nu \gt 2$.
    /// </summary>
    /// <exception cref="InvalidOperationException">$\nu \le 2$: the second moment is infinite (or undefined).</exception>
    public override Rational Variance => Nu > new Rational(2)
        ? Nu / (Nu - new Rational(2))
        : throw new InvalidOperationException($"The variance of the t distribution does not exist for ν = {Nu} ≤ 2.");

    /// <summary>
    /// Density $f(x)=\frac{\Gamma\left(\frac{\nu+1}{2}\right)}{\sqrt{\nu\pi}\,\Gamma\left(\frac{\nu}{2}\right)}\left(1+\frac{x^2}{\nu}\right)^{-(\nu+1)/2}$ (accurate to 30 digits).
    /// </summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        int d = DigitsOf(context);
        int w = d + 6;
        // Gamma(nu/2) alone has about nu log10(nu) / 2 digits, the ratio is about sqrt(nu/2): take it from the logarithms
        var ratio = Nu > new Rational(200)
            ? RationalMath.Exp(SpecialFunctions.LnGamma((Nu + Rational.One) / 2, w + 4) - SpecialFunctions.LnGamma(Nu / 2, w + 4), w)
            : SpecialFunctions.Gamma((Nu + Rational.One) / 2, w) / SpecialFunctions.Gamma(Nu / 2, w);
        var constant = ratio / StatSteps.Sqrt(Nu * RationalMath.Pi(w), w);
        var square = Rational.One + x * x / Nu;
        var exponent = (Nu + Rational.One) / 2;
        // the power is about 10^-zeros: as many more places, so that the far tail is not rounded to 0
        double zeros = exponent.ToDouble() * RationalMath.ApproximateLn(square) / Math.Log(10);
        if (zeros > 2000)
        {
            return Rational.Zero;
        }

        // a whole exponent would be raised exactly, with nu times the digits of the base: from 100 on by the logarithm
        int places = w + (int)zeros;
        var power = exponent > new Rational(100)
            ? SpecialFunctions.ExpRelative(-exponent * RationalMath.Ln(square, places + 6 + SpecialFunctions.LeadingZeros(Rational.One / exponent)), places)
            : RationalMath.Pow(square, -exponent, places);
        return RationalMath.RoundRelative(constant * power, d);
    }

    /// <summary>
    /// Distribution function $F(t)=1-\tfrac12 I_{\nu/(\nu+t^2)}\bigl(\tfrac\nu2,\tfrac12\bigr)$ for $t \gt 0$ (regularised incomplete Beta
    /// function, symmetric for $t \lt 0$), accurate to 30 digits; exactly $\frac12$ at $0$.
    /// </summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        if (x.IsZero)
        {
            return Rational.Half;
        }

        int d = DigitsOf(context);
        var tail = SpecialFunctions.RegularizedBeta(Nu / (Nu + x * x), Nu / 2, Rational.Half, d + 2) / 2;   // P(T > |x|)
        return RationalMath.RoundRelative(x.IsPositive ? Rational.One - tail : tail, d);
    }

    /// <summary>Upper tail $P(T \gt t)$ without cancellation.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
    {
        if (x.IsZero)
        {
            return Rational.Half;
        }

        int d = DigitsOf(context);
        var tail = SpecialFunctions.RegularizedBeta(Nu / (Nu + x * x), Nu / 2, Rational.Half, d + 2) / 2;
        return RationalMath.RoundRelative(x.IsPositive ? tail : Rational.One - tail, d);
    }
}

/// <summary>
/// F-distribution (Fisher-Snedecor)
/// </summary>
public partial class FDistribution : ContinuousDistribution
{
    /// <summary>
    /// Numerator degrees of freedom $d_1 \ge 1$.
    /// </summary>
    public int D1 { get; }
    /// <summary>
    /// Denominator degrees of freedom $d_2 \ge 1$.
    /// </summary>
    public int D2 { get; }

    /// <summary>
    /// Creates an F distribution with $d_1$ and $d_2$ degrees of freedom.
    /// </summary>
    public FDistribution(int d1, int d2)
    {
        if (d1 <= 0 || d2 <= 0)
        {
            throw new ArgumentException("Degrees of freedom must be positive");
        }

        D1 = d1;
        D2 = d2;
    }

    /// <summary>
    /// Expected value $d_2/(d_2-2)$ for $d_2 \gt 2$.
    /// </summary>
    /// <exception cref="InvalidOperationException">$d_2 \le 2$: the mean is infinite.</exception>
    public override Rational Mean => D2 > 2
        ? new Rational(D2) / new Rational(D2 - 2)
        : throw new InvalidOperationException($"The mean of the F distribution does not exist for d2 = {D2} ≤ 2.");

    /// <summary>
    /// Variance $\frac{2d_2^2(d_1+d_2-2)}{d_1(d_2-2)^2(d_2-4)}$ for $d_2 \gt 4$.
    /// </summary>
    /// <exception cref="InvalidOperationException">$d_2 \le 4$: the variance is infinite or undefined.</exception>
    public override Rational Variance
    {
        get
        {
            if (D2 <= 4)
            {
                throw new InvalidOperationException($"The variance of the F distribution does not exist for d2 = {D2} ≤ 4.");
            }

            var num = new Rational(2 * D2 * D2 * (D1 + D2 - 2));
            var den = new Rational(D1 * (D2 - 2) * (D2 - 2) * (D2 - 4));
            return num / den;
        }
    }

    /// <inheritdoc/>
    protected override Rational? SupportLower => Rational.Zero;
    /// <inheritdoc/>
    protected override Rational InitialGuess => Rational.One;

    /// <summary>
    /// Density $f(x)=\frac{1}{B(d_1/2,d_2/2)}\left(\frac{d_1}{d_2}\right)^{d_1/2}x^{d_1/2-1}\left(1+\frac{d_1}{d_2}x\right)^{-(d_1+d_2)/2}$ for $x \gt 0$
    /// (accurate to 30 digits). For $d_1=1$ the density is unbounded at $0$ and the call throws <see cref="ArithmeticException"/> there.
    /// </summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        if (x < Rational.Zero)
        {
            return Rational.Zero;
        }

        int d = DigitsOf(context);
        int w = d + 6;
        if (x.IsZero)
        {
            if (D1 == 1)
            {
                throw new ArithmeticException("The F density with d1 = 1 is unbounded at 0.");
            }

            if (D1 > 2)
            {
                return Rational.Zero;
            }
        }
        var a = new Rational(D1, 2);
        var b = new Rational(D2, 2);
        var ratio = new Rational(D1, D2);
        var log = a * RationalMath.Ln(ratio, w) - (a + b) * RationalMath.Ln(Rational.One + ratio * x, w)
                  + SpecialFunctions.LnGamma(a + b, w) - SpecialFunctions.LnGamma(a, w) - SpecialFunctions.LnGamma(b, w);
        if (!x.IsZero)
        {
            log += (a - Rational.One) * RationalMath.Ln(x, w);
        }

        return ExpOfLog(log, d);
    }

    /// <summary>
    /// Distribution function $F(x)=I_{d_1x/(d_1x+d_2)}\bigl(\tfrac{d_1}2,\tfrac{d_2}2\bigr)$ (regularised incomplete Beta function), accurate to 30 digits.
    /// </summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        if (x <= Rational.Zero)
        {
            return Rational.Zero;
        }

        var dx = new Rational(D1) * x;
        return SpecialFunctions.RegularizedBeta(dx / (dx + new Rational(D2)), new Rational(D1, 2), new Rational(D2, 2), DigitsOf(context));
    }

    /// <summary>Upper tail $P(F \gt x)$ without cancellation (the p-value of an F statistic).</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
    {
        if (x <= Rational.Zero)
        {
            return Rational.One;
        }

        var d2 = new Rational(D2);
        var dx = new Rational(D1) * x;
        return SpecialFunctions.RegularizedBeta(d2 / (dx + d2), new Rational(D2, 2), new Rational(D1, 2), DigitsOf(context));
    }
}

/// <summary>
/// Gamma distribution with shape $\alpha$ and rate $\beta$ (density $\frac{\beta^\alpha}{\Gamma(\alpha)}x^{\alpha-1}e^{-\beta x}$).
/// </summary>
public partial class GammaDistribution : ContinuousDistribution
{
    /// <summary>Shape $\alpha \gt 0$.</summary>
    public Rational Shape { get; }
    /// <summary>Rate $\beta \gt 0$ (the reciprocal of the scale).</summary>
    public Rational Rate { get; }

    /// <summary>Creates the gamma distribution with shape $\alpha \gt 0$ and rate $\beta \gt 0$.</summary>
    public GammaDistribution(Rational shape, Rational rate)
    {
        if (shape <= Rational.Zero || rate <= Rational.Zero)
        {
            throw new ArgumentException("Shape and rate must be positive");
        }

        Shape = shape;
        Rate = rate;
    }

    /// <summary>Expected value $\alpha/\beta$.</summary>
    public override Rational Mean => Shape / Rate;
    /// <summary>Variance $\alpha/\beta^2$.</summary>
    public override Rational Variance => Shape / (Rate * Rate);

    /// <inheritdoc/>
    protected override Rational? SupportLower => Rational.Zero;
    /// <inheritdoc/>
    protected override Rational InitialGuess => Mean;

    /// <summary>Density $\frac{\beta^\alpha}{\Gamma(\alpha)}x^{\alpha-1}e^{-\beta x}$ for $x \gt 0$ (unbounded at $0$ for $\alpha \lt 1$).</summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        if (x < Rational.Zero)
        {
            return Rational.Zero;
        }

        int d = DigitsOf(context);
        int w = d + 6;
        if (x.IsZero)
        {
            if (Shape < Rational.One)
            {
                throw new ArithmeticException("The gamma density with shape < 1 is unbounded at 0.");
            }

            if (Shape > Rational.One)
            {
                return Rational.Zero;
            }

            return Rate;
        }
        return ExpOfLog(Shape * RationalMath.Ln(Rate, w) + (Shape - Rational.One) * RationalMath.Ln(x, w)
                        - Rate * x - SpecialFunctions.LnGamma(Shape, w), d);
    }

    /// <summary>Distribution function $P(\alpha,\beta x)$ (regularised incomplete gamma function).</summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
        => x <= Rational.Zero ? Rational.Zero : SpecialFunctions.RegularizedGammaP(Shape, Rate * x, DigitsOf(context));

    /// <summary>Upper tail $Q(\alpha,\beta x)$.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
        => x <= Rational.Zero ? Rational.One : SpecialFunctions.RegularizedGammaQ(Shape, Rate * x, DigitsOf(context));
}

/// <summary>
/// Beta distribution on $[0,1]$ with shape parameters $a,b$ (density $\frac{x^{a-1}(1-x)^{b-1}}{B(a,b)}$).
/// </summary>
public partial class BetaDistribution : ContinuousDistribution
{
    /// <summary>Shape $a \gt 0$.</summary>
    public Rational A { get; }
    /// <summary>Shape $b \gt 0$.</summary>
    public Rational B { get; }

    /// <summary>Creates the beta distribution with $a,b \gt 0$.</summary>
    public BetaDistribution(Rational a, Rational b)
    {
        if (a <= Rational.Zero || b <= Rational.Zero)
        {
            throw new ArgumentException("Shape parameters must be positive");
        }

        A = a;
        B = b;
    }

    /// <summary>Expected value $\frac{a}{a+b}$.</summary>
    public override Rational Mean => A / (A + B);
    /// <summary>Variance $\frac{ab}{(a+b)^2(a+b+1)}$.</summary>
    public override Rational Variance => A * B / ((A + B) * (A + B) * (A + B + Rational.One));

    /// <inheritdoc/>
    protected override Rational? SupportLower => Rational.Zero;
    /// <inheritdoc/>
    protected override Rational? SupportUpper => Rational.One;
    /// <inheritdoc/>
    protected override Rational InitialGuess => Mean;

    /// <summary>Density $\frac{x^{a-1}(1-x)^{b-1}}{B(a,b)}$ on $(0,1)$, otherwise $0$ (at the end points: exact limit, or an exception if unbounded).</summary>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc cref="ProbabilityDensity(Rational)"/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        if (x < Rational.Zero || x > Rational.One)
        {
            return Rational.Zero;
        }

        int d = DigitsOf(context);
        int w = d + 6;
        if (x.IsZero || x == Rational.One)
        {
            var shape = x.IsZero ? A : B;
            if (shape < Rational.One)
            {
                throw new ArithmeticException("The beta density is unbounded at this end point.");
            }

            if (shape > Rational.One)
            {
                return Rational.Zero;
            }
        }
        var log = SpecialFunctions.LnGamma(A + B, w) - SpecialFunctions.LnGamma(A, w) - SpecialFunctions.LnGamma(B, w);
        if (!x.IsZero)
        {
            log += (A - Rational.One) * RationalMath.Ln(x, w);
        }

        if (x != Rational.One)
        {
            log += (B - Rational.One) * RationalMath.Ln(Rational.One - x, w);
        }

        return ExpOfLog(log, d);
    }

    /// <summary>Distribution function $I_x(a,b)$ (regularised incomplete beta function).</summary>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc cref="CumulativeProbability(Rational)"/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
        => SpecialFunctions.RegularizedBeta(x, A, B, DigitsOf(context));
}
