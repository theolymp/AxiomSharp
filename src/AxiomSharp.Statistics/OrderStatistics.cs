using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>
/// The distribution of finitely many rational values with rational probabilities. Everything is exact.
/// </summary>
public sealed class FiniteDistribution : DiscreteDistribution
{
    private readonly Rational[] _values;
    private readonly Rational[] _probabilities;

    /// <summary>Creates the distribution; equal values are merged and values of probability $0$ dropped.</summary>
    public FiniteDistribution(IReadOnlyList<Rational> values, IReadOnlyList<Rational> probabilities)
    {
        if (values.Count != probabilities.Count)
        {
            throw new ArgumentException("One probability per value is needed", nameof(probabilities));
        }

        ProbabilityVector.Validate(probabilities, nameof(probabilities));
        var merged = values.Zip(probabilities).Where(x => !x.Second.IsZero).GroupBy(x => x.First, x => x.Second)
            .OrderBy(g => g.Key).ToList();
        _values = [.. merged.Select(g => g.Key)];
        _probabilities = [.. merged.Select(g => g.Aggregate(Rational.Zero, (s, p) => s + p))];
    }

    /// <summary>The values with positive probability, ascending.</summary>
    public IReadOnlyList<Rational> Values => _values;

    /// <summary>The probabilities of <see cref="Values"/>.</summary>
    public IReadOnlyList<Rational> Probabilities => _probabilities;

    private Rational Expect(Func<Rational, Rational> f)
    {
        var sum = Rational.Zero;
        for (int i = 0; i < _values.Length; i++)
        {
            sum += _probabilities[i] * f(_values[i]);
        }

        return sum;
    }

    /// <inheritdoc/>
    public override Rational Mean => Expect(x => x);

    /// <inheritdoc/>
    public override Rational Variance
    {
        get
        {
            var mean = Mean;
            return Expect(x => (x - mean) * (x - mean));
        }
    }

    /// <inheritdoc/>
    public override Rational ProbabilityMass(Rational x)
    {
        int i = Array.BinarySearch(_values, x);
        return i < 0 ? Rational.Zero : _probabilities[i];
    }

    /// <inheritdoc/>
    public override Rational CumulativeProbability(Rational x)
    {
        var sum = Rational.Zero;
        for (int i = 0; i < _values.Length && _values[i] <= x; i++)
        {
            sum += _probabilities[i];
        }

        return sum;
    }

    /// <summary>The smallest value $x$ with $P(X\le x)\ge p$ ($0\le p\le1$).</summary>
    public override Rational Quantile(Rational p, EvaluationContext? context = null)
    {
        if (p < Rational.Zero || p > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(p), "p must lie between 0 and 1.");
        }

        var sum = Rational.Zero;
        for (int i = 0; i < _values.Length; i++)
        {
            sum += _probabilities[i];
            if (sum >= p)
            {
                return _values[i];
            }
        }

        return _values[^1];
    }

    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        return Moments.Const(Expect(x => Counting.Pow(x, k)));
    }

    /// <inheritdoc/>
    public override GeneratingFunction MomentGeneratingFunction(Expression t)
    {
        Expression sum = Moments.Const(0);
        for (int i = 0; i < _values.Length; i++)
        {
            sum += Moments.Const(_probabilities[i]) * Expression.Exp((Moments.Const(_values[i]) * t).Simplify());
        }

        return new GeneratingFunction(sum.Simplify(), Condition.True);
    }

    /// <summary>
    /// The distribution of the $k$-th smallest of $n$ independent copies:
    /// $P(X_{(k)}\le x)=\sum_{j=k}^{n}\binom{n}{j}F(x)^j(1-F(x))^{n-j}$.
    /// </summary>
    public FiniteDistribution OrderStatistic(int k, int n)
    {
        OrderStatisticMath.Check(k, n);
        var cumulative = Rational.Zero;
        var previous = Rational.Zero;
        var result = new Rational[_values.Length];
        for (int i = 0; i < _values.Length; i++)
        {
            cumulative += _probabilities[i];
            var next = OrderStatisticMath.AtLeast(cumulative, k, n);
            result[i] = next - previous;
            previous = next;
        }

        return new FiniteDistribution(_values, result);
    }
}

internal static class OrderStatisticMath
{
    public static void Check(int k, int n)
    {
        if (n < 1 || k < 1 || k > n)
        {
            throw new ArgumentOutOfRangeException(nameof(k), "An order statistic needs 1 <= k <= n.");
        }

        if (n > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(n), "Samples of more than 1000 are not supported.");
        }
    }

    // probability that at least k of n independent events of probability f occur
    public static Rational AtLeast(Rational f, int k, int n) => BinomialSum(f, Rational.One - f, k, n, n);

    // sum of C(n,j) u^j v^(n-j) for j = from..to over one common denominator (no gcd per term)
    public static Rational BinomialSum(Rational u, Rational v, int from, int to, int n)
    {
        var a = u.Numerator * v.Denominator;
        var c = v.Numerator * u.Denominator;
        var q = u.Denominator * v.Denominator;
        var common = BigInteger.GreatestCommonDivisor(BigInteger.GreatestCommonDivisor(a, c), q);
        (a, c, q) = (a / common, c / common, q / common);
        var binomial = Counting.Choose(n, from);
        var power = BigInteger.One;
        var sum = BigInteger.Zero;
        for (int j = from; j <= to; j++)
        {
            sum = sum * c + binomial * power;
            power *= a;
            binomial = binomial * (n - j) / (j + 1);
        }

        return new Rational(sum * BigInteger.Pow(a, from) * BigInteger.Pow(c, n - to), BigInteger.Pow(q, n));
    }
}

/// <summary>
/// The $k$-th smallest of $n$ independent uniform values on $[a,b]$: $a+(b-a)B$ with $B\sim$ Beta$(k,n-k+1)$.
/// Density, distribution function and moments are exact.
/// </summary>
public sealed class UniformOrderStatistic : ContinuousDistribution
{
    /// <summary>Which order statistic ($1$ is the minimum).</summary>
    public int K { get; }

    /// <summary>Sample size.</summary>
    public int N { get; }

    /// <summary>Lower end $a$.</summary>
    public Rational A { get; }

    /// <summary>Upper end $b$.</summary>
    public Rational B { get; }

    /// <summary>Creates the distribution; by default the sample is uniform on $[0,1]$.</summary>
    public UniformOrderStatistic(int k, int n, Rational? a = null, Rational? b = null)
    {
        OrderStatisticMath.Check(k, n);
        (K, N, A, B) = (k, n, a ?? Rational.Zero, b ?? Rational.One);
        if (A >= B)
        {
            throw new ArgumentException("Need a < b");
        }
    }

    /// <inheritdoc/>
    public override Rational Mean => A + (B - A) * new Rational(K, N + 1);

    /// <inheritdoc/>
    public override Rational Variance => (B - A) * (B - A) * new Rational((long)K * (N - K + 1), (long)(N + 1) * (N + 1) * (N + 2));

    /// <inheritdoc/>
    protected override Rational? SupportLower => A;

    /// <inheritdoc/>
    protected override Rational? SupportUpper => B;

    /// <inheritdoc/>
    protected override Rational InitialGuess => Mean;

    /// <inheritdoc/>
    public override Rational ProbabilityDensity(Rational x)
    {
        if (x < A || x > B)
        {
            return Rational.Zero;
        }

        var u = (x - A) / (B - A);
        return K * Counting.Choose(N, K) * Counting.Pow(u, K - 1) * Counting.Pow(Rational.One - u, N - K) / (B - A);
    }

    /// <inheritdoc/>
    public override Rational CumulativeProbability(Rational x)
        => x <= A ? Rational.Zero : x >= B ? Rational.One : OrderStatisticMath.AtLeast((x - A) / (B - A), K, N);

    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        var sum = Rational.Zero;
        var unit = Rational.One;    // E[B^j] = prod (k + i) / (n + 1 + i)
        for (int j = 0; j <= k; j++)
        {
            sum += Counting.Choose(k, j) * Counting.Pow(A, k - j) * Counting.Pow(B - A, j) * unit;
            unit *= new Rational(K + j, N + 1 + j);
        }

        return Moments.Const(sum);
    }
}

/// <summary>
/// The $k$-th smallest of $n$ independent exponential values with rate $\lambda$. By Rényi's representation it is a sum of
/// independent exponentials with rates $i\lambda$, $i=n-k+1,\dots,n$, so its moments are exact.
/// </summary>
public sealed class ExponentialOrderStatistic : ContinuousDistribution
{
    /// <summary>Which order statistic ($1$ is the minimum).</summary>
    public int K { get; }

    /// <summary>Sample size.</summary>
    public int N { get; }

    /// <summary>Rate of the sample.</summary>
    public Rational Lambda { get; }

    /// <summary>Creates the distribution.</summary>
    public ExponentialOrderStatistic(int k, int n, Rational lambda)
    {
        OrderStatisticMath.Check(k, n);
        if (lambda <= Rational.Zero)
        {
            throw new ArgumentException("Lambda must be positive");
        }

        (K, N, Lambda) = (k, n, lambda);
    }

    // sum of 1 / (i lambda)^r over the spacings
    private Rational PowerSum(int r)
    {
        var sum = Rational.Zero;
        for (int i = N - K + 1; i <= N; i++)
        {
            sum += Rational.One / Counting.Pow(i * Lambda, r);
        }

        return sum;
    }

    /// <inheritdoc/>
    public override Rational Mean => PowerSum(1);

    /// <inheritdoc/>
    public override Rational Variance => PowerSum(2);

    /// <inheritdoc/>
    protected override Rational? SupportLower => Rational.Zero;

    /// <inheritdoc/>
    protected override Rational InitialGuess => Mean;

    /// <inheritdoc/>
    public override Expression RawMoment(int k)
    {
        CheckOrder(k);
        // cumulants kappa_r = (r-1)! sum 1/(i lambda)^r; m_j = sum_r C(j-1, r-1) kappa_r m_(j-r)
        var m = new Rational[k + 1];
        m[0] = Rational.One;
        for (int j = 1; j <= k; j++)
        {
            for (int r = 1; r <= j; r++)
            {
                m[j] += Counting.Choose(j - 1, r - 1) * Counting.Factorial(r - 1) * PowerSum(r) * m[j - r];
            }
        }

        return Moments.Const(m[k]);
    }

    /// <inheritdoc/>
    public override Rational ProbabilityDensity(Rational x) => ProbabilityDensity(x, null);

    /// <inheritdoc/>
    public override Rational ProbabilityDensity(Rational x, EvaluationContext? context)
    {
        if (x < Rational.Zero)
        {
            return Rational.Zero;
        }

        int d = DigitsOf(context);
        var y = Lambda * x;
        // n C(n-1,k-1) lambda (1 - e^-y)^(k-1) e^(-(n-k+1) y)
        var f = K == 1 ? Rational.One : Counting.Pow(Below(y, d + 8), K - 1);
        var tail = ExpOfLog(-(N - K + 1) * y, d + 8);
        return RationalMath.RoundRelative(K * Counting.Choose(N, K) * Lambda * f * tail, d);
    }

    // 1 - e^-y with a relative accuracy of d digits, rounded so that powers stay short
    private static Rational Below(Rational y, int d)
    {
        if (y.IsZero)
        {
            return Rational.Zero;
        }

        int zeros = (int)Math.Min(2000, Math.Max(0, (y.Denominator.GetBitLength() - y.Numerator.GetBitLength()) * 0.30103));
        return RationalMath.RoundRelative(Rational.One - RationalMath.Exp(-y, d + zeros + 4), d + 4);
    }

    /// <inheritdoc/>
    public override Rational CumulativeProbability(Rational x) => CumulativeProbability(x, null);

    /// <inheritdoc/>
    public override Rational CumulativeProbability(Rational x, EvaluationContext? context)
    {
        if (x <= Rational.Zero)
        {
            return Rational.Zero;
        }

        int d = DigitsOf(context);
        var y = Lambda * x;
        // all terms are positive, so relative accuracy of the factors carries over to the sum
        var below = Below(y, d + 8);
        var above = ExpOfLog(-y, d + 8);
        return RationalMath.RoundRelative(OrderStatisticMath.BinomialSum(below, above, K, N, N), d);
    }

    /// <summary>Survival function: the probability that fewer than $k$ values are at most $x$, summed without cancellation.</summary>
    public override Rational SurvivalProbability(Rational x, EvaluationContext? context = null)
    {
        if (x <= Rational.Zero)
        {
            return Rational.One;
        }

        int d = DigitsOf(context);
        var y = Lambda * x;
        return RationalMath.RoundRelative(OrderStatisticMath.BinomialSum(Below(y, d + 8), ExpOfLog(-y, d + 8), 0, K - 1, N), d);
    }
}
