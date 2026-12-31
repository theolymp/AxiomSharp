using AxiomSharp.AdvancedFunctions;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using static AxiomSharp.Optics.Tests.TestValues;

namespace AxiomSharp.Optics.Tests;

public class DiffractionTests
{
    private static readonly Expression Thirty = (Fn.Pi / 6).Tidy();

    [Fact]
    public void SingleSlit()
    {
        // sin 30 = 1/2: beta = pi a/(2 lambda); a = lambda gives beta = pi/2, I = 4/pi^2
        Close(4 / (Math.PI * Math.PI), Diffraction.SingleSlit(1, 1, Thirty));
        Close(1, Diffraction.SingleSlit(5, 1, 0));
        Close(0, Diffraction.SingleSlit(2, 1, Thirty));
        Close(Math.PI / 6, Diffraction.SingleSlitMinimum(1, 2, 1));
        Assert.Throws<InvalidOperationException>(() => Diffraction.SingleSlitMinimum(3, 2, 1));
        Close(4 / (Math.PI * Math.PI), Diffraction.SingleSlit(new Quantity(500, "nm"), new Quantity(500, "nm"), Thirty));
    }

    [Fact]
    public void SeveralSlits()
    {
        // d sin(theta) = lambda: principal maximum
        Close(1, Diffraction.Slits(5, 0, 2, 1, Thirty));

        // d sin(theta) = lambda/2: two slits cancel, three leave one of three
        Close(0, Diffraction.DoubleSlit(0, 1, 1, Thirty));
        Close(1.0 / 9, Diffraction.Slits(3, 0, 1, 1, Thirty));

        // d sin(theta) = lambda/4: cos^2(pi/4) = 1/2
        Close(0.5, Diffraction.DoubleSlit(0, E(1, 2), 1, Thirty));

        // missing order: d = 2a, second maximum falls on the first minimum of the slit
        Close(0, Diffraction.DoubleSlit(2, 4, 1, Thirty));

        // the intensity averaged over one period of N slits is 1/N: sum over N points gamma = pi k/N
        double sum = 0;
        for (int k = 0; k < 4; k++)
        {
            sum += k == 0 ? 1 : D(Diffraction.Slits(4, 0, E(k, 2), 1, Thirty));
        }

        Assert.Equal(1.0, sum, 1e-12);
    }

    [Fact]
    public void GratingOrders()
    {
        var grating = new Grating(3);
        Assert.Equal([-3, -2, -1, 0, 1, 2, 3], grating.Orders(1));
        Close(Math.Asin(1.0 / 3), grating.Angle(1, 1));
        Assert.Throws<InvalidOperationException>(() => grating.Angle(4, 1));

        // oblique incidence: sin = 1/2 + m/3 in [-1, 1] gives m = -4 .. 1
        Assert.Equal([-4, -3, -2, -1, 0, 1], grating.Orders(1, Thirty));
        Assert.Equal("200", Grating.ResolvingPower(-2, 100).ToString());
        Close(3, Grating.MinimumResolvable(600, 2, 100));
        Close(300, Grating.FreeSpectralRange(600, 2));

        // d(theta)/d(lambda) = m/(d cos theta)
        Close(1 / (3 * Math.Sqrt(8.0 / 9)), grating.AngularDispersion(1, 1));
        Assert.Throws<InvalidOperationException>(() => grating.AngularDispersion(3, 1));

        // 500 lines per mm: d = 2 um; first order of 500 nm: sin = 1/4
        var fine = Grating.FromLinesPerMillimetre(500);
        Close(Math.Asin(0.25), fine.Angle(1, new Quantity(500, "nm")));
    }

    [Fact]
    public void CircularAperture()
    {
        // zeros of J1 lie between sign changes; the first one is checked against the series of AdvancedFunctions
        var zero = Diffraction.BesselZero(1, 30);
        var step = new Rational(1, System.Numerics.BigInteger.Pow(10, 25));
        Assert.True(RationalSpecialFunctions.BesselJ(1, zero - step, 40) > Rational.Zero);
        Assert.True(RationalSpecialFunctions.BesselJ(1, zero + step, 40) < Rational.Zero);
        Assert.Equal(3.8317059702, zero.ToDouble(), 1e-9);

        // neighbouring zeros are about pi apart, so the third one is the third
        var second = Diffraction.BesselZero(2, 12).ToDouble();
        var third = Diffraction.BesselZero(3, 12).ToDouble();
        Assert.InRange(second - zero.ToDouble(), 3.0, 3.3);
        Assert.InRange(third - second, 3.0, 3.3);

        // j11/pi = 1.2196698912...
        var sine = Diffraction.FirstDarkRingSine(1000, 1, 12);
        Assert.Equal(zero.ToDouble() / Math.PI / 1000, sine.ToDouble(), 1e-12);
        Assert.Throws<InvalidOperationException>(() => Diffraction.FirstDarkRingSine(1, 1, 10));
        Close(1, Diffraction.CircularAperture(10, 1, 0));
        Assert.True(Diffraction.BesselZero(1, 500) > 3);
    }

    [Fact]
    public void FresnelIntegralsAndEdge()
    {
        // Simpson's rule as an independent route
        static double Simpson(Func<double, double> f, double b)
        {
            const int n = 4000;
            double h = b / n, sum = f(0) + f(b);
            for (int i = 1; i < n; i++)
            {
                sum += (i % 2 == 0 ? 2 : 4) * f(i * h);
            }

            return sum * h / 3;
        }

        foreach (var x in new[] { R(1, 2), R(1), R(5, 2), R(-3, 2) })
        {
            Assert.Equal(Simpson(t => Math.Cos(Math.PI * t * t / 2), x.ToDouble()), FresnelIntegral.C(x, 20).ToDouble(), 1e-10);
            Assert.Equal(Simpson(t => Math.Sin(Math.PI * t * t / 2), x.ToDouble()), FresnelIntegral.S(x, 20).ToDouble(), 1e-10);
        }

        // both tend to 1/2; the first correction is sin(pi x^2/2)/(pi x), at x = 15: cos part 0 + O(1/(pi x))
        Assert.Equal(0.5, FresnelIntegral.C(15, 10).ToDouble(), 0.022);
        Assert.Throws<ArgumentOutOfRangeException>(() => FresnelIntegral.C(16, 10));

        // shadow boundary 1/4, undisturbed wave far in the light, dark far in the shadow
        Assert.Equal(R(1, 4), Diffraction.Edge(0, 20));
        Close(0.25, Diffraction.Edge(0));
        Assert.InRange(Diffraction.Edge(10, 10).ToDouble(), 0.9, 1.1);
        Assert.InRange(Diffraction.Edge(-10, 10).ToDouble(), 0, 0.001);

        // x = 1, lambda = 1, z = 2: v = 1
        Close(1, Diffraction.EdgeParameter(1, 1, 2));
        Assert.True(Diffraction.Edge(R(1, 1), 500) > 0);
    }
}
