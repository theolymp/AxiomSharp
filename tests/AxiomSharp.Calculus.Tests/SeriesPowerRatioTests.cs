using AxiomSharp.Core.Expressions;
using Xunit;
using static AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Ratio test for terms with a power whose base and exponent both contain n (n^n, (3n)^n).</summary>
public class SeriesPowerRatioTests
{
    private static Expression Fact(Expression e) => Function("factorial", e);

    [Fact]
    public void Factorial_over_n_to_the_n_converges()
    {
        var n = Variable("n");
        // a(n+1)/a(n) = (n+1) n^n / (n+1)^(n+1) = (n/(n+1))^n -> 1/e < 1.
        Assert.Equal(Convergence.Convergent, SeriesAnalysis.Test(Fact(n) / Pow(n, n), n).Convergence);
    }

    [Fact]
    public void The_constant_factor_decides_against_one_over_e()
    {
        var n = Variable("n");
        // ratio -> c/e: 2/e < 1 converges, 3/e > 1 diverges.
        Assert.Equal(Convergence.Convergent, SeriesAnalysis.Test(Pow(2, n) * Fact(n) / Pow(n, n), n).Convergence);
        Assert.Equal(Convergence.Divergent, SeriesAnalysis.Test(Pow(3, n) * Fact(n) / Pow(n, n), n).Convergence);
    }

    [Fact]
    public void Reciprocal_and_scaled_bases()
    {
        var n = Variable("n");
        // n^n/n!: ratio -> e > 1. n!/(3n)^n: ratio = (n+1)/(3(n+1)) * (n/(n+1))^n -> 1/(3e) < 1.
        Assert.Equal(Convergence.Divergent, SeriesAnalysis.Test(Pow(n, n) / Fact(n), n).Convergence);
        Assert.Equal(Convergence.Convergent, SeriesAnalysis.Test(Fact(n) / Pow(3 * n, n), n).Convergence);
    }

    [Fact]
    public void Growth_test_decides_double_factorial_over_n_to_the_2n()
    {
        var n = Variable("n");
        // ln((2n)!) = 2n ln(2n) - 2n + O(ln n), ln(n^(2n)) = 2n ln n: A = 0, B = 2 ln 2 - 2 < 0, so a_n decays geometrically.
        var r = SeriesAnalysis.Test(Fact(2 * n) / Pow(n, 2 * n), n);
        Assert.Equal(Convergence.Convergent, r.Convergence);
    }

    [Fact]
    public void Growth_test_decides_squared_factorial_over_double_factorial()
    {
        var n = Variable("n");
        // (n!)^2/(2n)!: A = 2 - 2 = 0, B = -2 - (2 ln 2 - 2) = -2 ln 2 < 0: converges (it behaves like 4^-n sqrt(pi n)).
        Assert.Equal(Convergence.Convergent, SeriesAnalysis.Test(Pow(Fact(n), 2) / Fact(2 * n), n).Convergence);
    }

    [Fact]
    public void Growth_test_decides_central_binomial_inverse_times_four_to_the_n()
    {
        var n = Variable("n");
        // 4^n (n!)^2/(2n)! ~ sqrt(pi n): A = 0, B = 2 ln 2 - 2 ln 2 = 0, C = 1/2 >= -1: diverges.
        var r = SeriesAnalysis.Test(Pow(4, n) * Pow(Fact(n), 2) / Fact(2 * n), n);
        Assert.Equal(Convergence.Divergent, r.Convergence);
    }
}
