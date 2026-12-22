using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Tests.Core;

public class ExpressionHashTests
{
    [Fact]
    public void Equal_trees_have_equal_hash_codes()
    {
        var x = Expression.Variable("x");
        var a = (x + 1) * Expression.Function("sin", -x);
        var b = (x + 1) * Expression.Function("sin", -x);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.Equal(a.GetHashCode(), a.GetHashCode());
    }

    [Fact]
    public void A_copy_made_with_with_does_not_keep_the_cached_hash_of_the_original()
    {
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        var f = new FunctionExpression("sin", x);
        var negate = new NegateExpression(x);
        var sum = new AddExpression(x, y);
        _ = (f.GetHashCode(), negate.GetHashCode(), sum.GetHashCode()); // fill the caches
        Assert.Equal(new FunctionExpression("sin", y).GetHashCode(), (f with { Argument = y }).GetHashCode());
        Assert.Equal(new NegateExpression(y).GetHashCode(), (negate with { Operand = y }).GetHashCode());
        Assert.Equal(new AddExpression(y, y).GetHashCode(), (sum with { Left = y }).GetHashCode());
    }

    [Fact]
    public void Equality_does_not_depend_on_whether_a_hash_was_computed()
    {
        var x = Expression.Variable("x");
        var a = (x + 1) * Expression.Function("sin", -x);
        var b = (x + 1) * Expression.Function("sin", -x);
        _ = a.GetHashCode(); // only a has its cache filled
        Assert.True(a.Equals(b));
        Assert.True(b.Equals(a));
        Assert.True(Equals((object)a, b));
    }
}
