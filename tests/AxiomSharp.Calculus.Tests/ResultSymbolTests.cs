using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Results give back the variables that went in, also for methods that take a variable by name.</summary>
public class ResultSymbolTests
{
    private static void OnlyContains(Expression result, params VariableExpression[] own) =>
        Assert.All(result.GetSymbols().Where(s => own.Any(o => o.Name == s.ToString())),
            s => Assert.Contains(own, o => o.Symbol == s));

    [Fact]
    public void FourierSeries_ByName_KeepsTheVariableOfThePieces()
    {
        var x = Var.New("x");
        var a = Var.New("a");

        var series = FourierSeries.Compute(a * x, "x", Expression.Pi);

        OnlyContains(series.PartialSum(1), x, a);
        Assert.Contains(x.Symbol, series.PartialSum(1).GetSymbols());
    }

    [Fact]
    public void LinearOde_KeepsVariableAndCoefficient()
    {
        var x = Var.New("x");
        var a = Var.New("a");

        var solution = OrdinaryDifferentialEquations.SolveLinearFirstOrder(a, x * a, "x").AnalyticalSolution!;

        OnlyContains(solution, x, a);
        Assert.Contains(x.Symbol, solution.GetSymbols());
    }

    [Fact]
    public void HomogeneousOde_KeepsTheRatioVariable()
    {
        var u = Var.New("u");

        // dy/dx = 2 y/x: x du/dx = 2u - u = u, so ln x - ln u = C and the derivative by u is -1/u
        var solution = OrdinaryDifferentialEquations.SolveHomogeneous(2 * u).AnalyticalSolution!;

        OnlyContains(solution, u);
        Assert.Equal(new Rational(-1, 2), solution.Differentiate(u).Substitute(u.Is(2)).Simplify().Evaluate(new Dictionary<string, Rational>()));
    }

    [Fact]
    public void Potential_KeepsTheCoordinates()
    {
        var x = Var.New("x");
        var y = Var.New("y");

        var potential = new VectorField([2 * x * y, x * x], [x, y]).FindPotential().Expression;

        OnlyContains(potential, x, y);
        // phi = x^2 y: 4 * 3 = 12 at (2, 3)
        Assert.Equal(12, potential.Substitute(x.Is(2)).Substitute(y.Is(3)).Simplify().Evaluate(new Dictionary<string, Rational>()));
    }

    [Fact]
    public void Quotient_OfSameNamedVariables_CancelsTheCommonFactor()
    {
        var x = Var.New("x");
        var other = Var.New("x");

        var quotient = (x * other / (x * x)).Simplify();

        // x y / x^2 = y / x with y = 3, x = 6: 1/2
        Assert.Equal(new Rational(1, 2), quotient.Substitute(x.Is(6)).Substitute(other.Is(3)).Simplify().Evaluate(new Dictionary<string, Rational>()));
        Assert.Equal(2, quotient.GetSymbols().Count);
        Assert.True(quotient is DivideExpression { Left: VariableExpression, Right: VariableExpression }, quotient.ToString());
    }
}
