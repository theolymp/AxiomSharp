using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;
using static AxiomSharp.NumericalAnalysis.AdvancedNumericalMethods;

namespace AxiomSharp.NumericalAnalysis.Tests;

public class AdvancedNumericalMethodsTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    [Fact]
    public void FivePointStencil_IsExactForQuartics()
    {
        // f = x^4: f'(2) = 32, exact for degree <= 4
        Assert.Equal(new Rational(32), NumericalDifferentiation.FivePointStencil(x => Rational.Pow(x, 4), 2, new Rational(1, 3)));
    }

    [Fact]
    public void CentralDifference_ErrorMatchesLeadingTerm()
    {
        // f = x^3 at 1: (f(1+h)-f(1-h))/2h = 3 + h^2 exactly
        var h = new Rational(1, 10);
        Assert.Equal(3 + h * h, NumericalDifferentiation.CentralDifference(X * X * X, X, 1, h));
        Assert.Equal(new Rational(2), NumericalDifferentiation.SecondDerivative(x => x * x, 5, new Rational(1, 7)));
        Assert.Equal(new Rational(331, 100), NumericalDifferentiation.ForwardDifference(x => x * x * x, 1, new Rational(1, 10)));
    }

    [Fact]
    public void Richardson_RemovesLeadingErrorTerm()
    {
        // central difference of x^3 at 1: D(h) = 3 + h^2; extrapolation gives exactly 3
        Assert.Equal(new Rational(3), NumericalDifferentiation.RichardsonExtrapolation(x => x * x * x, 1, new Rational(1, 2)));
    }

    [Fact]
    public void NewtonRaphsonSystem_CircleAndLine_FindsSqrt2()
    {
        // x^2 + y^2 = 4, x = y  ->  x = y = sqrt 2
        var sol = NonlinearSystems.NewtonRaphsonSystem([X * X + Y * Y - 4, X - Y], [X, Y], [1, 1], tolerance: new Rational(1, 1_000_000_000_000));

        var s2 = Rational.FromDouble(Math.Sqrt(2));
        Assert.True(Rational.Abs(sol[0] - s2) < new Rational(1, 1_000_000_000));
        Assert.True(Rational.Abs(sol[1] - s2) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void NewtonRaphsonSystem_Linear_IsExactInOneStep()
    {
        // 2x + y = 5, x - y = 1 -> (2, 1)
        var sol = NonlinearSystems.NewtonRaphsonSystem(
            v => [2 * v[0] + v[1] - 5, v[0] - v[1] - 1],
            v => new Rational[,] { { 2, 1 }, { 1, -1 } }, [0, 0]);

        Assert.Equal(new Rational[] { 2, 1 }, sol);
    }

    [Fact]
    public void NewtonRaphsonSystem_SingularJacobian_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => NonlinearSystems.NewtonRaphsonSystem(
            v => [v[0] * v[0], v[1]], v => new Rational[,] { { 0, 0 }, { 0, 1 } }, [0, 1]));
    }

    [Fact]
    public void BroydenMethod_ConvergesOnSmoothSystem()
    {
        var sol = NonlinearSystems.BroydenMethod(v => [v[0] * v[0] + v[1] * v[1] - 4, v[0] - v[1]], [1, new Rational(3, 2)], new Rational(1, 1_000_000_000));

        Assert.True(Math.Abs(sol[0].ToDouble() - Math.Sqrt(2)) < 1e-6);
        Assert.True(Math.Abs(sol[1].ToDouble() - Math.Sqrt(2)) < 1e-6);
    }

    [Fact]
    public void GoldenSection_FindsParabolaMinimum()
    {
        var m = OptimizationAlgorithms.GoldenSectionSearch(X * X - X * 3 + 2, X, 0, 5, new Rational(1, 1_000_000_000));

        Assert.True(Rational.Abs(m - new Rational(3, 2)) < new Rational(1, 100_000_000));
    }

    [Fact]
    public void NelderMead_FindsMinimumOfShiftedParabolaWithUserSimplex()
    {
        // (x-1)^2 + (y+2)^2 + 3 from a user-chosen simplex
        var p = OptimizationAlgorithms.NelderMead(
            v => (v[0] - 1) * (v[0] - 1) + (v[1] + 2) * (v[1] + 2) + 3,
            [[0, 0], [2, 0], [0, 2]], new Rational(1, 1_000_000_000_000), 500);

        Assert.True(Math.Abs(p[0].ToDouble() - 1) < 1e-4);
        Assert.True(Math.Abs(p[1].ToDouble() + 2) < 1e-4);
    }

    [Fact]
    public void NelderMead_ExpressionOverload_AndNonSmoothFunction()
    {
        // |x| + |y - 1| is non-smooth, minimum 0 at (0, 1)
        var f = Expression.Abs(X) + Expression.Abs(Y - 1);
        var p = OptimizationAlgorithms.NelderMead(f, [X, Y], [new Rational(3), new Rational(-2)], tolerance: new Rational(1, 100_000), maxIterations: 400);

        Assert.True(Math.Abs(p[0].ToDouble()) < 1e-3);
        Assert.True(Math.Abs(p[1].ToDouble() - 1) < 1e-3);
    }

    [Fact]
    public void QuadratureWrappers_AreCorrect()
    {
        // 4-point Gauss-Legendre is exact for degree 7: x^7 + 1 over [0,1] = 1/8 + 1
        var v = AdvancedNumericalMethods.NumericalIntegration.GaussLegendre(x => Rational.Pow(x, 7) + 1, 0, 1, 4);
        Assert.True(Rational.Abs(v - new Rational(9, 8)) < new Rational(1, 1_000_000_000_000_000));
        var s = AdvancedNumericalMethods.NumericalIntegration.AdaptiveSimpson(x => Rational.Pow(x, 3), 0, 2, new Rational(1, 1000));
        Assert.Equal(new Rational(4), s);
    }

    [Fact]
    public void MonteCarloBox_WithSeed_IsReproducible()
    {
        Func<Rational[], Rational> f = p => p[0] + p[1];
        var a = AdvancedNumericalMethods.NumericalIntegration.MonteCarlo(f, [0, 0], [1, 1], 2000, seed: 7);
        var b = AdvancedNumericalMethods.NumericalIntegration.MonteCarlo(f, [0, 0], [1, 1], 2000, seed: 7);

        Assert.Equal(a, b);
        Assert.True(Math.Abs(a.ToDouble() - 1.0) < 0.1);   // integral of x + y over the unit square = 1
    }

    [Fact]
    public void Steps_NewtonSystem_OneSectionPerIteration()
    {
        var solution = Steps.Capture(() => NonlinearSystems.NewtonRaphsonSystem([X * X + Y * Y - 4, X - Y], [X, Y], [1, 1]));

        Assert.True(solution.Steps.Count(s => s.Description.StartsWith("Iteration")) >= 3);
    }
}
