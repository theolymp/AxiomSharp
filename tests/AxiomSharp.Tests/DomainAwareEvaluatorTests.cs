using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

public class DomainAwareEvaluatorTests
{
    [Theory]
    [InlineData("asin")]
    [InlineData("arcsin")]
    [InlineData("acos")]
    [InlineData("arccos")]
    public void InverseSineAndCosineCheckTheirArgumentUnderBothNames(string name)
    {
        var f = Expression.Function(name, Expression.Variable("x"));
        var evaluator = new DomainAwareEvaluator();
        // The real inverse sine and cosine exist only on [-1, 1]; 1 belongs to the domain, 2 does not.
        evaluator.Evaluate(f, new Dictionary<string, Rational> { ["x"] = 1 });
        Assert.Throws<DomainViolationException>(() => evaluator.Evaluate(f, new Dictionary<string, Rational> { ["x"] = 2 }));
    }
}
