using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Tests;

public class GuaranteedAccuracyTests
{
    private static readonly VariableExpression X = Variable("x");

    private static Rational Ten(int digits) => new(1, System.Numerics.BigInteger.Pow(10, digits));

    private static Expression F(string name, Expression a) => new FunctionExpression(name, a);

    private static void Accurate(Expression e, double expected, int digits = 30)
    {
        var value = e.Evaluate(digits);
        Assert.True(Rational.Abs(value - e.Evaluate(digits + 50)) < Ten(digits), $"{e} gave {value.ToDouble():R}");
        Assert.Equal(expected, value.ToDouble(), 1e-12 * Math.Abs(expected) + 1e-28);
    }

    [Fact]
    public void A_product_of_a_tiny_and_a_huge_exponential() // e^-100 e^99 = e^-1
        => Accurate(F("exp", -100) * F("exp", 99), Math.Exp(-1));

    [Fact]
    public void A_smaller_product_of_exponentials()
        => Accurate(F("exp", -60) * F("exp", 59), Math.Exp(-1));

    [Fact]
    public void A_decaying_factor_times_a_hyperbolic_cosine() // cosh(b) e^-a = (e^(b-a) + e^(-a-b))/2
    {
        var e = F("exp", -F("sqrt", 10001)) * F("cosh", F("sqrt", 10002));
        var expected = Math.Exp(Math.Sqrt(10002) - Math.Sqrt(10001)) / 2;
        Accurate(e, expected);
        Assert.Equal(expected, e.EvaluateDouble(), 1e-12);
    }

    [Fact]
    public void A_variable_argument()
        => Assert.Equal(Math.Exp(-1), (F("exp", -X) * F("exp", X - 1)).Evaluate(X.Is(100)).ToDouble(), 1e-12);

    [Fact]
    public void The_reciprocal_of_a_small_difference() // 1/(sqrt(1 + 1e-40) - 1) = 2e40 + 1/2 - ...
    {
        var e = 1 / (F("sqrt", 1 + Constant(Ten(40))) - 1);
        var expected = 2 * Rational.Pow(10, 40) + Rational.Half;
        Assert.True(Rational.Abs(e.Evaluate() - expected) < Ten(30));
    }

    [Fact]
    public void A_large_power_of_an_irrational_number() => Accurate(new PowerExpression(F("sqrt", 2), Constant(301)), Math.Pow(2, 150.5));

    [Fact]
    public void A_logarithm_of_a_tiny_number() => Accurate(F("ln", F("exp", -1000)), -1000);

    [Fact]
    public void A_floor_at_a_jump_is_proved() => Assert.Equal(0, F("floor", F("sin", Pi)).Evaluate());

    [Fact]
    public void A_divisor_that_is_exactly_zero() => Assert.Throws<DivideByZeroException>(() => (1 / F("sin", Pi)).Evaluate());

    [Fact]
    public void A_double_has_relative_accuracy()
    {
        Assert.Equal(Math.Exp(-100), F("exp", -100).EvaluateDouble(), 1e-57);
        Assert.Equal(Math.Exp(-100), F("exp", -100).ToReal().ToDouble(), 1e-57);
        Assert.Equal(0.0, F("sin", Pi).EvaluateDouble());
        Assert.Equal(0.0, F("exp", -2000).EvaluateDouble());
    }

    [Fact]
    public void An_unreachable_accuracy_throws() // needs about 870 000 digits
        => Assert.ThrowsAny<ArithmeticException>(() => (F("exp", -100000) * F("exp", 100000)).Evaluate());

    [Fact]
    public void The_largest_number_of_digits_works()
        => Assert.True((F("sqrt", 2) * F("sqrt", 2) - 2).Evaluate(RationalMath.MaxDigits) < Ten(9999));

    [Fact]
    public void Deep_trees_do_not_overflow_the_stack()
    {
        Expression sum = F("sqrt", 2), nested = X;
        for (int i = 0; i < 100_000; i++)
        {
            sum += 1;
            nested = -nested;
        }

        Assert.Equal(100_001.414, sum.Evaluate().ToDouble(), 1e-3);
        Assert.Equal(3, nested.Evaluate(X.Is(3)));
    }

    [Fact]
    public void A_registered_function_is_accurate_with_a_lipschitz_bound()
    {
        var context = EvaluationContext.Empty.WithFunction("twice", x => 2 * x, lipschitz: 2);
        var e = F("exp", 99) * F("twice", F("exp", -100));
        Assert.Equal(2 * Math.Exp(-1), e.Evaluate(context).ToDouble(), 1e-12);
    }

    [Fact]
    public void A_registered_function_without_a_bound_does_not_throw()
    {
        var context = EvaluationContext.Empty.WithFunction("step2", x => x > 1 ? 1 : 0);
        var value = (Constant(Rational.Pow(10, 40)) * F("step2", F("sqrt", 2))).Evaluate(context);
        Assert.Equal(Rational.Pow(10, 40), value);
    }

    // random trees: the promised 10^-30 against the same tree with 80 digits
    [Fact]
    public void Random_trees_keep_their_promise()
    {
        var random = new Random(119);
        Expression Tree(int depth) => depth == 0
            ? random.Next(3) == 0 ? X : Constant(new Rational(random.Next(-40, 41), random.Next(1, 8)))
            : random.Next(8) switch
            {
                0 => Tree(depth - 1) + Tree(depth - 1),
                1 => Tree(depth - 1) - Tree(depth - 1),
                2 => Tree(depth - 1) * Tree(depth - 1),
                3 => Tree(depth - 1) / Tree(depth - 1),
                4 => F("exp", Tree(depth - 1)),
                5 => F(new[] { "sin", "cos", "arctan", "tanh", "sinh", "tan" }[random.Next(6)], Tree(depth - 1)),
                6 => F("ln", F("abs", Tree(depth - 1))),
                _ => F("sqrt", F("abs", Tree(depth - 1))),
            };
        int checkedTrees = 0;
        for (int i = 0; i < 400; i++)
        {
            var tree = Tree(4);
            Rational value, reference;
            try
            {
                value = tree.Evaluate(30, X.Is(new Rational(7, 3)));
                reference = tree.Evaluate(80, X.Is(new Rational(7, 3)));
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException)
            {
                continue;
            }

            checkedTrees++;
            Assert.True(Rational.Abs(value - reference) < Ten(30), $"tree {i}: diff {(value - reference).ToDouble()} value {value.ToDouble()} {tree}");
        }

        Assert.True(checkedTrees > 150, $"only {checkedTrees} trees");
    }
}
