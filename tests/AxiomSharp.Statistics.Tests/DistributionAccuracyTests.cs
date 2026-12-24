using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;

namespace AxiomSharp.Statistics.Tests;

/// <summary>
/// Accuracy of the special functions, densities, distribution functions and quantiles.
/// Reference values come from closed forms (exact rational arithmetic or RationalMath at higher precision) or from
/// well-known constants, never from the implementation under test.
/// </summary>
public class DistributionAccuracyTests
{
    private static readonly Rational Tight = Rational.Parse("1/1000000000000000000000000000"); // 1e-27

    private static void AssertWithin(Rational expected, Rational actual, Rational? tolerance = null)
    {
        var tol = tolerance ?? Tight;
        Assert.True(Rational.Abs(expected - actual) < tol,
            $"expected {expected.ToDouble():R}, got {actual.ToDouble():R}, difference {(expected - actual).ToDouble():E3}");
    }

    private static void AssertClose(double expected, Rational actual, double tol = 1e-12)
        => Assert.True(Math.Abs(actual.ToDouble() - expected) < tol, $"expected {expected:R}, got {actual.ToDouble():R}");

    private static readonly EvaluationContext Digits40 = EvaluationContext.Empty.WithDigits(40);

    // ---- Gamma / Beta / erf ----

    [Fact]
    public void Gamma_IntegersAndHalfIntegers_AreExactOrExactMultiplesOfSqrtPi()
    {
        Assert.Equal(new Rational(24), SpecialFunctions.Gamma(new Rational(5)));
        Assert.Equal(Rational.One, SpecialFunctions.Gamma(Rational.One));
        // Gamma(7/2) = 15/8 sqrt(pi)
        AssertWithin(new Rational(15, 8) * RationalMath.Sqrt(RationalMath.Pi(40), 40), SpecialFunctions.Gamma(new Rational(7, 2)));
        AssertWithin(RationalMath.Sqrt(RationalMath.Pi(40), 40), SpecialFunctions.Gamma(Rational.Half));
    }

    [Fact]
    public void Gamma_OtherArguments_MatchKnownValues()
    {
        AssertClose(2.678938534707747633, SpecialFunctions.Gamma(new Rational(1, 3)));
        AssertClose(2.991568987687590, SpecialFunctions.Gamma(new Rational(3, 10)), 1e-14);
        // recurrence Gamma(x+1) = x Gamma(x) at 40 digits
        var x = new Rational(37, 10);
        AssertWithin(x * SpecialFunctions.Gamma(x, 40), SpecialFunctions.Gamma(x + 1, 40), Rational.Parse("1/10000000000000000000000000000000000"));
    }

    [Fact]
    public void Beta_Function_MatchesGammaIdentity()
    {
        // B(1/3, 2/3) = pi / sin(pi/3) = 2 pi / sqrt(3)
        AssertWithin(2 * RationalMath.Pi(40) / RationalMath.Sqrt(new Rational(3), 40), SpecialFunctions.Beta(new Rational(1, 3), new Rational(2, 3)));
        Assert.Equal(new Rational(1, 12), SpecialFunctions.Beta(new Rational(2), new Rational(3)));
    }

    [Fact]
    public void Erf_KnownValues()
    {
        Assert.Equal(Rational.Zero, SpecialFunctions.Erf(Rational.Zero));
        AssertClose(0.8427007929497149, SpecialFunctions.Erf(Rational.One));
        AssertClose(-0.8427007929497149, SpecialFunctions.Erf(-Rational.One));
        AssertClose(1 - 0.8427007929497149, SpecialFunctions.Erfc(Rational.One));
    }

    [Fact]
    public void RegularizedBeta_ArcsineLawAndSymmetry()
    {
        // I_x(1/2, 1/2) = (2/pi) asin(sqrt x)
        var x = new Rational(3, 10);
        var reference = 2 * RationalMath.Asin(RationalMath.Sqrt(x, 45), 45) / RationalMath.Pi(45);
        AssertWithin(reference, SpecialFunctions.RegularizedBeta(x, Rational.Half, Rational.Half));

        // I_x(a,b) + I_{1-x}(b,a) = 1
        var a = new Rational(5, 2);
        var b = new Rational(3, 2);
        var sum = SpecialFunctions.RegularizedBeta(x, a, b) + SpecialFunctions.RegularizedBeta(Rational.One - x, b, a);
        AssertWithin(Rational.One, sum);

        // integer parameters: I_x(2,3) = 6x^2 - 8x^3 + 3x^4
        var half = Rational.Half;
        Assert.True(Rational.Abs(SpecialFunctions.RegularizedBeta(half, 2, 3) - new Rational(11, 16)) < Tight);
    }

    [Fact]
    public void RegularizedGamma_IntegerShapeIsPoissonTail()
    {
        // P(2, x) = 1 - e^-x (1 + x), x = 3
        var x = new Rational(3);
        var reference = Rational.One - RationalMath.Exp(-x, 45) * (Rational.One + x);
        AssertWithin(reference, SpecialFunctions.RegularizedGammaP(new Rational(2), x));
        AssertWithin(Rational.One - reference, SpecialFunctions.RegularizedGammaQ(new Rational(2), x));
    }

    // ---- discrete ----

    [Fact]
    public void Poisson_PmfAndCdf_IncludeExponentialFactor()
    {
        var dist = new PoissonDistribution(Rational.One);
        var invE = RationalMath.Exp(-Rational.One, 40);
        AssertWithin(invE, dist.ProbabilityMass(Rational.Zero));
        AssertWithin(new Rational(5, 2) * invE, dist.CumulativeProbability(new Rational(2)));
        // the PMFs sum to (almost) one
        var total = Rational.Zero;
        for (int k = 0; k < 40; k++)
        {
            total += new PoissonDistribution(new Rational(3)).ProbabilityMass(new Rational(k));
        }

        Assert.True(Rational.One - total < Rational.Parse("1/1000000000000000"));
    }

    [Fact]
    public void Hypergeometric_Exact()
    {
        var dist = new HypergeometricDistribution(10, 4, 3);
        Assert.Equal(new Rational(1, 6), dist.ProbabilityMass(Rational.Zero));   // C(6,3)/C(10,3) = 20/120
        Assert.Equal(new Rational(1, 2), dist.ProbabilityMass(Rational.One));    // 4*15/120
        Assert.Equal(new Rational(6, 5), dist.Mean);                              // 3*4/10
        Assert.Equal(new Rational(14, 25), dist.Variance);                        // 3 * 0.4 * 0.6 * 7/9
        Assert.Equal(Rational.One, dist.CumulativeProbability(new Rational(10)));
    }

    [Fact]
    public void DiscreteQuantiles_AreSmallestValueWithCdfAtLeastP()
    {
        var binomial = new BinomialDistribution(4, new Rational(1, 2));    // cdf 1/16, 5/16, 11/16, 15/16, 1
        Assert.Equal(new Rational(2), binomial.Quantile(new Rational(1, 2)));
        Assert.Equal(new Rational(1), binomial.Quantile(new Rational(5, 16)));
        Assert.Equal(new Rational(4), binomial.Quantile(new Rational(99, 100)));

        var geometric = new GeometricDistribution(new Rational(1, 2));      // cdf(k) = 1 - 2^-k
        Assert.Equal(new Rational(4), geometric.Quantile(new Rational(9, 10)));

        var poisson = new PoissonDistribution(new Rational(4));
        var q = poisson.Quantile(new Rational(95, 100));
        Assert.True(poisson.CumulativeProbability(q) >= new Rational(95, 100));
        Assert.True(poisson.CumulativeProbability(q - 1) < new Rational(95, 100));
    }

    // ---- continuous ----

    [Fact]
    public void Exponential_ClosedForm()
    {
        var dist = new ExponentialDistribution(new Rational(1, 2));
        AssertWithin(new Rational(1, 2) * RationalMath.Exp(-Rational.One, 40), dist.ProbabilityDensity(new Rational(2)));
        AssertWithin(Rational.One - RationalMath.Exp(new Rational(-3, 2), 40), dist.CumulativeProbability(new Rational(3)));
        // quantile: -ln(1/2) / lambda = 2 ln 2
        AssertWithin(2 * RationalMath.Ln(new Rational(2), 40), dist.Quantile(Rational.Half));
    }

    [Fact]
    public void Normal_KnownValues()
    {
        var z = NormalDistribution.Standard();
        AssertClose(0.3989422804014327, z.ProbabilityDensity(Rational.Zero));
        AssertClose(0.8413447460685429, z.CumulativeProbability(Rational.One));
        AssertClose(0.15865525393145707, z.CumulativeProbability(-Rational.One));
        AssertClose(0.9750021048517795, z.CumulativeProbability(new Rational(196, 100)));
        Assert.Equal(Rational.Half, z.CumulativeProbability(Rational.Zero));
        AssertClose(0.15865525393145707, z.SurvivalProbability(Rational.One));

        var shifted = new NormalDistribution(10, 2);
        AssertClose(0.8413447460685429, shifted.CumulativeProbability(12));
        Assert.Equal(new Rational(2), shifted.StandardDeviation);
    }

    [Fact]
    public void Normal_CdfMatchesIndependentTaylorSeries()
    {
        // Phi(z) = 1/2 + phi(0) * sum (-1)^n z^(2n+1) / (2^n n! (2n+1)); z = 3/2, 40 terms, exact rational arithmetic
        var z = new Rational(3, 2);
        var sum = Rational.Zero;
        var power = z;
        var factorial = Rational.One;
        for (int n = 0; n < 60; n++)
        {
            if (n > 0)
            {
                factorial *= n;
            }

            var term = power / (Rational.Pow(new Rational(2), n) * factorial * (2 * n + 1));
            sum += n % 2 == 0 ? term : -term;
            power *= z * z;
        }
        var phi0 = Rational.One / RationalMath.Sqrt(2 * RationalMath.Pi(45), 45);
        AssertWithin(Rational.Half + phi0 * sum, NormalDistribution.Standard().CumulativeProbability(z));
    }

    [Fact]
    public void ChiSquared_ClosedFormsAndTable()
    {
        // k = 2: F(x) = 1 - e^(-x/2), f(x) = e^(-x/2)/2
        var two = new ChiSquaredDistribution(2);
        AssertWithin(Rational.One - RationalMath.Exp(new Rational(-5, 2), 40), two.CumulativeProbability(5));
        AssertWithin(RationalMath.Exp(new Rational(-5, 2), 40) / 2, two.ProbabilityDensity(5));
        AssertClose(0.207554, new ChiSquaredDistribution(3).ProbabilityDensity(2), 1e-6);

        // table values of the 0.95 quantile
        AssertClose(3.841458820694124, new ChiSquaredDistribution(1).Quantile(new Rational(95, 100)));
        AssertClose(5.991464547107979, two.Quantile(new Rational(95, 100)));
        AssertClose(11.070497693516351, new ChiSquaredDistribution(5).Quantile(new Rational(95, 100)));
    }

    [Fact]
    public void StudentT_ClosedFormsAndTable()
    {
        // nu = 1 (Cauchy): F(t) = 1/2 + atan(t)/pi; F(1) = 3/4
        var cauchy = new StudentTDistribution(1);
        AssertWithin(new Rational(3, 4), cauchy.CumulativeProbability(Rational.One));
        var t = new Rational(5, 2);
        AssertWithin(Rational.Half + RationalMath.Atan(t, 45) / RationalMath.Pi(45), cauchy.CumulativeProbability(t));
        // nu = 2: F(t) = 1/2 + t / (2 sqrt(2 + t^2))
        var two = new StudentTDistribution(2);
        AssertWithin(Rational.Half + t / (2 * RationalMath.Sqrt(2 + t * t, 45)), two.CumulativeProbability(t));

        AssertClose(0.379607, new StudentTDistribution(5).ProbabilityDensity(Rational.Zero), 1e-6);
        Assert.Equal(Rational.Half, two.CumulativeProbability(Rational.Zero));
        // Cauchy quantile: tan(pi (p - 1/2)) with p = 0.975
        AssertWithin(RationalMath.Tan(RationalMath.Pi(45) * new Rational(475, 1000), 45), cauchy.Quantile(new Rational(975, 1000)));
        AssertClose(2.7764451051977987, new StudentTDistribution(4).Quantile(new Rational(975, 1000)));
        AssertClose(2.2281388519862744, new StudentTDistribution(10).Quantile(new Rational(975, 1000)));
        // symmetry
        AssertClose(-2.2281388519862744, new StudentTDistribution(10).Quantile(new Rational(25, 1000)));
    }

    [Fact]
    public void FDistribution_ClosedFormAndTable()
    {
        // d1 = 2: F(x) = 1 - (1 + 2x/d2)^(-d2/2); d2 = 6: 1 - (1 + x/3)^-3 (exact rational for rational x)
        var f = new FDistribution(2, 6);
        var x = new Rational(37);
        AssertWithin(Rational.One - Rational.Pow(Rational.One + x / 3, -3), f.CumulativeProbability(x));
        AssertWithin(Rational.Pow(Rational.One + x / 3, -3), f.SurvivalProbability(x));
        // 0.95 quantile: 3 (20^(1/3) - 1)
        AssertClose(3 * (Math.Pow(20, 1.0 / 3) - 1), f.Quantile(new Rational(95, 100)), 1e-12);
        AssertClose(6.5914, new FDistribution(3, 4).Quantile(new Rational(95, 100)), 1e-3);
        AssertClose(0.495480, new FDistribution(5, 10).ProbabilityDensity(Rational.One), 1e-6);
    }

    [Fact]
    public void GammaAndBeta_Distributions()
    {
        // Gamma(1, lambda) is the exponential distribution
        var gamma = new GammaDistribution(1, new Rational(2));
        var exponential = new ExponentialDistribution(new Rational(2));
        AssertWithin(exponential.CumulativeProbability(new Rational(3, 5)), gamma.CumulativeProbability(new Rational(3, 5)));
        AssertWithin(exponential.ProbabilityDensity(new Rational(3, 5)), gamma.ProbabilityDensity(new Rational(3, 5)));
        Assert.Equal(new Rational(1, 2), gamma.Mean);
        // chi-squared k is Gamma(k/2, 1/2)
        AssertWithin(new ChiSquaredDistribution(5).CumulativeProbability(7), new GammaDistribution(new Rational(5, 2), Rational.Half).CumulativeProbability(7));

        // Beta(2,3): F(1/2) = 11/16, f(x) = 12 x (1-x)^2
        var beta = new BetaDistribution(2, 3);
        AssertWithin(new Rational(11, 16), beta.CumulativeProbability(Rational.Half));
        Assert.Equal(new Rational(3, 2), beta.ProbabilityDensity(Rational.Half));
        Assert.Equal(new Rational(2, 5), beta.Mean);
        Assert.Equal(new Rational(1, 25), beta.Variance);        // ab / ((a+b)^2 (a+b+1)) = 6/150
    }

    [Theory]
    [InlineData("0.5")]
    [InlineData("0.9")]
    [InlineData("0.999")]
    public void Quantiles_InvertTheDistributionFunction(string pText)
    {
        var p = Rational.FromDecimal(decimal.Parse(pText, System.Globalization.CultureInfo.InvariantCulture));
        var tolerance = Rational.Parse("1/1000000000000000000000000000");     // 1e-27
        ContinuousDistribution[] distributions =
        [
            new NormalDistribution(3, 2), new ChiSquaredDistribution(4), new StudentTDistribution(7), new FDistribution(4, 9),
            new ExponentialDistribution(new Rational(3)), new GammaDistribution(new Rational(5, 2), 2), new BetaDistribution(2, 5),
        ];
        foreach (var d in distributions)
        {
            var q = d.Quantile(p);
            Assert.True(Rational.Abs(d.CumulativeProbability(q) - p) < tolerance, $"{d.GetType().Name}: F(Q({pText})) differs from p");
        }
    }

    [Fact]
    public void ContextDigits_ControlTheAccuracy()
    {
        var z = NormalDistribution.Standard();
        var coarse = z.CumulativeProbability(Rational.One, EvaluationContext.Empty.WithDigits(10));
        var fine = z.CumulativeProbability(Rational.One, Digits40);
        Assert.True(Rational.Abs(coarse - fine) < Rational.Parse("1/10000000000"));
        Assert.True(Rational.Abs(coarse - fine) > Rational.Zero);   // coarse is rounded to 10 digits, fine is not
        // 40 digit value of Phi(1): 0.8413447460685429485852325456320379224779...
        AssertWithin(Rational.Parse("8413447460685429485852325456320379224779/10000000000000000000000000000000000000000"), fine,
            Rational.Parse("1/1000000000000000000000000000000000000"));
    }

    [Fact]
    public void StandardDeviation_OfDistributions_IsSquareRootOfVariance()
    {
        Assert.Equal(new Rational(3), new ExponentialDistribution(new Rational(1, 3)).StandardDeviation);   // 1/lambda
        AssertClose(Math.Sqrt(6), new ChiSquaredDistribution(3).StandardDeviation);
        AssertClose(Math.Sqrt(3), new UniformDistribution(0, 6).StandardDeviation);                         // variance 36/12
    }

    private static Rational Fact(int n)
    {
        var product = System.Numerics.BigInteger.One;
        for (int i = 2; i <= n; i++)
        {
            product *= i;
        }

        return new Rational(product);
    }

    // For integer shapes every density is a rational number (times one exponential), computed here exactly.
    [Fact]
    public void Densities_WithLargeParameters_MatchTheExactValues()
    {
        var tol = Rational.Parse("1/100000000000000000000"); // 1e-20

        // Beta(200, 150) at 4/7: (a+b-1)!/((a-1)!(b-1)!) x^(a-1) (1-x)^(b-1)
        var x = new Rational(4, 7);
        var beta = Fact(349) / (Fact(199) * Fact(149)) * Rational.Pow(x, 199) * Rational.Pow(1 - x, 149);
        AssertWithin(beta, new BetaDistribution(200, 150).ProbabilityDensity(x), tol);

        // F(200, 150): d1/d2 = 4/3, a = 100, b = 75, B(a,b) = (a-1)!(b-1)!/(a+b-1)!
        var ratio = new Rational(4, 3);
        var f = new Rational(11, 10);
        var fisher = Rational.Pow(ratio, 100) * Rational.Pow(f, 99) / Rational.Pow(1 + ratio * f, 175) * Fact(174) / (Fact(99) * Fact(74));
        AssertWithin(fisher, new FDistribution(200, 150).ProbabilityDensity(f), tol);

        // chi squared with 200 degrees of freedom at 210
        var chi = Rational.Pow(210, 99) / (Rational.Pow(2, 100) * Fact(99)) * RationalMath.Exp(-105, 200);
        AssertWithin(chi, new ChiSquaredDistribution(200).ProbabilityDensity(210), tol);

        // Gamma(99, 4/3) at 110
        var rate = new Rational(4, 3);
        var gamma = Rational.Pow(rate, 99) * Rational.Pow(110, 98) / Fact(98) * RationalMath.Exp(-rate * 110, 200);
        AssertWithin(gamma, new GammaDistribution(99, rate).ProbabilityDensity(110), tol);
    }

    [Fact]
    public void PoissonMass_WithLargeLambda_MatchesTheExactValue()
    {
        var expected = Rational.Pow(120, 78) / Fact(78) * RationalMath.Exp(-120, 200);
        AssertWithin(expected, new PoissonDistribution(120).ProbabilityMass(78));
    }

    [Fact]
    public void DistributionFunctions_FarInTheTails_AreZeroOrOne()
    {
        var normal = new NormalDistribution(0, 1);
        Assert.Equal(Rational.Zero, normal.CumulativeProbability(-300));
        Assert.Equal(Rational.One, normal.CumulativeProbability(300));
        Assert.Equal(Rational.Zero, normal.SurvivalProbability(300));
        Assert.Equal(Rational.One, new GammaDistribution(3, 1).CumulativeProbability(100000));
        Assert.Equal(Rational.Zero, new ChiSquaredDistribution(3).SurvivalProbability(100000));
        Assert.Equal(Rational.Zero, SpecialFunctions.RegularizedBeta(new Rational(1, 1000), 20000, 2));
    }
}
