using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Optics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/optics.md.</summary>
public class OpticsExamples
{
    [Fact]
    public void Imaging()
    {
        #region Imaging
        var image = Lens.Image(10, 30);                       // distance 15, magnification -1/2
        var mm = Lens.Image(new Quantity(100, "mm"), new Quantity(new Rational(3, 10), "m"));   // 150 mm

        var f = Expression.Variable("f");
        var g = Expression.Variable("g");
        var letters = Lens.Image(f, g);                       // gf/(g - f), Conditions: g != f

        var glass = Expression.Constant(new Rational(3, 2));
        var lens = RayMatrix.ThickLens(glass, 10, -10, 3);    // radii 10 and -10, thickness 3
        var points = lens.CardinalPoints();                   // f = 200/19, principal planes
        #endregion

        Assert.Equal("15 m", image.Distance.ToString());
        Assert.Equal("-1/2", image.Magnification.ToString());
        Assert.Equal(150.0, mm.Distance.In("mm").ToDouble(), 1e-12);
        Assert.Single(letters.Conditions);
        Assert.Equal("200/19 m", points.BackFocalLength.ToString());
    }

    [Fact]
    public void Quantities()
    {
        #region Quantities
        var grating = new Grating(2.Micrometers());
        var sine = grating.Sine(1, 500.Nanometers());                  // m λ / d = 1/4
        var angle = grating.Angle(1, 500.Nanometers());                // asin(1/4) rad

        var lens = Lens.Image(100.Millimeters(), 300.Millimeters());   // 3/20 m, magnification -1/2
        var next = Lens.Image(lens.Distance, 450.Millimeters());       // a result is a parameter again

        var beam = GaussianBeam.FromWaist(1.Millimeters(), 500.Nanometers());   // z_R = 2π m
        var waves = JonesMatrix.QuarterWave(45.Degrees());             // pi/4, exactly
        #endregion

        Assert.Equal("1/4", sine.ToString());
        Assert.EndsWith(" rad", angle.ToString(), StringComparison.Ordinal);
        Assert.Equal(Math.Asin(0.25), angle.EvaluateDouble(), 1e-12);
        Assert.Equal("3/20 m", lens.Distance.ToString());
        Assert.Equal(new Rational(9, 40), next.Distance.ToQuantity().Value);   // 1/(1/0.15 - 1/0.45) = 0.225 m
        Assert.Equal(2 * Math.PI, beam.RayleighRange.EvaluateDouble(), 1e-12);
        Assert.Equal(JonesMatrix.QuarterWave((Expression)(Fn.Pi / 4)).ToString(), waves.ToString());
    }

    [Fact]
    public void Beams()
    {
        #region Beams
        var cavity = new Resonator(1, 2, 2);                  // length 1, two mirrors of radius 2
        var stability = cavity.Stability();                   // Stable, g1 g2 = 1/4
        var mode = cavity.Mode();                             // z_R = sqrt(3)/2, waist in the middle

        var beam = GaussianBeam.FromWaist(new Quantity(1, "mm"), new Quantity(500, "nm"));
        var focused = beam.Through(RayMatrix.ThinLens(new Quantity(200, "mm")));
        #endregion

        Assert.Equal(ResonatorStability.Stable, stability);
        Assert.Equal(Math.Sqrt(3) / 2, mode.RayleighRange.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble(), 1e-12);
        Assert.NotNull(focused);
    }

    [Fact]
    public void Surfaces()
    {
        #region Surfaces
        var glass = Expression.Constant(new Rational(3, 2));
        var normal = FresnelCoefficients.At(1, glass);
        var reflectance = normal.Reflectance(Polarisation.S);      // 1/25
        var brewster = Refraction.BrewsterAngle(1, glass);          // atan(3/2)

        var inside = FresnelCoefficients.At(glass, 1, (Fn.Pi / 3).Tidy());
        var total = inside.IsTotalReflection;                        // true
        var phase = inside.TotalReflectionPhase(Polarisation.S);

        var magnesium = Expression.Constant(new Rational(69, 50));
        var coated = new ThinFilm(1, [FilmLayer.QuarterWave(magnesium)], glass).Reflectance();

        var soap = Expression.Constant(new Rational(4, 3));
        var film = new ThinFilm(1, [FilmLayer.OfThickness(soap, new Quantity(300, "nm"))], 1);
        var red = film.AtWavelength(new Quantity(600, "nm")).Reflectance(6);
        #endregion

        Assert.Equal("1/25", reflectance.ToString());
        Assert.True(total);
        Assert.NotNull(phase);
        Assert.NotNull(brewster);

        // ((n0 ns - n^2)/(n0 ns + n^2))^2 with n = 69/50
        double expected = Math.Pow((1.5 - (1.38 * 1.38)) / (1.5 + (1.38 * 1.38)), 2);
        Assert.Equal(expected, coated.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble(), 1e-12);

        // Airy: R = 4 r^2 sin^2 d / ((1 - r^2)^2 + 4 r^2 sin^2 d), r = 1/7, d = 4 pi/3
        double s = Math.Pow(Math.Sin(4 * Math.PI / 3), 2), r2 = 1.0 / 49;
        Assert.Equal(4 * r2 * s / (Math.Pow(1 - r2, 2) + (4 * r2 * s)), red.ToDouble(), 1e-6);
    }

    [Fact]
    public void Slits()
    {
        #region Slits
        var angle = (Fn.Pi / 6).Tidy();
        var one = Diffraction.SingleSlit(1, 1, angle);                 // 4/pi^2
        var three = Diffraction.Slits(3, 0, 1, 1, angle);              // 1/9
        var orders = new Grating(3).Orders(1);                         // -3 .. 3
        var zero = Diffraction.BesselZero(1, 10);                      // 3.8317059702
        var edge = Diffraction.Edge(1, 6);                             // intensity at v = 1
        #endregion

        var context = EvaluationContext.Empty.WithDigits(30);
        Assert.Equal(4 / (Math.PI * Math.PI), one.Evaluate(context).ToDouble(), 1e-12);
        Assert.Equal(1.0 / 9, three.Evaluate(context).ToDouble(), 1e-12);
        Assert.Equal(7, orders.Count);
        Assert.Equal(3.8317059702, zero.ToDouble(), 1e-10);

        // (C(1) + 1/2)^2 + (S(1) + 1/2)^2, halved, with C(1) = 0.7798934004, S(1) = 0.4382591474 from the series
        Assert.Equal(0.5 * (Math.Pow(1.2798934004, 2) + Math.Pow(0.9382591474, 2)), edge.ToDouble(), 1e-6);
    }

    [Fact]
    public void PolarisedLight()
    {
        #region Polarisation
        var eighth = (Fn.Pi / 4).Tidy();
        var stack = MuellerMatrix.Polariser(0)
            .Then(MuellerMatrix.Polariser(eighth))
            .Then(MuellerMatrix.Polariser((Fn.Pi / 2).Tidy()));
        var passed = StokesVector.Unpolarised(1).Through(stack).S0;    // 1/8

        var circular = JonesVector.Linear(eighth).Through(JonesMatrix.QuarterWave(0));
        var handedness = circular.ToStokes().S3;                       // -1: left circular

        var etalon = new FabryPerot(new Rational(1, 2));
        var finesse = etalon.Finesse;                                  // pi sqrt 2
        #endregion

        var context = EvaluationContext.Empty.WithDigits(30);
        Assert.Equal("1/8", passed.ToString());
        Assert.Equal(-1.0, handedness.Evaluate(context).ToDouble(), 1e-12);
        Assert.Equal(Math.PI * Math.Sqrt(2), finesse.Evaluate(context).ToDouble(), 1e-12);
    }

    [Fact]
    public void Glass()
    {
        #region Glass
        // Cauchy coefficients of your own material, wavelength in micrometres
        var material = Dispersion.Cauchy(new Rational(3, 2), new Rational(1, 250));
        var index = material.Index(new Rational(1, 2));                 // 379/250
        var abbe = material.AbbeNumber(new Rational(59, 100), new Rational(49, 100), new Rational(66, 100));

        var deviation = Prism.MinimumDeviation(Fn.Sqrt(2), (Fn.Pi / 3).Tidy());   // 30 degrees
        #endregion

        Assert.Equal("379/250", index.ToString());
        Assert.NotNull(abbe);
        Assert.Equal(Math.PI / 6, deviation.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble(), 1e-12);
    }
}
