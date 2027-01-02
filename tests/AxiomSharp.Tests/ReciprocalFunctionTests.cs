using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>The functions f(x) = g(1/x): read from text, compiled to double and given as exact real numbers.</summary>
public class ReciprocalFunctionTests
{
    public static TheoryData<string> Names =>
        ["arcoth", "acoth", "arccoth", "arsech", "asech", "arcsech", "arcsch", "acsch", "arccsch", "asec", "arcsec", "acsc", "arccsc"];

    [Theory]
    [MemberData(nameof(Names))]
    public void TextCompiledAndExactValuesAgree(string name)
    {
        var parsed = Assert.IsType<FunctionExpression>(Expression.Parse(name + "(x)"));
        var x = (VariableExpression)parsed.Argument;
        var compiled = parsed.Compile<double>(x);
        var random = new Random(9);
        for (int i = 0; i < 20; i++)
        {
            // arsech takes 0 < x <= 1, arcoth, asec and acsc take |x| > 1, arcsch any x but 0
            var size = name.Contains("ech", StringComparison.Ordinal) ? new Rational(random.Next(1, 100), 100)
                : new Rational(random.Next(101, 900), name.Contains("sch", StringComparison.Ordinal) ? 300 : 100);
            var at = !name.Contains("ech", StringComparison.Ordinal) && random.Next(2) == 0 ? -size : size;

            var exact = parsed.Evaluate(("x", at)).ToDouble();

            Assert.Equal(exact, compiled.Invoke(at.ToDouble()), 1e-9);
            Assert.Equal(exact, Real.FromExpression(parsed.Substitute("x", Expression.Constant(at))).ToDouble(), 1e-9);
        }
    }
}
