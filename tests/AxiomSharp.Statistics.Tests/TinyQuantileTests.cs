using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

/// <summary>Quantiles keep their significant digits when they are tiny; so do the complements of the incomplete functions.</summary>
public class TinyQuantileTests
{
    private static Rational Tiny(int exponent) => new(BigInteger.One, BigInteger.Pow(10, exponent));

    private static void Relative(Rational expected, Rational actual, int places = 25)
        => Assert.True(Rational.Abs(actual / expected - 1) < Tiny(places), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void Gamma_and_beta_with_a_small_shape()
    {
        var p = new Rational(2, 5);
        // P(a, x) = x^a / Gamma(a + 1) (1 - a x / (a + 1) + ...), so x = (p Gamma(a + 1))^(1/a) up to a relative 1e-42
        var log = RationalMath.Ln(p, 90) + SpecialFunctions.LnGamma(new Rational(101, 100), 90);
        Relative(RationalMath.Exp(100 * log, 120), new GammaDistribution(new Rational(1, 100), 1).Quantile(p));
        // I_x(a, 1) = x^a, so the quantile is p^100 = 1.6e-40
        Relative(Rational.Pow(p, 100), new BetaDistribution(new Rational(1, 100), 1).Quantile(p));
    }

    [Fact]
    public void Tiny_probabilities()
    {
        // P(2, x) = x^2/2 - x^3/3 + ..., so with s = sqrt(2p): x = s (1 + s/3 + ...)
        var s = RationalMath.Sqrt(2 * Tiny(80), 100);
        Relative(s, new GammaDistribution(2, 1).Quantile(Tiny(80)));
        // chi-squared with 1 degree of freedom: F(x) = erf(sqrt(x/2)) = sqrt(2x/pi) (1 - x/6 + ...), so x = pi p^2 / 2
        Relative(RationalMath.Pi(90) * Tiny(40) / 2, new ChiSquaredDistribution(1).Quantile(Tiny(20)));
        Relative(Tiny(40), new BetaDistribution(2, 1).Quantile(Tiny(80)));   // I_x(2, 1) = x^2
        // F(2, 2) has F(x) = x / (1 + x)
        Relative(Tiny(40), new FDistribution(2, 2).Quantile(Tiny(40)));
    }

    [Fact]
    public void Symmetric_distributions_near_the_centre_and_far_out()
    {
        var pi = RationalMath.Pi(120);
        var p = Rational.Half + Tiny(40);
        // Phi(x) = 1/2 + x / sqrt(2 pi) - ..., relative error of the first term about x^2
        Relative(RationalMath.Sqrt(2 * pi, 100) * Tiny(40), NormalDistribution.Standard().Quantile(p));
        // Cauchy: F(t) = 1/2 + arctan(t)/pi, so t = tan(pi (p - 1/2)) = pi 1e-40 (1 + ...)
        Relative(pi * Tiny(40), new StudentTDistribution(1).Quantile(p));
        // and t = cot(pi 1e-40) = 1 / (pi 1e-40) (1 - ...) in the upper tail
        Relative(1 / (pi * Tiny(40)), new StudentTDistribution(1).Quantile(1 - Tiny(40)));
    }

    [Fact]
    public void Complements_with_a_tiny_shape()
    {
        var a = Tiny(40);
        // Q(a, x) = a E1(x) (1 + O(a)); E1(1) = 0.219383934395520273677163775460...
        var e1 = new Rational(BigInteger.Parse("219383934395520273677163775460"), BigInteger.Pow(10, 30));
        Relative(a * e1, SpecialFunctions.RegularizedGammaQ(a, 1));
        Relative(1 - a * e1, SpecialFunctions.RegularizedGammaP(a, 1));
        // I_x(2, b) = b (integral of t/(1-t) from 0 to x) (1 + O(b)) = b (-ln(1-x) - x)
        var x = new Rational(9, 10);
        Relative(a * (RationalMath.Ln(10, 60) - x), SpecialFunctions.RegularizedBeta(x, 2, a));
    }
}
