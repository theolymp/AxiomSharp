using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

/// <summary>Simulated null distribution of the Shapiro-Wilk statistic.</summary>
public class ShapiroWilkMonteCarloTests
{
    [Theory]
    [InlineData(0.80)]
    [InlineData(0.90)]
    [InlineData(0.99)]
    public void ThreeObservations_AgreesWithTheExactNullDistribution(double w)
    {
        // n = 3: P(W <= w) = (6/pi)(asin sqrt(w) - pi/3) exactly, independent of the simulation.
        double exact = 6 / Math.PI * (Math.Asin(Math.Sqrt(w)) - Math.PI / 3);
        var mc = AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(Rational.FromDouble(w), 3, samples: 400_000);
        double se = mc.StandardError.ToDouble();
        Assert.True(se < 1e-3);
        Assert.True(Math.Abs(mc.PValue.ToDouble() - exact) < 4 * se, $"{mc.PValue.ToDouble()} vs {exact} (se {se})");
        // empirical 5% quantile: sin^2(pi/3 + 0.05 pi/6)
        double crit = Math.Pow(Math.Sin(Math.PI / 3 + 0.05 * Math.PI / 6), 2);
        Assert.True(Math.Abs(mc.Critical.ToDouble() - crit) < 1e-3);
    }

    [Theory]
    [InlineData(5, 0.777)]
    [InlineData(10, 0.842)]
    public void CriticalValues_WithTheOriginalWeights_MatchIndependentReferences(int n, double w05)
    {
        // 5% points of W with the original weights: n = 10 from the classical table (0.842); n = 5 from an independent
        // simulation (NumPy, 10^6 samples, published weights 0.6646 and 0.2413): 0.7772.
        var mc = AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(Rational.FromDouble(w05), n, samples: 400_000,
            exactCoefficients: true);
        Assert.True(Math.Abs(mc.Critical.ToDouble() - w05) < 3e-3, $"{mc.Critical.ToDouble()}");
        Assert.True(Math.Abs(mc.PValue.ToDouble() - 0.05) < 4e-3, $"{mc.PValue.ToDouble()}");
    }

    [Fact]
    public void SmallSample_AgreesWithTheNormalisingTransformation()
    {
        // The normalising transformation for 4 <= n <= 11 is accurate to about 1e-2 in p; both must agree within that.
        Rational[] data = [148, 154, 158, 160, 161, 162, 166, 170, 182, 195];
        var test = AdvancedHypothesisTesting.ShapiroWilkTest(data);
        var mc = AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(test.TestStatistic, data.Length, samples: 400_000);
        Assert.True(Math.Abs(mc.PValue.ToDouble() - test.PValue.ToDouble()) < 1e-2,
            $"{mc.PValue.ToDouble()} vs {test.PValue.ToDouble()}");
    }

    [Fact]
    public void Simulation_IsReproducible_AndValidatesArguments()
    {
        var w = new Rational(9, 10);
        var first = AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(w, 6, samples: 5_000, seed: 7);
        var second = AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(w, 6, samples: 5_000, seed: 7);
        Assert.Equal(first, second);
        Assert.Throws<ArgumentOutOfRangeException>(() => AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(w, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(w, 5, samples: 10));
        Assert.Throws<ArgumentException>(() => AdvancedHypothesisTesting.ShapiroWilkMonteCarloPValue(w, 60, exactCoefficients: true));
    }
}
