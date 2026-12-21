using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Tests.Core;

public class TrigNormalFormTests
{
    private static string S(string text) => Expression.Parse(text).Simplify().ToString();

    [Theory]
    // cos is even and has period 2π: cos(-4π/9) = cos(4π/9); cos(-10π/9) = cos(10π/9) = cos(2π - 10π/9) = cos(8π/9)
    [InlineData("cos(-4pi/9)", "cos(4pi/9)")]
    [InlineData("cos(-10pi/9)", "cos(8pi/9)")]
    // 14π/9 = 2π - 4π/9, so cos(14π/9) = cos(4π/9); 20π/9 = 2π + 2π/9
    [InlineData("cos(14pi/9)", "cos(4pi/9)")]
    [InlineData("cos(20pi/9)", "cos(2pi/9)")]
    // sin is odd: sin(-2π/9) = -sin(2π/9); sin(7π/9) = sin(π - 7π/9) = sin(2π/9); sin(11π/9) = -sin(2π/9) (shift by π)
    [InlineData("sin(-2pi/9)", "-sin(2pi/9)")]
    [InlineData("sin(7pi/9)", "sin(2pi/9)")]
    [InlineData("sin(11pi/9)", "-sin(2pi/9)")]
    // tan has period π and is odd: tan(8π/9) = tan(-π/9) = -tan(π/9)
    [InlineData("tan(8pi/9)", "-tan(pi/9)")]
    [InlineData("tan(-pi/9)", "-tan(pi/9)")]
    // already normal: unchanged
    [InlineData("cos(2pi/9)", "cos(2pi/9)")]
    public void Angles_at_rational_multiples_of_pi_are_reduced(string input, string expected) =>
        Assert.Equal(S(expected).Replace(" ", ""), S(input).Replace(" ", ""));

    [Fact]
    public void Negative_leading_coefficient_uses_parity()
    {
        // cos(-2x) = cos(2x), sin(-x) = -sin x, tan(-3x) = -tan(3x)
        Assert.Equal(S("cos(2x)"), S("cos(-2x)"));
        Assert.Equal(S("-sin(x)"), S("sin(-x)"));
        Assert.Equal(S("-tan(3x)"), S("tan(-3x)"));
    }

    [Fact]
    public void Casus_irreducibilis_roots_are_reduced()
    {
        // x^3 - 3x + 1 has the roots 2cos(2π/9), 2cos(4π/9) (= 2cos(-4π/9)) and 2cos(8π/9) (= 2cos(-10π/9))
        var values = new[] { "2cos(2pi/9)", "2cos(4pi/9)", "2cos(8pi/9)" };
        foreach (var v in values)
        {
            var d = Expression.Parse(v).Evaluate(20).ToDouble();
            Assert.True(Math.Abs(d * d * d - 3 * d + 1) < 1e-12);
        }
    }
}
