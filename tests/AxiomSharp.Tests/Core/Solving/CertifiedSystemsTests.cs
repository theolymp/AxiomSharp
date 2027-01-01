using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

public class CertifiedSystemsTests
{
    private static readonly VariableExpression X = Expression.Variable("x"), Y = Expression.Variable("y");

    [Fact]
    public void Circle_and_line_meet_in_two_proved_points()
    {
        // x^2 + y^2 = 25 and y = x + 1: x^2 + (x + 1)^2 = 25 gives x^2 + x - 12 = 0, so (3, 4) and (-4, -3)
        var set = CertifiedSystems.Find([X * X + Y * Y - 25, Y - X - 1], [X, Y], -10, 10);
        Assert.True(set.IsComplete);
        Assert.Equal(2, set.Points.Count);
        Assert.All(set.Points, p => Assert.True(p.IsExact));
        Assert.Equal([new Rational(-4), new Rational(-3)], set.Points[0].Value.ToArray());
        Assert.Equal([new Rational(3), new Rational(4)], set.Points[1].Value.ToArray());
    }

    [Fact]
    public void Transcendental_system_is_proved_complete()
    {
        // sin x = y and x^2 + y^2 = 1: the curves meet twice, symmetric about the origin; x^2 + sin^2 x = 1 gives x = ±0.739085...
        var set = CertifiedSystems.Find([Expression.Function("sin", X) - Y, X * X + Y * Y - 1], [X, Y], -2, 2);
        Assert.True(set.IsComplete);
        Assert.Equal(2, set.Points.Count);
        var p = set.Points[1];
        Assert.False(p.IsExact);
        Assert.InRange(p.Value[0].ToDouble(), 0.7390851, 0.7390852);   // root of x^2 + sin^2 x - 1, checked independently by bisection
        Assert.True(p.Lower[0] <= p.Value[0] && p.Value[0] <= p.Upper[0]);
        Assert.True((p.Upper[0] - p.Lower[0]).ToDouble() < 1e-12);
    }

    [Fact]
    public void Systems_without_solutions_in_the_box_are_proved_empty()
    {
        // x^2 + y^2 = -1 has no real solution at all
        var set = CertifiedSystems.Find([X * X + Y * Y + 1, X - Y], [X, Y], -5, 5);
        Assert.True(set.IsComplete);
        Assert.Empty(set.Points);
    }

    [Fact]
    public void Double_solutions_stay_undecided()
    {
        // the line y = 0 touches x^2 - y = 0 at the origin: the Jacobian matrix is singular there
        var set = CertifiedSystems.Find([X * X - Y, Y], [X, Y], -1, 1);
        Assert.False(set.IsComplete);
        Assert.Empty(set.Points);
        Assert.All(set.Undecided, b => Assert.True(b.Lower[0] <= 0 && 0 <= b.Upper[0]));
    }

    [Fact]
    public void The_numerical_system_solver_reports_a_proved_complete_list()
    {
        // sin x = y and x^2 + y^2 = 1 meet exactly twice in [-25, 25]^2 (|y| <= 1 forces |x| <= 1)
        var steps = Steps.Capture(() => SystemDispatch.Numerically([Expression.Function("sin", X) - Y, X * X + Y * Y - 1], [X, Y]));
        Assert.Equal(2, steps.Value.Length);
        Assert.Contains(steps.Steps, s => s.Description.Contains("no others in [-25, 25]^2"));
    }
}
