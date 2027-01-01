using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class VariationalObjectTests
{
    [Fact]
    public void ObjectsGiveTheSameResultsAsNames()
    {
        var theta = Var.New();
        var phi = Var.New();
        var objects = Variational.Functional([theta, phi], (t, u, du) => du[0] * du[0] + du[1] * du[1] - u[0] * u[0]);
        var names = Variational.Functional(["theta", "phi"], (t, u, du) => du[0] * du[0] + du[1] * du[1] - u[0] * u[0]);

        Assert.Equal(names.Lagrangian.ToString(), objects.Lagrangian.ToString());
        Assert.Equal("dphi", objects.Derivative(phi, 1).Name);
        Assert.Equal(objects.Derivative(2, 0), objects.Derivative(theta, 2));
        // p = dL/d(dphi) = 2 dphi
        Assert.Equal((2 * objects.Derivative(phi, 1)).Simplify().ToString(), objects.Momentum(phi).Simplify().ToString());
    }

    [Fact]
    public void MultiplierAsObject()
    {
        var mu = Var.New();
        var problem = Variational.Functional((x, y, dy) => dy * dy).Subject((x, y, dy) => y, mu);
        Assert.Equal("mu", Assert.Single(problem.Multipliers).Name);
        Assert.Throws<ArgumentException>(() => problem.Subject((x, y, dy) => y * y, mu));
    }

    [Fact]
    public void MisuseThrows()
    {
        var u = Var.New();
        var v = Var.New();
        var problem = Variational.Functional([u], (t, f, df) => df[0] * df[0]);
        Assert.Throws<ArgumentException>(() => problem.Derivative(v, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => problem.Derivative(u, 3));
        Assert.Throws<ArgumentException>(() => Variational.Functional([u, u], (t, f, df) => df[0] * df[0]));
        var x = Var.New();
        Assert.Throws<ArgumentException>(() => Variational.Functional([x], (t, f, df) => df[0] * df[0]));
        Assert.Throws<ArgumentException>(() => Variational.Functional((t, y, dy) => dy * dy).Derivative(u, 1));
    }

    [Fact]
    public void TheFunctionObjectInTheIntegrandIsNeverTakenForAConstant()
    {
        var u = Var.New();
        var e = Assert.Throws<ArgumentException>(() => Variational.Functional([u], (t, f, df) => df[0] * df[0] + u * u));
        Assert.Contains("lambda argument", e.Message);
    }
}
