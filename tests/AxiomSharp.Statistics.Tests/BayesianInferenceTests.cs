using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

/// <summary>
/// Unit tests for Bayesian Inference implementation
/// </summary>
public class BayesianInferenceTests
{
    [Fact]
    public void BetaBinomialConjugate_ValidInputs_ReturnsCorrectPosterior()
    {
        // Arrange - Prior: Beta(2, 3), Data: 7 successes out of 10 trials
        var priorAlpha = new Rational(2);
        var priorBeta = new Rational(3);
        var successes = 7;
        var trials = 10;

        // Act
        var result = FixedBayesianInference.BetaBinomialConjugate(priorAlpha, priorBeta, successes, trials);

        // Assert - Posterior should be Beta(2+7, 3+10-7) = Beta(9, 6)
        var expectedPosteriorAlpha = new Rational(9);
        var expectedPosteriorBeta = new Rational(6);
        var expectedPosteriorMean = expectedPosteriorAlpha / (expectedPosteriorAlpha + expectedPosteriorBeta);

        Assert.Equal(expectedPosteriorMean, result.PosteriorMean);
        Assert.Equal("Beta(2, 3)", result.PriorDescription);
        Assert.Equal("Binomial(10, p)", result.LikelihoodDescription);

        // Check that credible interval is within [0,1]
        Assert.True(result.CredibleIntervalLower >= Rational.Zero);
        Assert.True(result.CredibleIntervalUpper <= Rational.One);
        Assert.True(result.CredibleIntervalLower < result.CredibleIntervalUpper);
    }

    [Fact]
    public void BetaBinomialConjugate_UniformPrior_UpdatesProperly()
    {
        // Arrange - Uniform prior: Beta(1, 1), Data: 3 successes out of 5 trials
        var priorAlpha = new Rational(1);
        var priorBeta = new Rational(1);
        var successes = 3;
        var trials = 5;

        // Act
        var result = FixedBayesianInference.BetaBinomialConjugate(priorAlpha, priorBeta, successes, trials);

        // Assert - Posterior should be Beta(1+3, 1+5-3) = Beta(4, 3)
        var expectedMean = new Rational(4) / new Rational(7); // 4/(4+3)
        Assert.Equal(expectedMean, result.PosteriorMean);
    }

    [Fact]
    public void GammaPoissonConjugate_ValidInputs_ReturnsCorrectPosterior()
    {
        // Arrange - Prior: Gamma(2, 1), Data: [1, 3, 2, 4, 2] (Poisson observations)
        var priorShape = new Rational(2);
        var priorRate = new Rational(1);
        var observations = new[] { 1, 3, 2, 4, 2 };

        // Act
        var result = FixedBayesianInference.GammaPoissonConjugate(priorShape, priorRate, observations);

        // Assert - Posterior should be Gamma(2+12, 1+5) = Gamma(14, 6)
        var expectedPosteriorShape = new Rational(14); // 2 + sum(observations)
        var expectedPosteriorRate = new Rational(6);   // 1 + count(observations)
        var expectedMean = expectedPosteriorShape / expectedPosteriorRate;

        Assert.Equal(expectedMean, result.PosteriorMean);
        Assert.Equal("Gamma(2, 1)", result.PriorDescription);
        Assert.Equal("Poisson(λ)", result.LikelihoodDescription);
    }

    [Fact]
    public void BayesFactor_ValidLikelihoods_ReturnsCorrectRatio()
    {
        // Arrange
        var likelihood1 = new Rational(3, 10); // 0.3
        var likelihood2 = new Rational(1, 10); // 0.1

        // Act
        var bayesFactor = FixedBayesianInference.BayesFactor(likelihood1, likelihood2);

        // Assert
        var expectedBF = new Rational(3); // 0.3 / 0.1 = 3
        Assert.Equal(expectedBF, bayesFactor);
    }

    [Fact]
    public void BayesFactor_ZeroSecondLikelihood_ThrowsException()
    {
        // Arrange
        var likelihood1 = new Rational(3, 10);
        var likelihood2 = Rational.Zero;

        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            FixedBayesianInference.BayesFactor(likelihood1, likelihood2));
    }

    [Fact]
    public void InterpretBayesFactor_VariousValues_ReturnsCorrectInterpretation()
    {
        // Arrange & Act & Assert

        // Strong evidence for M1
        var strongEvidence = FixedBayesianInference.InterpretBayesFactor(new Rational(15));
        Assert.Contains("Strong evidence for M1", strongEvidence);

        // Weak evidence for M1
        var weakEvidence = FixedBayesianInference.InterpretBayesFactor(new Rational(2));
        Assert.Contains("Weak evidence for M1", weakEvidence);

        // Weak evidence for M2
        var weakAgainst = FixedBayesianInference.InterpretBayesFactor(new Rational(1, 2));
        Assert.Contains("Weak evidence for M2", weakAgainst);

        // Strong evidence for M2
        var strongAgainst = FixedBayesianInference.InterpretBayesFactor(new Rational(1, 20));
        Assert.Contains("Strong evidence for M2", strongAgainst);
    }

    [Theory]
    [InlineData(0, 1, "All failures updates prior correctly")]
    [InlineData(10, 10, "All successes updates prior correctly")]
    [InlineData(5, 10, "Mixed results updates prior correctly")]
    public void BetaBinomialConjugate_EdgeCases_HandlesProperly(int successes, int trials, string description)
    {
        // Arrange
        var priorAlpha = new Rational(1);
        var priorBeta = new Rational(1);

        // Act
        var result = FixedBayesianInference.BetaBinomialConjugate(priorAlpha, priorBeta, successes, trials);

        // Assert
        Assert.True(result.PosteriorMean >= Rational.Zero);
        Assert.True(result.PosteriorMean <= Rational.One);
        Assert.True(result.PosteriorVariance >= Rational.Zero);

        // For all successes, mean should be close to 1
        if (successes == trials && trials > 0)
        {
            Assert.True(result.PosteriorMean > new Rational(8, 10)); // > 0.8
        }

        // For all failures the posterior mean is (1+0)/(2+n) (Beta(1,1) prior): 1/3 for n=1
        if (successes == 0 && trials > 0)
        {
            Assert.Equal(new Rational(1, 2 + trials), result.PosteriorMean);
        }
    }

    [Fact]
    public void BetaBinomialConjugate_InvalidSuccesses_ThrowsException()
    {
        // Arrange
        var priorAlpha = new Rational(1);
        var priorBeta = new Rational(1);

        // Act & Assert - successes > trials
        Assert.Throws<ArgumentException>(() =>
            FixedBayesianInference.BetaBinomialConjugate(priorAlpha, priorBeta, 15, 10));

        // Act & Assert - negative successes
        Assert.Throws<ArgumentException>(() =>
            FixedBayesianInference.BetaBinomialConjugate(priorAlpha, priorBeta, -1, 10));
    }

    [Fact]
    public void BetaBinomialConjugate_InvalidPriorParameters_ThrowsException()
    {
        // Act & Assert - zero alpha
        Assert.Throws<ArgumentException>(() =>
            FixedBayesianInference.BetaBinomialConjugate(Rational.Zero, new Rational(1), 5, 10));

        // Act & Assert - negative beta
        Assert.Throws<ArgumentException>(() =>
            FixedBayesianInference.BetaBinomialConjugate(new Rational(1), new Rational(-1), 5, 10));
    }

    [Fact]
    public void GammaPoissonConjugate_EmptyObservations_ThrowsException()
    {
        // Arrange
        var priorShape = new Rational(2);
        var priorRate = new Rational(1);
        var emptyObservations = Array.Empty<int>();

        // Act & Assert
        Assert.Throws<ArgumentException>(() =>
            FixedBayesianInference.GammaPoissonConjugate(priorShape, priorRate, emptyObservations));
    }

    [Fact]
    public void BetaBinomialConjugate_HighConfidenceLevel_NarrowsInterval()
    {
        // Arrange
        var priorAlpha = new Rational(5);
        var priorBeta = new Rational(5);
        var successes = 6;
        var trials = 10;

        // Act
        var result95 = FixedBayesianInference.BetaBinomialConjugate(
            priorAlpha, priorBeta, successes, trials, new Rational(95, 100));
        var result99 = FixedBayesianInference.BetaBinomialConjugate(
            priorAlpha, priorBeta, successes, trials, new Rational(99, 100));

        // Assert - 99% interval should be wider than 95%
        var width95 = result95.CredibleIntervalUpper - result95.CredibleIntervalLower;
        var width99 = result99.CredibleIntervalUpper - result99.CredibleIntervalLower;

        Assert.True(width99 > width95);
        Assert.Equal(result95.PosteriorMean, result99.PosteriorMean); // Same posterior mean
    }

    [Fact]
    public void GammaPoissonConjugate_MoreObservations_ReducesVariance()
    {
        // Arrange
        var priorShape = new Rational(1);
        var priorRate = new Rational(1);
        var fewObservations = new[] { 2, 3, 1 };
        var manyObservations = new[] { 2, 3, 1, 2, 3, 2, 1, 3, 2, 3 }; // Same pattern, more data

        // Act
        var resultFew = FixedBayesianInference.GammaPoissonConjugate(priorShape, priorRate, fewObservations);
        var resultMany = FixedBayesianInference.GammaPoissonConjugate(priorShape, priorRate, manyObservations);

        // Assert - More data should reduce posterior variance
        Assert.True(resultMany.PosteriorVariance < resultFew.PosteriorVariance);

        // Means should be similar (same data pattern)
        var meanDifference = Rational.Abs(resultMany.PosteriorMean - resultFew.PosteriorMean);
        Assert.True(meanDifference < new Rational(1, 2)); // Reasonable tolerance
    }
}
