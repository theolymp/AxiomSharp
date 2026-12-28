using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using E = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

public class SumCasesDenominatorTests
{
    // compared with 200 terms of the series itself
    [Theory]
    [InlineData(3, 1, 1)]
    [InlineData(3, 2, 1)]
    [InlineData(3, -4, 0)]
    [InlineData(4, 1, 1)]
    [InlineData(4, 7, 1)]
    [InlineData(5, 3, 2)]
    [InlineData(6, -5, 1)]
    [InlineData(12, 5, 0)]
    public void Shift_denominators_up_to_twelve(int q, int p, int start)
    {
        var n = E.Variable("n");
        var x = E.Variable("x");
        var result = SeriesAnalysis.SumCases(E.Pow(x, n) / (q * n + p), n, start)!;
        Assert.NotEmpty(result.Requirements);
        foreach (var at in new[] { new Rational(1, 3), new Rational(4, 5) })
        {
            double value = result.Value.Substitute("x", E.Constant(at)).Evaluate(EvaluationContext.Empty.WithDigits(40)).ToDouble();
            double sum = Enumerable.Range(start, 200).Sum(k => Math.Pow(at.ToDouble(), k) / (q * k + p));
            Assert.Equal(sum, value, 10);
        }
    }

    [Fact]
    public void Refused_outside_the_covered_cases()
    {
        var n = E.Variable("n");
        Assert.Null(SeriesAnalysis.SumCases(E.Pow(E.Constant(new Rational(-1, 2)), n) / (3 * n + 1), n));
        Assert.Null(SeriesAnalysis.SumCases(E.Pow(E.Variable("x"), n) / (13 * n + 1), n));
    }

    // the ratio y² is positive for negative y too: (y²)^(1/4) must not become y^(1/2)
    [Fact]
    public void An_even_power_as_ratio_holds_for_negative_values()
    {
        var n = E.Variable("n");
        var y = E.Variable("y");
        var result = SeriesAnalysis.SumCases(E.Pow(y, 2 * n) / (4 * n + 1), n, 0);
        Assert.NotNull(result);
        double sum = Enumerable.Range(0, 60).Sum(k => Math.Pow(0.25, k) / (4 * k + 1));
        foreach (var value in new[] { result.Value, result.Value.Simplify() })
        {
            Assert.Equal(sum, value.Substitute("y", E.Constant(new Rational(-1, 2))).Evaluate(EvaluationContext.Empty.WithDigits(40)).ToDouble(), 10);
        }
    }
}
