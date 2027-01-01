using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Topology.Tests;

public class TidyCurvatureTests
{
    private static readonly Expression One = Expression.Constant(Rational.One);
    private static readonly Expression Zero = Expression.Constant(Rational.Zero);

    private static Expression C(long n) => Expression.Constant(new Rational(n));

    [Fact]
    public void PolarPlaneIsFlatAndTidy()
    {
        var (r, t) = (Var.New(), Var.New());
        var metric = new RiemannianMetric([r, t], new[,] { { One, Zero }, { Zero, r * r } });
        var gamma = metric.Christoffel();
        Assert.Equal(Zero, gamma[0, 0, 0]);
        Assert.Equal("-#1".Replace("#1", r.ToString()!), gamma[0, 1, 1].ToString());
        Assert.All(metric.Riemann().Cast<Expression>(), e => Assert.Equal(Zero, e));
        Assert.All(metric.Ricci().Cast<Expression>(), e => Assert.Equal(Zero, e));
        Assert.Equal(Zero, metric.ScalarCurvature());
    }

    [Fact]
    public void UnitSphereAndHalfPlaneHaveConstantCurvature()
    {
        Assert.Equal(C(2), RiemannianMetric.UnitSphere().ScalarCurvature());
        Assert.Equal(C(-2), RiemannianMetric.HyperbolicPlane().ScalarCurvature());
    }

    [Fact]
    public void SchwarzschildSpatialSliceHasZeroScalarCurvature()
    {
        var (r, th, ph) = (Var.New(), Var.New(), Var.New());
        var s = Expression.Sin(th);
        var f = One - (C(2) / r);
        var metric = new RiemannianMetric([r, th, ph], new[,] { { One / f, Zero, Zero }, { Zero, r * r, Zero }, { Zero, Zero, r * r * s * s } });
        Assert.Equal(Zero, metric.ScalarCurvature());
    }
}
