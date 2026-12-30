using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

public class RootSumExpressionTests
{
    // the root is a symbol, not a function call: \alpha^{2}, without parentheses around the letter
    [Fact]
    public void LatexWritesPowersOfTheRootWithoutParentheses()
    {
        var sum = new RootSumExpression([1, 0, 1], root => Expression.Exp(Expression.Variable("x") * root));
        Assert.Contains(@"\alpha^{2} + 1 = 0", sum.ToLatex());
    }

    private static readonly Expression x = Expression.Variable("x");

    private static Expression Ln(Expression e) => Expression.Function("ln", e);

    private static RootSumExpression Sum(Rational[] f, Func<Expression, Expression> g) => new(f, g);

    [Fact]
    public void Rational_summands_are_added_up_exactly()
    {
        // f = α⁴ + α + 1: power sums by Newton: p₁ = p₂ = 0, p₃ = -3, p₄ = -p₁ - 4 = -4
        Rational[] f = [1, 1, 0, 0, 1];
        Assert.Equal(Expression.Constant(4), Sum(f, _ => Expression.Constant(1)).Simplify());
        Assert.Equal(Expression.Constant(-3), Sum(f, a => a * a * a).Simplify());
        Assert.Equal(Expression.Constant(-4), Sum(f, a => Expression.Pow(a, 4)).Simplify());
        // Σ 1/α = -f'(0)/f(0) = -1, Σ 1/(α - 1) = -f'(1)/f(1) = -5/3
        Assert.Equal(Expression.Constant(-1), Sum(f, a => 1 / a).Simplify());
        Assert.Equal(Expression.Constant(new Rational(-5, 3)), Sum(f, a => 1 / (a - 1)).Simplify());
        // a pole of the summand at a root is not added up
        Assert.Null(RootSumExpression.Sum([-1, 0, 1], Polynomial.Of(1), Polynomial.Of(-1, 1)));
    }

    [Fact]
    public void Values_agree_with_closed_forms()
    {
        // α² = 2: Σ ln(x - α) = ln|x² - 2|; α² = -1: Σ e^{αx} = 2 cos x, Σ sin(αx)/α = 2 sinh x
        Near(RationalMath.Ln(7, 40), Sum([-2, 0, 1], a => Ln(x - a)).Evaluate(("x", 3)));
        Near(RationalMath.Ln(2, 40), Sum([-2, 0, 1], a => Ln(x - a)).Evaluate(("x", 0)));
        Near(2 * RationalMath.Cos(3, 40), Sum([1, 0, 1], a => Expression.Exp(a * x)).Evaluate(("x", 3)));
        Near(2 * RationalMath.Sinh(3, 40), Sum([1, 0, 1], a => Expression.Sin(a * x) / a).Evaluate(("x", 3)));
        // Σ α^n over α² = α + 1: the Lucas numbers, L₁₀ = 123
        Near(123, Sum([-1, -1, 1], a => Expression.Pow(a, x)).Evaluate(("x", 10)));
        // Σ √α over α² = -4: 2 Re √(2i) = 2
        Near(2, Sum([4, 0, 1], a => Expression.Function("sqrt", a)).Evaluate());
    }

    private static void Near(Rational expected, Rational actual) => Assert.True(Rational.Abs(expected - actual) < Rational.One / Rational.Pow(10, 25), $"{expected.ToDouble()} / {actual.ToDouble()}");

    [Fact]
    public void Behaves_like_an_expression_in_its_free_variables()
    {
        var sum = Sum([1, 1, 0, 0, 1], a => Ln(x - a));
        Assert.Equal(["x"], sum.GetVariables());
        Assert.Equal(sum, Sum([2, 2, 0, 0, 2], a => Ln(x - a)));            // made monic
        Assert.NotEqual<Expression>(sum, Sum([1, 1, 0, 0, 1], a => Ln(x + a)));
        Assert.Equal(Sum([1, 1, 0, 0, 1], a => Ln(Expression.Constant(2) - a)), sum.Substitute("x", Expression.Constant(2)));
        Assert.Equal("ln((x - 5))", sum.TermAt(Expression.Constant(5)).ToString());
        Assert.Throws<ArgumentException>(() => Sum([1, 2, 1], a => a));                 // (α + 1)²
        Assert.Throws<ArgumentException>(() => Sum([1], a => a));
        Assert.Throws<NotSupportedException>(() => RootSumExpression.Placeholder.Evaluate());
        Assert.Throws<NotSupportedException>(() => Sum([1, 0, 1], a => Expression.Function("gamma", a)).Evaluate());
    }

    [Fact]
    public void Is_printed_with_its_condition()
    {
        var sum = Sum([1, 1, 0, 0, 1], a => Ln(x - a));
        Assert.StartsWith("RootSum(", sum.ToString());
        Assert.StartsWith("\\sum_{", sum.ToLatex());
        Assert.Contains("\\alpha", sum.ToLatex());
        Assert.Contains("alpha", sum.ToTypst());
        Assert.Contains("<munder", sum.ToMathMl());
    }
}
