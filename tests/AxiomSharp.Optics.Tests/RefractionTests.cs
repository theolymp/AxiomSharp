using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using static AxiomSharp.Optics.Tests.TestValues;

namespace AxiomSharp.Optics.Tests;

public class RefractionTests
{
    [Fact]
    public void Snell()
    {
        var angle = Refraction.Angle(1, E(3, 2), (Fn.Pi / 6).Tidy());
        Close(Math.Asin(1.0 / 3), angle);
        Assert.Contains("Total internal reflection",
            Assert.Throws<InvalidOperationException>(() => Refraction.Angle(E(3, 2), 1, (Fn.Pi / 3).Tidy())).Message);
        Close(Math.Asin(2.0 / 3), Refraction.CriticalAngle(E(3, 2), 1));
        Assert.Throws<InvalidOperationException>(() => Refraction.CriticalAngle(1, E(3, 2)));
        Close(Math.PI / 3, Refraction.BrewsterAngle(1, Fn.Sqrt(3)));
    }

    [Fact]
    public void PrismDeviation()
    {
        var apex = (Fn.Pi / 3).Tidy();
        var n = Fn.Sqrt(2);

        // n sin(30 degrees) = sin 45 degrees: minimum deviation 2*45 - 60 = 30 degrees
        var minimum = Prism.MinimumDeviation(n, apex);
        Close(Math.PI / 6, minimum);
        Close(Math.PI / 6, Prism.Deviation(n, apex, (Fn.Pi / 4).Tidy()));
        Close(Math.Sqrt(2), Prism.Index(apex, (Fn.Pi / 6).Tidy()));

        // off the minimum the deflection is larger
        Assert.True(D(Prism.Deviation(n, apex, (Fn.Pi / 3).Tidy())) > Math.PI / 6);
        Assert.Throws<InvalidOperationException>(() => Prism.MinimumDeviation(3, apex));
        Assert.Throws<InvalidOperationException>(() => Prism.Deviation(n, apex, E(1, 10)));
    }

    [Fact]
    public void Dispersion()
    {
        // 3/2 + (1/250)/(1/4) = 379/250
        var cauchy = Optics.Dispersion.Cauchy(E(3, 2), E(1, 250));
        Close(1.516, cauchy.Index(E(1, 2)));

        // C = 0: n^2 = 1 + B at every wavelength
        Close(Math.Sqrt(2), Optics.Dispersion.Sellmeier((1, 0)).Index(3));

        // lambda^2 = 4, C = 3: n^2 = 1 + 4/(4 - 3) = 5
        var sellmeier = Optics.Dispersion.Sellmeier((1, 3));
        Close(Math.Sqrt(5), sellmeier.Index(2));
        Assert.Throws<InvalidOperationException>(() => sellmeier.Index(Fn.Sqrt(3)));

        // between the resonance and the longitudinal frequency n^2 < 0: 1 + 2/(2 - 3) = -1
        Assert.Throws<InvalidOperationException>(() => sellmeier.Index(Fn.Sqrt(2)));

        // (1.5 - 1)/(1.51 - 1.50) = 50
        Close(50, Optics.Dispersion.Abbe(E(3, 2), E(151, 100), E(3, 2)));
        Assert.Throws<InvalidOperationException>(() => Optics.Dispersion.Abbe(E(3, 2), 2, 2));
        var lambda = Expression.Variable("x");
        Assert.Equal(1.516, D(cauchy.Index(lambda), ("x", R(1, 2))), 1e-12);
    }
}
