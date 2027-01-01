using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

public class AreaFunctionInequalityTests
{
    private static readonly VariableExpression x = Expression.Variable("x");

    // the function computed independently with doubles; NaN where it is not defined
    private static double Value(string name, double t) => name switch
    {
        "arsinh" => Math.Asinh(t),
        "arcosh" => Math.Acosh(t),
        "artanh" => Math.Abs(t) < 1 ? Math.Atanh(t) : double.NaN,
        "arcoth" => Math.Abs(t) > 1 ? Math.Atanh(1 / t) : double.NaN,
        "arsech" => t is > 0 and <= 1 ? Math.Acosh(1 / t) : double.NaN,
        "coth" => t == 0 ? double.NaN : 1 / Math.Tanh(t),
        "sech" => 1 / Math.Cosh(t),
        "csch" => t == 0 ? double.NaN : 1 / Math.Sinh(t),
        "asec" => Math.Abs(t) >= 1 ? Math.Acos(1 / t) : double.NaN,
        "acsc" => Math.Abs(t) >= 1 ? Math.Asin(1 / t) : double.NaN,
        "acot" => Math.PI / 2 - Math.Atan(t),
        _ => Math.Cbrt(t),
    };

    [Theory]
    [InlineData("arsinh")]
    [InlineData("arcosh")]
    [InlineData("artanh")]
    [InlineData("arcoth")]
    [InlineData("arsech")]
    [InlineData("coth")]
    [InlineData("sech")]
    [InlineData("csch")]
    [InlineData("asec")]
    [InlineData("acsc")]
    [InlineData("acot")]
    [InlineData("cbrt")]
    public void The_solution_set_agrees_with_the_function(string name)
    {
        foreach (var c in new Rational[] { new(1, 2), 2, -2 })
        {
            var solved = (Expression.Function(name, x) - c < 0).Solve(x);
            for (int i = -400; i <= 400; i++)
            {
                var t = new Rational(i, 80);
                if (Math.Abs(Value(name, t.ToDouble()) - c.ToDouble()) < 1e-9)
                {
                    continue;                                               // the two sides are equal
                }

                bool expected = Value(name, t.ToDouble()) < c.ToDouble();   // false for NaN
                Assert.True(expected == solved.Contains(t), $"{name}(x) < {c} at {t}: {solved.Solution}");
            }
        }
    }

    [Theory]
    [InlineData("arcosh")]
    [InlineData("arsech")]
    public void The_end_of_the_domain_belongs_to_the_set(string name)
    {
        var solved = (Expression.Function(name, x) <= 2).Solve(x);
        Assert.True(solved.Contains(1), solved.Solution.ToString());
        Assert.False(solved.Contains(name == "arcosh" ? new Rational(999, 1000) : new Rational(1001, 1000)));
    }

    [Fact]
    public void Arcsch_is_solved_on_a_bounded_range()
    {
        var solved = ((Expression.Function("arcsch", x) - new Rational(1, 2) < 0) & (x > 1) & (x < 10)).Solve(x);
        double from = 1 / Math.Sinh(0.5);                                    // arcsch x = arsinh(1/x)
        Assert.False(solved.Contains(Rational.FromDouble(from - 0.001)));
        Assert.True(solved.Contains(Rational.FromDouble(from + 0.001)));
    }
}
