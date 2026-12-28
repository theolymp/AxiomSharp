using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Tests.Core;

public class ExpressionParserTests
{
    private static readonly VariableExpression x = Variable("x"), y = Variable("y"), t = Variable("t");

    // each case: the typed text and the expression built with the operators; equal text form means equal structure
    [Theory]
    [InlineData("x^2 sin x", 0)]
    [InlineData("2x + 1", 1)]
    [InlineData("1/2x", 2)]
    [InlineData("-x^2", 3)]
    [InlineData("2^3^2", 4)]
    [InlineData("sin 2x cos x", 5)]
    [InlineData("sin x^2", 6)]
    [InlineData("sin^2 x + cos(x)^2", 7)]
    [InlineData("e^(-t) cos 2t", 8)]
    [InlineData("|x - 1| + sqrt(x)/3", 9)]
    [InlineData("xy", 10)]
    [InlineData("2xsinx", 11)]
    [InlineData("(x+1)(x-1)", 12)]
    [InlineData("log_2(x) + ln x", 13)]
    [InlineData("x**3 − 2·y", 14)]
    [InlineData("π x² + √x", 15)]
    [InlineData("sin x / 2", 16)]
    public void Reads_typed_text(string text, int expected)
    {
        Expression[] built =
        [
            Pow(x, 2) * Sin(x),
            2 * x + 1,
            Constant(1) / 2 * x,
            -Pow(x, 2),
            Pow(2, Pow(3, 2)),
            Sin(2 * x) * Cos(x),
            Sin(Pow(x, 2)),
            Pow(Sin(x), 2) + Pow(Cos(x), 2),
            Exp(-t) * Cos(2 * t),
            Abs(x - 1) + Sqrt(x) / 3,
            x * y,
            2 * x * Sin(x),
            (x + 1) * (x - 1),
            Log(x, 2) + new FunctionExpression("ln", x),
            Pow(x, 3) - 2 * y,
            Pi * Pow(x, 2) + Sqrt(x),
            Sin(x) / 2,
        ];
        Assert.Equal(built[expected].ToString(), Parse(text).ToString());
    }

    [Fact]
    public void Natural_exponential_and_logarithm_of_e()
    {
        Assert.Equal("ln(e(1))", Parse("ln e").ToString());
        Assert.Equal("1", Parse("ln e").Simplify().ToString());
        Assert.Equal(Exp(x).ToString(), Parse("e^x").ToString());
    }

    [Fact]
    public void Decimals_are_exact_and_names_with_digits_stay_whole()
    {
        Assert.Equal(new Rational(1, 10), Parse("0.1").Evaluate());
        Assert.Equal(new Rational(5, 4), Parse(".25 + 1").Evaluate());
        Assert.Equal(new[] { "theta", "x1", "x_max" }, Parse("theta x1 + x_max").GetVariables().Order(StringComparer.Ordinal).ToArray());
    }

    [Theory]
    [InlineData("", "empty")]
    [InlineData("2 +", "ends too early")]
    [InlineData("(x + 1", "')' is missing")]
    [InlineData("x $ 2", "position 3")]
    [InlineData("sin", "needs an argument")]
    public void Reports_the_position_of_an_error(string text, string part)
    {
        var e = Assert.Throws<FormatException>(() => Parse(text));
        Assert.Contains(part, e.Message, StringComparison.Ordinal);
        Assert.False(TryParse(text, out _));
    }

    [Theory]
    [InlineData("(-1)^n")]
    [InlineData("(1/2)^n")]
    [InlineData("(-2/3)^(n + 1)")]
    [InlineData("2^n")]
    public void PowersOfConstantsKeepTheirBaseInText(string text)
    {
        // the text of (-1)^n must not read as -(1^n), nor (1/2)^n as 1/(2^n)
        var e = Expression.Parse(text).Simplify();
        var context = EvaluationContext.Empty.With("n", 3);
        Assert.Equal(e.Evaluate(context), Expression.Parse(e.ToString()).Evaluate(context));
    }
}
