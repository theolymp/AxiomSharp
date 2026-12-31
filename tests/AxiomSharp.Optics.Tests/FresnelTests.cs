using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Units.Core;
using static AxiomSharp.Optics.Tests.TestValues;

namespace AxiomSharp.Optics.Tests;

public class FresnelTests
{
    [Fact]
    public void NormalIncidence()
    {
        var c = FresnelCoefficients.At(1, E(3, 2));

        // r = (1 - 3/2)/(1 + 3/2) = -1/5, R = 1/25, T = 4 n1 n2/(n1+n2)^2 = 24/25
        Close(-0.2, c.Reflection(Polarisation.S).Real);
        Close(0.2, c.Reflection(Polarisation.P).Real);
        Close(0.8, c.Transmission(Polarisation.S).Real);
        Close(0.04, c.Reflectance(Polarisation.S));
        Close(0.96, c.Transmittance(Polarisation.P));
        Close(0.04, c.UnpolarisedReflectance());
    }

    [Fact]
    public void BrewsterAndEnergy()
    {
        // n2 = sqrt 3: Brewster angle 60 degrees; r_s = -1/2 there, R_s = 1/4
        var c = FresnelCoefficients.At(1, Fn.Sqrt(3), (Fn.Pi / 3).Tidy());
        Close(0, c.Reflectance(Polarisation.P));
        Close(0.25, c.Reflectance(Polarisation.S));
        Close(0.75, c.Transmittance(Polarisation.S));
        Close(1, c.Transmittance(Polarisation.P));
    }

    [Fact]
    public void TotalReflection()
    {
        var c = FresnelCoefficients.At(E(3, 2), 1, (Fn.Pi / 3).Tidy());
        Assert.True(c.IsTotalReflection);
        Close(1, c.Reflectance(Polarisation.S));
        Close(0, c.Transmittance(Polarisation.S));
        Assert.Contains("evanescent", Assert.Throws<InvalidOperationException>(() => c.Transmission(Polarisation.S)).Message);

        // the phase formula against the argument of the amplitude: |r| = 1
        foreach (var polarisation in new[] { Polarisation.S, Polarisation.P })
        {
            var r = c.Reflection(polarisation);
            var phase = D(c.TotalReflectionPhase(polarisation));
            Assert.Equal(Math.Cos(phase), D(r.Real), 1e-12);
            Assert.Equal(Math.Sin(phase), D(r.Imaginary), 1e-12);
        }

        // c1 = 1/2, |c2| = sqrt(27/16 - 1) = sqrt(11)/4: phase_s = -2 atan(sqrt(11)/3)
        Close(-2 * Math.Atan(Math.Sqrt(11) / 3), c.TotalReflectionPhase(Polarisation.S));
    }

    [Fact]
    public void AbsorbingMedium()
    {
        // R = ((1-3/2)^2 + 4)/((1+3/2)^2 + 4) = 17/41, T = 4*3/2/(41/4) = 24/41
        var c = FresnelCoefficients.At(1, new RefractiveIndex(E(3, 2), 2));
        Close(17.0 / 41, c.Reflectance(Polarisation.S));
        Close(24.0 / 41, c.Transmittance(Polarisation.S));
        Assert.Throws<NotSupportedException>(() => FresnelCoefficients.At(1, new RefractiveIndex(E(3, 2), 2), E(1, 2)));
    }

    [Fact]
    public void LettersKeepTheConditionOfTransmission()
    {
        var n = Expression.Variable("n");
        var c = FresnelCoefficients.At(1, n);
        Assert.Equal(0.04, D(c.Reflectance(Polarisation.S), ("n", R(3, 2))), 1e-12);

        var oblique = FresnelCoefficients.At(1, n, (Fn.Pi / 3).Tidy());
        Assert.Single(oblique.Conditions);
        Assert.Equal(0.25, D(oblique.Reflectance(Polarisation.S), ("n", R(1732050807568877, 1000000000000000))), 1e-12);
    }

    [Fact]
    public void QuarterAndHalfWave()
    {
        // quarter wave: R = ((n0 ns - n^2)/(n0 ns + n^2))^2; n = 7/5 on 3/2 gives (23/173)^2
        var coated = new ThinFilm(1, [FilmLayer.QuarterWave(E(7, 5))], E(3, 2));
        Close(Math.Pow(23.0 / 173, 2), coated.Reflectance(), 1e-15);

        // n = sqrt(ns): no reflection
        Close(0, new ThinFilm(1, [FilmLayer.QuarterWave(E(3, 2))], E(9, 4)).Reflectance());

        // half wave: as if the layer were not there
        Close(0.04, new ThinFilm(1, [FilmLayer.HalfWave(E(7, 5))], E(3, 2)).Reflectance());

        // twice the wavelength: the quarter wave is an eighth
        var detuned = coated.Detuned(E(1, 2));
        Assert.True(D(detuned.Reflectance()) > D(coated.Reflectance()));
        Assert.True(D(detuned.Reflectance()) < 0.04);
    }

    [Fact]
    public void QuarterWaveMirror()
    {
        // (HL)^5 H on glass: admittance Y = (nH/nL)^10 nH^2/ns, R = ((1-Y)/(1+Y))^2
        double nH = 2.3, nL = 1.4, ns = 1.5;
        var layers = Enumerable.Range(0, 11).Select(i => FilmLayer.QuarterWave(i % 2 == 0 ? E(23, 10) : E(7, 5)));
        var mirror = new ThinFilm(1, layers, E(3, 2));
        double y = Math.Pow(nH / nL, 10) * nH * nH / ns;
        Close(Math.Pow((1 - y) / (1 + y), 2), mirror.Reflectance(), 1e-12);
        Assert.IsType<ConstantExpression>(mirror.Reflectance());
        Assert.Equal(1 - mirror.Reflectance(20).ToDouble(), mirror.Transmittance(20).ToDouble(), 1e-15);
    }

    [Fact]
    public void SoapFilmAgainstTheAiryFormula()
    {
        // n = 4/3, d = 300 nm at 600 nm: delta = 2 pi n d/lambda = 4 pi/3
        var film = new ThinFilm(1, [FilmLayer.OfThickness(E(4, 3), new Quantity(300, "nm"))], 1).AtWavelength(new Quantity(600, "nm"));
        double r1 = Math.Pow(1.0 / 7, 2), s = Math.Pow(Math.Sin(4 * Math.PI / 3), 2);
        double airy = 4 * r1 * s / (Math.Pow(1 - r1, 2) + 4 * r1 * s);
        Assert.Equal(airy, film.Reflectance(20).ToDouble(), 1e-14);
        Close(airy, film.Reflectance());
        Close(1 - airy, film.Transmittance());
    }

    [Fact]
    public void ObliqueIncidence()
    {
        // without layers the stack is the Fresnel interface
        foreach (var polarisation in new[] { Polarisation.S, Polarisation.P })
        {
            var bare = new ThinFilm(1, [], E(3, 2)) { Incidence = E(1, 1), Polarisation = polarisation };
            var fresnel = FresnelCoefficients.At(1, E(3, 2), 1);
            Close(D(fresnel.Reflection(polarisation).Real), bare.Reflection().Real);
            Close(D(fresnel.Reflectance(polarisation)), bare.Reflectance());

            var stack = new ThinFilm(1, [FilmLayer.OfThickness(E(7, 5), 100), FilmLayer.QuarterWave(2)], E(3, 2))
            {
                Incidence = E(1, 2),
                Polarisation = polarisation,
                Wavelength = 550,
            };

            // lossless: R + T = 1
            Assert.Equal(1.0, (stack.Reflectance(20) + stack.Transmittance(20)).ToDouble(), 1e-15);
        }
    }

    [Fact]
    public void AbsorbingLayer()
    {
        var metal = new RefractiveIndex(E(3, 2), 2);
        var thin = new ThinFilm(1, [FilmLayer.OfThickness(metal, 20)], E(3, 2)).AtWavelength(600);
        var (r, t, a) = (D(thin.Reflectance()), D(thin.Transmittance()), D(thin.Absorptance()));
        Assert.True(a > 0);
        Assert.Equal(1, r + t + a, 1e-12);
        Assert.Equal(r, thin.Reflectance(20).ToDouble(), 1e-12);
        Assert.Equal(t, thin.Transmittance(20).ToDouble(), 1e-12);

        // a thick layer looks like the bulk metal: 17/41
        var thick = new ThinFilm(1, [FilmLayer.OfThickness(metal, 3000)], E(3, 2)).AtWavelength(600);
        Assert.Equal(17.0 / 41, thick.Reflectance(15).ToDouble(), 1e-12);
        Assert.Throws<InvalidOperationException>(() =>
            new ThinFilm(1, [FilmLayer.OfThickness(metal, 100_000)], 1).AtWavelength(600).Reflectance(5));
        Assert.Throws<ArgumentException>(() => FilmLayer.QuarterWave(metal));
    }

    [Fact]
    public void RefusalsOfTheStack()
    {
        var frustrated = new ThinFilm(E(3, 2), [FilmLayer.OfThickness(1, 100)], E(3, 2)) { Incidence = (Fn.Pi / 3).Tidy(), Wavelength = 500 };
        Assert.Contains("evanescent", Assert.Throws<InvalidOperationException>(() => frustrated.Reflectance()).Message);
        Assert.Contains("wavelength", Assert.Throws<InvalidOperationException>(
            () => new ThinFilm(1, [FilmLayer.OfThickness(2, 100)], 1).Reflectance()).Message);
        var many = new ThinFilm(1, Enumerable.Repeat(FilmLayer.OfPhase(2, 1), 9), E(3, 2));
        Assert.Contains("digits", Assert.Throws<InvalidOperationException>(() => many.Reflectance()).Message);
        Assert.InRange(many.Reflectance(20).ToDouble(), 0, 1);
        Assert.InRange(many.Reflectance(500).ToDouble(), 0, 1);
    }
}
