using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class FactoredDenominatorTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression N = Expression.Variable("n");
    private static readonly VariableExpression A = Expression.Variable("a");
    private static readonly VariableExpression B = Expression.Variable("b");

    // reference: the terms added one by one, written here in factored form where the summand is expanded
    private static void Check(Expression summand, Func<int, Rational> term, params (string, Rational)[] values)
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var sum = FiniteSums.ClosedForm(summand, K, 1, N);
        Assert.NotNull(sum);
        var expected = Rational.Zero;
        for (int n = 1; n <= 6; n++)
        {
            expected += term(n);
            var value = sum.Value.Evaluate([.. values.Select(v => Expression.Variable(v.Item1).Is(v.Item2)), N.Is(n)]);
            Assert.True(Rational.Abs(value - expected) < Rational.Pow(10, -30), $"n = {n}: {value} instead of {expected}");
        }
    }

    [Fact]
    public void A_square_written_expanded()
    {
        SpecialFunctionRegistration.EnsureRegistered();
        var a = 2.Over(7);
        // k^2 + 2ak + a^2 = (k + a)^2
        Check(K / (Expression.Pow(K, 2) + 2 * A * K + Expression.Pow(A, 2)), k => k / ((k + a) * (k + a)), ("a", a));
        Check(1 / (Expression.Pow(K, 2) + 2 * A * K + Expression.Pow(A, 2)), k => 1 / ((k + a) * (k + a)), ("a", a));
    }

    [Fact]
    public void Two_parameter_roots_and_a_common_factor()
    {
        Rational a = 2.Over(7), b = 3.Over(5);
        // k^2 + (a+b)k + ab = (k + a)(k + b)
        Check(1 / (Expression.Pow(K, 2) + (A + B) * K + A * B), k => 1 / ((k + a) * (k + b)), ("a", a), ("b", b));
        // a k^2 + 2 a^2 k + a^3 = a (k + a)^2
        Check(K / (A * Expression.Pow(K, 2) + 2 * Expression.Pow(A, 2) * K + Expression.Pow(A, 3)),
            k => k / (a * (k + a) * (k + a)), ("a", a));
        // k^3 + 3ak^2 + 3a^2 k + a^3 = (k + a)^3
        Check(1 / (Expression.Pow(K, 3) + 3 * A * Expression.Pow(K, 2) + 3 * Expression.Pow(A, 2) * K + Expression.Pow(A, 3)),
            k => 1 / ((k + a) * (k + a) * (k + a)), ("a", a));
    }

    [Fact]
    public void Irreducible_denominators_stay_refused()
    {
        // k^2 + a has no linear factor over Q(a)
        Assert.Null(FiniteSums.ClosedForm(K / (Expression.Pow(K, 2) + A), K, 1, N));
        // the discriminant 4a^2 - 4b is not a square
        Assert.Null(FiniteSums.ClosedForm(1 / (Expression.Pow(K, 2) + 2 * A * K + B), K, 1, N));
    }
}
