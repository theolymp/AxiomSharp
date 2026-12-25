using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumericalAnalysis;

namespace AxiomSharp.NumericalAnalysis.Tests;

public class ExactEvolutionSolverTests
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression Y = Expression.Variable("y");
    private static readonly VariableExpression T = Expression.Variable("t");
    private static readonly VariableExpression U = Expression.Variable("u");

    private static void Near(Rational expected, Rational actual, int digits = 15) =>
        Assert.True(Rational.Abs(expected - actual) < Rational.Pow(new Rational(1, 10), digits), $"{actual} is not {expected}");

    private static readonly Rational Half = new(1, 2);

    [Fact]
    public void TheWaveSchemeIsExactForXSquaredPlusTSquared()
    {
        // u = x^2 + t^2: u_tt = 2 = u_xx, and second differences of quadratics are exact; u(1/2, 1) = 5/4
        var solution = WaveEquations.Solve(X, T, 0, 1, 1, X * X, 0, EndCondition.Dirichlet(T * T), EndCondition.Dirichlet(1 + T * T),
            cells: 4, steps: 3, digits: 20);
        Assert.Equal(new Rational(5, 4), solution.Final[2]);
    }

    [Fact]
    public void ANonlinearWaveSourceIsSolvedByNewton()
    {
        // f = u^2 - (x^2+t^2)^2 vanishes on u = x^2 + t^2, so this solution also satisfies the nonlinear scheme
        var s = X * X + T * T;
        var solution = WaveEquations.Solve(X, T, 0, 1, 1, X * X, 0, EndCondition.Dirichlet(T * T), EndCondition.Neumann(2),
            f: U * U - s * s, cells: 4, steps: 4, unknown: U, digits: 20);
        Near(new Rational(5, 4), solution.Final[2]);
        Near(2, solution.Final[4]);
    }

    [Fact]
    public void ANonlinearHeatSourceAndStateDependentDiffusionAreExactForXPlusT()
    {
        // u = x + t: u_t = 1. With a = 1 the source 1 + u^2 - (x+t)^2 equals 1 on the solution; with a = u, (u u_x)_x = 1 already
        var semi = ParabolicEquations.Solve(X, T, 0, 1, 1, X, EndCondition.Dirichlet(T), EndCondition.Dirichlet(1 + T),
            f: 1 + U * U - (X + T) * (X + T), cells: 4, steps: 4, unknown: U, digits: 20);
        Near(new Rational(3, 2), semi.Final[2]);
        var quasi = ParabolicEquations.Solve(X, T, 0, 1, 1, 1 + X, EndCondition.Dirichlet(1 + T), EndCondition.Dirichlet(2 + T),
            a: U, cells: 4, steps: 4, unknown: U, digits: 20);
        Near(new Rational(5, 2), quasi.Final[2]);
    }

    [Fact]
    public void ThePlaneHeatSchemeIsExactForPolynomials()
    {
        // u = x^2 + y^2 + 4t solves u_t = lap u; at (1/2, 1/2, 1): 9/2
        var s = X * X + Y * Y + 4 * T;
        var linear = ParabolicEquations.Solve(X, Y, T, (0, 1), (0, 1), 1, X * X + Y * Y, s, cells: 4, steps: 3, digits: 20);
        Near(new Rational(9, 2), linear.At(Half, Half, 1));
        // u = 1 + x + y + 2t solves u_t = div(u grad u) = u_x^2 + u_y^2 = 2; at (1/2, 1/2, 1): 4
        var quasi = ParabolicEquations.Solve(X, Y, T, (0, 1), (0, 1), 1, 1 + X + Y, 1 + X + Y + 2 * T, a: U, cells: 4, steps: 3, unknown: U, digits: 20);
        Near(4, quasi.At(Half, Half, 1));
    }

    [Fact]
    public void ThePlaneWaveSchemeIsExactForXSquaredPlusYSquaredPlusTwoTSquared()
    {
        // u_tt = 4 = lap u; the source u - (x^2+y^2+2t^2) vanishes on the solution; at (1/2, 1/2, 1): 5/2
        var s = X * X + Y * Y + 2 * T * T;
        var linear = WaveEquations.Solve(X, Y, T, (0, 1), (0, 1), 1, X * X + Y * Y, 0, s, cells: 4, steps: 4, digits: 20);
        Near(new Rational(5, 2), linear.At(Half, Half, 1));
        var nonlinear = WaveEquations.Solve(X, Y, T, (0, 1), (0, 1), 1, X * X + Y * Y, 0, s, f: U - s, cells: 4, steps: 4, unknown: U, digits: 20);
        Near(new Rational(5, 2), nonlinear.At(Half, Half, 1));
    }

    [Fact]
    public void TheRationalSchemesAgreeWithTheDoubleSchemes()
    {
        var pi = Expression.Constant(new Rational(355, 113));
        var bump = Expression.Sin(pi * X);
        var exact = WaveEquations.Solve(X, T, 0, 1, 1, bump, 0, EndCondition.Dirichlet(0), EndCondition.Dirichlet(0),
            f: -Expression.Sin(U), cells: 8, steps: 8, unknown: U, digits: 20);
        var numeric = WaveEquations.Solve(X, T, 0, 1, 1, bump, 0, EndCondition.Dirichlet(0), EndCondition.Dirichlet(0),
            f: -Expression.Sin(U), cells: 8, steps: 8, unknown: U);
        Assert.Equal(numeric.Final[4], exact.Final[4].ToDouble(), 9);

        var bump2 = Expression.Sin(pi * X) * Expression.Sin(pi * Y);
        var exactPlane = ParabolicEquations.Solve(X, Y, T, (0, 1), (0, 1), Half / 5, bump2, 0, f: U * U, cells: 6, steps: 4, unknown: U, digits: 20);
        var numericPlane = ParabolicEquations.Solve(X, Y, T, (0, 1), (0, 1), Half / 5, bump2, 0, f: U * U, cells: 6, steps: 4, unknown: U);
        Assert.Equal(numericPlane.Final.At(0.5, 0.5), exactPlane.Final.At(Half, Half).ToDouble(), 9);
    }
}
