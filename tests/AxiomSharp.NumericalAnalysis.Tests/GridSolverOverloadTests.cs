using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;

namespace AxiomSharp.NumericalAnalysis.Tests;

// The double and the rational grid solvers are overloads of Solve; only digits selects the rational one.
// The explicit result types are the assertion about overload resolution: they do not compile otherwise.
public class GridSolverOverloadTests
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression Y = Expression.Variable("y");
    private static readonly VariableExpression T = Expression.Variable("t");

    [Fact]
    public void EllipticPositionalNumberIsTheCoefficient()
    {
        // u = x^2 + y^2 solves -div(2 grad u) = -8 and the five-point scheme is exact for it: u(1/2, 1/4) = 5/16
        PlaneGridSolution numeric = EllipticEquations.Solve(X, Y, (0, 1), (0, 1), X * X + Y * Y, 2, f: -8, cells: 4);
        RationalPlaneGridSolution exact = EllipticEquations.Solve(X, Y, (0, 1), (0, 1), X * X + Y * Y, 2, f: -8, cells: 4, digits: 20);
        Assert.Equal(0.3125, numeric.At(0.5, 0.25), 9);
        Assert.Equal(new Rational(5, 16), exact.At(new Rational(1, 2), new Rational(1, 4)));
    }

    [Fact]
    public void HeatAndWaveOnAnInterval()
    {
        // u = x^2 + 4t solves u_t = 2 u_xx, u = x^2 + 2t^2 solves u_tt = 2 u_xx; at (1/2, 1): 17/4 and 9/4
        GridSolution heat = ParabolicEquations.Solve(X, T, 0, 1, 1, X * X, EndCondition.Dirichlet(4 * T), EndCondition.Dirichlet(1 + 4 * T), 2);
        RationalGridSolution heatExact = ParabolicEquations.Solve(X, T, 0, 1, 1, X * X, EndCondition.Dirichlet(4 * T),
            EndCondition.Dirichlet(1 + 4 * T), 2, digits: 20);
        GridSolution wave = WaveEquations.Solve(X, T, 0, 1, 1, X * X, 0, EndCondition.Dirichlet(2 * T * T), EndCondition.Dirichlet(1 + 2 * T * T), 2);
        RationalGridSolution waveExact = WaveEquations.Solve(X, T, 0, 1, 1, X * X, 0, EndCondition.Dirichlet(2 * T * T),
            EndCondition.Dirichlet(1 + 2 * T * T), 2, digits: 20);
        Assert.Equal(4.25, heat.At(0.5, 1), 9);
        Assert.Equal(2.25, wave.At(0.5, 1), 9);
        Assert.Equal(4.25, heatExact.At(new Rational(1, 2), 1).ToDouble(), 9);
        Assert.Equal(2.25, waveExact.At(new Rational(1, 2), 1).ToDouble(), 9);
        // the defaults of the two overloads differ
        Assert.Equal((101, 101), (heat.X.Length, heat.T.Length));
        Assert.Equal((21, 21), (heatExact.X.Length, heatExact.T.Length));
    }

    [Fact]
    public void HeatAndWaveOnARectangle()
    {
        // u = x^2 + y^2 + 8t solves u_t = 2 lap u, u = x^2 + y^2 + 4t^2 solves u_tt = 2 lap u; at (1/2, 1/2, 1): 17/2 and 9/2
        var (s, w) = (X * X + Y * Y + 8 * T, X * X + Y * Y + 4 * T * T);
        PlaneEvolution heat = ParabolicEquations.Solve(X, Y, T, (0, 1), (0, 1), 1, X * X + Y * Y, s, 2, cells: 4, steps: 4);
        RationalPlaneEvolution heatExact = ParabolicEquations.Solve(X, Y, T, (0, 1), (0, 1), 1, X * X + Y * Y, s, 2, cells: 4, steps: 4, digits: 20);
        PlaneEvolution wave = WaveEquations.Solve(X, Y, T, (0, 1), (0, 1), 1, X * X + Y * Y, 0, w, 2, cells: 4, steps: 4);
        RationalPlaneEvolution waveExact = WaveEquations.Solve(X, Y, T, (0, 1), (0, 1), 1, X * X + Y * Y, 0, w, 2, cells: 4, steps: 4, digits: 20);
        var half = new Rational(1, 2);
        Assert.Equal(8.5, heat.Final.At(0.5, 0.5), 9);
        Assert.Equal(4.5, wave.Final.At(0.5, 0.5), 9);
        Assert.Equal(8.5, heatExact.At(half, half, 1).ToDouble(), 9);
        Assert.Equal(4.5, waveExact.At(half, half, 1).ToDouble(), 9);
    }
}
