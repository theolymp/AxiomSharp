using Xunit;
using AF = AxiomSharp.AdvancedFunctions.SpecialFunctions;
using Complex = System.Numerics.Complex;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Analytic continuation of 2F1 and the convergence of 1F1. Reference values are closed forms:
/// 2F1(1,1;2;z) = -ln(1-z)/z, 2F1(a,b;b;z) = (1-z)^(-a), 2F1(1/2,1/2;3/2;z^2) = arcsin(z)/z,
/// 2F1(-n,n;1/2;(1-x)/2) = T_n(x), K(k) = (pi/2) 2F1(1/2,1/2;1;k^2), 1F1(a;a;z) = e^z.
/// </summary>
public class HypergeometricContinuationTests
{
    private static void Close(Complex expected, Complex actual, double relative)
    {
        double scale = Math.Max(1, expected.Magnitude);
        Assert.True((expected - actual).Magnitude <= relative * scale, $"Expected {expected} Actual {actual}");
    }

    private static Complex MinusLogOneMinusZOverZ(Complex z) => -Complex.Log(1 - z) / z;

    [Theory]
    [InlineData(0.5, 0.0)]
    [InlineData(-0.8, 0.0)]
    [InlineData(-5.0, 0.0)]
    [InlineData(-100.0, 0.0)]
    [InlineData(0.97, 0.0)]
    [InlineData(0.0, 2.0)]
    [InlineData(1.5, 1.5)]
    [InlineData(-3.0, -4.0)]
    [InlineData(0.9, 0.3)]
    public void Log_identity_fully_degenerate_parameters(double re, double im)
    {
        // a = b = 1, c = 2: c - a - b = 0 and a - b = 0 are both integers (all four Gamma-factor transformations degenerate)
        var z = new Complex(re, im);
        Close(MinusLogOneMinusZOverZ(z), AF.GaussHypergeometric2F1(1, 1, 2, z), 1e-12);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(-1.0)]
    public void Points_exp_plus_minus_i_pi_over_3(double sign)
    {
        // z = e^{±iπ/3}: every transformation has |w| = 1; the value comes from continuation along the differential equation.
        // 1 - z = e^{∓iπ/3}, so -ln(1 - z)/z = (±iπ/3) e^{∓iπ/3} (degenerate parameters a = b = 1, c = 2)
        var z = Complex.FromPolarCoordinates(1, sign * Math.PI / 3);
        var expected = new Complex(0, sign * Math.PI / 3) * Complex.FromPolarCoordinates(1, -sign * Math.PI / 3);
        Close(expected, AF.GaussHypergeometric2F1(1, 1, 2, z), 1e-13);
        // generic parameters: 2F1(a, b; b; z) = (1 - z)^(-a) = e^{±iπ a/3} with a = 1/3
        Close(Complex.FromPolarCoordinates(1, sign * Math.PI / 9), AF.GaussHypergeometric2F1(1.0 / 3, 0.4, 0.4, z), 1e-13);
        // arcsin(x)/x = 2F1(1/2, 1/2; 3/2; x^2) with x^2 = e^{iπ/3}, x = e^{iπ/6}
        var x = Complex.FromPolarCoordinates(1, sign * Math.PI / 6);
        Close(Complex.Asin(x) / x, AF.GaussHypergeometric2F1(0.5, 0.5, 1.5, z), 1e-13);
    }

    [Theory]
    [InlineData(0.97, 0.0)]
    [InlineData(1.05, 0.5)]
    [InlineData(4.0, 0.0)]
    [InlineData(0.6, -0.9)]
    public void Logarithmic_case_c_minus_a_minus_b_integer(double re, double im)
    {
        // 2F1(1, 1; 2; z) = -ln(1 - z)/z has c - a - b = 0 and a - b = 0: every Gamma-factor transformation is degenerate
        // (formerly a numerical limit with about ten digits); on the cut z > 1 the value is the limit from below
        var z = new Complex(re, im);
        var oneMinusZ = im == 0 ? new Complex(1 - re, 0) : 1 - z;
        Close(-Complex.Log(oneMinusZ) / z, AF.GaussHypergeometric2F1(1, 1, 2, z), 1e-12);
        // and the arcsine identity, c - a - b = 1/2, a - b = 0 (degenerate in the 1/z maps)
        if (im != 0)
        {
            Close(Complex.Asin(Complex.Sqrt(z)) / Complex.Sqrt(z), AF.GaussHypergeometric2F1(0.5, 0.5, 1.5, z), 1e-12);
        }
    }

    [Fact]
    public void Branch_cut_is_the_limit_from_below()
    {
        // z = 2 on the cut: -ln(1 - z)/z with 1 - z = -1 + i0 gives -i pi / 2
        Close(new Complex(0, -Math.PI / 2), AF.GaussHypergeometric2F1(1, 1, 2, 2), 1e-9);
        // and agrees with a point just below the cut
        Close(AF.GaussHypergeometric2F1(1, 1, 2, new Complex(3, -1e-9)), AF.GaussHypergeometric2F1(1, 1, 2, 3), 1e-7);
    }

    [Theory]
    [InlineData(-7.0, 0.0)]
    [InlineData(0.97, 0.0)]
    [InlineData(5.0, 0.0)]
    [InlineData(1.2, -0.1)]
    [InlineData(0.5, 0.85)]      // near exp(i pi/3), every |w| is close to 1
    [InlineData(-0.4, 3.0)]
    [InlineData(30.0, 30.0)]
    public void Binomial_identity_generic_parameters(double re, double im)
    {
        // 2F1(a, b; b; z) = (1 - z)^(-a) with a = 1/3, b = 2/5: no degeneracy (c - a - b = -1/3, a - b = -1/15)
        var z = new Complex(re, im);
        // on the cut (real z > 1) the value is the limit from below: 1 - z = (1 - re) + i0 with argument +pi
        var oneMinusZ = im == 0 ? new Complex(1 - re, 0) : 1 - z;
        var expected = Complex.Pow(oneMinusZ, -1.0 / 3);
        Close(expected, AF.GaussHypergeometric2F1(1.0 / 3, 0.4, 0.4, z), 1e-12);
    }

    [Theory]
    [InlineData(0.9)]
    [InlineData(0.999)]
    public void Arcsine_identity(double x)
    {
        // 2F1(1/2, 1/2; 3/2; x^2) = arcsin(x)/x; for -x^2 it is arsinh(x)/x
        Close(Math.Asin(x) / x, AF.GaussHypergeometric2F1(0.5, 0.5, 1.5, x * x), 1e-12);
        double y = 3 * x;
        Close(Math.Asinh(y) / y, AF.GaussHypergeometric2F1(0.5, 0.5, 1.5, -y * y), 1e-12);
    }

    [Fact]
    public void Elliptic_integral_near_k_equal_one()
    {
        // K(k) = (pi/2) 2F1(1/2, 1/2; 1; k^2) (c - a - b = 0: degenerate in 1 - z); independent: arithmetic-geometric mean
        foreach (var k in new[] { 0.9, 0.99, 0.999 })
        {
            Close(AF.EllipticK(k), Math.PI / 2 * AF.GaussHypergeometric2F1(0.5, 0.5, 1, k * k).Real, 1e-9);
        }
    }

    [Fact]
    public void Polynomial_case_and_gauss_theorem()
    {
        // Chebyshev: T_3(x) = 2F1(-3, 3; 1/2; (1 - x)/2); x = -7 gives z = 4 and T_3(-7) = 4(-343) + 21 = -1351
        Close(-1351, AF.GaussHypergeometric2F1(-3, 3, 0.5, 4), 1e-13);
        // c = -5 is allowed when the polynomial (a = -2) ends first: 1 + (-2)(1)z/(-5) + (-2)(-1)(1)(2) z^2 / ((-5)(-4) 2) = 1 + 2z/5 + z^2/10
        Close(1 + 2.0 * 3 / 5 + 9.0 / 10, AF.GaussHypergeometric2F1(-2, 1, -5, 3), 1e-13);
        Assert.Throws<ArgumentException>(() => AF.GaussHypergeometric2F1(1, 1, -2, 0.5));

        // Gauss: 2F1(1/2, 1/3; 2; 1) = Gamma(2) Gamma(7/6) / (Gamma(3/2) Gamma(5/3))
        double expected = AF.Gamma(7.0 / 6) / (AF.Gamma(1.5) * AF.Gamma(5.0 / 3));
        Close(expected, AF.GaussHypergeometric2F1(0.5, 1.0 / 3, 2, 1), 1e-13);
        Assert.Throws<ArgumentException>(() => AF.GaussHypergeometric2F1(1, 1, 2, 1));   // -ln(0): divergent
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(-30.0)]
    [InlineData(80.0)]
    [InlineData(-200.0)]
    public void Kummer_function_converges_for_large_arguments(double x)
    {
        // 1F1(a; a; x) = e^x (a = 2.5, not an integer: no shortcut)
        Assert.True(Math.Abs(AF.ConfluentHypergeometric1F1(2.5, 2.5, x).Real / Math.Exp(x) - 1) < 1e-12);
        // 1F1(1; 2; x) = (e^x - 1)/x: for x = -200 the plain series would cancel catastrophically
        double expected = double.ExpM1(x) / x;
        Assert.True(Math.Abs(AF.ConfluentHypergeometric1F1(1, 2, x).Real / expected - 1) < 1e-12);
    }

    [Fact]
    public void Real_gamma_of_negative_non_integers()
    {
        // Gamma(x) = Gamma(x + 1)/x: Gamma(-1/2) = Gamma(1/2)/(-1/2) = -2 sqrt(pi), Gamma(-3/2) = Gamma(-1/2)/(-3/2) = 4 sqrt(pi)/3
        Assert.Equal(-2 * Math.Sqrt(Math.PI), AF.Gamma(-0.5), 1e-13);
        Assert.Equal(4 * Math.Sqrt(Math.PI) / 3, AF.Gamma(-1.5), 1e-13);
        Assert.Throws<ArgumentException>(() => AF.Gamma(0.0));
        Assert.Throws<ArgumentException>(() => AF.Gamma(-3.0));
    }
}
