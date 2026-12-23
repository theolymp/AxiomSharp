using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

public class TimeSeriesTests
{
    private static Rational[] Series(params int[] v) => v.Select(x => new Rational(x)).ToArray();

    private static readonly Rational[] Wavy = Series(3, 7, 2, 9, 4, 6, 1, 8, 5, 7, 2, 9, 3, 6, 4, 8, 1, 7, 5, 6, 2, 9, 4, 7);

    [Fact]
    public void FitAR3_SatisfiesTheYuleWalkerEquationsExactly()
    {
        var model = TimeSeriesAnalysis.FitARModel(Wavy, 3);
        var rho = TimeSeriesAnalysis.CalculateAutocorrelation(Wavy, 3).Autocorrelations;
        for (int i = 0; i < 3; i++)
        {
            var lhs = Rational.Zero;
            for (int j = 0; j < 3; j++)
            {
                lhs += rho[Math.Abs(i - j)] * model.Coefficients[j];
            }

            Assert.Equal(rho[i + 1], lhs);
        }
    }

    [Fact]
    public void FitMA2_IsAnEstimateNotAConstant()
    {
        var model = TimeSeriesAnalysis.FitMAModel(Wavy, 2);
        Assert.Equal(2, model.Coefficients.Count);
        Assert.NotEqual(model.Coefficients[0], model.Coefficients[1]);
        Assert.True(model.Variance > Rational.Zero);
    }

    [Fact]
    public void Adf_RejectsAnAlternatingSeriesButNotARandomWalkLikeOne()
    {
        var stationary = Enumerable.Range(0, 40).Select(i => new Rational(i % 2 == 0 ? 1 : -1) + new Rational(i % 3, 7)).ToArray();
        Assert.Contains("Reject", TimeSeriesAnalysis.AugmentedDickeyFullerTest(stationary, 0).Conclusion);

        var walk = new List<Rational> { 0 };
        int[] steps = [1, 1, -1, 1, 1, 1, -1, 1, 1, -1, 1, 1, 1, 1, -1, 1, 1, 1, -1, 1, 1, 1, 1, -1, 1, 1, -1, 1, 1, 1];
        foreach (var s in steps)
        {
            walk.Add(walk[^1] + s);
        }

        var result = TimeSeriesAnalysis.AugmentedDickeyFullerTest(walk, 1);
        Assert.Contains("Fail to reject", result.Conclusion);
        Assert.True(result.PValue > new Rational(5, 100));
    }

    [Fact]
    public void Decompositions_Work()
    {
        var add = TimeSeriesAnalysis.AdditiveDecomposition(Wavy, 4);
        Assert.Equal(Wavy.Length, add.Seasonal.Count);
        var mul = TimeSeriesAnalysis.MultiplicativeDecomposition(Wavy, 4);
        Assert.Equal(Wavy.Length, mul.Seasonal.Count);
    }
}
