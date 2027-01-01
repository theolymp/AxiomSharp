using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Logic.Tests;

public class LogicSymbolTests
{
    [Fact]
    public void WrongNumberOfArgumentsThrowsAtConstruction()
    {
        var x = Var.New();
        var P = Predicate.New();
        var f = FunctionSymbol.New(2);

        Assert.Equal("P takes 1 argument(s), but 2 were given. (Parameter 'arguments')", Assert.Throws<ArgumentException>(() => P[x, x]).Message);
        Assert.Throws<ArgumentException>(() => f[x]);
        Assert.Throws<ArgumentOutOfRangeException>(() => Predicate.New(0));
        Assert.Throws<ArgumentException>(() => new Interpretation<int>([1]).With(P, (a, b) => a < b));
        Assert.Throws<ArgumentException>(() => new Interpretation<int>([1]).With(P, new[] { new[] { 1, 2 } }));
    }

    [Fact]
    public void SymbolsOfTheSameNameStayApart()
    {
        var x = Var.New();
        var first = Predicate.New(name: "P");
        var second = Predicate.New(name: "P");

        Assert.NotEqual(first[x], second[x]);
        Assert.NotEqual(first[x], PredicateExpression.CreatePredicate("P", x));
        Assert.Equal(first[x], first[x]);

        var m = new Interpretation<int>([1, 2]).With(first, _ => true).With(second, _ => false);
        Assert.True(m.IsModelOf(x.ForAll(first[x])));
        Assert.False(m.IsModelOf(x.Exists(second[x])));

        // a symbol and a name never share an interpretation
        var byName = new Interpretation<int>([1]).WithPredicate("P", _ => true);
        Assert.Throws<InvalidOperationException>(() => byName.IsModelOf(x.ForAll(first[x])));
        Assert.Throws<InvalidOperationException>(() => m.IsModelOf(x.ForAll(PredicateExpression.CreatePredicate("P", x))));
    }

    [Fact]
    public void ResolutionNeverIdentifiesDifferentSymbolsOfOneName()
    {
        var x = Var.New();
        var first = Predicate.New(name: "P");
        var second = Predicate.New(name: "P");
        var a = ConstantSymbol.New("a");
        var b = ConstantSymbol.New("a");

        Assert.Equal(ResolutionStatus.Proved, Resolution.Prove(first[a], first[a]).Status);
        Assert.Equal(ResolutionStatus.NotProvable, Resolution.Prove(second[a], first[a]).Status);
        Assert.Equal(ResolutionStatus.NotProvable, Resolution.Prove(first[b], first[a]).Status);
        Assert.Equal(ResolutionStatus.NotProvable,
            Resolution.Prove(PredicateExpression.CreatePredicate("P", a), x.ForAll(first[x])).Status);
        Assert.Null(Resolution.Unify(a.Term, b.Term));
    }

    [Fact]
    public void RewritingKeepsTheSymbols()
    {
        var x = Var.New();
        var y = Var.New();
        var R = Predicate.New(2);
        var f = FunctionSymbol.New();
        var c = ConstantSymbol.New();
        var m = new Interpretation<int>([0, 1, 2]).With(R, (p, q) => p <= q).With(f, p => (p + 1) % 3).With(c, 0);

        var replaced = PredicateLogic.Substitute(R[x, f[y]], y, c);
        Assert.Equal(R[x, f[c]], replaced);
        var formula = !x.ForAll(y.Exists(R[x, f[y]]));
        Assert.Equal(m.IsModelOf(formula), m.IsModelOf(PredicateLogic.ToPrenexNormalForm(formula)));
    }

    [Fact]
    public void FiniteDomainTakesSymbols()
    {
        var x = Var.New();
        var Even = Predicate.New();
        var domain = new FiniteDomain<int>([2, 4, 5]);
        domain.AddPredicate(Even, (int n) => n % 2 == 0);

        Assert.False(QuantifierEvaluator.EvaluateForAll(domain, Even));
        Assert.True(QuantifierEvaluator.EvaluateExists(domain, Even));
        Assert.True(QuantifierEvaluator.Evaluate(domain, x.Exists(!Even[x])));
        Assert.Throws<InvalidOperationException>(() => domain.EvaluatePredicate(Predicate.New(), 2));
    }
}
