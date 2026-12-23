using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Linear systems of differential equations with letters as coefficients.</summary>
public class OdeSystemParameterTests
{
    private static readonly VariableExpression A = Expression.Variable("a"), B = Expression.Variable("b"), K = Expression.Variable("k"), W = Expression.Variable("w");

    private static void Same(double[] expected, double[] actual)
    {
        Assert.Equal(expected.Length, actual.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], actual[i], 1e-9 * (1 + Math.Abs(expected[i])));
        }
    }

    [Fact]
    public void Rotation_with_a_frequency()
    {
        // x' = w y, y' = -w x: C1 cos(wt) + C2 sin(wt), C2 cos(wt) - C1 sin(wt)
        var s = Solver.DifferentialSystem((t, x, y) => [W * y, -W * x]);
        Assert.Equal(SolutionStatus.Complete, s.Status);
        Assert.Equal("w ≠ 0", Assert.Single(s.Requirements).Condition.ToString());
        Assert.Equal(["C1", "C2"], s.Functions.SelectMany(f => f.GetVariables()).Where(v => v[0] == 'C').Distinct().Order());
        Same([3 * Math.Cos(1) + 4 * Math.Sin(1), 4 * Math.Cos(1) - 3 * Math.Sin(1)], s.At(0, 3, 4).For(W.Is(2)).ValueAt(new Rational(1, 2)));
        // the formula itself, not solved again
        var f = s.At(0, 3, 4).Functions;
        Assert.Equal(3 * Math.Cos(1) + 4 * Math.Sin(1), f[0].Evaluate(("w", 2), ("t", new Rational(1, 2))).ToDouble(), 1e-12);
    }

    [Fact]
    public void Cases_by_sign()
    {
        var s = Solver.DifferentialSystem((t, x, y) => [y, -K * x]);
        Assert.Equal(["k > 0", "k < 0", "k = 0"], s.Cases.Select(c => Assert.Single(c.Requirements).Condition.ToString()));
        var started = s.At(0, 1, 0);
        Same([Math.Cos(2), -2 * Math.Sin(2)], started.For(K.Is(4)).ValueAt(1));
        Same([Math.Cosh(2), 2 * Math.Sinh(2)], started.For(K.Is(-4)).ValueAt(1));
        Same([1, 0], started.For(K.Is(0)).ValueAt(1));
        Assert.Contains("k is free", Assert.Throws<InvalidOperationException>(() => started.ValueAt(1)).Message);
        Assert.Throws<ArgumentException>(() => s.For(("x", 1)));
    }

    [Fact]
    public void Two_decays_in_a_row()
    {
        // x' = -a x, y' = a x - b y, start (1, 0): y = a (e^(-at) - e^(-bt)) / (b - a)
        var s = Solver.DifferentialSystem((t, x, y) => [-A * x, A * x - B * y]).At(0, 1, 0);
        Assert.Contains(s.Requirements, r => !r.Condition.Holds(A.Is(1), B.Is(1)));
        double Y(double a, double b, double t) => a * (Math.Exp(-a * t) - Math.Exp(-b * t)) / (b - a);
        Assert.Equal(Y(1, 3, 2), s.Functions[1].Evaluate(("a", 1), ("b", 3), ("t", 2)).ToDouble(), 1e-12);
        Same([Math.Exp(-2), Y(1, 3, 2)], s.For(A.Is(1), B.Is(3)).ValueAt(2));
        // equal rates: For solves again, y = t e^(-t)
        Same([Math.Exp(-2), 2 * Math.Exp(-2)], s.For(A.Is(1), B.Is(1)).ValueAt(2));
    }

    [Fact]
    public void Right_hand_side_and_start_at_another_time()
    {
        // x' = -a x + b, y' = x - t; against the system with numbers
        Expression[] F(Expression a, Expression b, Expression t, Expression x) => [-a * x + b, x - t];
        var s = Solver.DifferentialSystem((t, x, y) => F(A, B, t, x)).At(1, 2, 3);
        var n = Solver.DifferentialSystem((t, x, y) => F(2, 5, t, x)).At(1, 2, 3);
        double[] formula = [.. s.Functions.Select(f => f.Evaluate(("a", 2), ("b", 5), ("t", new Rational(5, 2))).ToDouble())];
        Same(n.ValueAt(new Rational(5, 2)), formula);
        // only the right-hand side has a letter
        var only = Solver.DifferentialSystem((t, x, y) => [y, -x + Expression.Cos(W * t)]).At(0, 0, 0);
        // x'' + x = cos(wt): (cos(wt) - cos t) / (1 - w^2)
        Assert.Equal((Math.Cos(3) - Math.Cos(1.5)) / -3, only.Functions[0].Evaluate(("w", 2), ("t", new Rational(3, 2))).ToDouble(), 1e-12);
    }

    [Fact]
    public void Three_functions()
    {
        // chain x -> y -> z with the rates a and b: the sum stays 1
        var s = Solver.DifferentialSystem((t, x, y, z) => [-A * x, A * x - B * y, B * y]).At(0, 1, 0, 0);
        Assert.Equal(SolutionStatus.Complete, s.Status);
        double[] at = [.. s.Functions.Select(f => f.Evaluate(("a", 1), ("b", 2), ("t", 1)).ToDouble())];
        Same([Math.Exp(-1), Math.Exp(-1) - Math.Exp(-2), 1 - 2 * Math.Exp(-1) + Math.Exp(-2)], at);
    }
}
