using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Limits with factorials: growth orders from Stirling's formula, ln n! ~ n ln n - n + (ln n)/2 + (ln 2pi)/2.</summary>
public class LimitGrowthTests
{
    private static readonly Expression n = Expression.Variable("n");
    private static Expression Fact(Expression e) => Expression.Function("factorial", e);
    private static LimitValue Inf(Expression f) => Limits.LimitAtInfinity(f, "n");

    [Fact]
    public void Factorial_over_exponential_diverges()
    {
        // ln(n!/2^n) ~ n ln n - n - n ln 2 -> +inf: the n ln n term beats any linear term
        var r = Inf(Fact(n) / Expression.Pow(2, n));
        Assert.True(r.Exists);
        Assert.Equal(1, r.Infinity);
    }

    [Fact]
    public void Exponential_over_factorial_vanishes()
    {
        // the reciprocal of the previous limit
        var r = Inf(Expression.Pow(2, n) / Fact(n));
        Assert.True(r.IsExact);
        Assert.Equal(Rational.Zero, r.Value);
    }

    [Fact]
    public void Factorial_over_n_to_the_n_is_exactly_zero()
    {
        // ln(n!/n^n) ~ -n + (ln n)/2 + ... -> -inf (the linear term -n wins over the logarithm)
        var r = Inf(Fact(n) / Expression.Pow(n, n));
        Assert.True(r.IsExact);
        Assert.Equal(Rational.Zero, r.Value);
    }

    [Fact]
    public void Factorial_over_n_to_the_n_times_e_to_the_minus_n_grows_like_sqrt_n()
    {
        // n!/(n^n e^-n) ~ sqrt(2 pi n) -> +inf
        var r = Inf(Fact(n) / (Expression.Pow(n, n) * Expression.Exp(-n)));
        Assert.Equal(1, r.Infinity);
    }

    [Fact]
    public void Stirling_ratio_with_the_square_root_has_the_limit_sqrt_2_pi()
    {
        // n! e^n / (n^n sqrt n) -> sqrt(2 pi) = 2.5066282746...
        var r = Inf(Fact(n) * Expression.Exp(n) / (Expression.Pow(n, n) * Expression.Sqrt(n)));
        Assert.True(r.IsFinite);
        Assert.True(Rational.Abs(r.Value!.Value - new Rational(25066282746, 10_000_000_000)) < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void Shifted_arguments_and_double_factorials_are_compared()
    {
        // (n+1)!/n! = n + 1 -> inf
        Assert.Equal(1, Inf(Fact(n + 1) / Fact(n)).Infinity);
        // (2n)!/(n!)^2 ~ 4^n / sqrt(pi n) -> inf
        Assert.Equal(1, Inf(Fact(2 * n) / Expression.Pow(Fact(n), 2)).Infinity);
        // (2n)!/n^(2n) ~ sqrt(4 pi n) (2/e)^(2n): the n ln n terms cancel, leaving (2 ln 2 - 2) n -> -inf, so the limit is 0
        Assert.Equal(Rational.Zero, Inf(Fact(2 * n) / Expression.Pow(n, 2 * n)).Value);
    }
}
