using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

/// <summary>Closed forms from hypergeometric solutions of recurrences of order two and more.</summary>
public class HypergeometricClosedFormTests
{
    private static readonly VariableExpression N = Expression.Variable("n");
    private static readonly VariableExpression K = Expression.Variable("k");

    private static Expression F(Expression a) => Expression.Function("factorial", a);

    private static Expression Binom(Expression top, Expression bottom) => F(top) / (F(bottom) * F(top - bottom));

    private static Rational Sum(int n, int step, Func<int, Rational> term) =>
        Enumerable.Range(0, n / step + 1).Aggregate(Rational.Zero, (s, k) => s + term(k));

    private static Rational B(int a, int b) => new(Combinatorics.BinomialCoefficient(a, b));

    private static void Check(Expression f, int step, Func<int, int, Rational> term)
    {
        Assert.Equal(2, FiniteSums.Telescope(f, K, N)!.Order);
        var sum = FiniteSums.ClosedForm(f, K, 0, N);
        Assert.NotNull(sum);
        Assert.Equal(0, sum.ValidFrom);
        // direct summation of the binomial coefficients
        for (int n = 0; n < 40; n++)
        {
            Assert.Equal(Sum(n, step, k => term(n, k)), sum.Value.Evaluate(new Dictionary<string, Rational> { ["n"] = n }));
        }
    }

    // the even (odd) part of (1 + 2)^n: (3^n + (-1)^n)/2, two geometric solutions
    [Fact]
    public void EvenPartOfABinomialRow() =>
        Check(Binom(N, 2 * K) * Expression.Pow(4, K), 2, (n, k) => B(n, 2 * k) * Rational.Pow(4, k));

    // the odd part of (1 + 2)^{n+1} divided by 2: (3^{n+1} - (-1)^{n+1})/4
    [Fact]
    public void OddPartOfABinomialRow() =>
        Check(Binom(N + 1, 2 * K + 1) * Expression.Pow(4, K), 2, (n, k) => B(n + 1, 2 * k + 1) * Rational.Pow(4, k));

    // x d/dx of the even part at x = 4: (n/2)(3^{n-1} - (-1)^{n-1}), so each solution carries a polynomial factor
    [Fact]
    public void SolutionsWithPolynomialFactors() =>
        Check(K * Binom(N, 2 * K) * Expression.Pow(4, K), 2, (n, k) => k * B(n, 2 * k) * Rational.Pow(4, k));

    // ((1 + sqrt 5)^n + (1 - sqrt 5)^n)/2: the solutions are not defined over Q
    [Fact]
    public void IrrationalRootsGiveNoClosedForm()
    {
        var f = Binom(N, 2 * K) * Expression.Pow(5, K);
        Assert.Equal(2, FiniteSums.Telescope(f, K, N)!.Order);
        Assert.Null(FiniteSums.ClosedForm(f, K, 0, N));
    }

    // Franel numbers: the recurrence of order two has no hypergeometric solution
    [Fact]
    public void SumOfCubesOfBinomialsHasNoClosedForm()
    {
        var f = Expression.Pow(Binom(N, K), 3);
        Assert.Null(FiniteSums.ClosedForm(f, K, 0, N));
        Assert.Equal(2, FiniteSums.Telescope(f, K, N)!.Order);
    }
}
