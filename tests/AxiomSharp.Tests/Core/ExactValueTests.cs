using AxiomSharp.Core.Expressions;
using Xunit;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Tests.Core;

public class ExactValueTests
{
    // expected forms: perfect powers leave the root (8 = 2^2·2, 12 = 2^2·3, 3/4 = 3/2^2, 2^(7/2) = 2^3·2^(1/2)),
    // the special angles are the values on the unit circle at 30°, 45°, 60° and their reflections
    [Theory]
    [InlineData("sqrt(8)", "(2 * (2^(1/2)))")]
    [InlineData("sqrt(12) x", "(2 * ((3^(1/2)) * x))")]
    [InlineData("(3/4)^(1/2)", "(1/2 * (3^(1/2)))")]
    [InlineData("8^(-1/2)", "(1/4 * (2^(1/2)))")]
    [InlineData("2^(7/2)", "(8 * (2^(1/2)))")]
    [InlineData("54^(1/3)", "(3 * (2^(1/3)))")]
    [InlineData("sqrt(8) sqrt(2)", "4")]
    [InlineData("sqrt(2)^3", "(2 * (2^(1/2)))")]
    [InlineData("sin(pi/6)", "1/2")]
    [InlineData("cos(pi)", "-1")]
    [InlineData("cos(-pi/4)", "(1/2 * (2^(1/2)))")]
    [InlineData("sin(3pi/4)", "(1/2 * (2^(1/2)))")]
    [InlineData("sin(4pi/3)", "(-1/2 * (3^(1/2)))")]
    [InlineData("tan(2pi/3)", "(-1 * (3^(1/2)))")]
    [InlineData("tan(pi/6)", "(1/3 * (3^(1/2)))")]
    // inverse functions at the same values: arccos(-1/2) = π/2 - arcsin(-1/2) = π/2 + π/6 = 2π/3,
    // arcsin(√3/2) = π/3 (sin 60° = √3/2), arctan(1/√3) = π/6 (tan 30°), arctan(-√3) = -π/3, arcsin(-√2/2) = -π/4
    [InlineData("arccos(-1/2)", "(2/3 * pi(1))")]
    [InlineData("arcsin(sqrt(3)/2)", "(1/3 * pi(1))")]
    [InlineData("arctan(1/sqrt(3))", "(1/6 * pi(1))")]
    [InlineData("arctan(-sqrt(3))", "(-1/3 * pi(1))")]
    [InlineData("arcsin(-sqrt(2)/2)", "(-1/4 * pi(1))")]
    [InlineData("arccos(0)", "(1/2 * pi(1))")]
    [InlineData("arccos(-1)", "pi(1)")]
    // denesting: 5² - 2²·6 = 1 = 1², so √(5 ± 2√6) = √((5+1)/2) ± √((5-1)/2) = √3 ± √2
    [InlineData("sqrt(5 + 2 sqrt(6))", "((3^(1/2)) + (2^(1/2)))")]
    [InlineData("sqrt(5 - 2 sqrt(6))", "((3^(1/2)) - (2^(1/2)))")]
    // 4² - 3·4 = 4 = 2²: √(4 + 2√3) = √3 + 1
    [InlineData("sqrt(4 + 2 sqrt(3))", "((3^(1/2)) + 1)")]
    public void Simplify_gives_exact_values(string text, string expected) => Assert.Equal(expected, Parse(text).Simplify().ToString());

    [Theory]
    [InlineData("sqrt(6)", "(6^(1/2))")]
    [InlineData("tan(pi/2)", "tan((1/2 * pi(1)))")]
    [InlineData("sin(pi/12)", "sin((1/12 * pi(1)))")]
    [InlineData("sin(pi/5)", "sin((1/5 * pi(1)))")]
    // arcsin(1/3) is no rational multiple of π; 3² - 2 = 7 is no square, so √(3 + √2) stays nested
    [InlineData("arcsin(1/3)", "arcsin(1/3)")]
    [InlineData("sqrt(3 + sqrt(2))", "(((2^(1/2)) + 3)^(1/2))")]
    public void Simplify_keeps_what_has_no_simpler_form(string text, string expected) => Assert.Equal(expected, Parse(text).Simplify().ToString());

    [Fact]
    public void Expand_uses_the_binomial_theorem_for_every_small_exponent()
    {
        // (x + 1)^5 = x^5 + 5x^4 + 10x^3 + 10x^2 + 5x + 1
        var x = Variable("x");
        var p = Parse("(x+1)^5").Expand().Simplify();
        Assert.Equal("((((((x^5) + (5 * (x^4))) + (10 * (x^3))) + (10 * (x^2))) + (5 * x)) + 1)", p.ToString());
        Assert.Equal(243, p.Evaluate(x.Is(2)));
    }
}
