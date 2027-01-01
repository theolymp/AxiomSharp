using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Simplification;
using Xunit;

namespace AxiomSharp.Topology.Tests;

/// <summary>Coordinates as objects: same result as by name, the caller's variables, two variables of one name.</summary>
public class TypedVariableTests
{
    private static Expression[,] Polar(Expression r) => new Expression[,] { { 1, 0 }, { 0, r * r } };

    [Fact]
    public void ChristoffelSymbolsUseTheCallersCoordinates()
    {
        var r = Var.New();
        var theta = Var.New();
        var metric = new RiemannianMetric([r, theta], Polar(r));
        var named = new RiemannianMetric(["r", "theta"], Polar(r));

        // Gamma^r_{theta theta} = -r, Gamma^theta_{r theta} = 1/r
        Assert.Equal("0", (metric.Christoffel()[0, 1, 1] + r).Simplify().ToString());
        Assert.Equal(new Rational(1, 2), metric.Christoffel()[1, 0, 1].Evaluate(r.Is(2)));
        Assert.Equal(metric.Christoffel()[1, 0, 1].ToString(), named.Christoffel()[1, 0, 1].ToString());
        Assert.Contains(r.Symbol, metric.Christoffel()[0, 1, 1].GetSymbols());
        Assert.Contains(r.Symbol, named.Christoffel()[0, 1, 1].GetSymbols());
    }

    [Fact]
    public void ChartAndAccelerationInOwnVariables()
    {
        var x = Var.New();
        var y = Var.New();
        var u = Var.New();
        var v = Var.New();
        var plane = new RiemannianMetric([x, y], new Expression[,] { { 1, 0 }, { 0, 1 } });

        // x = u + v, y = u - v: pull-back of dx^2 + dy^2 is 2 du^2 + 2 dv^2
        var turned = plane.ChangeCoordinates([u, v], [u + v, u - v]);
        Assert.Equal((Rational)2, turned[0, 0].Evaluate());
        Assert.Equal((Rational)0, turned[0, 1].Evaluate());
        Assert.Same(u, turned.Variables[0]);

        var r = Var.New();
        var theta = Var.New();
        var dr = Var.New();
        var dtheta = Var.New();
        var acceleration = new RiemannianMetric([r, theta], Polar(r)).GeodesicAcceleration([dr, dtheta]);

        // r'' = r theta'^2
        Assert.Equal("0", (acceleration[0] - r * dtheta * dtheta).Simplify().ToString());
    }

    [Fact]
    public void TwoCoordinatesOfOneName()
    {
        VariableExpression a = new SymbolScope().Variable("q"), b = new SymbolScope().Variable("q");
        var metric = new RiemannianMetric([a, b], Polar(a));

        // Gamma^a_{bb} = -a
        Assert.Equal("0", (metric.Christoffel()[0, 1, 1] + a).Simplify().ToString());
        // along theta = const the radius grows linearly: (1, 0) -> (2, 0)
        var path = metric.IntegrateGeodesic([1, 0], [1, 0], 1, 10);
        Assert.Equal((Rational)2, path.End[0]);
        Assert.Equal((Rational)0, path.End[1]);
    }
}
