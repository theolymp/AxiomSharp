using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumericalAnalysis.Tests;

/// <summary>Monte Carlo and quasi-Monte Carlo integration over boxes.</summary>
public class BoxIntegrationTests
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression Y = Expression.Variable("y");

    [Fact]
    public void MonteCarlo_box_reports_the_standard_error()
    {
        // ∫∫ xy over the unit square = 1/4; variance of xy = 1/9 - 1/16 = 7/144, so σ/√10000 = 0.0022
        var r = NumericalIntegration.MonteCarloIntegration(p => p[0] * p[1], [0, 0], [1, 1], 10000, seed: 3);

        Assert.InRange(r.Error.ToDouble(), 0.0020, 0.0024);
        Assert.True(Math.Abs(r.Value.ToDouble() - 0.25) < 5 * r.Error.ToDouble());
        Assert.Equal(10000, r.FunctionEvaluations);
    }

    [Fact]
    public void QuasiMonteCarlo_beats_the_plain_method_and_is_reproducible()
    {
        // ∫₀¹∫₀² (x² + y) dy dx = 2/3 + 2 = 8/3
        var a = NumericalIntegration.QuasiMonteCarloIntegration(X * X + Y, [X, Y], [0, 0], [1, 2]);
        var b = NumericalIntegration.QuasiMonteCarloIntegration(X * X + Y, [X, Y], [0, 0], [1, 2]);
        var plain = NumericalIntegration.MonteCarloIntegration(X * X + Y, [X, Y], [0, 0], [1, 2], a.FunctionEvaluations, seed: 1);

        Assert.Equal(a.Value, b.Value);
        Assert.Equal(1024 * 8, a.FunctionEvaluations);
        Assert.True(Rational.Abs(a.Value - new Rational(8, 3)) < new Rational(1, 1000));
        Assert.True(a.Error < plain.Error);
    }

    [Fact]
    public void QuasiMonteCarlo_of_a_quotient_stays_bounded_and_accurate()
    {
        // ∫∫∫ 1/(1 + x) over [0,1]³ = ln 2; the running sum is rounded, so the fractions do not grow without bound
        var r = NumericalIntegration.QuasiMonteCarloIntegration(p => 1 / (1 + p[0]), [0, 0, 0], [1, 1, 1], points: 512);

        Assert.True(Rational.Abs(r.Value - RationalMath.Ln(2, 30)) < new Rational(1, 1000));
        Assert.True(r.Value.Denominator.GetBitLength() <= 200);
    }

    [Fact]
    public void Halton_points_in_many_dimensions()
    {
        // the sum of 12 (x_k - 1/2)(x_{k+1} - 1/2) over 39 neighbouring pairs has the integral 0 and the variance 39, so 2048 random points have the standard error 0.138.
        // Without the permutations of the digits the large bases are correlated and the error is about 0.8
        int n = 40;
        Rational[] zero = new Rational[n], one = [.. Enumerable.Repeat(Rational.One, n)];
        var r = NumericalIntegration.QuasiMonteCarloIntegration(
            p => Enumerable.Range(0, n - 1).Aggregate(Rational.Zero, (s, k) => s + 12 * (p[k] - new Rational(1, 2)) * (p[k + 1] - new Rational(1, 2))), zero, one, points: 256);
        Assert.True(Rational.Abs(r.Value) < new Rational(3, 10));
        Assert.True(r.Error < new Rational(3, 10));
    }

    [Fact]
    public void The_box_is_checked()
    {
        Assert.Throws<ArgumentException>(() => NumericalIntegration.MonteCarloIntegration(p => p[0], [0], [1, 1]));
        Assert.Throws<ArgumentException>(() => NumericalIntegration.MonteCarloIntegration(X * Y, [X], [0, 0], [1, 1]));
    }
}
