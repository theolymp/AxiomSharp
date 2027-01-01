using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Extensions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Statistics;

/// <summary>
/// Bayesian inference methods and conjugate prior distributions
/// </summary>
/// <remarks>
/// Posterior parameters, means and variances are exact rationals. Equal-tailed credible intervals are quantiles of the exact posterior distribution (Beta, Gamma or normal), accurate to <c>context.Digits</c> digits.
/// </remarks>
public static class BayesianInference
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
    /// Prior $\mathrm{Beta}(\alpha,\beta)$ and $k$ successes in $n$ trials give the posterior $\mathrm{Beta}(\alpha+k,\beta+n-k)$ with mean $\frac{\alpha_n}{\alpha_n+\beta_n}$ and variance $\frac{\alpha_n\beta_n}{(\alpha_n+\beta_n)^2(\alpha_n+\beta_n+1)}$ (both exact).
    /// </remarks>
    public static BayesianEstimate BetaBinomialConjugate(
        Rational priorAlpha,
        Rational priorBeta,
        int successes,
        int trials,
        Rational confidenceLevel = default,
        EvaluationContext? context = null)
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

        // Equal-tailed credible interval: quantiles of the posterior Beta distribution
        var alpha = Rational.One - confidenceLevel;
        var posterior = new BetaDistribution(posteriorAlpha, posteriorBeta);
        var lowerBound = posterior.Quantile(alpha / new Rational(2), context);
        var upperBound = posterior.Quantile(Rational.One - alpha / new Rational(2), context);
        Steps.AddFormula("Posterior", $@"\mathrm{{Beta}}({StatSteps.Num(posteriorAlpha)},\,{StatSteps.Num(posteriorBeta)}),\quad E = {StatSteps.Num(posteriorMean)}");
        Steps.AddFormula("Credible interval", $@"[{StatSteps.Decimal(lowerBound)},\ {StatSteps.Decimal(upperBound)}]", "Beta quantiles", approximate: true);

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
    /// Prior $\mathrm{Gamma}(\alpha,\beta)$ (rate $\beta$) and observations $x_1,\dots,x_n$ give the posterior $\mathrm{Gamma}(\alpha+\sum x_i,\beta+n)$.
    /// </remarks>
    public static BayesianEstimate GammaPoissonConjugate(
        Rational priorShape,
        Rational priorRate,
        IEnumerable<int> observations,
        Rational confidenceLevel = default,
        EvaluationContext? context = null)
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

        // Equal-tailed credible interval: quantiles of the posterior Gamma distribution
        var alpha = Rational.One - confidenceLevel;
        var posterior = new GammaDistribution(posteriorShape, posteriorRate);
        var lowerBound = posterior.Quantile(alpha / new Rational(2), context);
        var upperBound = posterior.Quantile(Rational.One - alpha / new Rational(2), context);
        Steps.AddFormula("Posterior", $@"\mathrm{{Gamma}}({StatSteps.Num(posteriorShape)},\,{StatSteps.Num(posteriorRate)}),\quad E = {StatSteps.Num(posteriorMean)}");
        Steps.AddFormula("Credible interval", $@"[{StatSteps.Decimal(lowerBound)},\ {StatSteps.Decimal(upperBound)}]", "Gamma quantiles", approximate: true);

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
    /// Normal-Normal conjugate prior analysis for unknown mean, known variance
    /// Prior: N(μ₀, σ₀²), Likelihood: N(μ, σ²) with known σ²
    /// Posterior: N(μₙ, σₙ²)
    /// </summary>
    /// <remarks>
    /// Prior $N(\mu_0,\sigma_0^2)$, known variance $\sigma^2$: precision-weighted posterior mean $\mu_n=\sigma_n^2\left(\frac{\mu_0}{\sigma_0^2}+\frac{n\bar{x}}{\sigma^2}\right)$ and $\sigma_n^2=\left(\frac{1}{\sigma_0^2}+\frac{n}{\sigma^2}\right)^{-1}$.
    /// </remarks>
    public static BayesianEstimate NormalNormalConjugate(
        Rational priorMean,
        Rational priorVariance,
        IEnumerable<Rational> observations,
        Rational knownVariance,
        Rational confidenceLevel = default,
        EvaluationContext? context = null)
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

        if (priorVariance <= Rational.Zero || knownVariance <= Rational.Zero)
        {
            throw new ArgumentException("Variances must be positive");
        }

        var n = new Rational(obsList.Count);
        var sampleMean = DescriptiveStatistics.Mean(obsList);

        // Precision parameters (inverse variance)
        var priorPrecision = Rational.One / priorVariance;
        var likelihoodPrecision = n / knownVariance;
        var posteriorPrecision = priorPrecision + likelihoodPrecision;

        // Posterior parameters
        var posteriorVariance = Rational.One / posteriorPrecision;
        var posteriorMean = posteriorVariance * (priorPrecision * priorMean + likelihoodPrecision * sampleMean);

        // Credible interval
        var alpha = Rational.One - confidenceLevel;
        var posterior = new NormalDistribution(posteriorMean, StatSteps.Sqrt(posteriorVariance, ProbabilityDistribution.DigitsOf(context)));
        var lowerBound = posterior.Quantile(alpha / new Rational(2), context);
        var upperBound = posterior.Quantile(Rational.One - alpha / new Rational(2), context);
        Steps.AddFormula("Posterior", $@"N({StatSteps.Num(posteriorMean)},\,{StatSteps.Num(posteriorVariance)}),\quad \sigma_n^2 = \left(\frac1{{\sigma_0^2}} + \frac{{n}}{{\sigma^2}}\right)^{{-1}}");
        Steps.AddFormula("Credible interval", $@"[{StatSteps.Decimal(lowerBound)},\ {StatSteps.Decimal(upperBound)}]", "normal quantiles", approximate: true);

        return new BayesianEstimate(
            posteriorMean,
            posteriorVariance,
            lowerBound,
            upperBound,
            ConjugateFamily.Normal,
            ConjugateFamily.Normal
        )
        { PriorDescription = $"N({priorMean}, {priorVariance})", LikelihoodDescription = $"N(μ, {knownVariance})" };
    }

    /// <summary>
    /// Compute Bayes factor for model comparison
    /// BF₁₂ = P(D|M₁) / P(D|M₂)
    /// </summary>
    /// <remarks>
    /// $BF_{12}=\frac{P(D\mid M_1)}{P(D\mid M_2)}$.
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
    /// Posterior model probabilities given Bayes factors and prior probabilities
    /// P(Mᵢ|D) = BFᵢ * P(Mᵢ) / Σⱼ(BFⱼ * P(Mⱼ))
    /// </summary>
    /// <remarks>
    /// $P(M_i\mid D)=\frac{BF_i\,P(M_i)}{\sum_j BF_j\,P(M_j)}$ where $BF_i$ are Bayes factors against a common reference model; the prior probabilities must sum to $1$ (tolerance $10^{-3}$).
    /// </remarks>
    public static IReadOnlyList<Rational> PosteriorModelProbabilities(
        IEnumerable<Rational> bayesFactors,
        IEnumerable<Rational> priorProbabilities)
    {
        var bfList = bayesFactors.ToList();
        var priorList = priorProbabilities.ToList();

        if (bfList.Count != priorList.Count)
        {
            throw new ArgumentException("Bayes factors and prior probabilities must have same count");
        }

        if (bfList.Count == 0)
        {
            throw new ArgumentException("Must provide at least one model");
        }

        // Check priors sum to 1
        var priorSum = priorList.Aggregate(Rational.Zero, (acc, p) => acc + p);
        if (Rational.Abs(priorSum - Rational.One) > new Rational(1, 1000))
        {
            throw new ArgumentException("Prior probabilities must sum to 1");
        }

        // Compute numerators
        var numerators = bfList.Zip(priorList, (bf, prior) => bf * prior).ToList();
        var denominator = numerators.Aggregate(Rational.Zero, (acc, num) => acc + num);

        if (denominator.IsZero)
        {
            throw new ArgumentException("Sum of weighted Bayes factors cannot be zero");
        }

        return numerators.Select(num => num / denominator).ToList();
    }

    /// <summary>
    /// Evidence interpretation scale for Bayes factors
    /// Based on Kass &amp; Raftery (1995) scale
    /// </summary>
    /// <remarks>
    /// Thresholds $1, 3, 10, 30, 100$ (and their reciprocals) of the Kass-Raftery style scale.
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
}
