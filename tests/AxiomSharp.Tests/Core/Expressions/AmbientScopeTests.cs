using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.Expressions;

/// <summary>Ambient scopes (<c>SymbolScope.Begin</c>), declare vs reuse, and shadowing in nested scopes.</summary>
public class AmbientScopeTests
{
    [Fact]
    public void BeginMakesTheScopeCurrentUntilDisposed()
    {
        Assert.Same(SymbolScope.Global, SymbolScope.Current);
        using (var outer = SymbolScope.Begin(Domain.Reals))
        {
            Assert.Same(outer, SymbolScope.Current);
            using (var inner = SymbolScope.Begin())
            {
                Assert.Same(inner, SymbolScope.Current);
                Assert.Same(outer, inner.Parent);
                Assert.Equal(Domain.Reals, inner.DefaultDomain);   // inherited from the enclosing scope
            }
            Assert.Same(outer, SymbolScope.Current);
        }
        Assert.Same(SymbolScope.Global, SymbolScope.Current);
    }

    [Fact]
    public void ByNameMeansTheVariableOfTheScope()
    {
        var shared = Var.Get("x");                             // outside any scope: the process-wide x
        Assert.Equal(Expression.Variable("x"), shared);
        using var scope = SymbolScope.Begin(Domain.Reals);
        var x = Var.Get("x");
        Assert.Same(x, Var.Get("x"));              // the same name gives the same variable ...
        Assert.NotEqual(shared.Symbol, x.Symbol);              // ... of this scope, not the shared one
        Assert.Equal(Domain.Reals, x.Symbol.Domain);
        Assert.Contains(x, scope.Created);
        Assert.Equal(shared, Expression.Variable("x"));        // the low-level form stays unscoped
    }

    [Fact]
    public void TheGlobalScopeHoldsOnlyTheByNameVariables()
    {
        var global = SymbolScope.Global;
        Assert.True(global.IsGlobal);
        Assert.Same(global, SymbolScope.Global);
        var x = Var.Get("x");                       // outside a local scope: the global x
        Assert.Equal(x, global.GetOrAdd("x"));
        Assert.Equal(x, global.Find("x"));
        Assert.True(x.Symbol.IsShared);
        Assert.Null(global.Find("never_asked_for_" + Guid.NewGuid().ToString("N")));
        var fresh = Var.New();                                  // not recorded in the root
        Assert.DoesNotContain(fresh, global.Created);
        Assert.NotEqual(fresh.Symbol, global.GetOrAdd("fresh").Symbol);
        global.Dispose();                                       // does nothing
        Assert.Same(global, SymbolScope.Current);
        using var local = SymbolScope.Begin();
        Assert.Null(local.Parent);                              // local scopes do not see the global variables
        Assert.Null(local.Find("x"));
    }

    [Fact]
    public void VarNewRegistersWithTheAmbientScope()
    {
        using var scope = SymbolScope.Begin(Domain.Naturals);
        var n = Var.New();
        Assert.Equal("n", n.Name);
        Assert.Equal(Domain.Naturals, n.Symbol.Domain);
        Assert.Same(n, scope.Find("n"));
        Assert.Same(n, Var.Get("n"));              // a later lookup by name finds it
    }

    [Fact]
    public void DeclareThrowsOnARepeatedNameReuseDoesNot()
    {
        var scope = new SymbolScope();
        var x = scope.Variable("x");
        Assert.Throws<ArgumentException>(() => scope.Variable("x"));
        Assert.Same(x, scope.GetOrAdd("x"));
        Assert.True(scope.TryGet("x", out var found));
        Assert.Same(x, found);
        Assert.False(scope.TryGet("y", out _));
        var y = scope.GetOrAdd("y");                           // declares y
        Assert.Same(y, scope.Find("y"));
    }

    [Fact]
    public void GeneratedDeclarationsMayRepeatInALoop()
    {
        var scope = new SymbolScope();
        var made = new List<VariableExpression>();
        for (int i = 0; i < 2; i++)
        {
            var t = scope.Variable();                          // becomes scope.Fresh("t"): no error on the second pass
            made.Add(t);
        }
        Assert.NotEqual(made[0].Symbol, made[1].Symbol);
        Assert.Throws<InvalidOperationException>(() => scope.Find("t"));   // two t: a lookup by name is ambiguous
    }

    [Fact]
    public void InnerScopeShadowsTheOuterVariable()
    {
        using var outer = SymbolScope.Begin();
        var x = Var.Get("x");
        using var inner = SymbolScope.Begin();
        Assert.Same(x, Var.Get("x"));              // lookup goes outwards
        var shadow = inner.Variable("x");                      // declaring again in the inner scope is allowed
        Assert.NotEqual(x.Symbol, shadow.Symbol);
        Assert.Same(shadow, Var.Get("x"));         // the inner x now wins
        Assert.Equal("x + x_{(2)}", (x + shadow).ToLatex());     // both render apart
    }

    [Fact]
    public void NameBasedAlgorithmsWorkInsideAScope()
    {
        // The derivative and antiderivative are computed by name internally; they must refer to the scope's x.
        using var scope = SymbolScope.Begin();
        var x = Var.Get("x");
        Assert.Equal(new Rational(6), (x * x).Differentiate(x).Evaluate(x.Is(3)));
        Assert.Equal(new Rational(9), (x * x).Integrate(x).Evaluate(x.Is(3)));
        Assert.Equal(new Rational(9), (x * x).Integrate("x").Evaluate(x.Is(3)));
    }

    [Fact]
    public async Task TheScopeFlowsIntoAsyncCalls()
    {
        using var scope = SymbolScope.Begin();
        var x = Var.Get("x");
        var seen = await Task.Run(() => Var.Get("x"));
        Assert.Same(x, seen);
    }
}
