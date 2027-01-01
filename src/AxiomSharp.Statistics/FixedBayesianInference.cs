using System.Numerics;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Statistics;

/// <summary>
/// Bayesian inference methods and conjugate prior distributions
/// Fixed version with proper API usage
/// </summary>
/// <remarks>
/// Variant of <see cref="BayesianInference"/> without <c>NormalNormalConjugate</c>, <c>PosteriorModelProbabilities</c>; its <c>BayesianEstimate</c> record is a separate type with the same shape. Prefer <see cref="BayesianInference"/>.
/// </remarks>
public static class FixedBayesianInference
{
    /// <summary>
    /// Result of Bayesian estimation
    /// </summary>
    public record BayesianEstimate(
        Rational PosteriorMean,
        Rational PosteriorVariance,
        Rational CredibleIntervalLower,
        Rational CredibleIntervalUpper,
        ConjugateFamily PriorType,
        ConjugateFamily LikelihoodType
    )
    {
        /// <summary>The prior with its parameters as readable text.</summary>
        public string PriorDescription { get => _prior ?? PriorType.ToString(); init => _prior = value; }

        /// <summary>The likelihood with its parameters as readable text.</summary>
        public string LikelihoodDescription { get => _likelihood ?? LikelihoodType.ToString(); init => _likelihood = value; }

        private readonly string? _prior;
        private readonly string? _likelihood;
    }

    /// <summary>
    /// Beta-Binomial conjugate prior analysis
    /// Prior: Beta(α, β), Likelihood: Binomial(n, p)
    /// Posterior: Beta(α + k, β + n - k)
    /// </summary>
    /// <remarks>
    /// Same formulas as <see cref="BayesianInference.BetaBinomialConjugate"/>.
    /// </remarks>
    public static BayesianEstimate BetaBinomialConjugate(
        Rational priorAlpha,
        Rational priorBeta,
        int successes,
        int trials,
        Rational confidenceLevel = default)
    {
        if (confidenceLevel == default)
        {
            confidenceLevel = new Rational(95, 100);
        }

        if (successes < 0 || successes > trials)
        {
            throw new ArgumentException("Successes must be between 0 and trials");
        }

        if (priorAlpha <= Rational.Zero || priorBeta <= Rational.Zero)
        {
            throw new ArgumentException("Prior parameters must be positive");
        }

        // Posterior parameters
        var posteriorAlpha = priorAlpha + new Rational(successes);
        var posteriorBeta = priorBeta + new Rational(trials - successes);

        // Posterior mean: α/(α+β)
        var posteriorMean = posteriorAlpha / (posteriorAlpha + posteriorBeta);

        // Posterior variance: αβ/((α+β)²(α+β+1))
        var denominator = (posteriorAlpha + posteriorBeta);
        var posteriorVariance = (posteriorAlpha * posteriorBeta) /
            (denominator * denominator * (denominator + Rational.One));

        // Approximate credible interval using normal approximation
        var alpha = Rational.One - confidenceLevel;
        var zScore = GetZScore(alpha / new Rational(2)); // Approximate
        var stdDev = ApproximateSquareRoot(posteriorVariance);

        var lowerBound = posteriorMean - zScore * stdDev;
        var upperBound = posteriorMean + zScore * stdDev;

        // Ensure bounds are within [0,1]
        lowerBound = Max(Rational.Zero, lowerBound);
        upperBound = Min(Rational.One, upperBound);

        return new BayesianEstimate(
            posteriorMean,
            posteriorVariance,
            lowerBound,
            upperBound,
            ConjugateFamily.Beta,
            ConjugateFamily.Binomial
        )
        { PriorDescription = $"Beta({priorAlpha}, {priorBeta})", LikelihoodDescription = $"Binomial({trials}, p)" };
    }

    /// <summary>
    /// Gamma-Poisson conjugate prior analysis
    /// Prior: Gamma(α, β), Likelihood: Poisson(λ)
    /// Posterior: Gamma(α + Σxᵢ, β + n)
    /// </summary>
    /// <remarks>
    /// Same formulas as <see cref="BayesianInference.GammaPoissonConjugate"/>.
    /// </remarks>
    public static BayesianEstimate GammaPoissonConjugate(
        Rational priorShape,
        Rational priorRate,
        IEnumerable<int> observations,
        Rational confidenceLevel = default)
    {
        if (confidenceLevel == default)
        {
            confidenceLevel = new Rational(95, 100);
        }

        var obsList = observations.ToList();
        if (obsList.Count == 0)
        {
            throw new ArgumentException("Must have at least one observation");
        }

        if (priorShape <= Rational.Zero || priorRate <= Rational.Zero)
        {
            throw new ArgumentException("Prior parameters must be positive");
        }

        var n = new Rational(obsList.Count);
        var sumX = new Rational(obsList.Sum());

        // Posterior parameters
        var posteriorShape = priorShape + sumX;
        var posteriorRate = priorRate + n;

        // Posterior mean: α/β
        var posteriorMean = posteriorShape / posteriorRate;

        // Posterior variance: α/β²
        var posteriorVariance = posteriorShape / (posteriorRate * posteriorRate);

        // Approximate credible interval using normal approximation
        var alpha = Rational.One - confidenceLevel;
        var zScore = GetZScore(alpha / new Rational(2));
        var stdDev = ApproximateSquareRoot(posteriorVariance);

        var lowerBound = Max(Rational.Zero, posteriorMean - zScore * stdDev);
        var upperBound = posteriorMean + zScore * stdDev;

        return new BayesianEstimate(
            posteriorMean,
            posteriorVariance,
            lowerBound,
            upperBound,
            ConjugateFamily.Gamma,
            ConjugateFamily.Poisson
        )
        { PriorDescription = $"Gamma({priorShape}, {priorRate})", LikelihoodDescription = "Poisson(λ)" };
    }

    /// <summary>
    /// Compute Bayes factor for model comparison
    /// BF₁₂ = P(D|M₁) / P(D|M₂)
    /// </summary>
    /// <remarks>
    /// $BF_{12}=P(D\mid M_1)/P(D\mid M_2)$.
    /// </remarks>
    public static Rational BayesFactor(
        Rational marginalLikelihood1,
        Rational marginalLikelihood2)
    {
        if (marginalLikelihood2.IsZero)
        {
            throw new ArgumentException("Marginal likelihood for model 2 cannot be zero");
        }

        return marginalLikelihood1 / marginalLikelihood2;
    }

    /// <summary>
    /// Evidence interpretation scale for Bayes factors
    /// Based on Kass &amp; Raftery (1995) scale
    /// </summary>
    /// <remarks>
    /// Thresholds $1, 3, 10, 30, 100$ (and their reciprocals).
    /// </remarks>
    public static string InterpretBayesFactor(Rational bayesFactor)
    {
        // exact comparisons: a factor just below a threshold keeps the weaker label
        var bf = bayesFactor;

        return bf >= 100 ? "Decisive evidence for M1"
            : bf >= 30 ? "Very strong evidence for M1"
            : bf >= 10 ? "Strong evidence for M1"
            : bf >= 3 ? "Substantial evidence for M1"
            : bf >= 1 ? "Weak evidence for M1"
            : bf >= new Rational(1, 3) ? "Weak evidence for M2"
            : bf >= new Rational(1, 10) ? "Substantial evidence for M2"
            : bf >= new Rational(1, 30) ? "Strong evidence for M2"
            : bf >= new Rational(1, 100) ? "Very strong evidence for M2"
            : "Decisive evidence for M2";
    }

    /// <summary>
    /// Min function for Rational numbers
    /// </summary>
    private static Rational Min(Rational a, Rational b)
    {
        return a <= b ? a : b;
    }

    /// <summary>
    /// Max function for Rational numbers
    /// </summary>
    private static Rational Max(Rational a, Rational b)
    {
        return a >= b ? a : b;
    }

    /// <summary>
    /// Approximate square root using Newton's method
    /// </summary>
    private static Rational ApproximateSquareRoot(Rational value)
    {
        if (value < Rational.Zero)
        {
            throw new ArgumentException("Cannot compute square root of negative number");
        }

        if (value.IsZero)
        {
            return Rational.Zero;
        }

        if (value == Rational.One)
        {
            return Rational.One;
        }

        // Newton's method: x_{n+1} = (x_n + value/x_n) / 2
        var x = value / new Rational(2); // Initial guess
        var tolerance = new Rational(1, 1000000); // 10^-6

        for (int i = 0; i < 50; i++) // Max iterations
        {
            var newX = (x + value / x) / new Rational(2);
            if (Rational.Abs(newX - x) < tolerance)
            {
                break;
            }

            x = newX;
        }

        return x;
    }

    /// <summary>
    /// Approximate z-score for given tail probability (simplified)
    /// For exact implementation, would use inverse normal CDF
    /// </summary>
    private static Rational GetZScore(Rational alpha)
    {
        // Common z-scores for typical confidence levels
        return alpha <= new Rational(5, 1000) ? new Rational(2576, 1000) // 99%
            : alpha <= new Rational(1, 100) ? new Rational(2326, 1000)  // 98%
            : alpha <= new Rational(25, 1000) ? new Rational(1960, 1000) // 95%
            : alpha <= new Rational(5, 100) ? new Rational(1645, 1000)  // 90%
            : alpha <= new Rational(10, 100) ? new Rational(1282, 1000)  // 80%
            : new Rational(1960, 1000);          // Default to 95%
    }
}
