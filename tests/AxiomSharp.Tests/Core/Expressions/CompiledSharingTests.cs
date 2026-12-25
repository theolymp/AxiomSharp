using AxiomSharp.Core;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.Expressions;

/// <summary>A compiled expression evaluates a repeated subexpression once per call.</summary>
public class CompiledSharingTests
{
    [Fact]
    public void RepeatedSubexpressions_GiveTheValuesOfTheUnsharedTree()
    {
        var x = Expression.Variable("x");
        var e = Expression.Exp(x * x + 1);
        var sum = x * x + 1;
        var f = (e / (e * e) + sum * e - sum + (sum - e)).Compile(x);

        // with E = exp(t^2 + 1) rounded as RationalMath does: 1/E + s E - s + s - E
        foreach (var t in new Rational[] { 2, new(-1, 3), 2 })
        {
            var s = t * t + 1;
            var v = RationalMath.Exp(s);
            Assert.Equal(v / (v * v) + s * v - s + (s - v), f.Invoke(t));
        }
    }

    [Fact]
    public void CachedFunctionValues_AreThoseOfTheirArguments()
    {
        var (x, y) = (Expression.Variable("x"), Expression.Variable("y"));
        var f = CompiledExpression.CompileCached(Expression.Exp(x) * Expression.Exp(y) + Expression.Exp(x + y), "x", "y");

        // RationalMath rounds each exponential on its own; repeated, swapped and new arguments on the same delegate
        foreach (var (a, b) in new (Rational, Rational)[] { (1, 2), (2, 1), (1, 2), (new(1, 3), 2) })
        {
            Assert.Equal(RationalMath.Exp(a) * RationalMath.Exp(b) + RationalMath.Exp(a + b), f.Invoke(a, b));
        }
    }

    [Fact]
    public void FunctionsOfTheContext_AreCalledForEveryOccurrence()
    {
        var x = Expression.Variable("x");
        var calls = 0;
        var context = EvaluationContext.Empty.WithFunction("tick", (_, _) => ++calls);
        var tick = new FunctionExpression("tick", x);
        var f = (tick * 10 + tick).Compile(context, "x");

        Assert.Equal(12, f.Invoke(0));
        Assert.Equal(34, f.Invoke(0));
    }

    [Fact]
    public void APoleInASharedSubexpression_IsReportedByEveryCall()
    {
        var x = Expression.Variable("x");
        var q = 1 / x;
        var f = (q * q + q).Compile(x);

        Assert.Equal(new Rational(6), f.Invoke(new Rational(1, 2)));
        Assert.Throws<DivideByZeroException>(() => f.Invoke(0));
        Assert.Throws<DivideByZeroException>(() => f.Invoke(0));
    }
}
