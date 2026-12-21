using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;

namespace AxiomSharp.NumericalAnalysis.Tests;

// NumericalIntegration.* with Func<Rational,Rational> and with symbolic Expression overloads.
public class IntegrationTests
{
    private const double Tolerance = 1e-6;
    private static readonly Rational Tiny = new(1, 1_000_000_000_000_000_000);   // 1e-18
    private static readonly Expression X = Expression.Variable("x");
    private static Rational E(int k) => new(1, System.Numerics.BigInteger.Pow(10, k));

    [Fact]
    public void TrapezoidalRule_LinearFunction_ExactIntegration()
    {
        // integral of (2x + 1) over [0,2] = 6
        var result = NumericalIntegration.TrapezoidalRule(x => x * 2 + 1, 0, 2, 10);

        Assert.Equal(new Rational(6), result.Value);
    }

    [Fact]
    public void TrapezoidalRule_QuadraticFunction_ApproximateIntegration()
    {
        // integral of x^2 over [0,3] = 9; trapezoid error = (b-a) h^2 f''/12 = 3 * 0.03^2 * 2 / 12 = 4.5e-4
        var result = NumericalIntegration.TrapezoidalRule(x => x * x, 0, 3, 100);

        Assert.True(Math.Abs(result.Value.ToDouble() - 9.0) < 1e-3);
        Assert.Equal(new Rational(9) + new Rational(9, 20000), result.Value); // exact composite value 9.00045
    }

    [Fact]
    public void SimpsonsRule_CubicFunction_ExactIntegration()
    {
        // integral of x^3 over [0,2] = 4 (Simpson is exact for cubics)
        var result = NumericalIntegration.SimpsonsRule(x => Rational.Pow(x, 3), 0, 2, 10);

        Assert.Equal(new Rational(4), result.Value);
    }

    [Fact]
    public void SimpsonsThreeEighthsRule_QuarticFunction_ApproximateIntegration()
    {
        // integral of x^4 over [0,1] = 1/5; composite 3/8 error ~ (b-a) h^4 f''''/80 = 1.45e-5 for n = 12
        var result = NumericalIntegration.Simpsons38Rule(x => Rational.Pow(x, 4), 0, 1, 12);

        Assert.True(Math.Abs(result.Value.ToDouble() - 0.2) < 1e-4);
    }

    [Fact]
    public void RombergIntegration_TrigonometricFunction_HighAccuracy()
    {
        // integral of sin(x) over [0, pi] = 2
        var result = NumericalIntegration.RombergIntegration(
            x => Rational.Sin(x), 0, new Rational(31416, 10000), maxIterations: 10, tolerance: new Rational(1, 1000000));

        Assert.True(Math.Abs(result.Value.ToDouble() - 2.0) < 0.01);
    }

    [Fact]
    public void RombergIntegration_Polynomial_IsExactAfterExtrapolation()
    {
        // x^5 over [0,1] = 1/6: Romberg column j removes the error terms up to h^(2j), so R(3,2) is exact for degree <= 5
        var result = NumericalIntegration.RombergIntegration(X.Power(5), X, 0, 1, maxIterations: 6, tolerance: new Rational(1, 1_000_000_000_000));

        Assert.Equal(new Rational(1, 6), result.Value);
    }

    [Fact]
    public void MidpointRule_ConstantFunction_ExactIntegration()
    {
        // integral of 5 over [1,4] = 15
        var result = NumericalIntegration.MidpointRule(x => 5, 1, 4, 3);

        Assert.Equal(new Rational(15), result.Value);
    }

    [Fact]
    public void MidpointRule_Quadratic_HasExpectedError()
    {
        // x^2 over [0,1] with n = 2: h = 1/2, M = 1/2 (1/16 + 9/16) = 5/16; exact 1/3, error -h^2 (b-a) f''/24 = -1/48
        var result = NumericalIntegration.MidpointRule(x => x * x, 0, 1, 2);

        Assert.Equal(new Rational(5, 16), result.Value);
        Assert.Equal(new Rational(1, 3) - new Rational(1, 48), result.Value);
    }

    [Fact]
    public void GaussianQuadrature_PolynomialFunction_ExactForDegree()
    {
        // integral of (x^3 + 2x^2 - x + 1) over [-1,1] = 4/3 + 2 = 10/3; 3-point Gauss-Legendre is exact up to degree 5
        var result = NumericalIntegration.GaussianQuadrature.GaussLegendre(
            x => Rational.Pow(x, 3) + 2 * x * x - x + 1, -1, 1, 3);

        Assert.True(Rational.Abs(result.Value - new Rational(10, 3)) < Tiny);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(8)]
    [InlineData(12)]
    public void GaussLegendre_IsExactUpToDegree_2n_minus_1(int n)
    {
        // integral of x^(2n-1) + x^(2n-2) over [0,2] = 2^(2n)/(2n) + 2^(2n-1)/(2n-1)
        var degree = 2 * n - 1;
        var exact = new Rational(System.Numerics.BigInteger.Pow(2, degree + 1), degree + 1)
                    + new Rational(System.Numerics.BigInteger.Pow(2, degree), degree);
        var result = NumericalIntegration.GaussianQuadrature.GaussLegendre(
            x => Rational.Pow(x, degree) + Rational.Pow(x, degree - 1), 0, 2, n);

        Assert.True(Rational.Abs(result.Value - exact) < new Rational(1, 1_000_000_000_000_000_000) * exact, $"n={n}");
    }

    [Fact]
    public void GaussLegendreRule_TwoPoints_NodesAreMinusPlusInverseSqrt3()
    {
        var (nodes, weights) = NumericalIntegration.GaussLegendreRule(2);

        var invSqrt3 = RationalMath.Sqrt(new Rational(1, 3), 40);
        Assert.True(Rational.Abs(nodes[1] - invSqrt3) < E(28));
        Assert.True(Rational.Abs(nodes[0] + invSqrt3) < E(28));
        Assert.True(Rational.Abs(weights[0] - 1) < Tiny && Rational.Abs(weights[1] - 1) < Tiny);
    }

    [Fact]
    public void GaussLegendreRule_ThreePoints_MatchesClosedForm()
    {
        var (nodes, weights) = NumericalIntegration.GaussLegendreRule(3);

        var sqrt35 = RationalMath.Sqrt(new Rational(3, 5), 40);
        Assert.True(Rational.Abs(nodes[2] - sqrt35) < Tiny);
        Assert.Equal(Rational.Zero, nodes[1]);
        Assert.True(Rational.Abs(weights[0] - new Rational(5, 9)) < Tiny);
        Assert.True(Rational.Abs(weights[1] - new Rational(8, 9)) < Tiny);
        // weights sum to 2 (integral of 1)
        Assert.True(Rational.Abs(weights.Aggregate(Rational.Zero, (a, b) => a + b) - 2) < Tiny);
    }

    [Fact]
    public void GaussLegendreQuadrature_StandardInterval_CorrectWeights()
    {
        // integral of e^x over [-1,1] = e - 1/e = 2.3504023872876028...
        var result = NumericalIntegration.GaussianQuadrature.GaussLegendre(x => RationalMath.Exp(x, 30), -1, 1, 8);

        Assert.True(Rational.Abs(result.Value - Rational.FromDouble(2.3504023872876028)) < new Rational(1, 1_000_000_000_000));
    }

    [Fact]
    public void GaussKronrod_G7K15_IsExactForDegree22()
    {
        // K15 is exact up to degree 3n+1 = 22; x^22 over [-1,1] = 2/23, G7 alone is only exact up to degree 13
        var result = NumericalIntegration.GaussianQuadrature.GaussKronrod(x => Rational.Pow(x, 22), -1, 1);

        Assert.True(Rational.Abs(result.Value - new Rational(2, 23)) < Tiny);
        Assert.True(result.Error > new Rational(1, 10_000));   // the Gauss part misses the high degree: error estimate is large
        Assert.Equal(15, result.FunctionEvaluations);
    }

    [Fact]
    public void GaussKronrod_KnownNodes_MatchPublishedG7K15()
    {
        // Independent check of the computed rule: outermost K15 node 0.9914553711208126, weight 0.02293532201052922
        var (nodes, weights, _, _) = NumericalIntegration.GaussianQuadrature.KronrodRule(7);

        Assert.Equal(15, nodes.Length);
        Assert.True(Rational.Abs(nodes[14] - Rational.FromDouble(0.9914553711208126)) < new Rational(1, 100_000_000_000_000));
        Assert.True(Rational.Abs(weights[14] - Rational.FromDouble(0.02293532201052922)) < new Rational(1, 100_000_000_000_000));
        Assert.Equal(Rational.Zero, nodes[7]);
    }

    [Fact]
    public void GaussKronrod_SmoothFunction_ErrorEstimateIsTiny()
    {
        // integral of 1/(1+x^2) over [0,1] = pi/4
        var result = NumericalIntegration.GaussKronrod(Rational.One / (Expression.Constant(1) + X * X), X, 0, 1);

        Assert.True(Rational.Abs(result.Value - RationalMath.Pi(30) / 4) < new Rational(1, 10_000_000_000), $"{result.Value.ToDouble()} err={result.Error.ToDouble()}");
        Assert.True(result.Error < new Rational(1, 1_000_000) && result.Error > Rational.Abs(result.Value - RationalMath.Pi(30) / 4), $"err={result.Error.ToDouble()} trueErr={(result.Value - RationalMath.Pi(30) / 4).ToDouble()}");
    }

    [Fact]
    public void ClenshawCurtis_CosineOverQuarterPeriod_HighAccuracy()
    {
        // integral of cos over [0, pi/2] = 1
        var pi = RationalMath.Pi(30);
        var result = NumericalIntegration.ClenshawCurtis(Expression.Cos(X), X, 0, pi / 2, 16);

        Assert.True(Rational.Abs(result.Value - 1) < new Rational(1, 1_000_000_000_000_000));
    }

    [Fact]
    public void ClenshawCurtis_IsExactForPolynomialsUpToDegreeN()
    {
        // x^8 over [0,1] = 1/9 with N = 8
        var result = NumericalIntegration.GaussianQuadrature.ClenshawCurtis(x => Rational.Pow(x, 8), 0, 1, 8);

        Assert.True(Rational.Abs(result.Value - new Rational(1, 9)) < Tiny);
    }

    [Fact]
    public void AdaptiveQuadrature_VariableFunction_MeetsToleranceRequirement()
    {
        // integral of 1/(1+100x^2) over [-1,1] = (2/10) atan(10) = 0.294225
        var result = NumericalIntegration.AdaptiveQuadrature(
            x => Rational.One / (Rational.One + 100 * x * x), -1, 1, new Rational(1, 100000));

        var exact = Rational.One / 5 * RationalMath.Atan(10, 30);
        Assert.True(Rational.Abs(result.Value - exact) < new Rational(1, 100000), $"got {result.Value.ToDouble()}");
        Assert.True(Rational.Abs(result.Value - exact) < result.Error * 20 + new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void AdaptiveQuadrature_Cubic_IsExact()
    {
        // Simpson (and its Richardson correction) is exact for cubics: delta = 0 on the first split
        var result = NumericalIntegration.AdaptiveQuadrature(x => Rational.Pow(x, 3) - x, 0, 2, new Rational(1, 1000));

        Assert.Equal(new Rational(2), result.Value);   // 4 - 2
        Assert.Equal(Rational.Zero, result.Error);
    }

    [Fact]
    public void AdaptiveQuadrature_Quartic_UsesRichardsonCorrection()
    {
        // x^4 over [0,1] = 1/5. Plain Simpson S1 = 5/24, S2 = 77/384 ... corrected S2 + (S2-S1)/15 is much closer
        var result = NumericalIntegration.AdaptiveQuadrature(x => Rational.Pow(x, 4), 0, 1, new Rational(1, 1_000_000_000));

        Assert.True(Rational.Abs(result.Value - new Rational(1, 5)) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void MonteCarloIntegration_SimpleFunction_StatisticalApproximation()
    {
        // integral of x^2 over [0,1] = 1/3 (std. error of the estimate ~ 0.003 for 10000 samples)
        var result = NumericalIntegration.MonteCarloIntegration(x => x * x, 0, 1, 10000);

        Assert.True(Math.Abs(result.Value.ToDouble() - 1.0 / 3.0) < 0.05);
    }

    [Fact]
    public void MonteCarloIntegration_WithSeed_IsReproducibleAndReportsStandardError()
    {
        var a = NumericalIntegration.MonteCarloIntegration(x => x * x, 0, 1, 10000, seed: 42);
        var b = NumericalIntegration.MonteCarloIntegration(x => x * x, 0, 1, 10000, seed: 42);

        Assert.Equal(a.Value, b.Value);
        // standard error (b-a) sigma / sqrt(N): sigma of x^2 on [0,1] is sqrt(1/5 - 1/9) = 0.298 -> 0.00298
        Assert.InRange(a.Error.ToDouble(), 0.0025, 0.0035);
        // the true value lies within a few standard errors
        Assert.True(Math.Abs(a.Value.ToDouble() - 1.0 / 3.0) < 5 * a.Error.ToDouble());
    }

    [Fact]
    public void NewtonCotesFormulas_VariousOrders_IncreasingAccuracy()
    {
        // integral of x^4 over [0,1] = 1/5
        Func<Rational, Rational> f = x => Rational.Pow(x, 4);

        var trapezoidal = NumericalIntegration.TrapezoidalRule(f, 0, 1, 100);
        var simpsons = NumericalIntegration.SimpsonsRule(f, 0, 1, 100);

        var trapezoidalError = Math.Abs(trapezoidal.Value.ToDouble() - 0.2);
        var simpsonsError = Math.Abs(simpsons.Value.ToDouble() - 0.2);

        Assert.True(simpsonsError < trapezoidalError);
    }

    [Fact]
    public void ExpressionOverloads_AgreeWithDelegates()
    {
        var f = X * X + Expression.Constant(1);
        Func<Rational, Rational> g = x => x * x + 1;

        Assert.Equal(NumericalIntegration.TrapezoidalRule(g, 0, 3, 7).Value, NumericalIntegration.TrapezoidalRule(f, X, 0, 3, 7).Value);
        Assert.Equal(NumericalIntegration.SimpsonsRule(g, 0, 3, 6).Value, NumericalIntegration.SimpsonsRule(f, X, 0, 3, 6).Value);
        Assert.Equal(NumericalIntegration.Simpsons38Rule(g, 0, 3, 6).Value, NumericalIntegration.Simpsons38Rule(f, X, 0, 3, 6).Value);
        Assert.Equal(new Rational(12), NumericalIntegration.SimpsonsRule(f, X, 0, 3, 2).Value);   // 9 + 3, exact
    }

    [Fact]
    public void ExpressionIntegrand_WithContextConstant()
    {
        // integral of k x over [0, 2] with k = 3 bound in the context: 6
        var k = Expression.Variable("k");
        var result = NumericalIntegration.GaussLegendre(k * X, X, 0, 2, 2, EvaluationContext.Of(("k", 3)));

        Assert.True(Rational.Abs(result.Value - 6) < Tiny);
    }

    [Fact]
    public void CompositeIntegration_LargeInterval_AccurateResult()
    {
        // integral of x over [0,100] = 5000 (TrapezoidalRule is the composite trapezoid rule)
        var result = NumericalIntegration.TrapezoidalRule(x => x, 0, 100, 100);

        Assert.Equal(new Rational(5000), result.Value);
    }

    [Fact]
    public void Steps_Romberg_OneSectionPerRow()
    {
        var solution = Steps.Capture(() => NumericalIntegration.RombergIntegration(X * X, X, 0, 1, 5));

        Assert.Equal(new Rational(1, 3), solution.Value.Value);
        Assert.Contains(solution.Steps, s => s.Description.StartsWith("Row 0"));
        Assert.Contains(solution.Steps, s => s.Description.StartsWith("Row 2"));
        Assert.Contains(solution.Steps, s => s.Description.StartsWith("Stopping criterion"));
    }

    [Fact]
    public void Steps_GaussLegendre_ReportsNodesAndWeights()
    {
        var solution = Steps.Capture(() => NumericalIntegration.GaussLegendre(X * X, X, 0, 1, 3));

        Assert.Contains(solution.Steps, s => s.Description == "Nodes");
        Assert.Contains(solution.Steps, s => s.Description == "Weights");
        Assert.Contains(solution.Steps, s => s.Description == "Integral");
    }

    [Fact]
    public void DoubleExponentialQuadrature_InfiniteInterval_HandlesCorrectly()
    {
        // integral of e^(-x^2) over R = sqrt(pi) = 1.7724538509055160...
        var result = NumericalIntegration.DoubleExponentialRealLine(Expression.Exp(-(X * X)), X);

        Assert.True(Rational.Abs(result.Value - RationalMath.Sqrt(RationalMath.Pi(30), 30)) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void DoubleExponential_HalfLine_AndEndpointSingularity()
    {
        // integral of e^(-x) over [0, inf) = 1
        var half = NumericalIntegration.DoubleExponentialToInfinity(Expression.Exp(-X), X, 0);
        Assert.True(Rational.Abs(half.Value - 1) < new Rational(1, 1_000_000_000));

        // integral of 1/sqrt(x) over [0,1] = 2: integrable singularity at the end point
        var singular = NumericalIntegration.DoubleExponentialQuadrature(Expression.Constant(1) / Expression.Sqrt(X), X, 0, 1);
        Assert.True(Rational.Abs(singular.Value - 2) < new Rational(1, 100_000_000));
    }

    [Fact]
    public void DoubleExponential_RationalIntegrand_OnFiniteInterval()
    {
        // integral of 1/(1+x^2) over [-1,1] = pi/2; and over [0, inf) = pi/2 as well
        var finite = NumericalIntegration.DoubleExponentialQuadrature(x => Rational.One / (1 + x * x), -1, 1);
        var infinite = NumericalIntegration.DoubleExponentialToInfinity(x => Rational.One / (1 + x * x), 0);
        var halfPi = RationalMath.Pi(30) / 2;

        Assert.True(Rational.Abs(finite.Value - halfPi) < new Rational(1, 1_000_000_000));
        Assert.True(Rational.Abs(infinite.Value - halfPi) < new Rational(1, 100_000_000));
    }
}
