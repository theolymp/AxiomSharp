namespace AxiomSharp.Statistics;

/// <summary>
/// Maximum likelihood estimators in closed form. Data that admit no estimate (outside the support, or a likelihood
/// without a maximum in the parameter range) throw <see cref="ArgumentException"/>. Cauchy, logistic and triangular
/// distributions have no closed form and are not offered.
/// </summary>
public static class MaximumLikelihood
{
    private static Rational[] Data(IEnumerable<Rational> data)
    {
        var list = data.ToArray();
        return list.Length > 0 ? list : throw new ArgumentException("At least one observation is needed", nameof(data));
    }

    private static Rational[] Integers(IEnumerable<Rational> data, long minimum, long maximum = long.MaxValue)
    {
        var list = Data(data);
        return list.All(x => x.IsInteger && x >= minimum && x <= maximum)
            ? list
            : throw new ArgumentException($"The observations must be integers from {minimum} to {maximum}", nameof(data));
    }

    private static Rational[] Positive(IEnumerable<Rational> data)
    {
        var list = Data(data);
        return list.All(x => x > Rational.Zero) ? list : throw new ArgumentException("The observations must be positive", nameof(data));
    }

    private static void NotConstant(Rational[] list)
    {
        if (list.All(x => x == list[0]))
        {
            throw new ArgumentException("All observations are equal: the likelihood has no maximum", nameof(list));
        }
    }

    private static Rational Average(Rational[] list) => list.Aggregate(Rational.Zero, (s, x) => s + x) / list.Length;

    private static Expression Constant(Rational value) => Expression.Constant(value);

    /// <summary>$\hat p=\bar x$ for observations $0$ or $1$.</summary>
    public static Rational Bernoulli(IEnumerable<Rational> data) => Average(Integers(data, 0, 1));

    /// <summary>$\hat p=\bar x/n$ for a known number of trials $n\ge1$.</summary>
    public static Rational Binomial(IEnumerable<Rational> data, int trials)
    {
        if (trials < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(trials), "The number of trials must be at least 1.");
        }

        return Average(Integers(data, 0, trials)) / trials;
    }

    /// <summary>$\hat\lambda=\bar x$ for counts that are not all $0$.</summary>
    public static Rational Poisson(IEnumerable<Rational> data)
    {
        var mean = Average(Integers(data, 0));
        return mean.IsZero ? throw new ArgumentException("All counts are 0: no estimate with λ > 0 exists", nameof(data)) : mean;
    }

    /// <summary>$\hat p=1/\bar x$ for numbers of trials until the first success ($x\ge1$).</summary>
    public static Rational Geometric(IEnumerable<Rational> data) => Rational.One / Average(Integers(data, 1));

    /// <summary>$\hat p=r/\bar x$ for numbers of trials until the $r$-th success, $r$ known.</summary>
    public static Rational NegativeBinomial(IEnumerable<Rational> data, int successes)
    {
        if (successes < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(successes), "The number of successes must be at least 1.");
        }

        return successes / Average(Integers(data, successes));
    }

    /// <summary>Category probabilities $\hat p_i=c_i/\sum_jc_j$ from the total counts of the categories.</summary>
    public static IReadOnlyList<Rational> Multinomial(IEnumerable<Rational> counts)
    {
        var list = Integers(counts, 0);
        var total = list.Aggregate(Rational.Zero, (s, x) => s + x);
        return total.IsZero
            ? throw new ArgumentException("At least one count must be positive", nameof(counts))
            : [.. list.Select(c => c / total)];
    }

    /// <summary>$a=\min x_i$, $b=\max x_i$ for the uniform distribution on the integers $a..b$.</summary>
    public static (Rational A, Rational B) DiscreteUniform(IEnumerable<Rational> data)
    {
        var list = Integers(data, long.MinValue);
        return (list.Min(), list.Max());
    }

    /// <summary>$\hat a=\min x_i$, $\hat b=\max x_i$; needs two different observations.</summary>
    public static (Rational A, Rational B) Uniform(IEnumerable<Rational> data)
    {
        var list = Data(data);
        NotConstant(list);
        return (list.Min(), list.Max());
    }

    /// <summary>$\hat\mu=\bar x$, $\hat\sigma^2=\frac1n\sum(x_i-\bar x)^2$; needs two different observations.</summary>
    public static (Rational Mean, Rational Variance) Normal(IEnumerable<Rational> data)
    {
        var list = Data(data);
        NotConstant(list);
        var mean = Average(list);
        return (mean, Average([.. list.Select(x => (x - mean) * (x - mean))]));
    }

    /// <summary>$\hat\lambda=1/\bar x$ for non-negative observations that are not all $0$.</summary>
    public static Rational Exponential(IEnumerable<Rational> data)
    {
        var list = Data(data);
        if (list.Any(x => x < Rational.Zero) || list.All(x => x.IsZero))
        {
            throw new ArgumentException("The observations must be non-negative and not all 0", nameof(data));
        }

        return Rational.One / Average(list);
    }

    /// <summary>Rate $\hat\beta=\alpha/\bar x$ of a gamma distribution with known shape $\alpha$.</summary>
    public static Rational GammaRate(IEnumerable<Rational> data, Rational shape)
    {
        if (shape <= Rational.Zero)
        {
            throw new ArgumentException("The shape must be positive", nameof(shape));
        }

        return shape / Average(Positive(data));
    }

    /// <summary>
    /// Scale $\hat\lambda=\bigl(\frac1n\sum x_i^k\bigr)^{1/k}$ of a Weibull distribution with known integer shape $k$.
    /// </summary>
    public static Expression WeibullScale(IEnumerable<Rational> data, int shape)
    {
        if (shape < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(shape), "The shape must be a positive integer.");
        }

        var power = Average([.. Positive(data).Select(x => Counting.Pow(x, shape))]);
        return Expression.Pow(Constant(power), Constant(new Rational(1, shape))).Simplify();
    }

    /// <summary>
    /// $\hat x_m=\min x_i$ and $\hat\alpha=n/\sum\ln(x_i/\hat x_m)$ of a Pareto distribution; needs two different
    /// observations.
    /// </summary>
    public static (Rational Minimum, Expression Shape) Pareto(IEnumerable<Rational> data)
    {
        var list = Positive(data);
        NotConstant(list);
        var minimum = list.Min();
        var product = list.Aggregate(Rational.One, (p, x) => p * (x / minimum));
        return (minimum, (Constant(list.Length) / Expression.Log(Constant(product))).Simplify());
    }

    /// <summary>
    /// $\hat\mu=\frac1n\sum\ln x_i$ and $\hat\sigma^2=\frac1n\sum(\ln x_i-\hat\mu)^2$ of a log-normal distribution; needs two
    /// different observations.
    /// </summary>
    public static (Expression Mu, Expression Variance) LogNormal(IEnumerable<Rational> data)
    {
        var list = Positive(data);
        NotConstant(list);
        var weight = Constant(new Rational(1, list.Length));
        var mu = (weight * Expression.Log(Constant(list.Aggregate(Rational.One, (p, x) => p * x)))).Simplify();
        Expression sum = Constant(0);
        foreach (var x in list)
        {
            var deviation = Expression.Log(Constant(x)) - mu;
            sum += deviation * deviation;
        }

        return (mu, (weight * sum).Simplify());
    }

    /// <summary>
    /// Location (a median) and scale $\hat b=\frac1n\sum\lvert x_i-\hat\mu\rvert$ of a Laplace distribution; needs two
    /// different observations. For an even number of observations every point between the two middle ones maximises the
    /// likelihood; their midpoint is returned.
    /// </summary>
    public static (Rational Location, Rational Scale) Laplace(IEnumerable<Rational> data)
    {
        var list = Data(data);
        NotConstant(list);
        Array.Sort(list);
        var median = (list[(list.Length - 1) / 2] + list[list.Length / 2]) / 2;
        return (median, Average([.. list.Select(x => Rational.Abs(x - median))]));
    }
}
