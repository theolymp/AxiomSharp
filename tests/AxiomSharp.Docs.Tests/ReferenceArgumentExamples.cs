using AxiomSharp.Calculus;
using AxiomSharp.Control;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Geometry.Shapes;
using AxiomSharp.Logic;
using AxiomSharp.Physics;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples where variables and statements are passed as objects instead of names.</summary>
public class ReferenceArgumentExamples
{
    [Fact]
    public void BooleanVariablesNamedByCSharp()
    {
        #region BooleanVariable
        var rain = BooleanExpression.Variable();      // named "rain"
        var wet = BooleanExpression.Variable();
        var formula = rain.Implies(wet) & rain;       // holds only if wet holds
        var holds = formula.Evaluate(rain.Is(true), wet.Is(true));
        #endregion

        Assert.Equal("rain", rain.ToString());
        Assert.True(holds);
        Assert.Equal(BooleanExpression.Variable("rain"), rain);
    }

    [Fact]
    public void ALawOfOnesOwn()
    {
        #region OwnLaw
        var v = new PhysicalVariable("v", "v", "speed", "m/s");
        var g = new PhysicalVariable("g", "g", "gravity", "m/s^2");
        var h = new PhysicalVariable("h", "h", "height", "m");
        var law = new PhysicalFormula("fall", "kinematics", v.Variable * v, 2 * g.Variable * h,
            [v, g, h], [(h, v.Variable * v / (2 * g.Variable))]);
        var height = law.Solve(h, (v, 14), (g, 49.Over(5)));   // 196 / (98/5) = 10
        var group = DimensionalAnalysis.BuckinghamPi(v, g, h).Groups[0];          // v^2 / (g h), or its reciprocal
        #endregion

        Assert.Equal(10, height);
        Assert.Equal(-2 * group.ExponentOf(h), group.ExponentOf(v));
        Assert.Equal(group.ExponentOf("g"), group.ExponentOf(g.Variable));
        Assert.Equal([14], law.SolveAll(v, (h, 10), (g, 49.Over(5))).Where(s => s.IsPositive));
        Assert.Contains("not a variable", Assert.Throws<ArgumentException>(() => law.Solve(h, (new PhysicalVariable("v", "v", "voltage", "V"), 1))).Message);
        Assert.Contains("given twice", Assert.Throws<ArgumentException>(() => law.Solve(h, (v, 1), (v, 2))).Message);
    }

    [Fact]
    public void ValuesByVariable()
    {
        #region ByVariable
        var x = Var.New();
        var y = Var.New();
        var f = new MultivariableFunction(x * x + y, "x", "y");
        var value = f.Evaluate(y.Is(1), x.Is(3));                       // 10, in any order
        var pde = new PartialDifferentialEquations.SecondOrderPDE(1, 0, -1, 0, 0, 0, 0, x, y);
        #endregion

        Assert.Equal(10, value);
        Assert.Equal(["x", "y"], pde.Variables);
        Assert.Contains("missing", Assert.Throws<ArgumentException>(() => f.Evaluate(x.Is(3))).Message);
        Assert.Contains("twice", Assert.Throws<ArgumentException>(() => new PartialDifferentialEquations.SecondOrderPDE(1, 0, 1, 0, 0, 0, 0, x, x)).Message);
    }
}
/// <summary>Further arguments by object.</summary>
public class ReferenceArgumentTests
{
    [Fact]
    public void PredicatesHoldForValuesByVariable()
    {
        var x = Var.New();
        var predicate = new Comparison(x, Relation.LessOrEqual, 3) & new Comparison(x, Relation.Greater, 0);

        // 0 < x <= 3 holds for 2 and not for 4
        Assert.True(predicate.Holds(x.Is(2)));
        Assert.False(predicate.Holds(x.Is(4)));
    }

    [Fact]
    public void TheMinimisedParameterIsTheVariable()
    {
        var s = Var.New();
        var k = Var.New();
        var minimum = new ParametricTransferFunction(k * s + 1, s * s + k * s + 1, s).MinimizeH2Norm()!;

        Assert.Equal(k, minimum.Variable);
    }
}
