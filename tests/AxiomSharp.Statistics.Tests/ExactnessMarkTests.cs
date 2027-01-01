using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Statistics.Tests;

public class ExactnessMarkTests
{
    [Fact]
    public void RationalRootGivesAnExactStatistic()
    {
        // sample {1, 3}: variance 2, variance/n = 1, so t = (2 - 0) / 1 exactly
        var result = StatisticalTests.OneSampleTTest([1, 3], 0);

        Assert.True(result.IsStatisticExact);
        Assert.False(result.IsPValueExact);
    }

    [Fact]
    public void IrrationalRootIsMarkedAsRounded()
    {
        // variance 5/2, variance/n = 1/2: its root is irrational
        var result = StatisticalTests.OneSampleTTest([10, 12, 14, 11, 13], 10);

        Assert.False(result.IsStatisticExact);
    }

    [Fact]
    public void PermutationPValueIsExact()
    {
        // 2 of the 3! orders reach |rho| = 1
        var result = StatisticalTests.SpearmanExactTest([1, 2, 3], [1, 2, 3]);

        Assert.Equal(new Rational(1, 3), result.PValue);
        Assert.True(result.IsPValueExact);
        Assert.True(result.IsStatisticExact);
    }
}
