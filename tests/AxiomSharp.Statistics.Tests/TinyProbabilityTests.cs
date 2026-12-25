using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Statistics.Tests;

/// <summary>Densities and tail probabilities far out keep their significant digits instead of rounding to 0.</summary>
public class TinyProbabilityTests
{
    private static Rational E(Rational x) => RationalMath.Exp(x, 600);

    private static Rational Tiny(int exponent) => new(BigInteger.One, BigInteger.Pow(10, exponent));

    private static void Relative(Rational expected, Rational actual, int places = 25)
        => Assert.True(Rational.Abs(actual / expected - 1) < Tiny(places), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    [Fact]
    public void Normal_density_and_tails()
    {
        var normal = NormalDistribution.Standard();
        var root = RationalMath.Sqrt(2 * RationalMath.Pi(600), 600);
        var density = E(-200) / root;                     // phi(20) = e^(-200) / sqrt(2 pi)
        Relative(density, normal.ProbabilityDensity(20));
        Relative(density / Tiny(40), new NormalDistribution(0, Tiny(40)).ProbabilityDensity(20 * Tiny(40)));
        // Mills ratio: phi(z)/z (1 - 1/z^2) < Q(z) < phi(z)/z
        foreach (var tail in new[] { normal.SurvivalProbability(20), normal.CumulativeProbability(-20) })
        {
            Assert.True(tail < density / 20 && tail > density / 20 * (1 - new Rational(1, 400)), $"{tail.ToDouble()}");
        }
    }

    [Fact]
    public void Exponential_and_gamma()
    {
        var exponential = new ExponentialDistribution(1);
        Relative(E(-1000), exponential.ProbabilityDensity(1000));
        Relative(E(-1000), exponential.SurvivalProbability(1000));
        // 1 - e^(-x) = x - x^2/2 + ...
        Relative(Tiny(50), exponential.CumulativeProbability(Tiny(50)));
        // -ln(1 - p) = p + p^2/2 + ...
        Relative(Tiny(50), exponential.Quantile(Tiny(50)));

        // chi-squared with 2 degrees of freedom is exponential with rate 1/2
        var chi = new ChiSquaredDistribution(2);
        Relative(E(-250), chi.SurvivalProbability(500));
        Relative(Tiny(50) / 2, chi.CumulativeProbability(Tiny(50)));
        Relative(E(-500), new GammaDistribution(1, 1).SurvivalProbability(500));
    }

    [Fact]
    public void Poisson()
    {
        BigInteger factorial = 1;
        for (int i = 2; i <= 40; i++)
        {
            factorial *= i;
        }

        var mass = E(-1) / new Rational(factorial);      // e^(-1) / 40!
        Relative(mass, new PoissonDistribution(1).ProbabilityMass(40));
        Relative(E(-100), new PoissonDistribution(100).CumulativeProbability(0));
        // P(X > 40) = sum over i >= 41 of e^(-1)/i!
        var tail = Rational.Zero;
        var term = mass;
        for (int i = 41; i < 80; i++)
        {
            term /= i;
            tail += term;
        }

        Relative(tail, new PoissonDistribution(1).SurvivalProbability(40));
    }

    [Fact]
    public void Student_F_and_beta()
    {
        var pi = RationalMath.Pi(200);
        var cauchy = new StudentTDistribution(1);
        var t = Rational.Pow(10, 30);
        Relative(1 / (pi * (1 + t * t)), cauchy.ProbabilityDensity(t));
        // 1/2 - arctan(t)/pi = arctan(1/t)/pi = 1/(pi t) (1 - 1/(3 t^2) + ...)
        Relative(1 / (pi * t), cauchy.SurvivalProbability(t));
        Relative(1 / (pi * t), cauchy.CumulativeProbability(-t));

        // F(2, d2) has the survival function (1 + 2x/d2)^(-d2/2): 21^(-50) at x = 1000, d2 = 100
        Relative(Rational.Pow(new Rational(1, 21), 50), new FDistribution(2, 100).SurvivalProbability(1000));

        Relative(Tiny(60), new BetaDistribution(2, 1).CumulativeProbability(Tiny(30)));   // x^2
        Relative(2 * Tiny(50), new BetaDistribution(1, 2).CumulativeProbability(Tiny(50)));   // 1 - (1 - x)^2
        Relative(50 * Tiny(294), new BetaDistribution(1, 50).ProbabilityDensity(1 - Tiny(6)));   // 50 (1 - x)^49
        // B(100, 1) = 1/100 and B(1, b) = 1/b are fine; B(60, 60) = 59!^2 / 119!
        BigInteger a = 1, b = 1;
        for (int i = 2; i <= 119; i++)
        {
            b *= i;
            if (i <= 59)
            {
                a *= i;
            }
        }

        Relative(new Rational(a * a, b), SpecialFunctions.Beta(60, 60));
    }

    [Fact]
    public void Values_far_below_any_use_are_zero()
    {
        Assert.Equal(Rational.Zero, NormalDistribution.Standard().ProbabilityDensity(1000000));
        Assert.Equal(Rational.Zero, NormalDistribution.Standard().SurvivalProbability(1000000));
        Assert.Equal(Rational.Zero, new ExponentialDistribution(1).SurvivalProbability(Rational.Pow(10, 30)));
    }
}
