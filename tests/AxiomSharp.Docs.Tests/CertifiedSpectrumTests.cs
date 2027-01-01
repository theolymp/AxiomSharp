using AxiomSharp.Core.Expressions;
using AxiomSharp.FunctionalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>Certified eigenvalue enclosures of integral operators (IntegralOperator.CertifiedSpectrum); reference values derived in the comments.</summary>
public class CertifiedSpectrumTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    [Fact]
    public void Min_kernel_encloses_the_Brownian_motion_eigenvalues()
    {
        // K = min(x, y) on [0, 1] is the Green's function of -u'' = f, u(0) = 0, u'(1) = 0: eigenfunctions sin((k - 1/2) pi x),
        // eigenvalues 1/((k - 1/2)^2 pi^2), all positive
        var min = (X + Y - Expression.Abs(X - Y)) / 2;
        var s = new IntegralOperator(min, 0, 1).CertifiedSpectrum(degree: 10);
        Assert.Equal(SpectralMethod.L2Projection, s.Method);
        Assert.True(s.IsSymmetric);
        Assert.True(s.Eigenvalues.Length >= 3, $"{s.Eigenvalues.Length} certified");
        Assert.All(s.Eigenvalues, e => Assert.True(e.Lower > 0));
        var pi = RationalMath.Pi(40);
        for (int k = 1; k <= s.Eigenvalues.Length; k++)
        {
            var exact = 1 / ((k - new Rational(1, 2)) * (k - new Rational(1, 2)) * pi * pi);
            Assert.True(s.Eigenvalues[k - 1].Contains(exact), $"k = {k}: {exact.ToDouble()} not in {s.Eigenvalues[k - 1]}");
        }
        // the next eigenvalue is inside [-R, R]
        var next = 1 / ((s.Eigenvalues.Length + new Rational(1, 2)) * (s.Eigenvalues.Length + new Rational(1, 2)) * pi * pi);
        Assert.True(next <= s.RemainingBound);
        Assert.True(s.OperatorNorm.Contains(4 / (pi * pi)));
        Assert.True(s.ErrorBound < new Rational(1, 200));
    }

    [Fact]
    public void Exponential_product_kernel_agrees_with_Nystrom()
    {
        // K = e^{xy} on [0, 1] (symmetric, positive definite); the Nyström values with 16 Gauss nodes are accurate to ~1e-20,
        // an independent computation that must fall into the certified intervals
        var t = new IntegralOperator(Expression.Exp(X * Y), 0, 1);
        var s = t.CertifiedSpectrum(degree: 16);
        Assert.Equal(SpectralMethod.Taylor, s.Method);
        Assert.True(s.IsSymmetric);
        Assert.True(s.ErrorBound < new Rational(1, 10_000_000), $"eps = {s.ErrorBound.ToDouble()}");
        Assert.True(s.Eigenvalues.Length >= 5, $"{s.Eigenvalues.Length} certified");
        var nystrom = t.Nystrom(16);
        for (int k = 0; k < s.Eigenvalues.Length; k++)
        {
            Assert.True(s.Eigenvalues[k].Contains(nystrom.Eigenvalues[k]), $"k = {k}: {nystrom.Eigenvalues[k].ToDouble()} not in {s.Eigenvalues[k]}");
        }

        Assert.True(s.Eigenvalues[0].Width < new Rational(1, 1_000_000));
        Assert.True(s.OperatorNorm.Contains(nystrom.OperatorNorm));
    }

    [Fact]
    public void Rank_one_kernel_has_one_certified_eigenvalue_and_a_small_rest()
    {
        // K = e^{x+y} = e^x e^y: the only non-zero eigenvalue is ||e^x||^2 = (e^2 - 1)/2
        var s = new IntegralOperator(Expression.Exp(X + Y), 0, 1).CertifiedSpectrum();
        var exact = (RationalMath.Exp(2, 40) - 1) / 2;
        Assert.Single(s.Eigenvalues);
        Assert.True(s.Eigenvalues[0].Contains(exact));
        Assert.True(s.RemainingBound < new Rational(1, 100_000));
    }

    [Fact]
    public void Non_symmetric_kernel_certifies_singular_values_only()
    {
        // K = e^{x - 2y} = e^x e^{-2y} has rank one: s_1 = ||e^x|| ||e^{-2y}|| = sqrt((e^2 - 1)/2 * (1 - e^{-4})/4)
        var s = new IntegralOperator(Expression.Exp(X - 2 * Y), 0, 1).CertifiedSpectrum();
        Assert.False(s.IsSymmetric);
        Assert.Empty(s.Eigenvalues);
        var e2 = RationalMath.Exp(2, 40);
        var em4 = RationalMath.Exp(-4, 40);
        var s1 = RationalMath.Sqrt((e2 - 1) / 2 * (1 - em4) / 4, 40);
        Assert.True(s.OperatorNorm.Contains(s1), $"{s1.ToDouble()} not in {s.OperatorNorm}");
        Assert.Single(s.SingularValues);
        Assert.Equal(s.OperatorNorm.Upper, s.RemainingBound);
    }

    [Fact]
    public void Polynomial_kernel_is_enclosed_without_error_term()
    {
        // K = 1 + xy on [0, 1]: eigenvalues (4 -+ sqrt 13)/6
        var s = new IntegralOperator(1 + X * Y, 0, 1).CertifiedSpectrum();
        Assert.Equal(SpectralMethod.Exact, s.Method);
        Assert.Equal(Rational.Zero, s.ErrorBound);
        var r13 = RationalMath.Sqrt(13, 40);
        Assert.Equal(2, s.Eigenvalues.Length);
        Assert.True(s.Eigenvalues[0].Contains((4 + r13) / 6));
        Assert.True(s.Eigenvalues[1].Contains((4 - r13) / 6));
        Assert.True(s.Eigenvalues[1].Width < new Rational(1, 1_000_000_000));
    }

    [Fact]
    public void Indefinite_kernel_has_negative_eigenvalues()
    {
        // K = x + y on [0, 1]: A = [[0, 1], [1, 0]], M = [[1, 1/2], [1/2, 1/3]], AM = [[1/2, 1/3], [1, 1/2]],
        // eigenvalues 1/2 -+ 1/sqrt 3 (one positive, one negative)
        var s = new IntegralOperator(X + Y, 0, 1).CertifiedSpectrum();
        var r3 = 1 / RationalMath.Sqrt(3, 40);
        Assert.Equal(2, s.Eigenvalues.Length);
        Assert.True(s.Eigenvalues[0].Contains(new Rational(1, 2) + r3));
        Assert.True(s.Eigenvalues[1].Contains(new Rational(1, 2) - r3));
        Assert.True(s.Eigenvalues[1].Upper < 0);
    }

    [Fact]
    public void Cosine_kernel_with_trigonometric_interval_bounds()
    {
        // K = cos(x - y) on [-1, 1] = cos x cos y + sin x sin y: rank two, eigenvalues ||cos||^2 = 1 + sin(2)/2 and ||sin||^2 = 1 - sin(2)/2
        // (cos and sin are orthogonal on the symmetric interval)
        var s = new IntegralOperator(Expression.Cos(X - Y), -1, 1).CertifiedSpectrum(degree: 16);
        var half = RationalMath.Sin(2, 40) / 2;
        Assert.True(s.IsSymmetric);
        Assert.Equal(2, s.Eigenvalues.Length);
        Assert.True(s.Eigenvalues[0].Contains(1 + half));
        Assert.True(s.Eigenvalues[1].Contains(1 - half));
    }

    [Fact]
    public void Gaussian_kernel_is_recognised_as_symmetric()
    {
        // K = e^{-(x - y)^2} = K(y, x); the largest eigenvalue must contain the Nystrom value (independent computation)
        var t = new IntegralOperator(Expression.Exp(-(X - Y) * (X - Y)), 0, 1);
        var s = t.CertifiedSpectrum();
        Assert.True(s.IsSymmetric);
        Assert.NotEmpty(s.Eigenvalues);
        Assert.True(s.Eigenvalues[0].Contains(t.Nystrom(16).Eigenvalues[0]));
    }

    [Fact]
    public void Unsupported_kernels_throw()
    {
        // 1/(x - y + 1/2) vanishes in the denominator on the square: no interval bound
        Assert.Throws<NotSupportedException>(() => new IntegralOperator(1 / (X - Y + new Rational(1, 2)), 0, 1).CertifiedSpectrum(degree: 4));
    }

    [Fact]
    public void Reports_the_steps()
    {
        var solution = Steps.Capture(() => new IntegralOperator(Expression.Exp(X + Y), 0, 1).CertifiedSpectrum(degree: 8));
        Assert.Contains(solution.Steps, s => s.Rule == "Taylor remainder");
    }
}
