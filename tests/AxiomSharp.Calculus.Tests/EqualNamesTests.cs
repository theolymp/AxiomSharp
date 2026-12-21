using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// An unknown x and a parameter that is also called x: every algorithm has to treat them as two symbols. The expected values
/// are the ones for a parameter p, checked at p = 3.
/// </summary>
public class EqualNamesTests
{
    private readonly SymbolScope _scope = new();
    private readonly VariableExpression _x;
    private readonly VariableExpression _p = Expression.Variable("x");

    public EqualNamesTests() => _x = _scope.Variable("x", Domain.Reals);

    // the value at p = 3; the expression may only contain the parameter
    private double AtThree(Expression e)
    {
        Assert.Equal(_p.Symbol, Assert.Single(e.GetSymbols()));
        return e.Evaluate(_p.Is(3)).ToDouble();
    }

    [Fact]
    public void Equations()
    {
        Assert.Equal(4, AtThree(Assert.Single((_x - _p - 1).Solve(_x).Solutions)), 1e-12);                     // x = p + 1
        Assert.Equal(1 / 3.0, AtThree(Assert.Single((1 / _x - _p).Solve(_x).Solutions)), 1e-12);             // x = 1/p
        Assert.Equal(Math.Log(3), AtThree(Assert.Single((Expression.Exp(_x) - _p).Solve(_x).Solutions)), 1e-12);
        Assert.Equal([-3.0, 3.0], (_x * _x - _p * _p).Solve(_x).Solutions.Select(AtThree).Order());
    }

    [Fact]
    public void The_shared_symbol_can_be_the_unknown()
    {
        // p = x - 1, and the solution keeps the symbol x with its domain
        var s = Assert.Single((_x - _p - 1).Solve(_p).Solutions);
        Assert.Equal(_x.Symbol, Assert.Single(s.GetSymbols()));
    }

    [Fact]
    public void Problems_and_systems()
    {
        var s = Solver.Solve(_x - _p - 1, _x);
        Assert.Equal(4, AtThree(s.Single), 1e-12);
        Assert.Equal(_x, s.Unknowns[0]);

        // x + p = 5, x - p = 1 for both symbols: x = 3, p = 2
        var both = new Problem().Equation(_x + _p - 5).Equation(_x - _p - 1).Find(_x, _p).Solve();
        Assert.Equal("3", both.Point[_x].ToString());
        Assert.Equal("2", both.Point[_p].ToString());
    }

    [Fact]
    public void A_name_means_the_shared_symbol()
    {
        // x - p - 1 = 0 for "x" is solved for the shared symbol: p = x - 1
        var s = Assert.Single(new EquationSolver().Solve(_x - _p - 1, "x").Solutions);
        Assert.Equal(_x.Symbol, Assert.Single(s.GetSymbols()));
        using var other = new SymbolScope();
        var y = other.Variable("x", Domain.Reals);
        Assert.Throws<ArgumentException>(() => new EquationSolver().Solve(_x - y, "x"));
    }

    [Fact]
    public void Number_valued_algorithms_reject_the_parameter_instead_of_mixing_it_up()
    {
        Assert.Throws<NotSupportedException>(() => InequalitySolver.Solve(_x, InequalityKind.Greater, _p, _x));
        Assert.ThrowsAny<Exception>(() => PolynomialRoots.CoefficientsOf(_x * _x + _p, _x));
        Assert.ThrowsAny<Exception>(() => NumericalIntegration.SimpsonsRule(_x * _p, _x, 0, 1));
    }

    [Fact]
    public void Limits_keep_the_parameter()
    {
        Assert.Equal(6, AtThree((_x * _p).Limit(_x, 2).Symbolic!), 1e-12);                                     // 2 p
        Assert.Throws<NotSupportedException>(() => (_x * _p).LimitAtInfinity(_x));                             // the sign of p is open
    }

    [Fact]
    public void Transforms_and_series()
    {
        var s = Expression.Variable("s");
        var t = _x;
        var F = Transforms.Laplace.Transform(_p * t, t, s);                                                    // p / s^2
        Assert.Equal(3 / 4.0, F.Evaluate(_p.Is(3), s.Is(2)).ToDouble(), 1e-12);
        var taylor = DifferentialCalculus.TaylorSeries(Expression.Exp(t * _p), t, 0, 2);                        // 1 + p t + p^2 t^2 / 2
        Assert.Equal(25, taylor.Evaluate(_p.Is(3), t.Is(2)).ToDouble(), 1e-12);
    }

    [Fact]
    public void Antiderivatives_know_the_domain_of_the_symbols()
    {
        var a = _scope.Variable("a", Domain.PositiveReals);
        var integral = Expression.Sqrt(a * a).Integrate(_x);                                                   // a x, not |a| x
        Assert.Equal(6, integral.Evaluate(a.Is(3), _x.Is(2)).ToDouble(), 1e-12);
        Assert.DoesNotContain("abs", integral.ToString());
    }

    [Fact]
    public void Worked_solutions_contain_the_original_symbols()
    {
        var steps = Steps.Capture(() => (_x - _p - 1).Solve(_x)).Steps;
        Assert.NotEmpty(steps);
        Assert.All(steps.Where(q => q.Expression is not null), q => Assert.All(q.Expression!.GetSymbols(), y => Assert.True(y == _x.Symbol || y == _p.Symbol)));
    }
}
