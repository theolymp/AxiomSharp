using System.Reflection;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ApproximationMarkTests
{
    // x^2 + y^2 has its critical point at (0, 0) with value 0, found by elimination: exact.
    [Fact]
    public void A_critical_point_found_by_elimination_is_exact()
    {
        var x = Var.New();
        var y = Var.New();
        var point = Assert.Single(new MultivariableFunction(x * x + y * y, x, y).FindCriticalPoints());
        Assert.True(point.IsExact);
    }

    // x^4/4 - x^2 has critical points 0 and ±sqrt(2): the irrational ones are roundings.
    [Fact]
    public void An_irrational_critical_point_is_not_exact()
    {
        var x = Var.New();
        var points = new MultivariableFunction(x * x * x * x / 4 - x * x, x).FindCriticalPoints();
        Assert.Equal(3, points.Count);
        Assert.All(points, p => Assert.Equal(p.Position[0].IsZero, p.IsExact));
    }

    // an integral of an approximate number is approximate, of an exact one exact
    [Fact]
    public void An_iterated_integral_of_an_approximate_integrand_is_not_exact()
    {
        var x = Var.New();
        // sin(1) is transcendental: the value at the point 1 comes as a marked number
        var marked = Assert.IsType<ConstantExpression>(ExtremaFinder.ClassifyExtrema(Fn.Sin(x), x, [Expression.Constant(1)])[0].Value);
        Assert.True(marked.IsApproximate);
        var limits = new IntegrationLimits(x, 0, 1);
        Assert.True(IteratedIntegrals.Integrate(x, limits).IsExact);
        var approximate = IteratedIntegrals.Integrate(marked * x, limits);
        Assert.NotNull(approximate.Exact);
        Assert.False(approximate.IsExact);
    }

    // s x + x - s x = x whatever s is; (s x) y keeps the marked factor s
    [Fact]
    public void The_normal_form_keeps_the_mark()
    {
        var x = Var.New();
        var y = Var.New();
        var s = (ConstantExpression)ExtremaFinder.ClassifyExtrema(Fn.Sin(x), x, [Expression.Constant(1)])[0].Value;

        // the normal form is internal to the module
        var method = typeof(ExtremaFinder).Assembly.GetTypes().Single(t => t.Name == "PolynomialSystems")
            .GetMethod("Normal", BindingFlags.Static | BindingFlags.NonPublic)!;
        Expression Normal(Expression e) => (Expression)method.Invoke(null, [e])!;

        var normal = Normal(s * x * y);

        Assert.True(Marked(normal), normal.ToString());
        Assert.False(Marked(Normal(x * y)));

        static bool Marked(Expression e) => e is ConstantExpression c ? c.IsApproximate : e.GetChildren().Any(Marked);
    }
}
