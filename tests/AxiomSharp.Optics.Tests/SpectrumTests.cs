using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Optics.Tests;

public class SpectrumTests
{
    private static Expression E(int n, int d = 1) => Expression.Constant(new Rational(n, d));

    private static readonly ThinFilm Film = new(1,
        [FilmLayer.OfThickness(E(23, 10), E(60)), FilmLayer.OfThickness(new RefractiveIndex(E(3, 2), E(1, 100)), E(95))], E(38, 25));

    [Fact]
    public void TheSpectrumAgreesWithTheExactPath()
    {
        double[] wavelengths = [400, 500, 632.8, 800];
        var (r, t) = (new double[4], new double[4]);
        Film.Reflectance(wavelengths, r);
        Film.Transmittance(wavelengths, t);
        for (int i = 0; i < 4; i++)
        {
            var at = Film.AtWavelength(Expression.Constant(Rational.FromDouble(wavelengths[i], 0)));
            Assert.Equal(at.Reflectance(20).ToDouble(), r[i], 1e-13);
            Assert.Equal(at.Transmittance(20).ToDouble(), t[i], 1e-13);
        }
    }

    [Fact]
    public void MisuseIsRefused()
    {
        Assert.Throws<ArgumentException>(() => Film.Reflectance([500.0], new double[2]));
        Assert.Throws<ArgumentException>(() => Film.Reflectance([0.0], new double[1]));
        Assert.Throws<InvalidOperationException>(() =>
            new ThinFilm(1, [FilmLayer.QuarterWave(E(7, 5))], E(3, 2)).Reflectance([500.0], new double[1]));
    }
}
