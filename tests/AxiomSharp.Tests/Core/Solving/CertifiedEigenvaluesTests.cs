using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests.Core.Solving;

public class CertifiedEigenvaluesTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly (Rational, Rational) Dirichlet = (1, 0), Neumann = (0, 1);
    private static Expression C(Rational v) => Expression.Constant(v);

    private static void Contains(EigenvalueEnclosure e, double expected, double width = 1e-7)
    {
        Assert.True(e.Lower.ToDouble() - 1e-12 * Math.Abs(expected) <= expected && expected <= e.Upper.ToDouble() + 1e-12 * Math.Abs(expected), $"{expected} is not in [{e.Lower.ToDouble():R}, {e.Upper.ToDouble():R}]");
        Assert.True(e.ErrorBound.ToDouble() < width * Math.Max(1, Math.Abs(expected)), $"error bound {e.ErrorBound.ToDouble()}");
    }

    [Fact]
    public void Constant_coefficients()
    {
        // -y'' = λy on [0, π]: n² with Dirichlet, (n - 1)² with Neumann, (n - 1/2)² with mixed conditions
        var dd = CertifiedEigenvalues.SturmLiouville(C(1), C(0), C(1), "x", C(0), Expression.Pi, Dirichlet, Dirichlet, 6);
        var nn = CertifiedEigenvalues.SturmLiouville(C(1), C(0), C(1), "x", C(0), Expression.Pi, Neumann, Neumann, 4);
        var dn = CertifiedEigenvalues.SturmLiouville(C(1), C(0), C(1), "x", C(0), Expression.Pi, Dirichlet, Neumann, 4);
        for (int n = 1; n <= 6; n++)
        {
            Contains(dd[n - 1], n * n);
        }

        for (int n = 1; n <= 4; n++) { Contains(nn[n - 1], (n - 1) * (n - 1)); Contains(dn[n - 1], (n - 0.5) * (n - 0.5)); }
        // the eigenfunction sin 2x: 1 at π/4
        Assert.All(dd[1].Eigenfunction, p => Assert.Equal(Math.Sin(2 * p.X), Math.Abs(p.Y) * Math.Sign(Math.Sin(2 * p.X) + 1e-300), 1e-6));
        // proven bounds: y(0) = 0, y'(0) = -1 gives y = -sin(2x)/2 for λ = 4, and the bounds are narrow
        var tube = dd[1].EigenfunctionBounds;
        Assert.True(tube.Length > 10);
        Assert.All(tube, p => Assert.InRange(-Math.Sin(2 * p.X) / 2, p.Lower, p.Upper));
        Assert.All(tube, p => Assert.True(p.Upper - p.Lower < 1e-6, $"{p}"));
        Assert.Equal(Math.PI, tube[^1].X, 1e-12);
    }

    [Fact]
    public void Periodic_conditions()
    {
        // -y'' = λy with period 2π: 1, cos nx and sin nx give 0, 1, 1, 4, 4, 9, 9 (double eigenvalues appear twice)
        var free = CertifiedEigenvalues.Periodic(C(1), C(0), C(1), "x", C(0), 2 * Expression.Pi, 7);
        double[] expected = [0, 1, 1, 4, 4, 9, 9];
        for (int n = 0; n < 7; n++)
        {
            Contains(free[n], expected[n], 1e-5);
        }
        // Mathieu y'' + (λ - 2 cos 2x) y = 0 with period π: the characteristic values a₀, b₂, a₂ for q = 1
        // (b₂ belongs to sin-like solutions, so it is also the second Dirichlet eigenvalue on [0, π] in Mathieu_and_Robin)
        var mathieu = CertifiedEigenvalues.Periodic(C(1), -2 * Expression.Cos(2 * x), C(1), "x", C(0), Expression.Pi, 3);
        Contains(mathieu[0], -0.4551386041);
        Contains(mathieu[1], 3.9170247730);
        Contains(mathieu[2], 4.3713009827);
        // -((2 + cos x) y')' = λy: the constant function gives λ₁ = 0, and the eigenfunction is constant
        var variable = CertifiedEigenvalues.Periodic(2 + Expression.Cos(x), C(0), C(1), "x", C(0), 2 * Expression.Pi, 2);
        Contains(variable[0], 0);
        Assert.All(variable[0].Eigenfunction, p => Assert.Equal(1, Math.Abs(p.Y), 1e-6));
        Assert.True(variable[1].Lower.ToDouble() > 0.1);
    }

    [Fact]
    public void Infinite_intervals()
    {
        // harmonic oscillator -y'' + x² y = λy on the whole line: 2n - 1 (Hermite functions)
        var oscillator = CertifiedEigenvalues.SturmLiouville(C(1), -x * x, C(1), "x", null, null, null, null, 3);
        for (int n = 1; n <= 3; n++)
        {
            Contains(oscillator[n - 1], 2 * n - 1);
        }
        // on [0, ∞) with y(0) = 0 only the odd Hermite functions remain: 3, 7
        var half = CertifiedEigenvalues.SturmLiouville(C(1), -x * x, C(1), "x", C(0), null, Dirichlet, null, 2);
        Contains(half[0], 3);
        Contains(half[1], 7);
        // -y'' + |x| y is not smooth at 0: refused
        Assert.Throws<NotSupportedException>(() => CertifiedEigenvalues.SturmLiouville(C(1), -Expression.Abs(x), C(1), "x", null, null, null, null, 1));
        // -y'' = λy on [0, ∞) has the continuous spectrum [0, ∞) and no eigenvalue below it: the list is empty
        Assert.Empty(CertifiedEigenvalues.SturmLiouville(C(1), C(0), C(1), "x", C(0), null, Dirichlet, null, 1));
    }

    [Fact]
    public void Continuous_spectrum_leaves_the_eigenvalues_below_it()
    {
        // Pöschl-Teller well -y'' - 6 sech²(x) y = λy: ℓ(ℓ + 1) = 6 gives ℓ = 2 and the bound states -ℓ² = -4 and -(ℓ - 1)² = -1;
        // the continuous spectrum is [0, ∞), so asking for three returns these two
        var well = CertifiedEigenvalues.SturmLiouville(C(1), 6 / Expression.Pow(Expression.Cosh(x), 2), C(1), "x", null, null, null, null, 3, 1e-5);
        Assert.Equal(2, well.Count);
        Contains(well[0], -4, 1e-4);
        Contains(well[1], -1, 1e-4);
    }

    [Fact]
    public void Eigenvalue_very_close_to_the_continuous_spectrum()
    {
        // Pöschl-Teller well -y'' - ν(ν + 1) sech²(x) y = λy with ν = 2.001, so ν(ν + 1) = 2.001 · 3.001 = 6.005001: the bound states are -(ν - n)² for the
        // integers n < ν, that is -2.001² = -4.004001, -1.001² = -1.002001 and -0.001² = -0.000001. The last eigenfunction behaves like e^(-0.001|x|), so cuts with
        // y = 0 or y' = 0 at |x| ≤ 64 cannot separate it from 0; the decaying solution beyond the cut finds it
        var c = new Rational(6005001, 1000000);
        var well = CertifiedEigenvalues.SturmLiouville(C(1), C(c) / Expression.Pow(Expression.Cosh(x), 2), C(1), "x", null, null, null, null, 4, 1e-9);
        Assert.Equal(3, well.Count);
        Contains(well[0], -4.004001);
        Contains(well[1], -1.002001);
        Contains(well[2], -0.000001, 1e-9);
        Assert.True(well[2].Upper < 0);

        // half line with y'(0) = 0: only the even states n = 0 and n = 2 remain
        var half = CertifiedEigenvalues.SturmLiouville(C(1), C(c) / Expression.Pow(Expression.Cosh(x), 2), C(1), "x", C(0), null, Neumann, null, 3, 1e-9);
        Assert.Equal(2, half.Count);
        Contains(half[0], -4.004001);
        Contains(half[1], -0.000001, 1e-9);
    }

    [Fact]
    public void Cauchy_Euler_equation()
    {
        // -(x² y')' = λy on [1, e]: y = sin(nπ ln x)/√x, λ = n²π² + 1/4
        var found = CertifiedEigenvalues.SturmLiouville(x * x, C(0), C(1), "x", C(1), Expression.Exp(C(1)), Dirichlet, Dirichlet, 4);
        for (int n = 1; n <= 4; n++)
        {
            Contains(found[n - 1], n * n * Math.PI * Math.PI + 0.25);
        }
        // -(x y')' = λ y/x on [1, e]: λ = n²π²
        var weighted = CertifiedEigenvalues.SturmLiouville(x, C(0), 1 / x, "x", C(1), Expression.Exp(C(1)), Dirichlet, Dirichlet, 3);
        for (int n = 1; n <= 3; n++)
        {
            Contains(weighted[n - 1], n * n * Math.PI * Math.PI);
        }
    }

    [Fact]
    public void Mathieu_and_Robin()
    {
        // -y'' + 2q cos(2x) y = λy on [0, π] with q = 1: the characteristic values b₂ₙ and b₂ₙ₊₁ of the odd Mathieu functions, b₁(1) = -0.1102488169920971
        var mathieu = CertifiedEigenvalues.SturmLiouville(C(1), -2 * Expression.Cos(2 * x), C(1), "x", C(0), Expression.Pi, Dirichlet, Dirichlet, 2);
        Contains(mathieu[0], -0.1102488169920971);
        Contains(mathieu[1], 3.9170247729984711);
        // y(0) = 0, y'(1) + y(1) = 0: tan k = -k, k₁ = 2.028757838110434; wrong-sign condition y'(1) = 2y(1): tanh s = s/2, λ = -s², s = 1.915008048154209
        Contains(CertifiedEigenvalues.SturmLiouville(C(1), C(0), C(1), "x", C(0), C(1), Dirichlet, (1, 1), 1)[0], 2.028757838110434 * 2.028757838110434);
        Contains(CertifiedEigenvalues.SturmLiouville(C(1), C(0), C(1), "x", C(0), C(1), Dirichlet, (-2, 1), 1)[0], -1.9150080481545374 * 1.9150080481545374, 1e-6);
    }

    [Fact]
    public void Harmonic_oscillator_in_a_wide_box()
    {
        // -y'' + x² y = λy on [-6, 6]: 2n - 1 up to a shift of the order e^{-36}·6^{2n}
        var found = CertifiedEigenvalues.SturmLiouville(C(1), -x * x, C(1), "x", C(-6), C(6), Dirichlet, Dirichlet, 3);
        for (int n = 1; n <= 3; n++)
        {
            Assert.Equal(2 * n - 1, found[n - 1].Eigenvalue.ToDouble(), 1e-5);
            Assert.True(found[n - 1].Upper.ToDouble() > 2 * n - 1 - 1e-9);     // the box only raises eigenvalues
        }
    }

    [Fact]
    public void Nearly_equal_eigenvalues_are_not_missed()
    {
        // a double well: pairs of close eigenvalues; the enclosures are ordered and the count is exact
        var found = CertifiedEigenvalues.SturmLiouville(C(1), -10 * Expression.Pow(x * x - 4, 2), C(1), "x", C(-4), C(4), Dirichlet, Dirichlet, 4, 1e-6);
        Assert.True(found[1].Upper >= found[0].Lower && found[2].Lower.ToDouble() > found[1].Upper.ToDouble() + 5);
    }

    [Fact]
    public void Bessel_equation()
    {
        // -(x y')' + ν²/x y = λ x y, y(1) = 0: squares of the zeros of J_ν; y'(1) = 0: squares of the zeros of J_ν'
        var j0 = CertifiedEigenvalues.SturmLiouville(x, C(0), x, "x", C(0), C(1), null, Dirichlet, 3);
        foreach (var (e, zero) in j0.Zip([2.404825557695773, 5.520078110286311, 8.653727912911012]))
        {
            Contains(e, zero * zero);
        }

        var j1 = CertifiedEigenvalues.SturmLiouville(x, -1 / x, x, "x", C(0), C(1), null, Dirichlet, 2);
        foreach (var (e, zero) in j1.Zip([3.831705970207512, 7.015586669815619]))
        {
            Contains(e, zero * zero);
        }

        Contains(CertifiedEigenvalues.SturmLiouville(x, -1 / x, x, "x", C(0), C(1), null, Neumann, 1)[0], 1.841183781340659 * 1.841183781340659);
        // ν = 1/2: J is sin(x)/√x, so λ = n²π²; in three dimensions -(x² y')' = λ x² y has the same eigenvalues
        var half = CertifiedEigenvalues.SturmLiouville(x, -1 / (4 * x), x, "x", C(0), C(1), null, Dirichlet, 2);
        var ball = CertifiedEigenvalues.SturmLiouville(x * x, C(0), x * x, "x", C(0), C(1), null, Dirichlet, 2);
        for (int n = 1; n <= 2; n++) { Contains(half[n - 1], n * n * Math.PI * Math.PI); Contains(ball[n - 1], n * n * Math.PI * Math.PI); }
        // the eigenfunction starts at 1 for ν = 0 and at 0 for ν = 1
        Assert.Equal((1, 0), (j0[0].Eigenfunction[0].Y, j1[0].Eigenfunction[0].Y));
        Assert.Equal(0, j0[1].Eigenfunction[^1].Y, 1e-6);
    }

    [Fact]
    public void Legendre_equation()
    {
        // -((1 - x²) y')' + m²/(1 - x²) y = λy on [-1, 1]: λ = l(l + 1) for l = m, m + 1, ...
        for (int m = 0; m <= 2; m++)
        {
            var found = CertifiedEigenvalues.SturmLiouville(1 - x * x, -m * m / (1 - x * x), C(1), "x", C(-1), C(1), null, null, 3);
            for (int l = m; l < m + 3; l++)
            {
                Contains(found[l - m], l * (l + 1));
            }
        }
        // P₂ = (3x² - 1)/2 has the value -1/2 at 0
        var p2 = CertifiedEigenvalues.SturmLiouville(1 - x * x, C(0), C(1), "x", C(-1), C(1), null, null, 3)[2].Eigenfunction;
        Assert.All(p2, p => Assert.Equal(Math.Abs(3 * p.X * p.X - 1) / 2, Math.Abs(p.Y), 1e-6));
    }

    [Fact]
    public void Singular_or_rough_coefficients_are_rejected()
    {
        // Bessel's equation has p = x = 0 at the left end: no condition is possible there; an irregular singular point; a condition is missing at a regular end
        Assert.Throws<NotSupportedException>(() => CertifiedEigenvalues.SturmLiouville(x, C(0), x, "x", C(0), C(1), Neumann, Dirichlet));
        Assert.Throws<NotSupportedException>(() => CertifiedEigenvalues.SturmLiouville(C(1), -1 / Expression.Pow(x, 3), C(1), "x", C(0), C(1), null, Dirichlet));
        Assert.Throws<ArgumentException>(() => CertifiedEigenvalues.SturmLiouville(C(1), C(0), C(1), "x", C(0), C(1), null, Dirichlet));
        Assert.Throws<NotSupportedException>(() => CertifiedEigenvalues.SturmLiouville(C(1), Expression.Abs(x), C(1), "x", C(-1), C(1), Dirichlet, Dirichlet));
        Assert.Throws<ArgumentException>(() => CertifiedEigenvalues.SturmLiouville(C(1), Expression.Variable("k"), C(1), "x", C(0), C(1), Dirichlet, Dirichlet));
        Assert.Throws<ArgumentException>(() => CertifiedEigenvalues.SturmLiouville(C(1), C(0), C(1), "x", C(1), C(0), Dirichlet, Dirichlet));
    }
}
