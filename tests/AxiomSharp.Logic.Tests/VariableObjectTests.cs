using Xunit;

namespace AxiomSharp.Logic.Tests;

/// <summary>Values and variable lists can be given by the variables themselves instead of their names.</summary>
public class VariableObjectTests
{
    [Fact]
    public void EvaluateTakesTheVariables()
    {
        var (p, q) = BooleanExpression.Variables("p", "q");
        var implies = p >> q;
        Assert.False(implies.Evaluate(p.Is(true), q.Is(false)));
        Assert.True(implies.Evaluate(p.Is(false), q.Is(false)));
        Assert.Throws<ArgumentException>(() => implies.Evaluate(p.Is(true), p.Is(false), q.Is(true)));
        Assert.Throws<ArgumentException>(() => (p & q).Is(true));
        Assert.Throws<ArgumentNullException>(() => implies.Evaluate(default(BooleanBinding)!));
    }

    [Fact]
    public void MinimizationTakesTheVariables()
    {
        var (a, b) = BooleanExpression.Variables("a", "b");
        // rows 2 and 3 are those with the first variable true; the order of the list fixes the bits
        Assert.Equal(a, QuineMcCluskey.Minimize([a, b], [2, 3], []).Expression);
        Assert.Equal(b, QuineMcCluskey.Minimize([b, a], [2, 3], []).Expression);
        Assert.Equal(b, KarnaughMap.From([b, a], [2, 3]).MinimalDnfs[0]);
        Assert.Throws<ArgumentException>(() => QuineMcCluskey.Minimize([a, !b], [1], []));
        Assert.Throws<ArgumentException>(() => KarnaughMap.From([a, a], [1]));
    }
}
