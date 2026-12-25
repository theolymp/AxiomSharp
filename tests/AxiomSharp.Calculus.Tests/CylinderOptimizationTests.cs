using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class CylinderOptimizationTests
{
    // minimise 2 pi r^2 + 2 pi r h with pi r^2 h = V: h = V/(pi r^2) gives f = 2 pi r^2 + 2V/r, f' = 4 pi r - 2V/r^2 = 0,
    // so r^3 = V/(2 pi), h = 2r, f = 6 pi r^2; dL/dh = 2 pi r - lambda pi r^2 = 0 gives lambda = 2/r
    [Theory]
    [InlineData(16, 0)]
    [InlineData(1, 400)]
    [InlineData(1, -400)]
    public void Volumes_of_any_size(int factor, int power)
    {
        var ten = power < 0 ? 1 / Rational.Pow(10, -power) : Rational.Pow(10, power);
        var volume = factor * ten;
        var result = LagrangeOptimization.ClassicalProblems.CylinderSurfaceAreaOptimization(volume);

        var pi = RationalMath.Pi(600);
        var tolerance = 1 / Rational.Pow(10, 30);
        var (r, h) = (result.OptimalPoint[0], result.OptimalPoint[1]);
        void Near(Rational expected, Rational actual) => Assert.True(Rational.Abs(actual / expected - 1) < tolerance);

        Assert.True(result.Converged);
        Assert.Equal(OptimizationType.LocalMinimum, result.Type);
        Near(volume, 2 * pi * r * r * r);
        Near(2 * r, h);
        Near(6 * pi * r * r, result.OptimalValue);
        Near(2 / r, result.LagrangeMultipliers[0]);
    }

    [Fact]
    public void The_volume_must_be_positive()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LagrangeOptimization.ClassicalProblems.CylinderSurfaceAreaOptimization(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => LagrangeOptimization.ClassicalProblems.CylinderSurfaceAreaOptimization(-1));
    }
}
