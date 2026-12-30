using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class AlgebraicProductTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression N = Expression.Variable("n");

    private static double Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    // the finite values are compared with the products multiplied out
    [Theory]
    [InlineData("k^2 + 1", 1)]
    [InlineData("1 + 2/k^2", 1)]
    [InlineData("k^3 - 2", 1)]
    [InlineData("k^3 - 20", 1)]
    [InlineData("k^2 - 7*k + 25/2", 1)]
    [InlineData("(k^2 + k + 1) / (k^3 + 5)", 0)]
    public void FiniteProductsOverAlgebraicRoots(string factor, int from)
    {
        var closed = FiniteProducts.ClosedForm(Expression.Parse(factor), K, from, N);
        Assert.NotNull(closed);
        var f = Expression.Parse(factor).Compile<double>(K);
        double product = 1;
        for (int n = from; n <= from + 9; n++)
        {
            product *= f.Invoke(n);
            if (n >= closed.ValidFrom)
            {
                var value = Value(closed.Value.Substitute(N, Expression.Constant(n)));
                Assert.Equal(1.0, value / product, 1e-9);
            }
        }
    }

    // log of the tail beyond M of prod (1 + c/k^d + ...) is c/((d - 1)(M + 1/2)^(d - 1)) up to O(M^-d-1) for d = 2, 3
    [Theory]
    [InlineData("1 - 2/k^3", 1, -2.0, 3)]
    [InlineData("(k^2 + k/2 + 1) * (k^2 - k/2 + 1) / k^4", 1, 1.75, 2)]
    [InlineData("1 - 1/(3*k^2 + k)", 1, -1.0 / 3, 2)]
    [InlineData("1 - 5/(k^3 + 1)", 0, -5.0, 3)]
    public void InfiniteProductsOverAlgebraicRoots(string factor, int from, double c, int d)
    {
        var product = InfiniteProducts.Evaluate(Expression.Parse(factor), K, from)!;
        Assert.NotNull(product.Value);
        var f = Expression.Parse(factor).Compile<double>(K);
        const int M = 100_000;
        double partial = 1;
        for (int k = from; k <= M; k++)
        {
            partial *= f.Invoke(k);
        }

        var tail = Math.Exp(c / ((d - 1) * Math.Pow(M + 0.5, d - 1)));
        Assert.Equal(1.0, Value(product.Value) / (partial * tail), 1e-8);
    }

    [Fact]
    public void ALetterWithOpenSignIsStatedAsARequirement()
    {
        var a = Expression.Variable("a");
        var product = InfiniteProducts.Evaluate(1 + a / (K * K), K, 1)!;
        Assert.Contains("a > 0", Assert.Single(product.Requirements).ToString());
        // sinh(pi sqrt a)/(pi sqrt a)
        var value = Value(product.Value!.Substitute(a, Expression.Constant(3)));
        Assert.Equal(Math.Sinh(Math.PI * Math.Sqrt(3)) / (Math.PI * Math.Sqrt(3)), value, 1e-9);
    }
}
