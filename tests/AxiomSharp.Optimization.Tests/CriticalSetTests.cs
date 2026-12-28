using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Optimization;
using Xunit;
using static AxiomSharp.Optimization.ConstrainedOptimization;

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
    }

    private static void AssertPoint(CriticalComponent c, Expression objective, Expression[] constraints, params Expression[] variables)
    {
        var context = EvaluationContext.Empty.WithDigits(40);
        var point = variables.Select((v, i) => (((VariableExpression)v).Name, c.Point[i].Evaluate(context))).ToDictionary(p => p.Name, p => p.Item2);
        var at = EvaluationContext.From(point).WithDigits(40);
        var small = Rational.Pow(10, -20);
        Assert.True(Rational.Abs(objective.Evaluate(at) - c.Value.Evaluate(context)) < small);
        Assert.All(c.Equations, e => Assert.True(Rational.Abs(e.Evaluate(at)) < small));
        Assert.All(constraints, e => Assert.True(e.Evaluate(at) < small));
    }

    [Fact]
    public void Irrational_critical_values()
    {
        // x + y on the unit circle: -sqrt2 and sqrt2
        var set = ConstrainedOptimization.CriticalSet(X + Y, [Zero(X * X + Y * Y - 1)], X, Y)!;
        Assert.Equal(2, set.Count);
        Assert.Equal(-Math.Sqrt(2), set[0].Value.Evaluate().ToDouble(), 12);
        Assert.Equal(Math.Sqrt(2), set[1].Value.Evaluate().ToDouble(), 12);
        Assert.All(set, c => AssertPoint(c, X + Y, [], X, Y));

        // a circle of them: (x^2+y^2)^2 - 6(x^2+y^2) on the cylinder z = 0 is a circle of value -9 and the origin; with x^3 - 6x: values +-4 sqrt2
        var cubic = ConstrainedOptimization.CriticalSet(X * X * X - 6 * X, [], X, Y)!;
        Assert.Equal([1, 1], cubic.Select(c => c.Dimension));
        Assert.Equal(-4 * Math.Sqrt(2), cubic[0].Value.Evaluate().ToDouble(), 12);
        Assert.All(cubic, c => AssertPoint(c, X * X * X - 6 * X, [], X, Y));
    }

    [Fact]
    public void Critical_values_of_degree_three()
    {
        // x^4/4 - x^2 + x has three critical points at the roots of the irreducible cubic x^3 - 2x + 1/2
        var f = X * X * X * X / 4 - X * X + X / 2;
        var set = ConstrainedOptimization.CriticalSet(f, [], X)!;
        Assert.Equal(3, set.Count);
        Assert.All(set, c => AssertPoint(c, f, [], X));
    }

    [Fact]
    public void Inequalities_by_active_sets()
    {
        // on the disc x^2+y^2 <= 1: x^2+y^2 has its minimum at the origin; the circle is a set of maxima, which has mu < 0
        var disc = X * X + Y * Y - 1;
        var set = ConstrainedOptimization.CriticalSet(X * X + Y * Y, [new Constraint(disc, ConstraintType.Inequality)], X, Y)!;
        var only = Assert.Single(set);
        Assert.Equal(0, only.Value.Evaluate());

        // -(x^2+y^2) on the disc: the origin inside and the whole circle as minima with mu = 1
        var other = ConstrainedOptimization.CriticalSet(-(X * X) - Y * Y, [new Constraint(disc, ConstraintType.Inequality)], X, Y)!;
        Assert.Equal([-1, 0], other.Select(c => c.Value.Evaluate()));
        Assert.Equal([1, 0], other.Select(c => c.Dimension));
        Assert.All(other, c => AssertPoint(c, -(X * X) - Y * Y, [disc], X, Y));

        // x on [0, 1] x R: the minima are the line x = 0, the line x = 1 has mu < 0
        var strip = ConstrainedOptimization.CriticalSet(X, [new Constraint(-X, ConstraintType.Inequality), new Constraint(X - 1, ConstraintType.Inequality)], X, Y)!;
        var line = Assert.Single(strip);
        Assert.Equal(0, line.Value.Evaluate());
        Assert.Equal(1, line.Dimension);

        // the critical line x = 2 of (x - 2)^2 is infeasible, the boundary x = 1 has mu = 2
        var bound = ConstrainedOptimization.CriticalSet((X - 2) * (X - 2), [new Constraint(X - 1, ConstraintType.Inequality)], X, Y)!;
        Assert.Equal(1, Assert.Single(bound).Value.Evaluate());
    }

    [Fact]
    public void Irrational_values_with_an_inequality()
    {
        // on the disc x + y has only the minimum -sqrt2 with mu = 1/sqrt2; the maximum sqrt2 has mu < 0
        var disc = X * X + Y * Y - 1;
        var only = Assert.Single(ConstrainedOptimization.CriticalSet(X + Y, [new Constraint(disc, ConstraintType.Inequality)], X, Y)!);
        Assert.Equal(-Math.Sqrt(2), only.Value.Evaluate().ToDouble(), 12);
        AssertPoint(only, X + Y, [disc], X, Y);
    }

    [Fact]
    public void The_maximum_with_an_inequality_comes_from_the_negated_objective()
    {
        var disc = new Constraint(X * X + Y * Y - 1, ConstraintType.Inequality);
        var only = Assert.Single(ConstrainedOptimization.CriticalSet(-X - Y, [disc], X, Y)!);
        Assert.Equal(-Math.Sqrt(2), only.Value.Evaluate().ToDouble(), 12);
    }

    [Fact]
    public void A_declared_range_is_not_ignored()
    {
        // f = x has its minimum 0 on [0, oo) at the end of the range: an empty list would be a wrong proof
        var scope = new SymbolScope();
        Expression x = scope.Variable("x", Domain.NonNegativeReals), q = scope.Variable("q", Domain.Rationals), r = scope.Variable("r", Domain.Reals);
        Assert.Null(ConstrainedOptimization.CriticalSet(x, [], x));
        Assert.Null(ConstrainedOptimization.KktPoints(x, [], x));
        Assert.Null(ConstrainedOptimization.CriticalSet(q * q, [], q));

        Assert.Empty(ConstrainedOptimization.CriticalSet(r, [], r)!);
        Assert.Equal(0, Assert.Single(ConstrainedOptimization.CriticalSet(r, [new Constraint(-r, ConstraintType.Inequality)], r)!).Value.Evaluate());
    }

    [Fact]
    public void A_restriction_of_a_curve_is_listed()
    {
        // (x^2+y^2-1)^2 with x <= 0: the circle of minima is cut to its left half
        var r = X * X + Y * Y - 1;
        var set = ConstrainedOptimization.CriticalSet(r * r, [new Constraint(X, ConstraintType.Inequality)], X, Y);
        // on the boundary x = 0 the point y = 0 has mu = 0, and y = +-1 lies on the circle
        Assert.NotNull(set);
        var circle = set.First(c => c.Dimension == 1);
        Assert.Equal([X], circle.Inequalities);
        Assert.All(set, c => AssertPoint(c, r * r, [X], X, Y));
    }

    [Fact]
    public void An_undecided_multiplier_sign_is_refused()
    {
        // at y^2 on the boundary x = 0 of x y^2 the multiplier -y^2 is not constant
        Assert.Null(ConstrainedOptimization.CriticalSet(X * Y * Y, [new Constraint(X, ConstraintType.Inequality)], X, Y));
    }
}
