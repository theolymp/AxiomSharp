using AxiomSharp.AdvancedFunctions;
using Xunit;
using AF = AxiomSharp.AdvancedFunctions.SpecialFunctions;
using Complex = System.Numerics.Complex;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Bessel functions of complex order and argument. References: the closed forms of half-integer order
/// ($J_{1/2}(z) = \sqrt{2/\pi}\,z^{-1/2}\sin z$ etc., valid on the principal branch everywhere), an independent
/// double-precision evaluation of the defining series, Wronskians and recurrences, and the real-valued functions.
/// </summary>
public class ComplexBesselTests
{
    private static void Close(Complex expected, Complex actual, double relative = 1e-13)
    {
        double error = (expected - actual).Magnitude;
        Assert.True(error <= relative * Math.Max(expected.Magnitude, 1e-300),
            $"Expected {expected}, Actual {actual}, error {error:E2}");
    }

    public static TheoryData<double, double> Arguments => new()
    {
        { 1.5, 0.7 }, { -2, 1 }, { -2, -1 }, { 0.3, -4 }, { 0, 5 }, { 40, 3 }, { -35, -2 }, { -3, 50 },
    };

    [Theory]
    [MemberData(nameof(Arguments))]
    public void HalfIntegerOrdersMatchClosedForms(double re, double im)
    {
        var z = new Complex(re, im);
        var c = Math.Sqrt(2 / Math.PI) * Complex.Pow(z, -0.5);       // √(2/π) z^{-1/2}
        var i = Complex.ImaginaryOne;
        Close(c * Complex.Sin(z), AF.BesselJ(new Complex(0.5, 0), z));
        Close(c * Complex.Cos(z), AF.BesselJ(new Complex(-0.5, 0), z));
        Close(-c * Complex.Cos(z), AF.BesselY(new Complex(0.5, 0), z));
        Close(c * Complex.Sinh(z), AF.BesselI(new Complex(0.5, 0), z));
        Close(Math.PI / 2 * c * Complex.Exp(-z), AF.BesselK(new Complex(0.5, 0), z));     // √(π/2) z^{-1/2} e^{-z}
        Close(-i * c * Complex.Exp(i * z), AF.HankelH1(new Complex(0.5, 0), z));
        Close(i * c * Complex.Exp(-i * z), AF.HankelH2(new Complex(0.5, 0), z));
        // J_{3/2}(z) = √(2/π) z^{-1/2} (sin z / z - cos z)
        Close(c * (Complex.Sin(z) / z - Complex.Cos(z)), AF.BesselJ(new Complex(1.5, 0), z), 1e-12);
    }

    [Fact]
    public void ComplexOrderMatchesDirectSeries()
    {
        // independent evaluation: (z/2)^ν Σ_k (-z²/4)^k / (k! Γ(ν+k+1)) in double with the Lanczos gamma function
        foreach (var (nu, z) in new[]
                 {
                     (new Complex(0.3, 0.7), new Complex(1.5, -0.5)),
                     (new Complex(-1.4, 0.2), new Complex(-0.8, 1.1)),
                     (new Complex(2.5, -1), new Complex(0.4, 0.3)),
                 })
        {
            Complex j = 0, i = 0, q = -z * z / 4, power = 1;
            double factorial = 1;
            for (int k = 0; k < 40; k++)
            {
                if (k > 0) { power *= q; factorial *= k; }
                var t = power / (factorial * AF.Gamma(nu + k + 1));
                j += t;
                i += (k % 2 == 0 ? 1 : -1) * t;
            }
            var pre = Complex.Pow(z / 2, nu);
            Close(pre * j, AF.BesselJ(nu, z), 1e-12);
            Close(pre * i, AF.BesselI(nu, z), 1e-12);
        }
    }

    public static TheoryData<double, double, double, double> OrdersAndArguments => new()
    {
        { 0.3, 0.7, 1.5, -0.5 },
        { 2.25, -0.4, -3, 2 },
        { 0.6, 0.1, 45, 2 },       // Hankel's expansion (larger Im z: the double products would cancel)
        { 1, 0, 2, 3 },            // integer order: logarithmic series
        { -2, 0, -1.5, -0.5 },     // negative integer order, Re z < 0
        { 3, 0, 12, -1 },
    };

    [Theory]
    [MemberData(nameof(OrdersAndArguments))]
    public void WronskiansHold(double nuRe, double nuIm, double re, double im)
    {
        var nu = new Complex(nuRe, nuIm);
        var z = new Complex(re, im);
        // J_{ν+1} Y_ν - J_ν Y_{ν+1} = 2/(πz)
        var w1 = AF.BesselJ(nu + 1, z) * AF.BesselY(nu, z) - AF.BesselJ(nu, z) * AF.BesselY(nu + 1, z);
        Close(2 / (Math.PI * z), w1, 1e-11);
        // I_ν K_{ν+1} + I_{ν+1} K_ν = 1/z
        var w2 = AF.BesselI(nu, z) * AF.BesselK(nu + 1, z) + AF.BesselI(nu + 1, z) * AF.BesselK(nu, z);
        Close(1 / z, w2, 1e-11);
        // H = J ± iY
        var i = Complex.ImaginaryOne;
        var j = AF.BesselJ(nu, z);
        var y = AF.BesselY(nu, z);
        double scale = Math.Max(j.Magnitude, y.Magnitude);
        Assert.True((AF.HankelH1(nu, z) - (j + i * y)).Magnitude < 1e-13 * scale);
        Assert.True((AF.HankelH2(nu, z) - (j - i * y)).Magnitude < 1e-13 * scale);
    }

    [Fact]
    public void RecurrenceInTheOrder()
    {
        // J_{ν-1} + J_{ν+1} = (2ν/z) J_ν and I_{ν-1} - I_{ν+1} = (2ν/z) I_ν, also with Hankel's expansion (z = 50 + 5i)
        foreach (var (nu, z) in new[] { (new Complex(0.3, 0.2), new Complex(50, 5)), (new Complex(-0.7, 1.3), new Complex(-4, -6)) })
        {
            Close(2 * nu / z * AF.BesselJ(nu, z), AF.BesselJ(nu - 1, z) + AF.BesselJ(nu + 1, z), 1e-11);
            Close(2 * nu / z * AF.BesselI(nu, z), AF.BesselI(nu - 1, z) - AF.BesselI(nu + 1, z), 1e-11);
        }
    }

    [Fact]
    public void IntegerOrdersAgreeWithTheRealFunctions()
    {
        foreach (var x in new[] { 0.5, 3.0, 17.0, 60.0 })
        {
            for (int n = 0; n <= 3; n++)
            {
                Close(AF.BesselJ(n, x), AF.BesselJ(n, new Complex(x, 0)), 1e-12);
                Close(AF.BesselY(n, x), AF.BesselY(n, new Complex(x, 0)), 1e-12);
                Close(AF.BesselI(n, x), AF.BesselI(n, new Complex(x, 0)), 1e-12);
                Close(AF.BesselK(n, x), AF.BesselK(n, new Complex(x, 0)), 1e-12);
                // J_n(ix) = i^n I_n(x), J_n(-x) = (-1)^n J_n(x)
                Close(Complex.Pow(Complex.ImaginaryOne, n) * AF.BesselI(n, x), AF.BesselJ(n, new Complex(0, x)), 1e-12);
                Close((n % 2 == 0 ? 1 : -1) * AF.BesselJ(n, x), AF.BesselJ(n, new Complex(-x, 0)), 1e-12);
            }
        }
        // Y_0(-x) = Y_0(x) + 2i J_0(x) (from the principal branch of ln z)
        Close(new Complex(AF.BesselY(0, 2.0), 2 * AF.BesselJ(0, 2.0)), AF.BesselY(0, new Complex(-2, 0)), 1e-12);
    }

    [Fact]
    public void NearIntegerOrdersRecoverTheCancellation()
    {
        // Y_ν and K_ν are continuous in ν: at ν = 2 + 10^-14 the quotient formula cancels 14 digits, which are recomputed
        var z = new Complex(1.7, 0.9);
        Close(AF.BesselY(2, z), AF.BesselY(new Complex(2 + 1e-14, 0), z), 1e-12);
        Close(AF.BesselK(2, z), AF.BesselK(new Complex(2, 1e-14), z), 1e-12);
    }

    [Fact]
    public void HankelFunctionIsExponentiallySmallInTheUpperHalfPlane()
    {
        // K_0(x) = (πi/2) H^(1)_0(ix), so H^(1)_0(20i) = -2i K_0(20)/π ≈ -1.8e-10 i (J and Y are about 4e7 there)
        Close(new Complex(0, -2 * AF.BesselK(0, 20.0) / Math.PI), AF.HankelH1(new Complex(0, 0), new Complex(0, 20)), 1e-12);
    }

    [Fact]
    public void ValuesAtZero()
    {
        Assert.Equal(Complex.One, AF.BesselJ(new Complex(0, 0), Complex.Zero));
        Assert.Equal(Complex.Zero, AF.BesselJ(new Complex(2, 0), Complex.Zero));
        Assert.Equal(Complex.Zero, AF.BesselI(new Complex(0.5, 1), Complex.Zero));
        Assert.Throws<ArgumentException>(() => AF.BesselY(new Complex(1, 0), Complex.Zero));
        Assert.Throws<ArgumentException>(() => AF.BesselJ(new Complex(-0.5, 0), Complex.Zero));
    }
}
