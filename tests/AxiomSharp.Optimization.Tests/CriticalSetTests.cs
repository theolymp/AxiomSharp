using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Optimization;
using static AxiomSharp.Optimization.ConstrainedOptimization;
using Xunit;

namespace AxiomSharp.Optimization.Tests;

public class CriticalSetTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");
    private static readonly Expression Z = Expression.Variable("z");

    private static Constraint Zero(Expression e) => new(e, ConstraintType.Equality);

    private static void AssertHolds(CriticalComponent c, params Expression[] variables)
    {
        var point = variables.Select((v, i) => (((VariableExpression)v).Name, c.Point[i].Evaluate())).ToDictionary(p => p.Name, p => p.Item2);
        Assert.All(c.Equations, e => Assert.True(Rational.Abs(e.Evaluate(EvaluationContext.From(point))) < Rational.Pow(10, -20)));
    }

    [Fact]
    public void The_equator_and_the_poles_of_a_sphere()
    {
        // on x^2+y^2+z^2 = 1 the function x^2+y^2 = 1 - z^2 is largest on the equator and smallest at the two poles
        var set = ConstrainedOptimization.CriticalSet(X * X + Y * Y, [Zero(X * X + Y * Y + Z * Z - 1)], X, Y, Z)!;

        Assert.Equal([0, 1], set.Select(c => c.Value));
        Assert.Equal([0, 1], set.Select(c => c.Dimension));
        Assert.All(set, c => AssertHolds(c, X, Y, Z));
        // the list by KktPoints does not exist
        Assert.Null(ConstrainedOptimization.KktPoints(X * X + Y * Y, [Zero(X * X + Y * Y + Z * Z - 1)], X, Y, Z));
    }

    [Fact]
    public void A_circle_of_minima_without_constraints()
    {
        // (x^2+y^2-1)^2 is 0 on the unit circle and has the local maximum 1 at the origin
        var r = X * X + Y * Y - 1;
        var set = ConstrainedOptimization.CriticalSet(r * r, [], X, Y)!;

        Assert.Equal([0, 1], set.Select(c => c.Value));
        Assert.Equal([1, 0], set.Select(c => c.Dimension));
        Assert.All(set, c => AssertHolds(c, X, Y));
    }

    [Fact]
    public void No_critical_point_gives_an_empty_list() =>
        Assert.Empty(ConstrainedOptimization.CriticalSet(X, [], X, Y)!);

    [Fact]
    public void What_cannot_be_proved_is_refused()
    {
        // the gradient of the constraint vanishes at the cusp
        Assert.Null(ConstrainedOptimization.CriticalSet(X, [Zero(Y * Y - X * X * X)], X, Y));
        // the critical values +-sqrt2 are irrational
        Assert.Null(ConstrainedOptimization.CriticalSet(X + Y, [Zero(X * X + Y * Y - 1)], X, Y));
        Assert.Throws<ArgumentException>(() => ConstrainedOptimization.CriticalSet(X, [new Constraint(X, ConstraintType.Inequality)], X));
    }
}
