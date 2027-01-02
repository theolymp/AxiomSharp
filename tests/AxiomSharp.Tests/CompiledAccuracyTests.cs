using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Tests;

public class CompiledAccuracyTests
{
    private static readonly VariableExpression X = Variable("x");

    private static Rational Ten(int digits) => new(1, System.Numerics.BigInteger.Pow(10, digits));

    private static Expression F(string name, Expression a) => new FunctionExpression(name, a);

    [Fact]
    public void A_compiled_product_of_a_tiny_and_a_huge_exponential() // e^-x e^(x-1) = 1/e
    {
        var f = (F("exp", -X) * F("exp", X - 1)).Compile(X);
        Assert.Equal(Math.Exp(-1), f.Invoke(100).ToDouble(), 1e-12);
    }

    [Fact]
    public void The_digits_of_the_context_hold_for_the_result() // (e^-x e^(x-1) - 1/e) = 0
    {
        var e = F("exp", -X) * F("exp", X - 1);
        var f = e.Compile(EvaluationContext.Empty.WithDigits(60), X);
        var exact = F("exp", -1).Evaluate(90);
        Assert.True(Rational.Abs(f.Invoke(200) - exact) < Ten(60));
    }

    [Fact]
    public void A_cancellation_under_a_large_factor() // 10^40 (sqrt(x + 10^-40) - sqrt(x)) = 1/2 - ... at x = 1
    {
        var e = Constant(Rational.Pow(10, 40)) * (F("sqrt", X + Constant(Ten(40))) - F("sqrt", X));
        Assert.Equal(0.5, e.Compile(X).Invoke(1).ToDouble(), 1e-12);
    }

    [Fact]
    public void A_shared_subexpression() // s = e^x: s e^-x' ... (s - s) + s e^(-x) = 1
    {
        var s = F("exp", X);
        var e = (s - s) + s * F("exp", -X);
        Assert.True(Rational.Abs(e.Compile(X).Invoke(150) - 1) < Ten(30));
    }

    [Fact]
    public void An_unbound_pi_takes_part_in_the_accuracy() // 10^40 (pi - pi_40) is the rest of the digits of pi after the 40th
    {
        var pi40 = new Rational(System.Numerics.BigInteger.Parse("31415926535897932384626433832795028841971"), System.Numerics.BigInteger.Pow(10, 40));
        var e = Constant(Rational.Pow(10, 40)) * (Variable("π") - Constant(pi40));
        Assert.Equal(e.Evaluate().ToDouble(), e.Compile().Invoke().ToDouble(), 1e-12);
        Assert.Equal(0.6939937510, e.Compile().Invoke().ToDouble(), 1e-9);
    }

    [Fact]
    public void The_stepwise_value_is_the_one_of_Evaluate() // e^-100 e^99 = 1/e
    {
        var e = F("exp", -X) * F("exp", X - 1);
        var solution = e.EvaluateStepwise(X.Is(100));
        Assert.Equal(e.Evaluate(X.Is(100)), solution.Value);
        Assert.Equal(Math.Exp(-1), solution.Value.ToDouble(), 1e-12);
        Assert.Contains(solution.Steps, s => s.IsApproximate);
    }

    [Fact]
    public void A_rounded_zero_between_the_steps_is_no_divisor() // 1/e^-100 = e^100
    {
        var e = 1 / F("exp", -X);
        var value = e.EvaluateStepwise(X.Is(100)).Value;
        Assert.Equal(e.Evaluate(X.Is(100)), value);
        Assert.Equal(Math.Exp(100), value.ToDouble(), 1e30);
    }
}
