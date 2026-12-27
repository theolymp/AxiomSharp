using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;
using Xunit;
using static AxiomSharp.Optimization.ConstrainedOptimization;

namespace AxiomSharp.Optimization.Tests;

public class KktPointsTests
{
    private static readonly VariableExpression x = Expression.Variable("x");
    private static readonly VariableExpression y = Expression.Variable("y");

    private static Constraint Zero(Expression h) => new(h, ConstraintType.Equality);
    private static Constraint AtMost(Expression g) => new(g, ConstraintType.Inequality);

    private static double Number(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    [Fact]
    public void All_points_on_a_circle()
    {
        // extrema of x y on x^2 + y^2 = 2: (x, y) = (1,-1), (-1,1) give -1 and (1,1), (-1,-1) give 1; 1 + 2 lambda x / y = 0
        var points = ConstrainedOptimization.KktPoints(x * y, [Zero(x * x + y * y - 2)], x, y)!;
        Assert.Equal([-1, -1, 1, 1], points.Select(p => p.Value.Evaluate()));
        Assert.Equal([SecondOrderVerdict.Minimum, SecondOrderVerdict.Minimum, SecondOrderVerdict.Maximum, SecondOrderVerdict.Maximum],
            points.Select(p => p.Verdict));
    }

    [Fact]
    public void Quadratic_and_cubic_points_without_constraints()
    {
        // f' = x^2 - 2: minimum at sqrt 2, maximum at -sqrt 2
        var quadratic = ConstrainedOptimization.KktPoints(Expression.Pow(x, 3) / 3 - 2 * x, [], x)!;
        Assert.Equal([SecondOrderVerdict.Minimum, SecondOrderVerdict.Maximum], quadratic.Select(p => p.Verdict));
        Assert.Equal(Math.Sqrt(2), Number(quadratic[0].Point[0]), 12);

        // f' = x^3 - 3x + 1 has the roots 2 cos(2 pi k / 9), k = 4, 1, 2: -1.879, 1.532, 0.347
        var cubic = ConstrainedOptimization.KktPoints(Expression.Pow(x, 4) / 4 - 3 * x * x / 2 + x, [], x)!;
        Assert.Equal([2 * Math.Cos(8 * Math.PI / 9), 2 * Math.Cos(2 * Math.PI / 9), 2 * Math.Cos(4 * Math.PI / 9)],
            cubic.Select(p => Number(p.Point[0])), (a, b) => Math.Abs(a - b) < 1e-12);
        Assert.Equal([SecondOrderVerdict.Minimum, SecondOrderVerdict.Minimum, SecondOrderVerdict.Maximum], cubic.Select(p => p.Verdict));
    }

    [Fact]
    public void Inequalities_and_multipliers()
    {
        // min -x^2 - y^2/2 with x <= 1, -x <= 2, y^2 <= 1: x in {-2, 0, 1}, y in {-1, 0, 1}
        var points = ConstrainedOptimization.KktPoints(-x * x - y * y / 2, [AtMost(x - 1), AtMost(-x - 2), AtMost(y * y - 1)], x, y)!;
        Assert.Equal(9, points.Count);
        // corner (-2, 1): f = -9/2; mu from 2x = -mu1, i.e. 4 - mu1 = 0, and -y + 2 mu2 y = 0
        Assert.Equal(-9.Over(2), points[0].Value.Evaluate());
        Assert.Equal([0, 4, 1.Over(2)], points[0].Multipliers.Select(m => m.Evaluate()));
        Assert.Equal(SecondOrderVerdict.Minimum, points[0].Verdict);
        Assert.Equal(4, points.Count(p => p.Verdict == SecondOrderVerdict.Minimum));
        Assert.Equal(SecondOrderVerdict.Maximum, points[^1].Verdict);
        Assert.Equal(4, points.Count(p => p.Verdict == SecondOrderVerdict.Saddle));
    }

    [Fact]
    public void Degenerate_and_refused_problems()
    {
        // x^2 - y^2 has a saddle at 0, x^4 a minimum that second order cannot decide
        Assert.Equal(SecondOrderVerdict.Saddle, Assert.Single(ConstrainedOptimization.KktPoints(x * x - y * y, [], x, y)!).Verdict);
        Assert.Equal(SecondOrderVerdict.Undecided, Assert.Single(ConstrainedOptimization.KktPoints(Expression.Pow(x, 4), [], x)!).Verdict);
        // grad f = 1 never vanishes
        Assert.Empty(ConstrainedOptimization.KktPoints(x, [], x)!);
        // a line of stationary points and a non-polynomial problem
        Assert.Null(ConstrainedOptimization.KktPoints((x - y) * (x - y), [], x, y));
        Assert.Null(ConstrainedOptimization.KktPoints(Expression.Function("exp", x) - x, [], x));
    }
}
