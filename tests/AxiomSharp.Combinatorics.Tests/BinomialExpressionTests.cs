using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

public class BinomialExpressionTests
{
    private static readonly VariableExpression K = Expression.Variable("k");
    private static readonly VariableExpression N = Expression.Variable("n");

    [Fact]
    public void Constants_give_the_number()
    {
        // C(5,2) = 10; C(1/2,2) = (1/2)(-1/2)/2 = -1/8; C(-3,2) = (-3)(-4)/2 = 6; C(5,7) = C(5,-1) = 0
        Assert.Equal(Expression.Constant(10), Expression.Binomial(5, 2));
        Assert.Equal(Expression.Constant(-1.Over(8)), Expression.Binomial(1.Over(2), 2));
        Assert.Equal(Expression.Constant(6), Expression.Binomial(-3, 2));
        Assert.Equal(Expression.Constant(0), Expression.Binomial(5, 7));
        Assert.Equal(Expression.Constant(0), Expression.Binomial(5, -1));
        // symmetry keeps a large lower argument cheap: C(100000, 99999) = 100000
        Assert.Equal(Expression.Constant(100000), Expression.Binomial(100000, 99999));
    }

    [Fact]
    public void A_constant_lower_argument_is_a_polynomial()
    {
        var f = Expression.Binomial(N, 3);
        // (7/2)(5/2)(3/2)/6 = 35/16
        Assert.Equal(35.Over(16), f.Evaluate(N.Is(7.Over(2))));
        Assert.Equal(Rational.Zero, f.Evaluate(N.Is(2)));
    }

    [Fact]
    public void A_symbolic_lower_argument_is_a_factorial_quotient()
    {
        var f = Expression.Binomial(N, K);
        Assert.Equal(20, f.Evaluate(N.Is(6), K.Is(3)));   // C(6,3) = 20
        // outside 0 <= k <= n the quotient is refused, not guessed
        Assert.ThrowsAny<Exception>(() => f.Evaluate(N.Is(2), K.Is(5)));
    }

    [Fact]
    public void Arguments_without_a_value_are_refused()
    {
        Assert.Throws<ArgumentException>(() => Expression.Binomial(N, 1.Over(2)));
        Assert.Throws<NotSupportedException>(() => Expression.Binomial(-2, K));
        Assert.Throws<ArgumentOutOfRangeException>(() => Expression.Binomial(1.Over(2), 20000));
    }

    [Fact]
    public void Sums_and_products_accept_it()
    {
        // sum_k C(n,k) = 2^n
        var sum = FiniteSums.ClosedForm(Expression.Binomial(N, K), K, 0, N);
        Assert.Equal(64, sum!.Value.Evaluate(N.Is(6)));

        // sum_{k<=n} C(k,2) = C(n+1,3), so 35 at n = 6
        var hockey = FiniteSums.ClosedForm(Expression.Binomial(K, 2), K, 0, N);
        Assert.Equal(35, hockey!.Value.Evaluate(N.Is(6)));

        // sum_k C(n,k)^2 = C(2n,n) has a recurrence of order one: (n+1) S(n+1) = (4n+2) S(n)
        var telescoped = FiniteSums.Telescope(Expression.Pow(Expression.Binomial(N, K), 2), K, N);
        Assert.NotNull(telescoped);
        Assert.Equal(1, telescoped.Order);

        // prod_{k=2}^{4} C(k,2) = 1 * 3 * 6 = 18
        var product = FiniteProducts.ClosedForm(Expression.Binomial(K, 2), K, 2, N);
        Assert.Equal(18, product!.Value.Evaluate(N.Is(4)));
    }
}
