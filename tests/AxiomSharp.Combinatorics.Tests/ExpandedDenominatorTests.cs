using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class ExpandedDenominatorTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression N = Expression.Variable("n");
    private static readonly VariableExpression A = Expression.Variable("a");
    private static readonly VariableExpression B = Expression.Variable("b");

    // the closed form against the sum added term by term at a generic parameter point
    private static void Check(Expression summand)
    {
        var closed = FiniteSums.ClosedForm(summand, K, 1, N);
        Assert.NotNull(closed);
        foreach (var n in new[] { 1, 2, 5 })
        {
            var expected = Rational.Zero;
            for (var k = 1; k <= n; k++)
            {
                expected += summand.Evaluate(("k", k), ("a", new Rational(2, 7)), ("b", new Rational(31, 5)));
            }

            // digamma values at a + 1 are irrational: compare to 25 digits
            var value = closed.Value.Evaluate(("n", n), ("a", new Rational(2, 7)), ("b", new Rational(31, 5)));
            Assert.True(Rational.Abs(value - expected) < new Rational(1, System.Numerics.BigInteger.Pow(10, 25)), $"n = {n}: {value} != {expected}");
        }
    }

    [Fact]
    public void ThreeAndFourExpandedFactors()
    {
        // (k + a)(k + a + 1)(k + a + 2)
        Check(1 / (K * K * K + (3 * A + 3) * K * K + (3 * A * A + 6 * A + 2) * K + A * A * A + 3 * A * A + 2 * A));
        // (k + a)(k + b)(2k + a + 1)
        Check(1 / ((K + A) * (K + B) * (2 * K + A + 1)).Expand());
        // (k + a)^2 (k + b)(k - a + 3)
        Check(K / ((K + A) * (K + A) * (K + B) * (K - A + 3)).Expand());
    }

    [Fact]
    public void UnsplitDenominatorsStayOpen()
    {
        // k^3 + a has no factor that is linear in k and a
        Assert.Null(FiniteSums.ClosedForm(1 / (K * K * K + A), K, 1, N));
        Assert.Null(FiniteSums.ClosedForm(1 / ((K + A) * (K * K + B)).Expand(), K, 1, N));
    }
}
