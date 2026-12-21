using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.Expressions;

/// <summary>
/// The AxiomSharp source generator names <c>Var.New()</c> and <c>scope.Variable()</c> after the C# variable they are
/// assigned to (an interceptor passes the name at compile time). These tests run on the generated code of this project.
/// </summary>
public class VariableNameCaptureTests
{
    private VariableExpression? _field;
    private static VariableExpression Velocity { get; } = Var.New();

    [Fact]
    public void LocalDeclarationsGiveTheName()
    {
        var x = Var.New();
        VariableExpression y = Var.New(Domain.Naturals);
        Assert.Equal("x", x.Name);
        Assert.Equal("y", y.Name);
        Assert.Equal(Domain.Naturals, y.Symbol.Domain);
        Assert.Equal(@"x \cdot y + 1", (x * y + 1).ToLatex());
    }

    [Fact]
    public void FreshVariablesAreDistinctEvenWithTheSameName()
    {
        var a = Var.New();
        var b = Var.New("a");
        Assert.Equal(a.Name, b.Name);
        Assert.NotEqual(a, b);          // identity is the object, the name only displays it
    }

    [Fact]
    public void AssignmentsFieldsAndPropertiesGiveTheName()
    {
        VariableExpression t;
        t = Var.New();
        _field = Var.New();
        Assert.Equal("t", t.Name);
        Assert.Equal("_field", _field.Name);
        Assert.Equal("Velocity", Velocity.Name);
    }

    [Fact]
    public void ScopeVariablesGiveTheNameAndTheScopeDefault()
    {
        var scope = new SymbolScope(Domain.Reals);
        var u = scope.Variable();
        var n = scope.Variable(Domain.Naturals);
        Assert.Equal("u", u.Name);
        Assert.Equal(Domain.Reals, u.Symbol.Domain);
        Assert.Equal("n", n.Name);
        Assert.Equal(Domain.Naturals, n.Symbol.Domain);
        Assert.Equal([u, n], scope.Created);
    }

    [Fact]
    public void AlgorithmsKeepTheIdentityOfFreshVariables()
    {
        // Integrate works by name internally; SymbolIsolation maps the fresh x to a unique shared name and back,
        // so the antiderivative x³/3 contains this very x and a binding by symbol reaches it.
        var x = Var.New();
        var integral = (x * x).Integrate(x);
        Assert.Equal(new Rational(9), integral.Evaluate(x.Is(3)));
        Assert.Contains(x.Symbol, integral.GetSymbols());
        // EvaluateStepwise binds by symbol: sqrt(4² + 9) = 5.
        Assert.Equal(new Rational(5), Expression.Sqrt(x * x + 9).EvaluateStepwise(x.Is(4)).Value);
        // A second, different x in the same formula stays apart: d/dx (x · x₂) = x₂.
        var other = Var.New("x");
        var derivative = (x * other).Differentiate(x);
        Assert.Equal(new Rational(7), derivative.Evaluate(x.Is(2), other.Is(7)));
    }

    [Fact]
    public void OtherPositionsStayUnnamed()
    {
        // not the initializer of a declaration: nothing to take the name from (pinned limitation)
        var list = new List<VariableExpression> { Var.New() };
        Assert.StartsWith("#", list[0].Name);
        Assert.Equal("v_{0}", Var.New("v_0").ToLatex());
    }

    [Fact]
    public void IndexedFamiliesTakeTheNameOfTheDeclaration()
    {
        var scope = new SymbolScope();
        var coefficient = scope.Indexed();
        var weight = scope.Indexed(Domain.Reals);
        Assert.Equal("coefficient", coefficient.Name);
        Assert.Equal(Domain.Reals, weight[1].Symbol.Domain);
        Assert.Equal(@"\mathrm{coefficient}_{2}", coefficient[2].ToLatex());
    }
}
