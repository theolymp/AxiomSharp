using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Optimization.ConstrainedOptimization;

namespace AxiomSharp.Optimization.Tests;

/// <summary>KKT points that Newton's method from the given start does not reach.</summary>
public class KktPointTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression y = Expression.Variable("y");

    private static Constraint Eq(Expression e) => new(e, ConstraintType.Equality);
    private static Constraint Le(Expression e) => new(e, ConstraintType.Inequality);
    private static Rational[] Multipliers(ConstrainedOptimizationResult r) =>
        [.. Enumerable.Range(0, r.LagrangeMultipliers!.Dimension).Select(i => r.LagrangeMultipliers![i].Evaluate())];

    [Theory]
    [InlineData(1, 1)]   // Newton runs to the maximiser (1, 1), whose multiplier is -1/2
    [InlineData(0, 0)]   // the KKT matrix is singular at the centre
    public void Disc_MinimumIsFoundFromAnyStart(int x0, int y0)
    {
        // min x + y s.t. x^2 + y^2 <= 2: 1 + 2 mu x = 0 = 1 + 2 mu y on the circle gives (-1, -1), mu = 1/2
        var r = LagrangeMultipliers(x + y, [Le(x * x + y * y - 2)], [x, y], [x0, y0]);

        Assert.True(r.Converged);
        Assert.Equal(new Rational[] { -1, -1 }, r.Point);
        Assert.Equal(new Rational[] { new(1, 2) }, Multipliers(r));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Circle_EqualityOnly_ReturnsTheStationaryPointWithTheSmallestValue(int x0, int y0)
    {
        // stationary points of x + y on x^2 + y^2 = 2: (-1, -1) with f = -2 and (1, 1) with f = 2
        var r = LagrangeMultipliers(x + y, [Eq(x * x + y * y - 2)], [x, y], [x0, y0]);

        Assert.True(r.Converged);
        Assert.Equal(new Rational[] { -1, -1 }, r.Point);
    }

    [Fact]
    public void NonConvexObjective_GlobalPointAwayFromTheStart()
    {
        // f = x^4 - 4x^3 + 4x^2 - x/10 has two local minima (near 0 and near 2) and f(2) is lower by 1/5
        var f = x.Power(4) - 4 * x.Power(3) + 4 * x * x - x / 10;
        var r = LagrangeMultipliers(f, [Le(x - 10)], [x], [0]);

        Assert.True(r.Converged);
        Assert.True(r.Point[0] > 2);
        Assert.Equal(Rational.Zero, Multipliers(r)[0]);
    }

    [Fact]
    public void IrrationalPoint_IsExact()
    {
        // min x + y s.t. x^2 + y^2 <= 1: x = y = -sqrt(2)/2, mu = sqrt(2)/2
        var r = LagrangeMultipliers(x + y, [Le(x * x + y * y - 1)], [x, y], [0, 0]);

        Assert.True(r.Converged);
        Assert.IsNotType<ConstantExpression>(r.Solution[0]);   // kept as a radical
        Assert.Equal(-Math.Sqrt(2) / 2, r.Point[0].ToDouble(), 14);
        Assert.Equal(-Math.Sqrt(2) / 2, r.Point[1].ToDouble(), 14);
        Assert.Equal(Math.Sqrt(2) / 2, r.LagrangeMultipliers![0].Evaluate().ToDouble(), 14);
    }

    [Fact]
    public void Box_InFourVariables_FindsTheCorner()
    {
        // min -(a^2 + b^2 + c^2 + d^2) on -1 <= v <= 2: every corner is a KKT point, the smallest value -16 is at (2, 2, 2, 2), mu = 4
        Expression[] v = [Expression.Variable("a"), Expression.Variable("b"), Expression.Variable("c"), Expression.Variable("d")];
        var f = -(v[0] * v[0] + v[1] * v[1] + v[2] * v[2] + v[3] * v[3]);
        var r = LagrangeMultipliers(f, [.. v.Select(t => Le(t - 2)), .. v.Select(t => Le(-t - 1))], v, [0, 0, 0, 0]);

        Assert.True(r.Converged);
        Assert.Equal(new Rational[] { 2, 2, 2, 2 }, r.Point);
        Assert.Equal(new Rational[] { 4, 4, 4, 4, 0, 0, 0, 0 }, Multipliers(r));
    }

    [Fact(Timeout = 30_000)]
    public async Task RepeatedEquality_IsRemovedAndGetsTheMultiplierZero()
    {
        // 2x + 2y = 2 is x + y = 1 again; on that line x^2 + y^2 is smallest at (1/2, 1/2) with 2x + l = 0, so l = -1
        var r = await Task.Run(() => LagrangeMultipliers(x * x + y * y, [Eq(x + y - 1), Eq(2 * x + 2 * y - 2), Le(x - 10)], [x, y], [0, 0]));

        Assert.True(r.Converged);
        Assert.Equal([new Rational(1, 2), new Rational(1, 2)], r.Point);
        Assert.Equal([new Rational(-1), Rational.Zero, Rational.Zero], Enumerable.Range(0, 3).Select(i => r.LagrangeMultipliers![i].Evaluate()));
    }

    [Fact(Timeout = 30_000)]
    public async Task InconsistentEqualities_AreReportedAsInfeasible()
    {
        var r = await Task.Run(() => LagrangeMultipliers(x * x + y * y, [Eq(x + y - 1), Eq(2 * x + 2 * y - 3)], [x, y], [0, 0]));

        Assert.False(r.Converged);
        Assert.Contains("infeasible", r.Description, StringComparison.Ordinal);
    }
}
