using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Simplification;
using Xunit;
using static AxiomSharp.Calculus.LinearODESolver;
using static AxiomSharp.Calculus.OrdinaryDifferentialEquations;

namespace AxiomSharp.Calculus.Tests;

/// <summary>ODE solvers with variables as objects: same result as by name, the caller's objects, two variables of one name.</summary>
public class TypedVariableOdeTests
{
    private static string Zero(Expression e) => e.SimplifyFully().ToString();

    [Fact]
    public void SeparableAndLinearUseTheCallersVariables()
    {
        var x = Var.New();
        var y = Var.New();

        // y' = x y: ln|y| - x^2/2 - C = 0
        var typed = SolveSeparable(x, y, x, y);
        Assert.Equal(SolveSeparable(x, y, "x", "y").AnalyticalSolution!.ToString(), typed.AnalyticalSolution!.ToString());
        Assert.Contains(x.Symbol, typed.AnalyticalSolution!.GetSymbols());
        Assert.Contains(y.Symbol, typed.AnalyticalSolution!.GetSymbols());

        // y' + y = x: y = x - 1 + C e^(-x)
        var linear = SolveLinearFirstOrder(1, x, x);
        var constant = Expression.Symbol("C");
        Assert.Equal("0", Zero(linear.AnalyticalSolution! - (x - 1 + constant * Expression.Exp(-x))));
        Assert.Equal(SolveLinearFirstOrder(1, x, "x").AnalyticalSolution!.ToString(), linear.AnalyticalSolution!.ToString());
        Assert.Contains(x.Symbol, SolveBernoulli(1, x, 2, x).AnalyticalSolution!.GetSymbols());
    }

    [Fact]
    public void ExactEquationInTwoVariablesOfOneName()
    {
        VariableExpression a = new SymbolScope().Variable("s"), b = new SymbolScope().Variable("s");

        // M = 2ab, N = a^2: potential a^2 b
        Assert.True(IsExact(2 * a * b, a * a, a, b));
        var solution = SolveExact(2 * a * b, a * a, a, b).AnalyticalSolution!;
        // a^2 b - C at a = 2, b = 3, C = 5
        Assert.Equal((Rational)7, solution.Evaluate(a.Is(2), b.Is(3), ("C", 5)));

        // the factors of a product are ordered by the variables themselves, although both print as s
        Assert.Equal("0", Zero(solution - (a * a * b - Expression.Symbol("C"))));
        Assert.Equal("0", (a * b - b * a).Simplify().ToString());
        // two different variables stay different
        Assert.NotEqual("0", Zero(a - b));

        var separable = SolveSeparable(a, b, a, b).AnalyticalSolution!;
        Assert.Contains(a.Symbol, separable.GetSymbols());
        Assert.Contains(b.Symbol, separable.GetSymbols());
    }

    [Fact]
    public void LinearConstantCoefficientSolutionsInOwnVariable()
    {
        var t = Var.New();
        var homogeneous = new LinearConstantCoefficientODE([1, 1]);          // y' + y = 0
        var forced = new LinearConstantCoefficientODE([1, 1], t);            // y' + y = t

        var general = BuildHomogeneousSolution(homogeneous, t);
        Assert.Contains(t.Symbol, general.GetSymbols());
        Assert.Equal(BuildHomogeneousSolution(homogeneous, "t").ToString(), general.ToString());

        var particular = FindParticularSolution(forced, t);
        Assert.Equal("0", Zero(particular - (t - 1)));
        Assert.Equal(FindParticularSolution(forced, "t").ToString(), particular.ToString());

        VariableExpression u = new SymbolScope().Variable("t");
        // the forcing term does not depend on the other variable of the same name: y = t
        Assert.Equal("0", Zero(FindParticularSolution(forced, u) - t));
    }

    [Fact]
    public void FirstOrderEquationInOwnVariables()
    {
        var t = Var.New();
        var v = Var.New();
        var ode = new FirstOrderODE(t + 2 * v, t, v);

        Assert.Equal((Rational)7, ode.Evaluate(1, 3));
        Assert.Equal("t", ode.IndependentVariable);
    }
}
