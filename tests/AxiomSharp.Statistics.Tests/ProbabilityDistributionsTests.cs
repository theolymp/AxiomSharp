using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

// Adapted to the real API: distribution classes (ProbabilityMass / ProbabilityDensity / CumulativeProbability)
// instead of the former static ProbabilityDistributions.XxxPMF/PDF/CDF methods.
public class ProbabilityDistributionsTests
{
    private static void AssertClose(double expected, Rational actual, double tol = 1e-4)
        => Assert.True(Math.Abs(actual.ToDouble() - expected) < tol, $"expected {expected}, got {actual.ToDouble()}");

    [Fact]
    public void BinomialPMF_ValidInputs_ReturnsCorrectProbability()
    {
        var dist = new BinomialDistribution(5, new Rational(1, 2));

        // P(X=3) = C(5,3) * 0.5^3 * 0.5^2 = 10/32 = 5/16
        Assert.Equal(new Rational(5, 16), dist.ProbabilityMass(new Rational(3)));
    }

    [Fact]
    public void BinomialCDF_ValidInputs_ReturnsCumulativeProbability()
    {
        var dist = new BinomialDistribution(4, new Rational(1, 2));

        // P(X<=2) = 1/16 + 4/16 + 6/16 = 11/16
        Assert.Equal(new Rational(11, 16), dist.CumulativeProbability(new Rational(2)));
    }

    [Fact]
    public void PoissonPMF_ValidInputs_ReturnsCorrectProbability()
    {
        var dist = new PoissonDistribution(new Rational(2));
        AssertClose(4.0 / 3.0 * Math.Exp(-2), dist.ProbabilityMass(new Rational(3)));
    }

    [Fact]
    public void PoissonCDF_ValidInputs_ReturnsCumulativeProbability()
    {
        var dist = new PoissonDistribution(Rational.One);
        AssertClose(Math.Exp(-1) * 2.5, dist.CumulativeProbability(new Rational(2)));
    }

    [Fact]
    public void NormalPDF_StandardNormal_ReturnsCorrectDensity()
    {
        var dist = NormalDistribution.Standard();
        AssertClose(1.0 / Math.Sqrt(2 * Math.PI), dist.ProbabilityDensity(Rational.Zero));
    }

    [Fact]
    public void NormalCDF_StandardNormal_ReturnsCorrectProbability()
    {
        // By symmetry Phi(0) = 0.5
        Assert.Equal(new Rational(1, 2), NormalDistribution.Standard().CumulativeProbability(Rational.Zero));
    }

    [Fact]
    public void NormalCDF_OneSigma_ReturnsCorrectProbability()
    {
        AssertClose(0.841345, NormalDistribution.Standard().CumulativeProbability(Rational.One));
    }

    [Fact]
    public void ExponentialPDF_ValidInputs_ReturnsCorrectDensity()
    {
        var dist = new ExponentialDistribution(new Rational(1, 2));
        AssertClose(0.5 * Math.Exp(-1), dist.ProbabilityDensity(new Rational(2)));
    }

    [Fact]
    public void ExponentialCDF_ValidInputs_ReturnsCorrectProbability()
    {
        var dist = new ExponentialDistribution(Rational.One);
        AssertClose(1 - Math.Exp(-1), dist.CumulativeProbability(Rational.One));
    }

    [Fact]
    public void UniformPDF_WithinRange_ReturnsConstantDensity()
    {
        var dist = new UniformDistribution(new Rational(1), new Rational(5));

        // PDF = 1/(b-a) = 1/4
        Assert.Equal(new Rational(1, 4), dist.ProbabilityDensity(new Rational(3)));
    }

    [Fact]
    public void UniformCDF_WithinRange_ReturnsLinearProbability()
    {
        var dist = new UniformDistribution(new Rational(1), new Rational(5));

        // CDF = (x-a)/(b-a) = 2/4 = 1/2
        Assert.Equal(new Rational(1, 2), dist.CumulativeProbability(new Rational(3)));
    }

    [Fact]
    public void GeometricPMF_ValidInputs_ReturnsCorrectProbability()
    {
        var dist = new GeometricDistribution(new Rational(1, 3));

        // P(X=3) = (2/3)^2 * (1/3) = 4/27
        Assert.Equal(new Rational(4, 27), dist.ProbabilityMass(new Rational(3)));
    }

    [Fact]
    public void GeometricCDF_ValidInputs_ReturnsCumulativeProbability()
    {
        var dist = new GeometricDistribution(new Rational(1, 2));

        // CDF = 1 - (1/2)^3 = 7/8
        Assert.Equal(new Rational(7, 8), dist.CumulativeProbability(new Rational(3)));
    }

    [Fact]
    public void HypergeometricPMF_ValidInputs_ReturnsCorrectProbability()
    {
        var dist = new HypergeometricDistribution(10, 4, 3);
        Assert.Equal(new Rational(3, 10), dist.ProbabilityMass(new Rational(2)));
        Assert.Equal(Rational.One, dist.CumulativeProbability(new Rational(3)));
    }

    [Fact]
    public void StudentTPDF_StandardT_ReturnsCorrectDensity()
    {
        AssertClose(0.379607, new StudentTDistribution(5).ProbabilityDensity(Rational.Zero), 1e-5);
    }

    [Fact]
    public void ChiSquaredPDF_ValidInputs_ReturnsCorrectDensity()
    {
        AssertClose(0.207554, new ChiSquaredDistribution(3).ProbabilityDensity(new Rational(2)), 1e-5);
    }

    [Fact]
    public void FPDF_ValidInputs_ReturnsCorrectDensity()
    {
        AssertClose(0.495480, new FDistribution(5, 10).ProbabilityDensity(Rational.One), 1e-5);
    }

    [Fact]
    public void BetaPDF_ValidInputs_ReturnsCorrectDensity()
    {
        Assert.Equal(new Rational(3, 2), new BetaDistribution(2, 2).ProbabilityDensity(new Rational(1, 2)));
    }

    [Fact]
    public void GammaPDF_ValidInputs_ReturnsCorrectDensity()
    {
        // x e^-x at x = 2
        AssertClose(2 * Math.Exp(-2), new GammaDistribution(2, 1).ProbabilityDensity(2), 1e-12);
    }

    [Fact]
    public void DistributionMoments_MatchClosedForms()
    {
        Assert.Equal(new Rational(5, 2), new BinomialDistribution(5, new Rational(1, 2)).Mean);
        Assert.Equal(new Rational(5, 4), new BinomialDistribution(5, new Rational(1, 2)).Variance);
        Assert.Equal(new Rational(2), new PoissonDistribution(new Rational(2)).Variance);
        Assert.Equal(new Rational(3), new GeometricDistribution(new Rational(1, 3)).Mean);
        Assert.Equal(new Rational(4, 3), new UniformDistribution(Rational.Zero, new Rational(4)).Variance);
        Assert.Equal(new Rational(6), new ChiSquaredDistribution(3).Variance);
    }
}
