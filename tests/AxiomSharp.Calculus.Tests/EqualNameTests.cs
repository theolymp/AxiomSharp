using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class EqualNameTests
{
    private static readonly VariableExpression x = Expression.Variable("x");
    private readonly VariableExpression _other = new SymbolScope().Variable("x");

    [Fact]
    public void A_letter_x_in_a_differential_equation()
    {
        // y' = a y with a letter a that is called x, too: C1 e^(a x)
        var solution = Solver.Differential((v, y, dy) => dy - _other * y);
        Assert.NotEqual(_other, solution.Variable);
        Assert.Equal("x_(2)", solution.Variable.Name);
        var f = solution.At(0, 1).Function;
        Assert.Equal(Math.Exp(6), f.Substitute(solution.Variable, 2).Substitute(_other, 3).Evaluate().ToDouble(), 1e-9);
        Assert.Equal("x", Solver.Differential((v, y, dy) => dy - y).Variable.Name);
        var twice = new SymbolScope().Variable("x");
        Assert.Throws<ArgumentException>(() => Solver.Differential((v, y, dy) => dy - _other * y - twice));
    }

    [Fact]
    public void A_letter_t_in_a_system()
    {
        var t = new SymbolScope().Variable("t");
        var solution = Solver.DifferentialSystem((v, u, w) => [t * u, w]).At(0, 1, 1);
        Assert.Equal(Math.Exp(6), solution.Functions[0].Substitute(solution.Variable, 2).Substitute(t, 3).Evaluate().ToDouble(), 1e-9);
    }

    [Fact]
    public void Systems_of_equations()
    {
        // x + a = 3, x - y = a for x and y, with a letter a that is called x: x = 3 - a, y = 3 - 2a
        var y = Expression.Variable("y");
        var found = new EquationSolver().SolveSystem([x + _other - 3, x - y - _other], [x, y]);
        Assert.Equal(1, found.Solutions[0].Evaluate((_other, 2)));
        Assert.Equal(-1, found.Solutions[1].Evaluate((_other, 2)));
    }

    [Fact]
    public void Fourier_series_of_an_own_symbol()
    {
        // the partial sum contains the symbol that was passed; another symbol of the same name is reported
        var sum = FourierSeries.Compute(_other, _other, Expression.Pi).PartialSum(2);
        Assert.Equal([_other.Symbol], sum.GetSymbols());
        Assert.Throws<ArgumentException>(() => FourierSeries.Compute(_other * x, _other, Expression.Pi));
    }
}
