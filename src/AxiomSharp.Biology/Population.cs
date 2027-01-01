using AxiomSharp.LinearAlgebra;
using AxiomSharp.Statistics;

namespace AxiomSharp.Biology;

/// <summary>A population of fixed size with two alleles: how many copies carry the allele A is a Markov chain with the ends $0$ and all.</summary>
public abstract record PopulationModel
{
    private const int ChainLimit = 200;

    private protected PopulationModel(int copies, Expression fitness)
    {
        ArgumentNullException.ThrowIfNull(fitness);
        ArgumentOutOfRangeException.ThrowIfLessThan(copies, 1);
        Copies = copies;
        Fitness = fitness.Simplify();
        if (Fitness is ConstantExpression { Value: var r } && r <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(fitness), $"The fitness {r} must be positive.");
        }
    }

    /// <summary>Number of gene copies in the population.</summary>
    public int Copies { get; }

    /// <summary>Fitness of the allele A relative to the other one; $1$ is neutral.</summary>
    public Expression Fitness { get; }

    /// <summary>The probability that A takes over, starting from <paramref name="count"/> copies.</summary>
    public abstract Expression FixationProbability(int count = 1);

    /// <summary>Expected number of steps until one allele is lost.</summary>
    public abstract Expression ExpectedAbsorptionTime(int count = 1);

    /// <summary>The chain of the number of copies of A.</summary>
    /// <exception cref="NotSupportedException">The fitness contains letters, or there are more than 200 copies.</exception>
    public MarkovChain Chain()
    {
        var r = NumericFitness();
        if (Copies > ChainLimit)
        {
            throw new NotSupportedException($"The exact chain is limited to {ChainLimit} copies.");
        }

        var matrix = new Rational[Copies + 1, Copies + 1];
        matrix[0, 0] = Rational.One;
        matrix[Copies, Copies] = Rational.One;
        for (var i = 1; i < Copies; i++)
        {
            Row(matrix, i, r);
        }

        return new MarkovChain(matrix);
    }

    /// <summary>
    /// Expected heterozygosity $2p(1-p)$ with $p$ the share of A, after $0,1,\dots,$ <paramref name="steps"/> steps.
    /// </summary>
    public virtual ImmutableArray<Rational> Heterozygosity(int count, int steps)
    {
        CheckCount(count);
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        var chain = Chain();
        var distribution = new Rational[Copies + 1];
        distribution[count] = Rational.One;
        var result = ImmutableArray.CreateBuilder<Rational>(steps + 1);
        for (var t = 0; t <= steps; t++)
        {
            var h = Rational.Zero;
            for (var i = 1; i < Copies; i++)
            {
                h += distribution[i] * new Rational(2L * i * (Copies - i), (long)Copies * Copies);
            }

            result.Add(h);
            if (t < steps)
            {
                distribution = [.. chain.DistributionAfter(distribution, 1)];
            }
        }

        return result.ToImmutable();
    }

    private protected abstract void Row(Rational[,] matrix, int count, Rational fitness);

    private protected Rational NumericFitness() => Fitness is ConstantExpression { Value: var r }
        ? r
        : throw new NotSupportedException($"The chain needs a rational fitness, not {Fitness}.");

    private protected void CheckCount(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, Copies);
    }

    // heterozygosity shrinks by the same factor in every neutral step
    private protected ImmutableArray<Rational> NeutralDecay(int count, int steps, Rational factor)
    {
        CheckCount(count);
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        var h = new Rational(2L * count * (Copies - count), (long)Copies * Copies);
        var result = ImmutableArray.CreateBuilder<Rational>(steps + 1);
        for (var t = 0; t <= steps; t++)
        {
            result.Add(h);
            h *= factor;
        }

        return result.ToImmutable();
    }

    private protected bool IsNeutral => Fitness is ConstantExpression { Value: var r } && r == Rational.One;
}

/// <summary>
/// The Moran process: in each step one copy is chosen to reproduce in proportion to fitness and one, chosen evenly, dies.
/// </summary>
public sealed record Moran : PopulationModel
{
    /// <summary>A population of <paramref name="copies"/> individuals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No individual, or a numeric fitness that is not positive.</exception>
    public Moran(int copies, Expression fitness)
        : base(copies, fitness)
    {
    }

    /// <summary>The neutral process.</summary>
    public Moran(int copies)
        : this(copies, Expression.Constant(Rational.One))
    {
    }

    /// <summary>
    /// $\sum_{k\lt i}r^{-k}\big/\sum_{k\lt N}r^{-k}$, which is $(1-r^{-i})/(1-r^{-N})$ for $r\ne1$ and $i/N$ for $r=1$.
    /// </summary>
    public override Expression FixationProbability(int count = 1)
    {
        CheckCount(count);
        var x = (1 / Fitness).Simplify();
        var result = (Sum(x, count) / Sum(x, Copies)).Simplify();
        Steps.Add("fixation in a birth and death chain: the ratio of death to birth is 1/r in every state", result, "Moran");
        return result;
    }

    /// <summary>
    /// With $x=1/r$, the up probabilities $u_k=\frac{rk}{rk+N-k}\cdot\frac{N-k}{N}$, $t_1=\sum_{i\lt N}\sum_{k\le i}x^{i-k}u_k^{-1}\big/\sum_{i\lt N}x^i$
    /// and $t_{i+1}-t_i=x^it_1-\sum_{k\le i}x^{i-k}u_k^{-1}$.
    /// </summary>
    public override Expression ExpectedAbsorptionTime(int count = 1)
    {
        CheckCount(count);
        var n = Copies;
        if (count == 0 || count == n)
        {
            return Expression.Constant(Rational.Zero);
        }

        var x = (1 / Fitness).Simplify();

        // c_i = sum over k <= i of x^(i-k) / u_k, built by c_i = x c_(i-1) + 1/u_i
        var c = new Expression[n];
        c[0] = Expression.Constant(Rational.Zero);
        for (var i = 1; i < n; i++)
        {
            var up = n * ((Fitness * i) + (n - i)) / (Fitness * i * (n - i));
            c[i] = ((x * c[i - 1]) + up).Simplify();
        }

        var first = (c.Aggregate((a, b) => a + b) / Sum(x, n)).Simplify();
        Expression time = Expression.Constant(Rational.Zero);
        Expression power = Expression.Constant(Rational.One);
        for (var i = 0; i < count; i++)
        {
            time = (time + (power * first) - c[i]).Simplify();
            power = (power * x).Simplify();
        }

        Steps.Add("expected steps until one allele is lost, by summing the differences of neighbouring times", time, "birth and death chain");
        return time;
    }

    /// <inheritdoc/>
    public override ImmutableArray<Rational> Heterozygosity(int count, int steps)
        => IsNeutral ? NeutralDecay(count, steps, Rational.One - new Rational(2, (long)Copies * Copies)) : base.Heterozygosity(count, steps);

    private protected override void Row(Rational[,] matrix, int count, Rational fitness)
    {
        int i = count, n = Copies;
        var birth = fitness * i / ((fitness * i) + (n - i));
        var up = birth * new Rational(n - i, n);
        var down = (Rational.One - birth) * new Rational(i, n);
        matrix[i, i + 1] = up;
        matrix[i, i - 1] = down;
        matrix[i, i] = Rational.One - up - down;
    }

    private static Expression Sum(Expression x, int terms)
    {
        Expression sum = Expression.Constant(Rational.Zero);
        Expression power = Expression.Constant(Rational.One);
        for (var k = 0; k < terms; k++)
        {
            sum = (sum + power).Simplify();
            power = (power * x).Simplify();
        }

        return sum;
    }
}

/// <summary>
/// The Wright-Fisher model: each generation draws all copies anew from the last one, with replacement and in proportion to
/// fitness. A diploid population of $N$ individuals has $2N$ copies.
/// </summary>
public sealed record WrightFisher : PopulationModel
{
    /// <summary>A population of <paramref name="copies"/> gene copies.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No copy, or a numeric fitness that is not positive.</exception>
    public WrightFisher(int copies, Expression fitness)
        : base(copies, fitness)
    {
    }

    /// <summary>The neutral model.</summary>
    public WrightFisher(int copies)
        : this(copies, Expression.Constant(Rational.One))
    {
    }

    /// <summary>The largest population of the exact solutions (with selection, and for the time).</summary>
    public const int ExactLimit = 70;

    /// <summary>The largest population of the solutions rounded to <c>digits</c> places.</summary>
    public const int RoundedLimit = 500;

    /// <summary>
    /// $i/M$ for the neutral model, otherwise the exact solution of $(I-Q)x=R$. The fractions have many thousand digits; for
    /// more than <see cref="ExactLimit"/> copies ask for <c>digits</c>.
    /// </summary>
    /// <exception cref="NotSupportedException">Selection with letters for the fitness or more than 70 copies.</exception>
    public override Expression FixationProbability(int count = 1)
    {
        CheckCount(count);
        var result = IsNeutral || count == 0 || count == Copies ? new Rational(count, Copies) : SolveExactly(count, time: false);
        Steps.Add(IsNeutral ? "neutral: every copy is equally likely to be the ancestor of all" : "absorption probabilities of the chain, (I - Q) x = R", Expression.Constant(result), "Wright-Fisher");
        return Expression.Constant(result);
    }

    /// <summary>The fixation probability with an absolute error below $10^{-d}$, $d$ = <paramref name="digits"/>.</summary>
    /// <param name="count">Copies of A at the start.</param>
    /// <param name="digits">Decimal places, 1 to 1000.</param>
    /// <exception cref="NotSupportedException">A fitness with letters, or more than 500 copies.</exception>
    public Rational FixationProbability(int count, int digits)
    {
        CheckCount(count);
        CheckDigits(digits);
        var result = IsNeutral || count == 0 || count == Copies
            ? RationalMath.Round(new Rational(count, Copies), digits)
            : SolveRounded(count, digits, time: false);
        Steps.Add($"fixation probability to {digits} places, elimination in (I - Q) x = R", Expression.Constant(result), "Wright-Fisher");
        return result;
    }

    /// <inheritdoc/>
    /// <exception cref="NotSupportedException">A fitness with letters or more than 70 copies.</exception>
    public override Expression ExpectedAbsorptionTime(int count = 1)
    {
        CheckCount(count);
        var time = Expression.Constant(count == 0 || count == Copies ? Rational.Zero : SolveExactly(count, time: true));
        Steps.Add("expected absorption time of the chain, (I - Q) t = 1", time, "Wright-Fisher");
        return time;
    }

    /// <summary>The expected number of generations with an absolute error below $10^{-d}$, $d$ = <paramref name="digits"/>.</summary>
    /// <param name="count">Copies of A at the start.</param>
    /// <param name="digits">Decimal places, 1 to 1000.</param>
    /// <exception cref="NotSupportedException">A fitness with letters, or more than 500 copies.</exception>
    public Rational ExpectedAbsorptionTime(int count, int digits)
    {
        CheckCount(count);
        CheckDigits(digits);
        var result = count == 0 || count == Copies ? Rational.Zero : SolveRounded(count, digits, time: true);
        Steps.Add($"expected absorption time to {digits} places, elimination in (I - Q) t = 1", Expression.Constant(result), "Wright-Fisher");
        return result;
    }

    private static void CheckDigits(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 1000);
    }

    // row i of the transition matrix as integers over their common denominator, for r = u/v
    private (BigInteger[] Numerators, BigInteger Denominator) IntegerRow(int count, Rational fitness)
    {
        var up = fitness.Numerator * count;
        var rest = fitness.Denominator * (Copies - count);
        var powers = new BigInteger[Copies + 1];
        powers[0] = BigInteger.One;
        for (var k = 1; k <= Copies; k++)
        {
            powers[k] = powers[k - 1] * rest;
        }

        var row = new BigInteger[Copies + 1];
        var factor = BigInteger.One; // choose(M, j) up^j
        for (var j = 0; j <= Copies; j++)
        {
            row[j] = factor * powers[Copies - j];
            factor = factor * (Copies - j) / (j + 1) * up;
        }

        return (row, BigInteger.Pow(up + rest, Copies));
    }

    private Rational SolveExactly(int count, bool time)
    {
        var fitness = NumericFitness();
        if (Copies > ExactLimit)
        {
            throw new NotSupportedException($"The exact solution is limited to {ExactLimit} copies; ask for digits, for example FixationProbability(count, 30).");
        }

        var a = new Rational[Copies - 1, Copies - 1];
        var b = new Rational[Copies - 1];
        for (var i = 1; i < Copies; i++)
        {
            var (row, denominator) = IntegerRow(i, fitness);
            b[i - 1] = new Rational(time ? denominator : row[Copies]);
            for (var j = 1; j < Copies; j++)
            {
                a[i - 1, j - 1] = new Rational((i == j ? denominator : BigInteger.Zero) - row[j]);
            }
        }

        return new Matrix<Rational>(a).Solve(new AxiomSharp.LinearAlgebra.Vector<Rational>(b)).Solution[count - 1];
    }

    // I - Q is diagonally dominant by rows, so elimination without pivoting is stable; the error grows at most with the
    // absorption time, which the guard bits cover. Fixed point with `bits` binary places.
    private Rational SolveRounded(int count, int digits, bool time)
    {
        var fitness = NumericFitness();
        if (Copies > RoundedLimit)
        {
            throw new NotSupportedException($"The chain is limited to {RoundedLimit} copies.");
        }

        var bits = (digits * 10 / 3) + 64;
        var one = BigInteger.One << bits;
        var n = Copies - 1;
        var a = new BigInteger[n][];
        var b = new BigInteger[n];
        for (var i = 0; i < n; i++)
        {
            var (row, denominator) = IntegerRow(i + 1, fitness);
            a[i] = new BigInteger[n];
            for (var j = 0; j < n; j++)
            {
                a[i][j] = (i == j ? one : BigInteger.Zero) - ((row[j + 1] << bits) / denominator);
            }

            b[i] = time ? one : (row[Copies] << bits) / denominator;
        }

        for (var k = 0; k < n; k++)
        {
            for (var i = k + 1; i < n; i++)
            {
                if (a[i][k].IsZero)
                {
                    continue;
                }

                var factor = (a[i][k] << bits) / a[k][k];
                for (var j = k + 1; j < n; j++)
                {
                    a[i][j] -= (factor * a[k][j]) >> bits;
                }

                b[i] -= (factor * b[k]) >> bits;
            }
        }

        var x = new BigInteger[n];
        for (var i = n - 1; i >= count - 1; i--)
        {
            var sum = b[i];
            for (var j = i + 1; j < n; j++)
            {
                sum -= (a[i][j] * x[j]) >> bits;
            }

            x[i] = (sum << bits) / a[i][i];
        }

        return RationalMath.Round(new Rational(x[count - 1], one), digits);
    }

    /// <inheritdoc/>
    public override ImmutableArray<Rational> Heterozygosity(int count, int steps)
        => IsNeutral ? NeutralDecay(count, steps, new Rational(Copies - 1, Copies)) : base.Heterozygosity(count, steps);

    private protected override void Row(Rational[,] matrix, int count, Rational fitness)
    {
        var p = fitness * count / ((fitness * count) + (Copies - count));
        var q = Rational.One - p;
        var choose = BigInteger.One;
        for (var j = 0; j <= Copies; j++)
        {
            matrix[count, j] = new Rational(choose) * Rational.Pow(p, j) * Rational.Pow(q, Copies - j);
            choose = choose * (Copies - j) / (j + 1);
        }
    }
}
