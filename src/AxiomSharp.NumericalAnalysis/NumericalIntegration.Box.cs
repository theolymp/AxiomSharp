using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis;

public static partial class NumericalIntegration
{
    private static int[] FirstPrimes(int count)
    {
        var primes = new List<int>(count);
        for (int n = 2; primes.Count < count; n++)
        {
            if (primes.TakeWhile(p => (long)p * p <= n).All(p => n % p != 0))
            {
                primes.Add(n);
            }
        }

        return [.. primes];
    }

    // one random permutation of 0..radix-1 per digit of the numbers up to largest
    private static int[][] DigitPermutations(Random random, int radix, int largest)
    {
        var permutations = new List<int[]>();
        for (int rest = largest; rest > 0; rest /= radix)
        {
            int[] permutation = [.. Enumerable.Range(0, radix)];
            random.Shuffle(permutation);
            permutations.Add(permutation);
        }

        return [.. permutations];
    }

    /// <summary>Monte Carlo integration over the box $\prod_k [l_k, u_k]$ with a standard error.</summary>
    /// <remarks>
    /// With $V = \prod_k (u_k - l_k)$ and pseudo-random points $x_i$ on a grid of $10^{-6}$ per side,
    /// $I \approx V\,\bar f$, $\bar f = \frac1N\sum f(x_i)$, and <c>Error</c> is the standard error $|V|\,\sigma/\sqrt N$ with $\sigma^2$ the
    /// sample variance. The rate $O(1/\sqrt N)$ does not depend on the dimension. Running sums are exact while their denominators are
    /// small and are otherwise rounded to the accuracy of <paramref name="context"/>. Pass <paramref name="seed"/> for reproducible results.
    /// </remarks>
    /// <param name="function">The integrand; receives one value per dimension.</param>
    /// <param name="lower">Lower limits.</param>
    /// <param name="upper">Upper limits.</param>
    /// <param name="samples">Number of points $N$.</param>
    /// <param name="seed">Seed of the random number generator (time-dependent if omitted).</param>
    /// <param name="context">Accuracy.</param>
    public static IntegrationResult MonteCarloIntegration(Func<Rational[], Rational> function, Rational[] lower, Rational[] upper,
        int samples = 10000, int? seed = null, EvaluationContext? context = null)
    {
        var volume = CheckBox(function, lower, upper);
        ArgumentOutOfRangeException.ThrowIfLessThan(samples, 1);

        var random = seed is { } s ? new Random(s) : new Random();
        int bits = NumericHelpers.Bits(context);
        var sum = Rational.Zero;
        var sumSquares = Rational.Zero;
        var point = new Rational[lower.Length];
        for (int i = 0; i < samples; i++)
        {
            for (int k = 0; k < point.Length; k++)
            {
                point[k] = lower[k] + new Rational(random.Next(1_000_000), 1_000_000) * (upper[k] - lower[k]);
            }

            var fx = NumericHelpers.Limit(function([.. point]), bits);
            sum = NumericHelpers.Limit(sum + fx, bits);
            sumSquares = NumericHelpers.Limit(sumSquares + fx * fx, bits);
        }

        var mean = sum / samples;
        var result = volume * mean;
        var variance = sumSquares / samples - mean * mean;
        var error = variance.IsPositive ? Rational.Abs(volume) * RationalMath.Sqrt(variance / samples, 15) : Rational.Zero;
        if (Steps.IsRecording)
        {
            Rule("Mean of the integrand at random points times the volume of the box", @"I \approx V\,\frac1N\sum_{i=1}^N f(x_i),\quad \text{error} \approx |V|\frac{\sigma}{\sqrt N}", "Monte Carlo integration");
            NumericHelpers.Value("Estimate", "I", result);
            NumericHelpers.Value("Standard error", @"\varepsilon", error);
        }

        return new IntegrationResult(result, error, samples, QuadratureMethod.MonteCarlo);
    }

    /// <summary>Monte Carlo integration of a symbolic integrand over a box.</summary>
    /// <param name="function">The integrand.</param>
    /// <param name="variables">Its variables, in the order of the limits.</param>
    /// <param name="lower">Lower limits.</param>
    /// <param name="upper">Upper limits.</param>
    /// <param name="samples">Number of points.</param>
    /// <param name="seed">Seed of the random number generator.</param>
    /// <param name="context">Constants, user functions, accuracy.</param>
    public static IntegrationResult MonteCarloIntegration(Expression function, Expression[] variables, Rational[] lower, Rational[] upper,
        int samples = 10000, int? seed = null, EvaluationContext? context = null) =>
        MonteCarloIntegration(FuncN(function, variables, lower, context), lower, upper, samples, seed, context);

    /// <summary>Randomised quasi-Monte Carlo integration over a box with Halton points.</summary>
    /// <remarks>
    /// The $i$-th Halton point has as $k$-th coordinate the radical inverse of $i$ in the $k$-th prime base $b$:
    /// if $i = \sum_j d_j b^j$ then $\phi_b(i) = \sum_j d_j b^{-j-1}$. These points fill the unit cube evenly, so for integrands of
    /// bounded variation the error falls like $O((\ln N)^d / N)$ instead of $O(1/\sqrt N)$. To estimate it, the point set is randomised
    /// $R$ times: a random permutation of $0,\dots,b-1$ replaces the digits at every place, which removes the correlation between coordinates with
    /// large bases, and a random vector $\delta_r$ moves the points (modulo $1$). Each $Q_r = \frac VN\sum_i f(l + (u - l)\{\phi(i) + \delta_r\})$ is an unbiased
    /// estimate, <c>Value</c> is their mean and <c>Error</c> the standard error $\sqrt{\frac{\sum_r (Q_r - \bar Q)^2}{R(R-1)}}$.
    /// The evaluation count is $NR$. The same seed gives the same result.
    /// </remarks>
    /// <param name="function">The integrand; receives one value per dimension.</param>
    /// <param name="lower">Lower limits.</param>
    /// <param name="upper">Upper limits.</param>
    /// <param name="points">Number of Halton points $N$.</param>
    /// <param name="shifts">Number of random shifts $R \ge 2$.</param>
    /// <param name="seed">Seed of the shifts.</param>
    /// <param name="context">Accuracy.</param>
    public static IntegrationResult QuasiMonteCarloIntegration(Func<Rational[], Rational> function, Rational[] lower, Rational[] upper,
        int points = 1024, int shifts = 8, int seed = 0, EvaluationContext? context = null)
    {
        var volume = CheckBox(function, lower, upper);
        ArgumentOutOfRangeException.ThrowIfLessThan(points, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(shifts, 2);

        var random = new Random(seed);
        int bits = NumericHelpers.Bits(context);
        int[] bases = FirstPrimes(lower.Length);
        var estimates = new Rational[shifts];
        var shift = new Rational[lower.Length];
        var point = new Rational[lower.Length];
        for (int r = 0; r < shifts; r++)
        {
            for (int k = 0; k < shift.Length; k++)
            {
                shift[k] = new Rational(random.Next(1_000_000), 1_000_000);
            }

            int[][][] permutations = [.. bases.Select(b => DigitPermutations(random, b, points))];
            var sum = Rational.Zero;
            for (int i = 1; i <= points; i++)
            {
                for (int k = 0; k < point.Length; k++)
                {
                    var t = RadicalInverse(i, permutations[k]) + shift[k];
                    if (t >= 1)
                    {
                        t -= 1;
                    }

                    point[k] = lower[k] + t * (upper[k] - lower[k]);
                }

                sum = NumericHelpers.Limit(sum + NumericHelpers.Limit(function([.. point]), bits), bits);
            }

            estimates[r] = NumericHelpers.Limit(volume * sum / points, bits);
        }

        var mean = Rational.Zero;
        foreach (var q in estimates)
        {
            mean += q;
        }

        mean = NumericHelpers.Limit(mean / shifts, bits);
        var squares = Rational.Zero;
        foreach (var q in estimates)
        {
            squares += NumericHelpers.Limit((q - mean) * (q - mean), bits);
        }

        var error = squares.IsPositive ? RationalMath.Sqrt(squares / (shifts * (shifts - 1)), 15) : Rational.Zero;
        if (Steps.IsRecording)
        {
            Rule("Mean over randomly shifted Halton point sets", @"Q_r = \frac{V}{N}\sum_{i=1}^{N} f\bigl(l + (u-l)\{\phi(i)+\delta_r\}\bigr),\quad I \approx \frac1R\sum_{r=1}^{R} Q_r", "quasi-Monte Carlo integration");
            for (int r = 0; r < shifts; r++)
            {
                NumericHelpers.Value($"Shift {r + 1}", $"Q_{{{r + 1}}}", estimates[r]);
            }

            NumericHelpers.Value("Estimate", "I", mean);
            NumericHelpers.Value("Standard error over the shifts", @"\varepsilon", error);
        }

        return new IntegrationResult(mean, error, points * shifts, QuadratureMethod.QuasiMonteCarlo);
    }

    /// <summary>Randomised quasi-Monte Carlo integration of a symbolic integrand over a box.</summary>
    /// <param name="function">The integrand.</param>
    /// <param name="variables">Its variables, in the order of the limits.</param>
    /// <param name="lower">Lower limits.</param>
    /// <param name="upper">Upper limits.</param>
    /// <param name="points">Number of Halton points.</param>
    /// <param name="shifts">Number of random shifts.</param>
    /// <param name="seed">Seed of the shifts.</param>
    /// <param name="context">Constants, user functions, accuracy.</param>
    public static IntegrationResult QuasiMonteCarloIntegration(Expression function, Expression[] variables, Rational[] lower, Rational[] upper,
        int points = 1024, int shifts = 8, int seed = 0, EvaluationContext? context = null) =>
        QuasiMonteCarloIntegration(FuncN(function, variables, lower, context), lower, upper, points, shifts, seed, context);

    private static Rational CheckBox(Func<Rational[], Rational> function, Rational[] lower, Rational[] upper)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(lower);
        ArgumentNullException.ThrowIfNull(upper);
        if (lower.Length == 0 || lower.Length != upper.Length)
        {
            throw new ArgumentException("Lower and upper limits need the same, positive length.", nameof(upper));
        }

        var volume = Rational.One;
        for (int k = 0; k < lower.Length; k++)
        {
            volume *= upper[k] - lower[k];
        }

        return volume;
    }

    private static Func<Rational[], Rational> FuncN(Expression function, Expression[] variables, Rational[] lower, EvaluationContext? context)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(variables);
        ArgumentNullException.ThrowIfNull(lower);
        if (variables.Length != lower.Length)
        {
            throw new ArgumentException("One variable per pair of limits is needed.", nameof(variables));
        }

        var names = Array.ConvertAll(variables, v => NumericHelpers.AsVariable(v).Name);
        var compiled = function.Compile(context ?? EvaluationContext.Empty, names);
        return point => compiled.Invoke(point);
    }

    // leading zeros are digits, too, because a permutation can move them
    private static Rational RadicalInverse(int index, int[][] permutations)
    {
        long numerator = 0, denominator = 1;
        foreach (int[] permutation in permutations)
        {
            int radix = permutation.Length;
            numerator = numerator * radix + permutation[index % radix];
            denominator *= radix;
            index /= radix;
        }

        return new Rational(numerator, denominator);
    }
}
