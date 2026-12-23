using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Core.Tests;

/// <summary>Trigonometric equations in the common solver: one family per branch, and single values if conditions bound the unknown.</summary>
public class PeriodicSolutionTests
{
    private static void Same(double[] expected, ProblemSolution s)
    {
        Assert.Equal(expected.Length, s.Points.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], s.Points[i].Values[0].EvaluateDouble(), 1e-12);
        }
    }

    [Fact]
    public void Families_have_an_integer_parameter()
    {
        new SymbolScope().Variable(out var x);
        var s = Solver.Solve(1 - 2 * Expression.Sin(x), x);
        Assert.Equal(2, s.Points.Length);
        Assert.All(s.Points, p => Assert.True(p.Parameters.Single().Domain.IsInteger));
        // pi/6 + 2 pi k and 5 pi/6 + 2 pi k
        Assert.Equal(Math.PI / 6 + 2 * Math.PI, s.Points[0].At(1)[x].EvaluateDouble(), 1e-12);
        Assert.Equal(5 * Math.PI / 6 - 2 * Math.PI, s.Points[1].At(-1)[x].EvaluateDouble(), 1e-12);
    }

    [Fact]
    public void Conditions_leave_finitely_many_values()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x); scope.Variable(out var y, Domain.Reals.Where(v => v > 0 & v < 4));
        // tan x = 1: pi/4 + k pi between -4 and 8
        Same([-3 * Math.PI / 4, Math.PI / 4, 5 * Math.PI / 4, 9 * Math.PI / 4], Solver.Solve([(Expression.Tan(x), 1)], [x], x >= -4, x < 8));
        Same([Math.PI / 6, 5 * Math.PI / 6], Solver.Solve(1 - 2 * Expression.Sin(y), y));
        Same([], Solver.Solve([(1, 2 * Expression.Sin(x))], [x], x > 1, x < 2));
        // the bound pi/2 itself is a solution of cos x = 0 and counts only with <=
        Same([Math.PI / 2], Solver.Solve([(Expression.Cos(x), 0)], [x], x >= 0, x <= Expression.Pi / 2));
        Same([], Solver.Solve([(Expression.Cos(x), 0)], [x], x >= 0, x < Expression.Pi / 2));
    }

    [Fact]
    public void Imaginary_and_irrational_solutions_are_still_discarded()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x); scope.Variable(out var q, Domain.Rationals);
        Assert.True(Solver.Solve(x * x + 1, x).HasNoSolution);
        Assert.Empty(Solver.Solve(q * q - 2, q).Points);
        Assert.Equal(2, Solver.Solve(4 * q * q - 9, q).Points.Length);
    }
}
