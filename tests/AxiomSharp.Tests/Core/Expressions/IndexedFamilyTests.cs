using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.Expressions;

/// <summary>Indexed families with symbolic indices: <c>a[i]</c> is an <see cref="IndexedExpression"/> that collapses to the member.</summary>
public class IndexedFamilyTests
{
    [Fact]
    public void ConstantIndicesGiveTheMemberVariable()
    {
        var a = new SymbolScope().Indexed("a");
        Assert.Same(a[3], a[2 + 1]);
        Assert.IsType<VariableExpression>(a[(Expression)3]);
        Assert.Same(a[3], a[(Expression)3]);                    // an integer constant Expression is the same member
        Assert.Same(a[1, 2], a[(Expression)1, (Expression)2]);
    }

    [Fact]
    public void SymbolicIndicesCollapseOnSubstitution()
    {
        var a = new SymbolScope().Indexed("a");
        var i = Var.New();
        var ai = a[i];
        Assert.IsType<IndexedExpression>(ai);
        Assert.Equal("a_{i}", ai.ToLatex());
        Assert.Equal("a_{i + 1}", a[i + 1].ToLatex());
        Assert.Equal(ai, a[i]);                                 // structural equality
        Assert.NotEqual(ai, a[i + 1]);
        Assert.Same(a[3], ai.Substitute(i, 3));                 // a_i with i = 3 is the member a_3 itself
        Assert.Same(a[4], a[i + 1].Substitute(i, 3).Simplify());
        Assert.Contains(i.Symbol, (a[i] * 2).GetSymbols());
    }

    [Fact]
    public void EvaluationSelectsTheMember()
    {
        var a = new SymbolScope().Indexed("a");
        var i = Var.New();
        var f = a[i] * 2;
        // i = 2 selects a_2; a_2 = 5 gives 10
        Assert.Equal(new Rational(10), f.Evaluate(i.Is(2), ((VariableExpression)a[2]).Is(5)));
        Assert.Throws<ArgumentException>(() => a[i].Evaluate(i.Is(new Rational(1, 2)), ((VariableExpression)a[1]).Is(1)));
    }

    [Fact]
    public void MembersTakeTheDomainOfTheFamily()
    {
        var scope = new SymbolScope();
        var a = scope.Indexed("a", domain: Domain.Reals);
        Assert.Equal(Domain.Reals, a[1].Symbol.Domain);
    }

    [Fact]
    public void DerivativeByAnotherVariableTreatsTheMemberAsConstant()
    {
        var a = new SymbolScope().Indexed("a");
        var i = Var.New();
        var x = Var.New();
        Assert.Equal(a[i], (a[i] * x).Differentiate(x).Simplify());   // d/dx (a_i x) = a_i
    }

    [Fact]
    public void DerivativeByAMemberIsTheKroneckerDelta()
    {
        // d a_i / d a_3 = δ_{i,3}: 1 for i = 3, else 0.
        var a = new SymbolScope().Indexed("a");
        var i = Var.New();
        var d = a[i].Differentiate(a[3]);
        Assert.StartsWith(@"\delta", d.ToLatex());                 // δ[i − 3], the discrete delta
        Assert.Equal(new Rational(1), d.Evaluate(i.Is(3)));
        Assert.Equal(new Rational(0), d.Evaluate(i.Is(2)));
        // d (a_i²) / d a_3 = 2 a_i δ_{i,3}; with i = 3 and a_3 = 5 that is 10
        var a3 = (VariableExpression)a[3];
        var square = Fn.Pow(a[i], 2).Differentiate(a3);
        Assert.Equal(new Rational(10), square.Evaluate(i.Is(3), a3.Is(5)));
        Assert.Equal(new Rational(0), square.Substitute(i, 2).Simplify().Evaluate(((VariableExpression)a[2]).Is(5)));
        // members with constant indices: d a_2 / d a_3 = 0, d a_3 / d a_3 = 1
        Assert.True((a[2] + a[i] * a[3]).Differentiate(a3).Substitute(i, 4).Simplify().Equals(a[4]));
    }

    [Fact]
    public void VisitorsSeeTheIndexedMember()
    {
        var a = new SymbolScope().Indexed("a");
        var i = Var.New();
        var rewritten = a[i + 1].Accept(new ConstantFolder(i));
        Assert.Same(a[3], rewritten);                          // the rewriter maps i to 2: a_{2+1} is the member a_3
    }

    private sealed class ConstantFolder(VariableExpression i) : ExpressionRewriter
    {
        public override Expression VisitVariable(VariableExpression expression)
            => expression.Symbol == i.Symbol ? Expression.Constant(2) : expression;

        public override Expression VisitAdd(AddExpression expression)
            => (expression.Left.Accept(this) + expression.Right.Accept(this)).Simplify();
    }
}
