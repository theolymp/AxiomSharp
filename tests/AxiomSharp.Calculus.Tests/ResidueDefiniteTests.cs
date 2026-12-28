using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class ResidueDefiniteTests
{
    private static readonly VariableExpression x = Expression.Variable("x");
    private static readonly VariableExpression a = Expression.Variable("a");

    private static double Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    private static double Period(Func<double, double> f)
    {
        const int n = 400;
        return Enumerable.Range(0, n).Sum(k => f(2 * Math.PI * k / n)) * 2 * Math.PI / n;
    }

    [Fact]
    public void Rational_functions_of_sine_and_cosine_over_a_period()
    {
        var c = Expression.Cos(x);
        var s = Expression.Sin(x);
        Assert.Equal(Period(u => 1 / (2 + Math.Cos(u))), Value(ComplexAnalysis.ResidueCalculus.PeriodicIntegral(1 / (2 + c), x)), 9);
        Assert.Equal(Period(u => Math.Sin(u) * Math.Sin(u) / Math.Pow(3 + Math.Cos(u) + Math.Sin(u), 2)),
            Value(ComplexAnalysis.ResidueCalculus.PeriodicIntegral(s * s / Expression.Pow(3 + c + s, 2), x)), 9);
        Assert.ThrowsAny<Exception>(() => ComplexAnalysis.ResidueCalculus.PeriodicIntegral(1 / (1 + c), x));
    }

    [Fact]
    public void A_parameter_gives_one_value_per_case()
    {
        var cases = ComplexAnalysis.ResidueCalculus.PeriodicIntegralCases(1 / (a + Expression.Cos(x)), x);
        foreach (var parameter in new[] { 3, -2 })
        {
            var at = cases.For(a.Is(parameter)).Evaluate(EvaluationContext.Empty.WithDigits(30).With("a", (Rational)parameter)).ToDouble();
            Assert.Equal(Period(u => 1 / (parameter + Math.Cos(u))), at, 9);
        }
    }

    [Fact]
    public void Oscillating_integrands_over_the_real_line_have_exact_values()
    {
        // π/√2 · e^(-1/√2) (cos 1/√2 + sin 1/√2)
        var h = 1 / Math.Sqrt(2);
        var first = ImproperIntegrals.Evaluate(Expression.Cos(x) / (Expression.Pow(x, 4) + 1), x, null, null);
        Assert.Equal(Convergence.Convergent, first.Convergence);
        Assert.Equal(Math.PI * h * Math.Exp(-h) * (Math.Cos(h) + Math.Sin(h)), Value(first.Exact!), 9);

        // π e^(-2)
        var second = ImproperIntegrals.Evaluate(x * Expression.Sin(2 * x) / (x * x + 1), x, null, null);
        Assert.Equal(Math.PI * Math.Exp(-2), Value(second.Exact!), 9);
    }

    [Fact]
    public void A_negative_frequency_changes_the_sign_of_the_sine_integral_only()
    {
        // the sine is odd and the cosine even in the frequency
        var sine = ImproperIntegrals.Evaluate(x * Expression.Sin(-2 * x) / (x * x + 1), x, null, null);
        Assert.Equal(-Math.PI * Math.Exp(-2), Value(sine.Exact!), 9);
        var cosine = ImproperIntegrals.Evaluate(Expression.Cos(-2 * x) / (x * x + 1), x, null, null);
        Assert.Equal(Math.PI * Math.Exp(-2), Value(cosine.Exact!), 9);
    }
}
