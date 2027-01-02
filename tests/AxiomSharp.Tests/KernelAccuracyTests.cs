using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests;

public class KernelAccuracyTests
{
    private static Rational Ten(int digits) => new(1, System.Numerics.BigInteger.Pow(10, digits));

    // the same kernel with 60 more digits is the independent reference
    private static void Agrees(Func<int, Rational> kernel, int digits = 30)
    {
        var error = Rational.Abs(kernel(digits) - kernel(digits + 60));
        Assert.True(error < Ten(digits), $"error {error.ToDouble():E2}");
    }

    private static Rational Call(string name, Rational x, int digits) => EvaluationContext.Empty.WithDigits(digits).CallFunction(name, x);

    [Theory]
    [InlineData("arcsin", "9999999999999999999999999999999999999999/10000000000000000000000000000000000000000")]
    [InlineData("arccos", "-9999999999999999999999999999999999999999/10000000000000000000000000000000000000000")]
    [InlineData("tanh", "1000")]
    [InlineData("sinh", "-300")]
    [InlineData("sech", "200")]
    [InlineData("tan", "15707963267948966192313216916397514420985846996875529/10000000000000000000000000000000000000000000000000000")] // next to pi/2
    [InlineData("cot", "1/100000000000000000000")]
    [InlineData("csc", "1/100000000000000000000")]
    [InlineData("coth", "1/100000000000000000000")]
    [InlineData("csch", "1/100000000000000000000")]
    [InlineData("sec", "15707963267948966192313216916397514420985846996875529/10000000000000000000000000000000000000000000000000000")]
    [InlineData("arsinh", "-1000000000000000000000000000000000000000000000")]
    [InlineData("arsinh", "-100")]
    [InlineData("ln", "1000000000000000000000000000000000000000000000000000001/1000000000000000000000000000000000000000000000000000000")]
    [InlineData("sin", "1000000000000000000000000000000")]
    [InlineData("exp", "-100")]
    [InlineData("exp", "200")]
    public void A_kernel_is_accurate_for_an_exact_argument(string name, string x)
        => Agrees(d => Call(name, Rational.Parse(x, System.Globalization.CultureInfo.InvariantCulture), d));

    [Theory]
    [InlineData(87611)]
    [InlineData(-87611)]
    [InlineData(1_000_000_000)]
    public void TanhOfALongArgumentNeedsNoLongExponential(int x)
    {
        // 1 - |tanh x| < 2 e^(-2|x|), which lies thousands of digits below the last one asked for; e^(2|x|) itself
        // has more than 76000 digits here, and for the last argument more than 800 million
        int sign = Math.Sign(x);
        Assert.Equal(new Rational(sign), RationalMath.Tanh(x, 40));

        var tanh = Expression.Tanh(Expression.Constant(x));
        Assert.True((tanh * sign > new Rational(6, 7)).Decide());
        Assert.Equal(sign, Real.Tanh(x).ToDouble());
    }

    [Fact]
    public void TanhIsStillBelowOneWhereTheDigitsShowIt()
    {
        // 1 - tanh 40 = 2/(e^80 + 1) = 3.609...e-35 (e^80 = 5.5406e34)
        var gap = 1 - RationalMath.Tanh(40, 45);
        Assert.InRange(gap.ToDouble(), 3.6e-35, 3.62e-35);
    }
}
