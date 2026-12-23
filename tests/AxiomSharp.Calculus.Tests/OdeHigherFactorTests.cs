using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Letters as coefficients where the characteristic polynomial has an irreducible factor of degree 3 or 4.</summary>
public class OdeHigherFactorTests
{
    private static readonly VariableExpression B = Expression.Variable("b"), K = Expression.Variable("k");

    private static double Value(DifferentialSolution s, double x, params (string, Rational)[] values)
        => s.Function.Evaluate(values.Append(("x", new Rational((long)(x * 1000), 1000))).ToDictionary(v => v.Item1, v => v.Item2)).ToDouble();

    [Fact]
    public void Beam_on_an_elastic_foundation()
    {
        var s = Solver.Differential(4, (x, y) => y[4] + K * y[0]);
        Assert.Equal(["k > 0", "k < 0"], s.Cases.Select(c => Assert.Single(c.Requirements).Condition.ToString()));
        var started = s.At(0, 1, 0, 0, 0);
        // y'''' = -4y: cos x cosh x; y'''' = y: (cos x + cosh x) / 2
        Assert.Equal(Math.Cos(1.5) * Math.Cosh(1.5), Value(started.Cases[0], 1.5, ("k", 4)), 1e-12);
        Assert.Equal((Math.Cos(1.5) + Math.Cosh(1.5)) / 2, Value(started.Cases[1], 1.5, ("k", -1)), 1e-12);
        Assert.Throws<InvalidOperationException>(() => started.For(K.Is(0)));       // k = 0 has another form, it belongs to no case
    }

    [Fact]
    public void Third_order()
    {
        // y''' = y with y = 1, y' = y'' = 0: e^x / 3 + 2/3 e^(-x/2) cos(sqrt(3) x / 2)
        var s = Solver.Differential(3, (x, y) => y[3] + K * y[0]).At(0, 1, 0, 0);
        Assert.Equal(Math.Exp(1.5) / 3 + 2 * Math.Exp(-0.75) * Math.Cos(Math.Sqrt(3) * 0.75) / 3, Value(s, 1.5, ("k", -1)), 1e-12);
    }

    // y'''' + b y'' + k y = 0 against the same equation with numbers, one pair for every type of the roots
    [Theory]
    [InlineData(1, -2)]      // two real, two imaginary
    [InlineData(5, 4)]       // only imaginary
    [InlineData(-5, 4)]      // only real
    [InlineData(1, 1)]       // complex
    public void Four_types_of_roots(int b, int k)
    {
        var s = Solver.Differential(4, (x, y) => y[4] + B * y[2] + K * y[0]).At(0, 1, 2, 0, -1);
        Assert.Equal(4, s.Cases.Length);
        var valid = Assert.Single(s.Cases, c => c.Requirements.All(r => r.Condition.Holds(B.Is(b), K.Is(k))));
        double expected = Solver.Differential(4, (x, y) => y[4] + b * y[2] + k * y[0]).At(0, 1, 2, 0, -1).ValueAt(new Rational(3, 2));
        Assert.Equal(expected, Value(valid, 1.5, ("b", b), ("k", k)), 1e-9);
    }

    [Fact]
    public void Two_coupled_oscillators()
    {
        using var scope = new SymbolScope();
        scope.Variable(out var k, Domain.PositiveReals);
        scope.Variable(out var m, Domain.PositiveReals);
        // two unit masses, springs k to the walls and m between them: x'' = -k x - m (x - y), y'' = -2k y + m (x - y)
        Expression[] F(Expression p, Expression q, IReadOnlyList<Expression> u) => [u[1], -(p + q) * u[0] + q * u[2], u[3], q * u[0] - (2 * p + q) * u[2]];
        var s = Solver.DifferentialSystem(4, (t, u) => F(k, m, u)).At(0, 1, 0, 0, 0);
        Assert.Equal(SolutionStatus.Complete, s.Status);
        var expected = Solver.DifferentialSystem(4, (t, u) => F(3, 2, u)).At(0, 1, 0, 0, 0).ValueAt(2);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(expected[i], s.Functions[i].Evaluate(("k", 3), ("m", 2), ("t", 2)).ToDouble(), 1e-8);
        }
    }
}
