using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Statistics.Tests;

/// <summary>Student's t distribution with many, also fractional, degrees of freedom.</summary>
public class ManyDegreesOfFreedomTests
{
    // Expected from the expansion of the quantile in 1/nu around the normal quantile z = 1.959963984540054:
    // t = z + (z^3 + z)/(4 nu) + (5 z^5 + 16 z^3 + 3 z)/(96 nu^2) + O(1/nu^3), the rest is below 1e-7 from nu = 250 on.
    [Theory]
    [InlineData(250, 1)]
    [InlineData(1000, 1)]
    [InlineData(1234567, 1000)]
    [InlineData(137055, 1)]
    [InlineData(123456789, 7)]
    public void QuantileApproachesTheNormalQuantile(int numerator, int denominator)
    {
        const double z = 1.959963984540054;
        var nu = new Rational(numerator, denominator);
        double v = nu.ToDouble();
        double expected = z + (Math.Pow(z, 3) + z) / (4 * v) + (5 * Math.Pow(z, 5) + 16 * Math.Pow(z, 3) + 3 * z) / (96 * v * v);

        var t = new StudentTDistribution(nu).Quantile(new Rational(975, 1000));

        Assert.Equal(expected, t.ToDouble(), 2e-7);
    }

    // f(0) for nu = 2m is Gamma(m + 1/2) / (sqrt(2 m pi) Gamma(m)); both ways of the constant meet at nu = 200
    [Fact]
    public void DensityIsSmoothWhereTheConstantChangesItsForm()
    {
        double At(Rational nu) => new StudentTDistribution(nu).ProbabilityDensity(Rational.Zero).ToDouble();

        // f(0) = (1 - 1/(4 nu) + 1/(32 nu^2) + ...) / sqrt(2 pi)
        foreach (var nu in new[] { new Rational(200), new Rational(20001, 100), new Rational(201) })
        {
            double v = nu.ToDouble();
            Assert.Equal((1 - 1 / (4 * v) + 1 / (32 * v * v)) / Math.Sqrt(2 * Math.PI), At(nu), 1e-8);
        }
    }

    // whole and half exponents of the power must fall in line: f(nu) between its neighbours
    [Fact]
    public void DensityOfOddAndEvenDegreesOfFreedomAgree()
    {
        var x = new Rational(3);
        Rational At(int nu) => new StudentTDistribution(nu).ProbabilityDensity(x);

        // the second difference of a function that is smooth in 1/nu is O(1/nu^3)
        var bend = At(137054) - 2 * At(137055) + At(137056);

        Assert.True(Rational.Abs(bend) < new Rational(1, 1_000_000_000_000));
        Assert.Equal(Math.Exp(-4.5) / Math.Sqrt(2 * Math.PI), At(137055).ToDouble(), 1e-6);
    }

    // both sides of the exponent from which the logarithm is used, against the product form
    // f(x) = f(0) (1 + x^2/nu)^(-(nu+1)/2), which is rational for odd nu
    [Theory]
    [InlineData(197)]
    [InlineData(201)]
    [InlineData(1001)]
    public void DensityKeepsItsDigits(int nu)
    {
        var t = new StudentTDistribution(nu);
        var exact = t.ProbabilityDensity(Rational.Zero) * Rational.Pow(Rational.One + new Rational(4, nu), -(nu + 1) / 2);

        var relative = t.ProbabilityDensity(new Rational(2)) / exact - Rational.One;

        Assert.True(Rational.Abs(relative) < new Rational(1, 10_000_000_000_000_000_000), relative.ToDouble().ToString("E2"));
    }

    [Fact]
    public void CoverageFactorOfManyReadingsIsNearTheNormalOne()
    {
        var measured = Measured.Of(new Rational(10), new Rational(1, 10), degreesOfFreedom: 137055);

        Assert.Equal(1.95998, measured.CoverageFactor(new Rational(95, 100)).ToDouble(), 1e-5);
    }
}
